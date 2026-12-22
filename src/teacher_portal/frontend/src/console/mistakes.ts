import { getSubjectClass } from '@shared/utils/record'
import { GRADES, REVIEW_STATUSES, SUBJECTS, label } from './options'

/** A Mistake Item as `/teacher/api/console/mistakes` presents it. */
export interface MistakeRow {
  id: string
  studentId: string
  studentName: string | null
  subject: number
  grade: number
  reviewStatus: number
  rootCause: string | null
  images: string[]
  createdAt: string | null
}

export interface MistakePage { items: MistakeRow[], total: number, page: number, pageSize: number }

/** A match from the console's student name search. */
export interface StudentOption { id: string, name: string, grade: number }

/** What an administrator can correct on an item; `student` is null while the item stays where it is. */
export interface MistakeDraft { subject: number, grade: number, student: StudentOption | null }

export interface MistakeChange { field: string, from: string, to: string }

export const subjectLabel = (value: number) => label(SUBJECTS, value)
export const gradeLabel = (value: number) => label(GRADES, value)
export const statusLabel = (value: number) => label(REVIEW_STATUSES, value)
export const studentLabel = (row: MistakeRow) => row.studentName || '未知学生'

const STATUS_TONES: Record<number, string> = { 1: 'cx-status--warn', 2: 'cx-status--ok', 3: 'cx-status--muted' }
export const statusTone = (value: number) => STATUS_TONES[value] ?? 'cx-status--muted'

/** The subject's `data-subject` key; the shared stylesheet owns the colours. */
export const subjectKey = (value: number) => getSubjectClass(subjectLabel(value))

/** The twelve grades by school stage: 小学 一…六, 初中 一…三, 高中 一…三. */
export const GRADE_STAGES = ['小学', '初中', '高中'].map(stage => ({
  stage,
  grades: GRADES.filter(g => g.label.startsWith(stage)).map(g => ({ value: g.value, label: g.label, short: g.label.slice(2, 3) })),
}))

/** What saving the draft would change, field by field. */
export function draftChanges(row: MistakeRow, draft: MistakeDraft): MistakeChange[] {
  const changes: MistakeChange[] = []
  if (draft.subject !== row.subject) changes.push({ field: '学科', from: subjectLabel(row.subject), to: subjectLabel(draft.subject) })
  if (draft.grade !== row.grade) changes.push({ field: '年级', from: gradeLabel(row.grade), to: gradeLabel(draft.grade) })
  if (draft.student && draft.student.id !== row.studentId) changes.push({ field: '学生', from: studentLabel(row), to: draft.student.name })
  return changes
}
