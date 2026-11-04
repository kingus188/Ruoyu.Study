const { test } = require('node:test')
const assert = require('node:assert/strict')
const fs = require('node:fs'), path = require('node:path'), vm = require('node:vm')
const { createRequire } = require('node:module')
const root = path.resolve(__dirname, '../..')
const portal = createRequire(path.join(root, 'src/user_portal/frontend/package.json'))
const source = fs.readFileSync(path.join(root, 'src/user_portal/frontend/src/utils/tutorMarkdown.ts'), 'utf8')
const code = portal('typescript').transpileModule(source, {
  compilerOptions: { module: 1, target: 9, esModuleInterop: true },
}).outputText
const output = {}
let mathRenders = 0
const katex = portal('katex')
vm.runInThisContext(`(function(require,exports){${code}\n})`)(id => id === 'katex'
  ? { ...katex, renderToString: (...args) => { mathRenders++; return katex.renderToString(...args) } } : portal(id), output)
const render = output.renderTutorAnswer
const mathCount = html => (html.match(/class="katex"/g) || []).length

test('answer formatting renders headings, emphasis, lists, tables and literal code', () => {
  const html = render('# 解题步骤\n\n**答案**与*说明*\n\n1. 代入\n2. 验算\n\n- 条件\n\n> 提示\n\n| 数量 | 结果 |\n| --- | --- |\n| 1 | 2 |\n\n```text\n$x^2$ <script>code</script>\n```\n\n`$y^2$`')
  for (const tag of ['h1', 'strong', 'em', 'ol', 'ul', 'blockquote', 'table', 'th', 'td', 'pre', 'code']) assert.match(html, new RegExp(`<${tag}[ >]`))
  assert.match(html, /&lt;script&gt;code&lt;\/script&gt;/)
  assert.equal(mathCount(html), 0, 'code spans and fences remain literal')
})

test('dollar and bracket delimiters render inline and display formulas with accessible MathML', () => {
  const html = render(String.raw`平方 $x^2$，根式 \(\sqrt{x}\)。

$$\frac{1}{2}$$

\[
\sum_{i=1}^{n} i
\]`)
  assert.equal(mathCount(html), 4)
  assert.equal((html.match(/class="katex-display"/g) || []).length, 2)
  assert.match(html, /<msup>/)
  assert.match(html, /<mfrac>/)
  assert.match(html, /<msqrt>/)
  assert.match(html, /class="katex-html" aria-hidden="true"/)
  assert.match(html, /<math /)
})

