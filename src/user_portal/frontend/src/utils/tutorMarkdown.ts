import MarkdownIt from 'markdown-it'
import type { StateInline } from 'markdown-it'
import { tex } from '@mdit/plugin-tex'
import { renderToString } from 'katex'

// Hold-back limits for a trailing formula: an inline one is released quickly, a display one may span lines.
const INLINE_HOLD_CHARS = 120
const DISPLAY_HOLD_CHARS = 600
// KaTeX accepts one formula group up to this size and expands macros up to this many times.
const KATEX_MAX_SIZE = 10
const KATEX_MAX_EXPAND = 100
// The formula cache keeps only the most recent entries.
const MATH_CACHE_LIMIT = 512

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
  if (close === '$' || close === '\\)') return tail.length > INLINE_HOLD_CHARS || tail.includes('\n') ? source.length : open
  return tail.length > DISPLAY_HOLD_CHARS ? source.length : open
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
let mathCache: Map<string, string> | undefined
const defaultMacros = () => Object.keys(macros).length === Object.keys(baseMacros).length
  && Object.entries(baseMacros).every(([key, value]) => macros[key] === value)
const renderMath = (content: string, displayMode: boolean) => {
  const key = `${displayMode}:${content}`, reusable = defaultMacros()
  const cached = reusable ? mathCache?.get(key) : undefined
  if (cached !== undefined) return cached
  const html = renderToString(content, {
    displayMode,
    trust: false,
    throwOnError: false,
    errorColor: 'currentColor',
    maxSize: KATEX_MAX_SIZE,
    maxExpand: KATEX_MAX_EXPAND,
    macros,
    strict: 'ignore',
    output: 'htmlAndMathml',
  })
  // Definitions affect later formulas in this reply; never skip their evaluation or reuse
  // results under changed macros. Cache ordinary formulas even inside a growing list.
  if (mathCache && reusable && defaultMacros()) {
    if (mathCache.size >= MATH_CACHE_LIMIT) mathCache.delete(mathCache.keys().next().value!)
    mathCache.set(key, html)
  }
  return html
}
// Only this configured parser may produce HTML for model replies. It is built once and reused,
// because streaming renders it up to once per animation frame.
const markdown = new MarkdownIt({ html: false, linkify: false, breaks: true }).use(tex, { delimiters: 'all', render: renderMath })
markdown.inline.ruler.before('math_inline_bracket', 'math_inline_display_bracket', inlineDisplay('\\[', '\\]'))
markdown.inline.ruler.before('math_inline_dollar', 'math_inline_display_dollar', inlineDisplay('$$', '$$'))
markdown.renderer.rules.math_inline_display = (tokens, index) => renderMath(tokens[index].content, true)
// Only typed local mistake references become controls; other links stay plain text.
const mistakeReference = (href: string | null) => /^mistake:([0-9a-f]{8}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{12})$/i.exec(href || '')?.[1]?.toLowerCase()
markdown.renderer.rules.link_open = (tokens, index) => {
  const id = mistakeReference(tokens[index].attrGet('href'))
  return id ? `<button type="button" class="tutor-mistake-source" data-tutor-mistake="${id}">` : ''
}
markdown.renderer.rules.link_close = (tokens, index) => {
  for (let i = index - 1; i >= 0; i--) if (tokens[i].type === 'link_open') return mistakeReference(tokens[i].attrGet('href')) ? '</button>' : ''
  return ''
}
markdown.renderer.rules.image = (tokens, index) => markdown.utils.escapeHtml(tokens[index].content)

export function renderTutorAnswer(source: string, options: { streaming?: boolean } = {}): string {
  macros = { ...baseMacros }
  const visible = visibleSource(source, options.streaming)
  try {
    return markdown.render(visible)
  } catch {
    // A malformed/incomplete answer must remain readable without exposing HTML.
    return escapedParagraph(visible)
  }
}

const visibleSource = (source: string, streaming?: boolean) => streaming
  ? closePendingMarks(source.slice(0, pendingMathStart(source))) : source
const escapedParagraph = (source: string) => `<p>${markdown.utils.escapeHtml(source).replace(/\r?\n/g, '<br>')}</p>`
export interface TutorAnswerBlock { id: number; html: string }

// One renderer per answer. Parse the complete Markdown document so lists, tables, fences
// and late reference definitions retain their semantics; reuse unchanged top-level HTML
// blocks so Vue leaves their DOM (including selection and horizontal scroll) in place.
export function createTutorAnswerRenderer() {
  let previous = '', cache: { signature: string; block: TutorAnswerBlock; reusable: boolean }[] = []
  const formulas = new Map<string, string>()
  return (source: string, options: { streaming?: boolean } = {}): TutorAnswerBlock[] => {
    if (!source.startsWith(previous)) { cache = []; formulas.clear() }
    previous = source
    const visible = visibleSource(source, options.streaming)
    macros = { ...baseMacros }; mathCache = formulas
    try {
      const env = {}, tokens = markdown.parse(visible, env)
      const next: typeof cache = []
      let start = 0, depth = 0
      for (let index = 0; index < tokens.length; index++) {
        depth += tokens[index]!.nesting
        if (depth !== 0) continue
        const group = tokens.slice(start, index + 1), id = next.length
        // Inline tokens include resolved references, not just the source slice.
        const signature = JSON.stringify(group), saved = cache[id], reusable = defaultMacros()
        if (reusable && saved?.reusable && saved.signature === signature) next.push(saved)
        else {
          const html = markdown.renderer.render(group, markdown.options, env)
          next.push({ signature, block: { id, html }, reusable: reusable && defaultMacros() })
        }
        start = index + 1
      }
      cache = next
      return next.map(entry => entry.block)
    } catch {
      cache = []; formulas.clear()
      return [{ id: 0, html: escapedParagraph(visible) }]
    } finally {
      mathCache = undefined
    }
  }
}
