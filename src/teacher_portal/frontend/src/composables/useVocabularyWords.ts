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
export function useVocabularyWords(studentId: () => string | null, view: () => VocabularyWordView) {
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
  const target = computed(() => isLoggedIn.value && teacherSubjects.value.includes(3) ? studentId() : null)
  const hasMore = computed(() => total.value !== null && items.value.length < total.value)
  let controller: AbortController | null = null
  let generation = 0
  let disposed = false
  let timer: ReturnType<typeof setTimeout> | null = null
  // The search text of the latest first-page request, so resetting or retyping the same text sends nothing new.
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

  /** First pages use the search box; later pages keep the search the shown rows came from. */
  const fetchPage = async (requestedPage: number, append: boolean, search: string) => {
    const id = target.value
    const currentView = view()
    if (!id || disposed) return
    if (!append) requestedSearch = search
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
      const body = await response.json()
      if (!current()) return
      if (response.status !== 200 || body?.success !== true || !body.data) {
        if (response.status === 403 || response.status === 404) { items.value = []; total.value = null }
        error.value = response.status === 404 ? '学生不存在' : response.status === 403 ? '无权查看该学生的单词' : '单词列表暂时不可用，请重试'
        failed = { page: requestedPage, append, search }
        return
      }
      const data = body.data as VocabularyWordPage
      if (typeof data.studentId !== 'string' || data.studentId.toLowerCase() !== id.toLowerCase() || data.view !== currentView
          || data.page !== requestedPage || !Array.isArray(data.items)) throw new Error('Invalid word list owner or page.')
      if (append) {
        const seen = new Set(items.value.map(keyOf))
        items.value = [...items.value, ...data.items.filter(item => !seen.has(keyOf(item)))]
      } else {
        items.value = data.items
      }
      total.value = data.total
      counts.value = data.counts
      requestNow.value = data.requestNow
      appliedQuery.value = data.query
      page.value = requestedPage
    } catch {
      if (current()) { error.value = '单词列表暂时不可用，请重试'; failed = { page: requestedPage, append, search } }
    } finally {
      if (current()) loading.value = false
    }
  }

  const currentSearch = () => query.value.trim().slice(0, WORD_SEARCH_MAX)
  /** Reload from the first page with the current search. */
  const reload = () => { if (timer) { clearTimeout(timer); timer = null } void fetchPage(1, false, currentSearch()) }
  const loadMore = () => { if (!loading.value && hasMore.value) void fetchPage(page.value + 1, true, appliedQuery.value ?? '') }
  /** Repeat the request that failed; with no recorded failure, reload. */
  const retry = () => {
    const last = failed
    if (last) void fetchPage(last.page, last.append, last.search)
    else reload()
  }

  watch(query, () => {
    if (timer) { clearTimeout(timer); timer = null }
    if (query.value.trim().slice(0, WORD_SEARCH_MAX) === requestedSearch) return
    timer = setTimeout(() => { timer = null; void fetchPage(1, false, currentSearch()) }, SEARCH_DELAY_MS)
  })
  watch([target, view], () => {
    cancel()
    items.value = []
    total.value = null
    counts.value = null
    requestNow.value = null
    appliedQuery.value = null
    page.value = 0
    error.value = ''
    query.value = ''
    if (timer) { clearTimeout(timer); timer = null }
    failed = null
    void fetchPage(1, false, '')
  }, { immediate: true, flush: 'sync' })
  onUnmounted(() => { disposed = true; cancel() })

  return { items, total, counts, requestNow, appliedQuery, query, loading, error, hasMore, reload, loadMore, retry }
}
