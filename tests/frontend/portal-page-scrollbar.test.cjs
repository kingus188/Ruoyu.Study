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

test('the page column keeps its scrollbar lane, so switching between short and long pages does not shift it', () => {
  const shell = read('components/layout/PortalShell.vue')
  assert.match(rule(shell, '.portal-view'), /scrollbar-gutter: stable;/)
  // The landing art runs to the window edge, so it leaves no empty lane beside it.
  assert.match(rule(shell, '.portal-view.portal-view--bare'), /scrollbar-gutter: auto;/)
})

test('the top bar mirrors the measured scrollbar lane, so the account button ends with the page column', () => {
  const shell = read('components/layout/PortalShell.vue')
  assert.match(shell, /class="portal-shell"[^>]*:style="\{ '--portal-scrollbar-lane': `\$\{scrollbarLane\}px` \}"/)
  assert.match(shell, /scrollbarLane\.value = view\.value \? Math\.max\(0, view\.value\.offsetWidth - view\.value\.clientWidth\) : 0/)
  assert.match(shell, /new ResizeObserver\(measureScrollbarLane\)/)
  assert.match(shell, /laneObserver\?\.disconnect\(\)/)
  assert.match(rule(shell, '.topbar-account'), /margin-right: var\(--portal-scrollbar-lane, 0px\);/)
  // The underline under the desktop top bar ends at the same edge at both desktop paddings.
  assert.match(shell, /right: calc\(34px \+ var\(--portal-scrollbar-lane, 0px\)\);/)
  assert.match(shell, /\.portal-topbar::after \{ left: 44px; right: calc\(44px \+ var\(--portal-scrollbar-lane, 0px\)\); \}/)
  // Clipping the bar would cut off that underline, which sits on the bar's bottom border.
  assert.doesNotMatch(rule(shell, '.portal-topbar'), /overflow:/)
})
