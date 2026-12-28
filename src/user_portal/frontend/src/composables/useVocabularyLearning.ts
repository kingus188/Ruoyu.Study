import { ref, computed, watch, onUnmounted } from 'vue'
import { useQuestionAudio } from './useQuestionAudio'
import { useAuth } from './useAuth'
import type { VocabularyToday, VocabularyMode, VocabularyQuestion, VocabularyNext, VocabularyAnswer, VocabularyReviews, VocabularyAudio, VocabularyExtraBatch } from '../types/vocabularyLearning'
import { teacherAdjustedDay } from '../types/vocabulary'
import { newId } from '../utils/uuid'
import { offlineOr, withDeadline } from '../utils/requestDeadline'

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

type Step = 'today' | 'question' | 'summary' | 'answer'
const STEP_FAILURES: Record<Step, string> = {
  today: '今日任务没有读取成功，请重试',
  question: '题目没有读取成功，请重试',
  summary: '小结没有读取成功，请重试',
  answer: '答案还没有提交成功，请重试',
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
  // The question or score is already on screen and only a progress read is still running. Nothing on the page
  // waits for that read, so the learner's next action replaces it.
  const settling = ref(false)
  const busy = computed(() => loading.value && !settling.value)
  const error = ref('')
  const failedStep = ref<Step | null>(null)
  // Some refusals cannot be repaired by sending the same request again; those messages carry no 重试.
  const retryable = ref(true)
  const notice = ref('')
  const noPlan = ref(false)
  const expired = ref(false)
  const mode = ref<VocabularyMode>('new')
  const selectedOption = ref<string | null>(null)
  const answerLocked = ref(false)
  // 不认识 was pressed, so the wait shows on that button rather than on 提交.
  const gaveUp = ref(false)
  // Focus study layer: open mode session, completion reason and this session's answer counts.
  const studying = ref(false)
  const finished = ref<string | null>(null)
  const answered = ref(0)
  const answeredCorrect = ref(0)
  // This round's wrong and unknown answers, for the summary's list of words to look at again.
  const missed = ref<{ question: VocabularyQuestion; answer: VocabularyAnswer }[]>([])
  const letters = ref<string[]>([])
  const composing = ref(false)
  const isSpelling = computed(() => question.value?.direction === 'FillLetters' || question.value?.direction === 'FormFill')
  const showsTargetWord = computed(() => question.value?.direction === 'EnglishToChinese' || question.value?.direction === 'RelationChoice')
  const canSubmitLetters = computed(() => isSpelling.value
    && letters.value.length > 0 && letters.value.length === question.value?.pattern?.filter(value => value === null).length
    && letters.value.every(value => /^\p{L}$/u.test(value)))
  let generation = 0, turn = 0, disposed = false, started = 0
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
    if (noPlan.value || !today.value) return [{ label: '自由复习', text: reviews.value ? `剩余 ${reviews.value.allDue} 个词` : '剩余 —' }]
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
    return withDeadline(controller.signal, signal => send<T>(path, signal, body))
  }
  async function send<T>(path: string, signal: AbortSignal, body?: object): Promise<T> {
    const response = await apiFetch('/api/vocabulary/' + path, { signal, method: body ? 'POST' : 'GET', ...(body ? { body: JSON.stringify(body) } : {}) })
    let json
    try { json = await response.json() } catch { throw new LearningError(503, '') }
    if (!response.ok || json?.success !== true || !Object.prototype.hasOwnProperty.call(json, 'data')) throw new LearningError(response.status, json?.errorCode ?? '')
    return json.data as T
  }
  // Sending the same answer again would be refused again, so the question gives way to the next one.
  const rejects = (failure: unknown, step: Step) => failure instanceof LearningError && step === 'answer'
    && failure.code !== 'VOCAB_LETTERS_INVALID' && [400, 403, 404, 409, 410, 422].includes(failure.status)
  function failureMessage(failure: unknown, step: Step) {
    if (failure instanceof LearningError) {
      if (failure.code === 'PROGRESS_REFRESH_FAILED') return '答案已保存，最新进度没读到'
      if (failure.code === 'VOCAB_STUDENT_NOT_FOUND') return '学生不存在，请重新选择学生'
      if (failure.code === 'VOCAB_PLAN_NOT_FOUND') return '还没有背单词计划，请先设置词书'
      if (failure.code === 'VOCAB_LETTERS_INVALID') return '填入的字母无效，请检查后重试'
      if (failure.status === 410) return '题目已过期，这次作答没有计入'
      if (failure.status === 403) return '无权访问该学生的学习记录'
      if (failure.status === 409 && step !== 'answer' && mode.value === 'extra') return '完成今日学习后，可以再来一组'
      if (rejects(failure, step)) return '这道题不能作答了，请做下一题'
    }
    if (step === 'today' && noPlan.value) return '复习内容没有读取成功，请重试'
    return offlineOr(STEP_FAILURES[step])
  }
  async function run(action: (controller: AbortController, id: string, valid: () => boolean) => Promise<void>, retry: () => Promise<void>, step: Step, quiet = false) {
    if (!studentId.value || busy.value) return
    requests.forEach(controller => controller.abort()); requests.clear()
    const epoch = generation, id = studentId.value, controller = new AbortController(), own = ++turn
    requests.add(controller); loading.value = true; settling.value = quiet
    // A read nobody asked for leaves the page as it is: an earlier message stays until the read succeeds.
    if (!quiet) { error.value = ''; failedStep.value = null }
    const valid = () => current(epoch, id) && !controller.signal.aborted
    try { await action(controller, id, valid); if (valid()) { retryAction = null; if (quiet) { error.value = ''; failedStep.value = null } } }
    catch (failure) {
      const refused = failure instanceof LearningError && failure.status < 500
      if (valid() && (refused || !quiet || !today.value && !reviews.value && !error.value)) {
        error.value = failureMessage(failure, step); retryAction = retry
        failedStep.value = refused ? null : step
        if (failure instanceof LearningError && failure.code === 'VOCAB_PLAN_NOT_FOUND') { noPlan.value = true; today.value = null }
        if (rejects(failure, step) || refused && (failure.status === 410 || failure.code === 'VOCAB_QUESTION_NOT_FOUND')) expired.value = true
        if (refused && failure.code === 'VOCAB_LETTERS_INVALID') { answerLocked.value = false; pendingAnswer = null; retryAction = null }
        retryable.value = !!retryAction && !(expired.value && refused)
      }
    } finally { requests.delete(controller); if (own === turn && current(epoch, id)) { loading.value = false; settling.value = false } }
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
  async function refresh(quiet = false) {
    await run(async (controller, id, valid) => {
      settling.value = quiet || !!today.value || !!reviews.value
      await refreshProgress(controller, id, valid)
    }, () => refresh(), 'today', quiet)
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
  // A session that runs into the next day ends on the Today card, which says why the counter starts again.
  let sessionDay: string | null = null
  const dayTurned = () => !!today.value && !!sessionDay && today.value.localDate !== sessionDay
  function closeForNewDay() { clearSession(); notice.value = '已经是新的一天，这是今天的任务' }
  async function next(selectedMode: VocabularyMode = mode.value) {
    if (busy.value || noPlan.value && !reviews.value || (question.value && !result.value && !expired.value && (!noPlan.value || freeQuestion.value))) return
    if (dayTurned()) { closeForNewDay(); return }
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
          if (dayTurned()) { closeForNewDay(); return }
          if (!today.value || today.value.planId !== previous?.planId) {
            clearSession()
            notice.value = '学习计划有调整，已刷新今日任务'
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
        settling.value = true
      } else {
        // The mode ran out: the completion view replaces the last (already recorded) question.
        question.value = null; result.value = null; pendingAnswer = null; freeQuestion.value = false
        selectedOption.value = null; answerLocked.value = false; expired.value = false; notice.value = ''
        finished.value = data.reason
      }
      if (selectedMode === 'extra' && data.status === 'question' && data.extraBatch) return
      if (refreshedAfterIssue) return
      try { await snapshot(controller, id, valid) } catch (failure) {
        // The question is on screen and can be answered; its score reads the progress again.
        if (data.status !== 'question' || failure instanceof LearningError && failure.status < 500) throw failure
      }
      if (valid() && dayTurned()) closeForNewDay()
    }, () => question.value && !result.value && !expired.value ? refresh() : next(selectedMode), roundOver.value ? 'summary' : 'question')
  }
  async function answer(optionId: string | null = null, fillLetters = false) {
    if (!question.value || !questionVisible.value || result.value || expired.value || busy.value || composing.value) return
    if (fillLetters && !canSubmitLetters.value || optionId && isSpelling.value) return
    if (!pendingAnswer) {
      selectedOption.value = optionId; answerLocked.value = true; gaveUp.value = !optionId && !fillLetters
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
      else missed.value.push({ question: question.value, answer: scored })
      if (mode.value === 'extra' && scored.extraBatch && scored.extraBatch.id === extraBatchId) {
        extraBatch.value = scored.extraBatch
        return
      }
      // Every daily answer adds one (ADR-0050). It shows at once: on a slow network the next step replaces the
      // progress read below, and the counter would stand still.
      const daily = today.value?.dailyWords
      if (today.value && daily?.target && mode.value !== 'extra' && !freeQuestion.value)
        today.value = { ...today.value, dailyWords: { ...daily, counted: daily.counted + 1 } }
      settling.value = true
      await refreshProgress(controller, id, valid)
      if (valid() && dayTurned()) notice.value = '已经是新的一天，进度重新计算'
    }, () => result.value ? refresh() : answer(), 'answer')
  }
  async function submitLetters() { await answer(null, true) }
  // Keyboard shortcuts act only on the visible question of the open layer: 1-4 answer, Enter requests the next question.
  function shortcut(key: string): boolean {
    const current = question.value
    if (!studying.value || !current || !questionVisible.value || busy.value || composing.value) return false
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
    studying.value = false; finished.value = null; answered.value = 0; answeredCorrect.value = 0; missed.value = []
    extraBatch.value = null; extraBatchId = null
    freeQuestion.value = false; question.value = null; result.value = null; pendingAnswer = null; retryAction = null
    loading.value = false; settling.value = false; error.value = ''; failedStep.value = null; notice.value = ''; expired.value = false; selectedOption.value = null; answerLocked.value = false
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
    if (!studentId.value || busy.value || noPlan.value && !reviews.value?.allDue || !noPlan.value && (!today.value || selectedMode === 'extra' && !canStartExtra.value)) return
    clearSession()
    sessionDay = today.value?.localDate ?? null
    studying.value = true
    await next(selectedMode)
  }
  // Exit at any time: the layer closes and the today card reloads the server's progress.
  async function exit() {
    if (!studying.value) return
    // The batch already knows its count; the card must not show the older one until the read returns.
    if (today.value && extraBatch.value) today.value = { ...today.value, extraReviewBatch: extraBatch.value }
    clearSession()
    await refresh()
  }
  watch(question, value => {
    composing.value = false
    letters.value = isSpelling.value ? (value?.pattern ?? []).filter(char => char === null).map(() => '') : []
  }, { flush: 'sync' })
  if (dailyEnabled) watch(studentId, () => { reset(); void refresh() }, { immediate: true, flush: 'sync' })
  const dayRefresh = dailyEnabled ? setInterval(() => { if (!studying.value && (typeof document === 'undefined' || document.visibilityState === 'visible')) void refresh(true) }, DAY_REFRESH_INTERVAL_MS) : undefined
  onUnmounted(() => { clearInterval(dayRefresh); disposed = true; reset() })
  const dailyAvailable = computed(() => noPlan.value ? !!reviews.value?.allDue : !!today.value && !!dailyMode(today.value))
  // Nothing is left to ask once the batch is complete or no assigned word remains; the next press opens the summary.
  const roundOver = computed(() => !!result.value && (mode.value === 'extra' ? !!extraBatch.value?.completedAt : !dailyAvailable.value))
  // The next step failed after a score or an expired question: the alert's retry repeats that step, so 下一题 would only duplicate it.
  const nextFailed = computed(() => (!!result.value || expired.value) && (failedStep.value === 'question' || failedStep.value === 'summary'))
  return { roundOver, nextFailed, retryable, gaveUp, extraBatch, canStartExtra, dailyAvailable, dailyProgress, studying, finished, answered, answeredCorrect, missed, newWordProgress, progress, nextMode, start, exit, letters, composing, isSpelling, showsTargetWord, canSubmitLetters, submitLetters, audioLoading, audioMessage, playAudio, isLoggedIn, showLogin, openStudentSelector, studentId, today, reviews, freeQuestion, question, result, loading, busy, error, notice, noPlan, expired, mode, selectedOption, answerLocked, recommended, questionVisible, teacherAdjusted, refresh, dailyWords, followPractice, next, answer, shortcut, retry: async () => { if (retryAction) await retryAction() } }
}
