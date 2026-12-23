import { compressLargePhoto, maxPhotoBytes, stillTooLarge } from '../utils/chatWorksheetPhoto'
import { computed, onScopeDispose, ref, watch, type Ref } from 'vue'
import { createTutorSseDecoder } from '../utils/tutorSse'
import { readQuestionMeta, type TutorQuestionMeta } from '../utils/tutorQuestionMeta'

export const interruptedEnding = '（连接中断了，请再发一次）'
export interface TutorTurn { role: 'user' | 'assistant'; content: string; image?: string; meta?: TutorQuestionMeta }
// reasoning is display-only model thinking; it never enters wire history.
export interface TutorMessage extends TutorTurn { id: number; state: 'pending' | 'complete' | 'incomplete'; reasoning?: string }
export interface TutorConversation { id: string; title: string; createdAt: string; updatedAt: string }
export interface TutorExecution { id: string; conversationId: string; status: 'running' | 'completed' | 'interrupted' | 'cancelled' | 'failed'; answer: string; input?: TutorTurn; inputs?: TutorTurn[]; errorCode?: string | null }
export interface TutorPreview { url: string; name: string; image: string }
type ApiFetch = (url: string, options?: RequestInit) => Promise<Response>
interface Operation {
  generation: number; owner: string | null; controller: AbortController
  runId?: string; observer?: AbortController; monitor?: ReturnType<typeof setInterval>
  recoveryId?: string; probing?: boolean; lastEventAt?: number
  reader?: ReadableStreamDefaultReader<Uint8Array>; file?: FileReader
  waitTimer?: ReturnType<typeof setInterval>
}
const prefixes = ['data:image/jpeg;base64,', 'data:image/png;base64,', 'data:image/webp;base64,']
const formats = ['image/jpeg', 'image/png', 'image/webp']
const points = (text: string) => { let count = 0; for (const _point of text) count++; return count }
// Shared timing values: the waiting clock, the read backoff and the recovery monitors.
const MS_PER_SECOND = 1000
const ELAPSED_TICK_MS = 1000
const RETRY_BACKOFF_MS = [500, 1500, 4000]
const ADMISSION_BACKOFF_MS = [500, 1000, 2000]
const STALE_EVENT_MS = 30000
const MONITOR_INTERVAL_MS = 5000
const HEARTBEAT_INTERVAL_MS = 10000
const RECONNECT_TIMEOUT_MS = 10000

// Validate the complete wire body; never trim, shorten or discard history.
export function serializeTutorRequest(messages: TutorTurn[], conversationId?: string, turnSize = 1): string {
  if (!messages.length || messages.length > 80) throw new Error('对话最多提交 80 条消息，请开始新题。')
  for (const message of messages) {
    const limit = message.role === 'user' ? 2000 : 20000
    if (points(message.content) > limit) throw new Error(message.role === 'user'
      ? '每次提问最多 2,000 个字符，请缩短后再发送。'
      : '这条完整回复超过后续对话的 20,000 字符限制，已保留显示，请开始新题。')
    if (message.image !== undefined && (!prefixes.some(prefix => message.image!.startsWith(prefix)) || message.image.length > 4 * Math.ceil(maxPhotoBytes / 3) + 23))
      throw new Error('图片须为 JPEG、PNG 或 WebP，每张最多 10 MiB，请选择较小的图片。')
  }
  const body = JSON.stringify({ messages: messages.map(({ role, content, image }) => ({ role, content, ...(image === undefined ? {} : { image }) })), reasoning: true, ...(conversationId ? { conversationId } : {}), ...(turnSize > 1 ? { turnSize } : {}) })
  if (new TextEncoder().encode(body).byteLength > 128 * 1024 * 1024) throw new Error('本次发送超过 128 MiB，请开始新题或选择较小的图片。')
  return body
}

function responseError(status: number) {
  if (status === 401) return '登录已过期，请重新登录。'
  if (status === 413) return '完整对话或图片超过服务大小限制，请开始新题或选择较小的图片。'
  if (status === 429) return '请求过于频繁或今日用量已达上限，请稍后重试。'
  if (status === 503) return '答疑暂未启用或不可用，请稍后重试。'
  if (status === 400 || status === 415) return '题目或图片未通过服务校验，请检查后重试。'
  if (status === 504) return '答疑等待超时，请重试。'
  return '答疑服务暂时无法回复，请重试。'
}
const utf8Media = (response: Response, media: string) => new RegExp(`^${media}(?:\\s*;\\s*charset\\s*=\\s*"?utf-8"?)?\\s*$`, 'i').test(response.headers.get('Content-Type') || '') && !response.headers.get('Content-Encoding')
const unreadable = '答疑返回了无法读取的回复，请重试。'
const wrongFormat = '请选择 JPEG、PNG 或 WebP 图片。'
const interrupted = '连接中断，本次内容未完成；可明确重试，未完成内容不会加入后续对话。'
const uuid = (value: unknown): value is string => typeof value === 'string' && /^[0-9a-f]{8}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{12}$/i.test(value)
export function pendingTutorExecution(session: string) {
  try {
    const id = sessionStorage.getItem('tutor:execution:' + session)
    return uuid(id) ? id : null
  } catch { return null }
}
type TutorEvent = { type: 'reasoning' | 'text'; text: string }
// One NDJSON line: thinking/answer text, a provider interruption, or an ignored future event type.
function tutorEvent(line: string): TutorEvent | undefined {
  let event: { type?: unknown; text?: unknown }
  try { event = JSON.parse(line) } catch { throw new Error(unreadable) }
  if (event?.type === 'error') throw new Error(interrupted)
  if (event?.type !== 'reasoning' && event?.type !== 'text') return undefined
  if (typeof event.text !== 'string') throw new Error(unreadable)
  return { type: event.type, text: event.text }
}

