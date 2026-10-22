// The product brand is shown in full in every portal layout.
const test = require('node:test')
const assert = require('node:assert/strict')
const fs = require('node:fs')
const path = require('node:path')

const shell = fs.readFileSync(path.resolve(__dirname, '../../src/ruoyu.common/frontend/shared/components/layout/PortalShell.vue'), 'utf8')

test('the rail and the narrow-screen top bar both show the full brand name', () => {
  assert.match(shell, /<b>若愚智库<\/b>/)
  assert.match(shell, /<span class="topbar-brand-name">若愚智库<\/span>/)
  assert.doesNotMatch(shell, />若愚<\//, 'no shortened brand text remains')
})

test('the top bar brand never wraps or shrinks', () => {
  const rule = shell.match(/\.topbar-brand-name \{[^}]*\}/)[0]
  assert.match(rule, /white-space: nowrap/)
  assert.match(shell.match(/\.topbar-brand \{[^}]*\}/)[0], /flex: none/)
})
