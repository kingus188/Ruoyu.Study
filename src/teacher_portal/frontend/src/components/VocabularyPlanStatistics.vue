<template>
  <div class="plan-statistics" aria-label="计划进度与打卡统计">
    <p v-if="loading" role="status">统计加载中…</p>
    <p v-if="error" role="alert">{{ error }}<span v-if="stats"> · 未刷新，保留上次数据</span> <button type="button" :disabled="loading" @click.stop="$emit('retry')">重试统计</button></p>
    <p v-if="stats?.missing">计划不存在</p>
    <template v-else-if="stats">
      <p>{{ statusLabel(stats.status) }} · 已学 {{ stats.learnedWords }} / {{ stats.totalWords }} 词 · 学习进度 {{ percentage(stats.learningProgress) }}</p>
      <p>打卡 {{ stats.checkInDays }} / {{ stats.elapsedDays }} 天 · 打卡率 {{ percentage(stats.checkInRate) }}</p>
      <p>已在其他计划中学过 {{ stats.previouslyLearnedWords }} 个</p>
    </template>
  </div>
</template>
<script setup lang="ts">
import type { VocabularyPlanStats } from '@/types/vocabularyPlanStats'
defineProps<{ stats?: VocabularyPlanStats | null; error?: string; loading?: boolean }>()
defineEmits<{ retry: [] }>()
const statusLabel = (status: string) => ({ Active: '进行中', Completed: '已完成', Ended: '已结束' }[status] || status)
const percentage = (value: number) => `${Number((value * 100).toFixed(1))}%`
</script>
<style scoped>
.plan-statistics { margin-top: 8px; font-size: 12px; color: var(--color-text-secondary); overflow-wrap: anywhere; }
p { margin: 5px 0; line-height: 1.6; }
[role=alert] { color: var(--color-accent-orange); }
button { border: 1px solid var(--color-border); border-radius: var(--radius-sm); padding: 3px 7px; background: var(--color-surface); color: var(--color-text-secondary); cursor: pointer; }
</style>
