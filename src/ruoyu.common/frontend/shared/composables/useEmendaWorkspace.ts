import { computed, onMounted, onUnmounted, ref, watch } from 'vue'
import type { EmendaQuestionDraft, EmendaRegionResult, EmendaRequestInit, EmendaFetcher, EmendaImageSize, EmendaImageState, EmendaItem as Item, EmendaJob, EmendaOptions, EmendaPractice, EmendaQuestionView, EmendaRegion, EmendaSuggestion } from '../types/emenda'

interface WorkspaceProps { studentId: string; sessionKey: string; reviewer?: boolean; fetcher: EmendaFetcher }
interface Envelope<T> { success: boolean; data: T; hasMore?: boolean; errorCode?: string }
class RequestFailure extends Error {
  constructor(readonly status: number, readonly code = '') { super(code) }
}
const failureText = (error: unknown) => {
  if (error instanceof RequestFailure) {
    if (error.code === 'EMENDA_UNAVAILABLE') return '暂不可用：错题分析服务未配置或未开启。'
    if (error.status === 409) return '冲突：数据已变化，请刷新核对后再操作。'
    if (error.status === 413) return '失败：图片过大，请每张控制在 15 MiB 以内。'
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
/** Image-state key for one picture at one size; full keeps the historical unsuffixed key. */
export function emendaImageKey(base: string, size: EmendaImageSize = 'full') { return size === 'full' ? base : `${base}@${size}` }
export function isRecognizedMistake(view: EmendaQuestionView) {
  return view.question.outcome === 'incorrect' && !view.itemDeleted
}

export function useEmendaWorkspace(props: WorkspaceProps, afterSave?: (questionId: string) => void) {
  const options = ref<EmendaOptions | null>(null), discoveryError = ref(''), error = ref(''), notice = ref('')
  const jobs = ref<EmendaJob[]>([]), page = ref(1), hasMore = ref(false), listing = ref(false)
  const selected = ref<EmendaJob | null>(null), questions = ref<EmendaQuestionView[]>([]), version = ref(0), detailLoading = ref(false)
  const admission = ref<{ id: string; count: number } | null>(null)
  const uploadPercent = ref(0)
  const uploadError = ref('')
  const files = ref<File[]>([]), uploading = ref(false), writing = ref(false)
  const items = ref<Record<string, Item>>({}), practices = ref<Record<string, EmendaPractice[]>>({})
  const itemErrors = ref<Record<string, string>>({}), images = ref<Record<string, EmendaImageState>>({})
  const roots = ref<Record<string, string>>({})
  const answers = ref<Record<string, string>>({}), correctness = ref<Record<string, string>>({}), comments = ref<Record<string, string>>({})
  let epoch = 0, detailEpoch = 0, listEpoch = 0, disposed = false
  let rootController = new AbortController(), detailController = new AbortController()
  let poll: number | undefined
  let pollsRemaining = 30
  let listPoll: number | undefined
  let listReadsRemaining = 30
  const learnerPages = new Map<number, EmendaJob[]>()
  const unlisted = new Map<string, EmendaJob>()
  const listError = ref('')
  const urls = new Set<string>(), retryKeys = new Map<string, string>()
  const itemReads = new Map<string, number>()
  const visible = computed(() => options.value?.enabled === true)
  const currentVersion = computed(() => version.value === selected.value?.version)
  const active = (job: EmendaJob) => ['Staging', 'Queued', 'Running'].includes(job.status)
  const isCurrent = (generation: number, detail?: number) => !disposed && generation === epoch && (detail === undefined || detail === detailEpoch)
  const base = () => `${props.reviewer ? 'api' : '/api'}/emenda`
  const studentQuery = () => `studentId=${encodeURIComponent(props.studentId)}`
  const jobUrl = (id: string) => `${base()}/extractions/${encodeURIComponent(id)}`
  const questionUrl = (id: string) => `${jobUrl(selected.value!.id)}/questions/${encodeURIComponent(id)}`
  async function json<T>(url: string, init: EmendaRequestInit = {}, signal = rootController.signal): Promise<Envelope<T>> {
    const response = await props.fetcher(url, { ...init, signal })
    let body: Envelope<T>
    try { body = await response.json() } catch { throw new RequestFailure(response.status) }
    if (!response.ok || body.success !== true) throw new RequestFailure(response.status, body.errorCode)
    return body
  }
  function releaseImages() {
    urls.forEach(url => URL.revokeObjectURL(url)); urls.clear(); images.value = {}
  }
  function close() {
    ++detailEpoch; detailController.abort(); detailController = new AbortController()
    clearTimeout(poll); releaseImages(); selected.value = null; questions.value = []; version.value = 0
    items.value = {}; practices.value = {}; itemErrors.value = {}; roots.value = {}
    answers.value = {}; correctness.value = {}; comments.value = {}; detailLoading.value = false; writing.value = false
    pollsRemaining = 30
  }
  function reset() {
    ++epoch; ++listEpoch; rootController.abort(); rootController = new AbortController(); close()
    clearTimeout(listPoll)
    learnerPages.clear(); unlisted.clear(); listError.value = ''; listReadsRemaining = 30
    admission.value = null
    options.value = null; discoveryError.value = ''; error.value = ''; notice.value = ''; jobs.value = []
    page.value = 1; hasMore.value = false; listing.value = false; files.value = []; uploading.value = false; retryKeys.clear(); uploadError.value = ''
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
  }
  async function loadJobs(target = page.value, polling = false) {
    if (!visible.value || target < 1 || target > 100) return
    const generation = epoch, list = ++listEpoch
    clearTimeout(listPoll)
    if (!polling) listReadsRemaining = 30
    listing.value = true
    listError.value = ''
    try {
      const targets = props.reviewer || target > page.value ? [target]
        : Array.from({ length: target }, (_, i) => i + 1)
          .filter(n => !polling || n === 1 || learnerPages.get(n)?.some(active))
      for (const n of targets) {
        const result = await json<EmendaJob[]>(`${base()}/extractions?${studentQuery()}&page=${n}`)
        if (!isCurrent(generation) || list !== listEpoch) return
        if (props.reviewer) jobs.value = result.data
        else { learnerPages.set(n, result.data); updateLearnerRows() }
        if (n === target) { page.value = target; hasMore.value = result.hasMore === true }
      }
    } catch (cause) {
      if (isCurrent(generation) && list === listEpoch) {
        listError.value = failureText(cause)
      }
    } finally {
      if (isCurrent(generation) && list === listEpoch) {
        listing.value = false
        if (!props.reviewer && !listError.value && jobs.value.some(active) && listReadsRemaining-- > 0) {
          listPoll = window.setTimeout(() => void loadJobs(page.value, true), 4000)
        }
      }
    }
  }
  function schedulePoll(generation: number, detail: number) {
    clearTimeout(poll)
    if (!selected.value || !active(selected.value)) return
    if (pollsRemaining-- <= 0) { notice.value = '自动读取已暂停，请手动刷新任务。'; return }
    poll = window.setTimeout(async () => {
      if (!isCurrent(generation, detail) || !selected.value) return
      await openJob(selected.value.id, true)
    }, 4000)
  }
  async function openJob(id: string, polling = false) {
    if (!polling) { close(); error.value = ''; notice.value = '' }
    const generation = epoch, detail = detailEpoch, signal = detailController.signal
    detailLoading.value = true
    try {
      const result = await json<EmendaJob>(`${jobUrl(id)}?${studentQuery()}`, {}, signal)
      if (!isCurrent(generation, detail)) return
      selected.value = result.data; version.value = result.data.version; questions.value = result.data.questions
      jobs.value = jobs.value.map(job => job.id === id ? result.data : job)
      if (!active(result.data)) await enrich(generation, detail)
      if (isCurrent(generation, detail)) schedulePoll(generation, detail)
    } catch (cause) { if (isCurrent(generation, detail)) error.value = failureText(cause) }
    finally { if (isCurrent(generation, detail)) detailLoading.value = false }
  }
  async function selectVersion(target: number) {
    if (!selected.value || !Number.isInteger(target) || target < 1) return
    const id = selected.value.id, latest = selected.value.version
    if (target !== latest && !selected.value.versions.some(entry => entry.version === target)) return
    ++detailEpoch; detailController.abort(); detailController = new AbortController(); clearTimeout(poll); releaseImages()
    const generation = epoch, detail = detailEpoch
    version.value = target; questions.value = []; items.value = {}; practices.value = {}; itemErrors.value = {}; detailLoading.value = true; error.value = ''
    try {
      if (target === latest) {
        questions.value = selected.value.questions
        await enrich(generation, detail)
      }
    } catch (cause) { if (isCurrent(generation, detail)) error.value = failureText(cause) }
    finally { if (isCurrent(generation, detail)) detailLoading.value = false }
  }
  function cropKey(question: string, index: number, size: EmendaImageSize = 'full') { return emendaImageKey(`crop:${version.value}:${question}:${index}`, size) }
  function sized(url: string, size: EmendaImageSize) { return size === 'full' ? url : `${url}&size=${size}` }
  async function loadImage(key: string, url: string, generation = epoch, detail = detailEpoch) {
    if (images.value[key]?.loading || images.value[key]?.url) return
    images.value = { ...images.value, [key]: { url: '', error: '', loading: true } }
    try {
      const response = await props.fetcher(url, { signal: detailController.signal })
      if (!response.ok) throw new RequestFailure(response.status)
      const blob = await response.blob()
      if (!isCurrent(generation, detail)) return
      if (!blob.type.startsWith('image/')) throw new RequestFailure(502)
      const objectUrl = URL.createObjectURL(blob); urls.add(objectUrl)
      images.value = { ...images.value, [key]: { url: objectUrl, error: '', loading: false } }
    } catch (cause) {
      if (isCurrent(generation, detail)) images.value = { ...images.value, [key]: { url: '', error: failureText(cause), loading: false } }
    }
  }
  // Cards default to the small variant; viewers ask for full explicitly.
  async function loadCrop(question: string, index: number, size: EmendaImageSize = 'small', generation = epoch, detail = detailEpoch) {
    await loadImage(cropKey(question, index, size), sized(`${questionUrl(question)}/images/${version.value}/${index}?${studentQuery()}`, size), generation, detail)
  }
  async function loadSource(id: string, size: EmendaImageSize = 'full') {
    if ((props.reviewer && !options.value?.canReadOriginals) || !selected.value?.sources.some(source => source.id === id)) return
    await loadImage(emendaImageKey(`source:${id}`, size), sized(`${jobUrl(selected.value.id)}/sources/${encodeURIComponent(id)}?${studentQuery()}`, size))
  }
  async function loadItem(question: EmendaQuestionView, generation = epoch, detail = detailEpoch) {
    const id = question.question.id
    if (!question.itemId || question.itemDeleted || question.question.outcome !== 'incorrect') return
    const sequence = (itemReads.get(id) || 0) + 1
    itemReads.set(id, sequence)
    const current = () => isCurrent(generation, detail) && itemReads.get(id) === sequence
    try {
      const result = await json<Item>(`${questionUrl(id)}/mistake?${studentQuery()}`, {}, detailController.signal)
      if (!current()) return
      items.value = { ...items.value, [id]: result.data }; roots.value = { ...roots.value, [id]: result.data.rootCause }
      itemErrors.value = { ...itemErrors.value, [id]: '' }
      const history = await json<EmendaPractice[]>(`${questionUrl(id)}/practices?${studentQuery()}`, {}, detailController.signal)
      if (current()) practices.value = { ...practices.value, [id]: history.data }
    } catch (cause) { if (current()) itemErrors.value = { ...itemErrors.value, [id]: failureText(cause) } }
  }
  async function enrich(generation: number, detail: number) {
    await Promise.all(questions.value.filter(isRecognizedMistake).flatMap(question => [loadItem(question, generation, detail), ...question.images.map((_, index) => loadCrop(question.question.id, index, 'small', generation, detail))]))
  }
  function chooseFiles(next: File[]) {
    if (uploading.value) return
    error.value = ''; notice.value = ''
    uploadError.value = ''
    if (next.length > 30 || next.some(file => !['image/jpeg', 'image/png'].includes(file.type) || file.size === 0 || file.size > 15 * 1024 * 1024)) {
      uploadError.value = '请选择 1 至 30 张 JPEG / PNG 图片，每张不超过 15 MiB。'; return
    }
    admission.value = null
    files.value = [...next]
  }
  async function upload() {
    if (!options.value?.canUpload || props.reviewer || uploading.value || !files.value.length) return
    const generation = epoch, submitted = [...files.value], studentId = props.studentId
    const body = new FormData()
    body.append('studentId', studentId)
    submitted.forEach(file => body.append('images', file, file.name))
    uploadPercent.value = 0
    uploading.value = true
    uploadError.value = ''
    notice.value = ''
    try {
      const result = await json<EmendaJob>(`${base()}/extractions`, {
        method: 'POST', body,
        onUploadProgress(percent) { if (isCurrent(generation)) uploadPercent.value = percent },
      })
      if (!isCurrent(generation)) return
      admission.value = { id: result.data.id, count: submitted.length }
      files.value = []
      unlisted.set(result.data.id, result.data)
      updateLearnerRows()
      void loadJobs()
    } catch (cause) {
      if (isCurrent(generation)) {
        uploadError.value = cause instanceof RequestFailure && cause.status === 400
          ? '错题分析服务未受理这组照片。请核对图片格式和张数；已选照片仍保留。'
          : failureText(cause)
      }
    } finally {
      if (isCurrent(generation)) uploading.value = false
    }
  }
  async function retry() {
    if (!selected.value || selected.value.status !== 'Failed' || props.reviewer || !options.value?.canUpload || writing.value) return
    const generation = epoch, detail = detailEpoch, id = selected.value.id
    const key = retryKeys.get(id) || requestKey(); retryKeys.set(id, key)
    writing.value = true; error.value = ''
    try {
      await json<EmendaJob>(`${jobUrl(id)}/retry?${studentQuery()}`, { method: 'POST', body: JSON.stringify({ requestKey: key }) }, detailController.signal)
      if (!isCurrent(generation, detail)) return
      retryKeys.delete(id)
      void loadJobs()
      await openJob(id, true)
    } catch (cause) { if (isCurrent(generation, detail)) error.value = failureText(cause) }
    finally { if (isCurrent(generation, detail)) writing.value = false }
  }
  /** Deletes the open upload task; true when the caller should close the detail view. */
  async function deleteJob(): Promise<boolean> {
    const job = selected.value
    if (!job || props.reviewer || !options.value?.canDelete || writing.value) return false
    const generation = epoch, detail = detailEpoch
    writing.value = true; error.value = ''
    try {
      await json<unknown>(`${jobUrl(job.id)}?${studentQuery()}`, { method: 'DELETE' }, detailController.signal)
      if (!isCurrent(generation, detail)) return false
      unlisted.delete(job.id)
      for (const [n, records] of learnerPages) learnerPages.set(n, records.filter(entry => entry.id !== job.id))
      updateLearnerRows()
      writing.value = false
      void loadJobs()
      return true
    } catch (cause) {
      if (isCurrent(generation, detail)) {
        error.value = cause instanceof RequestFailure && cause.status === 409 ? '这条记录里已有确认过的错题，不能删除。' : failureText(cause)
      }
      return false
    } finally { if (isCurrent(generation, detail)) writing.value = false }
  }
  async function review(question: EmendaQuestionView) {
    const id = question.question.id
    if (!options.value?.canReview || !currentVersion.value || !Number.isInteger(version.value) || version.value < 1 || items.value[id]?.reviewStatus !== 1 || writing.value) return
    await writeQuestion(question, 'review', { expectedVersion: version.value, reviewStatus: 2, rootCause: roots.value[id] || null, returnReason: null })
  }
  async function analyzeRegion(questionId: string | null, region: EmendaRegion) {
    const job = selected.value, imageUrl = images.value['source:' + region.sourceId]?.url
    if (!job || !imageUrl || !options.value?.canAnalyzeRegion || !currentVersion.value || writing.value) return
    const generation = epoch, detail = detailEpoch, signal = detailController.signal
    writing.value = true; error.value = ''
    try {
      const image = new Image()
      image.src = imageUrl
      await image.decode()
      const scale = Math.min(1, 1400 / Math.max(image.naturalWidth, image.naturalHeight))
      const canvas = document.createElement('canvas')
      canvas.width = Math.max(1, Math.round(image.naturalWidth * scale))
      canvas.height = Math.max(1, Math.round(image.naturalHeight * scale))
      const context = canvas.getContext('2d')
      if (!context) throw new Error('Canvas unavailable')
      context.fillStyle = 'white'; context.fillRect(0, 0, canvas.width, canvas.height)
      context.drawImage(image, 0, 0, canvas.width, canvas.height)
      const result = await json<EmendaRegionResult>(jobUrl(job.id) + '/analyze-region?' + studentQuery(), {
        method: 'POST', body: JSON.stringify({ questionId, expectedVersion: job.version, region,
          preview: canvas.toDataURL('image/jpeg', .78), width: canvas.width, height: canvas.height })
      }, signal)
      if (isCurrent(generation, detail)) return result.data
    } catch (cause) { if (isCurrent(generation, detail)) error.value = failureText(cause) }
    finally { if (isCurrent(generation, detail)) writing.value = false }
  }
  async function adjust(questionId: string | null, command: Adjustment) {
    const job = selected.value
    const flag = command.kind === 'missing-question' ? 'canAddQuestion' : command.kind === 'suggest' || command.kind === 'apply' ? 'canSuggest'
      : command.kind === 'request-images' || command.kind === 'append-images' ? 'canSupplement' : 'canReviseQuestion'
    if (!job || options.value?.[flag] !== true || writing.value || !currentVersion.value || version.value < 1 ||
        job.status !== 'Succeeded' || (questionId && !questions.value.some(view => view.question.id === questionId && !view.itemDeleted)) ||
        (!questionId && flag !== 'canSuggest' && flag !== 'canAddQuestion') ||
        ((flag === 'canSupplement' || command.kind === 'not-mistake') && items.value[questionId!]?.reviewStatus !== 1)) return
    const generation = epoch, detail = detailEpoch
    const route = (questionId ? questionUrl(questionId) : jobUrl(job.id)) + '/' + command.kind + '?' + studentQuery()
    const expectedVersion = version.value
    let body: FormData | string
    if (command.kind === 'append-images') {
      const form = new FormData()
      form.append('expectedVersion', String(expectedVersion))
      for (const file of command.files) form.append('images', file, file.name)
      body = form
    } else {
      body = JSON.stringify({ ...command, expectedVersion, requestKey: requestKey() })
    }
    writing.value = true; error.value = ''; notice.value = ''
    try {
      if (command.kind === 'suggest') {
        const result = await json<EmendaSuggestion>(route, { method: 'POST', body }, detailController.signal)
        if (!isCurrent(generation, detail)) return
        const sourceIds = new Set(job.sources.map(source => source.id))
        if (!result.data?.id || result.data.expectedVersion !== expectedVersion || !Array.isArray(result.data.changes) ||
            !result.data.changes.every(change => change && (!questionId || !change.questionId || change.questionId === questionId) &&
              typeof change.summary === 'string' && Array.isArray(change.regions) &&
              change.regions.every(box => box && sourceIds.has(box.sourceId) &&
                [box.x0, box.y0, box.x1, box.y1].every(Number.isFinite) && box.x0 >= 0 && box.y0 >= 0 &&
                box.x1 <= 1 && box.y1 <= 1 && box.x0 < box.x1 && box.y0 < box.y1)))
          throw new RequestFailure(502)
        return result.data
      }
      const result = await json<{ success: boolean; questionId?: string }>(route, { method: 'POST', body }, detailController.signal)
      if (!isCurrent(generation, detail)) return
      if (result.data?.success !== true) throw new RequestFailure(502)
      const targetId = result.data.questionId || questionId
      if (command.kind === 'missing-question' && !targetId) throw new RequestFailure(502)
      await openJob(job.id)
      if (isCurrent(generation, detail + 1) && selected.value?.id === job.id) {
        notice.value = command.kind === 'request-images' ? '已记录此题的补图提示。'
          : command.kind === 'append-images' ? '补图已追加到原题，仍待审核。' : '调整已保存，没有自动确认错题。'
        if (targetId) afterSave?.(targetId)
      }
    } catch (cause) { if (isCurrent(generation, detail)) error.value = failureText(cause) }
    finally { if (isCurrent(generation, detail)) writing.value = false }
  }
  async function addPractice(question: EmendaQuestionView) {
    const id = question.question.id
    if (props.reviewer || !currentVersion.value || items.value[id]?.reviewStatus !== 2 || writing.value) return
    if (!answers.value[id]?.trim() || !['true', 'false'].includes(correctness.value[id] || '')) { error.value = '请填写订正答案，并明确选择本次自评结果。'; return }
    await writeQuestion(question, 'practices', { studentAnswer: answers.value[id]!.trim(), isCorrect: correctness.value[id] === 'true', comments: comments.value[id] || null })
  }
  async function writeQuestion(question: EmendaQuestionView, action: string, body: object) {
    const generation = epoch, detail = detailEpoch, id = question.question.id
    itemReads.set(id, (itemReads.get(id) || 0) + 1)
    writing.value = true; error.value = ''; notice.value = ''
    try {
      const result = await json<{ success?: boolean }>(`${questionUrl(id)}/${action}?${studentQuery()}`, { method: 'POST', body: JSON.stringify(body) }, detailController.signal)
      if (result.data?.success === false) throw new RequestFailure(502)
      if (!isCurrent(generation, detail)) return
      notice.value = action === 'review' ? '审核已保存。' : '订正已记录，自评结果不代表老师判定。'
      if (action === 'practices') { answers.value = { ...answers.value, [id]: '' }; correctness.value = { ...correctness.value, [id]: '' }; comments.value = { ...comments.value, [id]: '' } }
      await loadItem(question, generation, detail)
    } catch (cause) {
      if (isCurrent(generation, detail)) {
        error.value = failureText(cause)
        if (action === 'review' && cause instanceof RequestFailure && cause.status === 409 && selected.value) {
          await openJob(selected.value.id, true)
          if (isCurrent(generation, detail) && items.value[id]?.reviewStatus === 2) {
            error.value = ''
            notice.value = '这道错题已确认。'
            afterSave?.(id)
          }
        }
      }
    }
    finally { if (isCurrent(generation, detail)) writing.value = false }
  }
  function refreshVisibleJob() {
    if (document.visibilityState !== 'visible' || props.reviewer || detailLoading.value) return
    const job = selected.value
    if (job) {
      if (!active(job) || !currentVersion.value || writing.value) return
      clearTimeout(poll)
      error.value = ''; notice.value = ''
      void openJob(job.id, true)
    } else if (!listing.value && jobs.value.some(active)) {
      void loadJobs(page.value, true)
    }
  }
  watch(() => [props.studentId, props.sessionKey, props.reviewer], () => { void discover() }, { immediate: true, flush: 'sync' })
  onMounted(() => document.addEventListener('visibilitychange', refreshVisibleJob))
  onUnmounted(() => {
    document.removeEventListener('visibilitychange', refreshVisibleJob)
    disposed = true; reset()
  })
  return { options, visible, discoveryError, error, listError, notice, jobs, page, hasMore, listing, selected, questions, version, detailLoading, currentVersion, files, admission, uploadError, uploadPercent, uploading, writing, items, itemErrors, practices, images, roots, answers, correctness, comments, active, discover, loadJobs, openJob, selectVersion, close, chooseFiles, upload, retry, cropKey, loadCrop, loadSource, loadItem, review, adjust, analyzeRegion, addPractice, deleteJob }
}

export type Adjustment =
  | ({ kind: 'missing-question'; regions: EmendaRegion[] } & EmendaQuestionDraft)
  | { kind: 'suggest'; instruction: string; scope: 'question' | 'location' | 'batch'; previousId?: string }
  | { kind: 'apply'; suggestionId: string; regions: EmendaRegion[][] }
  | { kind: 'recrop'; regions: EmendaRegion[] }
  | { kind: 'not-mistake'; reason: string }
  | { kind: 'request-images'; reason: string }
  | { kind: 'append-images'; files: File[] }
