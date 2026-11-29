import { onScopeDispose, ref, watch, type Ref } from 'vue'
import type { RecordItem } from '../types'

type ApiFetch = (url: string, options?: RequestInit) => Promise<Response>

export function useTutorMistakeSource(sessionKey: Ref<string | null>, studentId: Ref<string | null>, apiFetch: ApiFetch) {
  const visible = ref(false), loading = ref(false), error = ref(''), record = ref<RecordItem | null>(null)
  let active: AbortController | undefined
  function close() {
    active?.abort(); active = undefined
    visible.value = false; loading.value = false; error.value = ''; record.value = null
  }
  async function open(id: string) {
    close()
    if (!sessionKey.value || !studentId.value || !/^[0-9a-f]{8}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{12}$/i.test(id)) return
    const controller = new AbortController(), owner = sessionKey.value, student = studentId.value
    active = controller; visible.value = true; loading.value = true
    const current = () => active === controller && !controller.signal.aborted && sessionKey.value === owner && studentId.value === student
    try {
      const response = await apiFetch(`/api/ai-tutor/tutoring/mistakes/${id}?studentId=${encodeURIComponent(student)}`, { signal: controller.signal })
      if (!response.ok) throw new Error(response.status === 404 || response.status === 403 ? '该错题已不可用或无权查看。' : '错题来源暂时无法读取，请重试。')
      const item = await response.json()
      if (!current()) return
      if (item?.id?.toLowerCase() !== id.toLowerCase() || typeof item.createdAt !== 'string' || typeof item.description !== 'string'
        || typeof item.subjectName !== 'string' || !Array.isArray(item.imageUrls)) throw new Error('错题来源返回了无法读取的数据。')
      const groups = [item.thumbnailUrls, item.fullscreenUrls, item.originalUrls]
      if (!groups.every(urls => Array.isArray(urls) && urls.length === item.imageUrls.length))
        throw new Error('错题来源返回了无法读取的数据。')
      for (const [i, display] of item.imageUrls.entries()) {
        const original = item.originalUrls[i]
        const route = `/api/mistake/${id}/images/${i}?studentId=${encodeURIComponent(student)}`
        // Legacy links stay on the Portal signing route. All variants must name the very same object.
        const legacy = typeof original === 'string' && /^\/api\/image\?path=[A-Za-z0-9%._~!()*'-]+&size=full$/.test(original)
        if (!legacy && original !== route) throw new Error('错题来源返回了无法读取的数据。')
        const prefix = legacy ? original.slice(0, -4) : route + '&size='
        if (![display, item.thumbnailUrls[i], item.fullscreenUrls[i]].every(url =>
          ['thumbnail', 'small', 'medium'].some(size => url === prefix + size))) throw new Error('错题来源返回了无法读取的数据。')
      }
      record.value = { id: item.id, type: 'mistake', status: 'confirmed', subject: item.subjectName, createdAt: item.createdAt,
        description: item.description, imageCount: item.imageUrls.length, imageUrls: item.imageUrls,
        thumbnailUrls: item.thumbnailUrls, fullscreenUrls: item.fullscreenUrls, originalUrls: item.originalUrls }
    } catch (failure) {
      if (current()) { visible.value = false; error.value = failure instanceof Error ? failure.message : '错题来源暂时无法读取，请重试。' }
    } finally { if (current()) loading.value = false }
  }
  watch([sessionKey, studentId], close, { flush: 'sync' })
  onScopeDispose(close)
  return { visible, loading, error, record, open, close }
}