test('split delimiters and malformed formulas remain readable and recover on the next fragment', () => {
  const prefix = String.raw`**计算**：$\frac{1}{`
  const partial = render(prefix)
  assert.match(partial, /<strong>计算<\/strong>/)
  assert.match(partial, /\$\\frac\{1\}\{/)
  const complete = render(prefix + '2}$。')
  assert.equal(mathCount(complete), 1)
  assert.match(complete, /<mfrac>/)
  for (const text of [String.raw`$\frac{1}{$`, String.raw`$$\notACommand{x}$$`, String.raw`$\def\loop{\loop}\loop$`]) {
    assert.doesNotThrow(() => render(text))
    assert.ok(render(text).length > 0)
  }
})

test('raw HTML, links, images and trusted-only math commands cannot create active content', () => {
  const html = render(String.raw`<script>alert('x')</script><img src=x onerror=alert(1)><iframe src=x></iframe>

[source](https://untrusted.invalid/track) ![diagram](https://untrusted.invalid/image.png)

[unsafe](javascript:alert%281%29)

$\href{javascript:alert(1)}{click}$
$\includegraphics{https://untrusted.invalid/math.png}$
$\htmlStyle{background:url(https://untrusted.invalid/style)}{x}$
$\htmlId{malicious-id}{x}$`)
  assert.doesNotMatch(html, /<(?:script|img|iframe|a|style|link)\b/i)
  assert.doesNotMatch(html, /<[^>]*\s(?:onerror|onclick|src|href|id)\s*=/i)
  assert.match(html, /&lt;script&gt;/)
  assert.match(html, /source diagram/)
})

test('only exact mistake references render keyboard-accessible local source controls', () => {
  const id = '22222222-2222-4222-8222-222222222222'
  const html = render(`[查看错题来源](mistake:${id}) [remote](https://remote.invalid/) [bad](mistake:other) [query](mistake:${id}?secret=x)`)
  assert.match(html, new RegExp(`<button type="button" class="tutor-mistake-source" data-tutor-mistake="${id}">查看错题来源</button>`))
  assert.equal((html.match(/<button /g) || []).length, 1)
  assert.doesNotMatch(html, /<a |href=|onclick=/)
  assert.match(html, /remote bad query/)
})

test('math macros do not leak to other messages or subsequent streamed renders', () => {
  assert.equal(mathCount(render(String.raw`$\gdef\privateMacro{x}\privateMacro$`)), 1)
  assert.match(render(String.raw`$\privateMacro$`), /\\privateMacro/)
  assert.match(render(String.raw`$\privateMacro$`), /currentColor/)
  assert.equal(mathCount(render('$y^2$')), 1)
})

test('formula diagnostics and logging macros cannot write conversation contents to the console', t => {
  const effects = []
  for (const method of ['log', 'warn', 'error']) t.mock.method(console, method, (...args) => effects.push(args))
  for (const text of [
    String.raw`$\message{PRIVATE-CANARY}\errmessage{PRIVATE-CANARY}\show\message$`,
    String.raw`$\let\alias\message\alias{PRIVATE-CANARY}$`,
    String.raw`$\gdef\message{\errmessage{PRIVATE-CANARY}}\message$`,
    String.raw`$\frac{PRIVATE-CANARY}{$`,
    '$中文😀$',
  ]) assert.ok(render(text).length > 0)
  assert.deepEqual(effects, [])
})

test('literal dollars, ordinary Unicode and long text are retained', () => {
  const text = '原价 \\$5，现价 \\$3。𠮷😀 ' + '解'.repeat(20001)
  const html = render(text)
  assert.equal(mathCount(html), 0)
  assert.match(html, /原价 \$5，现价 \$3。𠮷😀/)
  assert.ok(html.includes('解'.repeat(20001)))
})

test('display formulas written inside a sentence or list item render as math, code stays literal', () => {
  const list = render(String.raw`1. 根据周长：$$2\left(x + (x+5)\right) = 34$$`)
  assert.equal(mathCount(list), 1)
  assert.match(list, /<li>[^]*class="katex-display"/)
  assert.equal(mathCount(render(String.raw`由 \[x = 1\] 可得`)), 1)
  assert.equal(mathCount(render('`$$x$$` 与 `\\[x\\]`')), 0)
})

test('streaming holds back an unfinished trailing formula and closes pending emphasis', () => {
  const pending = output.pendingMathStart
  assert.equal(pending('思路：设宽为 $x'), '思路：设宽为 '.length)
  assert.equal(pending(String.raw`公式 $$2\left(x`), '公式 '.length)
  assert.equal(pending(String.raw`a \(x+`), 'a '.length)
  assert.equal(pending('完整 $x$ 好'), '完整 $x$ 好'.length)
  assert.equal(pending('价格 $5 很便宜\n\n下一段'), '价格 $5 很便宜\n\n下一段'.length, 'a lone dollar is released at a line break')
  const price = '价格是 $5，' + '后面的解释继续流式输出。'.repeat(12)
  assert.equal(pending(price), price.length, 'a lone dollar never stalls a long paragraph')
  assert.equal(pending(String.raw`公式 $$\begin{aligned}x&=1\\` + '\n'), '公式 '.length, 'display formulas may span lines')
  assert.equal(pending('```\n$x\n'), 7, 'code fences are not math')
  const partial = render(String.raw`**思路`, { streaming: true })
  assert.match(partial, /<strong>思路<\/strong>/)
  assert.doesNotMatch(render(String.raw`根据公式：$$2\left(x`, { streaming: true }), /\\left|\$\$/)
  assert.match(render(String.raw`**思路`), /\*\*思路/, 'completed replies are rendered exactly as received')
})


test('streamed blocks preserve whole-document Markdown, formulas and macro semantics at fragment boundaries', () => {
  const fixtures = [
    '# Title\n\nFirst $x^2$.\n\n1. First\n\n   Continuation $y=2$.\n\n2. Second\n   - Nested\n\nEnd.',
    'Heading\n=======\n\n| A | B |\n|---|---|\n| $x$ | 2 |\n\n> Quote\n>\n> Second paragraph\n\n```text\n$x$\n\ncode\n```',
    'A [later reference][target] and ![alt][target].\n\n[target]: https://untrusted.invalid\n\nEnd.',
    String.raw`$\gdef\foo{x}\foo$` + '\n\n' + String.raw`Use $\foo$ and $\frac12$.`,
    String.raw`$$\begin{aligned}x&=1\\ y&=2\end{aligned}$$` + '\n\n**Conclusion**: $x+y=3$.',
    '<img src=x onerror=alert(1)>\n\n' + String.raw`$\href{https://untrusted.invalid}{label}$` + '\n\n**unfinished',
  ]
  for (const source of fixtures) {
    const incremental = output.createTutorAnswerRenderer()
    for (let end = 1; end <= source.length; end += 7) {
      const prefix = source.slice(0, end)
      assert.equal(incremental(prefix, { streaming: true }).map(block => block.html).join(''), render(prefix, { streaming: true }), `fragment ${end} of ${source}`)
    }
    assert.equal(incremental(source).map(block => block.html).join(''), render(source))
  }
})

test('completed blocks are reused and unchanged formulas inside a growing list are not evaluated again', () => {
  const incremental = output.createTutorAnswerRenderer()
  const prefix = '# 第 1 题\n\n答案为 $x=2$。\n\n### 第 2 题\n\n'
  const first = incremental(prefix + '说明', { streaming: true })
  mathRenders = 0
  const second = incremental(prefix + '说明正在继续。', { streaming: true })
  assert.equal(mathRenders, 0, 'old equations do not rerun KaTeX for a new text fragment')
  for (let i = 0; i < first.length - 1; i++) assert.equal(second[i], first[i], 'completed blocks retain their identity')
  const list = output.createTutorAnswerRenderer()
  list('1. $x=1$\n2. $y=2$\n3. ', { streaming: true }); mathRenders = 0
  list('1. $x=1$\n2. $y=2$\n3. $z=3$', { streaming: true })
  assert.equal(mathRenders, 1, 'only the new equation is evaluated inside an extended list')
})

test('cached rendering preserves macro effects and isolates separate or replaced answers', () => {
  const incremental = output.createTutorAnswerRenderer()
  const source = String.raw`$\gdef\foo{x}\foo$` + '\n\n' + String.raw`$\foo$`
  incremental(source, { streaming: true })
  const continued = source + '\n\n' + String.raw`$\foo+1$`
  assert.equal(incremental(continued).map(block => block.html).join(''), render(continued))
  for (const renderer of [incremental, output.createTutorAnswerRenderer()]) {
    assert.equal(renderer(String.raw`$\foo$`).map(block => block.html).join(''), render(String.raw`$\foo$`))
  }
})
