<template>
  <button type="button" class="homework-card" :class="`kind-${cardKind}`" @click="emit('click', item)">
    <span class="hw-head">
      <span v-if="subjectName" class="subject-pill" :class="getSubjectClass(subjectName)">{{ subjectName }}</span>
      <template v-if="kind === 'vocabulary'">
        <span class="hw-pill accent">背单词</span>
        <span v-if="planStatusLabel" class="hw-pill">{{ planStatusLabel }}</span>
      </template>
      <span v-else-if="kind === 'checkin'" class="hw-pill">打卡任务</span>
      <span v-else-if="statusLabel" class="hw-pill" :class="`status-${statusKey}`">{{ statusLabel }}</span>
      <span class="hw-time">{{ headTime }}</span>
    </span>

    <span class="hw-title">{{ item.title || '未命名任务' }}</span>

    <!-- 背单词 -->
    <template v-if="kind === 'vocabulary'">
      <span class="hw-sub">
        <template v-if="plan">
          <span>{{ planScope }} · 每日 {{ plan.dailyNewWords }} 词</span>
          <span class="hw-pill small">{{ plan.controller === 'Teacher' ? '教师控制' : '学生自控' }}</span>
        </template>
        <span v-else>计划信息不可用</span>
      </span>
      <template v-if="stats && !stats.missing">
        <span class="hw-progress">
          <span class="hw-meter"><i :style="{ width: `${Math.min(100, stats.learningProgress * 100)}%` }"></i></span>
          <b>{{ stats.learnedWords }} / {{ stats.totalWords }} 词 · {{ percent(stats.learningProgress) }}</b>
        </span>
        <span class="hw-sub muted">此前计划已学 {{ stats.previouslyLearnedWords }} 词</span>
      </template>
      <span v-else-if="stats?.missing" class="hw-sub muted">计划不存在</span>
      <span v-if="item.vocabStatsError" class="hw-sub warn" role="alert">
        {{ item.vocabStatsError }}<template v-if="stats"> · 未刷新</template>
        <span class="hw-retry" role="button" tabindex="0" @click.stop="emit('retry-statistics')" @keydown.enter.stop="emit('retry-statistics')">重试</span>
      </span>
      <span class="hw-foot">
        <span class="meta">
          <template v-if="stats && !stats.missing">打卡 <b>{{ stats.checkInDays }}</b> / {{ stats.elapsedDays }} 天 · {{ percent(stats.checkInRate) }}</template>
          <template v-else>背单词计划</template>
        </span>
        <span class="hw-link">查看计划 <ChevronIcon /></span>
      </span>
    </template>

    <!-- 打卡任务 -->
    <template v-else-if="kind === 'checkin'">
      <span class="hw-sub">
        <span v-if="item.studentCount">{{ item.studentCount }} 名学生 · 每人每天一次</span>
        <span v-else>每人每天一次</span>
        <span v-if="progress" class="hw-sub-side">{{ studentName }} {{ progress.actualDays }} / {{ progress.requiredDays }} 天</span>
      </span>
      <span v-if="progress" class="hw-progress">
        <span class="hw-meter"><i :style="{ width: `${checkinPercent}%` }"></i></span>
        <b>{{ checkinPercent }}%</b>
      </span>
      <span class="hw-foot">
        <span class="meta">{{ item.periodDays ? `连续 ${item.periodDays} 天 · ` : '' }}查看逐人日历</span>
        <span class="hw-link">查看进度 <ChevronIcon /></span>
      </span>
    </template>

    <!-- 普通作业 -->
    <template v-else>
      <span class="hw-sub">
        <span>{{ deadlineText }}</span>
        <span>·</span>
        <span>{{ gradingText }}</span>
        <span v-if="overdue" class="hw-pill warn small">已过截止</span>
      </span>
      <span v-if="scoreText" class="hw-score">
        <b>{{ scoreText }}</b>
        <small>{{ scoreUnit }}</small>
        <span v-if="reviewedText" class="hw-score-note">{{ reviewedText }}</span>
      </span>
      <span class="hw-foot">
        <span class="meta">{{ submissionText }}</span>
        <span class="hw-link">{{ actionText }} <ChevronIcon /></span>
      </span>
    </template>
  </button>
</template>

