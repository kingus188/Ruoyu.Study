/* Real deployed services only. Private URLs/credentials/tokens never enter stdout. */
const fs = require('node:fs/promises'), path = require('node:path'), crypto = require('node:crypto')
const { chromium } = require('playwright')
let context, phase = 'input', count = 0
const cases = {}, mediaObservations = []
let privateOutput
function stage(value) { phase = value; process.stdout.write('PHASE textbook_audio ' + value + '\n') }
async function privateWrite(name, value) {
  const target = path.join(privateOutput, name)
  try { if ((await fs.lstat(target)).isSymbolicLink()) throw new Error('unsafe_output_file') }
  catch (error) { if (error.code !== 'ENOENT') throw error }
  const next = target + '.' + crypto.randomUUID()
  await fs.writeFile(next, typeof value === 'string' ? value : JSON.stringify(value, null, 2), { mode: 0o600, flag: 'wx' })
  await fs.rename(next, target)
}
function requireCase(condition, code) {
  if (!condition) throw new Error(code)
  count++
}
const title = fileName => fileName.replace(/\.[^./\\]+$/, '')
async function main() {
  const fixture = JSON.parse(await fs.readFile(process.env.E2E_TEXTBOOK_FIXTURE_FILE, 'utf8'))
  const output = process.env.E2E_TEXTBOOK_OUTPUT_DIR
  if (!output || !path.isAbsolute(output)) throw new Error('output_directory_required')
  await fs.mkdir(output, { recursive: true, mode: 0o700 })
  if (await fs.realpath(output) !== path.resolve(output) || (await fs.stat(output)).mode & 0o077) throw new Error('unsafe_output_directory')
  privateOutput = output
  const options = { headless: true, viewport: { width: 1440, height: 1000 } }
  if (process.env.E2E_CHROMIUM_EXECUTABLE) options.executablePath = process.env.E2E_CHROMIUM_EXECUTABLE
  const profile = process.env.E2E_TEXTBOOK_BROWSER_PROFILE
  if (!profile || !path.isAbsolute(profile)) throw new Error('owned_profile_required')
  await fs.mkdir(profile, { recursive: true, mode: 0o700 })
  if (await fs.realpath(profile) !== path.resolve(profile) || (await fs.stat(profile)).mode & 0o077) throw new Error('unsafe_profile_directory')
  const marker = path.join(profile, 'textbook-owner')
  try {
    if ((await fs.lstat(marker)).isSymbolicLink() || await fs.readFile(marker, 'utf8') !== fixture.owner) throw new Error('profile_owner_mismatch')
  } catch (error) {
    if (error.code !== 'ENOENT') throw error
    if ((await fs.readdir(profile)).length) throw new Error('profile_must_be_fresh')
    await fs.writeFile(marker, fixture.owner, { flag: 'wx', mode: 0o600 })
  }
  context = await chromium.launchPersistentContext(profile, options)
  // Instrument only construction of native elements; methods, events, network
  // responses and MP3 decoding remain the real browser implementation.
  await context.addInitScript(() => {
    const NativeAudio = window.Audio
    window.__textbookNativeAudio = []
    window.Audio = function (...args) { const audio = new NativeAudio(...args); window.__textbookNativeAudio.push(audio); return audio }
    window.Audio.prototype = NativeAudio.prototype
  })

  const admin = await context.newPage()
  stage('real_doctheca_admin_login')
  await admin.goto(fixture.origins.doctheca + '/admin/auth/oidc/start?returnUrl=%2F')
  await admin.locator('input[name="username"]').fill(fixture.admin.username)
  await admin.locator('input[name="password"]').fill(fixture.admin.password)
  await admin.locator('button[type="submit"][name="action"][value="login"]').click()
  await admin.waitForURL(url => url.origin === fixture.origins.doctheca && !url.pathname.startsWith('/admin/auth/'), { timeout: 60000 })
  const session = await context.request.get(fixture.origins.doctheca + '/admin/auth/oidc/session')
  requireCase(session.status() === 200 && (await session.json()).data?.authenticated === true, 'admin_session_required')
  cases.real_admin_login = true
  const csrfResponse = await context.request.get(fixture.origins.doctheca + '/admin/auth/oidc/csrf')
  requireCase(csrfResponse.status() === 200, 'admin_csrf_required')
  const csrf = (await csrfResponse.json()).token
  async function adminApi(method, route, data, expected = [200], multipart) {
    const response = await context.request.fetch(fixture.origins.doctheca + route, {
      method, maxRedirects: 0, headers: method === 'GET' ? {} : { 'X-CSRF-TOKEN': csrf }, ...(multipart ? { multipart } : data === undefined ? {} : { data })
    })
    requireCase(expected.includes(response.status()), 'admin_api_' + response.status())
    if (response.status() !== 200) return { status: response.status() }
    const body = await response.json()
    requireCase(body.success === true, 'admin_api_refused')
    return body.data
  }
  const parseAudio = '/admin/document-parses/' + fixture.parseId + '/audio'

  stage('audio_storage_and_structure')
  const metadata = await adminApi('GET', parseAudio)
  requireCase(metadata.parseId === fixture.parseId && metadata.storage?.available === true, 'doctheca_audio_storage_available')
  requireCase(!JSON.stringify(metadata.storage).match(/bucket|endpoint|secret|accessKey/i), 'storage_projection_has_no_location')
  const tree = await adminApi('GET', '/admin/document-parses/' + fixture.parseId + '/structure')
  requireCase(tree.documentFileId === fixture.documentFileId && Array.isArray(tree.nodes), 'owned_document_parse')
  const leaves = []
  const visit = nodes => nodes.forEach(node => { if (node.children.length) visit(node.children); else leaves.push(node) })
  visit(tree.nodes)
  // The first two leaves in tree order receive the owned recordings; the operator's owned document must have them.
  requireCase(leaves.length >= 2, 'two_structure_leaves_required')
  const [nodeA, nodeB] = leaves
  cases.supported_audio_configuration = true

  stage('real_admin_import')
  const statePath = path.join(output, 'owned-content.json')
  let content
  try { content = JSON.parse(await fs.readFile(statePath, 'utf8')) } catch (error) { if (error.code !== 'ENOENT') throw error }
  content ??= { owner: fixture.owner, parseId: fixture.parseId, audio: [] }
  requireCase(content.owner === fixture.owner && content.parseId === fixture.parseId, 'content_owner_mismatch')
  const bytes = await fs.readFile(fixture.mp3File)
  requireCase(crypto.createHash('sha256').update(bytes).digest('hex') === fixture.mp3Sha256, 'mp3_digest')
  const owned = index => `${fixture.owner}/recording-${index}.mp3`
  for (let index = 1; index <= 3; index++) {
    const sourcePath = owned(index)
    let row = (await adminApi('GET', parseAudio)).items.find(item => item.sourcePath === sourcePath)
    if (!row) {
      // Persist the intent first. Source paths are unique per parse, so a lost
      // response is reconciled by reading, never by importing a second copy.
      content.pending = { sourcePath, mp3Sha256: fixture.mp3Sha256 }
      await privateWrite('owned-content.json', content)
      const imported = await adminApi('POST', parseAudio, undefined, [200, 409],
        { files: { name: `recording-${index}.mp3`, mimeType: 'audio/mpeg', buffer: bytes }, paths: sourcePath })
      requireCase(imported.status === 409 || imported.imported === 1, 'real_admin_import_receipt')
      row = (await adminApi('GET', parseAudio)).items.find(item => item.sourcePath === sourcePath)
    }
    requireCase(row && row.fileName === `recording-${index}.mp3` && row.contentType === 'audio/mpeg' && row.sizeBytes === bytes.length, 'imported_metadata')
    content.audio[index - 1] = { id: row.id, sourcePath, fileName: row.fileName }
    delete content.pending
    await privateWrite('owned-content.json', content)
  }
  const [audio1, audio2, audio3] = content.audio
  async function link(entries) {
    const saved = await adminApi('PUT', parseAudio, { links: entries.map(([audio, node]) => ({ id: audio.id, nodeId: node?.id ?? null })), removeIds: [] })
    for (const [audio, node] of entries) requireCase(saved.items.find(item => item.id === audio.id)?.nodeId === (node?.id ?? null), 'admin_link_saved')
  }
  await link([[audio1, nodeA], [audio2, nodeA], [audio3, nodeB]])
  cases.real_admin_import_and_link = true

  const learner = await context.newPage()
  learner.on('response', async response => {
    const url = new URL(response.url())
    if (url.origin !== fixture.origins.user || !url.pathname.endsWith('/content')) return
    const headers = await response.request().allHeaders()
    mediaObservations.push({ status: response.status(), range: !!headers.range, authorization: !!headers.authorization })
  })
  stage('real_student_login')
  await learner.goto(fixture.origins.user)
  await learner.getByRole('button', { name: /登录/ }).first().click()
  await learner.locator('#login-username').fill(fixture.learner.username)
  await learner.locator('#login-password').fill(fixture.learner.password)
  await learner.locator('button.submit-btn[type="submit"]').click()
  await learner.getByRole('button', { name: '日常', exact: true }).click()
  // Leaf names repeat across units; the outline button's title carries the node's full path.
  const paths = {}
  // DOM lookup by the full path in the title: a folded picker is hidden from the accessibility tree but keeps its state.
  const outlineNode = node => learner.locator(`.lesson-picker .lesson-node[title=${JSON.stringify(paths[node.id])}]`)
  // Book cards replace the select; a remembered lesson folds the picker behind 更换.
  async function chooseLesson(node) {
    const reopen = learner.getByRole('button', { name: '更换', exact: true })
    if (await reopen.isVisible()) await reopen.click()
    await outlineNode(node).click()
  }
  async function chooseBook() {
    await learner.locator('.book-card, .outline-summary').first().waitFor()
    const reopen = learner.getByRole('button', { name: '更换', exact: true })
    if (await reopen.isVisible()) await reopen.click()
    await learner.locator(`.book-card[data-document-id="${fixture.documentFileId}"]`).click()
  }
  async function studentGet(route) {
    return learner.evaluate(async route => {
      const response = await fetch(route, { redirect: 'error', headers: { Authorization: 'Bearer ' + localStorage.getItem('authToken') } })
      let body
      try { body = await response.json() } catch { throw new Error('student_response_json_' + response.status) }
      return { status: response.status, cacheControl: response.headers.get('Cache-Control'), body }
    }, route)
  }
  const selectedLabel = await learner.getByRole('button', { name: /^当前学生 / }).getAttribute('aria-label')
  requireCase([1, 2].some(number => selectedLabel === '当前学生 ' + fixture.owner + ' student ' + number), 'actual_linked_student_selection')
  const studentId = fixture.studentIds[selectedLabel.endsWith('student 1') ? 0 : 1]
  const route = (suffix, student = studentId) => `/api/textbook-audio/${suffix}?studentId=${student}`
  const playbackRoute = (node, audio, student) => route(`nodes/${node.id}/audio/${audio.id}/playback`, student)
  const plan = await studentGet(`/api/vocabulary/students/${studentId}/plan`)
  requireCase(plan.status === 200 && plan.body.success === true && Object.hasOwn(plan.body.data, 'active') && plan.body.data.active === null, 'no_active_plan')
  const documents = await studentGet(route('documents'))
  requireCase(documents.status === 200 && documents.cacheControl === 'no-store'
    && documents.body.data.items.some(item => item.id === fixture.documentFileId && item.audioCount >= 3), 'owned_document_listed_with_audio')
  const structure = await studentGet(route(`documents/${fixture.documentFileId}/structure`))
  const counts = {}
  const collect = nodes => nodes.forEach(node => { counts[node.id] = node.audioCount; paths[node.id] = node.path; collect(node.children) })
  collect(structure.body.data.nodes)
  requireCase(counts[nodeA.id] >= 2 && counts[nodeB.id] >= 1, 'pruned_tree_has_owned_nodes')
  await learner.locator('button.daily-module').filter({ hasText: '听课文' }).click()
  await chooseBook()
  await chooseLesson(nodeA)
  await learner.locator('.audio-track').first().waitFor()
  const shown = await learner.locator('.audio-track strong').allTextContents()
  requireCase(shown.indexOf(title(audio2.fileName)) === shown.indexOf(title(audio1.fileName)) + 1 && shown.indexOf(title(audio1.fileName)) >= 0, 'student_directory_order')
  cases.real_student_directory_order = true
  cases.no_plan_document_directory = true
  // Choosing a text starts continuous playback at its first recording.
  await learner.getByRole('heading', { name: title(audio1.fileName), exact: true }).waitFor()
  await learner.waitForFunction(() => window.__textbookNativeAudio.length === 1 && window.__textbookNativeAudio[0].readyState >= 2)
  cases.selection_starts_continuous_playback = true
  // The remaining stages exercise manual controls one recording at a time.
  await learner.getByLabel('自动连播', { exact: true }).uncheck()
  await learner.getByRole('button', { name: '停止', exact: true }).click()

  stage('same_origin_relay_range_decode_controls')
  const linked = await studentGet(playbackRoute(nodeA, audio1))
  requireCase(linked.status === 200 && linked.cacheControl === 'no-store', 'private_link_no_store')
  const issued = linked.body.data
  const prefix = `/api/textbook-audio/nodes/${nodeA.id}/audio/${audio1.id}/content?token=`
  requireCase(issued.audioId === audio1.id && issued.url.startsWith(prefix) && /^[A-Za-z0-9_-]{1,2048}$/.test(issued.url.slice(prefix.length)), 'same_origin_relative_link')
  const relay = (url, headers = {}) => context.request.get(fixture.origins.user + url, { headers, maxRedirects: 0 })
  const ranged = await relay(issued.url, { Range: 'bytes=0-127' })
  requireCase(ranged.status() === 206 && ranged.headers()['content-range'].startsWith('bytes 0-') && ranged.headers()['content-type'] === 'audio/mpeg'
    && ranged.headers()['cache-control'] === 'no-store', 'anonymous_relay_range_206')
  const token = issued.url.slice(prefix.length)
  requireCase((await relay(prefix + (token[0] === 'A' ? 'B' : 'A') + token.slice(1))).status() === 404, 'tampered_token_refused')
  requireCase((await relay(`/api/textbook-audio/nodes/${nodeB.id}/audio/${audio1.id}/content?token=` + token)).status() === 404, 'token_bound_to_node')
  cases.anonymous_token_relay_range = true
  const pcm = await learner.evaluate(async url => {
    const decoder = new AudioContext()
    try {
      const response = await fetch(url, { credentials: 'omit', redirect: 'error' })
      if (!response.ok) return null
      const decoded = await decoder.decodeAudioData(await response.arrayBuffer())
      return { duration: decoded.duration, channels: decoded.numberOfChannels, sampleRate: decoded.sampleRate }
    } finally { await decoder.close() }
  }, issued.url)
  requireCase(pcm && Number.isFinite(pcm.duration) && pcm.duration > 0 && pcm.channels >= 1 && pcm.sampleRate >= 8000, 'real_chromium_pcm_decode')
  cases.actual_relay_pcm_decode = true
  await learner.getByRole('button', { name: '播放 ' + title(audio1.fileName), exact: true }).click()
  await learner.waitForFunction(() => window.__textbookNativeAudio.at(-1)?.readyState >= 2)
  await learner.getByRole('button', { name: '暂停', exact: true }).click()
  await learner.getByLabel('播放进度', { exact: true }).evaluate(input => { input.value = '0.2'; input.dispatchEvent(new Event('input', { bubbles: true })) })
  await learner.getByLabel('速度', { exact: true }).selectOption('1.5')
  await learner.getByLabel('单曲循环', { exact: true }).check()
  requireCase(await learner.evaluate(() => { const audio = window.__textbookNativeAudio.at(-1); return audio instanceof HTMLAudioElement && new URL(audio.src).origin === location.origin && audio.duration > 0 && audio.paused && audio.playbackRate === 1.5 && audio.loop && Math.abs(audio.currentTime - 0.2) < 0.1 }), 'native_decode_controls')
  await learner.getByRole('button', { name: '播放', exact: true }).click()
  await learner.waitForFunction(() => !window.__textbookNativeAudio.at(-1).paused)
  await learner.getByRole('button', { name: '暂停', exact: true }).click()
  cases.native_decode_pause_seek_speed_loop = true
  await learner.screenshot({ path: path.join(output, 'student-player-desktop.png') })

  stage('previous_next_inside_unit_queue')
  // One 听课文 run stays inside the top-level Unit queue (directory order); manual controls wrap at its ends.
  const queueTitles = await learner.locator('.audio-track strong').allTextContents()
  requireCase(queueTitles.includes(title(audio1.fileName)) && queueTitles.includes(title(audio2.fileName))
    && queueTitles.indexOf(title(audio2.fileName)) === queueTitles.indexOf(title(audio1.fileName)) + 1, 'unit_queue_owned_first')
  await learner.getByRole('button', { name: '下一首', exact: true }).click()
  await learner.getByRole('heading', { name: title(audio2.fileName), exact: true }).waitFor()
  await learner.waitForFunction(() => window.__textbookNativeAudio.at(-1).readyState >= 2)
  const afterSecond = queueTitles[(queueTitles.indexOf(title(audio2.fileName)) + 1) % queueTitles.length]
  await learner.getByRole('button', { name: '下一首', exact: true }).click()
  await learner.getByRole('heading', { name: afterSecond, exact: true }).waitFor()
  requireCase(await learner.evaluate(() => window.__textbookNativeAudio.slice(0, -1).every(audio => audio.paused && !audio.getAttribute('src'))), 'prior_players_released')
  await learner.waitForFunction(() => window.__textbookNativeAudio.at(-1).readyState >= 2)
  await learner.getByRole('button', { name: '上一首', exact: true }).click()
  await learner.getByRole('heading', { name: title(audio2.fileName), exact: true }).waitFor()
  cases.previous_next_inside_unit_queue = true

  stage('actual_expiry_and_one_renewal')
  await learner.waitForFunction(() => window.__textbookNativeAudio.at(-1).readyState >= 2)
  await learner.getByRole('button', { name: '暂停', exact: true }).click()
  await learner.getByLabel('播放进度', { exact: true }).evaluate(input => { input.value = '0.2'; input.dispatchEvent(new Event('input', { bubbles: true })) })
  const oldUrl = await learner.evaluate(() => { const url = new URL(window.__textbookNativeAudio.at(-1).src); return url.pathname + url.search })
  const ttl = Math.round((Date.parse((await studentGet(playbackRoute(nodeA, audio2))).body.data.expiresAt) - Date.now()) / 1000)
  requireCase(ttl >= 55 && ttl <= 62, 'configure_supported_60_second_ttl')
  // Real wall-clock expiry. The deployment selects Doctheca's minimum 60-second
  // TTL; no product clock, token or response is substituted.
  await new Promise(resolve => setTimeout(resolve, (ttl + 3) * 1000))
  requireCase((await relay(oldUrl, { Range: 'bytes=0-127' })).status() === 404, 'actual_expiry_denial')
  let renewRequests = 0
  learner.on('request', request => { if (new URL(request.url()).pathname.endsWith('/playback')) renewRequests++ })
  let releaseRenewal, renewalArrived
  const renewalArrival = new Promise(resolve => { renewalArrived = resolve })
  const renewalGate = new Promise(resolve => { releaseRenewal = resolve })
  const renewalRoute = async request => {
    const actual = await request.fetch({ maxRedirects: 0 })
    requireCase(actual.status() === 200, 'genuine_renewal_response')
    renewalArrived()
    await renewalGate
    await request.fulfill({ response: actual })
  }
  // Delay the unmodified response of the actual BFF, solely to make the
  // pending-intent ordering reproducible. No URL/body/status is invented.
  await learner.route('**/playback?**', renewalRoute)
  await learner.getByRole('button', { name: '播放', exact: true }).click()
  await renewalArrival
  await learner.getByRole('button', { name: '暂停', exact: true }).click()
  await learner.getByLabel('播放进度', { exact: true }).evaluate(input => { input.value = '0.3'; input.dispatchEvent(new Event('input', { bubbles: true })) })
  await learner.getByLabel('速度', { exact: true }).selectOption('2')
  releaseRenewal()
  await learner.waitForFunction(old => { const audio = window.__textbookNativeAudio.at(-1), url = new URL(audio.src); return url.pathname + url.search !== old && audio.readyState >= 2 }, oldUrl)
  await learner.unroute('**/playback?**', renewalRoute)
  requireCase(renewRequests === 1, 'single_fresh_renewal')
  requireCase(await learner.evaluate(() => { const audio = window.__textbookNativeAudio.at(-1); return audio.paused && audio.playbackRate === 2 && audio.loop && Math.abs(audio.currentTime - 0.3) < 0.08 }), 'renewed_latest_intent_position')
  cases.actual_expiry_one_renewal = true
  cases.renewal_latest_seek_pending = true

  stage('unit_wrap_playback')
  // Continuous playback loops the whole Unit: the last recording ends and the first one starts at once.
  await learner.getByLabel('单曲循环', { exact: true }).uncheck()
  await learner.getByLabel('自动连播', { exact: true }).check()
  const unitTitles = await learner.locator('.audio-track strong').allTextContents()
  const lastTitle = unitTitles.at(-1), firstTitle = unitTitles[0]
  requireCase(unitTitles.length >= 2 && lastTitle !== firstTitle, 'unit_queue_multiple_recordings')
  await learner.getByRole('button', { name: '播放 ' + lastTitle, exact: true }).click()
  // Seek the real native element near its end; the engine itself must detect the ended event and wrap.
  await learner.waitForFunction(() => {
    const audio = window.__textbookNativeAudio.at(-1)
    return !!audio && audio.readyState >= 2 && Number.isFinite(audio.duration) && audio.duration > 0
  }, null, { timeout: 30000 })
  await learner.evaluate(() => {
    const audio = window.__textbookNativeAudio.at(-1)
    audio.currentTime = Math.max(0, audio.duration - 0.25)
  })
  await learner.getByRole('heading', { name: firstTitle, exact: true }).waitFor({ timeout: 30000 })
  // The wrapped source reloads asynchronously; wait for real playback instead of sampling readyState once.
  let keptPlaying = true
  try {
    await learner.waitForFunction(() => {
      const audio = window.__textbookNativeAudio.at(-1)
      return !!audio && !audio.paused && audio.readyState >= 1
    }, null, { timeout: 30000 })
  } catch { keptPlaying = false }
  requireCase(keptPlaying, 'unit_wrap_keeps_playing')
  cases.unit_wrap_last_to_first = true
  // The remaining stages exercise manual controls one recording at a time.
  await learner.getByLabel('自动连播', { exact: true }).uncheck()
  await learner.getByRole('button', { name: '停止', exact: true }).click()

  stage('unlink_relink_ownership')
  const beforeUnlink = (await studentGet(playbackRoute(nodeB, audio3))).body.data
  await link([[audio3, null]])
  requireCase((await studentGet(playbackRoute(nodeB, audio3))).status === 404, 'unlinked_audio_denied')
  requireCase((await relay(beforeUnlink.url, { Range: 'bytes=0-127' })).status() === 404, 'issued_link_rechecked_on_unlink')
  const pruned = []
  const walk = nodes => nodes.forEach(node => { pruned.push(node.id); walk(node.children) })
  walk((await studentGet(route(`documents/${fixture.documentFileId}/structure`))).body.data.nodes)
  requireCase(!pruned.includes(nodeB.id) || (await studentGet(route(`nodes/${nodeB.id}/audio`))).body.data.items.every(item => item.id !== audio3.id), 'unlinked_branch_pruned_or_empty')
  requireCase((await studentGet(playbackRoute(nodeB, audio1))).status === 404, 'wrong_node_parent_denied')
  await link([[audio3, nodeB]])
  requireCase((await studentGet(playbackRoute(nodeB, audio3))).status === 200, 'relinked_audio_restored')
  requireCase((await studentGet(playbackRoute(nodeB, audio3, '99999999-9999-4999-8999-999999999999'))).status === 403, 'unlinked_student_denied')
  cases.unlink_relink_ownership = true

  stage('owned_storage_faults')
  async function fault(kind) {
    const id = crypto.randomUUID()
    await privateWrite('fault-request.json', { id, kind })
    const until = Date.now() + 90000
    while (Date.now() < until) {
      let ready
      try { ready = JSON.parse(await fs.readFile(path.join(output, 'fault-ready.json'), 'utf8')) } catch (error) { if (error.code !== 'ENOENT') throw error }
      if (ready?.id === id && ready.kind === kind && ready.ready === true) return
      await new Promise(resolve => setTimeout(resolve, 250))
    }
    throw new Error('owned_fault_controller_required')
  }
  const bytesStatus = async () => (await relay((await studentGet(playbackRoute(nodeB, audio3))).body.data.url, { Range: 'bytes=0-127' })).status()
  try {
    await fault('selected-object-missing')
    // Links are relational capabilities; only the byte request reads storage.
    requireCase((await studentGet(playbackRoute(nodeB, audio3))).status === 200, 'link_issuance_without_object_probe')
    requireCase([404, 503].includes(await bytesStatus()), 'real_missing_object_safe_failure')
    requireCase((await studentGet(route(`nodes/${nodeB.id}/audio`))).body.data.items.some(item => item.id === audio3.id), 'list_not_object_readability')
    await fault('restore')
    requireCase(await bytesStatus() === 206, 'object_route_restored')
    await fault('storage-outage')
    requireCase(await bytesStatus() === 503, 'real_outage_safe_failure')
  } finally {
    await fault('restore')
  }
  requireCase(await bytesStatus() === 206, 'storage_restored')
  cases.missing_object_outage_restore = true

  stage('rapid_change_delayed_genuine_response')
  await chooseLesson(nodeA)
  await learner.locator('.audio-track').first().waitFor()
  let releaseOld, oldArrived
  const oldArrival = new Promise(resolve => { oldArrived = resolve })
  const oldGate = new Promise(resolve => { releaseOld = resolve })
  const oldPattern = `**/audio/${audio1.id}/playback?**`
  const oldRoute = async request => {
    const actual = await request.fetch({ maxRedirects: 0 })
    requireCase(actual.status() === 200 && (await actual.json()).data.audioId === audio1.id, 'genuine_delayed_old_response')
    oldArrived()
    await oldGate
    try { await request.fulfill({ response: actual }) } catch { /* The old browser request may already have been aborted. */ }
  }
  await learner.route(oldPattern, oldRoute)
  await learner.getByRole('button', { name: '播放 ' + title(audio1.fileName), exact: true }).click()
  await oldArrival
  await learner.getByRole('button', { name: '播放 ' + title(audio2.fileName), exact: true }).click()
  await learner.getByRole('heading', { name: title(audio2.fileName), exact: true }).waitFor()
  await learner.waitForFunction(() => window.__textbookNativeAudio.at(-1).readyState >= 2)
  releaseOld()
  await learner.unroute(oldPattern, oldRoute)
  requireCase(await learner.getByRole('heading', { name: title(audio2.fileName), exact: true }).isVisible(), 'late_old_audio_cannot_replace_current')
  cases.rapid_change_delayed_real_response = true

  stage('mobile_viewport_and_lifecycle')
  await learner.setViewportSize({ width: 390, height: 844 })
  requireCase(await learner.evaluate(() => document.documentElement.scrollWidth <= innerWidth + 1), 'mobile_no_overflow')
  await learner.screenshot({ path: path.join(output, 'student-player-mobile-viewport.png') })
  const currentStudent = learner.getByRole('button', { name: /^当前学生 / })
  const beforeStudent = await currentStudent.getAttribute('aria-label')
  const nextStudentName = fixture.owner + (beforeStudent.endsWith('student 1') ? ' student 2' : ' student 1')
  async function pendingPlayback(audio) {
    let release, arrived, delivered
    const arrival = new Promise(resolve => { arrived = resolve })
    const gate = new Promise(resolve => { release = resolve })
    const delivery = new Promise(resolve => { delivered = resolve })
    const pattern = `**/audio/${audio.id}/playback?**`
    const handler = async request => {
      const actual = await request.fetch({ maxRedirects: 0 })
      requireCase(actual.status() === 200 && (await actual.json()).data.audioId === audio.id, 'genuine_lifecycle_response')
      arrived()
      await gate
      try { await request.fulfill({ response: actual }) } catch { /* Lifecycle cancellation may abort the original request. */ }
      delivered()
    }
    await learner.route(pattern, handler)
    await learner.getByRole('button', { name: '播放 ' + title(audio.fileName), exact: true }).click()
    await arrival
    return async () => {
      release()
      await delivery
      await learner.unroute(pattern, handler)
      await learner.evaluate(() => new Promise(resolve => requestAnimationFrame(() => requestAnimationFrame(resolve))))
    }
  }
  const releaseBeforeStudentChange = await pendingPlayback(audio1)
  await currentStudent.click()
  await learner.locator('.student-list .student-card').filter({ has: learner.getByText(nextStudentName, { exact: true }) }).click()
  await learner.getByRole('button', { name: '确认选择', exact: true }).click()
  await learner.getByRole('button', { name: '当前学生 ' + nextStudentName, exact: true }).waitFor()
  await releaseBeforeStudentChange()
  requireCase(await learner.evaluate(() => window.__textbookNativeAudio.every(audio => audio.paused && !audio.getAttribute('src'))), 'student_change_releases_media')
  await chooseBook()
  await chooseLesson(nodeA)
  await learner.getByRole('button', { name: '播放 ' + title(audio2.fileName), exact: true }).click()
  await learner.waitForFunction(() => window.__textbookNativeAudio.at(-1)?.readyState >= 2)
  const releaseBeforeLogout = await pendingPlayback(audio1)
  await learner.getByRole('button', { name: '我的', exact: true }).click()
  await learner.getByRole('button', { name: /^退出登录/ }).click()
  await learner.getByRole('button', { name: /登录/ }).first().waitFor()
  await releaseBeforeLogout()
  requireCase(await learner.evaluate(() => !localStorage.getItem('authToken') && !localStorage.getItem('refreshToken')), 'actual_logout_clears_tokens')
  requireCase(await learner.evaluate(() => window.__textbookNativeAudio.every(audio => audio.paused && !audio.getAttribute('src'))), 'logout_releases_media')
  requireCase(await learner.evaluate(() => ![...Object.values(localStorage), ...Object.values(sessionStorage)].some(value => /token=|\/content\b/.test(value))), 'links_not_persisted')
  requireCase(mediaObservations.some(item => item.status === 206) && mediaObservations.every(item => !item.authorization), 'native_media_carries_no_portal_bearer')
  cases.student_logout_privacy_mobile_viewport = true
  const result = { scope: 'owned_real_deployment', components: fixture.components, browser: context.browser()?.version() ?? 'chromium',
    cases, assertions: count, physicalDevices: [], sharedEnvironmentDeployment: false,
    globalInternetReachability: 'not_tested', responseTiming: 'four genuine BFF responses delayed without changing their payloads', passed: true }
  await privateWrite('browser-result.json', result)
  process.stdout.write('PASS textbook_audio healthy_browser_cases=' + Object.keys(cases).length + ' assertions=' + count + '\n')
}
main().catch(async error => {
  // Playwright exceptions can include URLs, response bodies and typed values.
  // Retain a fixed phase classification only; private diagnostics stay outside
  // the public result and must be inspected by the authorized operator.
  process.stderr.write('FAIL textbook_audio ' + phase + '\n')
  if (privateOutput) await privateWrite('private-failure.json', { phase, name: error.name, message: error.message }).catch(() => {})
  if (privateOutput) await privateWrite('browser-result.json', { scope: 'partial_owned_real_deployment', cases, assertions: count, failedPhase: phase, passed: false }).catch(() => {})
  process.exitCode = 1
}).finally(async () => { if (context) await context.close() })
