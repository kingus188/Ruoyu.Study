// The MCP consent page reads a 12-character pairing code however the assistant's message formats it.
const { test } = require('node:test')
const assert = require('node:assert/strict')
const fs = require('node:fs')
const path = require('node:path')
const { stripTypeScriptTypes } = require('node:module')
const source = fs.readFileSync(path.resolve(__dirname, '../../src/user_portal/frontend/src/utils/pairingCode.ts'), 'utf8')
const load = () => import('data:text/javascript,' + encodeURIComponent(stripTypeScriptTypes(source)))

test('typed text keeps only hexadecimal characters, in upper case and at most twelve', async () => {
  const { cleanPairingCode } = await load()
  assert.equal(cleanPairingCode('a1b2-c3d4 e5f6'), 'A1B2C3D4E5F6')
  assert.equal(cleanPairingCode('Ａ１ｂ２'), 'A1B2', 'full-width input')
  assert.equal(cleanPairingCode('xyzg'), '')
  assert.equal(cleanPairingCode('A1B2C3D4E5F6789'), 'A1B2C3D4E5F6')
})

test('the code is shown in groups of four without a trailing space', async () => {
  const { formatPairingCode } = await load()
  assert.deepEqual(['', 'A1B2', 'A1B2C', 'A1B2C3D4E5F6'].map(formatPairingCode), ['', 'A1B2', 'A1B2 C', 'A1B2 C3D4 E5F6'])
})

test('a pasted message yields its code and never borrows letters from other words', async () => {
  const { findPairingCode } = await load()
  assert.equal(findPairingCode('配对码：a1b2c3d4e5f6，5 分钟内有效'), 'A1B2C3D4E5F6')
  assert.equal(findPairingCode('Your code: A1B2-C3D4-E5F6.'), 'A1B2C3D4E5F6')
  assert.equal(findPairingCode('code: A1B2C3 D4E5F6'), 'A1B2C3D4E5F6')
  assert.equal(findPairingCode('code: A1B-2C3-D4E-5F6'), 'A1B2C3D4E5F6')
  assert.equal(findPairingCode('code: A1B2–C3D4–E5F6'), 'A1B2C3D4E5F6', 'an en dash')
  assert.equal(findPairingCode('face A1B2 C3D4 E5F6'), 'A1B2C3D4E5F6', 'a word of four hex letters')
  assert.equal(findPairingCode('2026 1226 1530 A1B2C3D4E5F6'), 'A1B2C3D4E5F6', 'an unbroken code wins')
  assert.equal(findPairingCode('A1B2 C3D4 E5F6 5 分钟内有效'), 'A1B2C3D4E5F6')
  assert.equal(findPairingCode('deadbeef'), '')
  assert.equal(findPairingCode('A1B2C3D4E5F6A7'), '', 'a longer token is not a pairing code')
})
