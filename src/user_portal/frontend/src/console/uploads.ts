/** Student upload statuses. 3 and 4 only appear on old records. */
export const UPLOAD_STATUSES: ReadonlyArray<{ value: number, label: string }> = [
  { value: 1, label: '待处理' },
  { value: 2, label: '处理中' },
  { value: 3, label: '审核中' },
  { value: 4, label: '处理失败' },
  { value: 5, label: '已退回' },
]

/** Statuses an administrator may set: 待处理 hands the record back to automatic processing. */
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
  rotation: number
}

export interface ConsoleUploadDetail extends Omit<ConsoleUploadRow, 'imageCount'> {
  contentRevision: string | null
  images: ConsoleUploadImage[]
}

/** One group of images that becomes mistake items; the key makes a retry safe. */
export interface AssignGroup {
  requestKey: string
  subject: number
  grade: number
  imageIndices: number[]
  comments: string
  state?: 'created' | 'not_authorized' | 'rejected' | 'unavailable' | 'not_attempted'
}

export function assignStateMessage(state: AssignGroup['state']): string {
  switch (state) {
    case 'created': return '已创建错题'
    case 'not_authorized': return '错题服务没有接受管理员身份，请检查部署配置（AdminAudience）'
    case 'rejected': return '错题服务拒绝了这组图片，可能记录已经变化，请刷新后重试'
    case 'unavailable': return '错题服务暂时不可用，可以稍后重试'
    case 'not_attempted': return '前一组失败，这组还没有提交'
    default: return ''
  }
}

export function imageUrl(path: string, full = false): string {
  return `/api/image?path=${encodeURIComponent(path)}${full ? '&size=full' : ''}`
}

/** Student timestamps here are ISO strings in UTC; shown in Beijing time. */
export function formatDateTime(iso: string | null): string {
  if (!iso) return '—'
  const time = Date.parse(iso)
  if (Number.isNaN(time)) return iso
  return new Date(time + 8 * 3600_000).toISOString().slice(0, 16).replace('T', ' ')
}
