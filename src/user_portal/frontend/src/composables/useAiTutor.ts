import { computed, onScopeDispose, ref, watch, type Ref } from 'vue'

export const tutorExample = {
  title: '长方形的长和宽',
  subject: '七年级数学 · 一元一次方程',
  question: '一个长方形的周长是 34 cm，长比宽多 5 cm。求这个长方形的长和宽。',
}
export const interruptedEnding = '（连接中断了，请再发一次）'
export interface TutorTurn { role: 'user' | 'assistant'; content: string; image?: string }
export interface TutorMessage extends TutorTurn { id: number; state: 'pending' | 'complete' | 'incomplete' }
export interface TutorPreview { url: string; name: string; image: string }
type ApiFetch = (url: string, options?: RequestInit) => Promise<Response>
interface Operation {
  generation: number; owner: string | null; controller: AbortController
  reader?: ReadableStreamDefaultReader<Uint8Array>; file?: FileReader
}
const prefixes = ['data:image/jpeg;base64,', 'data:image/png;base64,', 'data:image/webp;base64,']
const formats = ['image/jpeg', 'image/png', 'image/webp']
const points = (text: string) => { let count = 0; for (const _point of text) count++; return count }

// Validate the complete wire body; never trim, shorten or discard history.
export function serializeTutorRequest(messages: TutorTurn[]): string {
  if (!messages.length || messages.length > 80) throw new Error('对话最多提交 80 条消息，请开始新题。')
  for (const message of messages) {
    const limit = message.role === 'user' ? 2000 : 20000
    if (points(message.content) > limit) throw new Error(message.role === 'user'
      ? '每次提问最多 2,000 个字符，请缩短后再发送。'
      : '这条完整回复超过后续对话的 20,000 字符限制，已保留显示，请开始新题。')
    if (message.image !== undefined && (!prefixes.some(prefix => message.image!.startsWith(prefix)) || points(message.image) > 6000000))
      throw new Error('图片须为 JPEG、PNG 或 WebP，编码后最多 6,000,000 个字符，请选择较小的图片。')
  }
  const body = JSON.stringify({ messages: messages.map(({ role, content, image }) => ({ role, content, ...(image === undefined ? {} : { image }) })) })
  if (new TextEncoder().encode(body).byteLength > 8388608) throw new Error('完整对话和图片超过 8 MiB，请开始新题或选择较小的图片。')
  return body
}

function responseError(status: number) {
  if (status === 401) return '登录已过期，请重新登录。'
  if (status === 413) return '完整对话或图片超过服务大小限制，请开始新题或选择较小的图片。'
  if (status === 503) return 'AI 辅导暂未启用或不可用，请稍后重试。'
  if (status === 400 || status === 415) return '题目或图片未通过服务校验，请检查后重试。'
  if (status === 504) return 'AI 辅导等待超时，请重试。'
  return 'AI 辅导服务暂时无法回复，请重试。'
}
const plainUtf8 = (response: Response) => /^text\/plain(?:\s*;\s*charset\s*=\s*"?utf-8"?)?\s*$/i.test(response.headers.get('Content-Type') || '') && !response.headers.get('Content-Encoding')

