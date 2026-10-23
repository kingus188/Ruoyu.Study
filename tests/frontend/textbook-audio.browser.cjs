const assert = require('node:assert/strict'), fs = require('node:fs/promises'), path = require('node:path')
const { chromium } = require('playwright')
const { createFixture } = require('./textbook-audio-fixture.cjs')
const fixture = createFixture(), errors = []
let browser, base, assertions = 0
const check = (value, description) => { assert.ok(value, description); assertions++ }
async function control(values) { await fetch(base + '/__control', { method: 'POST', body: JSON.stringify(values) }) }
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
  }, { students: fixture.students, userInfo: fixture.userInfo })
  await page.goto(base)
  await page.getByRole('button', { name: '日常', exact: true }).click()
  await openListening(page)
  return page
}
async function openListening(page) {
  await page.locator('button.daily-module').filter({ hasText: '听课文' }).click()
  await page.getByLabel('教材', { exact: true }).selectOption(fixture.documents[0].id)
  await node(page, 'Section A').click()
  await page.locator('.audio-track').first().waitFor()
}
const node = (page, name) => page.getByRole('navigation', { name: '课文目录' }).getByRole('button', { name: new RegExp('^' + name + ' ') })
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
  for (const [width, height] of [[360, 800], [390, 844], [1440, 900]]) {
    await control({ reset: true })
    const page = await open(width, height)
    check(await page.locator('.audio-track').count() === 2, 'selected node lists its two recordings')
    check(JSON.stringify(await page.locator('.audio-track strong').allTextContents()) === JSON.stringify(['第一段 · 问候与介绍', '第二段 · 课堂对话']), 'server order, file names without extension')
    check(await page.getByRole('navigation', { name: '课文目录' }).getByText('Unit 1 问候', { exact: true }).count() === 1, 'ancestor shown as a group')
    check(await page.getByRole('tab', { name: '教材录音' }).count() === 0, '背单词 no longer has a textbook audio tab')
    check(await page.locator('button.daily-module[aria-current="true"]').filter({ hasText: '听课文' }).count() === 1, '听课文 is the current live module')
    check(fixture.requests.filter(row => row.path.endsWith('/playback')).length === 0, 'entering does not request or play media')
    check(await page.getByRole('button', { name: '答疑', exact: true }).count() === 1, 'all six main destinations retain AI Tutor')
    await noOverflow(page); await screenshot(page, `textbook-${width}-directory`)
    const decoded = await page.evaluate(async () => {
      const context = new AudioContext()
      try { const bytes = await (await fetch('/api/textbook-audio/nodes/n/audio/a/content?token=fixture-token')).arrayBuffer(), decoded = await context.decodeAudioData(bytes); return { duration: decoded.duration, sampleRate: decoded.sampleRate, channels: decoded.numberOfChannels } }
      finally { await context.close() }
    })
    check(decoded.duration >= 0.49 && decoded.duration < 0.6 && decoded.sampleRate >= 44100 && decoded.channels === 1, 'Chromium decodes the synthetic MP3')
    const first = page.getByRole('button', { name: '播放 第一段 · 问候与介绍', exact: true })
    await first.focus(); await page.keyboard.press('Enter')
    await page.waitForFunction(() => window.__nativeAudio[0]?.readyState >= 1)
    check(await page.evaluate(() => new URL(window.__nativeAudio[0].src).origin === location.origin && window.__nativeAudio[0].crossOrigin === null), 'native media uses the same-origin relay without CORS mode')
    await page.waitForFunction(() => /0:00 \/ 0:0[01]/.test(document.querySelector('.player-time')?.textContent ?? ''))
    await page.getByRole('button', { name: '暂停', exact: true }).click()
    check(await page.evaluate(() => window.__nativeAudio[0] instanceof HTMLAudioElement && window.__nativeAudio[0].paused && window.__nativeAudio[0].duration >= 0.49 && window.__nativeAudio[0].duration < 0.6), 'actual HTMLAudioElement loads and pauses')
    await page.getByLabel('播放进度', { exact: true }).evaluate(input => { input.value = '0.2'; input.dispatchEvent(new Event('input', { bubbles: true })) })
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
    await page.getByRole('button', { name: '播放', exact: true }).click()
    await page.waitForFunction(() => window.__nativeAudio[0].ended)
    check(fixture.requests.filter(row => row.path.endsWith('/playback')).length === 1, 'ended does not automatically advance or renew')
    check(await page.getByRole('button', { name: '上一首', exact: true }).isDisabled(), 'first track has no predecessor')
    await page.getByRole('button', { name: '下一首', exact: true }).click()
    await page.getByRole('heading', { name: '第二段 · 课堂对话', exact: true }).waitFor()
    await page.waitForFunction(() => window.__nativeAudio.length === 2 && window.__nativeAudio[1].readyState >= 1)
    check(await page.evaluate(() => !window.__nativeAudio[0].getAttribute('src') && window.__nativeAudio[0].paused), 'second track releases first native player')
    await page.getByRole('button', { name: '暂停', exact: true }).click()
    await page.getByRole('button', { name: '下一首', exact: true }).click()
    await page.getByRole('heading', { name: '录音 3', exact: true }).waitFor()
    check(await page.locator('.audio-track').count() === 1 && await node(page, 'Section B').getAttribute('aria-pressed') === 'true', 'next crosses to the next node in directory order')
    check(await page.getByRole('button', { name: '下一首', exact: true }).isDisabled(), 'last track has no successor')
    await page.getByRole('button', { name: '上一首', exact: true }).click()
    await page.getByRole('heading', { name: '第二段 · 课堂对话', exact: true }).waitFor()
    check(await page.locator('.audio-track').count() === 2, 'previous returns to the last track of the previous node')
    await page.getByRole('button', { name: '停止', exact: true }).click()
    check(await page.evaluate(() => window.__nativeAudio.every(audio => !audio.getAttribute('src') && audio.paused)), 'stop clears all native media sources')
    await control({ scenario: 'empty' }); await node(page, 'Section B').click()
    await page.getByText('这篇课文暂无录音', { exact: false }).waitFor(); check(await page.locator('.audio-player').count() === 0, 'empty node clears the player')
    await control({ scenario: 'normal' }); await node(page, 'Section A').click(); await page.locator('.audio-track').first().waitFor()
    for (const [scenario, feedback] of [['forbidden', '无权访问'], ['missing', '已下架'], ['failure', '暂时不可用']]) {
      await control({ scenario }); await node(page, 'Section A').click()
      await page.getByRole('alert').waitFor(); check((await page.getByRole('alert').innerText()).includes(feedback), `honest ${scenario} feedback`)
      check(await page.getByText('这篇课文暂无录音', { exact: false }).count() === 0, 'failure is not an empty success')
      await control({ scenario: 'normal' }); await page.getByRole('button', { name: '重试目录', exact: true }).click(); await page.locator('.audio-track').first().waitFor()
    }
    await control({ scenario: 'expired' }); const before = fixture.requests.filter(row => row.path.endsWith('/playback')).length
    await first.click(); await page.getByText('课文录音暂时不可用，请重试', { exact: true }).waitFor()
    check(fixture.requests.filter(row => row.path.endsWith('/playback')).length === before + 2, 'expired link gets exactly one renewal')
    await control({ scenario: 'normal', linkDelay: 250 }); await first.click()
    await page.getByRole('button', { name: '我的', exact: true }).click()
    await page.waitForTimeout(350)
    check(await page.locator('.audio-player').count() === 0 && await page.evaluate(() => window.__nativeAudio.every(audio => !audio.getAttribute('src'))), 'leaving aborts a delayed link and releases all players')
    check(await page.evaluate(() => [...Object.values(localStorage), ...Object.values(sessionStorage)].every(value => !value.includes('fixture-token') && !value.includes('expiresAt'))), 'media links never enter browser storage')
    await control({ linkDelay: 0 }); await page.getByRole('button', { name: '日常', exact: true }).click(); await openListening(page); await first.click()
    await page.locator('.student-switch').click(); await page.locator('.student-card').filter({ hasText: '验收学生乙' }).click(); await page.locator('.confirm-btn').click()
    await page.waitForFunction(() => document.querySelector('.audio-selection select')?.value === '')
    check(await page.locator('.audio-player').count() === 0 && await page.evaluate(() => window.__nativeAudio.every(audio => !audio.getAttribute('src'))), 'student switch clears native media and selection')
    await page.getByRole('button', { name: '我的', exact: true }).click(); await page.getByRole('button', { name: /退出登录/ }).click()
    check(await page.locator('.textbook-audio').count() === 0, 'logout unmounts textbook audio')
    check(fixture.media.length > 0 && fixture.media.every(row => !row.authorization && !row.cookie && row.token), 'native media requests carry only the token, no Portal authorization or identity cookie')
    await page.close()
  }
  check(errors.length === 0, errors.join('\n'))
  console.log(`Textbook audio: 3 real Chromium viewport flows, ${assertions} assertions; native MP3 decode/play/pause/seek/speed/loop, no unhandled browser errors.`)
})().catch(error => { console.error(error); process.exitCode = 1 }).finally(async () => { if (browser) await browser.close(); fixture.server.closeAllConnections(); fixture.server.close() })
