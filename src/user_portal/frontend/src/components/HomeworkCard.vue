<template>
  <div class="homework-card" :class="`status-${statusKey}`" @click="handleClick">
    <div class="card-icon" :class="`icon-${iconType}`">
      <span class="icon-emoji">{{ iconEmoji }}</span>
    </div>

    <div class="card-info">
      <div class="info-header">
        <span v-if="subjectName" class="subject-pill" :class="getSubjectClass(subjectName)">{{ subjectName }}</span>
        <span class="status-tag" :class="`tag-${statusKey}`">{{ statusLabel }}</span>
      </div>

      <h3 class="card-title">{{ item.title || '未命名作业' }}</h3>

      <div v-if="item.homeworkType === 'VocabularyPlan'" class="vocabulary-progress">
        <template v-if="planStats && !planStats.missing">
          <p>学习进度 {{ vocabularyPercent(planStats.learningProgress) }} · {{ planStats.learnedWords }}/{{ planStats.totalWords }} 词</p>
          <p>打卡 {{ planStats.checkInDays }}/{{ planStats.elapsedDays }} 天 · {{ vocabularyPercent(planStats.checkInRate) }}</p>
          <p>此前计划已学 {{ planStats.previouslyLearnedWords }} 词</p>
        </template>
        <p v-else-if="!item.planId || planStats?.missing">计划不存在</p>
        <p v-else-if="statsLoading">正在读取词汇进度…</p>
        <p v-else>词汇进度暂时不可用</p>
        <p v-if="statsError">进度未刷新，可重试</p>
        <span>进入每日学习 →</span>
      </div>
      <div class="info-footer">
        <span v-if="item.deadline" class="deadline-text">
          <svg width="12" height="12" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round">
            <circle cx="12" cy="12" r="10"/>
            <polyline points="12 6 12 12 16 14"/>
          </svg>
          {{ formatDeadline }}
        </span>
        <span v-if="item.homeworkType === 'PeriodicCheckIn'" class="type-badge">打卡</span>
      </div>
    </div>
  </div>
</template>

<script setup lang="ts">
import { computed } from 'vue'
import { vocabularyPercent, vocabularyPlanStatus, type VocabularyPlanStats } from '../types/vocabularyStats'
import type { HomeworkView } from '@/composables/useHomework'
import { getSubjectClass } from '@/utils/record'

const props = defineProps<{
  item: HomeworkView
  planStats?: VocabularyPlanStats
  statsLoading?: boolean
  statsError?: boolean
}>()

const emit = defineEmits<{
  click: [item: HomeworkView]
}>()

const SUBJECT_NAMES: Record<number, string> = {
  1: '语文', 2: '数学', 3: '英语', 4: '物理', 5: '化学',
  6: '生物', 7: '历史', 8: '地理', 9: '政治',
}

const subjectName = computed(() => SUBJECT_NAMES[props.item.subject] || '')

const statusKey = computed(() => {
  const map: Record<number, string> = { 1: 'pending', 2: 'submitted', 3: 'reviewed' }
  return map[props.item.status] || 'pending'
})

const statusLabel = computed(() => {
  if (props.item.homeworkType === 'VocabularyPlan') return props.planStats && !props.planStats.missing ? vocabularyPlanStatus(props.planStats.status) : '背单词计划'
  const map: Record<number, string> = { 1: '待提交', 2: '已提交', 3: '已批阅' }
  return map[props.item.status] || '待提交'
})

const iconType = computed(() => props.item.homeworkType === 'PeriodicCheckIn' ? 'periodic' : 'normal')
const iconEmoji = computed(() => props.item.homeworkType === 'VocabularyPlan' ? '📖' : props.item.homeworkType === 'PeriodicCheckIn' ? '📅' : '📝')

const formatDeadline = computed(() => {
  if (!props.item.deadline) return ''
  const date = new Date(props.item.deadline)
  return date.toLocaleDateString('zh-CN', { month: 'short', day: 'numeric', hour: '2-digit', minute: '2-digit' })
})

const handleClick = () => {
  emit('click', props.item)
}
</script>

