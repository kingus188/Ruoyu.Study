<template>
  <section class="learning-status" aria-label="学习情况">
    <div class="status-tabs" role="tablist" aria-label="学习情况分类">
      <button
        v-for="tab in tabs"
        :id="`status-tab-${tab.id}`"
        :key="tab.id"
        type="button"
        role="tab"
        class="status-tab"
        :class="[`status-tab--${tab.id}`, { active: current === tab.id }]"
        :aria-selected="current === tab.id"
        :aria-controls="`status-panel-${tab.id}`"
        @click="select(tab.id)"
      >
        <b>{{ tab.count ?? '—' }}</b>
        <span>{{ tab.label }}</span>
      </button>
    </div>
    <!-- Each list is created on first visit and kept, so switching back keeps its search and loaded pages. -->
    <div v-for="id in visited" v-show="current === id" :id="`status-panel-${id}`" :key="id" role="tabpanel" :aria-labelledby="`status-tab-${id}`">
      <VocabularyErrorProne v-if="id === 'errorProne'" :student-id="studentId" @total="value => (errorProneTotal = value)" />
      <VocabularyWordList v-else :student-id="studentId" :view="id" @counts="value => (counts = value)" />
    </div>
  </section>
</template>

<script setup lang="ts">
import { computed, ref } from 'vue'
import VocabularyWordList from './VocabularyWordList.vue'
import VocabularyErrorProne from './VocabularyErrorProne.vue'
import type { LearningStatusView, VocabularyWordCounts } from '@/types/vocabularyWords'

const props = defineProps<{
  studentId: string
  initialView?: LearningStatusView
  /** Roster numbers shown until the lists report their own. */
  initialCounts?: { mastered?: number | null; due?: number | null; errorProne?: number | null }
}>()

const current = ref<LearningStatusView>(props.initialView ?? 'mastered')
const visited = ref<LearningStatusView[]>([current.value])
const counts = ref<VocabularyWordCounts | null>(null)
const errorProneTotal = ref<number | null>(null)
const tabs = computed(() => [
  { id: 'mastered' as const, label: '已掌握', count: counts.value?.mastered ?? props.initialCounts?.mastered ?? null },
  { id: 'due' as const, label: '待复习', count: counts.value?.due ?? props.initialCounts?.due ?? null },
  { id: 'errorProne' as const, label: '易错词', count: errorProneTotal.value ?? props.initialCounts?.errorProne ?? null },
])
const select = (id: LearningStatusView) => {
  current.value = id
  if (!visited.value.includes(id)) visited.value = [...visited.value, id]
}
</script>

<style scoped>
.learning-status { display: flex; flex-direction: column; gap: 12px; }
/* Sticks to the drawer's top edge while the list scrolls; -16px covers the drawer body's top padding. */
.status-tabs {
  position: sticky; top: -16px; z-index: 2;
  display: grid; grid-template-columns: repeat(3, minmax(0, 1fr)); gap: 6px;
  margin: -10px 0 2px; padding: 10px 0 8px;
  background: var(--color-surface-elevated);
}
.status-tab {
  display: flex; flex-direction: column; align-items: center; justify-content: center; gap: 1px;
  min-height: 56px; padding: 6px 4px;
  border: 1px solid var(--color-border); border-radius: var(--radius-md);
  background: var(--color-surface-elevated); color: var(--color-text-tertiary);
  font: inherit; cursor: pointer; -webkit-tap-highlight-color: transparent;
  transition: border-color 0.2s var(--ease-out-quart), background 0.2s var(--ease-out-quart);
}
.status-tab b { font-family: var(--font-display); font-size: 20px; font-weight: 600; line-height: 1.15; color: var(--color-text-primary); font-variant-numeric: tabular-nums; }
.status-tab span { font-size: 12px; }
.status-tab:focus-visible { outline: 2px solid var(--color-brand); outline-offset: 2px; }
.status-tab.active { border-color: var(--color-brand); background: var(--color-brand); color: var(--color-surface-elevated); }
.status-tab.active b { color: var(--color-surface-elevated); }
.status-tab--errorProne:not(.active) b { color: var(--seal); }
@media (hover: hover) {
  .status-tab:not(.active):hover { border-color: var(--color-border-hover); background: var(--color-surface); }
}
</style>
