/** Helpers shared by the administration consoles' lists, pickers and pagers (ADR-0030). */

export interface ConsoleOption {
  value: number
  label: string
}

/** Console timestamps are Unix seconds; the date is shown in Beijing time. */
export function formatDate(epochSeconds: number): string {
  if (!epochSeconds) return '—'
  return new Date((epochSeconds + 8 * 3600) * 1000).toISOString().slice(0, 10)
}

/** A mainland mobile number in 3-4-4 groups (13800000001 → 138 0000 0001); other numbers stay as stored. */
export function formatPhone(phone: string): string {
  return /^1\d{10}$/.test(phone) ? `${phone.slice(0, 3)} ${phone.slice(3, 7)} ${phone.slice(7)}` : phone
}

/** Short glyphs for the subject grid; other subjects use their first character. */
const SUBJECT_GLYPHS: Record<string, string> = { 历史: '史', 政治: '政', 道德与法治: '道', 信息技术: '信', 科学: '科' }

export function subjectGlyph(label: string): string {
  return SUBJECT_GLYPHS[label] ?? label.slice(0, 1)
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
 * do not list (a service may report one) stay at the end instead of being dropped.
 */
export function orderSubjects(values: number[], options: ConsoleOption[]): number[] {
  const known = options.map(o => o.value)
  return [...known.filter(v => values.includes(v)), ...[...new Set(values)].filter(v => !known.includes(v))]
}
