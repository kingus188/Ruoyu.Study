<template>
  <div class="worksheet-archive">
    <section v-if="selected" class="ip-panel sheet-detail" aria-label="上传照片">
      <header>
        <button type="button" class="back" @click="back">← 返回上传记录</button>
        <span>{{ label(selected) }} · {{ selected.pageCount }} 张</span>
        <button v-if="selected.reviewJob" type="button" class="status pending"
          @click="emit('review', selected.reviewJob)">{{ statusLabel[selected.status] }}</button>
        <span v-else-if="selected.status === 'complete'" class="status complete">已完成</span>
      </header>
      <ExamGallery :key="selected.id" :path="base + '/' + selected.id" :count="selected.pageCount" :fetcher="fetcher" />
    </section>
    <template v-else>
      <ul v-if="rows.length" class="sheets ip-panel">
        <li v-for="row in rows" :key="row.id">
          <button type="button" class="sheet-row" @click="open(row, $event)">
            <ExamCover :path="base + '/' + row.id" :fetcher="fetcher" />
            <span class="sheet-copy">
              <strong><time :datetime="row.createdAt" :title="label(row)">{{ moment(row) }}</time></strong>
              <small>{{ row.pageCount }} 张照片</small>
            </span>
            <span v-if="row.status !== 'saved'" class="status" :class="row.status">{{ statusLabel[row.status] }}</span>
            <svg class="chevron" width="18" height="18" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true"><path d="m9 18 6-6-6-6"/></svg>
          </button>
        </li>
      </ul>
      <p v-else-if="!error" class="compact-empty">{{ loading ? '正在读取上传记录…' : '暂无上传记录。' }}</p>
      <button v-if="more && !error" type="button" class="more" :disabled="loading" @click="load(page + 1)">查看更多</button>
    </template>
    <p v-if="error" role="alert" class="ip-alert">{{ error }} <button @click="load(page)">重新加载</button></p>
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
const statusLabel = { saved: '', pending: '待审核', complete: '已完成', available: '查看结果' }
type UploadRow = Sheet & { status: keyof typeof statusLabel; reviewJob: string | null }
const rows = ref<UploadRow[]>([])
const selected = ref<UploadRow | null>(null)
const loading = ref(false)
const more = ref(false)
const page = ref(1)
const error = ref('')
const dates = new Intl.DateTimeFormat('zh-CN', { year: 'numeric', month: 'long', day: 'numeric', hour: '2-digit', minute: '2-digit' })
const label = (sheet: Sheet) => dates.format(new Date(sheet.createdAt))
const times = new Intl.DateTimeFormat('zh-CN', { hour: '2-digit', minute: '2-digit', hourCycle: 'h23' })
const days = new Intl.DateTimeFormat('zh-CN', { month: 'long', day: 'numeric', weekday: 'short' })
const fullDays = new Intl.DateTimeFormat('zh-CN', { year: 'numeric', month: 'long', day: 'numeric' })
// The list names recent uploads by day ("今天 09:15"); the full time stays in the tooltip and the opened record.
function moment(sheet: Sheet) {
  const at = new Date(sheet.createdAt), today = new Date()
  const startOf = (date: Date) => new Date(date.getFullYear(), date.getMonth(), date.getDate()).getTime()
  const ago = Math.round((startOf(today) - startOf(at)) / 86400000)
  const day = ago === 0 ? '今天' : ago === 1 ? '昨天' : at.getFullYear() === today.getFullYear() ? days.format(at) : fullDays.format(at)
  return day + ' ' + times.format(at)
}
let request: AbortController | undefined
let scroller: Element | null = null
let offset = 0
function open(row: UploadRow, event: MouseEvent) {
  if (row.reviewJob) {
    emit('review', row.reviewJob)
    return
  }
  scroller = (event.currentTarget as HTMLElement).closest('.portal-view')
  offset = scroller?.scrollTop ?? 0
  selected.value = row
  void nextTick(() => scroller?.querySelector('.sheet-detail')?.scrollIntoView({ block: 'start' }))
}
function uploadRow(sheet: Sheet): UploadRow {
  if (sheet.resultTotal == null) return { ...sheet, status: 'saved', reviewJob: null }
  if (!sheet.analysisJob) return { ...sheet, status: 'complete', reviewJob: null }
  return { ...sheet, status: sheet.resultIncorrect || sheet.resultUncertain ? 'pending' : 'available', reviewJob: sheet.analysisJob }
}
// A correct answer collected by request is absent from both worksheet outcome counts.
async function checkCollection(row: UploadRow, signal: AbortSignal) {
  if (!row.reviewJob || row.status !== 'available') return
  try {
    const url = '/api/emenda/extractions/' + encodeURIComponent(row.reviewJob) + '?studentId=' + encodeURIComponent(props.studentId)
    const response = await props.fetcher(url, { signal })
    if (!response.ok) return
    const result = await response.json()
    const count = result.data?.summary?.collected
    if (signal.aborted || !result.success || !Number.isInteger(count) || count < 0) return
    row.status = count > 0 ? 'pending' : 'complete'
    if (count === 0) row.reviewJob = null
  } catch { /* The result can still be opened directly. */ }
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
    const append = target > page.value
    const merged = new Map((append ? rows.value : []).map(row => [row.id, row]))
    // Returning from review must keep the reviewed row even when it was on a later page.
    for (let number = append ? target : 1; number <= target; number++) {
      const response = await props.fetcher(base + '?page=' + number, { signal })
      if (response.status === 403 && !signal.aborted) { rows.value = []; selected.value = null }
      if (!response.ok) throw new Error()
      const result = await response.json()
      if (!result.success || !Array.isArray(result.data?.items)) throw new Error()
      if (signal.aborted) return
      for (const row of result.data.items as Sheet[]) merged.set(row.id, uploadRow(row))
      if (!result.data.hasMore || number === target) {
        more.value = result.data.hasMore
        page.value = number
        break
      }
    }
    rows.value = Array.from(merged.values())
    if (selected.value) selected.value = merged.get(selected.value.id) ?? null
    void checkCollections(rows.value, signal)
  } catch {
    if (!signal.aborted) error.value = '暂时无法读取上传记录。'
  } finally {
    if (!signal.aborted) loading.value = false
  }
}
async function checkCollections(uploads: UploadRow[], signal: AbortSignal) {
  for (const row of uploads) {
    if (signal.aborted) return
    if (row.status === 'available') await checkCollection(row, signal)
  }
}
watch(() => props.revision, () => void load(page.value), { immediate: true })
onBeforeUnmount(() => request?.abort())
</script>

