<template>
  <div class="homework-context-tags" aria-label="作业信息">
    <span v-if="studentName?.trim()" class="context-tag student-tag" :aria-label="`学生：${studentName}`">
      <svg viewBox="0 0 24 24" aria-hidden="true"><circle cx="12" cy="8" r="3"/><path d="M5 21v-2a7 7 0 0 1 14 0v2"/></svg>
      {{ studentName }}
    </span>
    <span v-if="subjectName" class="context-tag subject-tag" :class="getSubjectClass(subjectName)">{{ subjectName }}</span>
    <template v-if="homework.homeworkType === 'Normal'">
      <span v-if="statusLabel" class="context-tag status-tag" :class="`status-${homework.status}`">{{ statusLabel }}</span>
      <span class="context-tag grading-tag" :aria-label="`批阅方式：${gradingLabel}`">{{ gradingLabel }}</span>
    </template>
    <span v-else-if="homework.homeworkType === 'PeriodicCheckIn'" class="context-tag type-tag">打卡任务</span>
  </div>
</template>

<script setup lang="ts">
import { computed } from 'vue'
import { getSubjectClass } from '@shared/utils/record'
import type { HomeworkListItem } from '@/composables/useHomework'

const props = defineProps<{
  homework: HomeworkListItem
  studentName?: string | null
  subjectName?: string
}>()
const statusLabel = computed(() => ({ 1: '待学生提交', 2: '待批阅', 3: '已批阅' } as Record<number, string>)[props.homework.status ?? 0] ?? '')
const gradingLabel = computed(() => {
  if (props.homework.gradingType === 'Percentage') return '正确率'
  if (props.homework.gradingType === 'CommentOnly') return '不计分'
  if (props.homework.maxScore != null && !Number.isFinite(props.homework.maxScore)) return '分数制'
  return `${props.homework.maxScore ?? 100} 分制`
})
</script>

<style scoped>
.homework-context-tags { display: flex; align-items: center; flex-wrap: wrap; gap: 6px; min-width: 0; }
.context-tag { display: inline-flex; align-items: center; gap: 5px; min-width: 0; max-width: 100%; min-height: 24px; box-sizing: border-box; padding: 2px 8px; border: 1px solid var(--color-border); border-radius: 6px; background: var(--color-surface-subtle); color: var(--color-text-secondary); font-size: 11px; font-weight: 500; line-height: 1.5; overflow-wrap: anywhere; }
.student-tag { background: var(--color-surface); color: var(--color-text-primary); }
.student-tag svg { flex: none; width: 13px; height: 13px; fill: none; stroke: currentColor; stroke-width: 1.7; stroke-linecap: round; stroke-linejoin: round; }
.subject-tag.math, .subject-tag.geography { background: var(--color-accent-blue-bg); color: var(--color-accent-blue); border-color: var(--color-accent-blue-border); }
.subject-tag.english, .subject-tag.biology { background: var(--color-accent-green-bg); color: var(--color-accent-green); border-color: var(--color-accent-green-border); }
.subject-tag.chinese { background: var(--color-accent-yellow-bg); color: var(--color-accent-yellow); border-color: var(--color-accent-yellow-border); }
.subject-tag.physics { background: var(--color-accent-orange-bg); color: var(--color-accent-orange); border-color: var(--color-accent-orange-border); }
.subject-tag.history { background: var(--color-accent-red-bg); color: var(--color-accent-red); border-color: var(--color-accent-red-border); }
.status-1 { background: var(--color-accent-yellow-bg); color: var(--color-accent-yellow); border-color: var(--color-accent-yellow-border); }
.status-2 { background: var(--color-accent-blue-bg); color: var(--color-accent-blue); border-color: var(--color-accent-blue-border); }
.status-3 { background: var(--color-accent-green-bg); color: var(--color-accent-green); border-color: var(--color-accent-green-border); }
</style>
