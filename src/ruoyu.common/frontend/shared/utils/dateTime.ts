/**
 * How the portals write a moment for people: by calendar day in local time,
 * 24-hour, no seconds, and the year only when it is not this year.
 *
 *   dayLabel    今天 / 明天 / 昨天 / 12月9日 / 2025年12月9日
 *   momentLabel 今天 15:38 / 12月9日 08:05
 *   weekdayLabel 周五
 *   exactLabel  2026年12月11日 周五 15:38 (for a tooltip beside a short label)
 *
 * Each returns '' when the value is missing or cannot be read as a date.
 */
export type DateInput = string | Date | null | undefined

const pad = (n: number) => String(n).padStart(2, '0')
const startOfDay = (d: Date) => new Date(d.getFullYear(), d.getMonth(), d.getDate()).getTime()

export function toDate(value: DateInput): Date | null {
  if (!value) return null
  const date = value instanceof Date ? value : new Date(value)
  return Number.isNaN(date.getTime()) ? null : date
}

export function dayLabel(value: DateInput, now: Date = new Date()): string {
  const date = toDate(value)
  if (!date) return ''
  // Rounding absorbs the hour a daylight-saving change adds or removes.
  const days = Math.round((startOfDay(date) - startOfDay(now)) / 86400000)
  if (days === 0) return '今天'
  if (days === 1) return '明天'
  if (days === -1) return '昨天'
  const monthDay = `${date.getMonth() + 1}月${date.getDate()}日`
  return date.getFullYear() === now.getFullYear() ? monthDay : `${date.getFullYear()}年${monthDay}`
}

export function clockLabel(value: DateInput): string {
  const date = toDate(value)
  return date ? `${pad(date.getHours())}:${pad(date.getMinutes())}` : ''
}

export function momentLabel(value: DateInput, now: Date = new Date()): string {
  const day = dayLabel(value, now)
  return day ? `${day} ${clockLabel(value)}` : ''
}

export function weekdayLabel(value: DateInput): string {
  const date = toDate(value)
  return date ? `周${'日一二三四五六'[date.getDay()]}` : ''
}

export function exactLabel(value: DateInput): string {
  const date = toDate(value)
  if (!date) return ''
  return `${date.getFullYear()}年${date.getMonth() + 1}月${date.getDate()}日 ${weekdayLabel(date)} ${clockLabel(date)}`
}