export function useAiTutor(sessionKey: Ref<string | null>, apiFetch: ApiFetch) {
  const busy = ref(false), draft = ref(''), messages = ref<TutorMessage[]>([]), history = ref<TutorTurn[]>([])
  const preview = ref<TutorPreview | null>(null), error = ref(''), announcement = ref('')
  const phase = ref<'idle' | 'image' | 'waiting' | 'streaming' | 'complete' | 'incomplete'>('idle')
  const disposed = ref(false), retryInput = ref<TutorTurn | null>(null)
  let active: Operation | undefined, generation = 0, messageId = 0
  const available = computed(() => !disposed.value && !!sessionKey.value)
  const historyProblem = computed(() => {
    if (!history.value.length) return ''
    try { serializeTutorRequest([...history.value, { role: 'user', content: '' }]); return '' } catch (failure) { return (failure as Error).message }
  })
  const canSend = computed(() => available.value && !busy.value && !historyProblem.value && (!!draft.value.trim() || !!preview.value))
  const canRetry = computed(() => available.value && !busy.value && !historyProblem.value && !!retryInput.value)
  const status = computed(() => phase.value === 'image' ? '正在准备图片…' : phase.value === 'waiting' ? '正在等待 AI 回复…'
    : phase.value === 'streaming' ? '正在接收详细解答…' : phase.value === 'incomplete' ? '本次回复未完成 · 可明确重试'
      : historyProblem.value || (phase.value === 'complete' ? '回复已接收 · 可以继续追问' : '发来题目或图片，直接查看详细解答'))
  const current = (operation: Operation) => active === operation && operation.generation === generation && operation.owner === sessionKey.value && available.value && !operation.controller.signal.aborted
  function releasePreview() {
    if (preview.value) URL.revokeObjectURL(preview.value.url)
    preview.value = null
  }
  function cancel(operation: Operation | undefined) {
    if (!operation) return
    operation.controller.abort()
    if (operation.file?.readyState === 1) operation.file.abort()
    void operation.reader?.cancel().catch(() => {})
  }
  function stop() {
    const operation = active
    if (!operation) return
    active = undefined; generation++; busy.value = false
    for (const message of messages.value) if (message.state === 'pending') message.state = 'incomplete'
    phase.value = 'incomplete'; error.value = '已停止生成，未完成内容不会加入后续对话。'; announcement.value = '已停止生成。'
    cancel(operation)
  }
  function reset() {
    const operation = active
    active = undefined; generation++; busy.value = false
    draft.value = ''; messages.value = []; history.value = []; error.value = ''; announcement.value = ''; phase.value = 'idle'; retryInput.value = null
    releasePreview(); cancel(operation)
  }
  function operation(): Operation {
    const value = { generation, owner: sessionKey.value, controller: new AbortController() }
    active = value; busy.value = true; error.value = ''; announcement.value = ''
    return value
  }
  async function selectImage(file: File | undefined) {
    if (!available.value || busy.value || !file) return
    if (!formats.includes(file.type) || Math.ceil(file.size / 3) * 4 + `data:${file.type};base64,`.length > 6000000) {
      error.value = '请选择 JPEG、PNG 或 WebP 图片，编码后最多 6,000,000 个字符（约 4.5 MB）。'; return
    }
    const own = operation(); phase.value = 'image'
    try {
      const image = await new Promise<string>((resolve, reject) => {
        const reader = new FileReader(); own.file = reader
        reader.onload = () => typeof reader.result === 'string' ? resolve(reader.result) : reject(new Error())
        reader.onerror = () => reject(new Error()); reader.onabort = () => reject(new Error())
        reader.readAsDataURL(file)
      })
      if (!current(own)) return
      serializeTutorRequest([...history.value, { role: 'user', content: draft.value, image }])
      const url = URL.createObjectURL(file)
      releasePreview(); preview.value = { url, name: file.name, image }; phase.value = 'idle'
    } catch (failure) {
      if (current(own)) { error.value = (failure as Error).message || '图片暂时无法读取，请重新选择。'; phase.value = 'idle' }
    } finally {
      if (own.file) own.file.onload = own.file.onerror = own.file.onabort = null
      if (current(own)) { active = undefined; busy.value = false }
    }
  }
  function previewFailed(url: string) {
    if (preview.value?.url !== url) return
    releasePreview(); error.value = '图片暂时无法预览，请重新选择。'
  }
  function removeImage() {
    if (!available.value || busy.value) return
    releasePreview(); error.value = ''
  }
  async function send(text = draft.value, supplied?: TutorTurn) {
    if (!available.value || busy.value) return
    const input: TutorTurn = supplied ?? { role: 'user', content: text, ...(preview.value ? { image: preview.value.image } : {}) }
    if (!input.content.trim() && !input.image) return
    let body: string
    try { body = serializeTutorRequest([...history.value, input]) } catch (failure) { error.value = (failure as Error).message; return }
    const own = operation(); phase.value = 'waiting'; retryInput.value = { ...input }
    const user: TutorMessage = { ...input, id: ++messageId, state: 'pending' }
    const answer: TutorMessage = { role: 'assistant', content: '', id: ++messageId, state: 'pending' }
    messages.value.push(user, answer)
    // Use the reactive entry for subsequent streamed writes.
    const displayed = messages.value[messages.value.length - 1]!
    draft.value = ''; releasePreview()
    try {
      const response = await apiFetch('/api/ai-tutor/tutoring/chat', { method: 'POST', headers: { 'Content-Type': 'application/json', Accept: 'text/plain' }, body, signal: own.controller.signal })
      if (!current(own)) { void response.body?.cancel().catch(() => {}); return }
      if (response.status !== 200) { void response.body?.cancel().catch(() => {}); throw new Error(responseError(response.status)) }
      if (!plainUtf8(response) || !response.body) { void response.body?.cancel().catch(() => {}); throw new Error('AI 辅导返回了无法读取的回复，请重试。') }
      own.reader = response.body.getReader()
      const decoder = new TextDecoder('utf-8', { fatal: true })
      while (true) {
        const part = await own.reader.read()
        if (!current(own)) return
        if (part.done) { displayed.content += decoder.decode(); break }
        displayed.content += decoder.decode(part.value, { stream: true })
        if (displayed.content) phase.value = 'streaming'
      }
      if (!current(own)) return
      if (!displayed.content.trim()) throw new Error('AI 未返回解答，请明确重试。')
      if (displayed.content.trimEnd().endsWith(interruptedEnding)) throw new Error('连接中断，本次内容未完成；可明确重试，未完成内容不会加入后续对话。')
      history.value.push({ ...input }, { role: 'assistant', content: displayed.content })
      messages.value[messages.value.length - 2]!.state = 'complete'; displayed.state = 'complete'
      phase.value = 'complete'; retryInput.value = null; announcement.value = 'AI 回复已接收，可以阅读详细解答或继续追问。'
    } catch (failure) {
      if (current(own)) {
        displayed.state = 'incomplete'; messages.value[messages.value.length - 2]!.state = 'incomplete'; phase.value = 'incomplete'
        error.value = failure instanceof TypeError ? '网络或回复编码异常，本次内容未完成，请重试。' : (failure as Error).message || '本次回复未完成，请重试。'
        announcement.value = error.value
      }
    } finally {
      try { await own.reader?.cancel() } catch { /* The read may already have failed. */ }
      own.reader?.releaseLock()
      if (current(own)) { active = undefined; busy.value = false }
    }
  }
  function retry() { if (canRetry.value && retryInput.value) return send('', { ...retryInput.value }) }
  function example() { if (available.value && !busy.value) { reset(); return send(tutorExample.question) } }
  watch(sessionKey, reset, { flush: 'sync' })
  onScopeDispose(() => { reset(); disposed.value = true })
  return { busy, draft, messages, history, preview, error, announcement, phase, available, canSend, canRetry, historyProblem, status,
    reset, stop, send, retry, example, selectImage, previewFailed, removeImage }
}