<style scoped>
button { border: 0; background: transparent; padding: 0; font: inherit; cursor: pointer; }
button:focus-visible { outline: 2px solid var(--color-brand); outline-offset: 2px; }
button:disabled { cursor: default; opacity: .6; }
.sheets { padding: 4px 8px; margin: 0; list-style: none; }
.sheets li + li { border-top: 1px solid var(--color-border-subtle); }
.sheet-row, header { display: flex; align-items: center; gap: 14px; }
.sheet-row {
  text-align: left;
  color: var(--ink);
  padding: 12px 10px;
  width: 100%;
  border-radius: var(--radius-md);
  transition: background 0.18s var(--ease-out-quart);
}
.sheet-row:hover { background: color-mix(in srgb, var(--color-brand) 5%, transparent); }
.sheet-row :deep(.cover) { width: 46px; height: 60px; border-radius: 7px; box-shadow: 0 1px 2px rgba(32, 43, 38, 0.08); transition: transform 0.25s var(--ease-out-quart), box-shadow 0.25s var(--ease-out-quart); }
.sheet-row:hover :deep(.cover) { transform: rotate(-2deg) translateY(-1px); box-shadow: 0 8px 16px -10px rgba(32, 43, 38, 0.45); }
.sheet-copy { flex: 1; min-width: 0; }
.sheet-row strong { display: block; font-size: 15px; font-weight: 600; font-variant-numeric: tabular-nums; }
.sheet-row small { display: block; margin-top: 4px; font-size: 12.5px; color: var(--ink-muted); }
.status { flex: none; font-size: 14px; font-weight: 600; padding: 5px 10px; border-radius: 8px; }
.pending { color: white; background: var(--seal); }
.available { color: var(--color-brand); }
.complete { color: var(--color-accent-green); background: var(--color-accent-green-bg); }
.chevron { flex: none; color: var(--color-text-muted); transition: transform 0.2s var(--ease-out-quart), color 0.2s; }
.sheet-row:hover .chevron { color: var(--color-brand); transform: translateX(2px); }
@media (max-width: 420px) {
  .sheet-row { gap: 12px; padding-inline: 6px; }
}
.sheet-detail { padding: 14px; scroll-margin-top: 16px; }
header { justify-content: space-between; flex-wrap: wrap; font-size: 14px; color: var(--ink-muted); margin-bottom: 12px; }
.back, .more, .ip-alert button { color: var(--color-brand); min-height: 44px; padding: 8px 0; font-weight: 600; }
.more { display: block; margin: 6px auto; }
</style>
