const { test } = require('node:test')
const assert = require('node:assert/strict')
const fs = require('node:fs'), path = require('node:path'), vm = require('node:vm')
const { createRequire } = require('node:module')
const root = path.resolve(__dirname, '../..')
const ts = createRequire(path.join(root, 'src/user_portal/frontend/package.json'))('typescript')
const file = path.join(root, 'src/ruoyu.common/frontend/shared/utils/loginQuote.ts')

function load() {
  const exports = {}
  const ctx = vm.createContext({ JSON, Response, AbortController, setTimeout, clearTimeout })
  const code = ts.transpileModule(fs.readFileSync(file, 'utf8'), { compilerOptions: { module: ts.ModuleKind.CommonJS, target: ts.ScriptTarget.ES2022 } }).outputText
  vm.runInContext(`(function(exports){${code}\n})`, ctx)(exports)
  return exports
}

const json = (status, body) => new Response(JSON.stringify(body), { status, headers: { 'Content-Type': 'application/json' } })

test('reads one line anonymously and without caching', async () => {
  const { fetchLoginQuote } = load()
  let seen
  const text = await fetchLoginQuote('/api/auth/login-quote', async (url, init) => { seen = { url, ...init }; return json(200, { success: true, data: { text: ' 一个单词，一点进步 ' } }) })
  assert.equal(text, '一个单词，一点进步')
  assert.equal(seen.url, '/api/auth/login-quote')
  assert.equal(seen.credentials, 'omit')
  assert.equal(seen.cache, 'no-store')
})

test('any failure keeps the default line', async () => {
  const { fetchLoginQuote } = load()
  for (const answer of [() => json(200, { success: true, data: { text: null } }), () => json(500, {}), () => new Response('<html>'), () => { throw new TypeError('offline') }, () => json(200, { success: false, data: { text: 'x' } })]) {
    assert.equal(await fetchLoginQuote('/q', async () => answer()), null)
  }
})

test('a slow answer is abandoned and the default stays', async () => {
  const { fetchLoginQuote } = load()
  let aborted = false
  const slow = (url, init) => new Promise((resolve, reject) => {
    init.signal.addEventListener('abort', () => { aborted = true; reject(new Error('aborted')) })
  })
  assert.equal(await fetchLoginQuote('/q', slow, 20), null)
  assert.equal(aborted, true)
})

test('a one-line quote breaks after its first full-width comma', () => {
  const { landingTitleLines } = load()
  assert.equal(landingTitleLines('今天的订正，是明天的底气。'), '今天的订正，\n是明天的底气。')
  assert.equal(landingTitleLines('把每一次订正，\n都变成底气。'), '把每一次订正，\n都变成底气。')
  assert.equal(landingTitleLines('坚持就是进步'), '坚持就是进步')
  assert.equal(landingTitleLines('坚持就是进步，'), '坚持就是进步，')
})
