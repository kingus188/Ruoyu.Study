import type { CheckInState, ListeningRosterRow, VocabularyRosterRow } from '@/types/dailyRoster'

/** Time units shared by the roster helpers. */
const MS_PER_SECOND = 1_000
const SECONDS_PER_MINUTE = 60
const MS_PER_MINUTE = 60_000
/** The roster and the class trend cover the seven days ending today. */
const RECENT_DAYS = 7

/**
 * Display rules for the Daily class roster. They only order and label what Student returned;
 * nothing here is written back or changes a check-in.
 */
export type Tone = 'bad' | 'warn'
export interface RosterFlag { key: string; label: string; tone: Tone; weight: number }

/** Due reviews at or above this many groups count as a backlog. */
export const BACKLOG_GROUPS = 3
/** Error-prone words at or above this count are flagged. */
export const MANY_ERRORS = 6
/**
 * Studia decides listening check-ins (strictly more than its goalMs, ADR-0025) and returns the goal on each row.
 * The fallback only covers a Studia released before goalMs and is never used to decide a check-in.
 */
export const FALLBACK_LISTEN_GOAL_MS = 600000

export function listenGoalMs(row?: ListeningRosterRow | null): number {
  const goal = row?.goalMs
  return typeof goal === 'number' && Number.isInteger(goal) && goal > 0 ? goal : FALLBACK_LISTEN_GOAL_MS
}

/** "10 分钟", "7 分 30 秒" or "45 秒". */
export function listenGoalLabel(ms: number): string {
  const total = Math.ceil(ms / MS_PER_SECOND), minutes = Math.floor(total / SECONDS_PER_MINUTE), seconds = total % SECONDS_PER_MINUTE
  return minutes ? (seconds ? `${minutes} 分 ${seconds} 秒` : `${minutes} 分钟`) : `${seconds} 秒`
}

/** Splits a "YYYY-MM-DD" date into its UTC calendar parts. */
function parseUtcParts(date: string): [number, number, number] {
  const [y, m, d] = date.split('-').map(Number)
  return [y, m, d]
}

export function shiftDate(date: string, days: number): string {
  const [y, m, d] = parseUtcParts(date)
  return new Date(Date.UTC(y, m - 1, d + days)).toISOString().slice(0, 10)
}

/** The seven dates ending today, oldest first. */
export function recentDates(today: string): string[] {
  return Array.from({ length: RECENT_DAYS }, (_, index) => shiftDate(today, index - (RECENT_DAYS - 1)))
}

export function weekdayLabel(date: string): string {
  const [y, m, d] = parseUtcParts(date)
  return '日一二三四五六'[new Date(Date.UTC(y, m - 1, d)).getUTCDay()]
}

export function checkInState(row: VocabularyRosterRow, date: string): CheckInState | null {
  return row.checkIns?.days.find(day => day.date === date)?.state ?? null
}

/** Missed days in a row before today; days without settings neither count nor break the run. */
export function missedRun(row: VocabularyRosterRow): number {
  const days = row.checkIns?.days
  if (!days) return 0
  let run = 0
  for (let index = days.length - 1; index >= 0; index--) {
    const state = days[index].state
    if (days[index].date >= (row.checkIns?.today ?? '')) continue
    if (state === 'missed') run++
    else if (state !== 'noPlan') break
  }
  return run
}

export function isBacklog(row: VocabularyRosterRow): boolean {
  return !!row.plan && row.dueReviews != null && row.dueReviews >= BACKLOG_GROUPS * row.plan.dailyNewWords
}

/** Weights order the roster reminders; the heaviest reminder comes first. */
const UNREAD_WEIGHT = 0
const UNSET_WEIGHT = 60
/** A run of missed days outweighs every single-day reminder. */
const MISSED_RUN_WEIGHT = 100
/** Days in a row before the roster reports a run of missed days. */
const MISSED_RUN_DAYS = 3
const YESTERDAY_MISSED_WEIGHT = 90
const BACKLOG_WEIGHT = 50
const ERRORS_WEIGHT = 40

export function vocabularyFlags(row: VocabularyRosterRow): RosterFlag[] {
  if (!row.available) return [{ key: 'unavailable', label: '读取失败', tone: 'warn', weight: UNREAD_WEIGHT }]
  const flags: RosterFlag[] = []
  if (!row.plan) flags.push({ key: 'unset', label: '未设置', tone: 'warn', weight: UNSET_WEIGHT })
  const run = missedRun(row)
  if (run >= MISSED_RUN_DAYS) flags.push({ key: 'missed', label: `已 ${run} 天未完成`, tone: 'bad', weight: MISSED_RUN_WEIGHT + run })
  else if (row.checkIns && checkInState(row, shiftDate(row.checkIns.today, -1)) === 'missed') flags.push({ key: 'missed', label: '昨天未完成', tone: 'bad', weight: YESTERDAY_MISSED_WEIGHT })
  if (isBacklog(row)) flags.push({ key: 'backlog', label: '复习积压', tone: 'warn', weight: BACKLOG_WEIGHT })
  if ((row.errorProne?.total ?? 0) >= MANY_ERRORS) flags.push({ key: 'errors', label: '易错词偏多', tone: 'warn', weight: ERRORS_WEIGHT })
  return flags.sort((a, b) => b.weight - a.weight)
}

