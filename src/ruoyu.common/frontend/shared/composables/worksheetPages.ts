import type { EmendaFetcher } from '../types/emenda'

export interface PageMatch {
  position: number
  kind: 'draft' | 'existing' | 'reuse'
  sourcePosition: number
  archiveId?: string
  imageId?: string
}

const hashes = new WeakMap<File, Promise<string | null>>()
async function digest(file: File) {
  if (!globalThis.crypto?.subtle || file.size > 15 * 1024 * 1024) return null
  try {
    const bytes = await crypto.subtle.digest('SHA-256', await file.arrayBuffer())
    return Array.from(new Uint8Array(bytes), n => n.toString(16).padStart(2, '0')).join('')
  } catch { return null }
}

function repeated(ids: (string | null)[]) {
  const matches: PageMatch[] = []
  const first = new Map<string, number>()
  ids.forEach((id, index) => {
    if (!id) return
    const sourcePosition = first.get(id)
    if (sourcePosition) matches.push({ position: index + 1, kind: 'draft', sourcePosition })
    else first.set(id, index + 1)
  })
  return matches
}

// One instance per ordered selection. A retry after a lost PUT response must replay the UUID
// without interpreting its own newly committed pages as a different archive.
export class ArchiveDraft {
  matches: PageMatch[] = []
  confirmed: PageMatch[] = []
  checked = false
  cancelled = false
  scanning?: Promise<(string | null)[]>
  prepare(files: File[]) {
    this.scanning = this.scan(files).then(values => {
      if (!this.cancelled) this.matches = repeated(values)
      return values
    })
  }
  async scan(files: File[]) {
    const values = []
    for (const file of files) {
      if (this.cancelled) return []
      if (!hashes.has(file)) hashes.set(file, digest(file))
      values.push(await hashes.get(file)!)
    }
    return values
  }
  async check(student: string, files: File[], destination: 'exam' | 'worksheet', send: EmendaFetcher) {
    if (this.checked) return !this.matches.length
    const values = await (this.scanning ?? this.scan(files))
    if (this.cancelled) return false
    this.matches = repeated(values)
    if (!this.matches.length && values.some(Boolean)) {
      try {
        const response = await send('/api/students/' + encodeURIComponent(student) + '/worksheet-pages/check', {
          method: 'POST', headers: { 'Content-Type': 'application/json' },
          body: JSON.stringify({ destination, hashes: values }),
        })
        if (response.status === 401 || response.status === 403)
          throw new WorksheetUploadError('上传未获授权，请检查当前学生。')
        if (response.ok) {
          const result = await response.json()
          if (result.success && Array.isArray(result.data)) this.matches = result.data
        }
      } catch (error) {
        if (error instanceof WorksheetUploadError || (error as Error)?.name === 'AbortError') throw error
        // Older portals and transient failures still have the authoritative save check.
      }
    }
    this.checked = true
    return !this.cancelled && !this.matches.length
  }
  confirm() {
    if (!this.matches.every(m => m.kind === 'reuse')) return
    this.confirmed.push(...this.matches)
    this.matches = []
  }
  manifest(pages: string[]) {
    this.matches = repeated(pages)
    if (this.matches.length) throw new WorksheetUploadError('请先核对重复照片。')
    const reuse = this.confirmed.map(({ imageId, archiveId }) => ({ imageId, archiveId }))
    return reuse.length ? { pages, reuse } : { pages }
  }
  conflict(body: { errorCode?: string; matches?: PageMatch[] }) {
    if (body?.errorCode === 'DUPLICATE_PAGES' && body.matches?.length) {
      this.matches = body.matches
      throw new WorksheetUploadError('请先核对重复照片。')
    }
  }
}

interface PagePolicy {
  maxUploadBytes: number
  maxInputPixels: number
  maxInputEdge: number
  targetPixels: number
  targetEdge: number
}

const limitKeys = ['maxUploadBytes', 'maxInputEdge', 'maxInputPixels', 'targetEdge', 'targetPixels'] as const

export class WorksheetUploadError extends Error {}

async function readPolicy(path: string, send: EmendaFetcher): Promise<PagePolicy | null> {
  const response = await send(path + '/policy', { cache: 'no-store' })
  if (response.status === 404) return null // Older servers still accept page PUTs.
  if (!response.ok) throw new WorksheetUploadError('未能读取照片上传限制，请重试。')
  const value = (await response.json()).data
  if (!value || !limitKeys.every(key => Number.isSafeInteger(value[key]) && value[key] > 0) ||
    value.targetEdge > value.maxInputEdge || value.targetPixels > value.maxInputPixels)
    throw new WorksheetUploadError('照片上传限制无效，请稍后重试。')
  return value
}

function dimensions(policy: PagePolicy) {
  return `原图每边最多 ${policy.maxInputEdge} 像素，总像素最多 ${policy.maxInputPixels.toLocaleString()}。`
}

