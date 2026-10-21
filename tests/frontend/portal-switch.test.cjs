const { test } = require('node:test')
const assert = require('node:assert/strict')
const fs = require('node:fs'), path = require('node:path'), vm = require('node:vm')
const { createRequire } = require('node:module')
const root = path.resolve(__dirname, '../..')
const ts = createRequire(path.join(root, 'src/user_portal/frontend/package.json'))('typescript')
const source = fs.readFileSync(path.join(root, 'src/ruoyu.common/frontend/shared/utils/portalSwitch.ts'), 'utf8')
const ctx = vm.createContext({ exports: {}, Set, Map, Error, AbortController, setTimeout, clearTimeout })
vm.runInContext(ts.transpileModule(source, { compilerOptions: { module: ts.ModuleKind.CommonJS, target: ts.ScriptTarget.ES2022 } }).outputText, ctx)
const { switchPortal, portalStorageKeys: keys } = ctx.exports
const roles = ['student', 'teacher', 'assistant']
const result = (role, account = 'same-account') => ({ success: true, accessToken: role + '-new-access', refreshToken: role + '-new-refresh', userInfo: { userId: account, subjects: [2] }, isTeacher: role === 'teacher', isAssistant: role === 'assistant', students: [{ id: 'student-id' }], hasStudent: true })
function fixture(source = 'student', target = 'teacher', responder = () => new Response(JSON.stringify(result(target)))) {
  const values = new Map(), calls = [], navigation = []
  for (const role of roles) { values.set(keys[role].access, role + '-access'); values.set(keys[role].refresh, role + '-refresh') }
  const storage = { getItem: key => values.get(key) ?? null, setItem: (key, value) => values.set(key, value), removeItem: key => values.delete(key) }
  const request = async (url, init) => { calls.push({ url, init }); return responder() }
  const run = (from = source, to = target) => switchPortal(from, to, 'same-account', storage.getItem(keys[from].access), request, storage, p => navigation.push(p))
  return { values, storage, calls, navigation, run }
}

test('all six directions use the source pair, authenticated JSON and the fixed destination', async () => {
  for (const source of roles) for (const target of roles.filter(r => r !== source)) {
    const f = fixture(source, target), before = new Map(f.values)
    assert.equal(await f.run(), true)
    assert.equal(f.calls.length, 1)
    const { url, init } = f.calls[0]
    assert.equal(url, keys[target].path + 'api/auth/sso')
    assert.equal(init.headers.Authorization, 'Bearer ' + source + '-access')
    assert.equal(JSON.parse(init.body).refreshToken, source + '-refresh')
    assert.equal(init.method, 'POST'); assert.equal(init.credentials, 'omit')
    assert.equal(f.storage.getItem(keys[source].refresh), before.get(keys[source].refresh))
    assert.equal(f.storage.getItem(keys[target].refresh), target + '-new-refresh')
    assert.deepEqual(f.navigation, [keys[target].path])
    assert.equal(f.storage.getItem('refreshToken'), null)
  }
})

test('a repeated chain continues from each newly installed Portal credential', async () => {
  let target
  const f = fixture('student', 'teacher', () => new Response(JSON.stringify(result(target))))
  for (const [from, to] of [['student','teacher'],['teacher','assistant'],['assistant','student'],['student','assistant'],['assistant','teacher'],['teacher','student']]) {
    target = to; const expected = f.storage.getItem(keys[from].refresh)
    await f.run(from, to)
    assert.equal(JSON.parse(f.calls.at(-1).init.body).refreshToken, expected)
  }
  assert.equal(f.navigation.length, 6)
})

test('denial, network error, malformed response, wrong account and missing target permission preserve both sessions', async () => {
  for (const responder of [
    () => new Response('{}', { status: 403 }),
    () => Promise.reject(new Error('network')),
    () => new Response('{broken'),
    () => new Response(JSON.stringify(result('teacher', 'other-account'))),
    () => new Response(JSON.stringify({ ...result('teacher'), isTeacher: false })),
    () => new Response(JSON.stringify({ ...result('teacher'), refreshToken: '' })),
  ]) {
    const f = fixture('student','teacher',responder), before = [...f.values]
    await assert.rejects(f.run())
    assert.deepEqual([...f.values], before); assert.deepEqual(f.navigation, [])
  }
})

test('expired or legacy ambiguous credentials require login without consuming another Portal credential', async () => {
  const f = fixture('student','teacher', () => new Response('{}', { status: 401 }))
  assert.equal(await f.run(), false); assert.equal(f.navigation.length, 0)
  f.values.delete(keys.student.refresh); f.values.set('refreshToken','another-account-legacy')
  assert.equal(await f.run(), false); assert.equal(f.calls.length, 1)
})

test('logout or account replacement on either side discards a late response', async () => {
  for (const changed of ['student','teacher']) {
    let finish
    const f = fixture('student','teacher', () => new Promise(resolve => { finish = resolve }))
    const running = f.run()
    f.values.set(keys[changed].access, changed + '-replacement-account')
    const before = [...f.values]
    finish(new Response(JSON.stringify(result('teacher'))))
    await assert.rejects(running)
    assert.deepEqual([...f.values],before); assert.equal(f.navigation.length,0)
  }
})

test('storage failure restores the prior destination and does not navigate', async () => {
  const f=fixture(), before=[...f.values], original=f.storage.setItem
  f.storage.setItem=(key,value) => { if (key===keys.teacher.refresh && value.endsWith('-new-refresh')) throw new Error('quota'); original(key,value) }
  await assert.rejects(f.run()); assert.deepEqual([...f.values].sort(),before.sort()); assert.equal(f.navigation.length,0)
})

test('malformed JSON never exposes an upstream credential fragment in the UI error', async () => {
  const f = fixture('student', 'teacher', () => new Response('{"refreshToken":"SECRET_CANARY'))
  await assert.rejects(f.run(), error => !error.message.includes('SECRET_CANARY'))
  assert.equal(f.navigation.length, 0)
})
