import { computed, onMounted, onUnmounted, ref, shallowRef, watch, type Ref } from 'vue'
import type { EmendaFetcher } from '@shared/types/emenda'

interface Row { id: string; status: string }
export interface UploadStatuses {
  extraction: Row[]
  legacy: Row[]
  nextExtraction: number
  nextLegacy: number
}

export function useMistakeBadge(student: () => string | undefined, account: () => string | undefined,
  mounted: Ref<boolean>, fetcher: EmendaFetcher) {
  const uploadStatuses = shallowRef<UploadStatuses>()
  const activation = ref(0)
  function refreshWhenVisible() {
    if (document.visibilityState === 'visible') activation.value++
  }
  onMounted(() => document.addEventListener('visibilitychange', refreshWhenVisible))
  onUnmounted(() => document.removeEventListener('visibilitychange', refreshWhenVisible))
  watch([student, account], () => { uploadStatuses.value = undefined }, { flush: 'sync' })

  // Mounted lists supply the pages they already read. Check only the remaining pages,
  // or start at page one when the student is looking at another tab.
  function sourceCount(source: 'legacy' | 'extraction') {
    const extraction = source === 'extraction'
    const failedStatus = extraction ? 'Failed' : 'failed'
    const unseen = shallowRef(new Set<string>())
    const fullScan = ref(false)
    const rows = computed(() => uploadStatuses.value?.[source] ?? [])
    const firstPage = computed(() => !mounted.value ? 1 : uploadStatuses.value?.[extraction ? 'nextExtraction' : 'nextLegacy'] ?? 0)
    // New uploads can shift a failure past the loaded pages without changing the next page number.
    const loadedIds = computed(() => firstPage.value > 1 ? rows.value.map(row => row.id).join(',') : '')
    watch([student, account], () => { unseen.value = new Set(); fullScan.value = false }, { flush: 'sync' })
    watch([student, account, firstPage, loadedIds, activation], ([studentId, , first], _, cleanup) => {
      if (!studentId || !first) {
        unseen.value = new Set()
        fullScan.value = false
        return
      }
      const id = studentId
      const controller = new AbortController()
      let timer: ReturnType<typeof setTimeout>
      cleanup(() => { controller.abort(); clearTimeout(timer) })
      const init = { signal: controller.signal }
      let checkOptions = extraction && first === 1
      const pageFailures = new Map<number, string[]>()
      const activePages = new Set<number>()
      async function read(remainingPolls: number, refreshPages?: number[]) {
        try {
          if (checkOptions) {
            const options = await fetcher('/api/emenda/options', init)
            if (!options.ok) return
            if (!(await options.json()).data?.enabled) {
              if (!controller.signal.aborted) { unseen.value = new Set(); fullScan.value = true }
              return
            }
            checkOptions = false
          }
          const query = new URLSearchParams({ studentId: id, page: String(first) })
          if (!extraction) query.set('pageSize', '20')
          const path = extraction ? '/api/emenda/extractions' : '/api/pending/list'
          for (let index = 0; !controller.signal.aborted; index++) {
            const page = refreshPages ? refreshPages[index] : first + index
            if (page === undefined) break
            query.set('page', String(page))
            const response = await fetcher(path + '?' + query, init)
            if (!response.ok) return
            const result = await response.json()
            if (!result.success || !Array.isArray(result.data)) return
            const records: Row[] = result.data
            pageFailures.set(page, records.filter(row => row.status === failedStatus).map(row => row.id))
            if (records.some(row => ['Staging', 'Queued', 'Running', 'pending', 'processing'].includes(row.status))) activePages.add(page)
            else activePages.delete(page)
            if (extraction ? !result.hasMore || page >= 100 : page >= result.totalPages || !records.length) break
          }
          if (controller.signal.aborted) return
          unseen.value = new Set(Array.from(pageFailures.values()).flat())
          fullScan.value = first === 1
          if (activePages.size && remainingPolls > 0) {
            timer = setTimeout(() => void read(remainingPolls - 1, Array.from(activePages)), 4000)
          }
        } catch { /* Retain the last known failures if the list cannot be read. */ }
      }
      void read(30)
    }, { immediate: true })
    return computed(() => {
      if (!mounted.value && fullScan.value) return unseen.value.size
      const failures = new Set(unseen.value)
      for (const row of rows.value) {
        if (row.status === failedStatus) failures.add(row.id)
        else failures.delete(row.id)
      }
      return failures.size
    })
  }

  const extraction = sourceCount('extraction')
  const legacy = sourceCount('legacy')
  return { uploadStatuses, count: computed(() => extraction.value + legacy.value) }
}
