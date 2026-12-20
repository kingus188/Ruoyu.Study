<template>
  <button v-if="enabled" class="ask" type="button" @click="open">学习问答 <span aria-hidden="true">↗</span></button>
  <dialog ref="dialog" aria-label="学习问答" @close="reset">
    <header>
      <strong>{{ name }} · 学习问答</strong>
      <a v-if="launch" :href="launch" target="_blank" rel="noopener noreferrer">打开 Chat</a>
      <select v-if="subjects" class="ip-select" v-model="subject" aria-label="任教学科" @change="changeSubject">
        <option v-for="id in allowedSubjects" :key="id" :value="id">{{ labels?.[id] }}</option>
      </select>
      <button class="close" type="button" aria-label="关闭问答" @click="dialog?.close()">×</button>
    </header>
    <div class="toolbar">
      <button type="button" @click="reset">新对话</button>
      <input v-model="keyword" placeholder="搜索记录" aria-label="搜索记录" @keyup.enter="history" />
      <button type="button" :disabled="busy" @click="history">历史</button>
    </div>
    <section ref="feed" aria-live="polite">
      <template v-if="listing">
        <p v-if="!records.length && !busy">暂无对话</p>
        <button v-for="item in records" :key="item.conversationId" class="record" type="button"
          @click="detail(item.conversationId)">{{ item.title || '未命名对话' }}</button>
        <button v-if="records.length && records.length % 30 === 0" type="button" @click="more">加载更多</button>
      </template>
      <template v-else>
        <p v-if="!messages.length && !busy">可以输入问题，或附上题目图片和 PDF。</p>
        <article v-for="(m, index) in messages" :key="index" :class="{ mine: m.role === 'user' }">
          {{ m.content || '正在思考…' }}
          <button v-for="(file, n) in m.fileIds" :key="file" type="button" @click="download(file)">附件 {{ n + 1 }}</button>
        </article>
      </template>
    </section>
    <p v-if="error" class="error" role="alert">{{ error }}
      <button v-if="conversation && !busy" type="button" @click="resume">恢复对话</button>
    </p>
    <form @submit.prevent="send">
      <textarea v-model="question" maxlength="8000" placeholder="输入问题" aria-label="输入问题" :disabled="busy" />
      <footer>
        <label>添加附件<input type="file" accept="image/jpeg,image/png,application/pdf" :disabled="busy" @change="pick" /></label>
        <button v-if="file" type="button" @click="file = null">{{ file.name }} ×</button>
        <button v-if="busy" class="primary" type="button" @click="stop">停止</button>
        <button v-else class="primary" type="submit" :disabled="!question.trim()">发送</button>
      </footer>
    </form>
  </dialog>
</template>

<script setup lang="ts">
import { nextTick, onBeforeUnmount, onMounted, ref, watch } from 'vue'

interface Message { role: string; content: string; fileIds?: string[] }
interface Conversation { conversationId: string; title?: string; messages?: Message[] }
const props = defineProps<{
  launch?: string
  activeSubject?: number | null
  studentId: string
  name?: string
  subjects?: number[]
  labels?: Record<number, string>
  fetcher: (url: string, options?: RequestInit) => Promise<Response>
}>()
const emit = defineEmits<{ subject: [number] }>()
const root = '/api/agent-questions/'
const enabled = ref(false)
const dialog = ref<HTMLDialogElement>()
const feed = ref<HTMLElement>()
const allowedSubjects = ref(props.subjects || [])
const subject = ref(props.subjects?.[0])
const question = ref('')
const file = ref<File | null>(null)
const conversation = ref('')
const records = ref<Conversation[]>([])
const messages = ref<Message[]>([])
const listing = ref(false)
const keyword = ref('')
const error = ref('')
const busy = ref(false)
let operation = new AbortController()
let running = ''
const url = (path: string) => root + path + (path.includes('?') ? '&' : '?') +
  new URLSearchParams({ studentId: props.studentId, ...(subject.value ? { subject: String(subject.value) } : {}) })
