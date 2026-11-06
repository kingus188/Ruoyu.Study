export interface ConsoleOption {
  value: number
  label: string
}

export const SUBJECTS: ConsoleOption[] = [
  { value: 1, label: '语文' }, { value: 2, label: '数学' }, { value: 3, label: '英语' },
  { value: 4, label: '物理' }, { value: 5, label: '化学' }, { value: 6, label: '生物' },
  { value: 7, label: '历史' }, { value: 8, label: '地理' }, { value: 9, label: '政治' },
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
