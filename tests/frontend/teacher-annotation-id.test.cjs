const { test } = require('node:test')
const assert = require('node:assert/strict')
const fs = require('node:fs')
const path = require('node:path')
const vm = require('node:vm')
const { createRequire } = require('node:module')
const root = path.resolve(__dirname, '../..')
const req = createRequire(path.join(root, 'src/teacher_portal/frontend/package.json'))
const ts = req('typescript')

function loadWithCrypto(cryptoValue) {
  const source = fs.readFileSync(path.join(root, 'src/ruoyu.common/frontend/shared/utils/homeworkAnnotation.ts'), 'utf8')
  const code = ts.transpileModule(source, {
    compilerOptions: { module: ts.ModuleKind.CommonJS, target: ts.ScriptTarget.ES2022 },
  }).outputText
  const context = vm.createContext({ exports: {}, Date, Math, Uint8Array, crypto: cryptoValue })
  vm.runInContext(`(function (exports) { ${code}\n })(exports)`, context)
  return context.exports
}

test('annotation IDs work without crypto.randomUUID on plain-HTTP deployments', () => {
  const exports = loadWithCrypto({
    getRandomValues: bytes => {
      for (let i = 0; i < bytes.length; i++) bytes[i] = i
      return bytes
    },
  })
  const id = exports.newAnnotationId()
  assert.match(id, /^[0-9a-f]{8}-[0-9a-f]{4}-4[0-9a-f]{3}-[89ab][0-9a-f]{3}-[0-9a-f]{12}$/)
})

test('annotation IDs still fall back when no crypto API is available', () => {
  const exports = loadWithCrypto(undefined)
  const id = exports.newAnnotationId()
  assert.match(id, /^annotation-\d+-[0-9a-f]+$/)
})

test('annotation IDs use randomUUID when the secure-context API is available', () => {
  const exports = loadWithCrypto({ randomUUID: () => 'secure-uuid' })
  assert.equal(exports.newAnnotationId(), 'secure-uuid')
})
