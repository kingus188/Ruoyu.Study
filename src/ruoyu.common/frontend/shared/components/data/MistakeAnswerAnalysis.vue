<template>
  <div class="analysis">
    <dl v-if="studentAnswer || referenceAnswer" class="answers">
      <div v-if="studentAnswer" class="attempt"><dt>原作答</dt><dd>{{ studentAnswer }}</dd></div>
      <div v-if="referenceAnswer" class="reference"><dt>参考答案</dt><dd>{{ referenceAnswer }}</dd></div>
    </dl>
    <section v-if="evidence" class="finding"><h4>错在哪里</h4><p>{{ evidence }}</p></section>
    <section v-if="explanation" class="solution"><h4>解题过程</h4><p>{{ explanation }}</p></section>
  </div>
</template>

<script setup lang="ts">
defineProps<{ studentAnswer?: string | null; referenceAnswer?: string | null; evidence?: string | null; explanation?: string | null }>()
</script>

<style scoped>
.analysis { display: grid; gap: 16px; min-width: 0; overflow-wrap: anywhere; }
.answers { display: grid; grid-template-columns: repeat(auto-fit, minmax(min(100%, 132px), 1fr)); gap: 8px; }
.answers > div { min-width: 0; padding: 12px 14px; border-radius: 10px; }
.attempt { background: #f6efe8; color: #674e40; }
.reference { background: #e8f1e9; color: #29543e; }
dt, h4 { font: 600 .8125rem/1.5 var(--font-sans); }
dd, p { margin: 5px 0 0; white-space: pre-wrap; line-height: 1.65; }
dd { font-size: 1rem; font-weight: 400; }
p { font-size: .9375rem; line-height: 1.75; color: var(--ink); }
.finding, .solution { padding-inline-start: 13px; border-inline-start: 3px solid #b66348; }
.solution { border-color: #70937c; }
.finding h4 { color: #92452f; }
.solution h4 { color: #375f49; }
@media (min-width: 768px) { .finding p, .solution p { text-wrap: balance; } }
@media (max-width: 359px) { .answers { grid-template-columns: 1fr; } }
</style>
