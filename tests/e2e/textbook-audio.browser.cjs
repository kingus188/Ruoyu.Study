/* Real deployed services only. Private URLs/credentials never enter stdout. */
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
  stage('real_admin_login')
  await admin.goto(fixture.origins.lexarbor + '/admin/auth/start')
  await admin.locator('input[name="username"]').fill(fixture.admin.username)
  await admin.locator('input[name="password"]').fill(fixture.admin.password)
  await admin.locator('button[type="submit"][name="action"][value="login"]').click()
  await admin.waitForURL(url => url.origin === fixture.origins.lexarbor && url.hash.startsWith('#/'), { timeout: 60000 })
  const session = await context.request.get(fixture.origins.lexarbor + '/admin/auth/session')
  requireCase(session.status() === 200, 'admin_session_required')
  cases.real_admin_login = true
  const csrfResponse = await context.request.get(fixture.origins.lexarbor + '/admin/auth/csrf')
  requireCase(csrfResponse.status() === 200, 'admin_csrf_required')
  const csrf = (await csrfResponse.json()).token
  async function adminApi(method, route, data, expected = 200, multipart, extraHeaders = {}) {
    const response = await context.request.fetch(fixture.origins.lexarbor + route, {
      method, maxRedirects: 0, headers: { 'X-SignaCore-CSRF': csrf, ...extraHeaders }, ...(multipart ? { multipart } : data === undefined ? {} : { data })
    })
    requireCase(response.status() === expected, 'admin_api_' + response.status())
    if (expected !== 200) return null
    const body = await response.json()
    requireCase(body.success !== false, 'admin_api_refused')
    return body.data ?? body
  }
  async function audioEnabled(enabled) {
    const settings = await adminApi('GET', '/admin/system/settings/audio-storage')
    requireCase(settings.fields.enabled.editable === true, 'audio_switch_must_be_editable')
    requireCase(settings.hasAccessKey === true && settings.hasSecretKey === true && !Object.hasOwn(settings, 'accessKey') && !Object.hasOwn(settings, 'secretKey'), 'storage_credential_presence_only')
    if (settings.enabled !== enabled) {
      const changed = await adminApi('PUT', '/admin/system/settings/audio-storage', { enabled }, 200, undefined, { 'If-Match': settings.revision })
      requireCase(changed.enabled === enabled, 'actual_online_audio_switch')
    }
  }
  stage('supported_online_audio_configuration')
  await audioEnabled(true)
  cases.supported_audio_configuration = true
  stage('create_owned_content')
  const statePath = path.join(output, 'owned-content.json')
  let content
  try { content = JSON.parse(await fs.readFile(statePath, 'utf8')) } catch (error) { if (error.code !== 'ENOENT') throw error }
  if (!content) {
    const title = fixture.owner + ' textbook ' + crypto.randomUUID()
    content = { owner: fixture.owner, pendingBookTitle: title, units: [], tracks: [] }
    await privateWrite('owned-content.json', content)
    const before = await adminApi('GET', '/admin/vocabulary-books?keyword=' + encodeURIComponent(title) + '&page=1&size=100')
    requireCase((before.books ?? before.items).every(book => book.bookName !== title), 'new_owned_book_title')
    await adminApi('POST', '/admin/vocabulary-books', { bookName: title, status: true, displayOrder: 0 })
    const books = await adminApi('GET', '/admin/vocabulary-books?keyword=' + encodeURIComponent(title) + '&page=1&size=100')
    const rows = books.books ?? books.items
    requireCase(Array.isArray(rows) && rows.filter(book => book.bookName === title).length === 1, 'owned_book_unique')
    const book = rows.find(book => book.bookName === title)
    const units = []
    for (let number = 1; number <= 2; number++) units.push(await adminApi('POST', `/admin/vocabulary-books/${book.id}/units`, { number, title: fixture.owner + ' audio-only ' + number }))
    content = { owner: fixture.owner, book, units, tracks: [] }
    await privateWrite('owned-content.json', content)
  }
  requireCase(content.owner === fixture.owner, 'content_owner_mismatch')
  requireCase(content.book?.id && content.units.length === 2 && !content.pendingBookTitle, 'reconcile_incomplete_book_creation')
  const bookId = content.book.id, units = content.units
  const trackPath = (unit, track = '') => `/admin/vocabulary-books/${bookId}/units/${unit.id}/audio-tracks${track ? '/' + track : ''}`
  stage('real_admin_upload')
  const bytes = await fs.readFile(fixture.mp3File)
  requireCase(crypto.createHash('sha256').update(bytes).digest('hex') === fixture.mp3Sha256, 'mp3_digest')
  for (const prior of content.tracks) {
    const unit = units.find(item => item.id === prior.unitId)
    requireCase(!!unit, 'prior_upload_unit')
    const stored = (await adminApi('GET', trackPath(unit))).items.find(item => item.id === prior.id)
    requireCase(stored?.version === prior.version && stored.hasFile && !stored.isAvailable && stored.durationSeconds > 0, 'reconcile_completed_upload')
  }
  if (content.tracks.length < 3) {
    requireCase(!content.pending?.operationKey, 'reconcile_original_upload_before_rerun')
    for (let index = content.tracks.length; index < 3; index++) {
      const unit = units[index === 2 ? 1 : 0]
      let track
      if (content.pending) {
        requireCase(content.pending.unitId === unit.id && content.pending.mp3Sha256 === fixture.mp3Sha256 && content.pending.operationKey === null, 'original_pretransfer_intent')
        track = (await adminApi('GET', trackPath(unit))).items.find(item => item.id === content.pending.track.id)
        requireCase(track && track.version === content.pending.track.version, 'reconcile_pretransfer_target')
      } else track = await adminApi('POST', trackPath(unit), { title: fixture.owner + ' recording ' + (index + 1), displayOrder: index === 0 ? 20 : 10 })
      requireCase(track.hasFile === false && track.isAvailable === false, 'new_track_unavailable')
      // Persist the exact operation inputs before transfer. A lost result must
      // be reconciled, never silently recreated under another operation key.
      content.pending = { track, operationKey: null, unitId: unit.id, mp3Sha256: fixture.mp3Sha256 }
      await privateWrite('owned-content.json', content)
      await admin.goto(fixture.origins.lexarbor + '/#/books/' + bookId + '/audio')
      // Returning to the same hash does not remount the real admin view after
      // the preceding API creation. Explicitly refresh its current directory.
      await admin.getByRole('button', { name: '重新读取目录', exact: true }).click()
      if (unit.id !== units[0].id) {
        await admin.locator('.unit-select').click()
        await admin.getByRole('option', { name: `单元 ${unit.number} · ${unit.title}`, exact: true }).click()
      }
      const row = admin.getByRole('row').filter({ has: admin.getByText(track.title, { exact: true }) })
      await row.getByRole('button', { name: '上传文件', exact: true }).click()
      await admin.getByLabel('选择 MP3 文件', { exact: true }).setInputFiles({ name: 'owned-tone.mp3', mimeType: 'audio/mpeg', buffer: bytes })
      const contentUrl = fixture.origins.lexarbor + trackPath(unit, track.id) + '/content'
      const uploadRoute = async route => {
        content.pending.operationKey = route.request().headers()['idempotency-key']
        requireCase(/^[0-9a-f]{8}-(?:[0-9a-f]{4}-){3}[0-9a-f]{12}$/.test(content.pending.operationKey), 'real_browser_operation_key')
        await privateWrite('owned-content.json', content)
        await route.continue()
      }
      await admin.route(contentUrl, uploadRoute)
      const uploadWait = admin.waitForResponse(response => response.url() === contentUrl && response.request().method() === 'PUT')
      await admin.getByRole('button', { name: '开始上传', exact: true }).click()
      const uploaded = await uploadWait
      requireCase(uploaded.status() === 200, 'real_browser_upload_' + uploaded.status())
      const receipt = (await uploaded.json()).data
      await admin.unroute(contentUrl, uploadRoute)
      requireCase(receipt.trackId === track.id && receipt.durationSeconds > 0, 'measured_upload_receipt')
      const listing = await adminApi('GET', trackPath(unit))
      track = listing.items.find(item => item.id === track.id)
      requireCase(track.hasFile === true && track.isAvailable === false && track.durationSeconds > 0, 'uploaded_default_unavailable')
      content.tracks.push(track)
      delete content.pending
      await privateWrite('owned-content.json', content)
    }
  }
  requireCase(content.tracks.length === 3 && !content.pending, 'complete_uploads_required')
  cases.real_upload_two_units = true
  cases.upload_measured_unavailable = true
  const unavailable = await context.request.get(fixture.origins.lexarbor + `/api/vocabulary-books/${bookId}/units/${units[0].id}/audio-tracks/${content.tracks[0].id}/playback`)
  requireCase(unavailable.status() === 404, 'unavailable_track_not_public')
  stage('real_admin_preview')
  await admin.goto(fixture.origins.lexarbor + '/#/books/' + bookId + '/audio')
  await admin.locator('.unit-select').click()
  await admin.getByRole('option', { name: `单元 ${units[0].number} · ${units[0].title}`, exact: true }).click()
  await admin.getByRole('button', { name: '试听录音 ' + content.tracks[0].title, exact: true }).click()
  await admin.waitForFunction(() => window.__textbookNativeAudio.some(audio => audio.readyState >= 2 && audio.duration > 0))
  requireCase(await admin.evaluate(() => window.__textbookNativeAudio.some(audio => audio instanceof HTMLAudioElement && audio.duration > 0)), 'real_admin_mp3_decode')
  await admin.getByRole('button', { name: '停止录音 ' + content.tracks[0].title, exact: true }).click()
  cases.real_admin_preview = true
  async function publish(track, available, order = track.displayOrder) {
    const unit = units.find(item => item.id === track.unitId)
    const current = (await adminApi('GET', trackPath(unit))).items.find(item => item.id === track.id)
    const changed = await adminApi('PUT', trackPath(unit, track.id), { title: current.title, displayOrder: order, isAvailable: available, expectedVersion: current.version })
    Object.assign(track, changed)
  }
  stage('publish_and_order')
  for (const [index, track] of content.tracks.entries()) await publish(track, true, index === 0 ? 30 : track.displayOrder)
  const firstUnitTracks = [...content.tracks.filter(track => track.unitId === units[0].id)].sort((a, b) => a.displayOrder - b.displayOrder || a.id.localeCompare(b.id))
  const learner = await context.newPage()
  learner.on('response', async response => {
    if (new URL(response.url()).origin !== fixture.origins.media) return
    const headers = await response.request().allHeaders()
    mediaObservations.push({ status: response.status(), range: !!headers.range, authorization: !!headers.authorization, cookie: !!headers.cookie })
  })
  stage('real_student_login')
  await learner.goto(fixture.origins.user)
  await learner.getByRole('button', { name: /登录/ }).first().click()
  await learner.locator('#login-username').fill(fixture.learner.username)
  await learner.locator('#login-password').fill(fixture.learner.password)
  await learner.locator('button.submit-btn[type="submit"]').click()
  await learner.getByRole('button', { name: '单词', exact: true }).click()
  await learner.getByRole('tab', { name: '教材录音', exact: true }).click()
  await learner.getByLabel('教材', { exact: true }).selectOption(bookId)
  await learner.getByLabel('单元', { exact: true }).selectOption(units[0].id)
  await learner.locator('.audio-track').first().waitFor()
  requireCase(await learner.locator('.audio-track strong').allTextContents().then(titles => JSON.stringify(titles) === JSON.stringify(firstUnitTracks.map(track => track.title))), 'student_order')
  cases.real_student_directory_order = true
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
  const publicPath = (unit, track = '') => `/api/textbook-audio/books/${bookId}/units/${unit.id}/tracks${track ? '/' + track + '/playback' : ''}?studentId=${studentId}`
  const plan = await studentGet(`/api/vocabulary/students/${studentId}/plan`)
  requireCase(plan.status === 200 && plan.body.success === true && Object.hasOwn(plan.body.data, 'active') && plan.body.data.active === null, 'no_active_plan')
  const catalog = await studentGet(`/api/vocabulary/catalog/books/${bookId}/units?studentId=${studentId}`)
  requireCase(catalog.status === 200 && catalog.body.data.units.some(unit => unit.id === units[1].id && unit.wordCount === 0), 'real_audio_only_unit')
  cases.no_plan_audio_only_directory = true
  stage('private_range_decode_controls')
  const linked = await studentGet(publicPath(units[0], firstUnitTracks[0].id))
  requireCase(linked.status === 200 && linked.cacheControl === 'no-store', 'private_link_no_store')
  const signed = linked.body.data
  requireCase(new URL(signed.url).origin === fixture.origins.media, 'exact_media_origin')
  // Object path only, no signature/query: private operator proof for switching
  // the exact selected object between two real stores without deleting it.
  content.privateMediaPath = new URL(signed.url).pathname
  await privateWrite('owned-content.json', content)
  const anonymous = new URL(signed.url); anonymous.search = ''
  const denial = await context.request.get(anonymous.href)
  requireCase([401, 403].includes(denial.status()), 'private_anonymous_denial')
  const ranged = await context.request.get(signed.url, { headers: { Range: 'bytes=0-127' } })
  requireCase(ranged.status() === 206 && ranged.headers()['content-range'].startsWith('bytes 0-'), 'signed_range_206')
  cases.private_anonymous_denial = true
  cases.https_signed_range = true
  const pcm = await learner.evaluate(async url => {
    const decoder = new AudioContext()
    try {
      const response = await fetch(url, { credentials: 'omit', redirect: 'error' })
      if (!response.ok) return null
      const decoded = await decoder.decodeAudioData(await response.arrayBuffer())
      return { duration: decoded.duration, channels: decoded.numberOfChannels, sampleRate: decoded.sampleRate }
    } finally { await decoder.close() }
  }, signed.url)
  requireCase(pcm && Number.isFinite(pcm.duration) && pcm.duration > 0 && pcm.channels >= 1 && pcm.sampleRate >= 8000, 'real_chromium_pcm_decode')
  cases.actual_public_pcm_decode = true
  await learner.getByRole('button', { name: '播放 ' + firstUnitTracks[0].title, exact: true }).click()
  await learner.waitForFunction(() => window.__textbookNativeAudio.at(-1)?.readyState >= 2)
  await learner.getByRole('button', { name: '暂停', exact: true }).click()
  await learner.getByLabel('播放进度', { exact: true }).evaluate(input => { input.value = '0.2'; input.dispatchEvent(new Event('input', { bubbles: true })) })
  await learner.getByLabel('速度', { exact: true }).selectOption('1.5')
  await learner.getByLabel('单曲循环', { exact: true }).check()
  requireCase(await learner.evaluate(() => { const audio = window.__textbookNativeAudio.at(-1); return audio instanceof HTMLAudioElement && audio.duration > 0 && audio.paused && audio.playbackRate === 1.5 && audio.loop && Math.abs(audio.currentTime - 0.2) < 0.1 }), 'native_decode_controls')
  await learner.getByRole('button', { name: '播放', exact: true }).click()
  await learner.waitForFunction(() => !window.__textbookNativeAudio.at(-1).paused)
  await learner.getByRole('button', { name: '暂停', exact: true }).click()
  cases.native_decode_pause_seek_speed_loop = true
  await learner.screenshot({ path: path.join(output, 'student-player-desktop.png') })
  stage('previous_next_and_units')
  await learner.getByRole('button', { name: '下一首', exact: true }).click()
  await learner.getByRole('heading', { name: firstUnitTracks[1].title, exact: true }).waitFor()
  await learner.waitForFunction(() => window.__textbookNativeAudio.at(-1).readyState >= 2)
  await learner.getByRole('button', { name: '上一首', exact: true }).click()
  await learner.getByRole('heading', { name: firstUnitTracks[0].title, exact: true }).waitFor()
  await learner.getByLabel('单元', { exact: true }).selectOption(units[1].id)
  await learner.getByRole('button', { name: '播放 ' + content.tracks[2].title, exact: true }).click()
  await learner.waitForFunction(() => window.__textbookNativeAudio.at(-1).readyState >= 2)
  requireCase(await learner.evaluate(() => window.__textbookNativeAudio.slice(0, -1).every(audio => audio.paused && !audio.getAttribute('src'))), 'prior_players_released')
  cases.previous_next_two_units = true
  stage('actual_expiry_and_one_renewal')
  await learner.getByRole('button', { name: '暂停', exact: true }).click()
  await learner.getByLabel('播放进度', { exact: true }).evaluate(input => { input.value = '0.2'; input.dispatchEvent(new Event('input', { bubbles: true })) })
  const oldUrl = await learner.evaluate(() => window.__textbookNativeAudio.at(-1).src)
  content.privateMediaPath = new URL(oldUrl).pathname
  await privateWrite('owned-content.json', content)
  const expiryQuery = new URL(oldUrl).searchParams
  const ttl = Number(expiryQuery.get('X-Amz-Expires'))
  requireCase(ttl === 60, 'configure_supported_60_second_ttl')
  // This is real wall-clock expiry. The deployment should select the supported
  // 60-second TTL; no product clock, signature or response is substituted.
  await new Promise(resolve => setTimeout(resolve, (ttl + 2) * 1000))
  const expired = await context.request.get(oldUrl, { headers: { Range: 'bytes=0-127' } })
  requireCase([401, 403].includes(expired.status()), 'actual_expiry_denial')
  let renewRequests = 0
  learner.on('request', request => { if (new URL(request.url()).pathname.endsWith('/playback')) renewRequests++ })
  let releaseRenewal, renewalArrived
  const renewalArrival = new Promise(resolve => { renewalArrived = resolve })
  const renewalGate = new Promise(resolve => { releaseRenewal = resolve })
  const renewalRoute = async route => {
    const actual = await route.fetch({ maxRedirects: 0 })
    requireCase(actual.status() === 200, 'genuine_renewal_response')
    renewalArrived()
    await renewalGate
    await route.fulfill({ response: actual })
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
  await learner.waitForFunction(old => window.__textbookNativeAudio.at(-1).src !== old && window.__textbookNativeAudio.at(-1).readyState >= 2, oldUrl)
  await learner.unroute('**/playback?**', renewalRoute)
  requireCase(renewRequests === 1, 'single_fresh_renewal')
  requireCase(await learner.evaluate(() => { const audio = window.__textbookNativeAudio.at(-1); return audio.paused && audio.playbackRate === 2 && audio.loop && Math.abs(audio.currentTime - 0.3) < 0.08 }), 'renewed_latest_intent_position')
  cases.actual_expiry_one_renewal = true
  cases.renewal_latest_seek_pending = true
  stage('unavailable_disabled_ownership')
  await publish(content.tracks[2], false)
  requireCase((await studentGet(publicPath(units[1], content.tracks[2].id))).status === 404, 'hidden_track_denied')
  const empty = await studentGet(publicPath(units[1]))
  requireCase(empty.status === 200 && empty.body.data.items.length === 0, 'legal_empty_directory')
  requireCase((await studentGet(publicPath(units[0], content.tracks[2].id))).status === 404, 'wrong_track_parent_denied')
  const retained = await context.request.get((await adminApi('GET', trackPath(units[1], content.tracks[2].id) + '/playback')).url, { headers: { Range: 'bytes=0-127' } })
  requireCase(retained.status() === 206, 'hidden_published_object_retained')
  await publish(content.tracks[2], true)
  await adminApi('PUT', '/admin/vocabulary-books', { ...content.book, status: false })
  requireCase((await studentGet(publicPath(units[1], content.tracks[2].id))).status === 422, 'disabled_book_denied')
  await adminApi('PUT', '/admin/vocabulary-books', { ...content.book, status: true })
  requireCase((await studentGet(publicPath(units[1], content.tracks[2].id))).status === 200, 'reenabled_book_restored')
  const beforeDisable = (await studentGet(publicPath(units[1], content.tracks[2].id))).body.data
  await audioEnabled(false)
  requireCase((await studentGet(publicPath(units[1], content.tracks[2].id))).status === 503, 'disabled_audio_link_denied')
  requireCase((await studentGet(publicPath(units[1]))).status === 503, 'disabled_audio_catalog_not_empty_success')
  requireCase((await context.request.get(beforeDisable.url, { headers: { Range: 'bytes=0-127' } })).status() === 206, 'already_signed_link_not_revoked_by_switch')
  await audioEnabled(true)
  requireCase((await studentGet(publicPath(units[1], content.tracks[2].id))).status === 200, 'audio_enabled_restored')
  const forbidden = publicPath(units[1], content.tracks[2].id).replace(studentId, '99999999-9999-4999-8999-999999999999')
  requireCase((await studentGet(forbidden)).status === 403, 'unlinked_student_denied')
  cases.visibility_disabled_ownership_restore = true
  cases.published_object_retention = true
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
  try {
    await fault('selected-object-missing')
    const missing = await studentGet(publicPath(units[1], content.tracks[2].id))
    const stillListed = await studentGet(publicPath(units[1]))
    requireCase(missing.status === 503 && missing.body.errorCode === 'TEXTBOOK_AUDIO_UNAVAILABLE', 'real_missing_object_safe_failure')
    requireCase(stillListed.status === 200 && stillListed.body.data.items.length === 1, 'list_not_object_readability')
    await fault('restore')
    requireCase((await studentGet(publicPath(units[1], content.tracks[2].id))).status === 200, 'object_route_restored')
    await fault('storage-outage')
    requireCase((await studentGet(publicPath(units[1], content.tracks[2].id))).status === 503, 'real_outage_safe_failure')
  } finally {
    await fault('restore')
  }
  requireCase((await studentGet(publicPath(units[1], content.tracks[2].id))).status === 200, 'storage_restored')
  cases.missing_object_outage_restore = true
  stage('rapid_change_delayed_genuine_response')
  await learner.getByLabel('单元', { exact: true }).selectOption(units[0].id)
  let releaseOld, oldArrived
  const oldArrival = new Promise(resolve => { oldArrived = resolve })
  const oldGate = new Promise(resolve => { releaseOld = resolve })
  const oldRoute = async route => {
    const actual = await route.fetch({ maxRedirects: 0 })
    requireCase(actual.status() === 200 && (await actual.json()).data.trackId === firstUnitTracks[0].id, 'genuine_delayed_old_response')
    oldArrived()
    await oldGate
    try { await route.fulfill({ response: actual }) } catch { /* The old browser request may already have been aborted. */ }
  }
  await learner.route('**/tracks/' + firstUnitTracks[0].id + '/playback?**', oldRoute)
  await learner.getByRole('button', { name: '播放 ' + firstUnitTracks[0].title, exact: true }).click()
  await oldArrival
  await learner.getByRole('button', { name: '播放 ' + firstUnitTracks[1].title, exact: true }).click()
  await learner.getByRole('heading', { name: firstUnitTracks[1].title, exact: true }).waitFor()
  await learner.waitForFunction(() => window.__textbookNativeAudio.at(-1).readyState >= 2)
  releaseOld()
  await learner.unroute('**/tracks/' + firstUnitTracks[0].id + '/playback?**', oldRoute)
  requireCase(await learner.getByRole('heading', { name: firstUnitTracks[1].title, exact: true }).isVisible(), 'late_old_track_cannot_replace_current')
  cases.rapid_change_delayed_real_response = true
  stage('published_replacement_removal_retention')
  const historical = await adminApi('GET', trackPath(units[1], content.tracks[2].id) + '/playback')
  const current = (await adminApi('GET', trackPath(units[1]))).items.find(track => track.id === content.tracks[2].id)
  content.pendingReplacement = { trackId: current.id, expectedVersion: current.version, operationKey: crypto.randomUUID(), mp3Sha256: fixture.mp3Sha256 }
  await privateWrite('owned-content.json', content)
  const replacement = await adminApi('PUT', trackPath(units[1], current.id) + '/content', undefined, 200,
    { file: { name: 'owned-replacement.mp3', mimeType: 'audio/mpeg', buffer: bytes }, expectedVersion: current.version },
    { 'Idempotency-Key': content.pendingReplacement.operationKey })
  requireCase(replacement.trackId === current.id && replacement.durationSeconds > 0 && replacement.version !== current.version, 'real_conditional_replacement')
  content.completedReplacement = content.pendingReplacement
  delete content.pendingReplacement
  await privateWrite('owned-content.json', content)
  const replaced = (await adminApi('GET', trackPath(units[1]))).items.find(track => track.id === current.id)
  requireCase(replaced.hasFile && !replaced.isAvailable, 'replacement_requires_explicit_publish')
  const latest = await adminApi('GET', trackPath(units[1], current.id) + '/playback')
  requireCase(new URL(historical.url).pathname !== new URL(latest.url).pathname, 'new_immutable_object_on_replacement')
  requireCase((await context.request.get(historical.url, { headers: { Range: 'bytes=0-127' }, maxRedirects: 0 })).status() === 206, 'historical_published_bytes_after_replacement')
  await adminApi('DELETE', trackPath(units[1], current.id) + '?expectedVersion=' + replaced.version)
  requireCase((await studentGet(publicPath(units[1], current.id))).status === 404, 'removed_track_denied')
  requireCase((await context.request.get(latest.url, { headers: { Range: 'bytes=0-127' }, maxRedirects: 0 })).status() === 206, 'published_bytes_after_catalog_removal')
  content.retainedMediaPaths = [new URL(historical.url).pathname, new URL(latest.url).pathname]
  content.removedTrackId = current.id
  await privateWrite('owned-content.json', content)
  cases.replacement_removal_retains_published_objects = true
  stage('mobile_viewport_and_lifecycle')
  await learner.setViewportSize({ width: 390, height: 844 })
  requireCase(await learner.evaluate(() => document.documentElement.scrollWidth <= innerWidth + 1), 'mobile_no_overflow')
  await learner.screenshot({ path: path.join(output, 'student-player-mobile-viewport.png') })
  const currentStudent = learner.getByRole('button', { name: /^当前学生 / })
  const beforeStudent = await currentStudent.getAttribute('aria-label')
  const nextStudentName = fixture.owner + (beforeStudent.endsWith('student 1') ? ' student 2' : ' student 1')
  async function pendingPlayback(track) {
    let release, arrived, delivered
    const arrival = new Promise(resolve => { arrived = resolve })
    const gate = new Promise(resolve => { release = resolve })
    const delivery = new Promise(resolve => { delivered = resolve })
    const pattern = '**/tracks/' + track.id + '/playback?**'
    const handler = async route => {
      const actual = await route.fetch({ maxRedirects: 0 })
      requireCase(actual.status() === 200 && (await actual.json()).data.trackId === track.id, 'genuine_lifecycle_response')
      arrived()
      await gate
      try { await route.fulfill({ response: actual }) } catch { /* Lifecycle cancellation may abort the original request. */ }
      delivered()
    }
    await learner.route(pattern, handler)
    await learner.getByRole('button', { name: '播放 ' + track.title, exact: true }).click()
    await arrival
    return async () => {
      release()
      await delivery
      await learner.unroute(pattern, handler)
      await learner.evaluate(() => new Promise(resolve => requestAnimationFrame(() => requestAnimationFrame(resolve))))
    }
  }
  const releaseBeforeStudentChange = await pendingPlayback(firstUnitTracks[0])
  await currentStudent.click()
  await learner.locator('.student-list .student-card').filter({ has: learner.getByText(nextStudentName, { exact: true }) }).click()
  await learner.getByRole('button', { name: '确认选择', exact: true }).click()
  await learner.getByRole('button', { name: '当前学生 ' + nextStudentName, exact: true }).waitFor()
  await releaseBeforeStudentChange()
  requireCase(await learner.evaluate(() => window.__textbookNativeAudio.every(audio => audio.paused && !audio.getAttribute('src'))), 'student_change_releases_media')
  await learner.getByLabel('教材', { exact: true }).selectOption(bookId)
  await learner.getByLabel('单元', { exact: true }).selectOption(units[0].id)
  await learner.getByRole('button', { name: '播放 ' + firstUnitTracks[1].title, exact: true }).click()
  await learner.waitForFunction(() => window.__textbookNativeAudio.at(-1)?.readyState >= 2)
  const releaseBeforeLogout = await pendingPlayback(firstUnitTracks[0])
  await learner.getByRole('button', { name: '我的', exact: true }).click()
  await learner.getByRole('button', { name: /^退出登录/ }).click()
  await learner.getByRole('button', { name: /登录/ }).first().waitFor()
  await releaseBeforeLogout()
  requireCase(await learner.evaluate(() => !localStorage.getItem('authToken') && !localStorage.getItem('refreshToken')), 'actual_logout_clears_tokens')
  requireCase(await learner.evaluate(() => window.__textbookNativeAudio.every(audio => audio.paused && !audio.getAttribute('src'))), 'logout_releases_media')
  requireCase(await learner.evaluate(() => ![...Object.values(localStorage), ...Object.values(sessionStorage)].some(value => /X-Amz-Signature|X-Amz-Credential/i.test(value))), 'signed_links_not_persisted')
  requireCase(mediaObservations.some(item => item.status === 206) && mediaObservations.every(item => !item.authorization && !item.cookie), 'native_private_media_boundary')
  cases.student_logout_privacy_mobile_viewport = true
  const result = { scope: 'owned_real_deployment', components: fixture.components, browser: context.browser().version(),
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
