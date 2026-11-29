// 共享部分（getSubjectClass / formatTime / formatDateTime）已抽取至
// `src/ruoyu.common/frontend/shared/utils/record.ts`；本文件仅 re-export 以保持 user_portal
// 现有 `@/utils/record` 引用不变，并保留 user_portal 独有的 task 工具函数。
export { getSubjectClass, formatTime, formatDateTime } from '@shared/utils/record'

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
