/** The 激励语 console page's pool: what it holds, how the list narrows and what typed lines become. */

export interface LoginQuote {
  id: string
  text: string
  enabled: boolean
  source: string
  createdAt?: string
}

/** The words around the quote on a Portal's sign-in page; `title` shows when the pool gives none. */
export interface LandingCopy {
  overline: string
  title: string
  description: string
}

export type PoolFilter = 'all' | 'on' | 'off'

/** The most lines one request may add. */
export const MAX_BATCH = 50
const MIN_LENGTH = 2

/** A typed line as the server stores it: invisible characters removed, whitespace collapsed. */
export function normalizeLine(line: string): string {
  return line
    .replace(/[\p{Cf}\p{Cc}]/gu, c => (c !== '\uFEFF' && /\s/.test(c) ? c : ''))
    .replace(/\s+/g, ' ')
    .trim()
}

export type LineIssue = 'short' | 'long' | 'pooled' | 'repeated'

export interface DraftLine {
  /** Position among all typed rows, from 1, as the administrator counts them. */
  row: number
  text: string
  issue: LineIssue | null
}

/** Reads one sentence per row; blank rows are skipped. */
export function parseDraft(draft: string, pooled: ReadonlySet<string>, maxLength: number): DraftLine[] {
  const seen = new Set<string>()
  return draft.split(/\r\n|\r|\n/).flatMap((raw, index) => {
    const text = normalizeLine(raw)
    if (!text) return []
    let issue: LineIssue | null = null
    if (text.length < MIN_LENGTH) issue = 'short'
    else if (text.length > maxLength) issue = 'long'
    else if (pooled.has(text)) issue = 'pooled'
    else if (seen.has(text)) issue = 'repeated'
    seen.add(text)
    return [{ row: index + 1, text, issue }]
  })
}

/** What stays in the field after the good lines were added: only rows that still need a rewrite. */
export function remainingDraft(lines: DraftLine[]): string {
  return lines.filter(line => line.issue === 'short' || line.issue === 'long').map(line => line.text).join('\n')
}

/** The row the caret is in, so the preview follows the line being written; else the last filled row. */
export function lineAtCaret(draft: string, caret: number): string {
  const start = draft.lastIndexOf('\n', caret - 1) + 1
  const end = draft.indexOf('\n', caret)
  const current = normalizeLine(draft.slice(start, end < 0 ? undefined : end))
  return current || draft.split('\n').map(normalizeLine).filter(Boolean).pop() || ''
}

export function filterPool(items: LoginQuote[], filter: PoolFilter, keyword: string): LoginQuote[] {
  const needle = keyword.trim().toLowerCase()
  return items.filter(item => (filter === 'all' || item.enabled === (filter === 'on')) && item.text.toLowerCase().includes(needle))
}

/** A new batch keeps the candidates already ticked and replaces the rest. */
export function mergeCandidates(ticked: string[], batch: string[]): string[] {
  return [...new Set([...ticked, ...batch])]
}
