import { computed, onBeforeUnmount, ref, watch, type Ref } from 'vue'
import type { VocabularyAudio } from '../types/vocabularyLearning'
import { useQuestionAudio } from './useQuestionAudio'
import { useAuth } from './useAuth'
import { newId } from '../utils/uuid'
import { offlineOr, withDeadline } from '../utils/requestDeadline'
import type { VocabularyBook, VocabularyUnit } from '../types/vocabulary'

interface Target { word: string; meaningId: string; meaning: string; partOfSpeech?: string }
export type PracticeMode = 'choice' | 'mixed' | 'spelling'
export type PracticeType = 'Spelling' | 'EnglishToChinese' | 'ChineseToEnglish' | 'FillLetters' | 'PartOfSpeechChoice'
/** Spelling uses meaning and its hints; the other types follow the daily question shapes. */
export interface Prompt {
  questionId: string; type?: PracticeType; meaning?: string; partOfSpeech?: string | null; spellingHint?: string | null
  prompt?: string; options?: { optionId: string; text: string }[]; pattern?: (string | null)[]; anchorWord?: string
}
interface Feedback { questionId: string; correct: boolean; target: Target; correctOptionId?: string }
interface Miss { target: Target; corrected: boolean }
interface Session {
  sessionId: string; bookId: string; unitId: string; mode?: PracticeMode
  round: number; total: number; answered: number; firstPassCorrect: number; roundTotal: number; roundAnswered: number
  nextQuestion: Prompt | null; mistakes: Miss[]
}
export const practiceModes: { value: PracticeMode; label: string; level: string; detail: string }[] = [
  { value: 'choice', label: '选择', level: '入门', detail: '看中文选英文' },
  { value: 'mixed', label: '混合', level: '进阶', detail: '选择加补字母' },
  { value: 'spelling', label: '拼写', level: '挑战', detail: '写完整英文' },
]
const choiceTypes = ['EnglishToChinese', 'ChineseToEnglish', 'PartOfSpeechChoice']
// Older services omit the type and mode: those sessions are always spelling.
export const promptType = (q: Prompt): PracticeType => q.type ?? 'Spelling'
const validPrompt = (q: Prompt | null | undefined) => {
  if (!q?.questionId) return false
  const type = promptType(q)
  if (type === 'Spelling') return typeof q.meaning === 'string'
  if (typeof q.prompt !== 'string' || !q.prompt) return false
  if (type === 'FillLetters') return Array.isArray(q.pattern) && q.pattern.includes(null) && !q.options
  return choiceTypes.includes(type) && Array.isArray(q.options) && q.options.length === 4
    && q.options.every(o => o?.optionId && typeof o.text === 'string')
}
class PracticeError extends Error {
  constructor(readonly status: number, readonly code: string) { super(code) }
}

