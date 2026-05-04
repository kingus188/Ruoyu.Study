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

export function formatTime(dateStr: string): string {
  if (!dateStr) return ''
  const date = new Date(dateStr)
  const now = new Date()
  const diff = now.getTime() - date.getTime()
  const day = 24 * 60 * 60 * 1000
  if (diff < day) return '今天'
  if (diff < 2 * day) return '昨天'
  if (diff < 7 * day) return `${Math.floor(diff / day)}天前`
  return date.toLocaleDateString('zh-CN', { month: 'short', day: 'numeric' })
}

export function formatDateTime(dateStr: string): string {
  if (!dateStr) return ''
  const date = new Date(dateStr)
  return date.toLocaleDateString('zh-CN', {
    month: 'short',
    day: 'numeric',
    hour: '2-digit',
    minute: '2-digit',
  })
}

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
