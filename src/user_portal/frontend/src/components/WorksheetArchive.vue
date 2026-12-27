<template>
  <div class="worksheet-archive">
    <!-- Only uploads that still need the learner stay on the page; finished ones move to the full history. -->
    <ul v-if="current.length" class="sheets ip-panel">
      <li v-for="row in current" :key="row.id">
        <WorksheetUploadRow :row="row" :path="base + '/' + row.id" :fetcher="fetcher" @open="emit('open', row, $event)" />
      </li>
    </ul>
    <p v-else-if="!rows.length && !error && loading" class="ip-loading" role="status">正在读取上传记录…</p>
    <EmptyState v-else-if="!rows.length && !error" compact icon="upload" title="暂无上传记录" />
    <p v-if="error && !historyOpen" role="alert" class="ip-alert">{{ error }} <button type="button" @click="load(page)">重试</button></p>
    <div v-if="rows.length" class="archive-foot" :class="{ 'is-clear': !current.length }">
      <span v-if="!current.length" class="all-clear" role="status">
        <svg width="16" height="16" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2.4" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true"><path d="M20 6 9 17l-5-5"/></svg>
        目前没有待处理的上传
      </span>
      <button type="button" ref="historyLink" class="history-link" @click="historyOpen = true">
        全部上传记录
        <svg width="14" height="14" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true"><path d="m9 18 6-6-6-6"/></svg>
      </button>
    </div>
    <BaseDrawer :visible="historyOpen" max-width="560px" dialog-label="全部上传记录" @close="historyOpen = false">
      <template #header>
        <div class="dialog-heading-row">
          <h2 class="dialog-title">全部上传记录</h2>
          <CloseButton variant="quiet" aria-label="关闭全部上传记录" @click="historyOpen = false" />
        </div>
      </template>
      <ul class="sheets history">
        <li v-for="row in rows" :key="row.id">
          <WorksheetUploadRow :row="row" :path="base + '/' + row.id" :fetcher="fetcher" @open="openFromHistory(row)" />
        </li>
      </ul>
      <button v-if="more && !error" type="button" class="more" :disabled="loading" @click="load(page + 1)">{{ loading ? '正在读取…' : '查看更多' }}</button>
      <p v-if="error" role="alert" class="ip-alert">{{ error }} <button type="button" @click="load(page)">重试</button></p>
    </BaseDrawer>
  </div>
</template>

<script setup lang="ts">
import EmptyState from '@shared/components/data/EmptyState.vue'
import { computed, onBeforeUnmount, ref, watch } from 'vue'
import { useBackClose } from '@shared/composables/useBackClose'
import BaseDrawer from '@shared/components/data/BaseDrawer.vue'
import CloseButton from '@shared/components/common/CloseButton.vue'
import WorksheetUploadRow from './WorksheetUploadRow.vue'
import type { EmendaFetcher, WorksheetUpload } from '@shared/types/emenda'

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
const emit = defineEmits<{ open: [row: WorksheetUpload, opener?: HTMLElement] }>()
const base = '/api/students/' + encodeURIComponent(props.studentId) + '/worksheets'
type UploadRow = Sheet & WorksheetUpload
const rows = ref<UploadRow[]>([])
const loading = ref(false)
const more = ref(false)
const page = ref(1)
const error = ref('')
const historyOpen = ref(false)
useBackClose(historyOpen, () => { historyOpen.value = false })
const historyLink = ref<HTMLButtonElement>()
// A group saved without a result stays on the page for a few days, so a fresh upload is visibly kept.
const RECENT_SAVE_MS = 3 * 86400000
const current = computed(() => rows.value.filter(row => row.status === 'pending' || row.status === 'available'
  || (row.status === 'saved' && Date.now() - new Date(row.createdAt).getTime() < RECENT_SAVE_MS)))
function openFromHistory(row: UploadRow) {
  historyOpen.value = false
  emit('open', row, historyLink.value)
}
let request: AbortController | undefined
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
      if (response.status === 403 && !signal.aborted) rows.value = []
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
let detail: AbortController | undefined
async function openById(id: string) {
  detail?.abort()
  detail = new AbortController()
  const { signal } = detail
  try {
    const response = await props.fetcher(base + '/' + encodeURIComponent(id), { signal })
    if (!response.ok) throw new Error()
    const result = await response.json()
    if (!result.success || result.data?.id !== id) throw new Error()
    const row = uploadRow(result.data)
    await checkCollection(row, signal)
    if (!signal.aborted) emit('open', row)
  } catch {
    if (!signal.aborted) error.value = '未能打开原上传记录，请稍后重试。'
  }
}
defineExpose({ openById })
watch(() => props.revision, () => void load(page.value), { immediate: true })
onBeforeUnmount(() => { request?.abort(); detail?.abort() })
</script>

<style scoped>
.worksheet-archive { display: grid; gap: 10px; }
button { border: 0; background: transparent; padding: 0; font: inherit; cursor: pointer; }
button:focus-visible { outline: 2px solid var(--color-brand); outline-offset: 2px; }
button:disabled { cursor: default; opacity: .6; }
.sheets { padding: 0; margin: 0; list-style: none; overflow: hidden; }
.sheets li + li { border-top: 1px solid var(--color-border-subtle); }
/* In the drawer the rows run to its edges, so each divider spans the sheet as it does in the page card. */
.sheets.history { margin: -16px calc(-1 * var(--drawer-inset)) 0; }
.sheets.history :deep(.sheet-row) { padding-inline: var(--drawer-inset) calc(var(--drawer-inset) - 5px); }
.archive-foot { display: flex; align-items: center; justify-content: flex-end; gap: 12px; min-height: 44px; }
/* With uploads listed, the way to the full history closes their card as its last row. */
.sheets.ip-panel:has(+ .archive-foot) { padding-bottom: 47px; }
.sheets.ip-panel + .archive-foot { position: relative; align-self: start; min-height: 47px; margin: -58px 1px 0; border-top: 1px solid var(--color-border-subtle); }
.sheets.ip-panel + .archive-foot .history-link { flex: 1; justify-content: space-between; min-height: 46px; padding-inline: 16px 18px; border-radius: 0 0 calc(var(--radius-lg) - 1px) calc(var(--radius-lg) - 1px); }
.archive-foot.is-clear {
  justify-content: space-between;
  padding: 4px 6px 4px 14px;
  border: 1px solid var(--color-accent-green-border);
  border-radius: var(--radius-md);
  background: var(--color-accent-green-bg);
}
.all-clear { display: inline-flex; align-items: center; gap: 8px; font-size: 13.5px; font-weight: 500; color: var(--color-accent-green); }
.history-link { display: inline-flex; align-items: center; gap: 2px; min-height: 40px; padding: 0 8px; border-radius: var(--radius-sm); font-size: 13px; font-weight: 600; color: var(--color-brand); }
.history-link svg { transition: transform 0.2s var(--ease-out-quart); }
.history-link:hover svg { transform: translateX(2px); }
.more { color: var(--color-brand); min-height: 44px; padding: 8px 0; font-weight: 600; }
.more { display: block; margin: 6px auto 0; }
@media (prefers-reduced-motion: reduce) {
  .history-link svg { transition: none; }
}
</style>
