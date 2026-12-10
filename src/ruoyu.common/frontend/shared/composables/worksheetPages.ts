import type { EmendaRequestInit } from '../types/emenda'

/** Receipts belong to one student/session. Keep them across a manual retry or reorder. */
export function worksheetPageUploader() {
  const receipts = new WeakMap<File, string>()
  return async (student: string, files: File[], send: (path: string, options: EmendaRequestInit) => Promise<{ imageId: string }>,
    progress?: (percent: number) => void) => {
    const total = files.reduce((sum, file) => sum + file.size, 0)
    const pages: string[] = []
    let completed = 0
    for (const file of files) {
      let id = receipts.get(file)
      if (!id) {
        const receipt = await send('/api/students/' + encodeURIComponent(student) + '/worksheet-pages', {
          method: 'PUT', body: file, headers: { 'Content-Type': file.type },
          onUploadProgress: progress && (percent => progress(Math.floor((completed * 100 + file.size * percent) / total))),
        })
        if (!receipt?.imageId) throw new Error('未收到照片保存凭据，请重试。')
        id = receipt.imageId
        receipts.set(file, id)
      }
      pages.push(id)
      completed += file.size
      progress?.(Math.floor(completed * 100 / total))
    }
    return pages
  }
}
