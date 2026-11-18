import { onScopeDispose, ref, watch, type Ref } from 'vue'
import type { TutorMessage } from './useAiTutor'
import { readQuestionMeta } from '../utils/tutorQuestionMeta'

type ApiFetch = (url: string, options?: RequestInit) => Promise<Response>

/** Background status and attachment reads never hold the main answer open. */
export function useTutorQuestions(session: Ref<string | null>, student: Ref<string | null>, conversation: Ref<string | null>, operation: Ref<string | null>, busy: Ref<boolean>, messages: Ref<TutorMessage[]>, ready: Ref<boolean>, apiFetch: ApiFetch, syncMetadata: (projected: TutorMessage[]) => void) {
  const notice = ref(''), loadingImage = ref(false)
  let pending: AbortController | undefined, imageRead: AbortController | undefined, timer: ReturnType<typeof setTimeout> | undefined
  const key = () => JSON.stringify([session.value, student.value, conversation.value, operation.value])
  const endpoint = (path: string) => `/api/ai-tutor/tutoring/${path}?studentId=${encodeURIComponent(student.value || '')}`
  function stop() { pending?.abort(); imageRead?.abort(); pending = undefined; imageRead = undefined; if (timer) clearTimeout(timer); timer = undefined; loadingImage.value = false }
  async function json(path: string, signal: AbortSignal) {
    const response = await apiFetch(endpoint(path), { signal: AbortSignal.any([signal, AbortSignal.timeout(10000)]) })
    if (!response.ok) throw new Error('题目记录暂时无法读取。')
    return response.json()
  }
  async function refresh(attempt = 0) {
    if (!session.value || !student.value || !conversation.value || !operation.value || busy.value || !ready.value) return
    const own = new AbortController(), admitted = key(), id = conversation.value
    pending = own
    const current = () => pending === own && !own.signal.aborted && key() === admitted && !busy.value && ready.value
    let retry = false
    try {
      const [detail, result] = await Promise.all([json(`conversations/${id}`, own.signal), json(`question-operations/${operation.value}`, own.signal)])
      if (!current()) return
      if (detail.id !== id || !Array.isArray(detail.messages) || !['pending', 'running', 'completed', 'failed', 'stopped'].includes(result.status)) throw new Error('题目记录返回了无法读取的数据。')
      if (detail.messages.length !== messages.value.length) throw new Error('题目记录与当前对话不一致。')
      const projected = detail.messages.map((row: unknown, index: number) => {
        const saved = row as { role?: unknown; content?: unknown; image?: unknown; meta?: unknown }, visible = messages.value[index]!
        if (saved.role !== visible.role || saved.content !== visible.content || saved.image !== visible.image) throw new Error('题目记录与当前对话不一致。')
        return saved.meta === undefined ? visible : { ...visible, meta: readQuestionMeta(saved.meta) }
      })
      syncMetadata(projected)
      if (result.status === 'completed') {
        if (!Number.isInteger(result.collected) || result.collected < 0 || result.collected > 10 || !Number.isInteger(result.updated) || result.updated < 0 || result.updated > 10) throw new Error('无法核对收录结果。')
        notice.value = result.collected ? `已收录 ${result.collected} 道错题` : result.updated ? '错题记录已更新' : ''
      } else if (result.status === 'failed') notice.value = '回答已保存，题目整理未完成。'
      else if (result.status === 'stopped') notice.value = ''
      else { notice.value = attempt < 36 ? '正在整理题目与错题…' : '回答已保存，错题仍在整理，可稍后查看。'; retry = attempt < 36 }
    } catch { if (current()) notice.value = '回答已保存，题目记录暂未同步，可稍后查看。' }
    finally {
      if (current()) { pending = undefined; if (retry) timer = setTimeout(() => { if (key() === admitted) void refresh(attempt + 1) }, 5000) }
    }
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
  watch([session, student, conversation, operation, busy, ready], () => { stop(); notice.value = ''; void refresh() }, { flush: 'sync' })
  onScopeDispose(stop)
  return { notice, loadingImage, openImages }
}
