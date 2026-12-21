import type { ConsoleOption } from '@shared/utils/consoleLists'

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
export {
  formatDate, orderSubjects, pageWindow, relativeDay, subjectGlyph, type ConsoleOption,
} from '@shared/utils/consoleLists'

export function optionLabel(options: ConsoleOption[], value: number): string {
  return options.find(o => o.value === value)?.label ?? `#${value}`
}

/** 小学三年级 → { stage: '小学', year: '三年级' }; any other label stays whole. */
export function gradeParts(label: string): { stage: string, year: string } {
  const match = /^(小学|初中|高中)(.+)$/.exec(label)
  return match ? { stage: match[1], year: match[2] } : { stage: '', year: label }
}
