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
