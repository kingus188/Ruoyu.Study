<template>
  <div class="analysis" :data-outcome="outcome">
    <dl v-if="studentAnswer || referenceAnswer" class="answers" :class="{ stacked: longAnswer }">
      <div v-if="studentAnswer" class="attempt"><dt>{{ answerLabel }}</dt><dd>{{ studentAnswer }}</dd></div>
      <div v-if="referenceAnswer" class="reference"><dt>参考答案</dt><dd>{{ referenceAnswer }}</dd></div>
    </dl>
    <section v-if="evidence" class="finding"><h4>判定依据</h4><p>{{ evidence }}</p></section>
    <section v-if="explanation" class="solution"><h4>解题过程</h4><p>{{ explanation }}</p></section>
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
.answers > div { min-width: 0; padding: 12px 14px; border-radius: 10px; }
.attempt { background: #f6efe8; color: #674e40; }
.reference { background: #e8f1e9; color: #29543e; }
dt, h4 { font: 600 .8125rem/1.5 var(--font-sans); }
dd, p { margin: 5px 0 0; white-space: pre-wrap; line-height: 1.65; }
dd { font-size: 1.0625rem; font-weight: 600; }
p { font-size: .9375rem; line-height: 1.75; color: var(--ink); }
.finding, .solution { padding-inline-start: 13px; border-inline-start: 3px solid #b66348; }
.solution { border-color: #70937c; }
.finding h4 { color: #92452f; }
.solution h4 { color: #375f49; }

.analysis[data-outcome="correct"] .finding { border-color: #70937c; }
.analysis[data-outcome="correct"] .finding h4 { color: #375f49; }
.analysis[data-outcome="unknown"] .finding { border-color: #a38545; }
.analysis[data-outcome="unknown"] .finding h4 { color: #725b2c; }

@media (max-width: 359px) { .answers { grid-template-columns: 1fr; } }
</style>
