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
  reader?: ReadableStreamDefaultReader<Uint8Array>; file?: FileReader
  waitTimer?: ReturnType<typeof setInterval>
}
const prefixes = ['data:image/jpeg;base64,', 'data:image/png;base64,', 'data:image/webp;base64,']
const formats = ['image/jpeg', 'image/png', 'image/webp']
const points = (text: string) => { let count = 0; for (const _point of text) count++; return count }

// Validate the complete wire body; never trim, shorten or discard history.
export function serializeTutorRequest(messages: TutorTurn[], conversationId?: string, turnSize = 1): string {
  if (!messages.length || messages.length > 80) throw new Error('对话最多提交 80 条消息，请开始新题。')
  for (const message of messages) {
    const limit = message.role === 'user' ? 2000 : 20000
    if (points(message.content) > limit) throw new Error(message.role === 'user'
      ? '每次提问最多 2,000 个字符，请缩短后再发送。'
      : '这条完整回复超过后续对话的 20,000 字符限制，已保留显示，请开始新题。')
    if (message.image !== undefined && (!prefixes.some(prefix => message.image!.startsWith(prefix)) || points(message.image) > 6000000))
      throw new Error('图片须为 JPEG、PNG 或 WebP，编码后最多 6,000,000 个字符，请选择较小的图片。')
  }
  const body = JSON.stringify({ messages: messages.map(({ role, content, image }) => ({ role, content, ...(image === undefined ? {} : { image }) })), reasoning: true, ...(conversationId ? { conversationId } : {}), ...(turnSize > 1 ? { turnSize } : {}) })
  if (new TextEncoder().encode(body).byteLength > 8388608) throw new Error('完整对话和图片超过 8 MiB，请开始新题或选择较小的图片。')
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
const cannotCompress = '当前浏览器无法压缩这张图片，请选择较小的图片。'
const stillTooLarge = '图片压缩后仍然超过 6,000,000 个字符（约 4.5 MB），请选择较小的图片。'
const maxImageEdge = 2560
// One threshold-triggered compression attempt for over-budget files: decode with EXIF
// orientation applied, cap the long edge without upscaling, re-encode as JPEG. Every
// missing capability or failed step degrades to the plain cannot-compress rejection.
async function compressImage(file: File): Promise<Blob> {
  try {
    if (typeof createImageBitmap !== 'function') throw new Error(cannotCompress)
    const bitmap = await createImageBitmap(file, { imageOrientation: 'from-image' })
    try {
      const scale = Math.min(1, maxImageEdge / Math.max(bitmap.width, bitmap.height))
      const canvas = document.createElement('canvas')
      canvas.width = Math.max(1, Math.round(bitmap.width * scale))
      canvas.height = Math.max(1, Math.round(bitmap.height * scale))
      const context = canvas.getContext('2d')
      if (!context) throw new Error(cannotCompress)
      context.drawImage(bitmap, 0, 0, canvas.width, canvas.height)
      const blob = await new Promise<Blob | null>(resolve => canvas.toBlob(resolve, 'image/jpeg', 0.85))
      if (!blob) throw new Error(cannotCompress)
      return blob
    } finally { bitmap.close() }
  } catch { throw new Error(cannotCompress) }
}
const interrupted = '连接中断，本次内容未完成；可明确重试，未完成内容不会加入后续对话。'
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
  const memoryNotice = ref('')
  const questionOperationId = ref<string | null>(null)
  const clearingHistory = ref(false)
  const phase = ref<'idle' | 'image' | 'waiting' | 'thinking' | 'streaming' | 'complete' | 'incomplete'>('idle')
  const elapsedSeconds = ref(0)
  const conversationId = ref<string | null>(null), execution = ref<TutorExecution | null>(null), conversations = ref<TutorConversation[]>([])
  const historyReady = ref(true)
  const disposed = ref(false), retryInput = ref<TutorTurn[] | null>(null)
  let active: Operation | undefined, generation = 0, messageId = 0
  const available = computed(() => !disposed.value && !!sessionKey.value && (!studentId || !!studentId.value))
  const historyProblem = computed(() => {
    if (!history.value.length) return ''
    try { serializeTutorRequest([...history.value, { role: 'user', content: '' }]); return '' } catch (failure) { return (failure as Error).message }
  })
  const canSend = computed(() => available.value && !busy.value && historyReady.value && execution.value?.status !== 'running' && !historyProblem.value && (!!draft.value.trim() || previews.value.length > 0))
  const canRetry = computed(() => available.value && !busy.value && execution.value?.status !== 'running' && !historyProblem.value && !!retryInput.value)
  const status = computed(() => !historyReady.value ? '回答已保存，需先同步历史' : phase.value === 'image' ? '正在准备图片…' : phase.value === 'waiting' ? '正在等待解答…'
    : phase.value === 'thinking' ? '正在接收思路摘要…' : phase.value === 'streaming' ? '正在接收详细解答…' : phase.value === 'incomplete' ? '本次回复未完成 · 可明确重试'
      : historyProblem.value || (phase.value === 'complete' ? '回复已接收 · 可以继续追问' : ''))
  const current = (operation: Operation) => active === operation && operation.generation === generation && operation.owner === sessionKey.value && available.value && !operation.controller.signal.aborted
  const endpoint = (path: string) => `/api/ai-tutor/tutoring/${path}${studentId ? `?studentId=${encodeURIComponent(studentId.value || '')}` : ''}`
  const uuid = (value: unknown): value is string => typeof value === 'string' && /^[0-9a-f]{8}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{12}$/i.test(value)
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
    return { id: item.id, conversationId: item.conversationId, status: item.status!, answer: item.answer, ...(item.input ? { input: readTurn(item.input) } : {}), ...(inputs ? { inputs } : {}) }
  }
  function clearWaitTimer(operation: Operation | undefined) {
    if (operation?.waitTimer === undefined) return
    clearInterval(operation.waitTimer); operation.waitTimer = undefined
  }
  function startWaitTimer(operation: Operation) {
    elapsedSeconds.value = 0
    const startedAt = performance.now()
    operation.waitTimer = setInterval(() => {
      if (current(operation)) elapsedSeconds.value = Math.floor((performance.now() - startedAt) / 1000)
    }, 1000)
  }
  function releasePreview() {
    previews.value.forEach(preview => URL.revokeObjectURL(preview.url))
    previews.value = []
  }
  function cancel(operation: Operation | undefined) {
    if (!operation) return
    clearWaitTimer(operation)
    operation.controller.abort()
    if (operation.file?.readyState === 1) operation.file.abort()
    void operation.reader?.cancel().catch(() => {})
  }
  function stop() {
    const operation = active, running = execution.value
    if (!operation && running?.status !== 'running') return
    active = undefined; generation++; busy.value = false
    for (const message of messages.value) if (message.state === 'pending') message.state = 'incomplete'
    phase.value = 'incomplete'; error.value = '已停止生成，未完成内容不会加入后续对话。'; announcement.value = '已停止生成。'
    cancel(operation)
    if (studentId && running?.status === 'running') {
      const owner = sessionKey.value, ownGeneration = generation
      void apiFetch(endpoint(`executions/${running.id}/stop`), { method: 'POST', headers: { 'Content-Type': 'application/json' }, body: '{}' }).then(async response => {
        if (!response.ok) throw new Error('停止状态尚未确认，请更新执行状态。')
        const result = readExecution(await response.json())
        if (sessionKey.value === owner && ownGeneration === generation && available.value) {
          execution.value = result
          if (result.status === 'completed') { historyReady.value = false; await loadConversation(result.conversationId, true) }
        }
      }).catch(failure => { if (sessionKey.value === owner && ownGeneration === generation && available.value) error.value = (failure as Error).message })
    }
  }
  function reset(preserveInput = false) {
    const operation = active
    active = undefined; generation++; busy.value = false
    if (!preserveInput) draft.value = ''
    messages.value = []; history.value = []; error.value = ''; announcement.value = ''; phase.value = 'idle'; retryInput.value = null; elapsedSeconds.value = 0
    conversationId.value = null; execution.value = null
    memoryNotice.value = ''
    questionOperationId.value = null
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
        const oversized = Math.ceil(file.size / 3) * 4 + `data:${file.type};base64,`.length > 6000000
        const staged = oversized ? await compressImage(file) : file
        if (!current(own)) return
        const image = await new Promise<string>((resolve, reject) => {
          const reader = new FileReader(); own.file = reader
          reader.onload = () => typeof reader.result === 'string' ? resolve(reader.result) : reject(new Error())
          reader.onerror = () => reject(new Error()); reader.onabort = () => reject(new Error())
          reader.readAsDataURL(staged)
        })
        if (!current(own)) return
        if (oversized && points(image) > 6000000) throw new Error(stillTooLarge)
        const candidate = { url: '', name: file.name, image }
        const images = [...previews.value, ...stagedPreviews, candidate]
        serializeTutorRequest([...history.value, ...imageTurns(images, draft.value)], undefined, images.length)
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
  async function send(text = draft.value, supplied?: TutorTurn[], resumeId?: string) {
    if (!available.value || busy.value || !historyReady.value || execution.value?.status === 'running') return
    const inputs = supplied ?? imageTurns(previews.value, text)
    if (!inputs.some(input => input.content.trim() || input.image)) return
    memoryNotice.value = ''
    let body: string
    try {
      body = serializeTutorRequest([...history.value, ...inputs], undefined, inputs.length)
      if (studentId) body = resumeId ? '{}' : serializeTutorRequest(inputs, conversationId.value || undefined, inputs.length)
    } catch (failure) { error.value = (failure as Error).message; return }
    // A new question must never retain the previous answer's recovery target.
    if (studentId && !resumeId) execution.value = null
    if (studentId) messages.value = history.value.map(turn => ({ ...turn, id: ++messageId, state: 'complete' as const }))
    const own = operation(); phase.value = 'waiting'; retryInput.value = inputs.map(input => ({ ...input }))
    startWaitTimer(own)
    const users: TutorMessage[] = inputs.map(input => ({ ...input, id: ++messageId, state: 'pending' }))
    const answer: TutorMessage = { role: 'assistant', content: '', reasoning: '', id: ++messageId, state: 'pending' }
    const firstUser = messages.value.length
    messages.value.push(...users, answer)
    const markUsers = (state: TutorMessage['state']) => { for (let index = firstUser; index < firstUser + users.length; index++) messages.value[index]!.state = state }
    // Use the reactive entry for subsequent streamed writes.
    const displayed = messages.value[messages.value.length - 1]!
    draft.value = ''; releasePreview()
    try {
      const response = await apiFetch(endpoint(resumeId ? `executions/${resumeId}/resume` : 'chat'), { method: 'POST', headers: { 'Content-Type': 'application/json', Accept: studentId ? 'text/event-stream' : 'application/x-ndjson, text/plain' }, body, signal: own.controller.signal })
      if (!current(own)) { void response.body?.cancel().catch(() => {}); return }
      if (studentId) {
        const id = response.headers.get('X-Conversation-Id'), run = response.headers.get('X-Execution-Id')
        if (uuid(id) && uuid(run)) {
          conversationId.value = id; execution.value = { id: run, conversationId: id, status: response.ok ? 'running' : 'failed', answer: '', input: inputs[inputs.length - 1], inputs }
          const collection = response.headers.get('X-Question-Operation'); questionOperationId.value = uuid(collection) ? collection : null
        } else if (response.ok) throw new Error(unreadable)
      }
      if (response.status !== 200) { void response.body?.cancel().catch(() => {}); throw new Error(responseError(response.status)) }
      // A provider without reasoning support ignores the flag and answers in plain text.
      const events = utf8Media(response, 'application/x-ndjson')
      const sse = utf8Media(response, 'text/event-stream')
      if ((studentId ? !sse : !(events || utf8Media(response, 'text/plain'))) || !response.body) { void response.body?.cancel().catch(() => {}); throw new Error(unreadable) }
      own.reader = response.body.getReader()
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
      phase.value = 'complete'; retryInput.value = null; announcement.value = 'AI 回复已接收，可以阅读详细解答或继续追问。'
      if (execution.value) execution.value.status = 'completed'
    } catch (failure) {
      if (current(own)) {
        displayed.state = 'incomplete'; markUsers('incomplete'); phase.value = 'incomplete'
        if (execution.value?.status === 'running') execution.value.status = 'interrupted'
        error.value = failure instanceof TypeError ? '网络或回复编码异常，本次内容未完成，请重试。' : (failure as Error).message || '本次回复未完成，请重试。'
        announcement.value = error.value
      }
    } finally {
      clearWaitTimer(own)
      try { await own.reader?.cancel() } catch { /* The read may already have failed. */ }
      own.reader?.releaseLock()
      if (current(own)) { active = undefined; busy.value = false }
    }
  }
  async function stateRequest(path: string, own: Operation) {
    const response = await apiFetch(endpoint(path), { method: 'GET', headers: { Accept: 'application/json' }, signal: own.controller.signal })
    if (!current(own)) return undefined
    if (!response.ok) throw new Error(responseError(response.status))
    if (!utf8Media(response, 'application/json')) throw new Error(unreadable)
    return response.json()
  }
  async function refreshHistory() {
    if (!studentId || !available.value || busy.value) return
    const own = operation()
    try {
      const rows: unknown = await stateRequest('conversations', own)
      if (!current(own)) return
      if (!Array.isArray(rows) || rows.some(item => !uuid(item?.id) || typeof item.title !== 'string' || typeof item.createdAt !== 'string' || typeof item.updatedAt !== 'string')) throw new Error(unreadable)
      conversations.value = rows.map(({ id, title, createdAt, updatedAt }) => ({ id, title, createdAt, updatedAt }))
    } catch (failure) { if (current(own)) error.value = (failure as Error).message }
    finally { if (current(own)) { active = undefined; busy.value = false } }
  }
  async function clearHistory() {
    if (!studentId || !available.value || busy.value) return false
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
  async function loadConversation(id: string, preserveInput = false) {
    if (!studentId || !available.value || busy.value || !uuid(id)) return
    if (!preserveInput) reset()
    const own = operation()
    try {
      const detail = await stateRequest(`conversations/${id}`, own)
      if (!current(own)) return
      if (!detail || detail.id !== id || !Array.isArray(detail.messages)) throw new Error(unreadable)
      const turns: TutorTurn[] = detail.messages.map(readTurn)
      const run = detail.execution ? readExecution(detail.execution) : null
      if (run && run.conversationId !== id) throw new Error(unreadable)
      conversationId.value = id; history.value = turns
      if (detail.questionOperationId !== undefined && !uuid(detail.questionOperationId)) throw new Error(unreadable)
      questionOperationId.value = detail.questionOperationId ?? null
      historyReady.value = true
      retryInput.value = null
      messages.value = turns.map(turn => ({ ...turn, id: ++messageId, state: 'complete' as const }))
      execution.value = run
      if (run && run.status !== 'completed') {
        const inputs = run.inputs ?? (run.input ? [run.input] : [])
        if (inputs.length) { retryInput.value = inputs; messages.value.push(...inputs.map(input => ({ ...input, id: ++messageId, state: 'incomplete' as const }))) }
        messages.value.push({ role: 'assistant', content: run.answer, id: ++messageId, state: 'incomplete' })
        phase.value = 'incomplete'; error.value = run.status === 'running' ? '这段对话仍在执行，请更新状态或停止生成。' : '上次回答未完成，可明确恢复。'
      } else phase.value = turns.length ? 'complete' : 'idle'
    } catch (failure) { if (current(own)) error.value = (failure as Error).message }
    finally { if (current(own)) { active = undefined; busy.value = false } }
  }
  function syncQuestionMetadata(projected: TutorMessage[]) {
    // Caller has checked operation/student/session and every message against the saved conversation.
    // Commit display and authoritative history together so rebuilding a failed follow-up preserves crops.
    if (busy.value || projected.length !== messages.value.length || history.value.length > projected.length) return
    const synced = history.value.map((turn, index) => {
      const visible = projected[index]!
      if (turn.role !== visible.role || turn.content !== visible.content || turn.image !== visible.image) throw new Error(unreadable)
      return visible.meta === undefined ? turn : { ...turn, meta: visible.meta }
    })
    history.value = synced
    messages.value = projected
  }

  function retry() {
    if (!historyReady.value) return refreshExecution()
    if (canRetry.value && retryInput.value) return send('', retryInput.value, studentId ? execution.value?.id : undefined)
  }
  function refreshExecution() { if (conversationId.value) return loadConversation(conversationId.value, true) }
  watch(sessionKey, () => { reset(); conversations.value = [] }, { flush: 'sync' })
  onScopeDispose(() => { reset(); disposed.value = true })
  return { busy, draft, messages, history, previews, error, memoryNotice, questionOperationId, announcement, phase, elapsedSeconds, available, canSend, canRetry, historyProblem, status,
    reset, stop, send, retry, selectImages, previewFailed, removeImage, conversationId, execution, conversations, clearingHistory, clearHistory, refreshHistory, loadConversation, refreshExecution, syncQuestionMetadata }
}
