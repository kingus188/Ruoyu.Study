<template>
  <article class="recap" aria-label="错题复盘">
    <header>
      <div class="meta">
        <p class="state">
          {{ record.automaticCollection ? '答疑自动收录 · 待确认' : '已确认' }}
          <span v-if="record.worksheetOutcome === 'correct'"> · 主动收录 · 作答正确</span>
          <span v-else-if="record.worksheetOutcome === 'unknown'"> · 原判待核实</span>
        </p>
        <slot name="metadata" />
      </div>
      <h3 v-if="record.questionText">{{ record.questionText }}</h3>
    </header>
    <MistakeAnswerAnalysis :answer-label="reviewer ? '学生作答' : '我的作答'" :student-answer="record.studentAnswer"
      :reference-answer="record.referenceAnswer" :outcome="record.worksheetOutcome" :evidence="record.evidence" :explanation="record.explanation" />
    <section v-if="record.rootCause || record.description" class="cause"><h4>核对后的错因</h4><p>{{ record.rootCause || record.description }}</p></section>
    <section v-if="record.conversationReview?.analysis"><h4>答疑分析</h4><p>{{ record.conversationReview.analysis }}</p></section>
    <p v-if="points.length" class="points"><b>知识点</b> {{ points.join(' · ') }}</p>
    <details v-if="record.conversationReview?.attempts.length">
      <summary>作答记录（{{ record.conversationReview.attempts.length }}）</summary>
      <ol><li v-for="(attempt, i) in record.conversationReview.attempts" :key="i">
        <strong>{{ attempt.retracted ? '已撤回错题判定' : attempt.outcome === 'incorrect' ? '判错' : attempt.outcome === 'correct' ? '答对' : '待核实' }}</strong>
        <p>{{ attempt.answer }}</p><p v-if="attempt.evidence">{{ attempt.evidence }}</p>
      </li></ol>
    </details>
  </article>
</template>

<script setup lang="ts">
import { computed } from 'vue'
import MistakeAnswerAnalysis from './MistakeAnswerAnalysis.vue'
import type { MistakeReviewContent } from '../../types/mistakeReview'

const props = defineProps<{ record: MistakeReviewContent; reviewer?: boolean }>()
const points = computed(() => props.record.knowledgePoints?.length ? props.record.knowledgePoints : props.record.knowledgePoint ? [props.record.knowledgePoint] : [])
</script>

<style scoped>
.recap { display: grid; gap: 16px; min-width: 0; margin-bottom: 16px; overflow-wrap: anywhere; }
.recap > .analysis:empty { display: none; }
.meta { display: flex; align-items: baseline; flex-wrap: wrap; gap: 4px 12px; color: var(--ink-muted); font-size: .8125rem; }
.state, h4, .points b { font: 600 .8125rem/1.5 var(--font-sans); color: var(--color-brand); }
h3 { margin: 5px 0 0; font: 600 clamp(1.1rem, 2vw, 1.35rem)/1.5 var(--font-display); white-space: pre-wrap; }
section p, li p { white-space: pre-wrap; line-height: 1.7; }
.cause { padding: 10px 14px; border-radius: 8px; background: var(--color-surface-subtle); }
h4 { margin: 0 0 3px; }
p { margin: 0; }
.points { font-size: .875rem; }
.points b { margin-right: 6px; }
summary { cursor: pointer; font-weight: 600; }
ol { padding-left: 1.5rem; }
li { margin-top: 8px; }
</style>
