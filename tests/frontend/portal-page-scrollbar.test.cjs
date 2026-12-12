// The portal shell scrolls inside <main class="portal-view">; the document itself must never scroll,
// or desktop shows a second, empty scrollbar at the right edge of the window.
const test = require('node:test')
const assert = require('node:assert/strict')
const fs = require('node:fs')
const path = require('node:path')

const shared = path.resolve(__dirname, '../../src/ruoyu.common/frontend/shared')
const read = file => fs.readFileSync(path.join(shared, file), 'utf8')
const rule = (css, selector) => {
  const match = css.match(new RegExp(`(?:^|\\n)\\s*${selector.replace(/[.]/g, '\\.')} \\{([^}]*)\\}`))
  assert.ok(match, `missing ${selector} rule`)
  return match[1]
}

test('the toast live region cannot stretch the document below the scrolled view', () => {
  const live = rule(read('styles/ink-paper.css'), '.global-toast-live')
  assert.match(live, /position: fixed;/, 'an absolute region with no positioned ancestor lands after the scrolled content')
})

test('the landing fills the available space without assuming a fixed header height', () => {
  const landing = rule(read('components/layout/LoginLanding.vue'), '.login-landing')
  assert.match(landing, /flex: 1 0 auto;/)
  assert.doesNotMatch(landing, /(?:min-)?height:.*vh/)
  // portal-login.browser.cjs checks the actual scroll height in both production builds.
})
