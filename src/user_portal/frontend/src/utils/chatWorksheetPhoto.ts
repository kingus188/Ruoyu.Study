export const maxPhotoBytes = 10 * 1024 * 1024
const cannotCompress = '当前浏览器无法压缩这张图片，请选择较小的图片。'
export const stillTooLarge = '图片压缩后仍超过 10 MiB，请选择较小的图片。'
const maxImageEdge = 2560
// One threshold-triggered compression attempt for over-budget files: decode with EXIF
// orientation applied, cap the long edge without upscaling, re-encode as JPEG. Every
// missing capability or failed step degrades to the plain cannot-compress rejection.
export async function compressLargePhoto(file: File): Promise<Blob> {
  if (file.size <= maxPhotoBytes) return file
  try {
    if (typeof createImageBitmap !== 'function') throw new Error(cannotCompress)
    const bitmap = await createImageBitmap(file, { imageOrientation: 'from-image' })
    try {
      const scale = Math.min(1, maxImageEdge / Math.max(bitmap.width, bitmap.height))
      const canvas = document.createElement('canvas')
      canvas.width = Math.max(1, Math.round(bitmap.width * scale))
      canvas.height = Math.max(1, Math.round(bitmap.height * scale))
      const context = canvas.getContext('2d')
      if (!context) throw new Error(cannotCompress)
      context.fillStyle = "#fff"
      context.fillRect(0, 0, canvas.width, canvas.height)
      context.drawImage(bitmap, 0, 0, canvas.width, canvas.height)
      const blob = await new Promise<Blob | null>(resolve => canvas.toBlob(resolve, 'image/jpeg', 0.85))
      if (!blob) throw new Error(cannotCompress)
      if (blob.size > maxPhotoBytes) throw new Error(stillTooLarge)
      return blob
    } finally { bitmap.close() }
  } catch (error) { if (error instanceof Error && error.message === stillTooLarge) throw error; throw new Error(cannotCompress) }
}
