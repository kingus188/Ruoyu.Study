// 共享部分（getSubjectClass / formatTime / formatDateTime）已抽取至
// `src/ruoyu.common/frontend/shared/utils/record.ts`；本文件仅 re-export 以保持 user_portal
// 现有 `@/utils/record` 引用不变，并保留 user_portal 独有的 score / task 工具函数。
export { getSubjectClass, formatTime, formatDateTime } from '@shared/utils/record'

export function getScoreStatusClass(score: number): string {
  if (score >= 90) return 'excellent'
  if (score >= 80) return 'good'
  if (score >= 60) return 'pass'
  return 'fail'
}

export function getScoreStatusText(score: number): string {
  if (score >= 90) return '优秀'
  if (score >= 80) return '良好'
  if (score >= 60) return '及格'
  return '不及格'
}

export function getScoreRingOffset(score: number): number {
  const circumference = 2 * Math.PI * 30
  return circumference * (1 - score / 100)
}

const TASK_EMOJI_MAP: Record<string, string> = {
  vocabulary: '📖',
  homework: '📋',
}

export function getTaskEmoji(taskType?: string): string {
  return TASK_EMOJI_MAP[taskType || ''] || '📌'
}

const TASK_TYPE_LABEL_MAP: Record<string, string> = {
  vocabulary: '背单词',
  homework: '作业任务',
}

export function getTaskTypeLabel(taskType?: string): string {
  return TASK_TYPE_LABEL_MAP[taskType || ''] || '任务'
}
