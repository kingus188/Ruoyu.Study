<template>
  <div class="homework-context-tags" aria-label="作业信息">
    <span v-if="studentName?.trim()" class="ip-tag student-tag" :aria-label="`学生：${studentName}`">
      <svg viewBox="0 0 24 24" aria-hidden="true"><circle cx="12" cy="8" r="3"/><path d="M5 21v-2a7 7 0 0 1 14 0v2"/></svg>
      {{ studentName }}
    </span>
    <span v-if="subjectName" class="ip-subject subject-tag" :data-subject="getSubjectClass(subjectName)">{{ subjectName }}</span>
    <template v-if="homework.homeworkType === 'Normal'">
      <span v-if="statusLabel" class="ip-tag status-tag" :data-tone="['', 'yellow', 'blue', 'green'][homework.status ?? 0]">{{ statusLabel }}</span>
      <span class="ip-tag grading-tag" :aria-label="`批阅方式：${gradingLabel}`">{{ gradingLabel }}</span>
    </template>
    <span v-else-if="homework.homeworkType === 'PeriodicCheckIn'" class="ip-tag type-tag" data-tone="brand">打卡任务</span>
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
/* A long name wraps inside its tag instead of pushing the header wider than a phone. */
.student-tag.student-tag.student-tag { flex: 0 1 auto; min-width: 0; max-width: 100%; height: auto; min-height: 20px; overflow-wrap: anywhere; white-space: normal; background: var(--color-surface); color: var(--color-text-primary); }
.student-tag svg { flex: none; width: 13px; height: 13px; fill: none; stroke: currentColor; stroke-width: 1.7; stroke-linecap: round; stroke-linejoin: round; }
</style>
