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

export interface ConsoleAccount {
  userId: string
  username: string | null
  displayName: string | null
  phone: string | null
  /** From account search; false for an account disabled in SignaCore. */
  isActive?: boolean | null
}

export function accountLabel(account: ConsoleAccount): string {
  return account.username || account.displayName || account.phone || account.userId.slice(0, 8)
}

export function optionLabel(options: ConsoleOption[], value: number): string {
  return options.find(o => o.value === value)?.label ?? `#${value}`
}

/** Student timestamps are Unix seconds; the date is shown in Beijing time. */
export function formatDate(epochSeconds: number): string {
  if (!epochSeconds) return '—'
  return new Date((epochSeconds + 8 * 3600) * 1000).toISOString().slice(0, 10)
}
