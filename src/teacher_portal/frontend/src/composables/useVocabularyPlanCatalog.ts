import { ref, watch, onUnmounted, type Ref } from 'vue'
import { useVocabulary, getVocabUnitDisplayName, planSegments, type VocabPlan, type VocabPlanSegment, type VocabCatalogBook, type VocabCatalogUnit } from '@/composables/useVocabulary'

/** Catalog labels never change a plan's stored identifiers or scope. */
export function useVocabularyPlanCatalog(plans: Ref<(VocabPlan | null)[]>, owner: Ref<string | null>) {
  const { fetchCatalogBooks, fetchCatalogUnits } = useVocabulary()
  const books = ref<VocabCatalogBook[]>([])
  const units = ref<Record<string, VocabCatalogUnit[]>>({})
  const catalogError = ref('')
  const catalogLoading = ref(false)
  let generation = 0
  let controller: AbortController | null = null
  let disposed = false
  const clear = () => {
    generation++; controller?.abort(); controller = null
    books.value = []; units.value = {}; catalogError.value = ''; catalogLoading.value = false
  }
  const refreshCatalog = async () => {
    const ids = [...new Set(plans.value.flatMap(plan => plan ? planSegments(plan).map(segment => segment.bookId) : []))]
    controller?.abort(); generation++
    if (!owner.value || !ids.length || disposed) { catalogLoading.value = false; return }
    controller = new AbortController()
    const signal = controller.signal, currentGeneration = ++generation, student = owner.value
    const current = () => !disposed && !signal.aborted && currentGeneration === generation && student === owner.value
    catalogLoading.value = true; catalogError.value = ''
    const results = await Promise.allSettled([fetchCatalogBooks(signal), ...ids.map(id => fetchCatalogUnits(id, signal))])
    if (!current()) return
    const catalog = results[0]
    let failed = false
    if (catalog.status === 'fulfilled' && catalog.value.success) books.value = catalog.value.data as VocabCatalogBook[] ?? []
    else failed = true
    ids.forEach((id, index) => {
      const result = results[index + 1]
      if (result.status === 'fulfilled' && result.value.success) units.value[id] = result.value.data as VocabCatalogUnit[] ?? []
      else failed = true
    })
    if (failed) catalogError.value = '词书名称或单元未刷新，保留已读取名称；缺失名称显示编号'
    catalogLoading.value = false
  }
  const bookName = (plan: VocabPlan) => books.value.find(book => book.id === plan.bookId)?.bookName || plan.bookId || '日常背单词'
  const bookNameMissing = (plan: VocabPlan) => !!plan.bookId && !books.value.some(book => book.id === plan.bookId && book.bookName)
  const segmentUnitNames = (segment: VocabPlanSegment) => (segment.unitIds ?? []).map(id => {
    const unit = units.value[segment.bookId]?.find(unit => unit.id === id)
    return unit ? getVocabUnitDisplayName(unit) : `${id}（名称暂不可用）`
  })
  const unitNames = (plan: VocabPlan) => segmentUnitNames({ bookId: plan.bookId, unitIds: plan.unitIds })
  const segmentBookName = (segment: VocabPlanSegment) => books.value.find(book => book.id === segment.bookId)?.bookName || segment.bookId
  /** One label per book in plan order, e.g. "book · unit one · unit two" or "book · 整本书". */
  const segmentLabels = (plan: VocabPlan) => planSegments(plan).map(segment =>
    `${segmentBookName(segment)} · ${segment.unitIds?.length ? segmentUnitNames(segment).join('、') : '整本书'}`)
  watch(owner, clear, { flush: 'sync' })
  watch(() => [owner.value, ...plans.value.map(plan => plan ? planSegments(plan).map(segment => segment.bookId).join('\n') : '')], () => { void refreshCatalog() }, { immediate: true })
  onUnmounted(() => { disposed = true; clear() })
  return { books, units, bookName, bookNameMissing, unitNames, segmentBookName, segmentUnitNames, segmentLabels, catalogError, catalogLoading, refreshCatalog }
}
