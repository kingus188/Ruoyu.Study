import type { EmendaFetcher } from '../types/emenda'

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
    page?: (index: number, percent: number, stored: boolean) => void) => {
    const path = '/api/students/' + encodeURIComponent(student) + '/worksheet-pages'
    let policy = await readPolicy(path, send)
    const total = files.reduce((sum, file) => sum + file.size, 0)
    const pages: string[] = []
    let completed = 0
    for (const [index, file] of files.entries()) {
      const label = `第 ${index + 1} 张（${file.name}）`
      const saved = receipts.get(file)
      let id = saved?.student === student ? saved.id : undefined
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
