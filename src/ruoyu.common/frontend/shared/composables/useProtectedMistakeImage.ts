import { onScopeDispose, ref, watch, type Ref } from 'vue'

type Fetcher = (url: string, init?: RequestInit) => Promise<Response>
const guid = '[0-9a-f]{8}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{12}'
// Display sizes are the closed Emenda vocabulary; variants are small JPEGs, full keeps the stored bytes.
const protectedImage = new RegExp(`^/api/(?:mistake/${guid}/images|emenda/extractions/${guid}/questions/${guid}/images)/\\d{1,3}\\?studentId=[A-Za-z0-9%._~-]+(?:&size=(?:full|large|medium|small|thumbnail))?$`, 'i')
const variant = /&size=(?:medium|small|thumbnail)$/i
const sourceThumbnail = new RegExp(`^/api/emenda/extractions/${guid}/sources/${guid}\\?studentId=[A-Za-z0-9%._~-]+&size=(?:thumbnail|small|medium)$`, 'i')
// Display variants are small JPEGs; a full image keeps the stored bytes.
const VARIANT_IMAGE_LIMIT_BYTES = 4 * 1024 * 1024
const FULL_IMAGE_LIMIT_BYTES = 64 * 1024 * 1024
const ALLOWED_MEDIA_TYPES = ['image/jpeg', 'image/png', 'image/webp']
const IMAGE_LOAD_TIMEOUT_MS = 15000
export const isProtectedMistakeImage = (value: string) => protectedImage.test(value) || sourceThumbnail.test(value)

export async function readProtectedMistakeImage(path: string, fetcher: Fetcher, signal: AbortSignal): Promise<Blob> {
  if (!isProtectedMistakeImage(path)) throw new Error('Invalid image URL')
  const response = await fetcher(path, { signal, cache: 'no-store', redirect: 'error' })
  if (!response.ok) throw new Error('Image unavailable')
  const media = response.headers.get('Content-Type')?.split(';')[0]
  if (!ALLOWED_MEDIA_TYPES.includes(media || '')) throw new Error('Invalid image')
  const image = await response.blob()
  const limit = variant.test(path) ? VARIANT_IMAGE_LIMIT_BYTES : FULL_IMAGE_LIMIT_BYTES
  if (!image.size || image.size > limit) throw new Error('Invalid image')
  return image
}

/** No signing redirects: authenticated bytes become revocable, component-local URLs. */
export function useProtectedMistakeImage(source: Ref<string | undefined>, session: Ref<string | null>, student: Ref<string | null>, fetcher: Fetcher) {
  const display = ref<string>(), failed = ref(false)
  let pending: AbortController | undefined, blob: string | undefined
  function clear() {
    pending?.abort(); pending = undefined
    if (blob) URL.revokeObjectURL(blob)
    blob = undefined; display.value = undefined; failed.value = false
  }
  watch([source, session, student], async () => {
    clear()
    const path = source.value
    if (!path || !isProtectedMistakeImage(path)) { display.value = path; return }
    if (!session.value) return
    const own = new AbortController(); pending = own
    const current = () => pending === own && !own.signal.aborted
    try {
      const image = await readProtectedMistakeImage(path, fetcher, AbortSignal.any([own.signal, AbortSignal.timeout(IMAGE_LOAD_TIMEOUT_MS)]))
      if (!current()) return
      blob = URL.createObjectURL(image); display.value = blob
    } catch { if (current()) failed.value = true }
  }, { immediate: true, flush: 'sync' })
  onScopeDispose(clear)
  return { display, failed }
}