export function useUnitPractice(student: Ref<string>) {
  const { apiFetch } = useAuth()
  const page = ref<'closed' | 'pick' | 'answer' | 'summary'>('closed')
  const books = ref<VocabularyBook[]>([]), units = ref<VocabularyUnit[]>([])
  const bookId = ref(''), selectedUnitId = ref(''), session = ref<Session | null>(null)
  const catalog = new Map<string, VocabularyUnit[]>()
  const draft = ref(''), feedback = ref<Feedback | null>(null), added = ref(new Set<string>())
  const unavailable = ref(new Set<string>())
  const membershipReady = ref(false)
  const answeredUnknown = ref(false)
  const issued = computed(() => page.value === 'answer' && session.value?.nextQuestion
    ? { id: session.value.nextQuestion.questionId } : null)
  const audio = useQuestionAudio(student, issued, computed(() => !!issued.value),
    computed(() => session.value?.nextQuestion?.type === 'EnglishToChinese'), computed(() => !!feedback.value),
    (path, controller) => request<VocabularyAudio>(path, controller.signal))
  watch([issued, feedback], audio.automaticAudio, { flush: 'post' })
  // A new session starts in the easiest mode; retries keep the session's own mode.
  const mode = ref<PracticeMode>('choice')
  const letters = ref<string[]>([]), selected = ref<string | null>(null)
  const ready = ref(false), busy = ref(false), confirming = ref(false), error = ref('')
  const retryAction = ref<(() => void) | null>(null)
  let active: AbortController | null = null
  const root = () => 'students/' + encodeURIComponent(student.value) + '/unit-practice'
  const outstanding = computed(() => session.value?.mistakes.filter(item => !item.corrected).length ?? 0)
  function unitLabel(id: string, book: string) {
    const directory = book === bookId.value ? units.value : catalog.get(book)
    const unit = directory?.find(item => item.id === id)
    return unit ? 'Unit ' + unit.number : '本单元'
  }
  async function request<T>(path: string, signal: AbortSignal, method = 'GET', body?: object): Promise<T> {
    const { res, json } = await withDeadline(signal, async inTime => {
      const res = await apiFetch('/api/vocabulary/' + path, { signal: inTime, method, ...(body && { body: JSON.stringify(body) }) })
      return { res, json: await res.json() }
    })
    if (signal.aborted) throw new Error('Practice request cancelled')
    if (!res.ok || json?.success !== true || !Object.prototype.hasOwnProperty.call(json, 'data'))
      throw new PracticeError(res.status, json?.errorCode ?? '')
    return json.data as T
  }
  // A malformed response must not turn an unfinished round into a summary.
  function checkedSession(s: Session): Session {
    const q = s?.nextQuestion
    if (!s?.sessionId || !s.bookId || typeof s.unitId !== 'string' || !s.unitId.trim() ||
        (s.mode !== undefined && !practiceModes.some(m => m.value === s.mode)) ||
        ![s.round, s.total, s.answered, s.firstPassCorrect, s.roundTotal, s.roundAnswered].every(n => Number.isInteger(n) && n >= 0) ||
        !s.round || !s.roundTotal || s.roundAnswered > s.roundTotal || s.firstPassCorrect > s.answered || s.answered > s.total ||
        !Array.isArray(s.mistakes) || !s.mistakes.every(m => m?.target?.word && m.target.meaningId && typeof m.corrected === 'boolean') ||
        (s.roundAnswered === s.roundTotal ? q !== null : !validPrompt(q)))
      throw new Error('Invalid unit practice snapshot')
    return s
  }
  function run(action: (signal: AbortSignal) => Promise<void>) {
    if (busy.value || !student.value) return
    const controller = new AbortController()
    active = controller; busy.value = true; error.value = ''; retryAction.value = null
    void action(controller.signal).catch((e: unknown) => {
      if (controller.signal.aborted) return
      if (e instanceof PracticeError && (e.status === 409 || e.code === 'VOCAB_PRACTICE_NOT_FOUND')) {
        error.value = '练习记录已变化，请重新读取最近的练习。'
        retryAction.value = open
      } else if (e instanceof PracticeError && e.code === 'VOCAB_PRACTICE_EMPTY') {
        selectedUnitId.value = ''
        error.value = '这个单元暂无可练习的词义，请选择其他单元。'
      } else if (e instanceof PracticeError && ['VOCAB_BOOK_NOT_FOUND','VOCAB_BOOK_DISABLED','VOCAB_UNIT_NOT_FOUND'].includes(e.code)) {
        error.value = '教材或单元已变更，请重新读取单元列表。'
        retryAction.value = open
      } else {
        error.value = e instanceof PracticeError && e.status === 503 ? '单元突击暂时不可用，请重试'
          : e instanceof PracticeError && e.status === 403 ? '无权访问这名学生的练习。' : offlineOr('未能确认操作结果，请重试')
        retryAction.value = () => run(action)
      }
    }).finally(() => {
      if (active === controller) { busy.value = false; active = null }
    })
  }
  function close() {
    active?.abort(); active = null; busy.value = false; page.value = 'closed'; session.value = null
    ready.value = false; books.value = []; units.value = []; selectedUnitId.value = ''; bookId.value = ''; catalog.clear()
    draft.value = ''; feedback.value = null; error.value = ''; confirming.value = false; retryAction.value = null
    unavailable.value = new Set(); membershipReady.value = false; answeredUnknown.value = false
    added.value = new Set(); mode.value = 'choice'; letters.value = []; selected.value = null
  }
  async function loadUnits(id: string, signal: AbortSignal) {
    const data = await request<{units:VocabularyUnit[]}>('catalog/books/' + encodeURIComponent(id) +
      '/units?studentId=' + encodeURIComponent(student.value), signal)
    if (!Array.isArray(data.units)) throw new Error('Invalid unit list')
    units.value = data.units; catalog.set(id,data.units)
  }
  function selectBook(id: string) {
    if (busy.value) return
    bookId.value = id; units.value = []; selectedUnitId.value = ''; confirming.value = false
    run(signal => loadUnits(id, signal))
  }
  function selectUnit(id: string) {
    if (busy.value || confirming.value) return
    retryAction.value = null
    error.value = ''
    selectedUnitId.value = id
  }
  function selectMode(value: PracticeMode) {
    if (busy.value || confirming.value || mode.value === value) return
    mode.value = value
    // A changed start selection is a new intent. A retry with the old ID may already have committed.
    if (selectedUnitId.value) { retryAction.value = null; error.value = '' }
  }
  // The unit after the session's own, once its book is the one on screen.
  const nextUnit = computed(() => {
    const at = session.value?.bookId === bookId.value ? units.value.findIndex(u => u.id === session.value!.unitId) : -1
    return at < 0 ? null : units.value[at + 1] ?? null
  })
  function open() { openAt('') }
  /** Open the picker on the following unit in the mode just practised; the student still starts it. */
  function openNext() {
    if (busy.value || !nextUnit.value) return
    openAt(nextUnit.value.id, session.value?.mode ?? 'spelling')
  }
  function openAt(unitId: string, nextMode?: PracticeMode) {
    close(); page.value = 'pick'
    if (nextMode) mode.value = nextMode
    run(async signal => {
      const current = await request<Session | null>(root(), signal)
      session.value = current === null ? null : checkedSession(current)
      ready.value = true
      const data = await request<{books:VocabularyBook[]}>('catalog/books/unit-practice?studentId=' + encodeURIComponent(student.value), signal)
      books.value = data.books
      bookId.value = data.books.find(b => b.id === session.value?.bookId)?.id ?? data.books[0]?.id ?? ''
      if (bookId.value) await loadUnits(bookId.value, signal)
      if (units.value.some(u => u.id === unitId)) selectedUnitId.value = unitId
    })
  }
  async function showSession(next: Session, signal: AbortSignal) {
    session.value = next
    confirming.value = false
    feedback.value = null; draft.value = ''; selected.value = null; answeredUnknown.value = false
    letters.value = (next.nextQuestion?.pattern ?? []).filter(c => c === null).map(() => '')
    page.value = next.nextQuestion ? 'answer' : 'summary'
    if (next.nextQuestion) return

    membershipReady.value = false
    added.value = new Set()
    // Lexarbor catalog keys trim spaces and fold ASCII uppercase characters.
    const key = (value: string) => value.replace(/^ +| +$/g, '').replace(/[A-Z]/g, c => c.toLowerCase())
    const accepted = new Set<string>()
    for (let i = 0; i < next.mistakes.length; i += 100) {
      const batch = next.mistakes.slice(i, i + 100)
      const keys = batch.map(({ target }) => ({ wordKey: key(target.word), meaningKey: key(target.meaning) }))
      const { included } = await request<{ included: typeof keys }>('notebook/membership?studentId=' +
        encodeURIComponent(student.value), signal, 'POST', { keys })
      const matches = new Set(included.map(k => JSON.stringify([k.wordKey, k.meaningKey])))
      keys.forEach((k, index) => {
        if (matches.has(JSON.stringify([k.wordKey, k.meaningKey]))) accepted.add(batch[index]!.target.meaningId)
      })
    }
    added.value = accepted
    membershipReady.value = true
  }
  function resume() {
    if (session.value) advance()
  }
  function start(replace = false) {
    if (busy.value || retryAction.value || !ready.value || !selectedUnitId.value) return
    if (session.value && !replace) { confirming.value = true; return }
    const body = { sessionId:newId(), bookId:bookId.value, unitId:selectedUnitId.value, mode:mode.value,
      ...(session.value && { previousSessionId:session.value.sessionId }) }
    confirming.value = false
    run(async signal => {
      const next = checkedSession(await request<Session>(root(), signal, 'POST', body))
      // A service without modes would silently start spelling; treat that as an unexpected scope.
      if (next.sessionId !== body.sessionId || next.bookId !== body.bookId || next.unitId !== body.unitId || (next.mode ?? 'spelling') !== body.mode)
        throw new Error('Unexpected practice scope')
      unavailable.value = new Set()
      await showSession(next, signal)
    })
  }
  const canSubmit = computed(() => {
    const q = session.value?.nextQuestion
    if (!q) return false
    const type = promptType(q)
    return type === 'Spelling' ? !!draft.value.trim() : type === 'FillLetters' && letters.value.length > 0 && letters.value.every(Boolean)
  })
  /** Unknown, an option for choices, or the draft/letters typed for spelling and fill questions. */
  function answer(unknown = false, optionId?: string) {
    const s = session.value, q = s?.nextQuestion
    if (!s || !q || feedback.value || busy.value || retryAction.value) return
    const type = promptType(q), choice = choiceTypes.includes(type)
    if (!unknown && (choice ? !q.options?.some(o => o.optionId === optionId) : !canSubmit.value)) return
    if (choice && !unknown) selected.value = optionId!
    answeredUnknown.value = unknown
    const body = {questionId:q.questionId, ...(unknown ? {unknown:true} : choice ? {optionId}
      : type === 'FillLetters' ? {letters:[...letters.value]} : {answer:draft.value})}
    run(async signal => {
      const result = await request<Feedback>(root() + '/' + encodeURIComponent(s.sessionId) + '/answers', signal, 'POST', body)
      if (result.questionId !== q.questionId || typeof result.correct !== 'boolean' || !result.target?.word
        || (choice && !q.options!.some(o => o.optionId === result.correctOptionId)))
        throw new Error('Unexpected answer feedback')
      feedback.value = result
      if (unknown) {
        draft.value = ''
        letters.value = letters.value.map(() => '')
      }
    })
  }
  function advance() {
    const id = session.value?.sessionId
    if (!id || busy.value) return
    audio.clearAudio()
    run(async signal => {
      const next = await request<Session | null>(root(), signal)
      if (!next || next.sessionId !== id) throw new PracticeError(409, 'VOCAB_PRACTICE_CONFLICT')
      await showSession(checkedSession(next), signal)
    })
  }
  function retryMisses() {
    const s = session.value
    if (!s || !outstanding.value) return
    const path = root() + '/' + encodeURIComponent(s.sessionId) + '/rounds/' + (s.round + 1)
    run(async signal => {
      const next = checkedSession(await request<Session>(path, signal, 'PUT'))
      if (next.sessionId !== s.sessionId || next.round !== s.round + 1)
        throw new PracticeError(409, 'VOCAB_PRACTICE_CONFLICT')
      await showSession(next, signal)
    })
  }
  function add(target: Target) {
    run(async signal => {
      try {
        await request('notebook/items?studentId=' + encodeURIComponent(student.value), signal, 'POST',
          {word:target.word, meaningId:target.meaningId})
      } catch (failure) {
        if (!(failure instanceof PracticeError) || failure.code !== 'VOCAB_NOTEBOOK_MEANING_NOT_FOUND') throw failure
        unavailable.value.add(target.meaningId)
        error.value = '这条释义已不在词库中，请到学习计划的生词本重新搜索。'
        return
      }
      added.value.add(target.meaningId)
    })
  }
  watch(student, close, {flush:'sync'})
  onBeforeUnmount(close)
  const modeLabel = (value?: PracticeMode) => practiceModes.find(m => m.value === (value ?? 'spelling'))!.label
  return { page, books, units, bookId, selectedUnitId, session, outstanding, draft, feedback, added, ready, mode, letters, selected, canSubmit,
    audio, answeredUnknown, unavailable, membershipReady, selectMode, busy, confirming, error, retryAction, unitLabel, modeLabel, selectBook, selectUnit, nextUnit, open, openNext, close, resume, start, answer, advance, retryMisses, add }
}
