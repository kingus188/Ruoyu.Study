export interface Exam extends ExamScore {
  id: string
  title: string | null
  subject: number | null
  examDate: string | null
  pageCount: number
  analysisJob: string | null
  resultTotal?: number | null
  resultIncorrect?: number | null
  resultUncertain?: number | null
}
export const subjects = ['全部', '语文', '数学', '英语', '物理', '化学', '生物', '历史', '地理', '政治']
export const subjectName = (id: number) => subjects[id] || '未知学科'

export interface ExamScore {
  score: number | null
  maxScore: number | null
  scoreA?: number | null
  maxScoreA?: number | null
  scoreB?: number | null
  maxScoreB?: number | null
  scoreToken?: string
}

export function copyScores({ score, maxScore, scoreA, maxScoreA, scoreB, maxScoreB, scoreToken }: ExamScore): ExamScore {
  return { score, maxScore, scoreA, maxScoreA, scoreB, maxScoreB, scoreToken }
}

export function sectionText(s: ExamScore) {
  if ([s.scoreA, s.maxScoreA, s.scoreB, s.maxScoreB].every(value => value == null)) return ''
  const a = scoreText({ score: s.scoreA ?? null, maxScore: s.maxScoreA ?? null })
  const b = scoreText({ score: s.scoreB ?? null, maxScore: s.maxScoreB ?? null })
  return `A 卷 ${a} · B 卷 ${b}`
}

export function scoreError(s: ExamScore) {
  for (const [name, score, max] of [['总分', s.score, s.maxScore], ['A 卷', s.scoreA, s.maxScoreA],
    ['B 卷', s.scoreB, s.maxScoreB]] as const) {
    if (score != null && (!Number.isFinite(score) || score < 0)) return name + '实得分不能为负。'
    if (max != null && (!Number.isFinite(max) || max <= 0)) return name + '满分须大于零。'
    if (score != null && max != null && score > max) return name + '实得分不能超过满分。'
  }
  return ''
}
export interface AnalysisCounts { total: number; incorrect: number; uncertain: number }
export type AnalysisState = '' | 'waiting' | 'processing' | 'ready' | 'failed' | 'closed'

const weekdays = ['周日', '周一', '周二', '周三', '周四', '周五', '周六']

// Date-only strings parse as UTC, so read the parts to keep the learner's calendar day.
export function weekday(date: string): string {
  const [y, m, d] = date.split('-').map(Number)
  return y && m && d ? weekdays[new Date(y, m - 1, d).getDay()]! : ''
}

// Consecutive exams of one month share a card; the server order decides the sequence.
export function groupByMonth<T extends { examDate: string | null }>(rows: T[]) {
  const months: { month: string; label: string; items: T[] }[] = []
  for (const exam of rows) {
    const month = exam.examDate?.slice(0, 7) || ''
    let group = months[months.length - 1]
    if (group?.month !== month) {
      group = { month, label: month ? `${month.slice(0, 4)} 年 ${Number(month.slice(5, 7))} 月` : '未注明日期', items: [] }
      months.push(group)
    }
    group.items.push(exam)
  }
  return months
}

export function scoreText(e: ExamScore): string {
  if (e.score == null) return e.maxScore == null ? '成绩待补' : '满分 ' + e.maxScore + ' 分'
  return e.maxScore == null ? e.score + ' 分' : e.score + ' / ' + e.maxScore + ' 分'
}

/** The score split for display: the figure, what follows it, and its share of full marks when both are known.
 *  A missing score reads 成绩待补 even when full marks are known, so a bare “满分 100” never looks like a result. */
export function scoreParts(e: ExamScore): { value: string | null; rest: string; share: number | null } {
  if (e.score == null) return { value: null, rest: '成绩待补', share: null }
  if (e.maxScore == null || e.maxScore <= 0) return { value: String(e.score), rest: '分', share: null }
  return { value: String(e.score), rest: '/ ' + e.maxScore, share: Math.max(0, Math.min(1, e.score / e.maxScore)) }
}

export function analysisLabel(state: AnalysisState, hasJob: boolean): string {
  if (!hasJob || state === 'waiting') return '待分析'
  return { processing: '分析中', ready: '已完成', failed: '分析失败', closed: '已结束', '': '' }[state]
}

/** The plain line shown under the counts, once the counts carry the numbers. */
export function analysisNote(state: AnalysisState, reviewed: boolean | null = null): string {
  if (state === 'ready') return '判错的题已进入上传记录，核对后收录到错题本。'
  if (state === 'failed') return '分析失败，可在上传记录详情重试。'
  if (state === 'closed') return reviewed === true ? '本卷已核对。' : reviewed === false ? '任务在核对完成前已移除。' : '上传记录已结束或已移除。'
  if (state === 'processing') return '分析中，可以稍后回来查看。'
  return ''
}
