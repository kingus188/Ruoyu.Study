import { ref, computed, watch, onUnmounted } from 'vue'
import { useAuth } from './useAuth'
import type { VocabularyToday, VocabularyMode, VocabularyQuestion, VocabularyNext, VocabularyAnswer } from '../types/vocabularyLearning'

class LearningError extends Error {
  constructor(public status: number, public code: string) { super('Learning request failed') }
}
export function useVocabularyLearning() {
  const { isLoggedIn, selectedStudent, apiFetch, showLogin, openStudentSelector } = useAuth()
  const studentId = computed(() => isLoggedIn.value ? selectedStudent.value?.id ?? '' : '')
  const today = ref<VocabularyToday | null>(null)
  const question = ref<VocabularyQuestion | null>(null)
  const result = ref<VocabularyAnswer | null>(null)
  const loading = ref(false)
  const error = ref('')
  const notice = ref('')
  const noPlan = ref(false)
  const expired = ref(false)
  const mode = ref<VocabularyMode>('new')
  const selectedOption = ref<string | null>(null)
  const answerLocked = ref(false)
  let generation = 0, disposed = false, started = 0
  let pendingAnswer: object | null = null
  let retryAction: (() => Promise<void>) | null = null
  const requests = new Set<AbortController>()
  const current = (epoch: number, id: string) => !disposed && generation === epoch && studentId.value === id
  function localTime() {
    const now = new Date()
    return { localDate: `${now.getFullYear()}-${String(now.getMonth() + 1).padStart(2, '0')}-${String(now.getDate()).padStart(2, '0')}`, tzOffsetMinutes: -now.getTimezoneOffset() }
  }
  const query = () => new URLSearchParams(Object.entries(localTime()).map(([key, value]) => [key, String(value)])).toString()
  async function request<T>(path: string, controller: AbortController, body?: object): Promise<T> {
    const response = await apiFetch('/api/vocabulary/' + path, { signal: controller.signal, method: body ? 'POST' : 'GET', ...(body ? { body: JSON.stringify(body) } : {}) })
    let json
    try { json = await response.json() } catch { throw new LearningError(503, '') }
    if (!response.ok || json?.success !== true || !Object.prototype.hasOwnProperty.call(json, 'data')) throw new LearningError(response.status, json?.errorCode ?? '')
    return json.data as T
  }
  function failureMessage(failure: unknown) {
    if (failure instanceof LearningError) {
      if (failure.code === 'VOCAB_PLAN_NOT_FOUND') return '没有进行中的计划，请先创建计划；已结束计划暂不提供自由复习'
      if (failure.status === 410) return '题目已过期，请获取下一题'
      if (failure.status === 404) return '题目不存在或不属于当前学生，请重新获取'
      if (failure.status === 409) return '请先完成当天新词和范围内复习，再学一组'
      if (failure.status === 403) return '无权访问该学生的学习记录'
      if (failure.status === 400) return '作答参数无效，请重新获取题目'
    }
    return '词汇服务暂时不可用，请重试'
  }
  async function run(action: (controller: AbortController, id: string, valid: () => boolean) => Promise<void>, retry: () => Promise<void>) {
    if (!studentId.value || loading.value) return
    const epoch = generation, id = studentId.value, controller = new AbortController()
    requests.add(controller); loading.value = true; error.value = ''
    const valid = () => current(epoch, id) && !controller.signal.aborted
    try { await action(controller, id, valid); if (valid()) retryAction = null }
    catch (failure) {
      if (valid()) {
        error.value = failureMessage(failure); retryAction = retry
        if (failure instanceof LearningError && failure.code === 'VOCAB_PLAN_NOT_FOUND') noPlan.value = true
        if (failure instanceof LearningError && (failure.status === 410 || failure.status === 404 && failure.code === 'VOCAB_QUESTION_NOT_FOUND')) expired.value = true
      }
    } finally { requests.delete(controller); if (current(epoch, id)) loading.value = false }
  }
  async function refresh() {
    await run(async (controller, id, valid) => {
      const data = await request<VocabularyToday>(`students/${encodeURIComponent(id)}/today?${query()}`, controller)
      if (valid()) { today.value = data; noPlan.value = false }
    }, refresh)
  }
  async function next(selectedMode: VocabularyMode = mode.value) {
    if (loading.value || noPlan.value || (question.value && !result.value && !expired.value)) return
    mode.value = selectedMode
    await run(async (controller, id, valid) => {
      const data = await request<VocabularyNext>(`students/${encodeURIComponent(id)}/questions/next?${query()}`, controller, { mode: selectedMode })
      if (!valid()) return
      if (data.status === 'question') {
        question.value = data.question; result.value = null; pendingAnswer = null; selectedOption.value = null; answerLocked.value = false
        started = Date.now(); expired.value = false; notice.value = ''
      } else {
        question.value = null; result.value = null; pendingAnswer = null
        notice.value = data.reason === 'scope-exhausted' ? '计划范围已经学完，计划已完成' : data.reason === 'no-due-reviews' ? '当前没有到期复习' : '今日新词已完成，请完成范围内复习后再学一组'
      }
      const snapshot = await request<VocabularyToday>(`students/${encodeURIComponent(id)}/today?${query()}`, controller)
      if (valid()) today.value = snapshot
    }, () => question.value && !result.value && !expired.value ? refresh() : next(selectedMode))
  }
  async function answer(optionId: string | null = null) {
    if (!question.value || result.value || expired.value || loading.value) return
    if (!pendingAnswer) {
      selectedOption.value = optionId; answerLocked.value = true
      pendingAnswer = { ...(optionId ? { optionId } : { unknown: true }), elapsedMs: Math.min(86400000, Math.max(0, Date.now() - started)), ...localTime() }
    }
    const issued = question.value.id, body = pendingAnswer
    await run(async (controller, id, valid) => {
      const scored = await request<VocabularyAnswer>(`questions/${encodeURIComponent(issued)}/answer?studentId=${encodeURIComponent(id)}`, controller, body)
      if (!valid()) return
      result.value = scored
      // Refresh failure must retain the committed answer and its correct option.
      const snapshot = await request<VocabularyToday>(`students/${encodeURIComponent(id)}/today?${query()}`, controller)
      if (valid()) today.value = snapshot
    }, () => result.value ? refresh() : answer())
  }
  function reset() {
    generation++; requests.forEach(controller => controller.abort()); requests.clear()
    today.value = null; question.value = null; result.value = null; pendingAnswer = null; retryAction = null
    loading.value = false; error.value = ''; notice.value = ''; noPlan.value = false; expired.value = false; selectedOption.value = null; answerLocked.value = false
  }
  watch(studentId, () => { reset(); void refresh() }, { immediate: true, flush: 'sync' })
  onUnmounted(() => { disposed = true; reset() })
  return { isLoggedIn, showLogin, openStudentSelector, studentId, today, question, result, loading, error, notice, noPlan, expired, mode, selectedOption, answerLocked, refresh, next, answer, retry: async () => { if (retryAction) await retryAction() } }
}
