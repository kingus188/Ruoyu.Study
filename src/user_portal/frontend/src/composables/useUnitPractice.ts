import { computed, onBeforeUnmount, ref, watch, type Ref } from 'vue'
import { useAuth } from './useAuth'
import { newId } from '../utils/uuid'
import type { VocabularyBook, VocabularyUnit } from '../types/vocabulary'

interface Target { word: string; meaningId: string; meaning: string; partOfSpeech?: string }
interface Prompt { questionId: string; meaning: string; partOfSpeech?: string; spellingHint?: string }
interface Feedback { questionId: string; correct: boolean; target: Target }
interface Miss { target: Target; corrected: boolean }
interface Session {
  sessionId: string; bookId: string; unitId: string
  round: number; total: number; answered: number; firstPassCorrect: number; roundTotal: number; roundAnswered: number
  nextQuestion: Prompt | null; mistakes: Miss[]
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
    const res = await apiFetch('/api/vocabulary/' + path, { signal, method, ...(body && { body: JSON.stringify(body) }) })
    const json = await res.json()
    if (signal.aborted) throw new Error('Practice request cancelled')
    if (!res.ok || json?.success !== true || !Object.prototype.hasOwnProperty.call(json, 'data'))
      throw new PracticeError(res.status, json?.errorCode ?? '')
    return json.data as T
  }
  // A malformed response must not turn an unfinished round into a summary.
  function checkedSession(s: Session): Session {
    const q = s?.nextQuestion
    if (!s?.sessionId || !s.bookId || typeof s.unitId !== 'string' || !s.unitId.trim() ||
        ![s.round, s.total, s.answered, s.firstPassCorrect, s.roundTotal, s.roundAnswered].every(n => Number.isInteger(n) && n >= 0) ||
        !s.round || !s.roundTotal || s.roundAnswered > s.roundTotal || s.firstPassCorrect > s.answered || s.answered > s.total ||
        !Array.isArray(s.mistakes) || !s.mistakes.every(m => m?.target?.word && m.target.meaningId && typeof m.corrected === 'boolean') ||
        (s.roundAnswered === s.roundTotal ? q !== null : !q?.questionId || typeof q.meaning !== 'string'))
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
        error.value = e instanceof PracticeError && e.status === 503 ? '单元突击服务暂时不可用，请稍后重试。'
          : e instanceof PracticeError && e.status === 403 ? '无权访问这名学生的练习。' : '未能确认操作结果，请重试。'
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
    added.value = new Set()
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
  function open() {
    close(); page.value = 'pick'
    run(async signal => {
      const current = await request<Session | null>(root(), signal)
      session.value = current === null ? null : checkedSession(current)
      ready.value = true
      const data = await request<{books:VocabularyBook[]}>('catalog/books?studentId=' + encodeURIComponent(student.value), signal)
      books.value = data.books
      bookId.value = data.books.find(b => b.id === session.value?.bookId)?.id ?? data.books[0]?.id ?? ''
      if (bookId.value) await loadUnits(bookId.value, signal)
    })
  }
  function resume() {
    if (!session.value) return
    error.value = ''; retryAction.value = null; confirming.value = false
    feedback.value = null; draft.value = ''; page.value = session.value.nextQuestion ? 'answer' : 'summary'
  }
  function start(replace = false) {
    if (busy.value || !ready.value || !selectedUnitId.value) return
    if (session.value && !replace) { confirming.value = true; return }
    const body = { sessionId:newId(), bookId:bookId.value, unitId:selectedUnitId.value,
      ...(session.value && { previousSessionId:session.value.sessionId }) }
    confirming.value = false
    run(async signal => {
      const next = checkedSession(await request<Session>(root(), signal, 'POST', body))
      if (next.sessionId !== body.sessionId || next.bookId !== body.bookId || next.unitId !== body.unitId)
        throw new Error('Unexpected practice scope')
      session.value = next; added.value = new Set(); resume()
    })
  }
  function answer(unknown = false) {
    const s = session.value, q = s?.nextQuestion
    if (!s || !q || feedback.value || busy.value || retryAction.value || (!unknown && !draft.value.trim())) return
    const body = {questionId:q.questionId, ...(unknown ? {unknown:true} : {answer:draft.value})}
    run(async signal => {
      const result = await request<Feedback>(root() + '/' + encodeURIComponent(s.sessionId) + '/answers', signal, 'POST', body)
      if (result.questionId !== q.questionId || typeof result.correct !== 'boolean' || !result.target?.word)
        throw new Error('Unexpected answer feedback')
      feedback.value = result
      if (unknown) draft.value = ''
    })
  }
  function advance() {
    const id = session.value?.sessionId
    run(async signal => {
      const next = await request<Session | null>(root(), signal)
      if (!next || next.sessionId !== id) throw new PracticeError(409, 'VOCAB_PRACTICE_CONFLICT')
      session.value = checkedSession(next); resume()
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
      session.value = next
      resume()
    })
  }
  function add(target: Target) {
    run(async signal => {
      await request('notebook/items?studentId=' + encodeURIComponent(student.value), signal, 'POST',
        {word:target.word, meaningId:target.meaningId})
      added.value.add(target.meaningId)
    })
  }
  watch(student, close, {flush:'sync'})
  onBeforeUnmount(close)
  return { page, books, units, bookId, selectedUnitId, session, outstanding, draft, feedback, added, ready,
    busy, confirming, error, retryAction, unitLabel, selectBook, selectUnit, open, close, resume, start, answer, advance, retryMisses, add }
}