const valid = (id: string) => typeof id === 'string' && /^[\w-]{1,128}$/.test(id)
async function refreshAccess() {
  try {
    const { signal } = operation
    const response = await props.fetcher(root + 'enabled', { cache: 'no-store', signal })
    const data = response.ok ? await response.json() : {}
    signal.throwIfAborted()
    if (props.subjects) {
      allowedSubjects.value = props.subjects.filter(id => data.subjects?.includes(id))
      subject.value = allowedSubjects.value.find(id => id === props.activeSubject) ?? allowedSubjects.value[0]
    }
    enabled.value = data.enabled === true && (!props.subjects || !!subject.value)
    if (!enabled.value) dialog.value?.close()
  } catch { enabled.value = false }
}
onMounted(refreshAccess)
onBeforeUnmount(stop)
function open() {
  if (subject.value != null && props.activeSubject !== subject.value) emit('subject', subject.value)
  dialog.value?.showModal()
}
function stop() {
  operation.abort()
  if (running) void props.fetcher(running, { method: 'POST' }).catch(() => undefined)
  running = ''
  busy.value = false
}
function reset() {
  stop()
  question.value = keyword.value = conversation.value = error.value = ''
  file.value = null
  listing.value = false
  messages.value = []
  records.value = []
}
function changeSubject() {
  reset()
  if (subject.value != null) emit('subject', subject.value)
}
watch(() => props.activeSubject, id => {
  if (id != null && id !== subject.value && allowedSubjects.value.includes(id)) {
    reset()
    subject.value = id
  }
})
async function run(task: (signal: AbortSignal) => Promise<void>) {
  stop()
  operation = new AbortController()
  const { signal } = operation
  busy.value = true
  error.value = ''
  try { await task(signal) }
  catch (e) {
    if (signal.aborted) return
    if (e instanceof Error && e.message === 'forbidden') {
      reset()
      operation = new AbortController()
      void refreshAccess()
      error.value = '访问权限已变化，请重新选择学生或学科。'
    } else error.value = '操作未完成，请稍后重试。'
  } finally { if (!signal.aborted) { busy.value = false; running = '' } }
}
async function request(path: string, signal: AbortSignal, options: RequestInit = {}) {
  const response = await props.fetcher(url(path), { ...options, signal, cache: 'no-store' })
  signal.throwIfAborted()
  if (!response.ok) throw new Error([401, 403].includes(response.status) ? 'forbidden' : 'failed')
  return response
}
function history() {
  const search = keyword.value
  reset()
  keyword.value = search
  listing.value = true
  void more()
}
function more() {
  return run(async signal => {
    const path = keyword.value.trim() ? 'conversations/search?keyword=' + encodeURIComponent(keyword.value.trim()) + '&' : 'conversations?'
    const data: Conversation[] = await (await request(path + 'skip=' + records.value.length, signal)).json()
    signal.throwIfAborted()
    records.value.push(...data.filter(item => valid(item.conversationId)))
  })
}
function detail(id: string) {
  reset()
  return run(async signal => {
    const data: Conversation = await (await request('conversations/' + id, signal)).json()
    signal.throwIfAborted()
    conversation.value = id
    messages.value = data.messages || []
    scroll()
  })
}
function pick(event: Event) {
  const input = event.target as HTMLInputElement
  file.value = input.files?.[0] ?? null
  input.value = ''
  if (file.value && file.value.size > 10485760) { error.value = '附件不能超过 10 MB'; file.value = null }
}
function download(id: string) {
  if (busy.value || !valid(id) || !valid(conversation.value)) return
  void run(async signal => {
    const blob = await (await request('files/' + id + '/download?conversationId=' + encodeURIComponent(conversation.value), signal)).blob()
    signal.throwIfAborted()
    const a = document.createElement('a')
    a.href = URL.createObjectURL(blob)
    a.download = '附件'
    a.click()
    setTimeout(() => URL.revokeObjectURL(a.href), 1000)
  })
}
function scroll() { void nextTick(() => { if (feed.value) feed.value.scrollTop = feed.value.scrollHeight }) }
function send() {
  if (!question.value.trim() || busy.value) return
  void run(async signal => {
    const fileIds: string[] = []
    if (file.value) {
      const form = new FormData()
      form.append('file', file.value)
      const result = await (await request('files', signal, { method: 'POST', body: form })).json()
      signal.throwIfAborted()
      if (!valid(result.fileId)) throw new Error('file')
      fileIds.push(result.fileId)
    }
    const message = question.value.trim()
    listing.value = false
    messages.value.push({ role: 'user', content: message, fileIds })
    file.value = null
    question.value = ''
    const response = await request('chat/stream', signal, {
      method: 'POST', body: JSON.stringify({ message, fileIds, conversationId: conversation.value || undefined }),
    })
    await stream(response, signal)
  })
}
function resume() {
  void run(async signal => {
    const response = await request('conversations/' + conversation.value + '/stream', signal)
    if (response.status === 204) { void detail(conversation.value); return }
    if (messages.value[messages.value.length - 1]?.role === 'assistant') messages.value.pop()
    await stream(response, signal)
  })
}
async function stream(response: Response, signal: AbortSignal) {
  const reader = response.body?.pipeThrough(new TextDecoderStream()).getReader()
  if (!reader) throw new Error('stream')
  messages.value.push({ role: 'assistant', content: '' })
  const reply = messages.value[messages.value.length - 1]!
  let buffer = ''
  while (true) {
    const part = await reader.read()
    signal.throwIfAborted()
    if (part.done) throw new Error('interrupted')
    buffer += part.value
    const events = buffer.split('\n\n')
    buffer = events.pop() || ''
    for (const event of events) {
      const [kind, line] = event.split('\n')
      if (!line?.startsWith('data: ')) continue
      const data = JSON.parse(line.slice(6))
      if (kind === 'event: conversation' && valid(data.conversationId)) {
        conversation.value = data.conversationId
        running = url('conversations/' + data.conversationId + '/cancel')
      }
      if (kind === 'event: content') { reply.content += data.content || ''; scroll() }
      if (kind === 'event: error' || data.status === 'failed') throw new Error('failed')
      if (kind === 'event: done') return
    }
  }
}
</script>

