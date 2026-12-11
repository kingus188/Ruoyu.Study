import { ref, computed, watch, onUnmounted } from 'vue'
import { useQuestionAudio } from './useQuestionAudio'
import { useAuth } from './useAuth'
import type { VocabularyToday, VocabularyMode, VocabularyQuestion, VocabularyNext, VocabularyAnswer, VocabularyReviews, VocabularyAudio, VocabularyExtraBatch } from '../types/vocabularyLearning'
import { teacherAdjustedDay } from '../types/vocabulary'
import { newId } from '../utils/uuid'

/** Student picks the day from its own Beijing clock (ADR-0025). */
const BEIJING_OFFSET_MINUTES = 480
/** A teacher adjustment notice stays this many days by the client clock. */
const TEACHER_ADJUSTED_WINDOW_DAYS = 7
/** The reported answering time never exceeds one day. */
const MAX_ELAPSED_MS = 86400000
/** The start screen re-reads today's progress every minute. */
const DAY_REFRESH_INTERVAL_MS = 60_000

class LearningError extends Error {
  constructor(public status: number, public code: string) { super('Learning request failed') }
}

type StudyProgress = { label: string } & ({ done: number; total: number } | { text: string })

export function useVocabularyLearning(dailyEnabled = true) {
  const { isLoggedIn, selectedStudent, apiFetch, showLogin, openStudentSelector } = useAuth()
  const studentId = computed(() => isLoggedIn.value ? selectedStudent.value?.id ?? '' : '')
  const today = ref<VocabularyToday | null>(null)
  const extraBatch = ref<VocabularyExtraBatch | null>(null)
  let extraBatchId: string | null = null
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
  // Focus study layer: open mode session, completion reason and this session's answer counts.
  const studying = ref(false)
  const finished = ref<string | null>(null)
  const answered = ref(0)
  const answeredCorrect = ref(0)
  const letters = ref<string[]>([])
  const composing = ref(false)
  const isSpelling = computed(() => question.value?.direction === 'FillLetters' || question.value?.direction === 'FormFill')
  const showsTargetWord = computed(() => question.value?.direction === 'EnglishToChinese' || question.value?.direction === 'RelationChoice')
  const canSubmitLetters = computed(() => isSpelling.value
    && letters.value.length > 0 && letters.value.length === question.value?.pattern?.filter(value => value === null).length
    && letters.value.every(value => /^\p{L}$/u.test(value)))
  let generation = 0, disposed = false, started = 0
  let pendingAnswer: object | null = null
  let retryAction: (() => Promise<void>) | null = null
  const requests = new Set<AbortController>()
  const learningRemaining = (value: VocabularyToday) => value.learning
    ? value.learning.completed < value.learning.required
    : value.newWords.learned < value.newWords.target && !value.newWords.exhausted
  const reviewRemaining = (value: VocabularyToday) => value.review.inScopeCompleted < value.review.inScopeRequired
  // After the check-in, unfinished daily words stay available as optional work and still count.
  const dailyMode = (value: VocabularyToday): VocabularyMode | null =>
    learningRemaining(value) ? 'new' : reviewRemaining(value) ? 'review' : null
  const canStartExtra = computed(() => !!today.value?.canLearnExtra &&
    (today.value.extraReviewBatchSize ?? 0) > 0)
  // Suggest the next step only on the start screen; backlog does not extend bounded daily groups.
  const recommended = computed<VocabularyMode | null>(() => {
    const value = today.value
    if (!value || question.value) return null
    if (!value.dayCompleted && learningRemaining(value)) return 'new'
    if (!value.dayCompleted && reviewRemaining(value)) return 'review'
    return canStartExtra.value ? 'extra' : null
  })
  const newWordProgress = computed(() => {
    const value = today.value
    if (!value) return { done: 0, total: 0 }
    const total = value.learning
      ? Math.max(0, value.learning.required - (value.learning.fillReviewRequired ?? 0))
      : value.newWords.target
    return { done: Math.min(value.newWords.learned, total), total }
  })
  const dailyProgress = computed(() => {
    const value = today.value
    // A day without assigned words is never checked in, so its credits get no counter of their own.
    if (value?.dailyWords?.target) return { label: '今日学习进度', done: value.dailyWords.counted, total: value.dailyWords.target }
    const learning = value?.learning
    const newWords = newWordProgress.value
    return { label: '今日学习进度',
      done: (learning?.completed ?? newWords.done) + (value?.review.inScopeCompleted ?? 0),
      total: (learning?.required ?? newWords.total) + (value?.review.inScopeRequired ?? 0) }
  })
  const progress = computed<StudyProgress[]>(() => {
    if (noPlan.value || !today.value) return [{ label: '自由复习', text: `剩余 ${reviews.value?.allDue ?? '—'}` }]
    if (mode.value !== 'extra') return [dailyProgress.value]
    const batch = extraBatch.value
    return [batch ? { label: '本组复习进度', done: batch.completed, total: batch.required }
      : { label: '本组复习进度', text: `已答 ${answered.value}` }]
  })
  const nextMode = computed(() => canStartExtra.value &&
    (mode.value !== 'extra' || finished.value === 'extra-batch-completed') ? 'extra' : null)
  // Teacher adjustment notice stays only for 7 days by the client clock; free review has no snapshot.
  const teacherAdjusted = computed(() => teacherAdjustedDay(today.value?.teacherAdjustedAt, TEACHER_ADJUSTED_WINDOW_DAYS))
  // An unanswered plan question stays hidden once the plan ends; free questions and scored results remain visible.
  const questionVisible = computed(() => !!question.value && (!noPlan.value || freeQuestion.value || !!result.value))
  const { audioLoading, audioMessage, playAudio, automaticAudio, clearAudio } = useQuestionAudio(
    studentId, question, questionVisible, showsTargetWord, computed(() => !!result.value), request<VocabularyAudio>,
  )
  const current = (epoch: number, id: string) => !disposed && generation === epoch && studentId.value === id
  function localTime() {
    // Compatibility hints only: Student chooses the day from its own Beijing clock.
    return { localDate: today.value?.localDate ?? '2000-01-01', tzOffsetMinutes: BEIJING_OFFSET_MINUTES }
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
      if (failure.code === 'PROGRESS_REFRESH_FAILED') return '答案已保存，进度刷新失败，可以继续答题'
      if (failure.code === 'VOCAB_STUDENT_NOT_FOUND') return '学生不存在，请重新选择学生'
      if (failure.code === 'VOCAB_PLAN_NOT_FOUND') return '还没有背单词计划，请先设置词书'
      if (failure.status === 410) return '题目已过期，请获取下一题'
      if (failure.status === 404) return '题目不存在或不属于当前学生，请重新获取'
      if (failure.status === 409) return '完成今日学习后，可以再来一组'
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
      if (valid()) {
        today.value = data; noPlan.value = false; reviews.value = null
        if (data.extraReviewBatch && (!extraBatchId || data.extraReviewBatch.id === extraBatchId)) extraBatch.value = data.extraReviewBatch
      }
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
  async function refreshProgress(controller: AbortController, id: string, valid: () => boolean) {
    try {
      await snapshot(controller, id, valid)
    } catch (failure) {
      if (result.value && (!(failure instanceof LearningError) || failure.status >= 500))
        throw new LearningError(503, 'PROGRESS_REFRESH_FAILED')
      throw failure
    }
  }
  async function refresh() {
    await run(refreshProgress, refresh)
  }
  // Today's Daily Word Count for the unit practice summary; absent without a target or on a Lexarbor build without dailyWords.
  const dailyWords = computed(() => {
    const value = today.value
    return value?.dailyWords?.target && !noPlan.value
      ? { done: value.dailyWords.counted, total: value.dailyWords.target, checkedIn: value.dayCompleted } : null
  })
  // Unit practice credits today's word count: re-read today when its summary opens and after it closes. A read
  // already in flight may predate the last answers, so another read follows it.
  let practiceRefresh = false
  function followPractice(page: () => string) {
    watch(page, (current, previous) => {
      if (current !== 'summary' && (current !== 'closed' || previous === 'closed')) return
      if (loading.value) practiceRefresh = true
      else void refresh()
    })
    watch(loading, busy => {
      if (busy || !practiceRefresh) return
      practiceRefresh = false; void refresh()
    })
  }
  async function next(selectedMode: VocabularyMode = mode.value) {
    if (loading.value || noPlan.value && !reviews.value || (question.value && !result.value && !expired.value && (!noPlan.value || freeQuestion.value))) return
    if (noPlan.value || (selectedMode === 'new' && today.value && !learningRemaining(today.value) && reviewRemaining(today.value))) selectedMode = 'review'
    clearAudio()
    mode.value = selectedMode
    if (selectedMode === 'extra' && !extraBatchId) {
      const batch = today.value?.extraReviewBatch
      extraBatchId = batch && !batch.completedAt ? batch.id : newId()
    }
    await run(async (controller, id, valid) => {
      const free = noPlan.value
      let refreshedAfterIssue = false
      let data: VocabularyNext
      try {
        const fetchQuestion = () => request<VocabularyNext>(`students/${encodeURIComponent(id)}/${free ? 'reviews/next' : 'questions/next'}?${query()}`, controller, free ? {} : { mode: selectedMode === 'extra' ? 'extra-review' : selectedMode, ...(selectedMode === 'extra' ? { extraBatchId } : {}) })
        data = await fetchQuestion()
        if (valid() && !free && selectedMode === 'new' && data.status === 'done') {
          // Issuing a question can exhaust or shrink the learning queue. Re-read its fixed day
          // before deciding whether the same session should continue into assigned reviews.
          const previous = today.value
          await snapshot(controller, id, valid)
          if (!valid()) return
          if (!today.value || today.value.planId !== previous?.planId || today.value.localDate !== previous.localDate) {
            clearSession()
            return
          }
          refreshedAfterIssue = true
          if (reviewRemaining(today.value)) {
            selectedMode = 'review'
            mode.value = 'review'
            data = await fetchQuestion()
            refreshedAfterIssue = false
          }
        }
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
      if (selectedMode === 'extra' && data.extraBatch) {
        extraBatch.value = data.extraBatch; extraBatchId = data.extraBatch.id
      }
      if (data.status === 'question') {
        freeQuestion.value = free; question.value = data.question; result.value = null; pendingAnswer = null; selectedOption.value = null; answerLocked.value = false
        started = Date.now(); expired.value = false; notice.value = ''; finished.value = null
        automaticAudio()
      } else {
        // The mode ran out: the completion view replaces the last (already recorded) question.
        question.value = null; result.value = null; pendingAnswer = null; freeQuestion.value = false
        selectedOption.value = null; answerLocked.value = false; expired.value = false; notice.value = ''
        finished.value = data.reason
      }
      if (selectedMode === 'extra' && data.status === 'question' && data.extraBatch) return
      if (!refreshedAfterIssue) await snapshot(controller, id, valid)
    }, () => question.value && !result.value && !expired.value ? refresh() : next(selectedMode))
  }
  async function answer(optionId: string | null = null, fillLetters = false) {
    if (!question.value || !questionVisible.value || result.value || expired.value || loading.value || composing.value) return
    if (fillLetters && !canSubmitLetters.value || optionId && isSpelling.value) return
    if (!pendingAnswer) {
      selectedOption.value = optionId; answerLocked.value = true
      pendingAnswer = { ...(fillLetters ? { letters: [...letters.value] } : optionId ? { optionId } : { unknown: true }), elapsedMs: Math.min(MAX_ELAPSED_MS, Math.max(0, Date.now() - started)), ...localTime() }
    }
    const issued = question.value.id, body = pendingAnswer
    await run(async (controller, id, valid) => {
      const scored = await request<VocabularyAnswer>(`questions/${encodeURIComponent(issued)}/answer?studentId=${encodeURIComponent(id)}`, controller, body)
      if (!valid() || question.value?.id !== issued) return
      result.value = scored
      if (scored.result === 'Unknown') letters.value = letters.value.map(() => '')
      automaticAudio()
      answered.value++
      if (scored.result === 'Correct') answeredCorrect.value++
      if (mode.value === 'extra' && scored.extraBatch && scored.extraBatch.id === extraBatchId) {
        extraBatch.value = scored.extraBatch
        return
      }
      await refreshProgress(controller, id, valid)
    }, () => result.value ? refresh() : answer())
  }
  async function submitLetters() { await answer(null, true) }
  // Keyboard shortcuts act only on the visible question of the open layer: 1-4 answer, Enter requests the next question.
  function shortcut(key: string): boolean {
    const current = question.value
    if (!studying.value || !current || !questionVisible.value || loading.value || composing.value) return false
    const index = Number(key) - 1
    if (Number.isInteger(index) && index >= 0 && index < (current.options?.length ?? 0) && !isSpelling.value && !result.value && !expired.value && !answerLocked.value) {
      void answer(current.options![index]!.optionId); return true
    }
    if (key === 'Enter' && !result.value && !expired.value && !answerLocked.value && canSubmitLetters.value) { void submitLetters(); return true }
    if (key === 'Enter' && (result.value || expired.value)) { void next(); return true }
    return false
  }
  // Cancel learning requests and drop the question; an unscored question is never submitted.
  function clearSession() {
    clearAudio()
    generation++; requests.forEach(controller => controller.abort()); requests.clear()
    studying.value = false; finished.value = null; answered.value = 0; answeredCorrect.value = 0
    extraBatch.value = null; extraBatchId = null
    freeQuestion.value = false; question.value = null; result.value = null; pendingAnswer = null; retryAction = null
    loading.value = false; error.value = ''; notice.value = ''; expired.value = false; selectedOption.value = null; answerLocked.value = false
  }
  function reset() {
    practiceRefresh = false
    clearSession()
    today.value = null; reviews.value = null; noPlan.value = false
  }
  // A mode entry (or the completion view's continue) opens the layer and starts a new round.
  async function start(selectedMode: VocabularyMode | 'daily') {
    if (selectedMode === 'daily') {
      const daily = today.value ? dailyMode(today.value) : null
      if (!noPlan.value && !daily) return
      selectedMode = daily ?? 'review'
    }
    if (!studentId.value || loading.value || noPlan.value && !reviews.value?.allDue || !noPlan.value && (!today.value || selectedMode === 'extra' && !canStartExtra.value)) return
    clearSession()
    studying.value = true
    await next(selectedMode)
  }
  // Exit at any time: the layer closes and the today card reloads the server's progress.
  async function exit() {
    if (!studying.value) return
    clearSession()
    await refresh()
  }
  watch(question, value => {
    composing.value = false
    letters.value = isSpelling.value ? (value?.pattern ?? []).filter(char => char === null).map(() => '') : []
  }, { flush: 'sync' })
  if (dailyEnabled) watch(studentId, () => { reset(); void refresh() }, { immediate: true, flush: 'sync' })
  const dayRefresh = dailyEnabled ? setInterval(() => { if (!studying.value && (typeof document === 'undefined' || document.visibilityState === 'visible')) void refresh() }, DAY_REFRESH_INTERVAL_MS) : undefined
  onUnmounted(() => { clearInterval(dayRefresh); disposed = true; reset() })
  const dailyAvailable = computed(() => noPlan.value ? !!reviews.value?.allDue : !!today.value && !!dailyMode(today.value))
  return { extraBatch, canStartExtra, dailyAvailable, dailyProgress, studying, finished, answered, answeredCorrect, newWordProgress, progress, nextMode, start, exit, letters, composing, isSpelling, showsTargetWord, canSubmitLetters, submitLetters, audioLoading, audioMessage, playAudio, isLoggedIn, showLogin, openStudentSelector, studentId, today, reviews, freeQuestion, question, result, loading, error, notice, noPlan, expired, mode, selectedOption, answerLocked, recommended, questionVisible, teacherAdjusted, refresh, dailyWords, followPractice, next, answer, shortcut, retry: async () => { if (retryAction) await retryAction() } }
}
