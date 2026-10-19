const { test } = require('node:test')
const assert = require('node:assert/strict')
const fs = require('node:fs')
const path = require('node:path')
const vm = require('node:vm')
const { createRequire } = require('node:module')
const root = path.resolve(__dirname, '../..')
const req = createRequire(path.join(root, 'src/user_portal/frontend/package.json'))
const ts = req('typescript')
const source = fs.readFileSync(path.join(root, 'src/ruoyu.common/frontend/shared/utils/portalAccess.ts'), 'utf8')
const output = ts.transpileModule(source, { compilerOptions: { module: ts.ModuleKind.CommonJS, target: ts.ScriptTarget.ES2022 } }).outputText
const context = vm.createContext({ exports: {}, fetch, Array })
vm.runInContext(output, context)
const resolve = context.exports.resolvePortalAccess
const plain = value => JSON.parse(JSON.stringify(value))
const self = students => ({ success: true, userInfo: { userId: 'fixture/id' }, students })
const json = (value, status = 200) => new Response(JSON.stringify(value), { status })

function fixture(role = 'parent', responses = {}) {
  const controller = new AbortController(), calls = []
  const options = { role, accountId: 'fixture/id', token: 'fixture-token', meUrl: role === 'parent' ? '/api/auth/me' : './api/auth/me', signal: controller.signal }
  const request = async (url, init) => {
    calls.push({ url, init })
    const result = Object.hasOwn(responses, url) ? responses[url] : url === options.meUrl ? self([]) : {}
    if (result instanceof Error) throw result
    if (typeof result === 'function') return result()
    return result instanceof Response ? result : json(result)
  }
  return { controller, options, calls, run: async () => plain(await resolve(options, request)) }
}

test('only exact, fresh and mutually exclusive staff membership exposes a destination', async () => {
  for (const [teacher, assistant, expected] of [
    [false, false, ['parent']], [true, false, ['parent', 'teacher']],
    [false, true, ['parent', 'assistant']], [true, true, ['parent']],
    ['true', 1, ['parent']], [null, undefined, ['parent']],
  ]) {
    const f = fixture('parent', {
      '/api/auth/check-teacher': { isTeacher: teacher },
      '/assistant/api/auth/check-assistant?userId=fixture%2Fid': { isAssistant: assistant },
    })
    assert.deepEqual(await f.run(), expected)
    assert.equal(f.calls.length, 3)
    for (const call of f.calls) {
      assert.equal(call.init.cache, 'no-store')
      assert.equal(call.init.headers.Authorization, 'Bearer fixture-token')
      assert.equal(call.init.signal, f.controller.signal)
      assert.equal(call.url.includes('fixture-token'), false)
    }
  }
})

test('staff only see the learner site with a fresh valid student mapping, never each other', async () => {
  for (const role of ['teacher', 'assistant']) {
    for (const [students, granted] of [[[], false], [null, false], [[{}], false], [[{ id: 7 }], false], [[{ id: ' ' }], false], [[{ id: 'student' }], true]]) {
      const f = fixture(role, { './api/auth/me': self(students) })
      assert.deepEqual(await f.run(), granted ? ['parent', role] : [role])
      assert.equal(f.calls.length, 1)
    }
  }
})

test('unconfirmed identity, malformed replies and failed membership checks hide destinations', async () => {
  for (const response of [json({}, 401), json({}, 503), [], { success: 'true', userInfo: { userId: 'fixture/id' } }, { success: true, userInfo: { userId: 'another-account' } }, new Response('{bad')]) {
    const f = fixture('parent', { '/api/auth/me': response })
    assert.deepEqual(await f.run(), ['parent'])
    assert.equal(f.calls.length, 1)
  }
  for (const response of [json({ isTeacher: true }, 403), new Error('offline'), [], new Response('{bad')]) {
    const f = fixture('parent', { '/api/auth/check-teacher': response })
    assert.deepEqual(await f.run(), ['parent'])
  }
})

test('missing session never requests access, and cancellation cannot publish a positive result', async () => {
  for (const key of ['accountId', 'token']) {
    const f = fixture()
    f.options[key] = ''
    assert.deepEqual(await f.run(), ['parent'])
    assert.equal(f.calls.length, 0)
  }
  const f = fixture('parent', {
    '/api/auth/check-teacher': () => {
      f.controller.abort()
      return json({ isTeacher: true })
    },
  })
  await assert.rejects(f.run(), { name: 'AbortError' })
})
