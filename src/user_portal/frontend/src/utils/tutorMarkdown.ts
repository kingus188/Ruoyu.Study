import MarkdownIt from 'markdown-it'
import type { StateInline } from 'markdown-it'
import { tex } from '@mdit/plugin-tex'
import { renderToString } from 'katex'

// Models often write display formulas inside a sentence or list item; render those inline.
function inlineDisplay(open: string, close: string) {
  return (state: StateInline, silent: boolean) => {
    if (!state.src.startsWith(open, state.pos)) return false
    const start = state.pos + open.length
    const end = state.src.indexOf(close, start)
    if (end < 0 || !state.src.slice(start, end).trim()) return false
    if (!silent) state.push('math_inline_display', 'math', 0).content = state.src.slice(start, end)
    state.pos = end + close.length
    return true
  }
}

// While a reply is still streaming, hold back a trailing formula whose closing delimiter has not
// arrived yet, so readers never see half-written LaTeX flash in and out. Returns the cut position.
export function pendingMathStart(source: string): number {
  let open = -1, close = '', fence = false
  for (let i = 0; i < source.length; i++) {
    if (source.startsWith('```', i) && (i === 0 || source[i - 1] === '\n')) { fence = !fence; i += 2; continue }
    if (fence) continue
    if (open >= 0) {
      if (source[i] === '\\' && close === '$') { i++; continue }
      if (source.startsWith(close, i)) { open = -1; i += close.length - 1 }
      continue
    }
    const char = source[i]
    if (char === '`') { const end = source.indexOf('`', i + 1); if (end < 0) return source.length; i = end; continue }
    if (char === '\\') {
      const next = source[i + 1]
      if (next === '[' || next === '(') { open = i; close = next === '[' ? '\\]' : '\\)'; i++ }
      else if (next === undefined) return i
      else i++
      continue
    }
    if (char === '$') { open = i; close = source[i + 1] === '$' ? '$$' : '$'; i += close.length - 1 }
  }
  if (open < 0) return source.length
  const tail = source.slice(open)
  // Inline formulas are short and single-line; an unmatched `$` may be ordinary text such as a price,
  // so release it quickly. Display formulas may span lines but are released after a long run.
  if (close === '$' || close === '\\)') return tail.length > 120 || tail.includes('\n') ? source.length : open
  return tail.length > 600 ? source.length : open
}

// Close bold/code markers that are still open in the paragraph being written, so a streamed
// "**思路" shows as bold text instead of raw asterisks. Never applied to completed replies.
export function closePendingMarks(source: string): string {
  if ((source.match(/^```/gm) || []).length % 2) return source
  const block = source.slice(source.lastIndexOf('\n\n') + 1)
  let text = source
  if ((block.match(/`/g) || []).length % 2) return text + '`'
  if ((block.match(/\*\*/g) || []).length % 2) text = /\*\*\s*$/.test(text) ? text.replace(/\*\*\s*$/, '') : text + '**'
  return text
}

// Diagnostic macros otherwise write their arguments to the console.
const baseMacros = { '\\message': '\\text{#1}', '\\errmessage': '\\text{#1}', '\\show': '\\text{#1}' }
// A fresh macro map per render prevents definitions leaking between replies or streamed renders.
let macros: Record<string, string> = { ...baseMacros }
const renderMath = (content: string, displayMode: boolean) => renderToString(content, {
  displayMode,
  trust: false,
  throwOnError: false,
  errorColor: 'currentColor',
  maxSize: 10,
  maxExpand: 100,
  macros,
  strict: 'ignore',
  output: 'htmlAndMathml',
})
// Only this configured parser may produce HTML for model replies. It is built once and reused,
// because streaming renders it up to once per animation frame.
const markdown = new MarkdownIt({ html: false, linkify: false, breaks: true }).use(tex, { delimiters: 'all', render: renderMath })
markdown.inline.ruler.before('math_inline_bracket', 'math_inline_display_bracket', inlineDisplay('\\[', '\\]'))
markdown.inline.ruler.before('math_inline_dollar', 'math_inline_display_dollar', inlineDisplay('$$', '$$'))
markdown.renderer.rules.math_inline_display = (tokens, index) => renderMath(tokens[index].content, true)
// Keep model-provided links readable without navigation or remote image requests.
markdown.renderer.rules.link_open = () => ''
markdown.renderer.rules.link_close = () => ''
markdown.renderer.rules.image = (tokens, index) => markdown.utils.escapeHtml(tokens[index].content)

export function renderTutorAnswer(source: string, options: { streaming?: boolean } = {}): string {
  macros = { ...baseMacros }
  const visible = options.streaming ? closePendingMarks(source.slice(0, pendingMathStart(source))) : source
  try {
    return markdown.render(visible)
  } catch {
    // A malformed/incomplete answer must remain readable without exposing HTML.
    return `<p>${markdown.utils.escapeHtml(visible).replace(/\r?\n/g, '<br>')}</p>`
  }
}
