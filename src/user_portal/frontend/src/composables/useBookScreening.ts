import { computed, onBeforeUnmount, onMounted, ref, watch, type UnwrapNestedRefs } from 'vue'
import type { VocabularyBook } from '../types/vocabulary'
import { useQuestionAudio } from './useQuestionAudio'
import type { VocabularyAudio } from '../types/vocabularyLearning'
import { newId } from '../utils/uuid'
import { offlineOr, withDeadline } from '../utils/requestDeadline'

interface Task { id: string; bookId: string; bookName: string; total: number; answered: number; skipped: number }
interface Question { questionId: string; position: number; word: string; options: { optionId: string; text: string }[] }
interface Candidate { taskId: string; questionId: string; bookName: string; word: string; meaning?: string; meaningId: string; outcome: string; review: string | null }
class ScreeningError extends Error {}
type Fetcher = (url: string, options?: RequestInit) => Promise<Response>

export type BookScreeningSession = UnwrapNestedRefs<ReturnType<typeof useBookScreening>>

export function useBookScreening(studentId: string, fetcher: Fetcher, notebookChanged: () => void) {
  const root = 'students/' + encodeURIComponent(studentId) + '/screening'
  const view = ref<'card' | 'books' | 'question' | 'candidates'>('card')
  const task = ref<Task | null>(null), pending = ref(0), question = ref<Question | null>(null)
  const books = ref<VocabularyBook[]>([]), selectedBook = ref('')
  const rows = ref<Candidate[]>([]), selected = ref<string[]>([]), page = ref(1)
  const active = computed(() => !!task.value && task.value.answered + task.value.skipped < task.value.total)
  const busy = ref(false), error = ref(''), ready = ref(false)
  const displayedTask = ref<Task | null>(null)
  // The option just pressed stays marked while it is saved, and after a failure, so 重试 says what it sends.
  const chosen = ref<string | null>(null)
  watch(question, () => { chosen.value = null })
  let controller: AbortController | undefined
  let retry: (() => Promise<void>) | undefined
  const reviewable = ref(0), reviewing = ref(false)
  // Words are added one request at a time: progress while that runs, then how many went in.
  const adding = ref<{ done: number; total: number } | null>(null), added = ref(0)
  // Ticks the learner has seen, by word and review state, so turning a page or leaving for a review keeps them.
  const choices = new Map<string, boolean>()
  const choiceKey = (row: Candidate) => row.taskId + ':' + row.questionId + ':' + row.review
  let draftId = ''
  // The cover follows the book's place in the whole catalog, as in the study plan's book list.
  let catalog: string[] = []
  const tone = (id: string) => Math.max(0, catalog.indexOf(id)) % 5

  async function read<T>(path: string, signal: AbortSignal, body?: object): Promise<T> {
    const { response, json } = await withDeadline(signal, async inTime => {
      const response = await fetcher('/api/vocabulary/' + path, { signal: inTime, cache: 'no-store',
        method: body ? 'POST' : 'GET', ...(body ? { headers: { 'Content-Type': 'application/json' }, body: JSON.stringify(body) } : {}) })
      return { response, json: await response.json() }
    })
    signal.throwIfAborted()
    if (!response.ok || json?.success !== true) {
      if (typeof json?.errorCode === 'string' && json.errorCode.startsWith('SCREENING_') && json.message) throw new ScreeningError(json.message)
      if (response.status === 409) throw new ScreeningError('筛查进度已更新，请返回生词本后继续。')
      if (response.status === 422) throw new ScreeningError('这本词书暂时无法筛查，请检查词书是否可用。')
      throw new ScreeningError('暂时无法读取或保存，请重试。')
    }
    return json.data
  }

  const issued = computed(() => question.value ? { id: question.value.questionId } : null)
  const visible = computed(() => view.value === 'question' && !!issued.value)
  const audio = useQuestionAudio(computed(() => studentId), issued, visible, visible, computed(() => false),
    (path, controller) => read<VocabularyAudio>(path, controller.signal))
  watch([issued, visible], audio.automaticAudio, { flush: 'post' })

  async function run(action: (signal: AbortSignal) => Promise<void>) {
    if (busy.value) return
    const current = controller = new AbortController()
    busy.value = true
    added.value = 0
    error.value = ''
    try { await action(current.signal); retry = undefined }
    catch (e) {
      if (!current.signal.aborted) {
        // Messages for the learner are ours; the browser's own are for a lost connection or a timeout.
        error.value = e instanceof ScreeningError ? e.message : offlineOr('暂时无法读取或保存，请重试。')
        retry = () => run(action)
      }
    } finally { if (controller === current) busy.value = false }
  }
  async function summary(signal: AbortSignal) {
    const data = await read<{ task: Task | null; pending: number }>(root, signal)
    task.value = data.task
    pending.value = data.pending
    ready.value = true
  }
  function close() {
    controller?.abort(); controller = undefined; busy.value = false
    if (reviewing.value) {
      question.value = null
      return run(signal => loadCandidates(page.value, signal))
    }
    question.value = null; view.value = 'card'; ready.value = false
    return run(summary)
  }
  function pick() {
    question.value = null
    view.value = 'books'; selectedBook.value = ''; books.value = []; draftId = newId()
    return run(async signal => {
      const available = await read<{ books: VocabularyBook[] }>('catalog/books/unit-practice?studentId=' + encodeURIComponent(studentId), signal)
      catalog = available.books.map(book => book.id)
      books.value = available.books.filter(book => !active.value || book.id !== task.value?.bookId)
    })
  }

  async function loadQuestion(taskId: string, signal: AbortSignal) {
    const data = await read<{ task: Task; question: Question | null }>(root + '/' + taskId + '/next', signal, {})
    displayedTask.value = data.task
    question.value = data.question
    if (data.question) view.value = 'question'
    else { view.value = 'card'; await summary(signal) }
  }
  function start() {
    if (!selectedBook.value) return
    const body = { taskId: draftId, bookId: selectedBook.value, previousTaskId: task.value?.id }
    return run(async signal => {
      task.value = await read<Task>(root, signal, body)
      await loadQuestion(task.value.id, signal)
    })
  }
  function resume() {
    const current = task.value
    if (current) return run(signal => loadQuestion(current.id, signal))
  }

  async function loadCandidates(index: number, signal: AbortSignal) {
    const data = await read<{ total: number; reviewable: number; items: Candidate[] }>(root + '/candidates?page=' + index, signal)
    const last = Math.max(1, Math.ceil(data.total / 50))
    if (index > last) return loadCandidates(last, signal)
    for (const row of rows.value) choices.set(choiceKey(row), selected.value.includes(row.questionId))
    reviewing.value = false; reviewable.value = data.reviewable
    page.value = index; pending.value = data.total; rows.value = data.items
    selected.value = data.items.filter(x => choices.get(choiceKey(x)) ?? (x.outcome === 'unknown' || x.review === 'wrong' || x.review === 'unknown')).map(x => x.questionId)
    view.value = 'candidates'
  }
  function candidates(index = 1) { return run(signal => loadCandidates(index, signal)) }
  async function nextReview(signal: AbortSignal) {
    const data = await read<{ remaining: number; task?: Task; question: Question | null }>(root + '/reviews/next', signal, {})
    if (!data.question || !data.task) return loadCandidates(page.value, signal)
    reviewing.value = true
    reviewable.value = data.remaining
    displayedTask.value = data.task
    question.value = data.question
    view.value = 'question'
  }
  function answer(action: { optionId: string } | { unknown: true } | { skip: true }) {
    if (!question.value || !displayedTask.value) return
    const taskId = displayedTask.value.id
    const payload = { questionId: question.value.questionId, ...action }
    const wasReview = reviewing.value
    if (busy.value) return
    chosen.value = 'optionId' in action ? action.optionId : null
    return run(async signal => {
      await read<Task>(root + '/' + taskId + '/answers', signal, payload)
      question.value = null
      if (wasReview) await nextReview(signal)
      else await loadQuestion(taskId, signal)
    })
  }

  function addSelected() {
    return run(async signal => {
      // A failed item and all remaining items stay selected and can be retried.
      const batch = rows.value.filter(x => selected.value.includes(x.questionId)), total = batch.length
      adding.value = { done: 0, total }
      try {
        while (batch.length) {
          const item = batch[0]
          await read('notebook/items?studentId=' + encodeURIComponent(studentId), signal, { word: item.word, meaningId: item.meaningId })
          batch.shift()
          selected.value = selected.value.filter(id => id !== item.questionId)
          rows.value = rows.value.filter(x => x.questionId !== item.questionId)
          pending.value--
          adding.value = { done: total - batch.length, total }
        }
      } finally {
        adding.value = null
        // Leaving part-way keeps the words already added, so the notebook reads its totals again then too.
        if (batch.length < total) notebookChanged()
        if (!signal.aborted) added.value = total - batch.length
      }
      await loadCandidates(page.value, signal)
    })
  }
  onMounted(() => run(summary))
  onBeforeUnmount(() => controller?.abort())
  return { audio, chosen, task, view, pending, active, question, displayedTask, selectedBook, books, tone, busy, error, ready,
    rows, selected, page, adding, added, pick, start, close, resume, candidates, reviewable, reviewing, reviewAll: () => run(nextReview), answer, addSelected, retry: () => retry?.() }
}