<script setup lang="ts">
import { computed, h } from 'vue'
import type { RecordItem } from '@/types'
import { planSegments, vocabPlanStatusLabel, type VocabPlan } from '@/composables/useVocabulary'
import type { HomeworkListItem, StudentProgress } from '@/composables/useHomework'
import type { VocabularyPlanStats } from '@/types/vocabularyPlanStats'
import { getSubjectClass } from '@shared/utils/record'

const props = defineProps<{
  item: RecordItem
  /** Submitted or reviewed detail, read in the background; absent until then. */
  detail?: HomeworkListItem['detail']
  /** The current student's check-in progress, read in the background. */
  progress?: StudentProgress
  studentName?: string
}>()

const emit = defineEmits<{
  click: [item: RecordItem]
  'retry-statistics': []
}>()

const ChevronIcon = () => h('svg', { width: 13, height: 13, viewBox: '0 0 24 24', fill: 'none', stroke: 'currentColor', 'stroke-width': 1.8, 'stroke-linecap': 'round', 'stroke-linejoin': 'round', 'aria-hidden': 'true' }, [h('polyline', { points: '9 18 15 12 9 6' })])

const kind = computed(() => {
  if (props.item.taskType === 'VocabularyPlan') return 'vocabulary'
  if (props.item.taskType === 'PeriodicCheckIn') return 'checkin'
  return 'normal'
})

const subjectName = computed(() => String(props.item.subjectName || ''))
const status = computed(() => Number(props.item.status) || 0)
const statusKey = computed(() => ({ 1: 'pending', 2: 'submitted', 3: 'reviewed' } as Record<number, string>)[status.value] || 'pending')
const statusLabel = computed(() => ({ 1: '待学生提交', 2: '待批阅', 3: '已批阅' } as Record<number, string>)[status.value] || '')
const cardKind = computed(() => kind.value === 'normal' ? statusKey.value : kind.value)
const actionText = computed(() => status.value === 2 ? '去批阅' : status.value === 3 ? '查看批阅' : '查看详情')

const plan = computed(() => {
  const value = props.item.vocabPlan
  return value && typeof value === 'object' ? value as VocabPlan : null
})
const stats = computed(() => (props.item.vocabStats ?? null) as VocabularyPlanStats | null)
// Active plans never show "已完成": a finished scope reads "新词已学完 · 复习中" (ADR-0019 continuous plans).
const planStatusLabel = computed(() => stats.value && !stats.value.missing
  ? vocabPlanStatusLabel(stats.value.status, stats.value.learningProgress)
  : vocabPlanStatusLabel(plan.value?.status))
const planScope = computed(() => {
  if (!plan.value) return ''
  const segments = planSegments(plan.value)
  if (segments.length > 1) return `${segments.length} 本书`
  return segments[0].unitIds?.length ? `${segments[0].unitIds.length} 个单元` : '整本书'
})
const percent = (value: number) => `${Number((value * 100).toFixed(1))}%`

const checkinPercent = computed(() => {
  const p = props.progress
  if (!p || !p.requiredDays) return 0
  return Math.min(100, Math.round(p.actualDays / p.requiredDays * 100))
})

const pad = (n: number) => String(n).padStart(2, '0')
const startOfDay = (d: Date) => new Date(d.getFullYear(), d.getMonth(), d.getDate())
const dayLabel = (d: Date) => {
  const days = Math.round((startOfDay(d).getTime() - startOfDay(new Date()).getTime()) / 86400000)
  if (days === 0) return '今天'
  if (days === 1) return '明天'
  if (days === -1) return '昨天'
  return `${d.getMonth() + 1}月${d.getDate()}日`
}
const parseDay = (iso: string) => {
  const [y, m, d] = iso.slice(0, 10).split('-').map(Number)
  return new Date(y, m - 1, d)
}

const headTime = computed(() => {
  if (kind.value === 'checkin' && typeof props.item.startDate === 'string' && props.item.startDate) {
    const start = parseDay(props.item.startDate)
    return `${start.getMonth() + 1}月${start.getDate()}日 起`
  }
  return props.item.createdAt ? dayLabel(new Date(props.item.createdAt)) : ''
})

