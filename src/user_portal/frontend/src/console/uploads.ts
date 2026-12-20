/** Student upload statuses. 3 and 4 only appear on old records. */
export const UPLOAD_STATUSES: ReadonlyArray<{ value: number, label: string }> = [
  { value: 1, label: '待处理' },
  { value: 2, label: '处理中' },
  { value: 3, label: '审核中' },
  { value: 4, label: '处理失败' },
  { value: 5, label: '已退回' },
]

/** Statuses an administrator may set: 待处理 and 处理中 both hand the record to Mistake's automatic processing. */
export const RESETTABLE_STATUSES = [1, 2, 5]

export function uploadStatusLabel(status: number): string {
  return UPLOAD_STATUSES.find(s => s.value === status)?.label ?? `状态 ${status}`
}

export interface ConsoleUploadRow {
  id: string
  studentId: string
  studentName: string | null
  status: number
  imageCount: number
  comments: string | null
  returnReason: string | null
  createdAt: string | null
}

export interface ConsoleUploadPage {
  items: ConsoleUploadRow[]
  total: number
  page: number
  pageSize: number
}

export interface ConsoleUploadImage {
  index: number
  path: string
  type: string
}

/** Only mistake photos can become mistake items. */
export function isMistakeImage(image: ConsoleUploadImage): boolean {
  return image.type.toLowerCase() === 'mistake'
}

export interface ConsoleUploadDetail extends Omit<ConsoleUploadRow, 'imageCount'> {
  contentRevision: string | null
  images: ConsoleUploadImage[]
}

/** One group of images and its key for matching the assignment result. */
export interface AssignGroup {
  requestKey: string
  subject: number
  grade: number
  imageIndices: number[]
  comments: string
  state?: 'created' | 'not_authorized' | 'rejected' | 'unavailable' | 'not_attempted'
  errorKind?: string | null
}

const REJECTION_MESSAGES: Record<string, string> = {
  student_conflict: '这条记录不属于该学生',
  grouping_conflict: '所选图片与已创建的错题冲突，请刷新后重新选择',
}

export function assignStateMessage(state: AssignGroup['state'], errorKind?: string | null): string {
  switch (state) {
    case 'created': return '已创建错题'
    case 'not_authorized': return '错题服务没有接受门户凭据：请检查 Emenda 的 API key 配置'
    case 'rejected': return (errorKind && REJECTION_MESSAGES[errorKind]) || `错题服务拒绝了这组图片${errorKind ? `（${errorKind}）` : ''}，请刷新后重试`
    case 'unavailable': return '错题服务暂时不可用，可以稍后重试'
    case 'not_attempted': return '前一组没有成功，这组还没有提交'
    default: return ''
  }
}

/** The grid loads Student's medium thumbnail; the link opens the original. */
export function imageUrl(path: string, full = false): string {
  return `/api/image?path=${encodeURIComponent(path)}&size=${full ? 'full' : 'medium'}`
}

/** Student timestamps here are ISO strings in UTC; shown in Beijing time. */
export function formatDateTime(iso: string | null): string {
  if (!iso) return '—'
  const time = Date.parse(iso)
  if (Number.isNaN(time)) return iso
  return new Date(time + 8 * 3600_000).toISOString().slice(0, 16).replace('T', ' ')
}

const STATUS_TONES: Record<number, string> = { 1: 'cx-status--warn', 2: 'cx-status--info', 3: 'cx-status--info', 4: 'cx-status--danger', 5: 'cx-status--muted' }

export function uploadStatusTone(status: number): string {
  return STATUS_TONES[status] ?? 'cx-status--muted'
}

/** A student id typed or pasted into the filter. */
export const STUDENT_ID = /^[0-9a-f]{8}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{12}$/i

/** 今天 16:15, 昨天 09:20, 12-03 08:15 this year, 2025-12-03 before; Beijing time. */
export function shortDateTime(iso: string | null, nowMs = Date.now()): string {
  if (!iso) return '—'
  const time = Date.parse(iso)
  if (Number.isNaN(time)) return iso
  const local = new Date(time + 8 * 3600_000).toISOString()
  const today = new Date(nowMs + 8 * 3600_000).toISOString()
  const dayOf = (value: string) => Math.floor(Date.parse(value.slice(0, 10)) / 86400_000)
  const clock = local.slice(11, 16)
  const days = dayOf(today) - dayOf(local)
  if (days === 0) return `今天 ${clock}`
  if (days === 1) return `昨天 ${clock}`
  if (local.slice(0, 4) === today.slice(0, 4)) return `${local.slice(5, 10)} ${clock}`
  return local.slice(0, 10)
}

/** Each pending or created group gets one of these colors, in order. */
export const GROUP_TONES = 6

/** Which group (1-based) holds each image position; an image belongs to one group at most. */
export function groupOfImages(groups: ReadonlyArray<Pick<AssignGroup, 'imageIndices'>>): Map<number, number> {
  const owners = new Map<number, number>()
  groups.forEach((group, i) => group.imageIndices.forEach(index => { if (!owners.has(index)) owners.set(index, i + 1) }))
  return owners
}

/** Positions between two clicks (both included), for shift-click selection. */
export function positionsBetween(from: number, to: number): number[] {
  const [low, high] = from <= to ? [from, to] : [to, from]
  return Array.from({ length: high - low + 1 }, (_, i) => low + i)
}

/** 1、2、3、5 → 1–3、5 */
export function positionRuns(positions: number[]): string {
  const sorted = [...new Set(positions)].sort((a, b) => a - b)
  const runs: string[] = []
  for (let i = 0; i < sorted.length;) {
    let j = i
    while (j + 1 < sorted.length && sorted[j + 1] === sorted[j] + 1) j++
    runs.push(j - i >= 2 ? `${sorted[i]}–${sorted[j]}` : sorted.slice(i, j + 1).join('、'))
    i = j + 1
  }
  return runs.join('、')
}
