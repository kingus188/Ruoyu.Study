/** Day states of the vocabulary check-in calendar (Student check-ins contract). */
export type VocabularyCheckInState = 'checkedIn' | 'missed' | 'noPlan' | 'pending' | 'future'
export interface VocabularyCheckInDay { date: string; state: VocabularyCheckInState }
export interface VocabularyCheckIns {
  studentId: string
  today: string
  firstPlanDate: string | null
  totalCheckInDays: number
  currentStreak: number
  days: VocabularyCheckInDay[]
}

const pad = (value: number) => String(value).padStart(2, '0')
/** yyyy-MM-dd of a local calendar date. */
export const isoDate = (date: Date) => `${date.getFullYear()}-${pad(date.getMonth() + 1)}-${pad(date.getDate())}`
/** Parses yyyy-MM-dd as a local calendar date (no UTC shift). */
export const parseDate = (value: string) => { const [y, m, d] = value.split('-').map(Number); return new Date(y!, m! - 1, d!) }
export const addDays = (value: string, days: number) => { const date = parseDate(value); date.setDate(date.getDate() + days); return isoDate(date) }
/** Monday-first weekday index, Monday = 0. */
export const mondayIndex = (value: string) => (parseDate(value).getDay() + 6) % 7
/** The Monday-to-Sunday week containing the date. */
export const weekRange = (value: string) => { const from = addDays(value, -mondayIndex(value)); return { from, to: addDays(from, 6) } }
/** First and last day of the month (yyyy-MM) as yyyy-MM-dd. */
export const monthRange = (month: string) => {
  const [y, m] = month.split('-').map(Number)
  return { from: `${month}-01`, to: isoDate(new Date(y!, m!, 0)) }
}
export const shiftMonth = (month: string, delta: number) => {
  const [y, m] = month.split('-').map(Number)
  const date = new Date(y!, m! - 1 + delta, 1)
  return `${date.getFullYear()}-${pad(date.getMonth() + 1)}`
}
export const checkInStateLabel: Record<VocabularyCheckInState, string> = {
  checkedIn: '已打卡', missed: '未打卡', noPlan: '无计划', pending: '今天未完成', future: '',
}
