<template>
  <div class="worksheet-archive">
    <section v-if="selected" class="ip-panel sheet-detail" aria-label="上传照片">
      <header>
        <button type="button" class="back" @click="back">← 返回上传记录</button>
        <span>{{ label(selected) }} · {{ selected.pageCount }} 张</span>
      </header>
      <ExamGallery :key="selected.id" :path="base + '/' + selected.id" :count="selected.pageCount" :fetcher="fetcher" />
      <footer v-if="selected.resultTotal != null">
        <span>识别 {{ selected.resultTotal }} 题 · 判错 {{ selected.resultIncorrect }} 题<span v-if="selected.resultUncertain"> · 待核实 {{ selected.resultUncertain }} 题</span></span>
        <button v-if="selected.analysisJob" type="button" @click="emit('review', selected.analysisJob)">查看识别结果</button>
      </footer>
    </section>
    <template v-else>
      <ul v-if="rows.length" class="sheets ip-panel">
        <li v-for="row in rows" :key="row.id">
          <button type="button" class="sheet-row" @click="open(row, $event)">
            <ExamCover :path="base + '/' + row.id" :fetcher="fetcher" />
            <span><strong>{{ label(row) }}</strong>
              <small>{{ row.pageCount }} 张照片<span v-if="row.resultIncorrect != null"> · 判错 {{ row.resultIncorrect }} 题</span></small>
            </span>
            <span class="chevron" aria-hidden="true">›</span>
          </button>
        </li>
      </ul>
      <p v-else-if="!error" class="compact-empty">{{ loading ? '正在读取上传记录…' : '暂无上传记录。' }}</p>
      <button v-if="more && !error" type="button" class="more" :disabled="loading" @click="load(page + 1)">查看更多</button>
    </template>
    <p v-if="error" role="alert" class="ip-alert">{{ error }} <button @click="load(1)">重新加载</button></p>
  </div>
</template>

<script setup lang="ts">
import { nextTick, onBeforeUnmount, ref, watch } from 'vue'
import ExamCover from '@shared/components/data/ExamCover.vue'
import ExamGallery from '@shared/components/data/ExamGallery.vue'
import type { EmendaFetcher } from '@shared/types/emenda'

interface Sheet {
  id: string
  createdAt: string
  pageCount: number
  resultTotal: number | null
  resultIncorrect: number | null
  resultUncertain: number | null
  analysisJob: string | null
}
const props = defineProps<{ studentId: string; fetcher: EmendaFetcher; revision: number }>()
const emit = defineEmits<{ review: [id: string] }>()
const base = '/api/students/' + encodeURIComponent(props.studentId) + '/worksheets'
const rows = ref<Sheet[]>([])
const selected = ref<Sheet | null>(null)
const loading = ref(false)
const more = ref(false)
const page = ref(1)
const error = ref('')
const dates = new Intl.DateTimeFormat('zh-CN', { year: 'numeric', month: 'long', day: 'numeric', hour: '2-digit', minute: '2-digit' })
const label = (sheet: Sheet) => dates.format(new Date(sheet.createdAt))
let request: AbortController | undefined
let scroller: Element | null = null
let offset = 0
function open(row: Sheet, event: MouseEvent) {
  scroller = (event.currentTarget as HTMLElement).closest('.portal-view')
  offset = scroller?.scrollTop ?? 0
  selected.value = row
  void nextTick(() => scroller?.querySelector('.sheet-detail')?.scrollIntoView({ block: 'start' }))
}
async function back() {
  selected.value = null
  await nextTick()
  if (scroller) scroller.scrollTop = offset
}
async function load(target: number) {
  request?.abort()
  request = new AbortController()
  const { signal } = request
  error.value = ''
  loading.value = true
  try {
    const response = await props.fetcher(base + '?page=' + target, { signal })
    if (response.status === 403 && !signal.aborted) { rows.value = []; selected.value = null }
    if (!response.ok) throw new Error()
    const result = await response.json()
    if (!result.success || !Array.isArray(result.data?.items)) throw new Error()
    if (signal.aborted) return
    const merged = new Map((target === 1 ? [] : rows.value).map(row => [row.id, row]))
    for (const row of result.data.items as Sheet[]) merged.set(row.id, row)
    rows.value = Array.from(merged.values())
    more.value = result.data.hasMore
    page.value = target
    if (selected.value) selected.value = merged.get(selected.value.id) ?? null
  } catch {
    if (!signal.aborted) error.value = '暂时无法读取上传记录。'
  } finally {
    if (!signal.aborted) loading.value = false
  }
}
watch(() => props.revision, () => void load(1), { immediate: true })
onBeforeUnmount(() => request?.abort())
</script>

<style scoped>
button { border: 0; background: transparent; padding: 0; font: inherit; cursor: pointer; }
button:focus-visible { outline: 2px solid var(--color-brand); outline-offset: 2px; }
button:disabled { cursor: default; opacity: .6; }
.sheets { padding: 0 16px; margin: 0; list-style: none; }
.sheets li + li { border-top: 1px solid var(--line); }
.sheet-row, header, footer { display: flex; align-items: center; gap: 14px; }
.sheet-row { text-align: left; color: var(--ink); padding: 12px 0; width: 100%; }
.sheet-row:hover { background: color-mix(in srgb, var(--color-brand) 5%, transparent); }
.sheet-row strong { font-size: 15px; font-weight: 600; }
.sheet-row small { display: block; margin-top: 5px; color: var(--ink-muted); }
.chevron { color: var(--ink-muted); margin-left: auto; font-size: 24px; }
.sheet-detail { padding: 14px; scroll-margin-top: 16px; }
header, footer { justify-content: space-between; flex-wrap: wrap; font-size: 14px; color: var(--ink-muted); }
header { margin-bottom: 12px; }
footer { margin-top: 12px; }
.back, .more, footer button, .ip-alert button { color: var(--color-brand); min-height: 44px; padding: 8px 0; font-weight: 600; }
.more { display: block; margin: 6px auto; }
</style>
