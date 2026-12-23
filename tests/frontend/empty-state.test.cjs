const { test } = require('node:test')
const assert = require('node:assert/strict')
const fs = require('node:fs')
const path = require('node:path')
const { createRequire } = require('node:module')
const { emptyStateModule, emptyStateSource } = require('./empty-state-fixture.cjs')

const root = path.resolve(__dirname, '../..')
const portal = createRequire(path.join(root, 'src/user_portal/frontend/package.json'))
const vue = portal('vue'), ts = portal('typescript')
const { renderToString } = portal('@vue/server-renderer')
const EmptyState = emptyStateModule(vue).default
const render = props => renderToString(vue.createSSRApp(EmptyState, props))

test('an empty state names what is missing and offers an action only when it has one', async () => {
  const bare = await render({ title: '暂无错题' })
  assert.match(bare, /<div class="empty-state">/)
  assert.match(bare, /暂无错题/)
  assert.doesNotMatch(bare, /empty-desc|<button/)
  const full = await render({ title: '没有符合筛选条件的错题', description: '换个条件', actionText: '清空条件' })
  assert.match(full, /empty-desc[^>]*>换个条件/)
  assert.match(full, /<button type="button"[^>]*>\s*清空条件/)
})

test('compact and plain are looks of the same component', async () => {
  assert.match(await render({ title: '暂无上传记录', compact: true }), /class="empty-state is-compact"/)
  assert.match(await render({ title: '没有符合条件的学生', plain: true }), /class="empty-state is-plain"/)
})

test('every icon name draws its own picture', async () => {
  const names = emptyStateSource().match(/icon\?: ([^\n]+)/)[1].match(/'(\w+)'/g).map(name => name.slice(1, -1))
  const drawings = await Promise.all(names.map(async icon => (await render({ title: 'x', icon })).match(/<svg[\s\S]*?<\/svg>/)[0]))
  assert.equal(new Set(drawings).size, names.length)
})

test('an avatar shows a letter of the name, or the role when the name opens with a digit or symbol', () => {
  const source = fs.readFileSync(path.join(root, 'src/ruoyu.common/frontend/shared/utils/nameInitial.ts'), 'utf8')
  const exports = {}
  new Function('exports', ts.transpileModule(source, { compilerOptions: { module: ts.ModuleKind.CommonJS, target: ts.ScriptTarget.ES2022 } }).outputText)(exports)
  const { nameInitial } = exports
  assert.equal(nameInitial(' 陈老师', '教'), '陈')
  assert.equal(nameInitial('alice', '教'), 'A')
  assert.equal(nameInitial('138****5210', '教'), '教')
  assert.equal(nameInitial('+86 138', '教'), '教')
  assert.equal(nameInitial('', '教'), '教')
  assert.equal(nameInitial(undefined, '教'), '教')
})
