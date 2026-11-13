<template>
  <button
    type="button"
    :class="variant === 'task' ? ['task-button', 'task-button--secondary', 'nudge-task', { done }] : ['nudge-chip', { done }]"
    :aria-label="done ? `今天已催过${request.studentName}，再催一次` : `催${request.studentName}完成`"
    @click.stop="nudge(request)"
    @keydown.enter.stop
    @keydown.space.stop
  >
    <svg v-if="done" viewBox="0 0 24 24" aria-hidden="true"><path d="m5 12 5 5 9-10"/></svg>
    <svg v-else viewBox="0 0 24 24" aria-hidden="true"><path d="M6 8a6 6 0 0 1 12 0c0 7 3 9 3 9H3s3-2 3-9"/><path d="M10.3 21a1.94 1.94 0 0 0 3.4 0"/></svg>
    {{ done ? '今天已催' : '催一下' }}
  </button>
</template>

<script setup lang="ts">
import { computed } from 'vue'
import { useNudge, type NudgeRequest } from '@/composables/useNudge'

const props = withDefaults(defineProps<{
  request: NudgeRequest
  /** `chip` for roster rows and cards, `task` for a drawer's action area. */
  variant?: 'chip' | 'task'
}>(), { variant: 'chip' })

const { nudge, isNudged } = useNudge()
const done = computed(() => isNudged(props.request.key))
</script>

<style scoped>
.nudge-chip { position: relative; display: inline-flex; flex: none; align-items: center; gap: 4px; height: 28px; padding: 0 11px; border: 1px solid var(--color-accent-yellow-border); border-radius: var(--radius-full); background: var(--color-accent-yellow-bg); font: inherit; font-size: 12.5px; font-weight: 600; color: var(--color-accent-yellow); white-space: nowrap; cursor: pointer; }
.nudge-chip:hover { border-color: var(--color-accent-yellow); }
.nudge-chip.done { border-color: var(--color-border); background: var(--color-surface-elevated); color: var(--color-text-tertiary); }
.nudge-chip.done:hover { border-color: var(--color-border-hover); }
.nudge-chip:focus-visible, .nudge-task:focus-visible { outline: 2px solid var(--color-brand); outline-offset: 2px; }
.nudge-chip svg { width: 13px; height: 13px; fill: none; stroke: currentColor; stroke-width: 2; stroke-linecap: round; stroke-linejoin: round; }
.nudge-task.done { color: var(--color-text-tertiary); }
/* Phones: the chip keeps its look but takes a taller touch area. */
@media (pointer: coarse) {
  .nudge-chip::after { content: ''; position: absolute; inset: -8px -3px; }
  .nudge-chip:active { transform: scale(.96); }
}
</style>
