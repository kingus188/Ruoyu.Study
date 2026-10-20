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

function fixture(role = 'student', responses = {}) {
  const controller = new AbortController(), calls = []
  const options = { role, accountId: 'fixture/id', token: 'fixture-token', meUrl: role === 'student' ? '/api/auth/me' : './api/auth/me', signal: controller.signal }
  const request = async (url, init) => {
    calls.push({ url, init })
    const result = Object.hasOwn(responses, url) ? responses[url] : url === options.meUrl ? self([]) : {}
    if (result instanceof Error) throw result
    if (typeof result === 'function') return result()
    return result instanceof Response ? result : json(result)
  }
  return { controller, options, calls, run: async () => plain(await resolve(options, request)) }
}

test('each exact, fresh staff membership exposes its destination independently', async () => {
  for (const [teacher, assistant, expected] of [
    [false, false, ['student']], [true, false, ['student', 'teacher']],
    [false, true, ['student', 'assistant']], [true, true, ['student', 'teacher', 'assistant']],
    ['true', 1, ['student']], [null, undefined, ['student']],
  ]) {
    const f = fixture('student', {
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

test('staff only see the learner site with a fresh valid student mapping', async () => {
  for (const role of ['teacher', 'assistant']) {
    for (const [students, granted] of [[[], false], [null, false], [[{}], false], [[{ id: 7 }], false], [[{ id: ' ' }], false], [[{ id: 'student' }], true]]) {
      const f = fixture(role, { './api/auth/me': self(students) })
      assert.deepEqual(await f.run(), granted ? ['student', role] : [role])
      assert.equal(f.calls.length, 2)
    }
  }
})

test('all three source sites independently check peer membership and student access', async () => {
  for (const role of ['student', 'teacher', 'assistant']) {
    for (const teacher of [false, true]) {
      for (const assistant of [false, true]) {
        for (const hasStudent of [false, true]) {
          const f = fixture(role, {
            [role === 'student' ? '/api/auth/me' : './api/auth/me']: self(hasStudent ? [{ id: 'student' }] : []),
            [role === 'student' ? '/api/auth/check-teacher' : '/teacher/api/auth/check-teacher?userId=fixture%2Fid']: { isTeacher: teacher },
            '/assistant/api/auth/check-assistant?userId=fixture%2Fid': { isAssistant: assistant },
          })
          const expected = []
          if (role === 'student' || hasStudent) expected.push('student')
          if (role === 'teacher' || teacher) expected.push('teacher')
          if (role === 'assistant' || assistant) expected.push('assistant')
          assert.deepEqual(await f.run(), expected, JSON.stringify({ role, teacher, assistant, hasStudent }))
        }
      }
    }
  }
})

test('staff peer checks use the confirmed account and source token without checking the current role', async () => {
  for (const role of ['teacher', 'assistant']) {
    const peerUrl = role === 'teacher'
      ? '/assistant/api/auth/check-assistant?userId=fixture%2Fid'
      : '/teacher/api/auth/check-teacher?userId=fixture%2Fid'
    const peerField = role === 'teacher' ? 'isAssistant' : 'isTeacher'
    const f = fixture(role, { './api/auth/me': self([{ id: 'student' }]), [peerUrl]: { [peerField]: true } })
    assert.deepEqual(await f.run(), ['student', 'teacher', 'assistant'])
    assert.deepEqual(f.calls.map(call => call.url), ['./api/auth/me', peerUrl])
    assert.equal(f.calls[1].init.headers.Authorization, 'Bearer fixture-token')
    assert.equal(f.calls[1].init.cache, 'no-store')
    for (const response of [json({}, 403), new Error('offline'), { [peerField]: 'true' }, new Response('{bad')]) {
      const denied = fixture(role, { './api/auth/me': self([{ id: 'student' }]), [peerUrl]: response })
      assert.deepEqual(await denied.run(), ['student', role])
    }
  }
})

test('unconfirmed identity, malformed replies and failed membership checks hide destinations', async () => {
  for (const response of [json({}, 401), json({}, 503), [], { success: 'true', userInfo: { userId: 'fixture/id' } }, { success: true, userInfo: { userId: 'another-account' } }, new Response('{bad')]) {
    const f = fixture('student', { '/api/auth/me': response })
    assert.deepEqual(await f.run(), ['student'])
    assert.equal(f.calls.length, 1)
  }
  for (const response of [json({ isTeacher: true }, 403), new Error('offline'), [], new Response('{bad')]) {
    const f = fixture('student', { '/api/auth/check-teacher': response })
    assert.deepEqual(await f.run(), ['student'])
  }
})

test('missing session never requests access, and cancellation cannot publish a positive result', async () => {
  for (const key of ['accountId', 'token']) {
    const f = fixture()
    f.options[key] = ''
    assert.deepEqual(await f.run(), ['student'])
    assert.equal(f.calls.length, 0)
  }
  const f = fixture('student', {
    '/api/auth/check-teacher': () => {
      f.controller.abort()
      return json({ isTeacher: true })
    },
  })
  await assert.rejects(f.run(), { name: 'AbortError' })
})
