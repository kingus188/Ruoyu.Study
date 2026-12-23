<template>
  <button type="button" class="sheet-row" @click="emit('open', $event.currentTarget as HTMLButtonElement)">
    <ExamCover :path="path" :fetcher="fetcher" />
    <span class="sheet-copy">
      <strong><time :datetime="row.createdAt" :title="label">{{ moment }}</time></strong>
      <small>{{ row.pageCount }} 张照片</small>
    </span>
    <span class="status" :class="row.status">{{ statusLabel[row.status] }}</span>
    <svg class="chevron" width="18" height="18" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true"><path d="m9 18 6-6-6-6"/></svg>
  </button>
</template>

<script setup lang="ts">
import { computed } from 'vue'
import ExamCover from '@shared/components/data/ExamCover.vue'
import type { EmendaFetcher, WorksheetUpload } from '@shared/types/emenda'

const props = defineProps<{ row: WorksheetUpload; path: string; fetcher: EmendaFetcher }>()
const emit = defineEmits<{ open: [button: HTMLButtonElement] }>()
const statusLabel = { saved: '已保存', pending: '待审核', complete: '已完成', available: '查看结果' }
const dates = new Intl.DateTimeFormat('zh-CN', { year: 'numeric', month: 'long', day: 'numeric', hour: '2-digit', minute: '2-digit' })
const times = new Intl.DateTimeFormat('zh-CN', { hour: '2-digit', minute: '2-digit', hourCycle: 'h23' })
const days = new Intl.DateTimeFormat('zh-CN', { month: 'long', day: 'numeric', weekday: 'short' })
const fullDays = new Intl.DateTimeFormat('zh-CN', { year: 'numeric', month: 'long', day: 'numeric' })
const label = computed(() => dates.format(new Date(props.row.createdAt)))
// The list names recent uploads by day ("今天 09:15"); the full time stays in the tooltip and the opened record.
const moment = computed(() => {
  const at = new Date(props.row.createdAt), today = new Date()
  const startOf = (date: Date) => new Date(date.getFullYear(), date.getMonth(), date.getDate()).getTime()
  const ago = Math.round((startOf(today) - startOf(at)) / 86400000)
  const day = ago === 0 ? '今天' : ago === 1 ? '昨天' : at.getFullYear() === today.getFullYear() ? days.format(at) : fullDays.format(at)
  return day + ' ' + times.format(at)
})
</script>

<style scoped>
.sheet-row {
  display: flex;
  align-items: center;
  gap: 14px;
  width: 100%;
  padding: 12px 16px;
  border: 0;
  border-radius: 0;
  background: transparent;
  color: var(--ink);
  font: inherit;
  text-align: left;
  cursor: pointer;
  transition: background 0.18s var(--ease-out-quart);
}
.sheet-row:focus-visible { outline: 2px solid var(--color-brand); outline-offset: -2px; }
.sheet-row:hover { background: color-mix(in srgb, var(--color-brand) 5%, transparent); }
.sheet-row :deep(.cover) { width: 46px; height: 60px; border-radius: 7px; box-shadow: 0 1px 2px rgba(32, 43, 38, 0.08); transition: transform 0.25s var(--ease-out-quart), box-shadow 0.25s var(--ease-out-quart); }
.sheet-row:hover :deep(.cover) { transform: rotate(-2deg) translateY(-1px); box-shadow: 0 8px 16px -10px rgba(32, 43, 38, 0.45); }
.sheet-copy { flex: 1; min-width: 0; }
.sheet-row strong { display: block; font-size: 15px; font-weight: 600; font-variant-numeric: tabular-nums; }
.sheet-row small { display: block; margin-top: 4px; font-size: 12.5px; color: var(--ink-muted); }
/* One quiet tag per state, in the tints of the homework tags; only the state that waits for the learner is red. */
.status { flex: none; display: inline-flex; align-items: center; min-height: 26px; padding: 0 9px; border: 1px solid var(--color-border); border-radius: 7px; background: var(--color-surface-subtle); color: var(--color-text-secondary); font-size: 12px; font-weight: 600; white-space: nowrap; }
.pending { border-color: var(--color-accent-red-border); background: var(--color-accent-red-bg); color: var(--color-accent-red); }
.available { border-color: color-mix(in srgb, var(--color-brand) 24%, transparent); background: color-mix(in srgb, var(--color-brand) 8%, var(--color-surface-elevated)); color: var(--color-brand); }
.complete { border-color: var(--color-accent-green-border); background: var(--color-accent-green-bg); color: var(--color-accent-green); }
.chevron { flex: none; color: var(--color-text-muted); transition: transform 0.2s var(--ease-out-quart), color 0.2s; }
.sheet-row:hover .chevron { color: var(--color-brand); transform: translateX(2px); }
@media (max-width: 420px) {
  .sheet-row { gap: 12px; padding-inline: 14px; }
}
@media (prefers-reduced-motion: reduce) {
  .sheet-row :deep(.cover), .chevron { transition: none; }
}
</style>
