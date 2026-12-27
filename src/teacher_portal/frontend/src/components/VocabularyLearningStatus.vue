<template>
  <section class="learning-status" aria-label="学习情况">
    <div ref="bar" class="status-tabs" role="tablist" aria-label="学习情况分类" @keydown="navigateVocabularyTabs">
      <button
        v-for="tab in tabs"
        :id="`status-tab-${tab.id}`"
        :key="tab.id"
        type="button"
        role="tab"
        class="status-tab"
        :class="[`status-tab--${tab.id}`, { active: current === tab.id }]"
        :aria-selected="current === tab.id"
        :tabindex="current === tab.id ? 0 : -1"
        :aria-controls="`status-panel-${tab.id}`"
        @keydown.tab="resumeReading"
        @click="select(tab.id)"
      >
        <span>{{ tab.label }}</span>
        <b>{{ tab.count ?? '—' }}</b>
      </button>
    </div>
    <p v-if="accessReset" class="access-note" role="status">其他词表无法访问，已重新请求当前词表</p>
    <!-- Each list is created on first visit and kept, so switching back keeps its search and loaded pages. -->
    <div v-for="{ id } in tabs" v-show="current === id" :id="`status-panel-${id}`" :key="id" role="tabpanel" :aria-labelledby="`status-tab-${id}`">
      <template v-if="visited.includes(id)">
        <VocabularyErrorProne v-if="id === 'errorProne'" :key="revision" :student-id="studentId" @total="value => (counts.errorProne = value)" @denied="invalidate(id)" />
        <VocabularyWordList v-else :revision="revision" :student-id="studentId" :view="id" @counts="recordCounts(id, $event)" @denied="invalidate(id)" @restart="restart(id)" />
      </template>
    </div>
  </section>
</template>

<script setup lang="ts">
import { computed, nextTick, ref } from 'vue'
import { firstVisibleWord, navigateVocabularyTabs } from '@/utils/vocabularyTabs'
import VocabularyWordList from './VocabularyWordList.vue'
import VocabularyErrorProne from './VocabularyErrorProne.vue'
import type { LearningStatusView, VocabularyWordCounts, VocabularyWordView } from '@/types/vocabularyWords'

const props = defineProps<{
  studentId: string
  initialView?: LearningStatusView
  /** Roster numbers shown until the lists report their own. */
  initialCounts?: { mastered?: number | null; due?: number | null; errorProne?: number | null }
}>()

const current = ref<LearningStatusView>(props.initialView ?? 'mastered')
const visited = ref<LearningStatusView[]>([current.value])
const revision = ref(0)
const counts = ref<Partial<Record<LearningStatusView, number | null>>>({ ...props.initialCounts })
function recordCounts(id: VocabularyWordView, value: VocabularyWordCounts) {
  // Keep a visited list's badge consistent with its own (possibly filtered) snapshot.
  const other = id === 'due' ? 'mastered' : 'due'
  counts.value[id] = value[id]
  if (!visited.value.includes(other)) counts.value[other] = value[other]
}
const tabs = computed(() => [
  { id: 'mastered' as const, label: '已掌握', count: counts.value.mastered },
  { id: 'due' as const, label: '待复习', count: counts.value.due },
  { id: 'errorProne' as const, label: '易错词', count: counts.value.errorProne },
])
const bar = ref<HTMLElement>()
const positions = new Map<LearningStatusView, number>()
// From a pinned category, continue where the teacher can see the list. Enter still returns to search.
function resumeReading(event: KeyboardEvent) {
  if (event.shiftKey || event.ctrlKey || event.altKey || event.metaKey || !bar.value) return
  const list = bar.value.parentElement?.querySelector('#status-panel-' + current.value + ' .word-list')
  const search = list?.querySelector('input')
  const body = bar.value.closest('.drawer-body')
  if (!list || !search || !body) return
  const top = bar.value.getBoundingClientRect().bottom
  if (search.getBoundingClientRect().bottom > top) return
  const row = firstVisibleWord(list, body)
  if (!row) return
  event.preventDefault()
  // The drawer's Tab trap must not handle the same key again on the newly focused last row.
  event.stopPropagation()
  row.focus({ preventScroll: true })
  const rect = row.getBoundingClientRect()
  if (rect.top < top || rect.bottom > body.getBoundingClientRect().bottom) row.scrollIntoView({ block: 'start' })
}
const accessReset = ref(false)
function restart(id: LearningStatusView) {
  positions.delete(id)
  if (id === current.value && bar.value?.offsetWidth) {
    bar.value.closest('.drawer-body')?.scrollTo({ top: 0 })
  }
}
function invalidate(source: LearningStatusView) {
  counts.value = {}
  positions.clear()
  visited.value = [current.value]
  // If a hidden request failed, re-authorize the visible list before displaying it again.
  accessReset.value = source !== current.value
  if (accessReset.value) {
    const panel = bar.value?.parentElement?.querySelector('[role="tabpanel"]:focus-within')
    if (panel && !panel.querySelector('.word-search:focus-within')) {
      bar.value?.querySelector<HTMLButtonElement>('[aria-selected="true"]')?.focus({ preventScroll: true })
    }
    restart(current.value)
    revision.value++
  }
}
const select = async (id: LearningStatusView) => {
  accessReset.value = false
  const body = bar.value?.closest('.drawer-body')
  if (body) positions.set(current.value, body.scrollTop)
  const top = id === current.value ? 0 : positions.get(id) ?? 0
  current.value = id
  if (!visited.value.includes(id)) visited.value = [...visited.value, id]
  await nextTick()
  if (body && current.value === id) body.scrollTop = top
}
</script>

<style scoped>
.learning-status { display: flex; flex-direction: column; gap: 12px; }
@media (max-height: 400px) {
  .learning-status { gap: 8px; }
}
.access-note { margin: 0; color: var(--color-text-secondary); font-size: 14px; }
/* Sticks to the drawer's top edge while the list scrolls; -16px covers the drawer body's top padding. */
.status-tabs {
  position: sticky; top: -16px; z-index: 2;
  display: grid; grid-template-columns: repeat(3, minmax(0, 1fr)); gap: 6px;
  margin-top: -10px; padding-top: 10px; border-bottom: 1px solid var(--color-border);
  background: var(--color-surface-elevated);
}
@media (max-height: 400px) {
  .status-tabs { margin-top: -4px; padding-top: 4px; }
}
.status-tab {
  display: flex; align-items: center; justify-content: center; gap: 6px; flex-wrap: wrap;
  min-height: 46px; padding: 6px 0;
  border: 0; background: transparent; color: var(--color-text-secondary);
  font: inherit; font-size: 14px; cursor: pointer; -webkit-tap-highlight-color: transparent;
}
.status-tab b { padding: 2px 7px; border-radius: var(--radius-full); background: var(--color-surface-subtle); font-size: 13px; font-weight: 600; font-variant-numeric: tabular-nums; overflow-wrap: anywhere; }
.status-tab:focus-visible { outline: 2px solid var(--color-brand); outline-offset: -2px; }
.status-tab.active { box-shadow: 0 1px 0 var(--color-brand), inset 0 -2px 0 var(--color-brand); color: var(--color-brand); font-weight: 600; }
.status-tab.active b { background: var(--color-brand); color: var(--color-on-brand); }
@media (max-width: 380px) {
  .status-tab { font-size: 13px; gap: 3px; }
  .status-tab b { font-size: 12px; padding-inline: 4px; }
}
@media (hover: hover) {
  .status-tab:not(.active):hover { background: var(--color-surface); }
}
</style>
