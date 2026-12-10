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

test('the desktop login landing fits the view without a one-pixel overflow', () => {
  const shell = read('components/layout/PortalShell.vue')
  const desktop = shell.slice(shell.indexOf('@media (min-width: 1024px)'))
  const topbar = Number(desktop.match(/\.portal-topbar \{ min-height: (\d+)px;/)[1])
  const [, top, , bottom] = desktop.match(/\.portal-view \{ padding: (\d+)px (\d+)px (\d+)px; \}/).map(Number)
  const landing = rule(read('components/layout/LoginLanding.vue'), '.login-landing')
  const offset = Number(landing.match(/min-height: min\(620px, calc\(100dvh - (\d+)px\)\);/)[1])
  assert.ok(offset >= topbar + top + bottom, `landing leaves ${offset}px but the shell takes ${topbar + top + bottom}px`)
})
