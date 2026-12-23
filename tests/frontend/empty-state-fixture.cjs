// Compiles the real shared EmptyState with a suite's own Vue, so a mounted or server-rendered page
// shows the words a reader sees instead of a blank stub.
const fs = require('node:fs')
const path = require('node:path')
const { createRequire } = require('node:module')

const root = path.resolve(__dirname, '../..')
const file = path.join(root, 'src/ruoyu.common/frontend/shared/components/data/EmptyState.vue')
const portal = createRequire(path.join(root, 'src/user_portal/frontend/package.json'))

exports.emptyStateSource = () => fs.readFileSync(file, 'utf8')
exports.emptyStateModule = vue => {
  const compiler = portal('@vue/compiler-sfc'), ts = portal('typescript')
  const { descriptor } = compiler.parse(exports.emptyStateSource(), { filename: file })
  const script = compiler.compileScript(descriptor, { id: 'empty-state', inlineTemplate: true })
  const code = ts.transpileModule(script.content, { compilerOptions: { module: ts.ModuleKind.CommonJS, target: ts.ScriptTarget.ES2022 } }).outputText
  const loaded = {}
  new Function('require', 'exports', code)(() => vue, loaded)
  return { __esModule: true, default: loaded.default }
}