export type VocabularyFilter = 'all' | 'attention' | 'missed' | 'today' | 'backlog' | 'unset'
export const VOCABULARY_FILTERS: { id: VocabularyFilter; label: string }[] = [
  { id: 'all', label: '全部' },
  { id: 'attention', label: '需关注' },
  { id: 'missed', label: '昨天未完成' },
  { id: 'today', label: '今天已完成' },
  { id: 'backlog', label: '复习积压' },
  { id: 'unset', label: '未设置' },
]

export function matchesVocabularyFilter(row: VocabularyRosterRow, filter: VocabularyFilter): boolean {
  if (filter === 'all') return true
  if (filter === 'attention') return vocabularyFlags(row).length > 0
  if (filter === 'missed') return !!row.checkIns && checkInState(row, shiftDate(row.checkIns.today, -1)) === 'missed'
  if (filter === 'today') return !!row.checkIns && checkInState(row, row.checkIns.today) === 'checkedIn'
  if (!row.available) return false
  if (filter === 'backlog') return isBacklog(row)
  return !row.plan
}

/** The roster lists students needing attention first: more and heavier reminders weigh more. */
export function vocabularyAttention(row: VocabularyRosterRow): number {
  return vocabularyFlags(row).reduce((sum, flag) => sum + flag.weight, 0)
}

export interface TrendDay { date: string; done: number; total: number; today: boolean }

/** Students who checked in on each recent day, out of those with settings on that day. */
export function vocabularyTrend(rows: VocabularyRosterRow[], today: string): TrendDay[] {
  return recentDates(today).map(date => {
    const states = rows.map(row => checkInState(row, date)).filter(state => state && state !== 'noPlan' && state !== 'future')
    return { date, done: states.filter(state => state === 'checkedIn').length, total: states.length, today: date === today }
  })
}

export function listeningDay(row: ListeningRosterRow, date: string) {
  return row.days?.find(day => day.date === date) ?? null
}

/** Listened minutes on a day; null before tracking started or when not read. */
export function listenedMinutes(row: ListeningRosterRow, date: string): number | null {
  const ms = listeningDay(row, date)?.listenedMs
  return ms === null || ms === undefined ? null : Math.floor(ms / MS_PER_MINUTE)
}

export function weekPasses(row: ListeningRosterRow): number {
  const recent = row.today ? recentDates(row.today) : []
  return (row.days ?? []).filter(day => recent.includes(day.date) && day.completed).length
}

/** True when nothing was heard on any tracked day of the last seven, at least one of them before today. */
export function silentWeek(row: ListeningRosterRow): boolean {
  if (!row.available || !row.today) return false
  const tracked = recentDates(row.today).map(date => listeningDay(row, date)).filter(day => day && day.listenedMs !== null)
  return tracked.some(day => day!.date < row.today!) && tracked.every(day => day!.listenedMs === 0)
}

export function listeningFlags(row: ListeningRosterRow): RosterFlag[] {
  if (!row.available || !row.today) return [{ key: 'unavailable', label: '读取失败', tone: 'warn', weight: 0 }]
  if (silentWeek(row)) return [{ key: 'silent', label: '近 7 天没听', tone: 'bad', weight: 100 }]
  const yesterday = listeningDay(row, shiftDate(row.today, -1))
  return yesterday && yesterday.listenedMs !== null && !yesterday.completed ? [{ key: 'short', label: '昨天未达标', tone: 'warn', weight: 50 }] : []
}

export type ListeningFilter = 'all' | 'attention' | 'missed' | 'today' | 'silent'
export const LISTENING_FILTERS: { id: ListeningFilter; label: string }[] = [
  { id: 'all', label: '全部' },
  { id: 'attention', label: '需关注' },
  { id: 'missed', label: '昨天未达标' },
  { id: 'today', label: '今天已达标' },
  { id: 'silent', label: '近 7 天没听' },
]

export function matchesListeningFilter(row: ListeningRosterRow, filter: ListeningFilter): boolean {
  if (filter === 'all') return true
  if (filter === 'attention') return listeningFlags(row).length > 0
  if (!row.available || !row.today) return false
  if (filter === 'today') return !!listeningDay(row, row.today)?.completed
  if (filter === 'silent') return silentWeek(row)
  const yesterday = listeningDay(row, shiftDate(row.today, -1))
  return !!yesterday && yesterday.listenedMs !== null && !yesterday.completed
}

export function listeningAttention(row: ListeningRosterRow): number {
  return listeningFlags(row).reduce((sum, flag) => sum + flag.weight, 0)
}

/** Students over ten minutes on each recent day, out of those already tracked that day. */
export function listeningTrend(rows: ListeningRosterRow[], today: string): TrendDay[] {
  return recentDates(today).map(date => {
    const days = rows.map(row => listeningDay(row, date)).filter(day => day && day.listenedMs !== null)
    return { date, done: days.filter(day => day!.completed).length, total: days.length, today: date === today }
  })
}
