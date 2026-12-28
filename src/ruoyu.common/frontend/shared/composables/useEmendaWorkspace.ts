import { ArchiveDraft, WorksheetUploadError, worksheetPageUploader } from './worksheetPages'
import { computed, onMounted, onUnmounted, ref, watch } from 'vue'
import type { EmendaRequestInit, EmendaFetcher, EmendaImagePurpose, EmendaImageState, EmendaItem as Item, EmendaJob, EmendaOptions, EmendaQuestionView, WorksheetUpload } from '../types/emenda'

// Limits the workspace works within: list polling, upload intake and request payloads.
const LIST_READ_BUDGET = 30
const MAX_LIST_PAGE = 100
const ACTIVE_POLL_DELAY_MS = 4000
const IDLE_POLL_DELAY_MS = 15000
const MAX_UPLOAD_FILES = 30
const MAX_INSTRUCTION_LENGTH = 2000
const MAX_RETRY_ATTEMPTS = 5

interface WorkspaceProps { studentId: string; sessionKey: string; reviewer?: boolean; fetcher: EmendaFetcher }
interface Envelope<T> { success: boolean; data: T; hasMore?: boolean; errorCode?: string }
class RequestFailure extends Error {
  constructor(readonly status: number, readonly code = '') { super(code) }
}
const failureText = (error: unknown) => {
  if (error instanceof RequestFailure) {
    if (error.code === 'EMENDA_ADJUST_SCOPE') return '请只描述这道题需要修改的内容，再试一次。'
    if (error.code === 'EMENDA_ADJUST_UNAVAILABLE') return '识题服务暂未开放单题修改，请稍后再试。'
    if (error.code === 'EMENDA_REMOVE_UNAVAILABLE') return '识题服务暂未开放移除错题，请稍后再试。'
    if (error.code === 'EMENDA_REANALYSIS_UNAVAILABLE') return '按提示重新分析即将开放。'
    if (error.code === 'EMENDA_INVALID_HINT') return '请补充页码、题号或需要核对的线索，再试一次。'
    if (error.code === 'EMENDA_UNAVAILABLE') return '暂不可用：错题分析服务未配置或未开启。'
    if (error.code === 'EMENDA_START_UNAVAILABLE') return '错题分析服务暂未开放手动开始，请稍后再试。'
    if (error.code === 'EMENDA_NOT_STARTED') return '暂无可查看的结果。'
    if (error.status === 409) return '冲突：数据已变化，请刷新核对后再操作。'
    if (error.status === 413) return '失败：请求超过服务端大小限制。'
    if (error.status === 403) return '失败：当前账号没有此项操作权限。'
    if (error.status === 404) return '失败：记录不存在或已移除。'
    if (error.status >= 500) return '暂不可用：错题分析服务未能响应，请稍后手动重试。'
  }
  return '失败：请求未完成，请核对当前状态后手动重试。'
}
function requestKey() {
  const bytes = crypto.getRandomValues(new Uint8Array(16))
  bytes[6] = (bytes[6]! & 15) | 64
  bytes[8] = (bytes[8]! & 63) | 128
  const hex = Array.from(bytes, byte => byte.toString(16).padStart(2, '0')).join('')
  return `${hex.slice(0, 8)}-${hex.slice(8, 12)}-${hex.slice(12, 16)}-${hex.slice(16, 20)}-${hex.slice(20)}`
}
export function emendaImageKey(base: string, purpose: EmendaImagePurpose) { return `${base}@${purpose}` }
export function normalizedEmendaId(id: string) { return id.replace(/-/g, '').toLowerCase() }
/**
 * A mistake by judgment: incorrect, or unknown when the AI could not judge it. Emenda collects both as ordinary pending
 * mistakes that a person confirms or removes; there is no separate "needs checking" type.
 */
export function isJudgedMistake(view: EmendaQuestionView) {
  return view.question.outcome === 'incorrect' || view.question.outcome === 'unknown'
}
export function isRecognizedMistake(view: EmendaQuestionView) {
  return !view.itemDeleted && (isJudgedMistake(view) || (!!view.itemId && isRequestedCorrect(view)))
}
export function isRequestedCorrect(view: EmendaQuestionView) {
  return view.question.outcome === 'correct' && view.includedByRequest === true
}
type JobReceipt = { jobArchived?: boolean; jobDeleted?: boolean }

function closesUpload(receipt: JobReceipt) {
  return receipt.jobArchived === true || receipt.jobDeleted === true
}

