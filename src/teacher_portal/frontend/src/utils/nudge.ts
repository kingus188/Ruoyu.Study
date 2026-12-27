import type { ListeningRosterRow, VocabularyRosterRow } from '@/types/dailyRoster'
import { checkInState, isBacklog, listenGoalLabel, listenGoalMs, listeningDay, missedRun, shiftDate, silentWeek } from './dailyRoster'

/** Time units used by the reminder texts. */
const MS_PER_MINUTE = 60_000
const MS_PER_DAY = 86_400_000
const MS_PER_HOUR = 3_600_000
/** Beijing is UTC+8 (ADR-0025). */
const BEIJING_OFFSET_HOURS = 8

/**
 * Reminder texts for 催一下. Each builder returns null when there is nothing to remind, which
 * also hides the button. The text speaks to the student by full name and ends with the link.
 * Nothing here is written back; the teacher sends the text from their own WeChat or Messages.
 */
export type NudgeKind = 'vocabulary' | 'listening' | 'homework'

export function vocabularyNudge(row: VocabularyRosterRow, name: string, link: string): string | null {
  if (!row.available || !row.plan || !row.checkIns) return null
  if (checkInState(row, row.checkIns.today) !== 'pending') return null
  const run = missedRun(row)
  const backlog = isBacklog(row) ? `（还有 ${row.dueReviews} 个单词待复习）` : ''
  if (run >= 3) return `${name}，背单词已经连续 ${run} 天没完成了${backlog}，今天一定要补上哦：${link}`
  if (checkInState(row, shiftDate(row.checkIns.today, -1)) === 'missed') return `${name}，昨天的背单词没完成${backlog}，今天记得完成哦：${link}`
  return `${name}，今天的背单词还没完成${backlog}，记得完成哦：${link}`
}

export function listeningNudge(row: ListeningRosterRow, name: string, link: string): string | null {
  if (!row.available || !row.today) return null
  const today = listeningDay(row, row.today)
  // Before tracking starts there is nothing to listen to yet.
  if (!today || today.listenedMs === null || today.completed) return null
  const goal = listenGoalLabel(listenGoalMs(row))
  if (silentWeek(row)) return `${name}，已经一周没听课文了，今天记得听 ${goal}以上哦：${link}`
  const minutes = Math.floor(today.listenedMs / MS_PER_MINUTE)
  if (minutes > 0) return `${name}，今天的听课文还没达标（已听 ${minutes} 分钟），记得听 ${goal}以上哦：${link}`
  if (today.listenedMs > 0) return `${name}，今天的听课文还没达标（已听不足 1 分钟），记得听 ${goal}以上哦：${link}`
  return `${name}，今天还没听课文，记得听 ${goal}以上哦：${link}`
}

export interface HomeworkNudgeInput {
  title?: string | null
  /** 1 = waiting for the student to submit. */
  status?: number | null
  deadline?: string | null
}

export function homeworkNudge(item: HomeworkNudgeInput, name: string, link: string, now: Date): string | null {
  if (Number(item.status) !== 1) return null
  const title = item.title?.trim() || '作业'
  const deadline = item.deadline ? new Date(item.deadline) : null
  if (deadline && !Number.isNaN(deadline.getTime())) {
    if (deadline.getTime() < now.getTime()) return `${name}，作业《${title}》已经过了截止时间，请尽快提交哦：${link}`
    return `${name}，作业《${title}》还没提交，截止时间是${deadlineLabel(deadline, now)}，记得按时提交哦：${link}`
  }
  return `${name}，作业《${title}》还没提交，记得完成哦：${link}`
}

export interface CheckInNudgeInput {
  title?: string | null
  actualDays: number
  requiredDays: number
}

export function checkInNudge(item: CheckInNudgeInput, name: string, link: string): string {
  const title = item.title?.trim() || '打卡任务'
  return `${name}，今天的《${title}》打卡还没完成（已打卡 ${item.actualDays}/${item.requiredDays} 天），记得完成哦：${link}`
}

const pad = (value: number) => String(value).padStart(2, '0')

/** 今天 20:00 / 明天 08:30 / 11月12日 20:00, in the teacher's local time like the homework card. */
export function deadlineLabel(deadline: Date, now: Date): string {
  const time = `${pad(deadline.getHours())}:${pad(deadline.getMinutes())}`
  const day = (date: Date) => new Date(date.getFullYear(), date.getMonth(), date.getDate()).getTime()
  const days = Math.round((day(deadline) - day(now)) / MS_PER_DAY)
  if (days === 0) return `今天 ${time}`
  if (days === 1) return `明天 ${time}`
  return `${deadline.getMonth() + 1}月${deadline.getDate()}日 ${time}`
}

/** One mark per reminder target; a check-in and a normal homework both use their homework id. */
export function nudgeKey(kind: NudgeKind, studentId: string, targetId?: string | null): string {
  return targetId ? `${kind}:${studentId}:${targetId}` : `${kind}:${studentId}`
}

const KIND_LABELS: Record<NudgeKind, string> = { vocabulary: '背单词', listening: '听课文', homework: '作业' }

/** What a reminder is about, read back from its `nudgeKey`, for the panel's subtitle. */
export function nudgeKindLabel(key: string): string | null {
  const kind = key.split(':', 1)[0] as NudgeKind
  return KIND_LABELS[kind] ?? null
}

/**
 * Splits a reminder into its sentence and the trailing link, so the panel can show the link on one
 * shortened line. Both parts stay in the text the teacher copies.
 */
export function splitNudgeText(text: string): { message: string; link: string | null } {
  const match = /(https?:\/\/\S+)\s*$/.exec(text)
  if (!match || match.index === 0) return { message: text, link: null }
  return { message: text.slice(0, match.index), link: match[1] }
}

/** The Beijing calendar date (ADR-0025) that the 今天已催 marks belong to. */
export function beijingDate(now: Date): string {
  return new Date(now.getTime() + BEIJING_OFFSET_HOURS * MS_PER_HOUR).toISOString().slice(0, 10)
}

export interface NudgeMarks { date: string; keys: string[] }

/** Marks from another day are dropped, so the button resets at Beijing midnight. */
export function readNudgeMarks(raw: string | null, today: string): Set<string> {
  try {
    const parsed = raw ? JSON.parse(raw) as Partial<NudgeMarks> : null
    if (parsed?.date !== today || !Array.isArray(parsed.keys)) return new Set()
    return new Set(parsed.keys.filter((key): key is string => typeof key === 'string'))
  } catch {
    return new Set()
  }
}
