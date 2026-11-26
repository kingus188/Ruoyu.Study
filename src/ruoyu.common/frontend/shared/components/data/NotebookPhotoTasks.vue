<template>
  <section class="imports" aria-label="导入任务列表">
    <header class="list-head">
      <h3>导入任务</h3>
      <label class="upload">
        <span aria-hidden="true">＋</span> 添加照片
        <input type="file" accept="image/jpeg,image/png" aria-label="拍照导入单词表" @change="pick" />
      </label>
    </header>
    <p v-if="notice" role="status">{{ notice }}</p>
    <p v-if="error" role="alert">{{ error }} <button type="button" @click="read">重试</button></p>
    <p v-if="!items && !error" role="status">正在读取任务…</p>
    <p v-if="items?.length === 0" class="empty">当前没有待处理的任务。添加一张单词表照片即可开始。</p>
    <ul v-if="items?.length">
      <li v-for="row in items" :key="row.id">
        <button class="task" type="button" @click="$emit('select', row.id)">
          <span class="file-icon" aria-hidden="true"><svg viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.6"><rect x="3" y="4" width="18" height="16" rx="3"/><circle cx="9" cy="10" r="1.5"/><path d="m4 17 5-5 4 4 3-3 4 4"/></svg></span>
          <span class="info"><strong>{{ row.fileName }}</strong><small>{{ formatTime(row.startedAt) }} · {{ detail(row) }}</small></span>
          <span class="state">{{ label(row) }}</span>
          <span class="arrow" aria-hidden="true">›</span>
        </button>
      </li>
    </ul>
  </section>
</template>

<script setup lang="ts">
import { onMounted, onUnmounted, ref } from 'vue'
interface Row {
  id: string; fileName: string; startedAt: string; state: string; addedTotal: number
  failed: number; total: number; processed: number; remaining: number; needsAttention: boolean
}
const props = defineProps<{ url: string; notice?: string; fetcher: (url: string, options?: RequestInit) => Promise<Response> }>()
const emit = defineEmits<{ select: [id: string]; upload: [file: File] }>()
const items = ref<Row[] | null>(null)
const error = ref('')
const now = ref(Date.now())
const time = new Intl.DateTimeFormat('zh-CN', { month: 'numeric', day: 'numeric', hour: '2-digit', minute: '2-digit' })
const formatTime = (date: string) => time.format(new Date(date))
function label(row: Row) {
  if (row.state === 'recognizing') return '识别中'
  if (row.state === 'adding') return '加入中'
  if (row.state === 'failed') return '识别失败'
  if (row.failed || row.needsAttention) return '待处理'
  return '待确认'
}
function detail(row: Row) {
  if (row.state === 'recognizing') return `已等待 ${Math.max(0, Math.floor((now.value - Date.parse(row.startedAt)) / 1000))} 秒`
  if (row.state === 'adding') return `已处理 ${row.processed}/${row.total} 条`
  if (row.state === 'ready' && row.failed) return `${row.failed} 条需重试`
  if (row.remaining) return `${row.remaining} 个候选词条`
  return row.state === 'failed' ? '查看失败原因' : '查看任务详情'
}
function pick(event: Event) {
  const input = event.target as HTMLInputElement
  const file = input.files?.[0]
  input.value = ''
  if (file) emit('upload', file)
}
const controller = new AbortController()
let timer: ReturnType<typeof setTimeout> | undefined
async function read() {
  clearTimeout(timer)
  error.value = ''
  try {
    const response = await props.fetcher(props.url, { signal: controller.signal, cache: 'no-store' })
    const body = await response.json()
    if (!response.ok || !body.success || !Array.isArray(body.data?.items)) throw new Error(body.message || '读取导入任务失败')
    if (controller.signal.aborted) return
    items.value = body.data.items
    now.value = Date.now()
    timer = setTimeout(read, 2500)
  } catch (failure) {
    if (!controller.signal.aborted) error.value = failure instanceof Error ? failure.message : '读取导入任务失败'
  }
}
onMounted(read)
onUnmounted(() => { controller.abort(); clearTimeout(timer) })
</script>

<style scoped>
.imports { display:grid; gap:16px; }
.list-head,.task { display:flex; align-items:center; gap:12px; }
.list-head { justify-content:space-between; }
h3,h4,ul,p { margin:0; }
h3 { font:600 18px/1.4 var(--font-display); }
ul { margin:0; list-style:none; padding:0; }
li + li { border-top:1px solid var(--color-border-subtle); }
.task { width:100%; padding:12px 0; border:0; background:transparent; text-align:left; color:inherit; cursor:pointer; }
.file-icon { display:grid; place-items:center; width:36px; height:40px; flex:none; border-radius:8px; background:var(--color-surface-subtle); color:var(--color-brand); }
.file-icon svg { width:21px; }
.info { flex:1; min-width:0; }
.info strong,.info small { display:block; }
.info strong { font-size:15px; overflow-wrap:anywhere; }
.info small,.empty { margin-top:3px; color:var(--color-text-secondary); font-size:13px; }
.state { flex:none; border-radius:20px; padding:4px 8px; font-size:12px; background:var(--color-surface-subtle); }
.state { color:var(--color-brand); }
.arrow { font-size:20px; color:var(--color-text-tertiary); }
.upload { position:relative; display:flex; align-items:center; gap:5px; border-radius:8px; min-height:40px; padding:0 14px; color:white; background:var(--color-brand); font-size:14px; font-weight:600; cursor:pointer; }
.upload:focus-within { outline:2px solid var(--color-brand); outline-offset:2px; }
.upload input { position:absolute; inset:0; opacity:0; width:100%; height:100%; cursor:pointer; }
@media(max-width:480px) { .task { gap:8px; } }
</style>
