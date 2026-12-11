import { dayLabel, momentLabel } from './dateTime'

const SUBJECT_CLASS_MAP: Record<string, string> = {
  '数学': 'math',
  '语文': 'chinese',
  '英语': 'english',
  '物理': 'physics',
  '化学': 'chemistry',
  '生物': 'biology',
  '历史': 'history',
  '地理': 'geography',
  '政治': 'politics',
}

export function getSubjectClass(subject: string): string {
  return SUBJECT_CLASS_MAP[subject] || 'default'
}

/** The day a record was made: 今天 / 昨天 / 12月9日. */
export function formatTime(dateStr: string): string {
  return dayLabel(dateStr)
}

/** The day and time a record was made: 今天 15:38 / 12月9日 08:05. */
export function formatDateTime(dateStr: string): string {
  return momentLabel(dateStr)
}