<style scoped>
.ask, dialog { color: #203f3c; font: inherit }
.ask { display: block; margin: 0 0 .6rem auto; border: 1px solid #a7cfc2; background: #edf8f2; padding: .55rem 1rem; border-radius: 2rem; cursor: pointer }
dialog { width: min(94vw, 43rem); height: min(86dvh, 46rem); padding: 0; border: none; border-radius: 1.2rem; background: #fafbf8; margin: auto }
dialog[open] { display: flex; flex-direction: column }
dialog::backdrop { background: #102b2a66 }
header, footer, .toolbar { display: flex; gap: .5rem; align-items: center; padding: .8rem 1rem }
header, form { background: white }
header { border-bottom: 1px solid #e6eee8 }
dialog button, label, select, .toolbar input { font: inherit; background: white; color: inherit; border: 1px solid #d5e0da; border-radius: .65rem; padding: .45rem .75rem; cursor: pointer; max-width: 100%; text-overflow: ellipsis; overflow: hidden; white-space: nowrap }
button:disabled { opacity: .52 }
dialog .primary, .close { margin-left: auto; flex-shrink: 0 }
dialog .primary { color: white; background: #216753 }
.toolbar input { min-width: 0; flex: 1 }
section { flex: 1; overflow: auto; padding: 1rem; min-height: 0 }
article, .record { display: block; margin-bottom: .9rem; line-height: 1.7; background: white; padding: .8rem 1rem; width: fit-content; max-width: 90%; border-radius: .95rem; white-space: pre-wrap; overflow-wrap: anywhere }
.mine { background: #dff1e9; margin-left: auto }
textarea { width: 100%; padding: 1rem; box-sizing: border-box; resize: vertical; border: 0; font: inherit; background: white; color: inherit }
label input { position: absolute; width: 1px; height: 1px; opacity: 0 }
.error { color: #933b27; padding-inline: 1rem }
</style>
