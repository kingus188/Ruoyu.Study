<template>
  <section class="export-panel" aria-label="导出 PDF" @keydown.esc="busy ? cancel() : emit('close')">
    <div class="bar">
      <strong>选择导出内容</strong>
      <button v-if="!busy" type="button" @click="emit('close')">收起</button>
    </div>
    <p v-if="blocked" role="status">请先保存或取消正在编辑的内容。</p>
    <div v-else-if="busy" class="progress">
      <span role="status">{{ progress }}</span>
      <button type="button" @click="cancel">取消导出</button>
    </div>
    <template v-else>
      <div class="choices">
        <button ref="first" type="button" aria-label="标准批注版" @click="start('standard')">
          <strong>标准批注版</strong><span>当前成绩、全部原卷和已保存批注</span>
        </button>
        <button v-if="choices?.published" type="button" aria-label="完整分析版" @click="start('published', choices.published)">
          <strong>完整分析版</strong><span>已发布第 {{ choices.published }} 版报告及发布时的成绩、批注和原卷</span>
        </button>
        <button v-if="choices?.compilation" type="button" aria-label="已有资料汇编" @click="start('compilation')">
          <strong>已有资料汇编</strong><span>含成绩、已确认错题及原卷。未包含{{ choices.omissions.join('、') }}。</span>
        </button>
        <button v-if="teacher && choices?.draft" type="button" aria-label="草稿预览版" @click="start('draft', choices.draft)">
          <strong>草稿预览版</strong><span>仅教师可见 · 未发布草稿第 {{ choices.draft }} 版</span>
        </button>
      </div>
      <p v-if="loading" role="status">正在检查可用报告…</p>
      <p v-else-if="unavailable">暂时无法读取分析报告。仍可导出标准批注版。<button type="button" @click="load">重试</button></p>
      <p v-else-if="!choices?.published && !choices?.compilation">尚无已发布的报告，也没有可汇编的成绩和已确认错题。可先导出标准批注版。</p>
      <p v-if="error" class="ip-alert" role="alert">{{ error }}
        <button v-if="retry" type="button" @click="start(retry.mode, retry.revision)">重试导出</button>
        <button v-else type="button" @click="load">刷新版本</button>
      </p>
      <p v-else-if="progress" role="status">{{ progress }}</p>
    </template>
  </section>
</template>

<script setup lang="ts">
import { onBeforeUnmount, onMounted, ref, watch } from 'vue'
import type { EmendaFetcher } from '../../types/emenda'
import type { Exam } from '../../utils/examArchive'
import { exportExamPdf } from '../../utils/examPdf'
import { reportApi, ReportFailure } from '../../utils/examReport'

const props = defineProps<{ exam: Exam; path: string; fetcher: EmendaFetcher; blocked?: boolean; teacher?: boolean }>()
const emit = defineEmits<{ running: [busy: boolean]; close: [] }>()
const labels = { published: '完整分析版', compilation: '已有资料汇编', draft: '草稿预览版', standard: '标准批注版' }
type Mode = keyof typeof labels
interface Options { published?: number; draft?: number; compilation: boolean; omissions: string[] }
interface Receipt { jobId: string; mode: Mode; revision?: number }
interface Status extends Receipt { state: string; progress: number; total: number; failure?: string; retryable: boolean; length: number; sha256: string }
const first = ref<HTMLButtonElement>()
const choices = ref<Options>()
const busy = ref(false)
const loading = ref(false)
const unavailable = ref(false)
const progress = ref('')
const error = ref('')
const retry = ref<{ mode: Mode; revision?: number }>()
const lifetime = new AbortController()
const request = reportApi(props.fetcher, props.path, () => { choices.value = undefined })
let active: AbortController | undefined
let job = ''
let key = ''
let previous = ''

async function load() {
  if (loading.value || busy.value) return
  error.value = progress.value = ''
  choices.value = retry.value = undefined
  unavailable.value = false
  if (!props.exam.subject) return
  loading.value = true
  try { choices.value = await request<Options>('exports/options', lifetime.signal) }
  catch { unavailable.value = true }
  finally { loading.value = false }
}

function wait(signal: AbortSignal) {
  return new Promise<void>((resolve, reject) => {
    signal.throwIfAborted()
    const timer = window.setTimeout(() => { signal.removeEventListener('abort', abort); resolve() }, 1200)
    function abort() { clearTimeout(timer); reject(signal.reason) }
    signal.addEventListener('abort', abort, { once: true })
  })
}

function discard(id: string) {
  void request('exports/' + id, new AbortController().signal, 'DELETE').catch(() => {
    if (!lifetime.signal.aborted && !busy.value) progress.value = '已停止下载，服务端任务状态请稍后核对。'
  })
}

function cancel() {
  const id = job
  active?.abort()
  progress.value = '已停止下载。'
  if (id) discard(id)
  key = ''
}

