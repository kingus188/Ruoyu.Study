// The sign-in page must not wait for the signed-in pages, the web font list or the desktop landscape.
const { test } = require('node:test')
const assert = require('node:assert/strict')
const fs = require('node:fs')
const path = require('node:path')
const vm = require('node:vm')
const { createRequire } = require('node:module')
const root = path.resolve(__dirname, '../..')
const req = createRequire(path.join(root, 'src/user_portal/frontend/package.json'))
const ts = req('typescript')
const vue = req('vue')
const read = file => fs.readFileSync(path.join(root, file), 'utf8')
const settle = () => new Promise(resolve => setImmediate(resolve))

function loadModule(globals = {}) {
  const exports = {}
  const code = ts.transpileModule(read('src/ruoyu.common/frontend/shared/composables/useWorkspace.ts'),
    { compilerOptions: { module: ts.ModuleKind.CommonJS, target: ts.ScriptTarget.ES2022 } }).outputText
  vm.runInContext(`(function(require,exports){${code}\n})`, vm.createContext(globals))(() => vue, exports)
  return exports.useWorkspace
}

test('the chunk loads once and its parts are there as soon as the state is ready', async () => {
  let loads = 0, finish
  const Book = { render: () => null }
  const workspace = loadModule()(() => { loads++; return new Promise(resolve => { finish = resolve }) })
  const part = workspace.part(module => module.Book)
  const first = workspace.start(), second = workspace.start()
  assert.equal(loads, 1)
  assert.equal(workspace.state.value, 'loading')
  assert.equal(vue.unref(part), undefined)

  finish({ Book })
  assert.deepEqual(await Promise.all([first, second]), [true, true])
  assert.equal(workspace.state.value, 'ready')
  assert.equal(vue.unref(part), Book, 'the component itself, not an async wrapper that renders a tick late')
  await workspace.start()
  assert.equal(loads, 1)
})

test('a failed chunk never rejects and stays failed until the page is reloaded', async () => {
  let loads = 0
  const workspace = loadModule()(async () => { loads++; throw new Error('offline') })
  assert.equal(await workspace.start(), false)
  assert.equal(workspace.state.value, 'failed')
  assert.equal(await workspace.start(), false)
  assert.equal(workspace.state.value, 'failed')
  assert.equal(loads, 1, 'a second try would come back without its stylesheet')
})

test('behind the sign-in page the chunk waits for the page load and an idle moment', async () => {
  for (const hasIdleCallback of [true, false]) {
    let loads = 0, onload, onidle
    const window = { addEventListener: (name, run) => { assert.equal(name, 'load'); onload = run } }
    if (hasIdleCallback) window.requestIdleCallback = run => { onidle = run }
    const useWorkspace = loadModule({ window, document: { readyState: 'interactive' }, setTimeout: run => { onidle = run } })
    useWorkspace(async () => { loads++; return {} }).startWhenIdle()
    assert.equal(onidle, undefined, 'still loading the sign-in page')
    onload()
    assert.equal(loads, 0, 'loaded, not idle yet')
    onidle(); await settle()
    assert.equal(loads, 1)
  }
})

for (const portal of ['user', 'teacher']) {
  test(`${portal}: the entry bundle leaves the signed-in pages and the font list out`, () => {
    const dir = `src/${portal}_portal/frontend/src/`
    const app = read(`${dir}App.vue`), workspace = read(`${dir}workspace.ts`), main = read(`${dir}main.ts`)
    const exported = [...workspace.matchAll(/^export \{ default as (\w+) \} from/gm)].map(match => match[1]).sort()
    const used = [...app.matchAll(/^const (\w+) = part\(m => m\.(\w+)\)$/gm)].map(match => { assert.equal(match[1], match[2]); return match[1] }).sort()
    assert.ok(exported.length > 5)
    assert.deepEqual(used, exported, 'App.vue uses every part of the chunk, and only those')
    for (const name of exported) assert.doesNotMatch(app, new RegExp(`^import ${name} from`, 'm'), `${name} stays out of the entry bundle`)
    assert.match(app, /<WorkspaceStatus v-else-if="workspaceState !== 'ready'" :state="workspaceState" \/>\s*<template v-else>/, 'the parts render only when loaded')
    assert.match(app, /if \(isRestoringSession\.value \|\| isLoggedIn\.value\) void startWorkspace\(\)\s*else startWorkspaceWhenIdle\(\)/)

    assert.doesNotMatch(main, /@fontsource/, 'the font list does not block the first paint')
    assert.match(main, /import\('\.\/fonts'\)/)
    for (const font of ['inter/400', 'inter/600', 'noto-serif-sc/400', 'noto-serif-sc/600']) assert.ok(read(`${dir}fonts.ts`).includes(`@fontsource/${font}.css`), font)
  })
}

test('phones get a small copy of the sign-in landscape', () => {
  const layout = 'src/ruoyu.common/frontend/shared/components/layout/'
  assert.match(read(`${layout}LoginLanding.vue`), /@media \(max-width: 600px\), \(max-height: 560px\) \{\s*\.login-landing::after \{ background-image: url\('\.\/river-cranes-small\.webp'\); \}/)
  const size = name => fs.statSync(path.join(root, layout, name)).size
  assert.ok(size('river-cranes-small.webp') < 60_000)
  assert.ok(size('river-cranes.webp') < 150_000)
})