<style scoped>
.vocabulary-progress { font-size: 12px; color: var(--color-text-secondary); line-height: 1.6; }
.vocabulary-progress p { margin: 0; }
.vocabulary-progress span { color: var(--color-brand); }
.homework-card {
  display: flex;
  gap: 14px;
  padding: 14px;
  background: var(--color-surface-elevated);
  border: 1px solid var(--color-border);
  border-radius: var(--radius-lg);
  cursor: pointer;
  transition: all 0.3s var(--ease-out-quart);
  position: relative;
  box-shadow: var(--shadow-rest);
}

.homework-card:hover {
  border-color: var(--color-border-hover);
  transform: translateY(-2px);
  box-shadow: var(--shadow-hover);
}

.homework-card.status-pending {
  border-color: var(--color-accent-orange-border);
  background: var(--color-accent-orange-bg);
}

.homework-card.status-submitted {
  border-color: var(--color-accent-blue-border);
  background: var(--color-accent-blue-bg);
}

.homework-card.status-reviewed {
  border-color: var(--color-accent-green-border);
  background: var(--color-accent-green-bg);
}

.card-icon {
  width: 48px;
  height: 48px;
  border-radius: var(--radius-md);
  flex-shrink: 0;
  display: flex;
  align-items: center;
  justify-content: center;
}

.card-icon.icon-normal {
  background: var(--color-surface-elevated);
  border: 1px solid var(--color-accent-blue-border);
}

.card-icon.icon-periodic {
  background: var(--color-surface-elevated);
  border: 1px solid var(--color-accent-green-border);
}

.icon-emoji {
  font-size: 22px;
  line-height: 1;
}

.card-info {
  flex: 1;
  min-width: 0;
  display: flex;
  flex-direction: column;
  gap: 6px;
}

.info-header {
  display: flex;
  align-items: center;
  gap: 8px;
}

.subject-pill {
  display: inline-flex;
  align-items: center;
  padding: 2px 8px;
  border-radius: var(--radius-sm);
  font-size: 12px;
  font-weight: 500;
}

.subject-pill.math { background: var(--color-accent-blue-bg); color: var(--color-accent-blue); }
.subject-pill.chinese { background: var(--color-accent-red-bg); color: var(--color-accent-red); }
.subject-pill.english { background: var(--color-accent-blue-bg); color: var(--color-accent-blue); }
.subject-pill.physics { background: var(--color-accent-orange-bg); color: var(--color-accent-orange); }
.subject-pill.chemistry { background: var(--color-accent-green-bg); color: var(--color-accent-green); }
.subject-pill.biology { background: var(--color-accent-green-bg); color: var(--color-accent-green); }
.subject-pill.history { background: var(--color-accent-yellow-bg); color: var(--color-accent-yellow); }
.subject-pill.geography { background: var(--color-accent-blue-bg); color: var(--color-accent-blue); }
.subject-pill.politics { background: var(--color-accent-red-bg); color: var(--color-accent-red); }
.subject-pill.default { background: var(--color-surface-subtle); color: var(--color-text-secondary); }

.status-tag {
  display: inline-flex;
  align-items: center;
  padding: 2px 8px;
  border-radius: var(--radius-sm);
  font-size: 12px;
  font-weight: 600;
}

.status-tag.tag-pending { background: var(--color-accent-orange); color: var(--color-surface-elevated); }
.status-tag.tag-submitted { background: var(--color-accent-blue); color: var(--color-surface-elevated); }
.status-tag.tag-reviewed { background: var(--color-accent-green); color: var(--color-surface-elevated); }

.card-title {
  font-size: 15px;
  font-weight: 600;
  color: var(--color-text-primary);
  margin: 0;
  overflow: hidden;
  text-overflow: ellipsis;
  white-space: nowrap;
}

.info-footer {
  display: flex;
  align-items: center;
  gap: 10px;
  font-size: 12px;
  color: var(--color-text-muted);
}

.deadline-text {
  display: inline-flex;
  align-items: center;
  gap: 4px;
}

.type-badge {
  padding: 1px 6px;
  background: var(--color-surface-subtle);
  border-radius: var(--radius-sm);
  font-size: 11px;
  color: var(--color-text-tertiary);
}
</style>