async function start(mode: Mode, revision?: number) {
  if (busy.value || props.blocked || (mode === 'draft' && !props.teacher)) return
  busy.value = true
  emit('running', true)
  const signal = (active = new AbortController()).signal
  job = error.value = ''
  retry.value = undefined
  progress.value = '正在准备' + labels[mode] + '…'
  let page = 1
  try {
    if (mode === 'standard') {
      await exportExamPdf({ ...props.exam }, props.path, props.fetcher, signal, i => {
        page = i
        progress.value = '正在导出 ' + i + '/' + props.exam.pageCount + ' 页'
      })
    } else {
      const version = mode + '/' + revision
      if (!key || previous !== version) key = crypto.randomUUID()
      previous = version
      // An accepted request may return its ID just after a cancellation.
      const receipt = await request<Receipt>('exports', new AbortController().signal, 'POST',
        { mode, revision: revision ?? null, requestKey: key })
      if (receipt.mode !== mode || receipt.revision !== revision || !/^[a-f\d-]{36}$/i.test(receipt.jobId)) throw new Error()
      if (signal.aborted) { discard(receipt.jobId); return }
      job = receipt.jobId
      const path = 'exports/' + job
      while (true) {
        const status = await request<Status>(path, signal)
        if (status.jobId !== job || status.mode !== mode || status.revision !== revision) throw new Error()
        if (status.state === 'ready') {
          progress.value = '正在核对文件并下载…'
          await download(path, status, signal)
          key = ''
          break
        }
        if (status.state !== 'queued' && status.state !== 'rendering') {
          key = ''
          if (status.retryable || status.state === 'expired') retry.value = { mode, revision }
          error.value = status.state === 'expired' ? '下载已过期，请重新生成。'
            : status.failure === 'original_unavailable' ? '原卷读取失败，请检查第 ' + (status.progress + 1) + ' 页。'
            : status.failure === 'renderer_unavailable' ? '生成服务暂时不可用，请稍后重试。'
            : '导出未完成，请核对报告版本、原卷和批注后重试。'
          return
        }
        progress.value = status.state === 'queued' ? '正在排队…' : '正在处理原卷 ' + status.progress + '/' + status.total + ' 页'
        await wait(signal)
      }
    }
    progress.value = labels[mode] + '已开始下载。'
  } catch (e) {
    if (signal.aborted) return
    const denied = e instanceof ReportFailure && [401, 403, 404].includes(e.status)
    if (denied || (e instanceof ReportFailure && [409, 410].includes(e.status))) {
      key = ''
      error.value = denied ? '访问权限已变化，请重新打开试卷。' : '试卷资料已变化，请重新选择版本。'
    } else {
      error.value = mode === 'standard' ? '第 ' + page + ' 页导出失败，请检查原图和批注后重新导出。' : '文件未能完整下载，请重试。'
      retry.value = { mode, revision }
    }
  } finally {
    active = undefined
    busy.value = false
    job = ''
    emit('running', false)
  }
}

async function download(path: string, status: Status, signal: AbortSignal) {
  const response = await props.fetcher(props.path + '/' + path + '/file', { signal, cache: 'no-store' })
  if (!response.ok) throw new ReportFailure(response.status, {})
  if (response.headers.get('content-type')?.split(';')[0] !== 'application/pdf') throw new Error()
  const data = await response.arrayBuffer()
  if (data.byteLength !== status.length || new TextDecoder().decode(data.slice(0, 5)) !== '%PDF-') throw new Error()
  const digest = new Uint8Array(await crypto.subtle.digest('SHA-256', data))
  if (Array.from(digest, n => n.toString(16).padStart(2, '0')).join('') !== status.sha256) throw new Error()
  signal.throwIfAborted()
  const link = document.createElement('a')
  link.download = (props.exam.title || '未命名试卷').replace(/[\\/:*?"<>|]/g, '_') + '-' + labels[status.mode] + '.pdf'
  link.href = URL.createObjectURL(new Blob([data], { type: 'application/pdf' }))
  link.click()
  setTimeout(() => URL.revokeObjectURL(link.href), 60_000)
}

watch(() => props.blocked, value => {
  if (value && busy.value) cancel()
  if (!value) void load()
})
onMounted(() => { first.value?.focus(); void load() })
onBeforeUnmount(() => { lifetime.abort(); if (busy.value) cancel() })
</script>

<style scoped>
.export-panel { background: var(--paper-high); color: var(--ink-soft); padding: 14px; margin-bottom: 12px; border-radius: var(--radius-lg); border: 1px solid var(--line); font-size: 14px; }
.bar, .progress { display: flex; align-items: center; justify-content: space-between; gap: 12px; }
button { color: var(--color-brand); cursor: pointer; border: 0; background: none; padding: 0 8px; min-height: 44px; }
.choices { display: grid; gap: 9px; grid-template-columns: repeat(auto-fit, minmax(min(100%, 180px), 1fr)); }
.choices button { padding: 12px 14px; border-radius: 12px; border: 1px solid var(--line); text-align: left; background: var(--paper); line-height: 1.6; }
.choices button:hover, .choices button:focus-visible { border-color: var(--color-brand); }
.choices span { display: block; font-size: 13px; color: var(--ink-muted); margin-top: 3px; }
p { margin: 9px 0 0; line-height: 1.55; }
</style>
