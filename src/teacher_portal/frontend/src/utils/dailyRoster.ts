import type { CheckInState, ListeningRosterRow, VocabularyRosterRow } from '@/types/dailyRoster'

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
/** Strictly more than ten minutes counts as a listening check-in (ADR-0025). */
export const LISTEN_PASS_MS = 600000

export function shiftDate(date: string, days: number): string {
  const [y, m, d] = date.split('-').map(Number)
  return new Date(Date.UTC(y, m - 1, d + days)).toISOString().slice(0, 10)
}

/** The seven dates ending today, oldest first. */
export function recentDates(today: string): string[] {
  return Array.from({ length: 7 }, (_, index) => shiftDate(today, index - 6))
}

export function weekdayLabel(date: string): string {
  const [y, m, d] = date.split('-').map(Number)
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
  return !!row.plan && row.dueReviews !== undefined && row.dueReviews >= BACKLOG_GROUPS * row.plan.dailyNewWords
}

export function vocabularyFlags(row: VocabularyRosterRow): RosterFlag[] {
  if (!row.available) return [{ key: 'unavailable', label: '读取失败', tone: 'warn', weight: 0 }]
  const flags: RosterFlag[] = []
  if (!row.plan) flags.push({ key: 'unset', label: '未设置', tone: 'warn', weight: 60 })
  const run = missedRun(row)
  if (run >= 3) flags.push({ key: 'missed', label: `已 ${run} 天未完成`, tone: 'bad', weight: 100 + run })
  else if (row.checkIns && checkInState(row, shiftDate(row.checkIns.today, -1)) === 'missed') flags.push({ key: 'missed', label: '昨天未完成', tone: 'bad', weight: 90 })
  if (isBacklog(row)) flags.push({ key: 'backlog', label: '复习积压', tone: 'warn', weight: 50 })
  if ((row.errorProne?.total ?? 0) >= MANY_ERRORS) flags.push({ key: 'errors', label: '易错词偏多', tone: 'warn', weight: 40 })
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
  if (!row.available) return false
  if (filter === 'missed') return !!row.checkIns && checkInState(row, shiftDate(row.checkIns.today, -1)) === 'missed'
  if (filter === 'today') return !!row.checkIns && checkInState(row, row.checkIns.today) === 'checkedIn'
  if (filter === 'backlog') return isBacklog(row)
  return !row.plan
}

export type VocabularySort = 'attention' | 'streak' | 'mastered' | 'due' | 'errors' | 'name'
export const VOCABULARY_SORTS: { id: VocabularySort; label: string }[] = [
  { id: 'attention', label: '需关注优先' },
  { id: 'streak', label: '连续打卡' },
  { id: 'mastered', label: '已掌握' },
  { id: 'due', label: '待复习' },
  { id: 'errors', label: '易错词' },
  { id: 'name', label: '姓名' },
]

/** Larger first, except name; unknown values sort last. */
export function vocabularySortValue(row: VocabularyRosterRow, sort: VocabularySort): number {
  if (sort === 'attention') return vocabularyFlags(row).reduce((sum, flag) => sum + flag.weight, 0)
  if (sort === 'streak') return row.checkIns?.currentStreak ?? -1
  if (sort === 'mastered') return row.vocabularySize ?? -1
  if (sort === 'due') return row.dueReviews ?? -1
  if (sort === 'errors') return row.errorProne?.total ?? -1
  return 0
}

export interface TrendDay { date: string; done: number; total: number; today: boolean }

/** Students who checked in on each recent day, out of those with settings on that day. */
export function vocabularyTrend(rows: VocabularyRosterRow[], today: string): TrendDay[] {
  return recentDates(today).map(date => {
    const states = rows.map(row => checkInState(row, date)).filter(state => state && state !== 'noPlan' && state !== 'future')
    return { date, done: states.filter(state => state === 'checkedIn').length, total: states.length, today: date === today }
  })
}

export interface CommonWord { key: string; word: string; meaning: string; studentIds: string[] }

/** Words listed for two or more students, most shared first. */
export function commonErrorWords(rows: VocabularyRosterRow[]): CommonWord[] {
  const words = new Map<string, CommonWord>()
  for (const row of rows) {
    for (const item of row.errorProne?.items ?? []) {
      const key = `${item.wordKey}\u0000${item.meaningKey}`
      const entry = words.get(key) ?? { key, word: item.word, meaning: item.meaning, studentIds: [] }
      if (!entry.studentIds.includes(row.studentId)) entry.studentIds.push(row.studentId)
      words.set(key, entry)
    }
  }
  return [...words.values()].filter(entry => entry.studentIds.length >= 2)
    .sort((a, b) => b.studentIds.length - a.studentIds.length || a.word.localeCompare(b.word))
}

export function listeningDay(row: ListeningRosterRow, date: string) {
  return row.days?.find(day => day.date === date) ?? null
}

/** Listened minutes on a day; null before tracking started or when not read. */
export function listenedMinutes(row: ListeningRosterRow, date: string): number | null {
  const ms = listeningDay(row, date)?.listenedMs
  return ms === null || ms === undefined ? null : Math.floor(ms / 60000)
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

export type ListeningSort = 'attention' | 'week' | 'month' | 'today' | 'name'
export const LISTENING_SORTS: { id: ListeningSort; label: string }[] = [
  { id: 'attention', label: '需关注优先' },
  { id: 'week', label: '近 7 天达标' },
  { id: 'month', label: '本月达标' },
  { id: 'today', label: '今天时长' },
  { id: 'name', label: '姓名' },
]

export function listeningSortValue(row: ListeningRosterRow, sort: ListeningSort): number {
  if (sort === 'attention') return listeningFlags(row).reduce((sum, flag) => sum + flag.weight, 0)
  if (!row.available || !row.today) return -1
  if (sort === 'week') return weekPasses(row)
  if (sort === 'month') return row.monthCheckIns ?? -1
  if (sort === 'today') return listeningDay(row, row.today)?.listenedMs ?? -1
  return 0
}

/** Students over ten minutes on each recent day, out of those already tracked that day. */
export function listeningTrend(rows: ListeningRosterRow[], today: string): TrendDay[] {
  return recentDates(today).map(date => {
    const days = rows.map(row => listeningDay(row, date)).filter(day => day && day.listenedMs !== null)
    return { date, done: days.filter(day => day!.completed).length, total: days.length, today: date === today }
  })
}
