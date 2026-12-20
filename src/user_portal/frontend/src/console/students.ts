export interface ConsoleOption {
  value: number
  label: string
}

export interface ConsoleStudentRow {
  id: string
  name: string
  grade: number
  createdAt: number
  /** Open subjects today; null when Student could not report them for this row. */
  openSubjects: number[] | null
}

export interface ConsoleStudentPage {
  items: ConsoleStudentRow[]
  total: number
  page: number
  pageSize: number
}

export { accountLabel, type ConsoleAccount } from '@shared/utils/consoleAccounts'

export function optionLabel(options: ConsoleOption[], value: number): string {
  return options.find(o => o.value === value)?.label ?? `#${value}`
}

/** Student timestamps are Unix seconds; the date is shown in Beijing time. */
export function formatDate(epochSeconds: number): string {
  if (!epochSeconds) return '—'
  return new Date((epochSeconds + 8 * 3600) * 1000).toISOString().slice(0, 10)
}

/** Short glyphs for the subject grid; other subjects use their first character. */
const SUBJECT_GLYPHS: Record<string, string> = { 历史: '史', 政治: '政', 道德与法治: '道', 信息技术: '信', 科学: '科' }

export function subjectGlyph(label: string): string {
  return SUBJECT_GLYPHS[label] ?? label.slice(0, 1)
}

/** 小学三年级 → { stage: '小学', year: '三年级' }; any other label stays whole. */
export function gradeParts(label: string): { stage: string, year: string } {
  const match = /^(小学|初中|高中)(.+)$/.exec(label)
  return match ? { stage: match[1], year: match[2] } : { stage: '', year: label }
}

const DAY = 86400

/** How long ago a Unix-seconds timestamp was, counted in Beijing calendar days. */
export function relativeDay(epochSeconds: number, nowMs = Date.now()): string {
  if (!epochSeconds) return ''
  const day = (seconds: number) => Math.floor((seconds + 8 * 3600) / DAY)
  const days = day(nowMs / 1000) - day(epochSeconds)
  if (days <= 0) return '今天'
  if (days === 1) return '昨天'
  if (days < 30) return `${days} 天前`
  if (days < 365) return `${Math.floor(days / 30)} 个月前`
  return `${Math.floor(days / 365)} 年前`
}

/** Page numbers to show around the current one; 0 marks a gap. */
export function pageWindow(current: number, count: number): number[] {
  if (count <= 7) return Array.from({ length: count }, (_, i) => i + 1)
  const pages = new Set([1, count, current - 1, current, current + 1])
  if (current <= 3) [2, 3, 4].forEach(p => pages.add(p))
  if (current >= count - 2) [count - 3, count - 2, count - 1].forEach(p => pages.add(p))
  const sorted = [...pages].filter(p => p >= 1 && p <= count).sort((a, b) => a - b)
  return sorted.flatMap((p, i) => (i > 0 && p - sorted[i - 1] > 1 ? [0, p] : [p]))
}

/**
 * Subject values in the options' order, so a saved list reads like the grid. Values the options
 * do not list (Student may report one) stay at the end instead of being dropped.
 */
export function orderSubjects(values: number[], options: ConsoleOption[]): number[] {
  const known = options.map(o => o.value)
  return [...known.filter(v => values.includes(v)), ...[...new Set(values)].filter(v => !known.includes(v))]
}
