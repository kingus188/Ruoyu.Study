import { onScopeDispose, ref, watch, type Ref } from 'vue'

type ApiFetch = (url: string, options?: RequestInit) => Promise<Response>

/** Question-level image reads never hold the main answer open. */
export function useTutorQuestions(session: Ref<string | null>, student: Ref<string | null>, conversation: Ref<string | null>, busy: Ref<boolean>, apiFetch: ApiFetch) {
  const notice = ref(''), loadingImage = ref(false)
  let imageRead: AbortController | undefined
  const key = () => JSON.stringify([session.value, student.value, conversation.value])
  const endpoint = (path: string) => `/api/ai-tutor/tutoring/${path}?studentId=${encodeURIComponent(student.value || '')}`
  function stop() { imageRead?.abort(); imageRead = undefined; loadingImage.value = false }
  async function json(path: string, signal: AbortSignal) {
    const response = await apiFetch(endpoint(path), { signal: AbortSignal.any([signal, AbortSignal.timeout(10000)]) })
    if (!response.ok) throw new Error('题目记录暂时无法读取。')
    return response.json()
  }
  async function openImages(ids: string[]): Promise<string[]> {
    if (!session.value || !student.value || !conversation.value || busy.value || !ids.length || ids.length > 10) return []
    imageRead?.abort(); const own = new AbortController(), admitted = key(), id = conversation.value
    imageRead = own; loadingImage.value = true
    const current = () => imageRead === own && !own.signal.aborted && key() === admitted && !busy.value
    try {
      const images = await Promise.all(ids.map(async asset => {
        const value = await json(`conversations/${id}/assets/${asset}`, own.signal)
        if (value.id !== asset || typeof value.image !== 'string' || value.image.length > 6000000 || !value.image.startsWith('data:image/jpeg;base64,')) throw new Error('无法读取单题图片。')
        return value.image as string
      }))
      return current() ? images : []
    } catch { if (current()) notice.value = '单题图片暂时无法打开。'; return [] }
    finally { if (current()) { imageRead = undefined; loadingImage.value = false } }
  }
  watch([session, student, conversation, busy], () => { stop(); notice.value = '' }, { flush: 'sync' })
  onScopeDispose(stop)
  return { notice, loadingImage, openImages }
}
