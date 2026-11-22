import { ref, type Ref } from 'vue'
import { useAuth } from './useAuth'
import {
  type ReanalyzeJob,
  type ReanalyzeJobUiStatus,
  toReanalyzeUiStatus,
} from '@/types'

/**
 * Module-level singleton: every call to useReanalyzePolling() returns the
 * SAME polling instance, so multiple components (RecordList + RecordCard +
 * ReviewDetail + RecordDetail) share a single 5s setInterval instead of
 * each spinning up their own timer.
 *
 * Lifecycle:
 *  - Timer starts on first trackJob() or first loadActiveOnMount() that finds
 *    a non-empty set.
 *  - Timer stops when activeJobIds becomes empty.
 *  - loadActiveOnMount is idempotent: a no-op if already loaded in this
 *    session.
 */

interface ReanalyzeDoneEvent {
  jobId: string
  itemId: string
  status: 'done' | 'failed'
  newRootCause?: string | null
  errorMessage?: string | null
}

let singleton: ReturnType<typeof create> | null = null

function create() {
  const { apiFetch } = useAuth()
  const canReanalyze = ref(false)
  const activeJobIds = ref<Set<string>>(new Set())
  const jobStatusByItem = ref<Record<string, { jobId: string; status: ReanalyzeJobUiStatus; newRootCause?: string | null; errorMessage?: string | null; completedAt?: string }>>(new Object(null) as Record<string, { jobId: string; status: ReanalyzeJobUiStatus; newRootCause?: string | null; errorMessage?: string | null; completedAt?: string }>)

  let timer: ReturnType<typeof setInterval> | null = null
  let inFlight = false
  let loaded = false
  const onDoneCallbacks: Array<(e: ReanalyzeDoneEvent) => void> = []

  const POLL_INTERVAL_MS = 5000

  function notifyDone(e: ReanalyzeDoneEvent) {
    for (const cb of onDoneCallbacks) {
      try {
        cb(e)
      } catch (err) {
        console.error('useReanalyzePolling: onJobDone callback error', err)
      }
    }
  }

  function maybeStartTimer() {
    if (timer) return
    if (activeJobIds.value.size === 0) return
    void pollOnce()
    timer = setInterval(() => { void pollOnce() }, POLL_INTERVAL_MS)
  }

  function maybeStopTimer() {
    if (timer && activeJobIds.value.size === 0) {
      clearInterval(timer)
      timer = null
    }
  }

  function trackJob(jobId: string, itemId?: string) {
    if (!jobId) return
    if (activeJobIds.value.has(jobId)) return
    const next = new Set(activeJobIds.value)
    next.add(jobId)
    activeJobIds.value = next
    if (itemId) {
      jobStatusByItem.value = {
        ...jobStatusByItem.value,
        [itemId]: { jobId, status: 'pending' },
      }
    }
    maybeStartTimer()
  }

  function untrackJob(jobId: string) {
    if (!activeJobIds.value.has(jobId)) return
    const next = new Set(activeJobIds.value)
    next.delete(jobId)
    activeJobIds.value = next
    maybeStopTimer()
  }

  async function loadActiveOnMount() {
    if (loaded) return
    loaded = true
    try {
      const capabilityResponse = await apiFetch('/api/emenda/options')
      if (!capabilityResponse.ok) { loaded = false; return }
      const capability = await capabilityResponse.json()
      if (capability.success !== true) { loaded = false; return }
      canReanalyze.value = capability.data?.canLegacyReanalyze === true
      if (!canReanalyze.value) return
      const response = await apiFetch('/api/mistake/reanalyze/active-jobs')
      if (!response.ok) return
      const result = await response.json()
      if (result.success && Array.isArray(result.data)) {
        const nextIds = new Set(activeJobIds.value)
        const nextMap: typeof jobStatusByItem.value = { ...jobStatusByItem.value }
        for (const job of result.data as ReanalyzeJob[]) {
          if (job.itemId && job.jobId) {
            const ui = toReanalyzeUiStatus(String(job.status))
            nextMap[job.itemId] = {
              jobId: job.jobId,
              status: ui,
              newRootCause: job.newRootCause,
              errorMessage: job.errorMessage,
              completedAt: job.completedAt,
            }
            nextIds.add(job.jobId)
          }
        }
        activeJobIds.value = nextIds
        jobStatusByItem.value = nextMap
        if (nextIds.size > 0) {
          maybeStartTimer()
        }
      }
    } catch (e) {
      console.warn('useReanalyzePolling: failed to load active jobs', e)
    }
  }

  async function pollOnce() {
    if (inFlight) return
    if (activeJobIds.value.size === 0) {
      maybeStopTimer()
      return
    }
    inFlight = true
    try {
      const ids = Array.from(activeJobIds.value)
      const response = await apiFetch(`/api/mistake/reanalyze/jobs?ids=${ids.join(',')}`)
      if (!response.ok) return
      const result = await response.json()
      if (!result.success || !Array.isArray(result.data)) return

      const nextIds = new Set(activeJobIds.value)
      const nextMap: typeof jobStatusByItem.value = { ...jobStatusByItem.value }
      for (const job of result.data as ReanalyzeJob[]) {
        const ui = toReanalyzeUiStatus(String(job.status))
        if (job.itemId) {
          nextMap[job.itemId] = {
            jobId: job.jobId,
            status: ui,
            newRootCause: job.newRootCause,
            errorMessage: job.errorMessage,
            completedAt: job.completedAt,
          }
        }
        if (ui === 'done' || ui === 'failed') {
          nextIds.delete(job.jobId)
          notifyDone({
            jobId: job.jobId,
            itemId: job.itemId,
            status: ui,
            newRootCause: job.newRootCause,
            errorMessage: job.errorMessage,
          })
          // P2-3: clear terminal status from the per-item map after a short
          // grace period so the badge doesn't linger. The grace period
          // gives the parent component time to refresh root_cause before
          // the badge disappears.
          // Implementation: keep the status for now; consumers can call
          // clearTerminalStatusForItem() explicitly when they refresh data.
        }
      }
      activeJobIds.value = nextIds
      jobStatusByItem.value = nextMap
      maybeStopTimer()
    } catch (e) {
      console.warn('useReanalyzePolling: poll cycle failed', e)
    } finally {
      inFlight = false
    }
  }

  function clearTerminalStatusForItem(itemId: string) {
    if (!(itemId in jobStatusByItem.value)) return
    const current = jobStatusByItem.value[itemId]
    if (current.status === 'done' || current.status === 'failed') {
      const { [itemId]: _, ...rest } = jobStatusByItem.value
      jobStatusByItem.value = rest
    }
  }

  function getStatusForItem(itemId: string) {
    return jobStatusByItem.value[itemId]
  }

  function onJobDone(cb: (e: ReanalyzeDoneEvent) => void) {
    onDoneCallbacks.push(cb)
    return () => {
      const idx = onDoneCallbacks.indexOf(cb)
      if (idx >= 0) onDoneCallbacks.splice(idx, 1)
    }
  }

  return {
    canReanalyze,
    activeJobIds: activeJobIds as Ref<Set<string>>,
    jobStatusByItem,
    trackJob,
    untrackJob,
    loadActiveOnMount,
    getStatusForItem,
    onJobDone,
    clearTerminalStatusForItem,
  }
}

export function useReanalyzePolling() {
  if (!singleton) {
    singleton = create()
  }
  return singleton
}
