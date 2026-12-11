export interface HomeworkDateRange { start: string; end: string }

const MS_PER_DAY = 86_400_000
const MAX_RANGE_DAYS = 90

export function localDate(date = new Date()): string {
  return `${date.getFullYear()}-${String(date.getMonth() + 1).padStart(2, '0')}-${String(date.getDate()).padStart(2, '0')}`
}

export function recentHomeworkRange(days = 14): HomeworkDateRange {
  const today = new Date(), start = new Date(today)
  start.setDate(start.getDate() - days + 1)
  return { start: localDate(start), end: localDate(today) }
}

export function homeworkRangeError(range: HomeworkDateRange): string {
  const validDate = (value: string) => /^\d{4}-\d{2}-\d{2}$/.test(value) && localDate(new Date(`${value}T00:00:00`)) === value
  if (!validDate(range.start) || !validDate(range.end)) return '请选择完整的起止日期。'
  if (range.start > range.end) return '开始日期不能晚于结束日期。'
  if (range.end > localDate()) return '结束日期不能晚于今天。'
  const days = (Date.parse(`${range.end}T00:00:00Z`) - Date.parse(`${range.start}T00:00:00Z`)) / MS_PER_DAY + 1
  return days > MAX_RANGE_DAYS ? `单次最多查询 ${MAX_RANGE_DAYS} 天，请缩短日期范围。` : ''
}

// Keep each midnight's own offset: a range crossing a DST change need not last a multiple of 24 hours.
export function homeworkDateBounds(range: HomeworkDateRange): { createdFrom: string; createdBefore: string } {
  const boundary = (date: Date) => {
    const offset = -date.getTimezoneOffset(), absolute = Math.abs(offset)
    return `${localDate(date)}T00:00:00${offset >= 0 ? '+' : '-'}${String(Math.floor(absolute / 60)).padStart(2, '0')}:${String(absolute % 60).padStart(2, '0')}`
  }
  const start = new Date(`${range.start}T00:00:00`), before = new Date(`${range.end}T00:00:00`)
  before.setDate(before.getDate() + 1)
  return { createdFrom: boundary(start), createdBefore: boundary(before) }
}
