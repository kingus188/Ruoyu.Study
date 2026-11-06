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

/** One group of images that becomes mistake items; the key makes a retry safe. */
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
  payload_conflict: '这个分组已经以不同内容提交过，请移除后重新建组',
  request_payload_conflict: '这个分组已经以不同内容提交过，请移除后重新建组',
  grouping_conflict: '所选图片与已创建的错题冲突，请刷新后重新选择',
  region_not_in_manifest: '所选图片不在这条记录的错题图片里，请刷新后重新选择',
  source_sealed: '这条记录已由错题服务处理完，不能再手工分配',
  source_mode_conflict: '这条记录正由错题服务自动处理，不能再手工分配',
  legacy_source_conflict: '这条记录已用旧方式分配过，不能再用新方式分配',
  revision_conflict: '上传记录已经变化，请刷新后重新选择图片',
}

export function assignStateMessage(state: AssignGroup['state'], errorKind?: string | null): string {
  switch (state) {
    case 'created': return '已创建错题'
    case 'not_authorized': return errorKind === 'authentication_required'
      ? '错题服务没有认证管理员令牌：请检查 Mistake 的身份信任配置与 AdminAudience'
      : '错题服务没有接受管理员身份：请检查 Mistake 的 AdminAudience 是否包含管理端应用'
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
