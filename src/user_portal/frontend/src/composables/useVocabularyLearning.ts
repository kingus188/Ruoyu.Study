import { ref, computed, watch, onUnmounted } from 'vue'
import { useAuth } from './useAuth'
import type { VocabularyToday, VocabularyMode, VocabularyQuestion, VocabularyNext, VocabularyAnswer, VocabularyReviews } from '../types/vocabularyLearning'
import { teacherAdjustedDay } from '../types/vocabulary'

class LearningError extends Error {
  constructor(public status: number, public code: string) { super('Learning request failed') }
}
export function useVocabularyLearning() {
  const { isLoggedIn, selectedStudent, apiFetch, showLogin, openStudentSelector } = useAuth()
  const studentId = computed(() => isLoggedIn.value ? selectedStudent.value?.id ?? '' : '')
  const today = ref<VocabularyToday | null>(null)
  const reviews = ref<VocabularyReviews | null>(null)
  const freeQuestion = ref(false)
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
  // Suggest the next step only on the start screen; scored questions keep the plain mode switches.
  const recommended = computed<VocabularyMode | null>(() => {
    const value = today.value
    if (!value || question.value) return null
    if (value.newWords.learned < value.newWords.target) return 'new'
    if (value.review.inScopeCompleted < value.review.inScopeRequired || value.review.allDue > 0) return 'review'
    return value.canLearnExtra ? 'extra' : null
  })
  // Teacher adjustment notice stays only for 7 days by the client clock; free review has no snapshot.
  const teacherAdjusted = computed(() => teacherAdjustedDay(today.value?.teacherAdjustedAt, 7))
  // An unanswered plan question stays hidden once the plan ends; free questions and scored results remain visible.
  const questionVisible = computed(() => !!question.value && (!noPlan.value || freeQuestion.value || !!result.value))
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
      if (failure.code === 'VOCAB_STUDENT_NOT_FOUND') return '学生不存在，请重新选择学生'
      if (failure.code === 'VOCAB_PLAN_NOT_FOUND') return '没有进行中的计划，可复习到期词或创建新计划'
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
        if (failure instanceof LearningError && failure.code === 'VOCAB_PLAN_NOT_FOUND') { noPlan.value = true; today.value = null }
        if (failure instanceof LearningError && (failure.status === 410 || failure.status === 404 && failure.code === 'VOCAB_QUESTION_NOT_FOUND')) expired.value = true
      }
    } finally { requests.delete(controller); if (current(epoch, id)) loading.value = false }
  }
  async function snapshot(controller: AbortController, id: string, valid: () => boolean, resolveActive = true): Promise<void> {
    try {
      const data = await request<VocabularyToday>(`students/${encodeURIComponent(id)}/today?${query()}`, controller)
      if (valid()) { today.value = data; noPlan.value = false; reviews.value = null }
    } catch (failure) {
      if (!(failure instanceof LearningError) || failure.code !== 'VOCAB_PLAN_NOT_FOUND') throw failure
      if (!valid()) return
      noPlan.value = true; today.value = null
      try {
        const data = await request<VocabularyReviews>(`students/${encodeURIComponent(id)}/reviews?${query()}`, controller)
        if (valid()) reviews.value = data
      } catch (reviewFailure) {
        if (resolveActive && reviewFailure instanceof LearningError && reviewFailure.code === 'VOCAB_PLAN_ACTIVE_EXISTS') {
          await snapshot(controller, id, valid, false)
          if (valid()) notice.value = '已有进行中的计划，已刷新今日学习'
        } else throw reviewFailure
      }
    }
  }
  async function refresh() {
    await run((controller, id, valid) => snapshot(controller, id, valid), refresh)
  }
  async function next(selectedMode: VocabularyMode = mode.value) {
    if (loading.value || noPlan.value && !reviews.value || (question.value && !result.value && !expired.value && (!noPlan.value || freeQuestion.value))) return
    if (noPlan.value) selectedMode = 'review'
    mode.value = selectedMode
    await run(async (controller, id, valid) => {
      const free = noPlan.value
      let data: VocabularyNext
      try {
        data = await request<VocabularyNext>(`students/${encodeURIComponent(id)}/${free ? 'reviews/next' : 'questions/next'}?${query()}`, controller, free ? {} : { mode: selectedMode })
      } catch (failure) {
        if (failure instanceof LearningError && failure.code === 'VOCAB_PLAN_ACTIVE_EXISTS') {
          await snapshot(controller, id, valid)
          if (valid()) notice.value = '已有进行中的计划，已刷新今日学习'
          return
        }
        if (failure instanceof LearningError && failure.code === 'VOCAB_PLAN_NOT_FOUND') await snapshot(controller, id, valid)
        throw failure
      }
      if (!valid()) return
      if (data.status === 'question') {
        freeQuestion.value = free; question.value = data.question; result.value = null; pendingAnswer = null; selectedOption.value = null; answerLocked.value = false
        started = Date.now(); expired.value = false; notice.value = ''
      } else {
        if (!result.value) { question.value = null; pendingAnswer = null; freeQuestion.value = false }
        notice.value = data.reason === 'scope-exhausted' ? '计划范围已经学完，计划已完成' : data.reason === 'no-due-reviews' ? '当前没有到期复习' : data.reason === 'no-reviewable-due-cards' ? '还有到期词，但当前词库内容无法出题，请稍后重试' : '今日新词已完成，请完成范围内复习后再学一组'
      }
      await snapshot(controller, id, valid)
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
      await snapshot(controller, id, valid)
    }, () => result.value ? refresh() : answer())
  }
  // Keyboard shortcuts act only on the visible question card: 1-4 answer, Enter requests the next question.
  function shortcut(key: string): boolean {
    const current = question.value
    if (!current || !questionVisible.value || loading.value) return false
    const index = Number(key) - 1
    if (Number.isInteger(index) && index >= 0 && index < current.options.length && !result.value && !expired.value && !answerLocked.value) {
      void answer(current.options[index].optionId); return true
    }
    if (key === 'Enter' && (result.value || expired.value)) { void next(); return true }
    return false
  }
  function reset() {
    generation++; requests.forEach(controller => controller.abort()); requests.clear()
    today.value = null; reviews.value = null; freeQuestion.value = false; question.value = null; result.value = null; pendingAnswer = null; retryAction = null
    loading.value = false; error.value = ''; notice.value = ''; noPlan.value = false; expired.value = false; selectedOption.value = null; answerLocked.value = false
  }
  watch(studentId, () => { reset(); void refresh() }, { immediate: true, flush: 'sync' })
  onUnmounted(() => { disposed = true; reset() })
  return { isLoggedIn, showLogin, openStudentSelector, studentId, today, reviews, freeQuestion, question, result, loading, error, notice, noPlan, expired, mode, selectedOption, answerLocked, recommended, questionVisible, teacherAdjusted, refresh, next, answer, shortcut, retry: async () => { if (retryAction) await retryAction() } }
}
