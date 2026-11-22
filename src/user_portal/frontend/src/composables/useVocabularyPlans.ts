import { ref, computed, watch, onUnmounted } from 'vue'
import { useAuth } from './useAuth'
import type { VocabularyBook, VocabularyUnit, VocabularyPlans, VocabularyPlanSegment } from '../types/vocabulary'
import { planSegments } from '../types/vocabulary'

/**
 * One book of the scope being edited. locked marks a book of a teacher-controlled plan: its book and
 * order are fixed and lockedUnitIds (empty = whole book) can only be extended (ADR-0019 continuous plans).
 */
export interface PlanSegmentDraft { bookId: string; unitIds: string[]; locked: boolean; lockedUnitIds: string[] }

class VocabularyError extends Error {
  constructor(public status: number) { super('Vocabulary request failed') }
}

export function useVocabularyPlans() {
  const { isLoggedIn, selectedStudent, apiFetch } = useAuth()
  const books = ref<VocabularyBook[]>([])
  const units = ref<VocabularyUnit[]>([])
  const plans = ref<VocabularyPlans>({ active: null })
  const loading = ref(false)
  const saving = ref(false)
  const unitsLoading = ref(false)
  const unitsReady = ref(false)
  const unitsError = ref('')
  const error = ref('')
  const notice = ref('')
  // The ordered book list; bookId / unitIds edit the selected row and are written back on changes.
  const segments = ref<PlanSegmentDraft[]>([])
  const segmentIndex = ref(0)
  const bookId = ref('')
  const unitIds = ref<string[]>([])
  const dailyNewWords = ref(20)
  const ready = ref(false)
  let generation = 0
  let unitsGeneration = 0
  let disposed = false
  const requests = new Set<AbortController>()
  let unitsController: AbortController | null = null
  const studentId = computed(() => isLoggedIn.value ? selectedStudent.value?.id ?? '' : '')
  const teacherControlled = computed(() => plans.value.active?.controller === 'Teacher')
  const currentLocked = computed(() => segments.value[segmentIndex.value]?.locked ?? false)
  // A locked whole book stays whole; a locked unit list keeps its units and order.
  const wholeBookLocked = computed(() => currentLocked.value && !(segments.value[segmentIndex.value]?.lockedUnitIds.length))
  const lockedUnit = (id: string) => currentLocked.value && (segments.value[segmentIndex.value]?.lockedUnitIds.includes(id) ?? false)
  const usedElsewhere = (id: string) => segments.value.some((row, index) => index !== segmentIndex.value && row.bookId === id)
  const sameUnits = (left: readonly string[], right: readonly string[]) => left.length === right.length && left.every((id, index) => id === right[index])
  /** The drafts with the selected row's current edits applied. */
  const drafts = (): PlanSegmentDraft[] => segments.value.map((row, index) =>
    index === segmentIndex.value ? { ...row, bookId: bookId.value, unitIds: [...unitIds.value] } : row)
  const scopeChanged = computed(() => {
    const active = plans.value.active
    if (!active) return true
    const original = planSegments(active), current = drafts()
    return original.length !== current.length || original.some((segment, index) =>
      segment.bookId !== current[index]!.bookId || !sameUnits(segment.unitIds ?? [], current[index]!.unitIds))
  })
  // Each locked book is unchanged, extended at the end of its units, or turned into the whole book.
  const expansionValid = computed(() => (!plans.value.active || drafts().length >= planSegments(plans.value.active).length) && drafts().every(row => !row.locked || !row.unitIds.length
    || (row.lockedUnitIds.length > 0 && row.unitIds.length >= row.lockedUnitIds.length && sameUnits(row.unitIds.slice(0, row.lockedUnitIds.length), row.lockedUnitIds))))
  const canSave = computed(() => {
    if (saving.value || loading.value || unitsLoading.value || !ready.value || drafts().some(row => !row.bookId)) return false
    const active = plans.value.active
    if (!teacherControlled.value) return unitsReady.value
    if (!scopeChanged.value) return dailyNewWords.value > active!.dailyNewWords
    return expansionValid.value && unitsReady.value && dailyNewWords.value >= active!.dailyNewWords
  })
  const current = (epoch: number, id: string) => !disposed && epoch === generation && studentId.value === id

  async function request<T>(path: string, controller: AbortController, method = 'GET', body?: object): Promise<T> {
    const response = await apiFetch('/api/vocabulary/' + path, {
      signal: controller.signal, method, ...(body ? { body: JSON.stringify(body) } : {})
    })
    if (!response.ok) throw new VocabularyError(response.status)
    const json = await response.json()
    if (!json || json.success !== true || !Object.prototype.hasOwnProperty.call(json, 'data')) throw new VocabularyError(503)
    return json.data as T
  }
  const message = (failure: unknown) => failure instanceof VocabularyError ? (
    failure.status === 403 ? '无权访问或修改该计划，请刷新或联系老师' :
    failure.status === 404 ? '词书、单元或计划不存在，请重新选择' :
    failure.status === 422 ? '词书已停用，请重新选书' :
    failure.status === 400 ? '计划参数或范围无效，请检查后重试' :
    '词汇服务暂时不可用，请重试') : '词汇服务暂时不可用，请重试'

  async function loadUnits() {
    unitsController?.abort()
    const unitEpoch = ++unitsGeneration
    const epoch = generation, id = studentId.value, selectedBook = bookId.value
    units.value = []
    unitsLoading.value = false
    unitsReady.value = false
    unitsError.value = ''
    if (!id || !selectedBook) return
    const controller = new AbortController()
    unitsController = controller
    requests.add(controller)
    unitsLoading.value = true
    try {
      const data = await request<{ units: VocabularyUnit[] }>(
        `catalog/books/${encodeURIComponent(selectedBook)}/units?studentId=${encodeURIComponent(id)}`, controller)
      if (!current(epoch, id) || unitEpoch !== unitsGeneration || controller.signal.aborted) return
      if (!Array.isArray(data.units)) throw new VocabularyError(503)
      units.value = data.units
      unitsReady.value = true
    } catch (failure) {
      if (current(epoch, id) && unitEpoch === unitsGeneration && !controller.signal.aborted) unitsError.value = message(failure)
    } finally {
      requests.delete(controller)
      if (current(epoch, id) && unitEpoch === unitsGeneration) unitsLoading.value = false
    }
  }

  async function reload() {
    if (!studentId.value || loading.value || saving.value) return
    const epoch = generation, id = studentId.value
    const controller = new AbortController()
    requests.add(controller)
    loading.value = true
    ready.value = false
    error.value = ''
    try {
      const [catalog, state] = await Promise.all([
        request<{ books: VocabularyBook[] }>(`catalog/books?studentId=${encodeURIComponent(id)}`, controller),
        request<VocabularyPlans>(`students/${encodeURIComponent(id)}/plan`, controller)
      ])
      if (!current(epoch, id) || controller.signal.aborted) return
      if (!Array.isArray(catalog.books) || !state || !Object.prototype.hasOwnProperty.call(state, 'active'))
        throw new VocabularyError(503)
      books.value = catalog.books
      plans.value = { active: state.active }
      const locked = state.active?.controller === 'Teacher'
      segments.value = state.active ? planSegments(state.active).map(segment => ({
        bookId: segment.bookId, unitIds: [...(segment.unitIds ?? [])], locked, lockedUnitIds: locked ? [...(segment.unitIds ?? [])] : [],
      })) : [{ bookId: '', unitIds: [], locked: false, lockedUnitIds: [] }]
      if (!segments.value.length) segments.value = [{ bookId: '', unitIds: [], locked: false, lockedUnitIds: [] }]
      segmentIndex.value = 0
      bookId.value = segments.value[0]!.bookId
      unitIds.value = [...segments.value[0]!.unitIds]
      dailyNewWords.value = state.active?.dailyNewWords ?? 20
      ready.value = true
      await loadUnits()
    } catch (failure) {
      if (current(epoch, id) && !controller.signal.aborted) error.value = message(failure)
    } finally {
      requests.delete(controller)
      if (current(epoch, id)) loading.value = false
    }
  }

  async function selectBook(id: string) {
    if (saving.value || loading.value || currentLocked.value || usedElsewhere(id)) return
    bookId.value = id
    unitIds.value = []
    error.value = ''
    await loadUnits()
  }

  async function showSegment(index: number) {
    segments.value = drafts()
    segmentIndex.value = index
    bookId.value = segments.value[index]!.bookId
    unitIds.value = [...segments.value[index]!.unitIds]
    error.value = ''
    await loadUnits()
  }

  async function retryUnits() {
    if (saving.value || loading.value || !bookId.value) return
    await loadUnits()
  }

  /** Toggles a unit of the selected book; a teacher's unit stays selected. */
  function toggleUnit(id: string) {
    if (saving.value || loading.value || lockedUnit(id) || wholeBookLocked.value) return
    unitIds.value = unitIds.value.includes(id) ? unitIds.value.filter(unit => unit !== id) : [...unitIds.value, id]
  }

  function wholeBook() {
    if (saving.value || loading.value || wholeBookLocked.value) return
    unitIds.value = []
  }

  async function selectSegment(index: number) {
    if (saving.value || loading.value || index === segmentIndex.value || !segments.value[index]) return
    await showSegment(index)
  }

  /** Appends an empty book row after the current list (also allowed on teacher-controlled plans). */
  async function addSegment() {
    if (saving.value || loading.value || !ready.value || drafts().some(row => !row.bookId)) return
    segments.value = [...drafts(), { bookId: '', unitIds: [], locked: false, lockedUnitIds: [] }]
    await showSegment(segments.value.length - 1)
  }

  /** Removes a book the student may remove: any book of their own plan, or a newly added one. */
  async function removeSegment(index: number) {
    const row = segments.value[index]
    if (saving.value || loading.value || !row || row.locked || segments.value.length <= 1) return
    const current = drafts().filter((_, rowIndex) => rowIndex !== index)
    const next = Math.min(index < segmentIndex.value ? segmentIndex.value - 1 : segmentIndex.value, current.length - 1)
    segments.value = current
    segmentIndex.value = next
    bookId.value = current[next]!.bookId
    unitIds.value = [...current[next]!.unitIds]
    error.value = ''
    await loadUnits()
  }

  async function mutate(field: 'scope' | 'count' | 'all' = 'all', count = dailyNewWords.value) {
    if (!studentId.value || saving.value || loading.value || (field !== 'count' && unitsLoading.value) || !ready.value) return
    const active = plans.value.active
    const writeScope = field !== 'count'
    const writeCount = !active || field !== 'scope'
    const expanding = teacherControlled.value && writeScope && scopeChanged.value
    if (writeScope && (!teacherControlled.value || expanding) && !unitsReady.value) return
    if (writeCount && (!Number.isInteger(count) || count < 1 || count > 200)) {
      error.value = '每组词数须为 1–200 的整数'; return
    }
    if (teacherControlled.value && (expanding ? !expansionValid.value || (writeCount && count < active!.dailyNewWords)
      : !writeCount || count <= active!.dailyNewWords)) {
      error.value = '老师控制的计划只能追加词书或单元、提高每组词数'; return
    }
    if (writeScope && drafts().some(row => !row.bookId)) { error.value = '请选择词书'; return }
    if (!writeScope && !active) { dailyNewWords.value = count; return true }
    const rows = drafts()
    // One book on both sides keeps the original bookId / unitIds contract; otherwise send the whole list.
    const single = rows.length === 1 && (!active || planSegments(active).length === 1) && !teacherControlled.value
    const listBody = { segments: rows.map((row): VocabularyPlanSegment => ({ bookId: row.bookId, unitIds: row.unitIds.length ? [...row.unitIds] : null })) }
    const epoch = generation, id = studentId.value
    const controller = new AbortController()
    requests.add(controller)
    saving.value = true
    error.value = ''
    notice.value = ''
    let refresh = false
    let saved = false
    try {
      const path = active ? `plans/${encodeURIComponent(active.id)}?studentId=${encodeURIComponent(id)}` :
        `students/${encodeURIComponent(id)}/plans`
      const scopeBody = single ? { bookId: rows[0]!.bookId, unitIds: [...rows[0]!.unitIds] } : listBody
      const body = { ...(active ? { version: active.version } : {}),
        ...(writeScope && (!teacherControlled.value || expanding) ? scopeBody : {}),
        ...(writeCount ? { dailyNewWords: count } : {}) }
      await request(path, controller, active ? 'PUT' : 'POST', body)
      if (!current(epoch, id) || controller.signal.aborted) return
      saved = true
      notice.value = active ? '计划已更新' : '计划已创建'
      refresh = true
    } catch (failure) {
      if (!current(epoch, id) || controller.signal.aborted) return
      if (failure instanceof VocabularyError && failure.status === 409) {
        notice.value = '计划已变化，已重新读取；请核对后再操作'
        refresh = true
      } else error.value = message(failure)
    } finally {
      requests.delete(controller)
      if (current(epoch, id)) saving.value = false
    }
    if (refresh && current(epoch, id)) await reload()
    return saved && current(epoch, id)
  }

  function reset() {
    generation++
    unitsGeneration++
    requests.forEach(controller => controller.abort())
    requests.clear()
    plans.value = { active: null }
    books.value = []; units.value = []; bookId.value = ''; unitIds.value = []; segments.value = []; segmentIndex.value = 0
    dailyNewWords.value = 20
    loading.value = false; saving.value = false; unitsLoading.value = false; unitsReady.value = false; unitsError.value = ''; ready.value = false
    error.value = ''; notice.value = ''
  }
  watch(studentId, () => { reset(); void reload() }, { immediate: true, flush: 'sync' })
  onUnmounted(() => { disposed = true; reset() })
  return { studentId, books, units, plans, loading, saving, unitsLoading, unitsReady, unitsError, ready, error, notice,
    bookId, unitIds, dailyNewWords, teacherControlled,
    segments, segmentIndex, currentLocked, wholeBookLocked, lockedUnit, usedElsewhere, scopeChanged, expansionValid, canSave,
    reload, selectBook, selectSegment, addSegment, removeSegment, retryUnits, toggleUnit, wholeBook, save: mutate }
}
