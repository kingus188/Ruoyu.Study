<template>
  <div class="analysis" :data-outcome="outcome">
    <dl v-if="studentAnswer || referenceAnswer" class="answers" :class="{ stacked: longAnswer }">
      <div v-if="studentAnswer" class="attempt"><dt>{{ answerLabel }}</dt><dd>{{ studentAnswer }}</dd></div>
      <div v-if="referenceAnswer" class="reference"><dt>参考答案</dt><dd>{{ referenceAnswer }}</dd></div>
    </dl>
    <section v-if="evidence" class="finding ip-note" :data-tone="outcome === 'correct' ? 'green' : outcome === 'unknown' ? 'yellow' : 'red'"><h4>判定依据</h4><p>{{ evidence }}</p></section>
    <section v-if="explanation" class="solution ip-note" data-tone="green"><h4>解题过程</h4><p>{{ explanation }}</p></section>
  </div>
</template>

<script setup lang="ts">
import { computed } from 'vue'

const props = defineProps<{ studentAnswer?: string | null; referenceAnswer?: string | null; answerLabel?: string; outcome?: string; evidence?: string | null; explanation?: string | null }>()
const longAnswer = computed(() => [props.studentAnswer, props.referenceAnswer].some(answer => answer && (answer.length > 32 || answer.includes('\n'))))
</script>

<style scoped>
.analysis { display: grid; gap: 14px; min-width: 0; overflow-wrap: anywhere; }
.answers { margin: 0; display: grid; grid-template-columns: repeat(auto-fit, minmax(min(100%, 132px), 1fr)); gap: 8px; }
.answers.stacked { grid-template-columns: 1fr; }
.answers > div { min-width: 0; padding: 12px 16px; border-radius: var(--radius-md); }
.attempt { background: var(--color-accent-orange-bg); color: color-mix(in srgb, var(--color-accent-orange) 55%, var(--ink)); }
.reference { background: var(--color-accent-green-bg); color: color-mix(in srgb, var(--color-accent-green) 80%, var(--ink)); }
dt, h4 { font: 600 .8125rem/1.5 var(--font-sans); }
dd, p { margin: 5px 0 0; white-space: pre-wrap; line-height: 1.65; }
dd { font-size: 1.0625rem; font-weight: 600; }
p { font-size: .9375rem; line-height: 1.75; color: var(--ink); }
.finding h4, .solution h4 { color: color-mix(in srgb, var(--note-tone) 85%, var(--ink)); }

@media (max-width: 359px) { .answers { grid-template-columns: 1fr; } }
</style>
