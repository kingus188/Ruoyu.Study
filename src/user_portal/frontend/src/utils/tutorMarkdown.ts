import MarkdownIt from 'markdown-it'
import { tex } from '@mdit/plugin-tex'
import { renderToString } from 'katex'

export function renderTutorAnswer(source: string): string {
  // A fresh macro map prevents definitions leaking between replies or streamed renders.
  // Diagnostic macros otherwise write their arguments to the console.
  const macros = { '\\message': '\\text{#1}', '\\errmessage': '\\text{#1}', '\\show': '\\text{#1}' }
  // Only this configured parser may produce HTML for model replies.
  const markdown = new MarkdownIt({ html: false, linkify: false, breaks: true }).use(tex, {
    delimiters: 'all',
    render: (content: string, displayMode: boolean) => renderToString(content, {
      displayMode,
      trust: false,
      throwOnError: false,
      errorColor: 'currentColor',
      maxSize: 10,
      maxExpand: 100,
      macros,
      strict: 'ignore',
      output: 'htmlAndMathml',
    }),
  })

  // Keep model-provided links readable without navigation or remote image requests.
  markdown.renderer.rules.link_open = () => ''
  markdown.renderer.rules.link_close = () => ''
  markdown.renderer.rules.image = (tokens, index) => markdown.utils.escapeHtml(tokens[index].content)

  try {
    return markdown.render(source)
  } catch {
    // A malformed/incomplete answer must remain readable without exposing HTML.
    return `<p>${markdown.utils.escapeHtml(source).replace(/\r?\n/g, '<br>')}</p>`
  }
}
