import type { ConsoleOption } from '@shared/utils/consoleLists'

export type { ConsoleOption }

export const SUBJECTS: ConsoleOption[] = [
  { value: 1, label: '语文' }, { value: 2, label: '数学' }, { value: 3, label: '英语' },
  { value: 4, label: '物理' }, { value: 5, label: '化学' }, { value: 6, label: '生物' },
  { value: 7, label: '历史' }, { value: 8, label: '地理' }, { value: 9, label: '政治' },
]

export const GRADES: ConsoleOption[] = [
  '小学一年级', '小学二年级', '小学三年级', '小学四年级', '小学五年级', '小学六年级',
  '初中一年级', '初中二年级', '初中三年级', '高中一年级', '高中二年级', '高中三年级',
].map((label, i) => ({ value: i + 1, label }))

/** Mistake Learning's review statuses. */
export const REVIEW_STATUSES: ConsoleOption[] = [
  { value: 1, label: '待审核' }, { value: 2, label: '已确认' }, { value: 3, label: '已退回' },
]

export function label(options: ConsoleOption[], value: number): string {
  return options.find(o => o.value === value)?.label ?? `#${value}`
}

/** Unix seconds or an ISO string, shown as a Beijing date and time. */
export function formatTime(value: number | string | null): string {
  if (value === null || value === '' || value === 0) return '—'
  const ms = typeof value === 'number' ? value * 1000 : Date.parse(value)
  if (Number.isNaN(ms)) return String(value)
  return new Date(ms + 8 * 3600_000).toISOString().slice(0, 16).replace('T', ' ')
}

/** Images go through Teacher Portal's existing image redirect, under the /teacher prefix. */
export function imageUrl(path: string, full = false): string {
  return `/teacher/api/image?path=${encodeURIComponent(path)}&size=${full ? 'full' : 'medium'}`
}