const deadline = computed(() => typeof props.item.deadline === 'string' && props.item.deadline ? new Date(props.item.deadline) : null)
const deadlineText = computed(() => deadline.value ? `截止 ${dayLabel(deadline.value)} ${pad(deadline.value.getHours())}:${pad(deadline.value.getMinutes())}` : '不限截止')
const overdue = computed(() => status.value === 1 && !!deadline.value && deadline.value.getTime() < Date.now())

const gradingType = computed(() => String(props.item.gradingType || 'Points'))
const maxScore = computed(() => Number(props.item.maxScore) || 100)
const gradingText = computed(() => {
  if (gradingType.value === 'Percentage') return '正确率（0–100%）'
  if (gradingType.value === 'CommentOnly') return '仅评语，不打分'
  return `分数制 · 满分 ${maxScore.value} 分`
})

const scoreText = computed(() => {
  if (status.value !== 3 || !props.detail || gradingType.value === 'CommentOnly') return ''
  const value = props.detail.gradeValue ?? props.detail.score
  if (value === undefined || value === null) return ''
  return gradingType.value === 'Percentage' ? `${value}%` : String(value)
})
const scoreUnit = computed(() => gradingType.value === 'Percentage' ? '正确率' : `/ ${maxScore.value} 分`)
const reviewedText = computed(() => props.detail?.reviewedAt ? `${dayLabel(new Date(props.detail.reviewedAt))} 批阅` : '')

const submissionText = computed(() => {
  if (status.value === 1) return '尚未提交'
  const count = new Set(props.detail?.imagePaths ?? []).size
  const note = props.detail?.submissionComments ? ' · 有学生备注' : ''
  return (count > 0 ? `已提交 ${count} 张图片` : '已提交') + note
})
</script>

<style scoped>
.homework-card {
  display: flex;
  flex-direction: column;
  width: 100%;
  padding: 14px 14px 14px 16px;
  position: relative;
  overflow: hidden;
  text-align: left;
  font: inherit;
  color: var(--color-text-primary);
  cursor: pointer;
  background: var(--color-surface-elevated);
  border: 1px solid var(--color-border);
  border-radius: var(--radius-md);
  box-shadow: var(--shadow-rest);
  transition: transform 0.3s var(--ease-out-quart), box-shadow 0.3s var(--ease-out-quart), border-color 0.3s var(--ease-out-quart);
}

.homework-card::before {
  content: "";
  position: absolute;
  left: 0;
  top: 0;
  bottom: 0;
  width: 3px;
  background: var(--color-border);
}

.homework-card.kind-pending::before { background: var(--color-accent-yellow); }
.homework-card.kind-submitted::before { background: var(--color-accent-blue); }
.homework-card.kind-reviewed::before,
.homework-card.kind-checkin::before,
.homework-card.kind-vocabulary::before { background: var(--color-brand); }

.homework-card:focus-visible {
  outline: 2px solid var(--color-brand);
  outline-offset: 2px;
}

@media (hover: hover) {
  .homework-card:hover {
    transform: translateY(-1px);
    border-color: var(--color-border-hover);
    box-shadow: var(--shadow-hover);
  }
}

.hw-head {
  display: flex;
  align-items: center;
  gap: 6px;
  margin-bottom: 7px;
}

.hw-time {
  margin-left: auto;
  font-family: var(--font-mono);
  font-size: 10px;
  color: var(--color-text-muted);
  white-space: nowrap;
}

.subject-pill {
  display: inline-flex;
  align-items: center;
  height: 22px;
  padding: 0 8px;
  border: 1px solid transparent;
  border-radius: 6px;
  font-size: 11px;
  font-weight: 600;
  white-space: nowrap;
}

