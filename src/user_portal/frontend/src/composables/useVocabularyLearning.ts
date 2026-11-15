import { ref, computed, watch, onUnmounted } from 'vue'
import { useAuth } from './useAuth'
import type { VocabularyToday, VocabularyMode, VocabularyQuestion, VocabularyNext, VocabularyAnswer, VocabularyReviews, VocabularyAudio, VocabularyExtraBatch } from '../types/vocabularyLearning'
import { teacherAdjustedDay } from '../types/vocabulary'
import { newId } from '../utils/uuid'

class LearningError extends Error {
  constructor(public status: number, public code: string) { super('Learning request failed') }
}

type StudyProgress = { label: string } & ({ done: number; total: number } | { text: string })

export function useVocabularyLearning() {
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
  const audioLoading = ref<VocabularyAudio['locale'] | null>(null)
  const audioMessage = ref('')
  let audioGeneration = 0
  let audioRequest: AbortController | null = null
  let player: HTMLAudioElement | null = null
  let audioTimer: ReturnType<typeof setTimeout> | null = null
  let audioFeedbackGeneration = 0
  let manualAudioRequest: AbortController | null = null
  let manualAudioPlayed = false, automaticAudioAttempted = false, promptAudioRefused = false
  function clearAudio(clearFeedback = true) {
    audioGeneration++
    audioRequest?.abort(); audioRequest = null; manualAudioRequest = null
    if (player) { player.onerror = null; player.pause(); player.removeAttribute('src'); player.load(); player = null }
    audioLoading.value = null
    if (clearFeedback) {
      audioFeedbackGeneration++
      if (audioTimer !== null) clearTimeout(audioTimer)
      audioTimer = null; audioMessage.value = ''
    }
  }
  function automaticAudio() {
    const issued = question.value
    if (!issued || !questionVisible.value || manualAudioPlayed || manualAudioRequest) return
    // English prompts are read once shown; other directions wait for the score so audio cannot give the answer away.
    if (!result.value && (!showsTargetWord.value || automaticAudioAttempted)) return
    // A prompt attempt the browser refused gets one retry at the score.
    if (result.value && automaticAudioAttempted && !promptAudioRefused) return
    // Consume before any asynchronous work, including missing audio or browser refusal.
    automaticAudioAttempted = true; promptAudioRefused = false
    void initiateAudio('en-US', true)
  }
  async function playAudio(locale: VocabularyAudio['locale']) { await initiateAudio(locale, false) }
  async function initiateAudio(locale: VocabularyAudio['locale'], automatic: boolean) {
    const issued = question.value
    if (!issued || !questionVisible.value || !studentId.value
      || !showsTargetWord.value && !result.value) return
    // A silent attempt must preserve an earlier manual announcement and its deadline.
    clearAudio(!automatic)
    const epoch = audioGeneration, session = generation, id = studentId.value, questionId = issued.id, promptAttempt = automatic && !result.value
    const controller = new AbortController()
    audioRequest = controller; audioLoading.value = locale
    if (!automatic) manualAudioRequest = controller
    const sameScope = () => current(session, id) && question.value === issued && questionVisible.value
    const valid = () => sameScope() && epoch === audioGeneration && !controller.signal.aborted
    const message = (text: string) => {
      if (automatic || !valid()) return
      audioMessage.value = text
      if (audioTimer !== null) clearTimeout(audioTimer)
      const feedback = audioFeedbackGeneration
      audioTimer = setTimeout(() => {
        if (feedback !== audioFeedbackGeneration) return
        if (sameScope()) audioMessage.value = ''
        audioTimer = null
      }, 3000)
    }
    try {
      const data = await request<VocabularyAudio>(`questions/${encodeURIComponent(questionId)}/audio?studentId=${encodeURIComponent(id)}&locale=${locale}`, controller)
      if (!valid()) return
      if (data.status === 'missing') { message('暂无发音'); return }
      if (data.locale !== locale || !['ready', 'stale'].includes(data.status) || typeof data.url !== 'string'
        || !/^https?:\/\//i.test(data.url) || typeof data.expiresAt !== 'string' || !Number.isFinite(Date.parse(data.expiresAt))) throw new Error('Invalid audio response')
      const audio = new Audio(data.url)
      player = audio
      audio.onerror = () => message('发音暂不可用')
      try { await audio.play() } catch (failure) {
        // Only the autoplay policy refusal is retried; source and decoding failures would fail again.
        if (promptAttempt && valid() && (failure as Error | null)?.name === 'NotAllowedError') promptAudioRefused = true
        throw failure
      }
      if (!automatic && valid()) manualAudioPlayed = true
    } catch { message('发音暂不可用') }
    finally {
      if (valid()) {
        audioLoading.value = null; audioRequest = null
        if (manualAudioRequest === controller) { manualAudioRequest = null; automaticAudio() }
        // A refusal that settles after the score takes its retry now.
        else if (promptAudioRefused && result.value) automaticAudio()
      }
    }
  }
  const learningRemaining = (value: VocabularyToday) => value.learning
    ? value.learning.completed < value.learning.required
    : value.newWords.learned < value.newWords.target && !value.newWords.exhausted
  const reviewRemaining = (value: VocabularyToday) => value.review.inScopeCompleted < value.review.inScopeRequired
    || !value.learning && value.review.allDue > 0
  const extraButtonLabel = computed(() => {
    const batch = today.value?.extraBatch
    if (batch && !batch.completedAt) return `继续本组（${batch.completed}/${batch.required}）`
    if (today.value?.extraBatchSize && today.value.newWords.exhausted) return '新词已学完'
    return today.value?.extraBatchSize ? `再学 ${today.value.extraBatchSize} 个` : '再学一组'
  })
  // Suggest the next step only on the start screen; backlog does not extend bounded daily groups.
  const recommended = computed<VocabularyMode | null>(() => {
    const value = today.value
    if (!value || question.value) return null
    if (learningRemaining(value)) return 'new'
    if (reviewRemaining(value)) return 'review'
    return value.canLearnExtra && (!value.extraBatchSize || !value.newWords.exhausted || value.extraBatch?.completedAt === null) ? 'extra' : null
  })
  const newWordProgress = computed(() => {
    const value = today.value
    if (!value) return { done: 0, total: 0 }
    const total = value.learning
      ? Math.max(0, value.learning.required - (value.learning.fillReviewRequired ?? 0))
      : value.newWords.target
    return { done: Math.min(value.newWords.learned, total), total }
  })
  // The learning entry shows new words and fill reviews using separate counts.
  const progress = computed<StudyProgress[]>(() => {
    const value = today.value
    if (noPlan.value || !value) return [{ label: '自由复习', text: `剩余 ${reviews.value?.allDue ?? '—'}` }]
    if (mode.value === 'new') {
      if (!value.learning) return [{ label: '今日新词', done: value.newWords.learned, total: value.newWords.target }]
      const newWords = newWordProgress.value
      const fillRequired = value.learning.fillReviewRequired ?? 0
      const rows: StudyProgress[] = [newWords.total > 0
        ? { label: '新学单词', ...newWords }
        : { label: '新学单词', text: '0 个' }]
      if (fillRequired > 0) rows.push({
        label: '复习旧词', done: value.learning.fillReviewCompleted, total: fillRequired,
      })
      return rows
    }
    if (mode.value === 'review' && value.learning) return [{ label: '今日复习', done: value.review.inScopeCompleted, total: value.review.inScopeRequired }]
    if (mode.value === 'review') return [value.review.inScopeCompleted < value.review.inScopeRequired
      ? { label: '范围内复习', done: value.review.inScopeCompleted, total: value.review.inScopeRequired }
      : { label: '到期复习', text: `剩余 ${value.review.allDue}` }]
    const batch = extraBatch.value
    return [batch ? { label: '再学一组', done: batch.completed, total: batch.required }
      : { label: '再学一组', text: `已答 ${answered.value}` }]
  })
  // The completion view continues with the first other available mode in new, review, extra order.
  const nextMode = computed<VocabularyMode | null>(() => {
    const value = today.value
    if (noPlan.value || !value) return null
    if (mode.value === 'extra' && finished.value === 'extra-batch-completed')
      return value.canLearnExtra && !value.newWords.exhausted ? 'extra' : null
    return (['new', 'review', 'extra'] as const).find(item => item !== mode.value
      && (item === 'new' ? learningRemaining(value) : item === 'review' ? reviewRemaining(value) : value.canLearnExtra
        && (!value.extraBatchSize || !value.newWords.exhausted || value.extraBatch?.completedAt === null))) ?? null
  })
  // Teacher adjustment notice stays only for 7 days by the client clock; free review has no snapshot.
  const teacherAdjusted = computed(() => teacherAdjustedDay(today.value?.teacherAdjustedAt, 7))
  // An unanswered plan question stays hidden once the plan ends; free questions and scored results remain visible.
  const questionVisible = computed(() => !!question.value && (!noPlan.value || freeQuestion.value || !!result.value))
  const current = (epoch: number, id: string) => !disposed && generation === epoch && studentId.value === id
  function localTime() {
    // Compatibility hints only: Student chooses the day from its own Beijing clock.
    return { localDate: today.value?.localDate ?? '2000-01-01', tzOffsetMinutes: 480 }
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
      if (failure.code === 'VOCAB_PLAN_NOT_FOUND') return '还没有背单词计划，请先设置词书'
      if (failure.status === 410) return '题目已过期，请获取下一题'
      if (failure.status === 404) return '题目不存在或不属于当前学生，请重新获取'
      if (failure.status === 409) return '请先完成今日学习和今日复习，再学一组'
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
        if (data.extraBatch && (!extraBatchId || data.extraBatch.id === extraBatchId)) extraBatch.value = data.extraBatch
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
  async function refresh() {
    await run((controller, id, valid) => snapshot(controller, id, valid), refresh)
  }
  async function next(selectedMode: VocabularyMode = mode.value) {
    if (loading.value || noPlan.value && !reviews.value || (question.value && !result.value && !expired.value && (!noPlan.value || freeQuestion.value))) return
    if (noPlan.value) selectedMode = 'review'
    clearAudio()
    mode.value = selectedMode
    if (selectedMode === 'extra' && !extraBatchId) extraBatchId = newId()
    await run(async (controller, id, valid) => {
      const free = noPlan.value
      let data: VocabularyNext
      try {
        data = await request<VocabularyNext>(`students/${encodeURIComponent(id)}/${free ? 'reviews/next' : 'questions/next'}?${query()}`, controller, free ? {} : { mode: selectedMode, ...(selectedMode === 'extra' ? { extraBatchId } : {}) })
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
      await snapshot(controller, id, valid)
    }, () => question.value && !result.value && !expired.value ? refresh() : next(selectedMode))
  }
  async function answer(optionId: string | null = null, fillLetters = false) {
    if (!question.value || !questionVisible.value || result.value || expired.value || loading.value || composing.value) return
    if (fillLetters && !canSubmitLetters.value || optionId && isSpelling.value) return
    if (!pendingAnswer) {
      selectedOption.value = optionId; answerLocked.value = true
      pendingAnswer = { ...(fillLetters ? { letters: [...letters.value] } : optionId ? { optionId } : { unknown: true }), elapsedMs: Math.min(86400000, Math.max(0, Date.now() - started)), ...localTime() }
    }
    const issued = question.value.id, body = pendingAnswer
    await run(async (controller, id, valid) => {
      const scored = await request<VocabularyAnswer>(`questions/${encodeURIComponent(issued)}/answer?studentId=${encodeURIComponent(id)}`, controller, body)
      if (!valid() || question.value?.id !== issued) return
      result.value = scored
      automaticAudio()
      answered.value++
      if (scored.result === 'Correct') answeredCorrect.value++
      // Refresh failure must retain the committed answer and its correct option.
      await snapshot(controller, id, valid)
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
    clearSession()
    today.value = null; reviews.value = null; noPlan.value = false
  }
  // A mode entry (or the completion view's continue) opens the layer and starts a new round.
  async function start(selectedMode: VocabularyMode) {
    if (!studentId.value || loading.value || noPlan.value && !reviews.value?.allDue || !noPlan.value && (!today.value || selectedMode === 'extra' && !today.value.canLearnExtra)) return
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
    clearAudio(); manualAudioPlayed = false; automaticAudioAttempted = false; promptAudioRefused = false; composing.value = false
    letters.value = isSpelling.value ? (value?.pattern ?? []).filter(char => char === null).map(() => '') : []
  }, { flush: 'sync' })
  watch(questionVisible, visible => { if (!visible) clearAudio() }, { flush: 'sync' })
  watch(studentId, () => { reset(); void refresh() }, { immediate: true, flush: 'sync' })
  const dayRefresh = setInterval(() => { if (!studying.value && (typeof document === 'undefined' || document.visibilityState === 'visible')) void refresh() }, 60_000)
  onUnmounted(() => { clearInterval(dayRefresh); disposed = true; reset() })
  return { extraBatch, extraButtonLabel, studying, finished, answered, answeredCorrect, newWordProgress, progress, nextMode, start, exit, letters, composing, isSpelling, showsTargetWord, canSubmitLetters, submitLetters, audioLoading, audioMessage, playAudio, isLoggedIn, showLogin, openStudentSelector, studentId, today, reviews, freeQuestion, question, result, loading, error, notice, noPlan, expired, mode, selectedOption, answerLocked, recommended, questionVisible, teacherAdjusted, refresh, next, answer, shortcut, retry: async () => { if (retryAction) await retryAction() } }
}
