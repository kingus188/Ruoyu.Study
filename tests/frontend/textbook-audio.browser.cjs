const assert = require('node:assert/strict'), fs = require('node:fs/promises'), path = require('node:path')
const { chromium } = require('playwright')
const { createFixture } = require('./textbook-audio-fixture.cjs')
const fixture = createFixture(), errors = []
let browser, base, assertions = 0
const check = (value, description) => { assert.ok(value, description); assertions++ }
async function control(values) { await fetch(base + '/__control', { method: 'POST', body: JSON.stringify(values) }) }
// Continuous playback runs the whole Unit queue, wrapping from its last recording to its first.
const firstRecording = '第一段 · 问候与介绍', secondRecording = '第二段 · 课堂对话', lastRecording = '录音 3'
const links = () => fixture.requests.filter(row => row.path.endsWith('/playback')).length
const recordingIds = () => fixture.requests.filter(row => row.path.endsWith('/playback')).map(row => row.path.split('/')[6])
// Content-relay requests for the fixture's own recordings (the AudioContext decode probe uses /audio/a/).
const contentRequests = () => fixture.media.filter(row => row.path.endsWith('/content') && row.token && row.audioId !== 'a')
async function waitForContent(predicate) {
  const deadline = Date.now() + 15_000
  while (Date.now() < deadline) {
    const rows = contentRequests()
    if (predicate(rows)) return rows
    await new Promise(resolve => setTimeout(resolve, 25))
  }
  throw new Error('timed out waiting for content requests ' + JSON.stringify(fixture.media))
}
const sourceLog = page => page.evaluate(() => window.__audioSrcLog ?? [])
const finishedText = '这篇课文的录音已全部播完'
async function open(width, height) {
  const page = await browser.newPage({ viewport: { width, height } })
  page.on('pageerror', error => errors.push(error.message))
  await page.addInitScript(({ students, userInfo }) => {
    const token = `eyJhbGciOiJub25lIn0.${btoa(JSON.stringify({ sub: 'fixture-account', exp: 4102444800 }))}.fixture`
    localStorage.setItem('authToken', token); localStorage.setItem('userData', JSON.stringify({ userInfo, students, hasStudent: true }))
    // Keep the real native media elements inspectable; no play/events/decoding substitute.
    const NativeAudio = window.Audio
    window.__nativeAudio = []
    window.Audio = function () { const audio = new NativeAudio(); window.__nativeAudio.push(audio); return audio }
    window.Audio.prototype = NativeAudio.prototype
    // Remember every source handed to the shared element so the buffered blob: switches can be proven afterwards.
    window.__audioSrcLog = []
    const recordSource = () => {
      const audio = window.__nativeAudio.at(-1)
      if (audio && audio.src && !audio.src.startsWith('data:')) {
        const last = window.__audioSrcLog.at(-1)
        if (!last || last.src !== audio.src) window.__audioSrcLog.push({ src: audio.src, at: Date.now(), blob: audio.src.startsWith('blob:') })
      }
      requestAnimationFrame(recordSource)
    }
    requestAnimationFrame(recordSource)
  }, { students: fixture.students, userInfo: fixture.userInfo })
  await page.goto(base)
  await page.getByRole('button', { name: '日常', exact: true }).click()
  await openListening(page)
  return page
}
async function openListening(page) {
  await page.locator('button.daily-module').filter({ hasText: '听课文' }).click()
  // A remembered lesson may already be open; the picker then sits behind 更换.
  await page.locator('.book-card, .outline-summary').first().waitFor()
  const reopen = page.getByRole('button', { name: '更换', exact: true })
  if (await reopen.isVisible()) await reopen.click()
  await page.locator(`.book-card[data-document-id="${fixture.documents[0].id}"]`).click()
  await page.getByRole('navigation', { name: '课文目录' }).waitFor()
}
// DOM lookup: the folded picker is hidden from the accessibility tree but keeps its state.
// Matched by the node path in its title: a top-level name, or the last path segment of a deeper node.
const node = (page, name) => page.locator(`.lesson-picker .lesson-node[title="${name}"], .lesson-picker .lesson-node[title$="> ${name}"]`)
// The picker folds into the current-lesson line after a choice; reopen it the way a student would.
async function choose(page, name) {
  const reopen = page.getByRole('button', { name: '更换', exact: true })
  if (await reopen.isVisible()) await reopen.click()
  await node(page, name).click()
}
// The player heading names the recording that is loading or playing; wait for a specific recording.
async function waitHeading(page, text) {
  await page.waitForFunction(value => (document.querySelector('.player-title h3')?.textContent ?? '').includes(value), text)
}
// A continuous Unit run is one loop: wait until the last recording played, then until the first plays again.
async function waitUnitWrap(page) {
  await waitHeading(page, lastRecording)
  await waitHeading(page, firstRecording)
}
async function noOverflow(page) {
  check(await page.evaluate(() => document.documentElement.scrollWidth <= innerWidth + 1 && document.querySelector('.portal-view').scrollWidth <= document.querySelector('.portal-view').clientWidth + 1), 'no document/content horizontal overflow')
}
async function screenshot(page, name) {
  if (!process.env.TEXTBOOK_AUDIO_SCREENSHOT_DIR) return
  await fs.mkdir(process.env.TEXTBOOK_AUDIO_SCREENSHOT_DIR, { recursive: true })
  await page.screenshot({ path: path.join(process.env.TEXTBOOK_AUDIO_SCREENSHOT_DIR, name + '.png'), animations: 'disabled' })
}
(async () => {
  await new Promise(resolve => fixture.server.listen(0, '127.0.0.1', resolve)); base = `http://127.0.0.1:${fixture.server.address().port}`
  browser = await chromium.launch({ headless: true })
  const unit = fixture.structure[0], [sectionA, sectionB] = unit.children
  for (const [width, height] of [[360, 800], [390, 844], [1440, 900]]) {
    await control({ reset: true })
    const page = await open(width, height), phone = width < 768
    check(await node(page, 'Unit 1 问候').count() === 1 && (await node(page, 'Unit 1 问候').innerText()).includes('3 条'), 'a Unit is selectable and counts its Sections')
    check(await page.getByRole('tab', { name: '教材录音' }).count() === 0, '背单词 no longer has a textbook audio tab')
    check(await page.locator('button.daily-module[aria-current="true"]').filter({ hasText: '听课文' }).count() === 1, '听课文 is the current live module')
    check(links() === 0, 'choosing a textbook does not request or play media')
    check(await page.getByRole('button', { name: '答疑', exact: true }).count() === 1, 'all six main destinations retain AI Tutor')
    const calendar = page.getByRole('region', { name: '听课文日历', exact: true })
    await calendar.locator('.summary-total b').getByText('1', { exact: true }).waitFor()
    check(await calendar.locator('[aria-expanded="false"]').count() === 1 && await calendar.locator('.days').count() === 0, 'student listening calendar starts folded')
    check(!fixture.requests.some(row => row.path.includes('/listening-days/')), 'folded summary does not read daily details')
    await noOverflow(page); await screenshot(page, `textbook-${width}-summary`)
    await calendar.getByRole('button', { name: /查看日历/ }).click()
    await calendar.getByRole('button', { name: /^2026-10-27 / }).click()
    await calendar.locator('li').first().waitFor()
    check(await calendar.locator('li').count() === 2, 'calendar detail preserves separate repeated passes')
    check((await calendar.innerText()).includes('已打卡'), 'calendar displays the server check-in result')
    await calendar.getByRole('button', { name: /^2026-10-26 / }).click()
    await calendar.getByRole('region', { name: '每日听课文明细' }).getByText('暂无统计数据', { exact: true }).waitFor()
    check((await calendar.innerText()).includes('暂无统计数据'), 'legacy dates do not appear as zero or missed check-ins')
    await noOverflow(page); await screenshot(page, `textbook-${width}-calendar`)
    await calendar.getByRole('button', { name: /收起日历/ }).click()
    await noOverflow(page); await screenshot(page, `textbook-${width}-directory`)
    const decoded = await page.evaluate(async () => {
      const context = new AudioContext()
      try { const bytes = await (await fetch('/api/textbook-audio/nodes/n/audio/a/content?token=fixture-token')).arrayBuffer(), decoded = await context.decodeAudioData(bytes); return { duration: decoded.duration, sampleRate: decoded.sampleRate, channels: decoded.numberOfChannels } }
      finally { await context.close() }
    })
    check(decoded.duration >= 0.49 && decoded.duration < 0.6 && decoded.sampleRate >= 44100 && decoded.channels === 1, 'Chromium decodes the synthetic MP3')

    // Selecting a Section plays the whole enclosing Unit from that Section's first recording, then loops.
    await choose(page, 'Section A')
    await waitHeading(page, firstRecording)
    await page.locator('.audio-track').first().waitFor()
    check(await page.locator('.audio-track').count() === 3, 'a Section lists all three recordings of its Unit')
    check(JSON.stringify(await page.locator('.audio-track strong').allTextContents()) === JSON.stringify([firstRecording, secondRecording, lastRecording]), 'server order, file names without extension')
    check(JSON.stringify(await page.locator('.track-copy small').allTextContents()) === JSON.stringify(['Section A', 'Section A', 'Section B']), 'Unit rows name the Section of each recording')
    await waitUnitWrap(page)
    // Freeze the loop right after the wrap so the row, picker and summary assertions read a stable state.
    await page.getByRole('button', { name: '暂停', exact: true }).click()
    await page.waitForFunction(() => window.__nativeAudio.at(-1).paused)
    check(await page.getByText(finishedText, { exact: true }).count() === 0, 'a continuous Unit loop never reports that the recordings are finished')
    check(await page.locator('.audio-track.selected strong').innerText() === firstRecording, 'the loop wraps from the last Unit recording to the first')
    check(await node(page, 'Section A').getAttribute('aria-pressed') === 'true', 'the picker highlights the Section of the playing recording')
    check(await page.locator('.audio-track').count() === 3, 'the playlist keeps the whole Unit while it loops')
    check(await page.evaluate(() => window.__nativeAudio.length === 1 && new URL(window.__nativeAudio[0].src).origin === location.origin && window.__nativeAudio[0].crossOrigin === null), 'one shared native element plays every recording through the same-origin relay')
    const sectionIds = recordingIds().slice(0, 3)
    check(new Set(sectionIds).size === 3 && recordingIds().every(id => sectionIds.includes(id)), 'continuous playback requests only the three recordings of the Unit')
    // Buffered playback: the next recording's bytes are downloaded while the previous one plays, and every
    // automatic switch hands the shared element a local blob: URL instead of a fresh network URL.
    await page.waitForFunction(() => (window.__audioSrcLog ?? []).filter(entry => entry.blob).length >= 3)
    const content = await waitForContent(rows => rows.some(row => row.dest === 'audio') && new Set(rows.map(row => row.audioId)).size === 3)
    const streamed = content.filter(row => row.dest === 'audio'), buffered = content.filter(row => row.dest !== 'audio')
    const srcLog = await sourceLog(page), firstBlobAt = srcLog.find(entry => entry.blob)?.at ?? Infinity
    check(streamed.length >= 1 && streamed.every(row => row.audioId === sectionIds[0]), `the first recording is streamed by the native element ${JSON.stringify(content)}`)
    check(streamed.every(row => row.token && !row.authorization && !row.cookie), 'the native media request keeps the anonymous token contract')
    check(buffered.some(row => row.audioId === sectionIds[1] && row.token && !row.authorization && !row.cookie),
      `the next recording is fetched into page memory without Portal identity ${JSON.stringify(buffered)}`)
    check(srcLog.length > 0 && !srcLog[0].blob && srcLog[0].src.includes(`/audio/${sectionIds[0]}/content`), 'the first recording starts from its same-origin content link')
    check(buffered.some(row => row.audioId === sectionIds[1] && row.at <= firstBlobAt), 'the second recording was downloaded while the first one was still playing')
    check(srcLog.slice(1).every(entry => entry.blob) && srcLog.filter(entry => entry.blob).length >= 3, `every automatic switch played a blob: object URL ${JSON.stringify(srcLog)}`)
    check(await page.evaluate(() => (window.__nativeAudio[0]?.src ?? '').startsWith('blob:')), 'the wrapped recording plays from page memory')
    check(new Set(content.map(row => row.audioId)).size === 3, 'each recording of the Unit is downloaded during one loop')
    check(await page.locator('.outline-summary').isVisible() && !(await page.locator('.audio-picker').isVisible())
      && (await page.locator('.summary-copy').innerText()).includes('Unit 1 问候 > Section A'), 'the picker folds into the current-lesson line')
    if (phone) {
      const layout = await page.evaluate(() => {
        const view = document.querySelector('.portal-view').getBoundingClientRect(), player = document.querySelector('.audio-player').getBoundingClientRect(), first = document.querySelector('.audio-track').getBoundingClientRect()
        return { firstVisible: first.top >= view.top && first.bottom <= player.top, playerVisible: player.top >= view.top && player.bottom <= view.bottom + 1, sticky: getComputedStyle(document.querySelector('.audio-player')).position === 'sticky' }
      })
      check(layout.firstVisible && layout.playerVisible && layout.sticky, `the playlist and the bottom-docked player are on screen ${JSON.stringify(layout)}`)
    }
    // Listening reports are per recording and scoped to the Unit, never to the Section that owns it.
    for (let wait = 0; wait < 100 && new Set(fixture.listening.filter(row => row.completed).map(row => row.audioId)).size < 3; wait++) await page.waitForTimeout(50)
    const completed = new Map(fixture.listening.filter(row => row.completed).map(row => [row.audioId, row]))
    check(completed.size === 3 && sectionIds.every(id => completed.has(id)), 'each played recording reports one completed pass')
    check([...completed.values()].every(row => row.authorization && row.studentId === fixture.students[0].id && row.scopeNodeId === unit.id
      && row.listenedMs > 0 && row.listenedMs <= 1500 && row.durationMs > 0), `each pass reports actual listening scoped to the Unit ${JSON.stringify([...completed.values()])}`)
    check(completed.get(sectionIds[0]).nodeId === sectionA.id && completed.get(sectionIds[1]).nodeId === sectionA.id
      && completed.get(sectionIds[2]).nodeId === sectionB.id, 'the report nodeId names the Section of each recording')
    check(new Set([...completed.values()].map(row => row.visitId)).size === 1, 'one visit covers the whole Unit run')
    await noOverflow(page); await screenshot(page, `textbook-${width}-continuous`)

    // Manual mode: with continuous playback off, recordings play one at a time; next/previous wrap inside the Unit.
    await page.getByLabel('自动连播', { exact: true }).uncheck()
    await page.getByRole('button', { name: '停止', exact: true }).click()
    const first = page.getByRole('button', { name: '播放 ' + firstRecording, exact: true })
    await first.focus(); await page.keyboard.press('Enter')
    await page.waitForFunction(() => window.__nativeAudio[0]?.readyState >= 1 && /问候与介绍/.test(document.querySelector('.player-title h3')?.textContent ?? ''))
    await page.getByRole('button', { name: '暂停', exact: true }).click()
    check(await page.evaluate(() => window.__nativeAudio[0] instanceof HTMLAudioElement && window.__nativeAudio[0].paused && window.__nativeAudio[0].duration >= 0.49 && window.__nativeAudio[0].duration < 0.6), 'actual HTMLAudioElement loads and pauses')
    await page.getByLabel('播放进度', { exact: true }).evaluate(input => { input.value = '0.2'; input.dispatchEvent(new Event('input', { bubbles: true })) })
    const skipBack = page.getByRole('button', { name: '后退 10 秒' })
    const skipAhead = page.getByRole('button', { name: '前进 10 秒' })
    await skipBack.click()
    check(await skipBack.isDisabled() && await page.evaluate(() => window.__nativeAudio[0].currentTime === 0), 'rewind stops at the start')
    await skipAhead.click()
    check(await skipAhead.isDisabled() && await page.evaluate(() => {
      const audio = window.__nativeAudio[0]
      return audio.paused && Math.abs(audio.duration - audio.currentTime) < 0.01
    }), 'forward stops at the end of a short recording while paused')
    await page.getByLabel('播放进度', { exact: true }).evaluate(input => { input.value = '0.2'; input.dispatchEvent(new Event('input', { bubbles: true })) })
    const beforePicker = links()
    await page.getByRole('button', { name: '更换', exact: true }).click()
    await page.getByRole('button', { name: '收起目录', exact: true }).click()
    check(await page.locator('.outline-summary').isVisible() && links() === beforePicker, 'closing the picker preserves the recording')
    await page.getByLabel('速度', { exact: true }).selectOption('1.5')
    await page.getByLabel('单曲循环', { exact: true }).check()
    check(await page.evaluate(() => Math.abs(window.__nativeAudio[0].currentTime - 0.2) < 0.08 && window.__nativeAudio[0].playbackRate === 1.5 && window.__nativeAudio[0].loop), 'seek, speed and loop are native media properties')
    await page.getByRole('button', { name: '播放', exact: true }).click()
    await page.waitForFunction(() => !window.__nativeAudio[0].paused)
    await page.waitForFunction(() => document.querySelector('.player-status')?.textContent === '播放中')
    check(await page.locator('.player-status').innerText() === '播放中', 'successful native play is reflected')
    await page.getByRole('button', { name: '暂停', exact: true }).click()
    await noOverflow(page); await screenshot(page, `textbook-${width}-player`)
    await page.getByLabel('单曲循环', { exact: true }).uncheck()
    const manual = links()
    await page.getByRole('button', { name: '播放', exact: true }).click()
    await page.waitForFunction(() => window.__nativeAudio[0].ended)
    check(links() === manual, 'with continuous playback off, ended does not advance or renew')
    // The manual controls walk the same Unit queue and wrap at both ends.
    await page.getByRole('button', { name: '上一首', exact: true }).click()
    await waitHeading(page, lastRecording)
    check(await node(page, 'Section B').getAttribute('aria-pressed') === 'true', 'previous wraps from the first Unit recording to its last')
    await page.getByRole('button', { name: '下一首', exact: true }).click()
    await waitHeading(page, firstRecording)
    await page.getByRole('button', { name: '下一首', exact: true }).click()
    await waitHeading(page, secondRecording)
    await page.getByRole('button', { name: '下一首', exact: true }).click()
    await waitHeading(page, lastRecording)
    check(await node(page, 'Section B').getAttribute('aria-pressed') === 'true', 'next crosses from Section A into Section B inside the Unit')
    await page.getByRole('button', { name: '下一首', exact: true }).click()
    await waitHeading(page, firstRecording)
    check(await page.locator('.audio-track').count() === 3, 'next wraps from the last Unit recording to the first')
    await page.getByRole('button', { name: '停止', exact: true }).click()
    check(await page.evaluate(() => window.__nativeAudio.every(audio => !audio.getAttribute('src') && audio.paused)), 'stop clears the native media source')

    // A Unit selection plays the same queue and loops it too.
    await page.getByLabel('自动连播', { exact: true }).check()
    if (phone) {
      // Record scroll requests so a Unit choice (which owns no audio itself) must actively scroll the folded line.
      await page.evaluate(() => {
        window.__scrollRequests = []
        const original = Element.prototype.scrollIntoView
        Element.prototype.scrollIntoView = function (...args) {
          window.__scrollRequests.push(String(this.className || this.tagName))
          return original.apply(this, args)
        }
      })
    }
    const beforeUnit = links(), unitMediaAt = Date.now()
    await choose(page, 'Unit 1 问候')
    await waitHeading(page, firstRecording)
    await page.locator('.audio-track').first().waitFor()
    check(await page.locator('.audio-track').count() === 3, 'a Unit starts all three recordings of its Sections')
    check(JSON.stringify(await page.locator('.track-copy small').allTextContents()) === JSON.stringify(['Section A', 'Section A', 'Section B']), 'Unit rows name the Section of each recording')
    await waitUnitWrap(page)
    await page.getByRole('button', { name: '暂停', exact: true }).click()
    await page.waitForFunction(() => window.__nativeAudio.at(-1).paused)
    check(await page.locator('.audio-track.selected strong').innerText() === firstRecording, 'a Unit run wraps instead of stopping')
    check(links() >= beforeUnit + 3, 'a Unit run requests each of its recordings and prefetches the wrap target')
    check(await page.getByText(finishedText, { exact: true }).count() === 0, 'a continuous Unit run never reports that the recordings are finished')
    await page.waitForFunction(since => (window.__audioSrcLog ?? []).filter(entry => entry.at >= since && entry.blob).length >= 3, unitMediaAt)
    const unitContent = contentRequests().filter(row => row.at >= unitMediaAt)
    check(new Set(unitContent.filter(row => row.dest !== 'audio').map(row => row.audioId)).size === 3,
      `every later recording of the Unit is downloaded as a prefetch, not streamed by the native element ${JSON.stringify(unitContent)}`)
    check(await page.evaluate(() => (window.__nativeAudio.at(-1)?.src ?? '').startsWith('blob:')), 'a Unit run switches through page memory instead of the network')
    if (phone)
      check(await page.evaluate(() => (window.__scrollRequests ?? []).some(name => name.includes('outline-summary'))),
        'a phone Unit choice scrolls the folded Unit summary into view')
    // Reopening the picker keeps it open while playback advances across nodes.
    await page.getByRole('button', { name: '更换', exact: true }).click()
    check(await page.locator('.audio-picker').isVisible(), '更换 reopens the picker')
    await page.getByRole('button', { name: '播放', exact: true }).click()
    await waitHeading(page, lastRecording)
    check(await page.locator('.audio-picker').isVisible(), 'a playback advance across Sections does not fold a reopened picker')
    // Leaving and coming back reopens the remembered Unit and keeps it looping without another choice.
    const beforeResume = links(), resumeMediaAt = Date.now()
    await page.getByRole('button', { name: '我的', exact: true }).click()
    await page.getByRole('button', { name: '日常', exact: true }).click()
    await page.locator('.outline-summary').waitFor()
    await waitHeading(page, firstRecording)
    await waitUnitWrap(page)
    await page.getByRole('button', { name: '暂停', exact: true }).click()
    await page.waitForFunction(() => window.__nativeAudio.at(-1).paused)
    check(links() >= beforeResume + 3, 'returning resumes and keeps playing the remembered Unit')
    await page.waitForFunction(since => (window.__audioSrcLog ?? []).filter(entry => entry.at >= since && entry.blob).length >= 3, resumeMediaAt)
    const resumedContent = contentRequests().filter(row => row.at >= resumeMediaAt)
    check(new Set(resumedContent.filter(row => row.dest !== 'audio').map(row => row.audioId)).size === 3, 'a resumed Unit run downloads its later recordings as well')
    check(await page.evaluate(() => (window.__nativeAudio.at(-1)?.src ?? '').startsWith('blob:')), 'a resumed Unit run continues through page memory')
    check((await page.locator('.summary-copy').innerText()).includes('Unit 1 问候'), 'the remembered Unit reopens in the current-lesson line')
    check(await page.getByText(finishedText, { exact: true }).count() === 0, 'a resumed Unit run keeps looping')
    check(await page.evaluate(() => Object.entries(localStorage).some(([key, value]) => key.startsWith('textbookAudio:lastChoice:') && !value.includes('token'))), 'only the choice, never a link, is stored')
    await page.getByLabel('自动连播', { exact: true }).uncheck()

    await control({ scenario: 'empty' }); await choose(page, 'Section B')
    await page.getByText('这篇课文暂无录音', { exact: false }).waitFor(); check(await page.locator('.audio-player').count() === 0, 'empty node clears the player')
    await control({ scenario: 'normal' }); await choose(page, 'Section A'); await page.locator('.audio-track').first().waitFor()
    for (const [scenario, feedback] of [['forbidden', '无权访问'], ['missing', '已下架'], ['failure', '暂时不可用']]) {
      await control({ scenario }); await choose(page, 'Section A')
      await page.getByRole('alert').waitFor(); check((await page.getByRole('alert').innerText()).includes(feedback), `honest ${scenario} feedback`)
      check(await page.getByText('这篇课文暂无录音', { exact: false }).count() === 0, 'failure is not an empty success')
      await control({ scenario: 'normal' }); await page.getByRole('button', { name: '重试目录', exact: true }).click(); await page.locator('.audio-track').first().waitFor()
    }
    await control({ scenario: 'expired' }); const before = links()
    await first.click(); await page.getByText('课文录音暂时不可用，请重试', { exact: true }).waitFor()
    check(links() === before + 2, 'expired link gets exactly one renewal')
    await control({ scenario: 'normal', linkDelay: 250 }); await first.click()
    await page.getByRole('button', { name: '我的', exact: true }).click()
    await page.waitForTimeout(350)
    check(await page.locator('.audio-player').count() === 0 && await page.evaluate(() => window.__nativeAudio.every(audio => !audio.getAttribute('src'))), 'leaving aborts a delayed link and releases the player')
    check(await page.evaluate(() => [...Object.values(localStorage), ...Object.values(sessionStorage)].every(value => !value.includes('fixture-token') && !value.includes('expiresAt'))), 'media links never enter browser storage')
    await control({ linkDelay: 0 }); await page.getByRole('button', { name: '日常', exact: true }).click(); await openListening(page); await choose(page, 'Section A')
    await page.locator('.student-switch').click(); await page.locator('.student-card').filter({ hasText: '验收学生乙' }).click(); await page.locator('.confirm-btn').click()
    await page.waitForFunction(() => document.querySelector('.book-card') && !document.querySelector('.book-card[aria-checked="true"]') && !document.querySelector('.outline-summary'))
    check(await page.locator('.audio-player').count() === 0 && await page.evaluate(() => window.__nativeAudio.every(audio => !audio.getAttribute('src') || audio.src.startsWith('data:'))), 'student switch clears native media and selection')
    await page.getByRole('button', { name: '我的', exact: true }).click(); await page.getByRole('button', { name: /退出登录/ }).click()
    check(await page.locator('.textbook-audio').count() === 0, 'logout unmounts textbook audio')
    check(fixture.media.length > 0 && fixture.media.every(row => !row.authorization && !row.cookie && row.token), 'native media requests carry only the token, no Portal authorization or identity cookie')
    await page.close()
  }
  check(errors.length === 0, errors.join('\n'))
  console.log(`Textbook audio: 3 real Chromium viewport flows, ${assertions} assertions; native MP3 decode, buffered blob: switches with no network at the boundary, continuous Unit loop from a Section and a Unit, wrap and listening reports, phone layout, manual play/pause/seek/speed/loop, next/previous wrap, no unhandled browser errors.`)
})().catch(error => { console.error(error); process.exitCode = 1 }).finally(async () => { if (browser) await browser.close(); fixture.server.closeAllConnections(); fixture.server.close() })