export function useEmendaWorkspace(props: WorkspaceProps, afterSave?: (questionId: string, uploadClosed?: boolean) => void, onReturnToList?: () => void) {
  const options = ref<EmendaOptions | null>(null), discoveryError = ref(''), error = ref(''), notice = ref('')
  const jobs = ref<EmendaJob[]>([]), page = ref(1), hasMore = ref(false), listing = ref(false)
  const selected = ref<EmendaJob | null>(null), detailLoading = ref(false)
  const worksheet = ref<WorksheetUpload | null>(null)
  // Ids of uploads whose start request is in flight; the start error names the upload it belongs to.
  const startingIds = ref<string[]>([]), startError = ref(''), startErrorJob = ref('')
  const retryExhausted = computed(() => (selected.value?.attempt ?? 0) >= MAX_RETRY_ATTEMPTS || selected.value?.errorCode === 'attempts_exhausted')
  const questions = computed(() => (selected.value?.questions ?? []).filter(view => !outsideReviewSubjects(view)))
  const sourceOrder = computed(() => new Map(selected.value?.sources.map((source, index) => [source.id, index])))
  function firstSourceIndex(view: EmendaQuestionView) {
    return sourceOrder.value.get(view.question.regions[0]?.sourceId ?? '') ?? Infinity
  }
  const reviewQuestions = computed(() => questions.value.filter(isRecognizedMistake).sort((a, b) => firstSourceIndex(a) - firstSourceIndex(b)))
  const version = computed(() => selected.value?.version ?? 0)
  const admission = ref<{ id: string; count: number } | null>(null)
  const uploadPercent = ref(0), uploadStatus = ref('')
  const uploadError = ref('')
  const files = ref<File[]>([]), uploading = ref(false), writing = ref(false)
  const items = ref<Record<string, Item>>({})
  const itemErrors = ref<Record<string, string>>({}), images = ref<Record<string, EmendaImageState>>({})
  const removingId = ref(''), removalError = ref<{ id: string; text: string } | null>(null)
  let epoch = 0, detailEpoch = 0, listEpoch = 0, disposed = false
  let rootController = new AbortController(), detailController = new AbortController()
  let listPoll: number | undefined
  let listReadsRemaining = LIST_READ_BUDGET
  const learnerPages = new Map<number, EmendaJob[]>()
  const unlisted = new Map<string, EmendaJob>()
  const listError = ref('')
  const urls = new Set<string>(), retryKeys = new Map<string, string>()
  const reanalysisKeys = new Map<string, { instruction: string; key: string; version: number }>()
  const questionFeedback = ref<Record<string, string>>({})
  const adjustmentKeys = new Map<string, { instruction: string; key: string; version: number; itemId: string }>()
  const itemReads = new Map<string, number>()
  const visible = computed(() => options.value?.enabled === true)
  const active = (job: EmendaJob) => ['Staging', 'Queued', 'Running'].includes(job.status) ||
    job.reanalysisStatus === 'Queued' || job.reanalysisStatus === 'Running'
  const isCurrent = (generation: number, detail?: number) => !disposed && generation === epoch && (detail === undefined || detail === detailEpoch)
  const base = () => `${props.reviewer ? 'api' : '/api'}/emenda`
  const studentQuery = () => `studentId=${encodeURIComponent(props.studentId)}`
  const jobUrl = (id: string) => `${base()}/extractions/${encodeURIComponent(id)}`
  const questionUrl = (id: string) => `${jobUrl(selected.value!.id)}/questions/${encodeURIComponent(id)}`
  async function json<T>(url: string, init: EmendaRequestInit = {}, signal = rootController.signal): Promise<Envelope<T>> {
    const response = await props.fetcher(url, { ...init, signal })
    let body: Envelope<T>
    try { body = await response.json() } catch { throw new RequestFailure(response.status) }
    if (response.status === 409 && init.method === 'PUT' && url.includes('/worksheets/') && !signal.aborted)
      draft.value.conflict(body)
    if (!response.ok || body.success !== true) {
      if ((body.errorCode === 'EMENDA_PROCESSING' || body.errorCode === 'EMENDA_NOT_STARTED') && signal === detailController.signal && !signal.aborted) returnToList()
      throw new RequestFailure(response.status, body.errorCode)
    }
    return body
  }
  function releaseImages() {
    urls.forEach(url => URL.revokeObjectURL(url)); urls.clear(); images.value = {}
  }
  function close() {
    ++detailEpoch; detailController.abort(); detailController = new AbortController()
    releaseImages(); selected.value = null; worksheet.value = null
    items.value = {}; itemErrors.value = {}
    removingId.value = ''; removalError.value = null; questionFeedback.value = {}
    detailLoading.value = false; writing.value = false
  }
  const draft = ref(new ArchiveDraft())
  function resetDraft() {
    draft.value.cancelled = true
    draft.value = new ArchiveDraft()
  }
  let worksheetId = ''
  const archiveRefresh = ref(0)
  let uploadPages = worksheetPageUploader()
  function reset() {
    resetDraft()
    worksheetId = ''
    uploadPages = worksheetPageUploader()
    listRead = undefined
    ++epoch; ++listEpoch; rootController.abort(); rootController = new AbortController(); close()
    clearTimeout(listPoll)
    learnerPages.clear(); unlisted.clear(); listError.value = ''; listReadsRemaining = LIST_READ_BUDGET
    startingIds.value = []; startError.value = ''; startErrorJob.value = ''
    admission.value = null
    options.value = null; discoveryError.value = ''; error.value = ''; notice.value = ''; jobs.value = []
    page.value = 1; hasMore.value = false; listing.value = false; files.value = []; uploading.value = false; retryKeys.clear(); reanalysisKeys.clear(); adjustmentKeys.clear(); uploadError.value = ''
  }
  async function discover() {
    reset()
    if (!props.studentId || !props.sessionKey || disposed) return
    const generation = epoch
    try {
      const result = await json<EmendaOptions>(`${base()}/options`)
      if (!isCurrent(generation)) return
      options.value = result.data
      if (result.data.enabled) await loadJobs(1)
    } catch (cause) { if (isCurrent(generation)) discoveryError.value = failureText(cause) }
  }
  function updateLearnerRows() {
    const rows = new Map(unlisted)
    for (const records of learnerPages.values()) {
      for (const job of records) {
        const previous = rows.get(job.id)
        if (!previous || Date.parse(previous.updatedAt) <= Date.parse(job.updatedAt)) {
          rows.set(job.id, job)
          unlisted.delete(job.id)
        }
      }
    }
    jobs.value = Array.from(rows.values())
    clearSettledStartError()
  }
  function clearSettledStartError() {
    // A start error stops applying once that upload has been started elsewhere or has left the list.
    if (startErrorJob.value && jobs.value.find(row => row.id === startErrorJob.value)?.status !== 'AwaitingStart') {
      startError.value = ''; startErrorJob.value = ''
    }
  }
  function forgetJob(jobId: string) {
    ++listEpoch
    unlisted.delete(jobId)
    for (const [number, rows] of learnerPages) {
      learnerPages.set(number, rows.filter(row => row.id !== jobId))
    }
    if (props.reviewer) jobs.value = jobs.value.filter(job => job.id !== jobId)
    else updateLearnerRows()
    listing.value = false
    if (admission.value?.id === jobId) admission.value = null
    archiveRefresh.value++
    afterSave?.('', true)
  }
  let listRead: Promise<void> | undefined
  function refreshUploads() {
    return listRead ?? loadJobs()
  }
  function loadJobs(target = page.value, polling = false) {
    if (options.value?.worksheetArchives) {
      archiveRefresh.value++
      return Promise.resolve()
    }
    const read = readJobs(target, polling)
    listRead = read
    return read.finally(() => { if (listRead === read) listRead = undefined })
  }
  async function readJobs(target: number, polling: boolean) {
    if (!visible.value || target < 1 || target > MAX_LIST_PAGE) return
    const generation = epoch, list = ++listEpoch
    clearTimeout(listPoll)
    if (!polling) listReadsRemaining = LIST_READ_BUDGET
    listing.value = true
    listError.value = ''
    try {
      const targets = props.reviewer || target > page.value ? [target]
        : Array.from({ length: target }, (_, i) => i + 1)
          .filter(n => !polling || n === 1 || learnerPages.get(n)?.some(job => active(job) || job.id === selected.value?.id))
      for (const n of targets) {
        const result = await json<EmendaJob[]>(`${base()}/extractions?${studentQuery()}&page=${n}`)
        if (!isCurrent(generation) || list !== listEpoch) return
        if (props.reviewer) { jobs.value = result.data; clearSettledStartError() }
        else { learnerPages.set(n, result.data); updateLearnerRows() }
        const opened = selected.value
        if (opened && !writing.value && result.data.some(row => row.id === opened.id && active(row))) returnToList()
        if (n === target) { page.value = target; hasMore.value = result.hasMore === true }
      }
    } catch (cause) {
      if (isCurrent(generation) && list === listEpoch) {
        listError.value = failureText(cause)
      }
    } finally {
      if (isCurrent(generation) && list === listEpoch) {
        listing.value = false
        scheduleListRefresh()
      }
    }
  }
  function scheduleListRefresh() {
    clearTimeout(listPoll)
    if (!visible.value) return
    if (jobs.value.some(active) || selected.value) {
      const delay = !listError.value && jobs.value.some(active) && listReadsRemaining-- > 0 ? ACTIVE_POLL_DELAY_MS : IDLE_POLL_DELAY_MS
      listPoll = window.setTimeout(() => void loadJobs(page.value, true), delay)
    }
  }
  function openWorksheet(row: WorksheetUpload, onReadable: () => void) {
    if (props.reviewer || !options.value?.worksheetArchives || !visible.value) return
    if (row.reviewJob) {
      void openJob(row.reviewJob, false, () => {
        if (selected.value) worksheet.value = row
        onReadable()
      })
      return
    }
    close()
    error.value = ''
    notice.value = ''
    worksheet.value = row
    onReadable()
  }
  async function openJob(id: string, refresh = false, onReadable?: () => void) {
    if (!refresh) {
      // A conflict reopens the same job with a fresh request generation. Keep its paper mounted.
      const sheet = worksheet.value?.reviewJob === id ? worksheet.value : null
      close()
      worksheet.value = sheet
      error.value = ''
      notice.value = ''
    }
    const generation = epoch, detail = detailEpoch, signal = detailController.signal
    detailLoading.value = true
    try {
      const result = await json<EmendaJob>(`${jobUrl(id)}?${studentQuery()}`, {}, signal)
      if (!isCurrent(generation, detail)) return
      if (active(result.data)) { showAdmittedJob(result.data); return }
      if (refresh && selected.value?.id === id && selected.value.version !== result.data.version) {
        // Crops use versioned keys. Original pages remain valid for the open upload.
        for (const [key, image] of Object.entries(images.value)) {
          if (!key.startsWith('crop:')) continue
          if (image.url) { URL.revokeObjectURL(image.url); urls.delete(image.url) }
          delete images.value[key]
        }
      }
      selected.value = result.data
      onReadable?.()
      jobs.value = jobs.value.map(job => job.id === id ? result.data : job)
      if (result.data.status === 'Succeeded') await loadReviews(result.data, generation, detail)
      if (isCurrent(generation, detail)) scheduleListRefresh()
      return isCurrent(generation, detail)
    } catch (cause) {
      if (!isCurrent(generation, detail)) return
      if (cause instanceof RequestFailure && cause.status === 404) forgetJob(id)
      else { error.value = failureText(cause); onReadable?.() }
    }
    finally {
      if (isCurrent(generation, detail)) detailLoading.value = false
    }
  }
  function cropKey(question: string, index: number, purpose: EmendaImagePurpose = 'detailUrl') {
    return emendaImageKey(`crop:${version.value}:${question}:${index}`, purpose)
  }
  /** The last read of each picture: a second caller waits for the answer to one under way. */
  const reads = new Map<string, Promise<void>>()
  /** `again` replaces bytes that arrived but could not be shown. */
  async function loadImage(key: string, url: string, again = false) {
    const held = images.value[key]?.url
    if (held && !again) return
    if (held) { URL.revokeObjectURL(held); urls.delete(held) }
    if (!images.value[key]?.loading) reads.set(key, readImage(key, url))
    await reads.get(key)
  }
  async function readImage(key: string, url: string, generation = epoch, detail = detailEpoch) {
    images.value = { ...images.value, [key]: { url: '', error: '', loading: true } }
    const pending = images.value[key]
    try {
      // Staff deployments can live under /teacher/. Keep the BFF path relative to that mount.
      const path = props.reviewer && url.startsWith('/api/') ? url.slice(1) : url
      const response = await props.fetcher(path, { signal: detailController.signal })
      if (!response.ok) throw new RequestFailure(response.status)
      const blob = await response.blob()
      if (!isCurrent(generation, detail) || images.value[key] !== pending) return
      if (!blob.size || !blob.type.startsWith('image/')) throw new RequestFailure(502)
      const objectUrl = URL.createObjectURL(blob); urls.add(objectUrl)
      images.value = { ...images.value, [key]: { url: objectUrl, error: '', loading: false } }
    } catch (cause) {
      if (isCurrent(generation, detail) && images.value[key] === pending) images.value = { ...images.value, [key]: { url: '', error: failureText(cause), loading: false } }
    }
  }
  async function loadCrop(question: string, index: number, purpose: EmendaImagePurpose = 'detailUrl', again = false) {
    const view = questions.value.find(q => q.question.id === question)
    const url = view?.images[index]?.links?.[purpose]
    if (url) await loadImage(cropKey(question, index, purpose), url, again)
  }
  async function loadSource(id: string, purpose: EmendaImagePurpose = 'detailUrl', again = false) {
    if (props.reviewer && !options.value?.canReadOriginals) return
    const url = selected.value?.sources.find(source => source.id === id)?.links?.[purpose]
    if (url) await loadImage(emendaImageKey(`source:${id}`, purpose), url, again)
  }
  function outsideReviewSubjects(view: EmendaQuestionView) {
    return props.reviewer && options.value?.reviewSubjects?.includes(view.question.subject) === false
  }
  async function loadItem(question: EmendaQuestionView, generation = epoch, detail = detailEpoch) {
    const id = question.question.id
    if (!question.itemId || !isRecognizedMistake(question) || outsideReviewSubjects(question)) return
    const sequence = (itemReads.get(id) || 0) + 1
    itemReads.set(id, sequence)
    const current = () => isCurrent(generation, detail) && itemReads.get(id) === sequence
    try {
      const result = await json<Item>(`${questionUrl(id)}/mistake?${studentQuery()}`, {}, detailController.signal)
      if (!current()) return
      if (!Number.isInteger(result.data?.reviewStatus)) throw new RequestFailure(502)
      items.value = { ...items.value, [id]: result.data }
      itemErrors.value = { ...itemErrors.value, [id]: '' }
    } catch (cause) { if (current()) itemErrors.value = { ...itemErrors.value, [id]: failureText(cause) } }
  }
  async function loadReviews(job: EmendaJob, generation: number, detail: number) {
    const linked = questions.value.filter((view): view is EmendaQuestionView & { itemId: string } => !!view.itemId && isRecognizedMistake(view))
    if (!linked.length) return
    if (!options.value?.canReadReviewBatch) {
      await Promise.all(linked.map(view => loadItem(view, generation, detail)))
      return
    }
    const errors: Record<string, string> = {}
    const verified: Record<string, Item> = {}
    try {
      const result = await json<Record<string, Item>>(`${jobUrl(job.id)}/reviews?${studentQuery()}&version=${job.version}`, {}, detailController.signal)
      for (const view of linked) {
        const id = view.question.id
        const item = result.data[id]
        if (item && normalizedEmendaId(item.id) === normalizedEmendaId(view.itemId) && [1, 2, 3].includes(item.reviewStatus)) {
          verified[id] = item
        } else {
          errors[id] = '审核记录暂时无法读取。'
        }
      }
    } catch (cause) {
      for (const view of linked) errors[view.question.id] = failureText(cause)
    }
    if (isCurrent(generation, detail)) { items.value = verified; itemErrors.value = errors }
  }
  function chooseFiles(next: File[]) {
    if (uploading.value) return
    error.value = ''; notice.value = ''
    uploadError.value = ''
    if (next.length > MAX_UPLOAD_FILES || next.some(file => !['image/jpeg', 'image/png'].includes(file.type) || file.size === 0)) {
      uploadError.value = `请选择 1 至 ${MAX_UPLOAD_FILES} 张 JPEG / PNG 图片。`; return
    }
    if (files.value.length === next.length && next.every((file, i) => files.value[i] === file)) return
    resetDraft()
    admission.value = null
    worksheetId = ''
    files.value = [...next]
    if (options.value?.worksheetArchives) draft.value.prepare(next)
  }
  async function upload() {
    if (!options.value?.canUpload || props.reviewer || uploading.value || !files.value.length) return
    const generation = epoch, submitted = [...files.value], studentId = props.studentId
    uploadPercent.value = 0
    uploading.value = true
    uploadError.value = ''
    notice.value = ''
    try {
      const signal = rootController.signal
      const send: EmendaFetcher = (path, init) => props.fetcher(path, { ...init, signal })
      const archive = options.value.worksheetArchives ? draft.value : undefined
      if (archive) {
        uploadStatus.value = '正在检查重复照片…'
        if (!await archive.check(studentId, submitted, 'worksheet', send) || !isCurrent(generation)) return
        uploadStatus.value = ''
      }
      const pages = await uploadPages(studentId, submitted, send,
        percent => { if (isCurrent(generation)) uploadPercent.value = percent },
        message => { if (isCurrent(generation)) uploadStatus.value = message }, undefined, archive)
      if (!isCurrent(generation)) return
      if (archive) {
        worksheetId ||= requestKey()
        const result = await json<{ id: string }>(`/api/students/${encodeURIComponent(studentId)}/worksheets/${worksheetId}`, {
          method: 'PUT', body: JSON.stringify(archive.manifest(pages)), headers: { 'Content-Type': 'application/json' },
        }, signal)
        if (!isCurrent(generation)) return
        if (result.data.id !== worksheetId) throw new RequestFailure(502)
        admission.value = { id: worksheetId, count: submitted.length }
        files.value = []
        resetDraft()
        worksheetId = ''
        archiveRefresh.value++
        return
      }
      const result = await json<EmendaJob>(`${base()}/extractions?${studentQuery()}`, {
        method: 'POST', body: JSON.stringify({ pages }), headers: { 'Content-Type': 'application/json' },
      }, signal)
      if (!isCurrent(generation)) return
      admission.value = { id: result.data.id, count: submitted.length }
      files.value = []
      unlisted.set(result.data.id, result.data)
      updateLearnerRows()
      void loadJobs()
    } catch (cause) {
      if (isCurrent(generation)) {
        uploadError.value = draft.value.matches.length ? '' : cause instanceof WorksheetUploadError ? cause.message : cause instanceof RequestFailure && cause.status === 400
          ? '这组照片未保存。请核对图片格式和张数；已选照片仍保留。'
          : failureText(cause)
      }
    } finally {
      if (isCurrent(generation)) { uploading.value = false; uploadStatus.value = '' }
    }
  }
  function replaceJob(job: EmendaJob) {
    ++listEpoch
    jobs.value = jobs.value.map(row => row.id === job.id ? job : row)
    for (const [number, rows] of learnerPages) {
      learnerPages.set(number, rows.map(row => row.id === job.id ? job : row))
    }
    if (unlisted.has(job.id)) unlisted.set(job.id, job)
  }
  function showAdmittedJob(job: EmendaJob) {
    replaceJob(job)
    returnToList()
  }
  // Uploads wait in AwaitingStart; analysis begins only when the learner starts it from the upload list.
  async function start(id: string) {
    if (props.reviewer || !options.value?.canStart || startingIds.value.includes(id)) return
    if (jobs.value.find(row => row.id === id)?.status !== 'AwaitingStart') return
    const generation = epoch
    startingIds.value = [...startingIds.value, id]
    if (startErrorJob.value === id) { startError.value = ''; startErrorJob.value = '' }
    try {
      const result = await json<EmendaJob>(`${jobUrl(id)}/start?${studentQuery()}`, { method: 'POST' })
      if (!isCurrent(generation)) return
      // The BFF has verified ownership; Student IDs compare case-insensitively as they do there.
      if (result.data?.id !== id || result.data.studentId?.toLowerCase() !== props.studentId.toLowerCase()) throw new RequestFailure(502)
      replaceJob(result.data)
    } catch (cause) {
      if (!isCurrent(generation)) return
      if (cause instanceof RequestFailure && cause.status === 404 && cause.code === 'EMENDA_NOT_FOUND') { forgetJob(id); return }
      startError.value = `未能开始分析。${failureText(cause)}`; startErrorJob.value = id
    } finally {
      if (isCurrent(generation)) {
        startingIds.value = startingIds.value.filter(row => row !== id)
        void loadJobs()
      }
    }
  }
  function returnToList() {
    close()
    onReturnToList?.()
  }
  async function retry() {
    if (!selected.value || selected.value.status !== 'Failed' || retryExhausted.value || props.reviewer || !options.value?.canUpload || writing.value) return
    const generation = epoch, detail = detailEpoch, id = selected.value.id
    const key = retryKeys.get(id) || requestKey(); retryKeys.set(id, key)
    writing.value = true; error.value = ''
    try {
      const result = await json<EmendaJob>(`${jobUrl(id)}/retry?${studentQuery()}`, { method: 'POST', body: JSON.stringify({ requestKey: key }) }, detailController.signal)
      if (!isCurrent(generation, detail)) return
      if (result.data?.id !== id || result.data.studentId !== props.studentId) throw new RequestFailure(502)
      retryKeys.delete(id)
      showAdmittedJob(result.data)
    } catch (cause) {
      if (!isCurrent(generation, detail)) return
      if (cause instanceof RequestFailure && cause.status === 409) {
        await openJob(id, true)
        if (!isCurrent(generation, detail) || retryExhausted.value || selected.value?.status !== 'Failed' || error.value) return
      }
      error.value = failureText(cause)
    } finally { if (isCurrent(generation, detail)) writing.value = false }
  }
  function canRemoveMistake(view: EmendaQuestionView) {
    const id = view.question.id, item = items.value[id]
    return options.value?.canRemoveMistake === true && !outsideReviewSubjects(view) && selected.value?.status === 'Succeeded' &&
      isRecognizedMistake(view) && !!view.itemId && !!item && normalizedEmendaId(item.id) === normalizedEmendaId(view.itemId) &&
      item.reviewStatus === 1 && !itemErrors.value[id]
  }
  async function reloadAfterMutation(jobId: string, committedVersion: number, generation: number, detail: number) {
    if (!await openJob(jobId, true) || !isCurrent(generation, detail) || selected.value?.id !== jobId) return false
    if (selected.value.version < committedVersion) {
      error.value = '最新结果尚未同步，请重新打开本次上传核对。'
      return false
    }
    return true
  }
  async function removeMistake(id: string) {
    const job = selected.value
    const target = job?.questions.find(view => view.question.id === id)
    if (!job || !target || writing.value || detailLoading.value || !canRemoveMistake(target)) return
    const generation = epoch, detail = detailEpoch
    const cards = reviewQuestions.value
    const index = cards.indexOf(target)
    const nextId = (cards[index + 1] ?? cards[index - 1])?.question.id ?? ''
    writing.value = true; removingId.value = id; removalError.value = null; notice.value = ''; error.value = ''
    try {
      const result = await json<JobReceipt & { questionId: string; version: number }>(questionUrl(id) + '/remove-mistake?' + studentQuery(), {
        method: 'POST', body: JSON.stringify({ expectedVersion: job.version })
      }, detailController.signal)
      if (!isCurrent(generation, detail)) return
      if (result.data?.questionId !== id || result.data.version !== job.version + 1) throw new RequestFailure(502)
      if (closesUpload(result.data)) {
        forgetJob(job.id)
        return
      }
      if (!await reloadAfterMutation(job.id, result.data.version, generation, detail)) {
        if (isCurrent(generation, detail) && selected.value?.id === job.id)
          itemErrors.value[id] = error.value || '题目已移除，请重新读取结果。'
        return
      }
      if (selected.value?.questions.some(view => view.question.id === id && isRecognizedMistake(view))) {
        removalError.value = { id, text: '明细仍显示这道题，请重新打开核对。' }
        return
      }
      notice.value = isRequestedCorrect(target) ? '已移除，原题和作答已保留。' : '这道错题已从本次清单移除。'
      afterSave?.(nextId)
    } catch (cause) {
      if (!isCurrent(generation, detail)) return
      if (cause instanceof RequestFailure && (cause.status === 409 || cause.status === 404)) {
        if (await openJob(job.id, true) && isCurrent(generation, detail) && selected.value?.id === job.id) {
          notice.value = isRequestedCorrect(target) && items.value[id]?.reviewStatus === 2
            ? '这道题已确认收录。' : '题目状态已变化，已重新读取本次上传。'
          afterSave?.(selected.value?.questions.some(view => view.question.id === id) ? id : nextId)
        }
      } else {
        removalError.value = { id, text: failureText(cause) }
      }
    } finally {
      if (isCurrent(generation, detail)) { writing.value = false; removingId.value = '' }
    }
  }
  async function reanalyze(text: string) {
    const job = selected.value, instruction = text.trim()
    if (!job || job.status !== 'Succeeded' || active(job) || !job.sources.length || !options.value?.canReanalyze || writing.value || instruction.length > MAX_INSTRUCTION_LENGTH) return
    const generation = epoch, detail = detailEpoch
    const prior = reanalysisKeys.get(job.id)
    const key = prior?.version === job.version && prior.instruction === instruction ? prior.key : requestKey()
    reanalysisKeys.set(job.id, { instruction, key, version: job.version })
    writing.value = true; error.value = ''; notice.value = ''
    try {
      const result = await json<{ jobId: string; requestKey: string; status: NonNullable<EmendaJob['reanalysisStatus']> }>(`${jobUrl(job.id)}/reanalyze?${studentQuery()}`, {
        method: 'POST', body: JSON.stringify({ expectedVersion: job.version, instruction, requestKey: key })
      }, detailController.signal)
      if (!isCurrent(generation, detail)) return
      if (result.data?.jobId !== job.id || result.data.requestKey !== key || !['Queued', 'Running', 'Succeeded', 'Failed'].includes(result.data.status)) throw new RequestFailure(502)
      reanalysisKeys.delete(job.id)
      showAdmittedJob({ ...job, reanalysisScope: 'upload', reanalysisStatus: result.data.status })
    } catch (cause) {
      if (isCurrent(generation, detail)) {
        error.value = failureText(cause)
        if (cause instanceof RequestFailure && cause.status === 409) void loadJobs()
      }
    } finally { if (isCurrent(generation, detail)) writing.value = false }
  }
  async function refreshQuestionConflict(jobId: string, previous: EmendaQuestionView, operation: 'adjust' | 'review' | 'superseded', generation: number, detail: number) {
    await openJob(jobId)
    if (!isCurrent(generation, detail + 1) || selected.value?.id !== jobId) return
    const id = previous.question.id
    const latest = questions.value.find(view => view.question.id === id && isRecognizedMistake(view))
    const item = items.value[id]
    if (!latest?.itemId || !previous.itemId || normalizedEmendaId(latest.itemId) !== normalizedEmendaId(previous.itemId) || !item || normalizedEmendaId(item.id) !== normalizedEmendaId(latest.itemId) || itemErrors.value[id]) {
      error.value = '题目状态已变化，请核对本次上传的最新结果。'
      return
    }
    if (operation === 'superseded') {
      questionFeedback.value[id] = '本次修改已保存，当前显示的是后续更新的结果。'
    } else if (item.reviewStatus === 2) {
      if (operation === 'adjust') questionFeedback.value[id] = '这道题已确认，本次修改未应用。'
      else notice.value = '这道错题已确认。'
    } else if (operation === 'review' && item.reviewStatus === 1 && JSON.stringify(previous) !== JSON.stringify(latest)) {
      questionFeedback.value[id] = '这道题已修改，请核对最新题图后再确认。'
    } else {
      error.value = '上传结果已变化，请重新核对后再操作。'
    }
    // Confirmed cards are hidden by default in a worksheet. Keep the conflict outcome visible.
    if (worksheet.value && item.reviewStatus === 2 && questionFeedback.value[id]) {
      notice.value = questionFeedback.value[id]
      questionFeedback.value[id] = ''
    }
    afterSave?.(id)
  }
  async function adjustQuestion(view: EmendaQuestionView, text: string) {
    const job = selected.value, id = view.question.id, instruction = text.trim(), item = items.value[id]
    if (!options.value?.canAdjustQuestion || !job || active(job) || job.status !== 'Succeeded' || job.version < 1 || writing.value || detailLoading.value ||
        outsideReviewSubjects(view) || view.itemDeleted || !isJudgedMistake(view) || !view.itemId ||
        item?.reviewStatus !== 1 || normalizedEmendaId(item.id) !== normalizedEmendaId(view.itemId) || itemErrors.value[id] ||
        !instruction || instruction.length > MAX_INSTRUCTION_LENGTH) return
    const generation = epoch, detail = detailEpoch, target = job.id + '/' + id
    const prior = adjustmentKeys.get(target)
    const key = prior?.version === job.version && prior.itemId === view.itemId && prior.instruction === instruction ? prior.key : requestKey()
    adjustmentKeys.set(target, { key, instruction, version: job.version, itemId: view.itemId })
    writing.value = true; questionFeedback.value[id] = ''; error.value = ''; notice.value = ''
    try {
      const result = await json<{ jobId: string; questionId: string; requestKey: string; status: NonNullable<EmendaJob['reanalysisStatus']> }>(questionUrl(id) + '/adjust?' + studentQuery(), {
        method: 'POST', body: JSON.stringify({ expectedVersion: job.version, requestKey: key, instruction })
      }, detailController.signal)
      if (!isCurrent(generation, detail)) return
      if (result.data?.jobId !== job.id || result.data.questionId !== id || result.data.requestKey !== key ||
          !['Queued', 'Running', 'Succeeded', 'Failed'].includes(result.data.status)) throw new RequestFailure(502)
      adjustmentKeys.delete(target)
      showAdmittedJob({ ...job, reanalysisScope: 'question', reanalysisStatus: result.data.status })
    } catch (cause) {
      if (!isCurrent(generation, detail)) return
      if (cause instanceof RequestFailure && (cause.status === 409 || cause.status === 404)) {
        await refreshQuestionConflict(job.id, view, cause.code === 'EMENDA_ADJUST_SUPERSEDED' ? 'superseded' : 'adjust', generation, detail)
      } else {
        questionFeedback.value[id] = failureText(cause)
      }
    } finally { if (isCurrent(generation, detail)) writing.value = false }
  }
  async function review(question: EmendaQuestionView) {
    const generation = epoch, detail = detailEpoch, id = question.question.id
    const item = items.value[id]
    if (!isRecognizedMistake(question) || !options.value?.canReview || detailLoading.value || outsideReviewSubjects(question) || !Number.isInteger(version.value) || version.value < 1 || item?.reviewStatus !== 1 || writing.value) return
    const body = { expectedVersion: version.value, reviewStatus: 2 }
    itemReads.set(id, (itemReads.get(id) || 0) + 1)
    writing.value = true; error.value = ''; notice.value = ''
    try {
      const result = await json<JobReceipt & { success?: boolean }>(`${questionUrl(id)}/review?${studentQuery()}`, { method: 'POST', body: JSON.stringify(body) }, detailController.signal)
      if (result.data?.success !== true) throw new RequestFailure(502)
      if (!isCurrent(generation, detail)) return
      if (closesUpload(result.data) && selected.value) {
        forgetJob(selected.value.id)
        return
      }
      items.value = { ...items.value, [id]: { ...item, reviewStatus: 2 } }
      questionFeedback.value[id] = ''
      notice.value = '审核已保存。'
      afterSave?.(id)
      await loadItem(question, generation, detail)
    } catch (cause) {
      if (isCurrent(generation, detail)) {
        error.value = failureText(cause)
        if (cause instanceof RequestFailure && cause.status === 404 && selected.value) {
          // A second family session may already have confirmed the last question.
          await openJob(selected.value.id, true)
        } else if (cause instanceof RequestFailure && cause.status === 409 && selected.value) {
          await refreshQuestionConflict(selected.value.id, question, 'review', generation, detail)
        }
      }
    }
    finally { if (isCurrent(generation, detail)) writing.value = false }
  }
  function refreshVisibleJob() {
    if (document.visibilityState !== 'visible' || detailLoading.value) return
    if (!listing.value && !writing.value && (jobs.value.length || (visible.value && options.value?.worksheetArchives && !selected.value && !worksheet.value))) {
      void loadJobs(page.value)
    }
  }
  watch(() => [props.studentId, props.sessionKey, props.reviewer], () => { void discover() }, { immediate: true, flush: 'sync' })
  onMounted(() => document.addEventListener('visibilitychange', refreshVisibleJob))
  onUnmounted(() => {
    document.removeEventListener('visibilitychange', refreshVisibleJob)
    disposed = true; reset()
  })
  return { draft, worksheet, openWorksheet, archiveRefresh, options, visible, discoveryError, error, listError, notice, jobs, startingIds, startError, start, page, hasMore, listing, selected, questions, reviewQuestions, version, detailLoading, files, admission, uploadError, uploadStatus, uploadPercent, uploading, writing, items, itemErrors, images, active, discover, loadJobs, refreshUploads, openJob, close, chooseFiles, upload, retry, retryExhausted, cropKey, loadCrop, loadSource, loadItem, review, reanalyze, adjustQuestion, questionFeedback, canRemoveMistake, removeMistake, removingId, removalError }
}
