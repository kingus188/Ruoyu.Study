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
        || typeof item.subjectName !== 'string' || !Array.isArray(item.imageUrls)
        || !item.imageUrls.every((url: unknown) => {
          if (typeof url !== 'string') return false
          const prefix = `/api/mistake/${id}/images/`, suffix = `?studentId=${encodeURIComponent(student)}`
          return url.slice(0, prefix.length).toLowerCase() === prefix.toLowerCase() && url.endsWith(suffix) && /^\d{1,3}$/.test(url.slice(prefix.length, -suffix.length))
        })) throw new Error('错题来源返回了无法读取的数据。')
      record.value = { id: item.id, type: 'mistake', status: 'confirmed', subject: item.subjectName, createdAt: item.createdAt,
        description: item.description, imageCount: item.imageUrls.length, imageUrls: item.imageUrls,
        questionText: typeof item.questionText === 'string' ? item.questionText : undefined,
        studentAnswer: typeof item.studentAnswer === 'string' ? item.studentAnswer : undefined,
        evidence: typeof item.evidence === 'string' ? item.evidence : undefined,
        referenceAnswer: typeof item.referenceAnswer === 'string' ? item.referenceAnswer : undefined,
        automaticCollection: item.automaticCollection === true }
    } catch (failure) {
      if (current()) { visible.value = false; error.value = failure instanceof Error ? failure.message : '错题来源暂时无法读取，请重试。' }
    } finally { if (current()) loading.value = false }
  }
  watch([sessionKey, studentId], close, { flush: 'sync' })
  onScopeDispose(close)
  return { visible, loading, error, record, open, close }
}
