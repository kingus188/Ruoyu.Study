const { test } = require('node:test')
const assert = require('node:assert/strict')
const fs = require('node:fs')
const path = require('node:path')

test('the account menu exposes site switching only after checking live dual access', () => {
  const menu = fs.readFileSync(path.resolve(__dirname, '../../src/ruoyu.common/frontend/shared/components/layout/PortalAccountMenu.vue'), 'utf8')
  assert.match(menu, /perform\('profile'\)/)
  assert.match(menu, /perform\('logout'\)/)
  assert.match(menu, /v-if="canSwitch"/)
  assert.match(menu, /readDualPortalAccess\(props.accountId, props.authToken/)
})
