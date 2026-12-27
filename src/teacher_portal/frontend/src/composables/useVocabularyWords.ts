import { ref, computed, watch, onUnmounted } from 'vue'
import { useAuth } from '@/composables/useAuth'
import type { VocabularyWordCounts, VocabularyWordItem, VocabularyWordPage, VocabularyWordView } from '@/types/vocabularyWords'

const PAGE_SIZE = 30
const SEARCH_DELAY_MS = 300
export const WORD_SEARCH_MAX = 50

/**
 * One student's mastered or due words, loaded page by page and appended ("加载更多") for phones.
 * A new student, view or search replaces the list; cancellation plus generations reject late results.
 */
export function useVocabularyWords(studentId: () => string | null, view: () => VocabularyWordView, onDenied?: () => void) {
  const { apiFetch, isLoggedIn, teacherSubjects } = useAuth()
  const items = ref<VocabularyWordItem[]>([])
  const total = ref<number | null>(null)
  const counts = ref<VocabularyWordCounts | null>(null)
  const requestNow = ref<string | null>(null)
  const appliedQuery = ref<string | null>(null)
  const query = ref('')
  const page = ref(0)
  const loading = ref(false)
  const error = ref('')
  const refreshed = ref(false)
  const appendError = computed(() => !!error.value && items.value.length > 0)
  const target = computed(() => isLoggedIn.value && teacherSubjects.value.includes(3) ? studentId() : null)
  const hasMore = computed(() => total.value !== null && items.value.length < total.value)
  let controller: AbortController | null = null
  let generation = 0
  let disposed = false
  let timer: ReturnType<typeof setTimeout> | null = null
  let requestedSearch = ''
  // The request that last failed, so retry repeats exactly it rather than guessing from the rows shown.
  let failed: { page: number; append: boolean; search: string } | null = null

  const keyOf = (item: VocabularyWordItem) =>
    view() === 'due' ? `${item.wordKey}\u0000${item.meanings[0]?.meaningKey ?? ''}` : item.wordKey

  const cancel = () => {
    if (timer) { clearTimeout(timer); timer = null }
    controller?.abort()
    controller = null
    generation++
    loading.value = false
  }

  const clearPage = () => {
    refreshed.value = false
    items.value = []
    total.value = null
    requestNow.value = null
    appliedQuery.value = null
    page.value = 0
    failed = null
    error.value = ''
  }

  /** First pages use the search box; later pages keep the search the shown rows came from. */
  const fetchPage = async (requestedPage: number, append: boolean, search: string, restart = false): Promise<void> => {
    const id = target.value
    const currentView = view()
    if (!id || disposed) return
    if (!append) {
      clearPage()
      requestedSearch = search
    }
    failed = null
    controller?.abort()
    const request = new AbortController()
    controller = request
    const epoch = ++generation
    const current = () => !disposed && !request.signal.aborted && generation === epoch && target.value === id && view() === currentView
    loading.value = true
    error.value = ''
    try {
      const params = new URLSearchParams({ view: currentView, page: String(requestedPage), size: String(PAGE_SIZE) })
      if (search) params.set('q', search)
      const response = await apiFetch(`/api/admin/vocabulary/students/${encodeURIComponent(id)}/words?${params}`, { signal: request.signal })
      if (!current()) return
      if (response.status === 403 || response.status === 404) {
        clearPage()
        counts.value = null
        error.value = response.status === 404 ? '学生不存在' : '无权查看该学生的单词'
        onDenied?.()
        return
      }
      const body = await response.json()
      if (!current()) return
      if (response.status !== 200 || body?.success !== true || !body.data) {
        throw new Error('Unable to read vocabulary words.')
      }
      const data = body.data as VocabularyWordPage
      if (typeof data.studentId !== 'string' || data.studentId.toLowerCase() !== id.toLowerCase() || data.view !== currentView
          || data.page !== requestedPage || (data.query ?? '') !== search || !Array.isArray(data.items)) throw new Error('Invalid word list owner, query or page.')
      // A student can finish reviews while the teacher reads. Offsets from a different total are unsafe.
      if (append && data.total !== total.value) return fetchPage(1, false, search, true)
      const expected = Math.min(PAGE_SIZE, data.total - (requestedPage - 1) * PAGE_SIZE)
      if (data.items.length !== expected || new Set(data.items.map(keyOf)).size !== expected) {
        throw new Error('Inconsistent vocabulary page.')
      }
      if (append) {
        const seen = new Set(items.value.map(keyOf))
        const additions = data.items.filter(item => !seen.has(keyOf(item)))
        if (!additions.length && data.total > items.value.length) throw new Error('Word page did not advance.')
        if (items.value.length + additions.length > data.total || additions.length < data.items.length) {
          return fetchPage(1, false, search, true)
        }
        items.value = [...items.value, ...additions]
      } else {
        items.value = data.items
      }
      total.value = data.total
      counts.value = data.counts
      requestNow.value = data.requestNow
      appliedQuery.value = data.query
      page.value = requestedPage
      refreshed.value = restart
    } catch {
      if (current()) {
        if (!append) clearPage()
        error.value = append ? '更多单词暂时不可用，请重试' : '单词列表暂时不可用，请重试'
        failed = { page: requestedPage, append, search }
      }
    } finally {
      if (current()) loading.value = false
    }
  }

  const currentSearch = () => query.value.trim().slice(0, WORD_SEARCH_MAX)
  /** Reload from the first page with the current search. */
  const reload = () => {
    if (timer) { clearTimeout(timer); timer = null }
    else if (loading.value && currentSearch() === requestedSearch) return
    return fetchPage(1, false, currentSearch())
  }
  const loadMore = () => {
    if (!loading.value && !error.value && hasMore.value) return fetchPage(page.value + 1, true, appliedQuery.value ?? '')
  }
  // A sibling list lost access. Keep only the teacher's input and require a fresh response.
  const revalidate = () => {
    cancel()
    counts.value = null
    return reload()
  }
  /** Repeat the request that failed; with no recorded failure, reload. */
  const retry = () => {
    if (loading.value) return
    const last = failed
    if (last) return fetchPage(last.page, last.append, last.search)
    return reload()
  }

  watch(query, () => {
    const search = currentSearch()
    if (search === requestedSearch) return
    // Invalidate even during the debounce window. A late result must never appear under a new query.
    cancel()
    clearPage()
    requestedSearch = search
    if (!search) return reload()
    loading.value = true
    timer = setTimeout(reload, SEARCH_DELAY_MS)
  })
  watch([target, view], () => {
    cancel()
    clearPage()
    counts.value = null
    requestedSearch = ''
    query.value = ''
    void fetchPage(1, false, '')
  }, { immediate: true, flush: 'sync' })
  onUnmounted(() => { disposed = true; cancel() })

  return { items, total, counts, requestNow, appliedQuery, query, loading, error, refreshed, appendError, hasMore, reload, revalidate, loadMore, retry }
}
