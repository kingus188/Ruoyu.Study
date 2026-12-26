export type Fetcher = (url: string, init?: RequestInit) => Promise<Response>
export interface Context {
  studentId: string
  fetcher: Fetcher
  teacher?: boolean
}
export interface Stats {
  original: number
  attempts: number
  wrong: number
  blank: number
  latest?: string
  outcome?: string
  effective: string
  open: boolean
}
export interface Source {
  statement?: string
  examId?: string
  id: string
  questionId: string
  subject: number
  grade: number
  linked: boolean
  added: boolean
  collectedAt: string
  stats?: Stats
}
export interface Picture {
  key: string
  path: string
  printWidthMm: number
}
export interface Question {
  id: string
  subject: number
  content: string
  options: string[]
  picturePaths: string[]
  pictures?: Picture[]
  answerSpaceMm: number
}
export interface Choice {
  id: string
  selected: boolean
  spaceMm: number | null
  breakBefore: boolean
  pictureWidthsMm?: Record<string, number> | null
}
export interface List {
  subject: number
  version: number
  draft: { title: string; items: Choice[] }
}
export interface Book {
  records: Source[]
  questions: Question[]
  lists: List[]
}
export interface Part {
  label: string
  response: string
  verdict: string
}
export interface Result {
  parts: Part[]
  crops: { page: number; x: number; y: number; w: number; h: number }[]
  answer: string
  cause: string
  solution: string
  trend: string
  outcome: string
}
export interface Item {
  id: string
  number: number
  result?: Result
  region: { start: number; end: number }
}
export interface Summary {
  id: string
  title: string
  state: string
  subject: number
  assignedAt: string
  deadline?: string
  submittedAt?: string
  confirmedAt?: string
  comment: string
  version: number
  pageCount: number
  canCancel: boolean
  todo: boolean
  late: boolean
  total: number
  correct: number
  wrong: number
  blank: number
}
export interface Detail {
  summary: Summary
  items: Item[]
  pages: number[]
  confirmer?: string
}
export const subjects = ['', '语文', '数学', '英语', '物理', '化学', '生物', '历史', '地理', '政治']
/** Grade names as the backend's GradeConstants shows them, by grade number from 1. */
const grades = ['一年级', '二年级', '三年级', '四年级', '五年级', '六年级', '初一', '初二', '初三', '高一', '高二', '高三']
export const gradeName = (grade: number) => grades[grade - 1] ?? '年级未设置'
export const outcomes: Record<string, string> = {
  new: '未重练',
  correct: '正确',
  wrong: '错误',
  blank: '未作答',
  uncertain: '待判定',
}
export const states: Record<string, string> = {
  pending: '待提交',
  submitted: '待批改',
  grading: '批改中',
  failed: '批改失败',
  review: '待确认',
  completed: '已完成',
  canceled: '已取消',
}
/** Print settings of one listed question: its own override, else the catalog default. */
export const answerSpace = (item: Choice, question?: Question) => item.spaceMm ?? question?.answerSpaceMm ?? 0
export const pictureWidth = (item: Choice, picture: Picture) => item.pictureWidthsMm?.[picture.key] ?? picture.printWidthMm
export const isAdjusted = (item: Choice, question?: Question) => layoutFacts(item, question).some((fact) => fact.adjusted)
/** What the layout of one question comes to, and which of it differs from the defaults. */
export function layoutFacts(item: Choice, question?: Question) {
  const space = answerSpace(item, question),
    pictures = question?.pictures || [],
    widths = pictures.map((picture) => pictureWidth(item, picture))
  return [
    { text: space ? '留白 ' + space + ' mm' : '不留白', adjusted: space !== (question?.answerSpaceMm ?? 0) },
    ...(widths.length
      ? [{ text: '图宽 ' + widths.join('、') + ' mm', adjusted: widths.some((width, i) => width !== pictures[i]!.printWidthMm) }]
      : []),
    ...(item.breakBefore ? [{ text: '另起一页', adjusted: true }] : []),
  ]
}
export const layoutSummary = (item: Choice, question?: Question) => layoutFacts(item, question).map((fact) => fact.text).join('，')
/**
 * Whether two renderings of a page carry the same content. The page total printed in the foot changes on
 * every page when the paper grows or shrinks, so the 12 mm foot margin is left out. Without a canvas, or
 * when an image cannot be read, different data counts as different content.
 */
export async function samePage(a: string, b: string) {
  if (a === b) return true
  try {
    const [first, second] = await Promise.all([a, b].map(async (source) => {
      const image = new Image()
      image.src = source
      await image.decode()
      const canvas = document.createElement('canvas')
      canvas.width = 420
      canvas.height = 594
      const context = canvas.getContext('2d', { willReadFrequently: true })!
      context.drawImage(image, 0, 0, canvas.width, canvas.height)
      return context.getImageData(0, 0, canvas.width, Math.floor((canvas.height * (297 - 12)) / 297)).data
    }))
    return first!.every((value, i) => Math.abs(value - second![i]!) < 24)
  } catch {
    return false
  }
}
export function day(iso: string) {
  const d = new Date(iso)
  return [
    d.getFullYear(),
    String(d.getMonth() + 1).padStart(2, '0'),
    String(d.getDate()).padStart(2, '0'),
  ].join('-')
}
export async function send(ctx: Context, op: string, body: object = {}) {
  const response = await ctx.fetcher(
    '/api/homework/repractice/' + encodeURIComponent(ctx.studentId) + '/' + op,
    {
      method: 'POST',
      headers: { 'Content-Type': 'application/json' },
      body: JSON.stringify(body),
    },
  ).catch((error: unknown) => {
    // fetch reports a lost connection as a TypeError in the browser's own words.
    throw error instanceof TypeError ? new Error('网络连接异常，请检查网络后重试') : error
  })
  if (!response.ok) {
    const info = await response.json().catch(() => null)
    throw new Error(
      info?.message || (response.status === 403 ? '无权访问此学生或学科' : '暂时无法完成操作，请重试'),
    )
  }
  return response
}
export async function request<T>(ctx: Context, op: string, body: object = {}): Promise<T> {
  return (await send(ctx, op, body)).json()
}
export function message(error: unknown) {
  return error instanceof Error ? error.message : '操作失败，请重试'
}
export function changed() {
  window.dispatchEvent(new Event('practice-change'))
}
export function blankFilters() {
  return {
    periods: [] as number[],
    subjects: [] as number[],
    grades: [] as number[],
    states: [] as string[],
    links: [] as string[],
    start: '',
    end: '',
  }
}
export const filters = new Map<string, ReturnType<typeof blankFilters>>()
export function matches(r: Source, f: ReturnType<typeof blankFilters>) {
  const date = day(r.collectedAt)
  return (
    (!f.subjects.length || f.subjects.includes(r.subject)) &&
    (!f.grades.length || f.grades.includes(r.grade)) &&
    (!f.states.length || f.states.includes(r.stats?.outcome || 'new')) &&
    (!f.links.length || f.links.includes(r.linked ? '已关联' : '未关联')) &&
    ((!f.periods.length && !f.start && !f.end) ||
      ((f.start || f.end) && (!f.start || date >= f.start) && (!f.end || date <= f.end)) ||
      f.periods.some((n) => {
        const start = new Date()
        start.setDate(start.getDate() - n + 1)
        return date >= day(start.toISOString()) && date <= day(new Date().toISOString())
      }))
  )
}