.subject-pill.math { background: var(--color-accent-blue-bg); color: var(--color-accent-blue); border-color: var(--color-accent-blue-border); }
.subject-pill.chinese { background: var(--color-accent-yellow-bg); color: var(--color-accent-yellow); border-color: var(--color-accent-yellow-border); }
.subject-pill.english { background: var(--color-accent-green-bg); color: var(--color-accent-green); border-color: var(--color-accent-green-border); }
.subject-pill.physics { background: var(--color-accent-orange-bg); color: var(--color-accent-orange); border-color: var(--color-accent-orange-border); }
.subject-pill.chemistry { background: #fdf4ff; color: #a21caf; border-color: #f0abfc; }
.subject-pill.biology { background: var(--color-accent-green-bg); color: var(--color-accent-green); border-color: var(--color-accent-green-border); }
.subject-pill.history { background: var(--color-accent-red-bg); color: var(--color-accent-red); border-color: var(--color-accent-red-border); }
.subject-pill.geography { background: var(--color-accent-blue-bg); color: var(--color-accent-blue); border-color: var(--color-accent-blue-border); }
.subject-pill.politics { background: #faf5ff; color: #7c3aed; border-color: #ddd6fe; }
.subject-pill.default { background: var(--color-surface-subtle); color: var(--color-text-secondary); border-color: var(--color-border); }

.hw-pill {
  display: inline-flex;
  align-items: center;
  height: 22px;
  padding: 0 8px;
  border: 1px solid var(--color-border);
  border-radius: var(--radius-full);
  background: var(--color-surface);
  color: var(--color-text-secondary);
  font-size: 11px;
  font-weight: 500;
  white-space: nowrap;
}
.hw-pill.small { height: 19px; padding: 0 6px; font-size: 10px; }
.hw-pill.accent { border-color: var(--color-accent-green-border); background: var(--color-accent-green-bg); color: var(--color-brand); }
.hw-pill.status-reviewed { border-color: var(--color-accent-green-border); background: var(--color-accent-green-bg); color: var(--color-accent-green); }
.hw-pill.warn,
.hw-pill.status-pending { border-color: var(--color-accent-yellow-border); background: var(--color-accent-yellow-bg); color: var(--color-accent-yellow); }
.hw-pill.status-submitted { border-color: var(--color-accent-blue-border); background: var(--color-accent-blue-bg); color: var(--color-accent-blue); }

.hw-title {
  font-family: var(--font-display);
  font-size: 16.5px;
  font-weight: 600;
  line-height: 1.45;
  letter-spacing: 0.015em;
  overflow: hidden;
  text-overflow: ellipsis;
  white-space: nowrap;
}

.hw-sub {
  display: flex;
  align-items: center;
  flex-wrap: wrap;
  gap: 6px;
  margin-top: 4px;
  font-size: 11.5px;
  color: var(--color-text-tertiary);
}
.hw-sub.muted { color: var(--color-text-muted); font-size: 11px; }
.hw-sub.warn { color: var(--color-accent-orange); font-size: 11px; }
.hw-sub-side { margin-left: auto; white-space: nowrap; }

.hw-retry {
  padding: 1px 7px;
  border: 1px solid var(--color-border);
  border-radius: var(--radius-sm);
  background: var(--color-surface);
  color: var(--color-text-secondary);
  cursor: pointer;
}

.hw-link {
  display: inline-flex;
  align-items: center;
  gap: 2px;
  margin-left: auto;
  font-size: 11px;
  color: var(--color-brand);
  white-space: nowrap;
}

.hw-foot {
  display: flex;
  align-items: center;
  gap: 8px;
  margin-top: 12px;
  padding-top: 10px;
  border-top: 1px dashed var(--color-border);
}
.hw-foot .meta { font-size: 11px; color: var(--color-text-tertiary); }
.hw-foot .meta b { font-family: var(--font-mono); font-weight: 500; color: var(--color-text-primary); }

.hw-score {
  display: flex;
  align-items: baseline;
  gap: 4px;
  margin-top: 8px;
}
.hw-score b {
  font-family: var(--font-display);
  font-size: 30px;
  line-height: 1;
  font-weight: 600;
  color: var(--color-brand);
}
.hw-score small { font-size: 11px; color: var(--color-text-tertiary); }
.hw-score-note { margin-left: auto; font-size: 11px; color: var(--color-text-tertiary); }

.hw-progress {
  display: flex;
  align-items: center;
  gap: 8px;
  margin-top: 10px;
}
.hw-meter {
  flex: 1;
  height: 5px;
  border-radius: var(--radius-full);
  background: var(--color-surface-subtle);
  overflow: hidden;
}
.hw-meter i {
  display: block;
  height: 100%;
  border-radius: inherit;
  background: var(--color-brand);
}
.hw-progress b {
  font-family: var(--font-mono);
  font-size: 10.5px;
  font-weight: 500;
  color: var(--color-text-secondary);
  white-space: nowrap;
}

@media (min-width: 1024px) {
  .homework-card { padding: 18px 18px 18px 20px; }
}
</style>
