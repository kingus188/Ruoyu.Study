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
  // The underline under the desktop top bar ends at the same edge at both desktop gutters.
  assert.match(shell, /left: var\(--portal-inset\);\s*right: calc\(var\(--portal-inset\) \+ var\(--portal-scrollbar-lane, 0px\)\);/)
  // On a wide window the bar's content keeps to the centred page column, whose width is the same 1120px.
  assert.match(rule(shell, '.portal-shell'), /--portal-column: 1120px;\s*--portal-inset: max\(var\(--portal-gutter\), \(100% - var\(--portal-scrollbar-lane, 0px\) - var\(--portal-column\)\) \/ 2\);/)
  assert.match(shell, /\.portal-topbar \{ min-height: 69px; padding: 0 var\(--portal-inset\); \}/)
  assert.match(rule(read('styles/ink-paper.css'), '.ip-page'), /max-width: 1120px;/)
  // Clipping the bar would cut off that underline, which sits on the bar's bottom border.
  assert.doesNotMatch(rule(shell, '.portal-topbar'), /overflow:/)
})

test('the top bar and the page share one side margin, so the brand and the page start on one line', () => {
  const shell = read('components/layout/PortalShell.vue')
  assert.match(rule(shell, '.portal-shell'), /--portal-gutter: 16px;/)
  assert.match(rule(shell, '.portal-topbar'), /padding: max\(8px, env\(safe-area-inset-top\)\) var\(--portal-gutter\) 8px;/)
  assert.match(rule(shell, '.portal-view'), /--portal-pad-top: 18px;\s*padding: var\(--portal-pad-top\) var\(--portal-gutter\) 26px;/)
  // Every breakpoint moves the shared variable, never one side alone.
  for (const width of ['12px', '22px', '34px', '44px']) {
    assert.match(shell, new RegExp(`\\.portal-shell \\{ --portal-gutter: ${width}; \\}`))
  }
  assert.doesNotMatch(shell, /\.portal-(?:topbar|view) \{[^}]*padding(?:-left|-right|-inline)?: [^;]*\d+px[^;]*\b(?:1[246]|22|34|44)px/)
  // The 日知 phone band bleeds to the screen edges by the same gutter.
  assert.match(read('components/layout/RizhiPageHead.vue'), /margin: -18px calc\(-1 \* var\(--portal-gutter, 14px\)\) 0;/)
})
