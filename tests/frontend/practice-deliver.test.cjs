// Handing out a published re-practice paper (shared PracticeDeliver): forward to WeChat, print, download.
// Mounts the real SFC with a minimal renderer. The browser around it (user agent, share sheet, tabs, links)
// is a stand-in, so each environment can be checked: a phone that shares files, a phone that cannot,
// a computer, and WeChat's own browser. shareActions.ts, shareText.ts and practice.ts are real.
const { test } = require('node:test')
const assert = require('node:assert/strict')
const fs = require('node:fs')
const path = require('node:path')
const vm = require('node:vm')
const { createRequire } = require('node:module')

const root = path.resolve(__dirname, '../..')
const shared = path.join(root, 'src/ruoyu.common/frontend/shared')
const req = createRequire(path.join(root, 'src/user_portal/frontend/package.json'))
const vue = req('vue')
const ts = req('typescript')
const compiler = req('@vue/compiler-sfc')
const transpile = source =>
  ts.transpileModule(source, { compilerOptions: { module: ts.ModuleKind.CommonJS, target: ts.ScriptTarget.ES2022 } }).outputText
const read = file => fs.readFileSync(path.join(shared, file), 'utf8')

const filename = path.join(shared, 'components/practice/PracticeDeliver.vue')
compiler.registerTS(() => ts)
const { descriptor } = compiler.parse(fs.readFileSync(filename, 'utf8'), { filename })
const files = { fileExists: file => fs.existsSync(file), readFile: file => fs.readFileSync(file, 'utf8') }
const component = transpile(compiler.compileScript(descriptor, { id: 'deliver', inlineTemplate: true, fs: files }).content)

const agents = {
  phone: 'Mozilla/5.0 (iPhone; CPU iPhone OS 18_0 like Mac OS X) Version/18.0 Mobile Safari/604.1',
  wechat: 'Mozilla/5.0 (iPhone; CPU iPhone OS 18_0 like Mac OS X) Mobile MicroMessenger/8.0.50',
  desktop: 'Mozilla/5.0 (Windows NT 10.0; Win64; x64) Chrome/140.0 Safari/537.36',
}
const element = type => ({ type, props: {}, children: [], parent: null, addEventListener() {}, removeEventListener() {} })
const ops = {
  createElement: element,
  createText: text => ({ type: '#text', text }),
  createComment: text => ({ type: '#comment', text }),
  setText: (node, text) => { node.text = text },
  setElementText: (node, text) => { node.children = [{ type: '#text', text }] },
  insert: (node, parent, anchor) => {
    node.parent = parent
    const at = anchor ? parent.children.indexOf(anchor) : -1
    parent.children.splice(at < 0 ? parent.children.length : at, 0, node)
  },
  remove: node => { if (node.parent) node.parent.children = node.parent.children.filter(child => child !== node) },
  parentNode: node => node.parent,
  nextSibling: node => node.parent?.children[node.parent.children.indexOf(node) + 1] || null,
  patchProp: (node, key, previous, next) => { node.props[key] = next },
}
const all = (node, match, found = []) => {
  if (match(node)) found.push(node)
  node.children?.forEach(child => all(child, match, found))
  return found
}
const text = node => (node.type === '#comment' ? '' : (node.text ?? '')) + (node.children || []).map(text).join('')
const settle = async () => { for (let i = 0; i < 6; i++) { await new Promise(r => setImmediate(r)); await vue.nextTick() } }

async function mount({ agent = 'desktop', share, popup = true, props = {} } = {}) {
  const log = { downloads: [], shares: [], tabs: [], requests: [], fail: false }
  const navigator = { userAgent: agents[agent], maxTouchPoints: agent === 'desktop' ? 0 : 5 }
  if (share) {
    navigator.canShare = data => data.files.length === 1
    navigator.share = async data => { log.shares.push(data); await share(log.shares.length) }
  }
  const window = {
    setTimeout: () => 0, addEventListener() {}, removeEventListener() {},
    location: { origin: 'https://portal.test', pathname: '/study/' },
    open: href => {
      if (!popup) return null
      const tab = { location: { href }, closed: false, close() { this.closed = true } }
      log.tabs.push(tab)
      return tab
    },
  }
  const document = { createElement: () => { const a = { click: () => log.downloads.push(a.download) }; return a } }
  const context = vm.createContext({
    Error, Promise, Date, Math, Map, Blob, File, DOMException, JSON, String, navigator, window, document,
    setTimeout: () => 0, clearTimeout() {}, Event: class {}, encodeURIComponent,
    URL: { createObjectURL: () => 'blob:paper', revokeObjectURL() {} },
  })
  const modules = new Map()
  const run = (key, code) => {
    if (modules.has(key)) return modules.get(key)
    const exports = {}
    modules.set(key, exports)
    vm.runInContext(`(function(require,exports){${code}\n})`, context)(name => {
      if (name === 'vue') return vue
      if (name.endsWith('/shareActions')) return run('actions', transpile(read('utils/shareActions.ts')))
      if (name === './shareText') return run('text', transpile(read('utils/shareText.ts')))
      if (name === './practice') return run('practice', transpile(read('components/practice/practice.ts')))
      if (name === './PracticeIcon.vue') return { __esModule: true, default: { render: () => null } }
      if (name === './PracticeDialog.vue') return { __esModule: true, default: {
        props: ['title', 'sheet'], emits: ['close'],
        render() { return vue.h('dialog', {}, [this.$slots.default?.(), this.$slots.footer?.()]) },
      } }
      throw new Error('Unexpected import ' + name)
    }, exports)
    return exports
  }
  const fetcher = async (url, init) => {
    log.requests.push([url.split('/').pop(), JSON.parse(init.body)])
    return log.fail ? Response.json({ message: '试卷暂时无法读取' }, { status: 502 }) : new Response('%PDF-1.4')
  }
  const host = element('main')
  const app = vue.createRenderer(ops).createApp(run('deliver', component).default, {
    studentId: 'student-a', fetcher, prominent: true,
    task: { id: 'paper', title: '数学 1/2 错题重练', state: 'pending', total: 6, pageCount: 2, deadline: '2026-12-30T12:00:00' },
    ...props,
  })
  app.mount(host)
  await settle()
  const button = name => all(host, n => n.type === 'button' && text(n).trim() === name)[0]
  return {
    log, app, button,
    press: async name => { button(name).props.onClick(); await settle() },
    said: role => all(host, n => n.props?.role === role).map(text).join('').trim(),
    guide: () => { const dialog = all(host, n => n.type === 'dialog')[0]; return dialog && text(dialog) },
  }
}