export function useAiTutor(sessionKey: Ref<string | null>, apiFetch: ApiFetch, studentId?: Ref<string | null>) {
  const busy = ref(false), draft = ref(''), messages = ref<TutorMessage[]>([]), history = ref<TutorTurn[]>([])
  const previews = ref<TutorPreview[]>([]), error = ref(''), announcement = ref('')
  const retrying = ref(false)
  const memoryNotice = ref('')
  const clearingHistory = ref(false)
  const historyAction = ref<'list' | 'delete' | null>(null), historyError = ref('')
  let historyController: AbortController | undefined
  const phase = ref<'idle' | 'image' | 'waiting' | 'thinking' | 'streaming' | 'complete' | 'incomplete'>('idle')
  const canDeleteConversation = computed(() => !historyAction.value && (!busy.value || ['waiting', 'thinking', 'streaming'].includes(phase.value)))
  const elapsedSeconds = ref(0)
  const conversationId = ref<string | null>(null), execution = ref<TutorExecution | null>(null), conversations = ref<TutorConversation[]>([])
  const historyReady = ref(true)
  const disposed = ref(false), retryInput = ref<TutorTurn[] | null>(null)
  let stopCheck: AbortController | undefined
  let uncertainId: string | undefined
  let active: Operation | undefined, generation = 0, messageId = 0
  const available = computed(() => !disposed.value && !!sessionKey.value && (!studentId || !!studentId.value))
  const historyProblem = computed(() => {
    if (!history.value.length) return ''
    try { serializeTutorRequest([...history.value.map(({ role, content }) => ({ role, content })), { role: 'user', content: '' }]); return '' } catch (failure) { return (failure as Error).message }
  })
  const canStartTurn = computed(() => available.value && !busy.value && historyAction.value !== 'delete' && execution.value?.status !== 'running')
  const canSend = computed(() => canStartTurn.value && historyReady.value && !historyProblem.value && (!!draft.value.trim() || previews.value.length > 0))
  const canRetry = computed(() => canStartTurn.value && !historyProblem.value && !!retryInput.value)
  const status = computed(() => !historyReady.value ? '回答已保存，需先同步历史' : phase.value === 'image' ? '正在准备图片…' : phase.value === 'waiting' ? (retrying.value ? '服务暂时未能回复，正在自动重试…' : '正在等待解答…')
    : phase.value === 'thinking' ? '正在接收思路摘要…' : phase.value === 'streaming' ? '正在接收详细解答…' : phase.value === 'incomplete' ? '本次回复未完成 · 可明确重试'
      : historyProblem.value || (phase.value === 'complete' ? '回复已接收 · 可以继续追问' : ''))
  const current = (operation: Operation) => active === operation && operation.generation === generation && operation.owner === sessionKey.value && available.value && !operation.controller.signal.aborted
  const endpoint = (path: string) => `/api/ai-tutor/tutoring/${path}${studentId ? `?studentId=${encodeURIComponent(studentId.value || '')}` : ''}`
  function readTurn(value: unknown): TutorTurn {
    const message = value as Partial<TutorTurn> | null
    if (!message || !['user', 'assistant'].includes(message.role || '') || typeof message.content !== 'string'
      || message.image !== undefined && (typeof message.image !== 'string' || !prefixes.some(prefix => message.image!.startsWith(prefix)))) throw new Error(unreadable)
    return { role: message.role as TutorTurn['role'], content: message.content, ...(message.image === undefined ? {} : { image: message.image }),
      ...(message.meta === undefined ? {} : { meta: readQuestionMeta(message.meta) }) }
  }
  function readExecution(value: unknown): TutorExecution {
    const item = value as Partial<TutorExecution> | null
    if (!item || !uuid(item.id) || !uuid(item.conversationId) || !['running', 'completed', 'interrupted', 'cancelled', 'failed'].includes(item.status || '') || typeof item.answer !== 'string') throw new Error(unreadable)
    if (item.inputs !== undefined && (!Array.isArray(item.inputs) || item.inputs.length < 1 || item.inputs.length > 9)) throw new Error(unreadable)
    const inputs = item.inputs?.map(readTurn)
    if (inputs?.some(turn => turn.role !== 'user')) throw new Error(unreadable)
    return { id: item.id, conversationId: item.conversationId, status: item.status!, answer: item.answer, errorCode: typeof item.errorCode === 'string' ? item.errorCode : null, ...(item.input ? { input: readTurn(item.input) } : {}), ...(inputs ? { inputs } : {}) }
  }
  function clearWaitTimer(operation: Operation | undefined) {
    if (operation?.waitTimer === undefined) return
    clearInterval(operation.waitTimer); operation.waitTimer = undefined
  }
  function startWaitTimer(operation: Operation, elapsed = 0) {
    elapsedSeconds.value = elapsed
    const startedAt = performance.now() - elapsed * MS_PER_SECOND
    operation.waitTimer = setInterval(() => {
      if (current(operation)) elapsedSeconds.value = Math.floor((performance.now() - startedAt) / MS_PER_SECOND)
    }, ELAPSED_TICK_MS)
  }
  function bookmark(id?: string | null) {
    if (!studentId?.value || !sessionKey.value) return null
    const key = 'tutor:execution:' + sessionKey.value
    try {
      if (id === null) sessionStorage.removeItem(key)
      else if (id) sessionStorage.setItem(key, id)
      return pendingTutorExecution(sessionKey.value)
    } catch { return null }
  }
  function newExecutionId() {
    if (!globalThis.crypto?.getRandomValues) return undefined
    // getRandomValues also works on the private HTTP portal.
    const bytes = crypto.getRandomValues(new Uint8Array(16))
    bytes[6] = (bytes[6]! & 15) | 64; bytes[8] = (bytes[8]! & 63) | 128
    const hex = Array.from(bytes, b => b.toString(16).padStart(2, '0')).join('')
    return [hex.slice(0,8), hex.slice(8,12), hex.slice(12,16), hex.slice(16,20), hex.slice(20)].join('-')
  }
  function releasePreview() {
    previews.value.forEach(preview => URL.revokeObjectURL(preview.url))
    previews.value = []
  }
  function cancel(operation: Operation | undefined) {
    if (!operation) return
    clearWaitTimer(operation)
    clearInterval(operation.monitor)
    operation.observer?.abort()
    operation.controller.abort()
    if (operation.file?.readyState === 1) operation.file.abort()
    void operation.reader?.cancel().catch(() => {})
  }
  function waitForConnection(ms: number, signal: AbortSignal) {
    return new Promise<void>(resolve => {
      const done = () => { clearTimeout(timer); signal.removeEventListener('abort', done); resolve() }
      const timer = setTimeout(done, ms)
      signal.addEventListener('abort', done, { once: true })
      if (signal.aborted) done()
    })
  }
  async function retryRead<T>(read: () => Promise<T>, signal: AbortSignal): Promise<T> {
    const delays = RETRY_BACKOFF_MS
    for (let attempt = 0; ; attempt++) {
      signal.throwIfAborted()
      try { return await read() }
      catch (failure) {
        const delay = delays[attempt]
        if (!(failure instanceof TypeError) || delay === undefined) throw failure
        await waitForConnection(delay, signal)
      }
    }
  }
  // A stop or a reopened tab can reach the Agent while the uploaded images are still being admitted.
  async function admissionRead(request: () => Promise<Response>, signal: AbortSignal, wait: boolean) {
    let response = await request()
    if (!wait) return response
    for (const ms of ADMISSION_BACKOFF_MS) {
      if (response.status !== 404 || signal.aborted) break
      await response.body?.cancel()
      await waitForConnection(ms, signal)
      signal.throwIfAborted()
      response = await request()
    }
    return response
  }
  function stop() {
    const operation = active, running = execution.value
    if (stopCheck) return
    if (!operation && running?.status !== 'running') return
    active = undefined; generation++; busy.value = false
    for (const message of messages.value) if (message.state === 'pending') message.state = 'incomplete'
    phase.value = 'incomplete'; error.value = '已停止生成，未完成内容不会加入后续对话。'; announcement.value = '已停止生成。'
    cancel(operation)
    const stopId = operation?.runId ?? operation?.recoveryId ?? (running?.status === 'running' ? running.id : null)
    if (studentId && stopId) {
      error.value = '正在确认停止状态…'; announcement.value = error.value
      const owner = sessionKey.value, ownGeneration = generation
      const path = endpoint('executions/' + stopId + '/stop')
      const stopping = new AbortController()
      stopCheck = stopping; busy.value = true
      void admissionRead(() => apiFetch(path, { method: 'POST', headers: { 'Content-Type': 'application/json' }, body: '{}', signal: stopping.signal }), stopping.signal, !running).then(async response => {
        if (!response.ok) throw new Error('停止状态尚未确认，请更新执行状态。')
        const result = readExecution(await response.json())
        if (sessionKey.value === owner && ownGeneration === generation && available.value) {
          if (result.id !== stopId) throw new Error(unreadable)
          busy.value = false
          conversationId.value = result.conversationId; execution.value = result
          error.value = result.status === 'cancelled' ? '已停止生成，可以用原题重试。' : ''
          announcement.value = error.value
          if (result.status === 'completed') { historyReady.value = false; await loadConversation(result.conversationId, true) }
        }
      }).catch(failure => {
        if (stopCheck === stopping && ownGeneration === generation && available.value) {
          uncertainId = stopId
          error.value = (failure as Error).message
        }
      }).finally(() => {
        if (stopCheck === stopping) { stopCheck = undefined; if (!active) busy.value = false }
      })
    }
  }
  function reset(preserveInput = false) {
    const operation = active
    active = undefined; generation++; busy.value = false
    stopCheck?.abort(); stopCheck = undefined
    uncertainId = undefined
    if (!preserveInput) draft.value = ''
    messages.value = []; history.value = []; error.value = ''; announcement.value = ''; phase.value = 'idle'; retryInput.value = null; elapsedSeconds.value = 0
    conversationId.value = null; execution.value = null
    memoryNotice.value = ''; retrying.value = false
    historyReady.value = true
    clearingHistory.value = false
    if (!preserveInput) releasePreview()
    cancel(operation)
  }
  function operation(): Operation {
    const value = { generation, owner: sessionKey.value, controller: new AbortController() }
    active = value; busy.value = true; error.value = ''; announcement.value = ''
    return value
  }
  function leavePage() {
    cancelHistoryRequest()
    conversations.value = []
    // Keep the current viewer and its accumulated output during in-app navigation.
    if (active && (phase.value === 'waiting' || phase.value === 'thinking' || phase.value === 'streaming')) {
      draft.value = ''
      releasePreview()
    } else reset()
  }
  function imageTurns(images: TutorPreview[], text: string): TutorTurn[] {
    return images.length ? images.map((preview, index) => ({ role: 'user', content: index === images.length - 1 ? text : '', image: preview.image })) : [{ role: 'user', content: text }]
  }
  async function selectImages(files: File[]) {
    if (!available.value || busy.value || execution.value?.status === 'running' || !files.length) return
    if (files.length + previews.value.length > 9) { error.value = '每次最多添加 9 张图片，请减少后重试。'; return }
    if (files.some(file => !formats.includes(file.type))) { error.value = wrongFormat; return }
    const own = operation(); phase.value = 'image'
    const stagedPreviews: TutorPreview[] = []
    try {
      for (const file of files) {
        const staged = file.size > maxPhotoBytes ? await compressLargePhoto(file) : file
        if (!current(own)) return
        const image = await new Promise<string>((resolve, reject) => {
          const reader = new FileReader(); own.file = reader
          reader.onload = () => typeof reader.result === 'string' ? resolve(reader.result) : reject(new Error())
          reader.onerror = () => reject(new Error()); reader.onabort = () => reject(new Error())
          reader.readAsDataURL(staged)
        })
        if (!current(own)) return
        if (image.length > 4 * Math.ceil(maxPhotoBytes / 3) + 23) throw new Error(stillTooLarge)
        const candidate = { url: '', name: file.name, image }
        const images = [...previews.value, ...stagedPreviews, candidate]
        serializeTutorRequest([...(studentId ? [] : history.value), ...imageTurns(images, draft.value)], undefined, images.length)
        candidate.url = URL.createObjectURL(staged); stagedPreviews.push(candidate)
      }
      previews.value.push(...stagedPreviews); stagedPreviews.length = 0; phase.value = 'idle'
    } catch (failure) {
      if (current(own)) { error.value = (failure as Error).message || '图片暂时无法读取，请重新选择。'; phase.value = 'idle' }
    } finally {
      stagedPreviews.forEach(preview => URL.revokeObjectURL(preview.url))
      if (own.file) own.file.onload = own.file.onerror = own.file.onabort = null
      if (current(own)) { active = undefined; busy.value = false }
    }
  }
  function previewFailed(url: string) {
    const index = previews.value.findIndex(preview => preview.url === url)
    if (index < 0) return
    URL.revokeObjectURL(url); previews.value.splice(index, 1); error.value = '图片暂时无法预览，请重新选择。'
  }
  function removeImage(url: string) {
    if (!available.value || busy.value) return
    const index = previews.value.findIndex(preview => preview.url === url)
    if (index < 0) return
    URL.revokeObjectURL(url); previews.value.splice(index, 1); error.value = ''
  }
  // A new connection starts with one authoritative snapshot, then only appended text.
  async function readEvents(id: string, signal: AbortSignal, accept: (event: string, data: Record<string, unknown>) => void, expectedConversation?: string) {
    const response = await apiFetch(endpoint('executions/' + id + '/events'), { headers: { Accept: 'text/event-stream' }, signal })
    if (!response.ok || response.headers.get('X-Execution-Id') !== id || (expectedConversation && response.headers.get('X-Conversation-Id') !== expectedConversation) || !utf8Media(response, 'text/event-stream') || !response.body) {
      await response.body?.cancel()
      if (response.status >= 500) throw new TypeError(responseError(response.status))
      throw new Error(responseError(response.status))
    }
    const reader = response.body.getReader(), decoder = new TextDecoder('utf-8', { fatal: true })
    const events = createTutorSseDecoder((event, data) => accept(event, JSON.parse(data)))
    const abort = () => { void reader.cancel().catch(() => {}) }
    signal.addEventListener('abort', abort, { once: true })
    try {
      while (!signal.aborted) {
        const part = await reader.read()
        if (part.done) { events.push(decoder.decode()); break }
        events.push(decoder.decode(part.value, { stream: true }))
      }
    } finally {
      signal.removeEventListener('abort', abort)
      await reader.cancel().catch(() => {})
      reader.releaseLock()
    }
  }

  async function send(text = draft.value, supplied?: TutorTurn[], resumeId?: string) {
    if (!canStartTurn.value || !historyReady.value) return
    const inputs = supplied ?? imageTurns(previews.value, text)
    if (!inputs.some(input => input.content.trim() || input.image)) return
    memoryNotice.value = ''
    let body: string
    try {
      body = resumeId ? '{}' : serializeTutorRequest(studentId ? inputs : [...history.value, ...inputs], conversationId.value || undefined, inputs.length)
    } catch (failure) { error.value = (failure as Error).message; return }
    // A new question must never retain the previous answer's recovery target.
    if (studentId && !resumeId) execution.value = null
    const previousPartial = resumeId ? messages.value.filter(message => message.role === 'assistant' && message.state === 'incomplete' && message.content) : []
    if (studentId) messages.value = history.value.map(turn => ({ ...turn, id: ++messageId, state: 'complete' as const }))
    const own = operation(); phase.value = 'waiting'; retryInput.value = inputs.map(input => ({ ...input }))
    own.runId = studentId ? resumeId ?? (supplied ? uncertainId : undefined) ?? newExecutionId() : undefined
    uncertainId = undefined
    let reconcile = false
    if (own.runId) bookmark(own.runId)
    retrying.value = false
    startWaitTimer(own)
    // During a long header wait, the read-only feed can report a real SDK retry.
    let observing = false
    own.monitor = own.runId ? setInterval(() => {
      if (!current(own) || !own.runId) return
      if (observing) {
        if (performance.now() - own.lastEventAt! >= STALE_EVENT_MS) own.observer?.abort()
        return
      }
      observing = true
      own.lastEventAt = performance.now()
      own.observer = new AbortController()
      void readEvents(own.runId, own.observer.signal, (event, data) => {
        if (!current(own)) return
        own.lastEventAt = performance.now()
        if (event === 'status') retrying.value = data.retrying === true
        if (event === 'terminal' || event === 'reasoning' || event === 'text'
          || event === 'snapshot' && (data.text || data.reasoning)) void reconnect()
      }).catch(() => {}).finally(() => { observing = false })
    }, MONITOR_INTERVAL_MS) : undefined
    const closeMonitor = () => { clearInterval(own.monitor); own.observer?.abort() }
    const users: TutorMessage[] = inputs.map(input => ({ ...input, id: ++messageId, state: 'pending' }))
    const answer: TutorMessage = { role: 'assistant', content: '', reasoning: '', id: ++messageId, state: 'pending' }
    const firstUser = messages.value.length
    messages.value.push(...users, ...previousPartial, answer)
    const markUsers = (state: TutorMessage['state']) => { for (let index = firstUser; index < firstUser + users.length; index++) messages.value[index]!.state = state }
    // Use the reactive entry for subsequent streamed writes.
    const displayed = messages.value[messages.value.length - 1]!
    draft.value = ''; releasePreview()
    try {
      reconcile = !!own.runId
      const response = await apiFetch(endpoint(resumeId ? `executions/${resumeId}/resume` : 'chat'), { method: 'POST', headers: { 'Content-Type': 'application/json', Accept: studentId ? 'text/event-stream' : 'application/x-ndjson, text/plain', ...(own.runId ? { 'X-Client-Execution-Id': own.runId } : {}) }, body, signal: own.controller.signal })
      closeMonitor()
      if (!current(own)) { void response.body?.cancel().catch(() => {}); return }
      if (studentId) {
        const id = response.headers.get('X-Conversation-Id'), run = response.headers.get('X-Execution-Id')
        if (uuid(id) && uuid(run)) {
          if (own.runId) { own.runId = run; bookmark(run) }
          conversationId.value = id; execution.value = { id: run, conversationId: id, status: response.ok ? 'running' : 'failed', answer: '', input: inputs[inputs.length - 1], inputs }
        } else if (response.ok) throw new Error(unreadable)
      }
      if (response.status !== 200) {
        reconcile = !!own.runId && (response.status === 409 || (!execution.value && response.status >= 500))
        if (!reconcile && !execution.value && own.runId) bookmark(null)
        if (response.status === 503 && utf8Media(response, 'application/json')) {
          const problem = await response.json().catch(() => null)
          if (problem?.error?.code === 'UPSTREAM_BUSY') throw new Error('答疑服务繁忙，稍后可以重试这道题。')
        } else void response.body?.cancel().catch(() => {})
        throw new Error(responseError(response.status))
      }
      // A provider without reasoning support ignores the flag and answers in plain text.
      const events = utf8Media(response, 'application/x-ndjson')
      const sse = utf8Media(response, 'text/event-stream')
      if ((studentId ? !sse : !(events || utf8Media(response, 'text/plain'))) || !response.body) { void response.body?.cancel().catch(() => {}); throw new Error(unreadable) }
      own.reader = response.body.getReader()
      if (own.runId) monitorConnection(own)
      const decoder = new TextDecoder('utf-8', { fatal: true })
      let pendingLine = ''
      let completed = false
      const eventDecoder = createTutorSseDecoder((event, data) => {
        if (completed) throw new Error(unreadable)
        if (!['reasoning', 'text', 'done', 'error'].includes(event)) return
        const value = JSON.parse(data)
        if (event === 'error') throw new Error(interrupted)
        if (event === 'done') {
          if (value.conversationId !== conversationId.value || value.executionId !== execution.value?.id) throw new Error(unreadable)
          if (value.memoryStatus === 'unavailable') memoryNotice.value = '回答已保存，本次辅导记忆暂未更新或未能参与回答。'
          else if (value.memoryStatus === 'skipped') memoryNotice.value = '回答已保存，本次文字较长，未提炼辅导记忆。'
          completed = true; return
        }
        if (typeof value.text !== 'string') throw new Error(unreadable)
        if (event === 'reasoning') displayed.reasoning += value.text
        else { displayed.content += value.text; if (execution.value) execution.value.answer = displayed.content }
      })
      const receive = (text: string, flush = false) => {
        if (sse) { eventDecoder.push(text); return }
        if (!events) { displayed.content += text; return }
        const lines = (pendingLine + text).split('\n')
        pendingLine = flush ? '' : lines.pop()!
        for (const line of lines) {
          const event = line ? tutorEvent(line) : undefined
          if (event?.type === 'reasoning') displayed.reasoning += event.text
          else if (event) displayed.content += event.text
        }
      }
      while (true) {
        const part = await own.reader.read()
        if (!current(own)) return
        if (part.done) { receive(decoder.decode(), true); break }
        own.lastEventAt = performance.now()
        receive(decoder.decode(part.value, { stream: true }))
        if (displayed.content) { phase.value = 'streaming'; clearWaitTimer(own) }
        else if (displayed.reasoning) phase.value = 'thinking'
      }
      if (!current(own)) return
      if (sse && !completed) throw new Error(interrupted)
      if (!displayed.content.trim()) throw new Error('AI 未返回解答，请明确重试。')
      if (!events && displayed.content.trimEnd().endsWith(interruptedEnding)) throw new Error(interrupted)
      history.value.push(...inputs.map(input => ({ ...input })), { role: 'assistant', content: displayed.content })
      markUsers('complete'); displayed.state = 'complete'
      reconcile = false
      phase.value = 'complete'; retryInput.value = null; announcement.value = 'AI 回复已接收，可以阅读详细解答或继续追问。'
      if (execution.value) { execution.value.status = 'completed'; bookmark(null) }
    } catch (failure) {
      if (current(own)) {
        displayed.state = 'incomplete'; markUsers('incomplete'); phase.value = 'incomplete'
        if (execution.value?.status === 'running') execution.value.status = 'interrupted'
        error.value = failure instanceof TypeError ? '网络或回复编码异常，本次内容未完成，请重试。' : (failure as Error).message || '本次回复未完成，请重试。'
        announcement.value = error.value
      }
    } finally {
      closeMonitor()
      clearWaitTimer(own)
      try { await own.reader?.cancel() } catch { /* The read may already have failed. */ }
      own.reader?.releaseLock()
      if (current(own)) {
        active = undefined; busy.value = false
        if (reconcile && own.runId) { uncertainId = own.runId; void restorePending(own.runId) }
      }
    }
  }
  async function restorePending(id = bookmark(), waitForUpload = false) {
    if (!id || !available.value || busy.value) return
    const own = operation()
    own.recoveryId = id
    let conversation: string | undefined
    try {
      const signal = own.controller.signal
      const response = await retryRead(() => admissionRead(() => apiFetch(endpoint('executions/' + id), { headers: { Accept: 'application/json' }, signal }), signal, waitForUpload), signal)
      if (!current(own)) return
      if (response.status === 404) {
        if (retryInput.value) error.value = '未查到已受理的答疑，可以重试这道题。'
        else error.value = '暂时找不到这次提交，可稍后从对话历史查看。'
        return 'missing' as const
      }
      if (!response.ok) throw new Error(responseError(response.status))
      const run = readExecution(await response.json())
      if (!current(own)) return
      if (run.id !== id) throw new Error(unreadable)
      conversation = run.conversationId
    } catch { if (current(own)) error.value = '暂时无法连接，可从对话历史重新打开这道题。' }
    finally { if (current(own)) { busy.value = false; active = undefined } }
    if (conversation && own.generation === generation && available.value) await loadConversation(conversation, true, id)
  }

  function monitorConnection(own: Operation) {
    own.lastEventAt = performance.now()
    own.monitor = setInterval(() => {
      // The recovery feed sends heartbeats every ten seconds, even during model silence.
      if (current(own) && performance.now() - own.lastEventAt! >= STALE_EVENT_MS) void reconnect()
    }, HEARTBEAT_INTERVAL_MS)
  }
  async function reconnect() {
    if (!available.value || stopCheck) return
    const previous = active
    if (!previous) {
      if (execution.value && execution.value.status !== 'running' && !uncertainId) return
      return restorePending(uncertainId ?? execution.value?.id ?? bookmark(), true)
    }
    if (previous.recoveryId) {
      cancel(previous); active = undefined; busy.value = false
      return restorePending(previous.recoveryId, true)
    }
    const id = previous.runId
    if (!id || previous.probing) return
    previous.probing = true
    try {
      let run = execution.value
      if (run?.id !== id || run.status !== 'running') {
        // The POST may still be uploading. Only replace it after the Agent confirms admission.
        const signal = AbortSignal.any([previous.controller.signal, AbortSignal.timeout(RECONNECT_TIMEOUT_MS)])
        const result = await stateRequest('executions/' + id, previous, signal)
        if (!current(previous)) return
        run = readExecution(result)
        // An explicit resume reuses the ID of the prior failed/stopped attempt.
        if (run.id !== id || (run.status !== 'running' && run.status !== 'completed')) return
      }
      cancel(previous); active = undefined; busy.value = false
      conversationId.value = run.conversationId; execution.value = run
      if (run.status === 'running') void follow(run, elapsedSeconds.value)
      else await loadConversation(run.conversationId, true, id)
    } catch { /* An unconfirmed submission keeps its original upload and reader. */ }
    finally { previous.probing = false }
  }
  async function follow(run: TutorExecution, elapsed = 0) {
    const own = operation()
    own.runId = run.id
    retrying.value = false
    const answer = messages.value[messages.value.length - 1]!
    let priorSummary = answer.reasoning
    if (!answer.content) startWaitTimer(own, elapsed)
    monitorConnection(own)
    let terminal = false
    try {
      const accept = (event: string, data: Record<string, unknown>) => {
        if (!current(own)) return
        own.lastEventAt = performance.now()
        if (event === 'snapshot' || event === 'reasoning' || event === 'text') {
          if (typeof data.text !== 'string') throw new Error(unreadable)
          if (event === 'snapshot') {
            if (data.reasoning !== undefined && typeof data.reasoning !== 'string') throw new Error(unreadable)
            priorSummary = answer.reasoning || priorSummary
            // Older feeds snapshot only the answer. Keep the summary already received for this turn.
            if (data.reasoning !== undefined) answer.reasoning = data.reasoning
            answer.content = data.text
          } else if (event === 'reasoning') answer.reasoning = (answer.reasoning ?? '') + data.text
          else answer.content += data.text
          phase.value = answer.content ? 'streaming' : answer.reasoning ? 'thinking' : 'waiting'
          if (answer.content) clearWaitTimer(own)
        } else if (event === 'status') retrying.value = data.retrying === true
        else if (event === 'terminal') {
          terminal = true
          if (data.status === 'completed' && !answer.reasoning) answer.reasoning = priorSummary
        }
      }
      await retryRead(async () => {
        await readEvents(run.id, own.controller.signal, accept, run.conversationId)
        if (!terminal) throw new TypeError(interrupted)
      }, own.controller.signal)
    } catch {
      if (current(own)) error.value = '连接已断开，可点“更新执行状态”接回回答。'
    } finally {
      clearInterval(own.monitor)
      clearWaitTimer(own)
      if (current(own)) {
        active = undefined; busy.value = false
        if (terminal) await loadConversation(run.conversationId, true, run.id)
      }
    }
  }

  async function stateRequest(path: string, own: Operation, signal = own.controller.signal) {
    const response = await apiFetch(endpoint(path), { method: 'GET', headers: { Accept: 'application/json' }, signal })
    if (!current(own)) return undefined
    if (!response.ok) throw new Error(responseError(response.status))
    if (!utf8Media(response, 'application/json')) throw new Error(unreadable)
    return response.json()
  }
  function cancelHistoryRequest() {
    historyController?.abort()
    historyController = undefined; historyAction.value = null; historyError.value = ''
  }
  // Browsing history must not detach a different conversation's live answer.
  async function withHistoryRequest(action: 'list' | 'delete', run: (signal: AbortSignal) => Promise<void>) {
    if (!studentId?.value || !available.value || historyAction.value || clearingHistory.value) return false
    const controller = new AbortController()
    historyController = controller; historyAction.value = action; historyError.value = ''
    try {
      await run(controller.signal)
      return !controller.signal.aborted
    } catch (failure) {
      if (!controller.signal.aborted) historyError.value = (failure as Error).message
      return false
    } finally {
      if (historyController === controller) { historyController = undefined; historyAction.value = null }
    }
  }
  async function refreshHistory() {
    return withHistoryRequest('list', async signal => {
      const response = await apiFetch(endpoint('conversations'), { method: 'GET', headers: { Accept: 'application/json' }, signal })
      if (!response.ok) throw new Error(responseError(response.status))
      if (!utf8Media(response, 'application/json')) throw new Error(unreadable)
      const rows: unknown = await response.json()
      if (signal.aborted) return
      if (!Array.isArray(rows) || rows.some(item => !uuid(item?.id) || typeof item.title !== 'string' || typeof item.createdAt !== 'string' || typeof item.updatedAt !== 'string')) throw new Error(unreadable)
      conversations.value = rows.map(({ id, title, createdAt, updatedAt }) => ({ id, title, createdAt, updatedAt }))
    })
  }
  async function deleteConversation(id: string) {
    if (!uuid(id) || !canDeleteConversation.value) return false
    return withHistoryRequest('delete', async signal => {
      const unconfirmed = '删除结果未确认，请重新打开对话历史后核对。'
      const response = await apiFetch(endpoint(`conversations/${id}`), { method: 'DELETE', headers: { Accept: 'application/json' }, signal })
        .catch(() => { throw new Error(unconfirmed) })
      if (response.status === 409) throw new Error('该对话正在生成回答，请先停止再删除。')
      if (!utf8Media(response, 'application/json')) throw new Error(unconfirmed)
      const result = await response.json().catch(() => null)
      if (signal.aborted) return
      const alreadyHidden = response.status === 404 && result?.error?.code === 'CONVERSATION_NOT_FOUND'
      if (!alreadyHidden && (!response.ok || result?.id !== id)) throw new Error(unconfirmed)
      conversations.value = conversations.value.filter(item => item.id !== id)
      if (conversationId.value === id) {
        if (execution.value?.id === bookmark()) bookmark(null)
        reset(true)
      }
      announcement.value = '已从对话历史中删除。'
    })
  }
  async function clearHistory() {
    if (!studentId || !available.value || busy.value || historyAction.value) return false
    if (execution.value?.status === 'running') { error.value = '仍有回答正在生成，请先停止再清除。'; return false }
    const own = operation()
    clearingHistory.value = true
    try {
      const response = await apiFetch(endpoint('conversations'), { method: 'DELETE', headers: { Accept: 'application/json' }, signal: own.controller.signal })
      if (!current(own)) return false
      if (!response.ok) {
        error.value = response.status === 409 ? '仍有回答正在生成，请先停止再清除。'
          : response.status === 401 ? responseError(401) : '清除结果未确认，请刷新对话历史后核对。'
        return false
      }
      if (!utf8Media(response, 'application/json')) throw new Error(unreadable)
      const result = await response.json()
      if (!current(own)) return false
      if (!Number.isSafeInteger(result?.deletedCount) || result.deletedCount < 0) throw new Error(unreadable)
      bookmark(null)
      reset(true)
      conversations.value = []
      announcement.value = '对话历史已清除。'
      return true
    } catch {
      if (current(own)) error.value = '清除结果未确认，请刷新对话历史后核对。'
      return false
    } finally {
      if (current(own)) { active = undefined; busy.value = false; clearingHistory.value = false }
    }
  }
  async function loadConversation(id: string, preserveInput = false, recoveryId?: string) {
    if (!studentId || !available.value || busy.value || !uuid(id) || (historyAction.value === 'delete' && !preserveInput)) return
    // An unsent question and its photos stay in the composer while the student looks through saved conversations.
    if (!preserveInput) reset(true)
    const own = operation()
    own.recoveryId = recoveryId
    try {
      const read = () => stateRequest(`conversations/${id}`, own)
      const detail = recoveryId ? await retryRead(read, own.controller.signal) : await read()
      if (!current(own)) return
      if (!detail || detail.id !== id || !Array.isArray(detail.messages)) throw new Error(unreadable)
      const turns: TutorTurn[] = detail.messages.map(readTurn)
      const run = detail.execution ? readExecution(detail.execution) : null
      if (run && run.conversationId !== id) throw new Error(unreadable)
      uncertainId = undefined
      conversationId.value = id; history.value = turns
      historyReady.value = true
      retryInput.value = null
      const liveSummary = preserveInput && run && run.id === execution.value?.id
        ? messages.value[messages.value.length - 1]?.reasoning : undefined
      messages.value = turns.map(turn => ({ ...turn, id: ++messageId, state: 'complete' as const }))
      const last = messages.value[messages.value.length - 1]
      if (run?.status === 'completed' && liveSummary && last?.role === 'assistant') last.reasoning = liveSummary
      execution.value = run
      if (!preserveInput) bookmark(run && run.status !== 'completed' ? run.id : null)
      if (run && run.status !== 'completed') {
        const inputs = run.inputs ?? (run.input ? [run.input] : [])
        if (inputs.length) { retryInput.value = inputs; messages.value.push(...inputs.map(input => ({ ...input, id: ++messageId, state: 'incomplete' as const }))) }
        messages.value.push({ role: 'assistant', content: run.answer, reasoning: liveSummary, id: ++messageId, state: 'incomplete' })
        if (run.status === 'running') {
          bookmark(run.id)
          const answer = messages.value[messages.value.length - 1]!
          answer.state = 'pending'
          phase.value = run.answer ? 'streaming' : liveSummary ? 'thinking' : 'waiting'
          void follow(run)
        } else {
          phase.value = 'incomplete'
          error.value = run.errorCode === 'UPSTREAM_BUSY' ? '答疑服务繁忙，稍后可以重试这道题。' : '上次回答未完成，可重试这道题。'
        }
      } else { phase.value = turns.length ? 'complete' : 'idle'; if (run && bookmark() === run.id) bookmark(null) }
    } catch (failure) { if (current(own)) error.value = (failure as Error).message }
    finally { if (current(own)) { active = undefined; busy.value = false } }
  }

  async function retry() {
    if (uncertainId && canRetry.value) {
      const ownGeneration = generation
      if (await restorePending(uncertainId) !== 'missing' || ownGeneration !== generation) return
    }
    if (!historyReady.value) return refreshExecution()
    if (canRetry.value && retryInput.value) return send('', retryInput.value, studentId ? execution.value?.id : undefined)
  }
  function refreshExecution() { if (conversationId.value) return loadConversation(conversationId.value, true) }
  watch(sessionKey, () => { cancelHistoryRequest(); reset(); conversations.value = [] }, { flush: 'sync' })
  onScopeDispose(() => { cancelHistoryRequest(); reset(); disposed.value = true })
  return { busy, draft, messages, history, previews, error, memoryNotice, announcement, phase, elapsedSeconds, available, canSend, canRetry, historyProblem, status,
    reset, leavePage, restorePending, reconnect, forgetPending: () => bookmark(null), stop, send, retry, selectImages, previewFailed, removeImage, conversationId, execution, conversations, clearingHistory, clearHistory, refreshHistory, loadConversation, refreshExecution, deleteConversation, canDeleteConversation, historyAction, historyError }
}