async function prepare(file: File, policy: PagePolicy, label: string, status?: (message: string) => void): Promise<Blob> {
  let bitmap: ImageBitmap | undefined
  let exceedsInputDimensions = false
  try {
    bitmap = await createImageBitmap(file, { imageOrientation: 'from-image' })
    const edge = Math.max(bitmap.width, bitmap.height)
    const pixels = bitmap.width * bitmap.height
    exceedsInputDimensions = edge > policy.maxInputEdge || pixels > policy.maxInputPixels
    const maxEdge = Math.min(policy.targetEdge, policy.targetPixels)
    let scale = Math.min(1, maxEdge / edge, Math.sqrt(policy.targetPixels / pixels))
    if (scale === 1 && file.size <= policy.maxUploadBytes) return file
    const canvas = document.createElement('canvas')
    // A noisy PNG or a very small ingress ceiling can require another size reduction.
    for (let attempt = 0; attempt < 3; attempt++) {
      canvas.width = Math.max(1, Math.floor(bitmap.width * scale))
      canvas.height = Math.max(1, Math.floor(bitmap.height * scale))
      const ctx = canvas.getContext('2d')
      if (!ctx) break
      ctx.fillStyle = '#fff'
      ctx.fillRect(0, 0, canvas.width, canvas.height)
      ctx.drawImage(bitmap, 0, 0, canvas.width, canvas.height)
      const blob = await new Promise<Blob | null>(resolve => canvas.toBlob(resolve, 'image/jpeg', 0.9))
      if (!blob?.size || !['image/png', 'image/jpeg'].includes(blob.type)) break
      if (blob.size <= policy.maxUploadBytes) return blob
      scale *= 0.9 * Math.sqrt(policy.maxUploadBytes / blob.size)
    }
  } catch { /* A decoder or canvas failure can still fall back to the server. */ }
  finally { bitmap?.close() }

  if (file.size > policy.maxUploadBytes)
    throw new WorksheetUploadError(`${label}无法在本机缩小，原图 ${file.size.toLocaleString()} 字节，单张上传上限为 ${policy.maxUploadBytes.toLocaleString()} 字节。`)
  if (exceedsInputDimensions) throw new WorksheetUploadError(`${label}无法在本机缩小。${dimensions(policy)}`)
  status?.(`${label}将上传原图，由服务器检查并处理。`)
  return file
}

/** Keep receipts for the original selected files, including after a resize or reorder. */
export function worksheetPageUploader() {
  const receipts = new WeakMap<File, { student: string; id: string }>()
  return async (student: string, files: File[], send: EmendaFetcher,
    progress?: (percent: number) => void, status?: (message: string) => void,
    /** One page: its zero-based index and the share of its bytes sent; `stored` marks the receipt that keeps it. */
    page?: (index: number, percent: number, stored: boolean) => void, draft?: ArchiveDraft) => {
    const path = '/api/students/' + encodeURIComponent(student) + '/worksheet-pages'
    let policy = await readPolicy(path, send)
    const total = files.reduce((sum, file) => sum + file.size, 0)
    const pages: string[] = []
    let completed = 0
    for (const [index, file] of files.entries()) {
      const label = `第 ${index + 1} 张（${file.name}）`
      const saved = receipts.get(file)
      let id = draft?.confirmed.find(m => m.position === index + 1)?.imageId ??
        (saved?.student === student ? saved.id : undefined)
      for (let attempt = 0; !id && attempt < 2; attempt++) {
        status?.('')
        page?.(index, 0, false)
        const body = policy ? await prepare(file, policy, label, status) : file
        const response = await send(path, {
          method: 'PUT', body, headers: { 'Content-Type': body.type },
          onUploadProgress: progress || page ? (percent: number) => {
            progress?.(Math.floor((completed * 100 + file.size * percent) / total))
            page?.(index, percent, false)
          } : undefined,
        }).catch(error => {
          if (error?.name === 'AbortError') throw error
          throw new WorksheetUploadError(label + '上传连接中断，请重试。')
        })
        const receipt = await response.json().catch(() => null)
        if (response.ok && receipt?.success === true && typeof receipt.data?.imageId === 'string' && receipt.data.imageId) {
          id = receipt.data.imageId as string
          receipts.set(file, { student, id })
          break
        }
        const code = receipt?.errorCode
        if (response.status === 413 || code === 'WORKSHEET_DIMENSIONS_EXCEEDED') {
          const latest = attempt === 0 ? await readPolicy(path, send) : policy
          if (attempt === 0 && latest && (!policy || limitKeys.some(key => latest[key] !== policy?.[key]))) {
            policy = latest
            continue
          }
          const detail = response.status === 413
            ? `服务器拒绝了 ${body.size.toLocaleString()} 字节的照片。${policy ? '当前公布的单张上限为 ' + policy.maxUploadBytes.toLocaleString() + ' 字节。' : ''}`
            : policy ? dimensions(policy) : '图片尺寸超过服务器限制。'
          throw new WorksheetUploadError(label + detail)
        }
        if (code === 'WORKSHEET_INVALID_IMAGE' || response.status === 415)
          throw new WorksheetUploadError(label + '无法作为单张 JPG 或 PNG 读取，请重新导出这张照片。')
        if (response.status === 403) throw new WorksheetUploadError(label + '上传未获授权，请检查当前学生。')
        throw new WorksheetUploadError(label + '未收到保存凭据，请重试。')
      }
      if (!id) throw new WorksheetUploadError(label + '未收到保存凭据，请重试。')
      pages.push(id)
      completed += file.size
      progress?.(Math.floor(completed * 100 / total))
      page?.(index, 100, true)
    }
    status?.('')
    return pages
  }
}