test('a phone gets the PDF ready first and hands only the file to the share sheet', async () => {
  const d = await mount({ agent: 'phone', share: async () => {} })
  assert.deepEqual(d.log.requests, [['file', { id: 'paper' }]], 'ready before the tap, which the share sheet needs')
  assert.equal(d.button('打印'), undefined)
  await d.press('转发到微信')
  const [data] = d.log.shares
  assert.deepEqual(Object.keys(data), ['files'], 'WeChat leaves the sheet when a text comes along')
  assert.equal(data.files[0].name, '数学 1_2 错题重练.pdf')
  assert.equal(data.files[0].type, 'application/pdf')
  assert.equal(d.said('status'), '已发送到所选应用')
  await d.press('转发到微信')
  assert.equal(d.log.requests.length, 1, 'the paper never changes, so it is read once')
  d.app.unmount()
})

test('a tap that is too old asks for one more, and closing the sheet is not an error', async () => {
  const names = ['NotAllowedError', 'AbortError']
  const d = await mount({ agent: 'phone', share: async n => { throw new DOMException('', names[n - 1]) } })
  await d.press('转发到微信')
  assert.match(d.said('status'), /请再点一次/)
  await d.press('转发到微信')
  assert.equal(d.said('status'), '')
  assert.equal(d.said('alert'), '')
  assert.deepEqual(d.log.downloads, [])
  d.app.unmount()
})

test('without file sharing the PDF is downloaded and the steps say how to send it', async () => {
  const phone = await mount({ agent: 'phone' })
  await phone.press('转发到微信')
  assert.deepEqual(phone.log.downloads, ['数学 1_2 错题重练.pdf'])
  assert.match(phone.guide(), /点「＋」，选择「文件」/)
  phone.app.unmount()

  const desktop = await mount()
  assert.deepEqual(desktop.log.requests, [], 'a computer reads the file only when asked')
  await desktop.press('转发到微信')
  assert.deepEqual(desktop.log.downloads, ['数学 1_2 错题重练.pdf'])
  assert.match(desktop.guide(), /把 PDF 拖进聊天窗口/)
  assert.match(desktop.guide(), /共 6 道题、2 页.*12 月 30 日截止/)
  desktop.app.unmount()
})

test("inside WeChat the way out is the phone's browser", async () => {
  const d = await mount({ agent: 'wechat' })
  await d.press('转发到微信')
  assert.match(d.guide(), /在浏览器打开/)
  assert.ok(d.button('复制网址'))
  assert.deepEqual(d.log.requests, [])
  assert.deepEqual(d.log.downloads, [])
  d.app.unmount()
})

test('printing opens the tab inside the click and falls back to a download', async () => {
  const d = await mount()
  await d.press('打印')
  assert.equal(d.log.tabs[0].location.href, 'blob:paper')
  assert.match(d.said('status'), /可直接打印/)
  d.app.unmount()

  const left = await mount()
  const going = left.press('打印')
  left.app.unmount()
  await going
  assert.equal(left.log.tabs[0].closed, true, 'leaving before the file arrives leaves no empty tab behind')

  const blocked = await mount({ popup: false })
  await blocked.press('打印')
  assert.equal(blocked.log.downloads.length, 1)
  assert.match(blocked.said('status'), /已改为下载/)
  blocked.app.unmount()
})

test('a failed read is reported, closes the empty tab and can be tried again', async () => {
  const d = await mount()
  d.log.fail = true
  await d.press('打印')
  assert.equal(d.said('alert'), '试卷暂时无法读取')
  assert.equal(d.log.tabs[0].closed, true)
  d.log.fail = false
  await d.press('下载 PDF')
  assert.equal(d.said('alert'), '')
  assert.deepEqual(d.log.downloads, ['数学 1_2 错题重练.pdf'])
  d.app.unmount()
})

test('a canceled paper can be looked up but not handed out', async () => {
  const d = await mount({ props: { prominent: false, task: { id: 'paper', title: '卷', state: 'canceled', total: 1, pageCount: 1 } } })
  assert.equal(d.button('转发到微信'), undefined)
  assert.equal(d.button('打印'), undefined)
  assert.ok(d.button('下载 PDF'))
  d.app.unmount()
})
