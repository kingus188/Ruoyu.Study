export interface VocabularyBook {
  id: string
  bookName: string
  description?: string | null
  category?: string | null
  educationLevel?: string | null
  grade?: string | null
}
export interface VocabularyUnit {
  id: string
  number: number
  title?: string | null
  wordCount: number
  meaningCount: number
}
/** One book of a plan scope: ordered units, null or empty = whole book. */
export interface VocabularyPlanSegment {
  bookId: string
  unitIds: string[] | null
}
export interface VocabularyPlan {
  id: string
  studentId: string
  /** First book (compatibility field); the full scope is in segments. */
  bookId: string
  unitIds: string[] | null
  /** Ordered books (ADR-0019 continuous plans); responses from older Student versions omit it. */
  segments?: VocabularyPlanSegment[] | null
  dailyNewWords: number
  controller: 'Student' | 'Teacher'
  controllerTeacherId?: string | null
  status: 'Active' | 'Completed' | 'Ended'
  startDate: string
  totalWords: number
  version: number
  createdAt: string
  updatedAt: string
  /** Latest teacher parameter change (UTC ISO), only on GET plan's active; absent from older Student versions. */
  teacherAdjustedAt?: string | null
}
export interface VocabularyPlans { active: VocabularyPlan | null; latestFinished: VocabularyPlan | null }

/** Ordered books of a plan; a response without segments is one book. */
export const planSegments = (plan: VocabularyPlan): VocabularyPlanSegment[] =>
  plan.segments?.length ? plan.segments : [{ bookId: plan.bookId, unitIds: plan.unitIds }]

const isoInstant = /^(\d{4})-(\d{2})-(\d{2})T(\d{2}):(\d{2})(?::(\d{2})(?:\.\d+)?)?(?:Z|[+-]\d{2}:\d{2})$/
/**
 * Local "M 月 D 日" of a teacher adjustment, or '' when the value is missing, not a valid ISO instant,
 * or outside the trailing `withinDays` days by the client clock.
 */
export function teacherAdjustedDay(value: unknown, withinDays?: number, now = Date.now()): string {
  const match = typeof value === 'string' ? isoInstant.exec(value) : null
  if (!match) return ''
  const [year, month, day, hour, minute] = match.slice(1, 6).map(Number)
  const second = Number(match[6] ?? 0)
  const calendar = new Date(Date.UTC(year, month - 1, day))
  if (calendar.getUTCMonth() !== month - 1 || calendar.getUTCDate() !== day || hour > 23 || minute > 59 || second > 59) return ''
  const time = Date.parse(value as string)
  if (!Number.isFinite(time) || (withinDays !== undefined && (time > now || now - time > withinDays * 86400000))) return ''
  const local = new Date(time)
  return `${local.getMonth() + 1} 月 ${local.getDate()} 日`
}
