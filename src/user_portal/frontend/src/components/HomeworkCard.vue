<template>
  <button type="button" class="homework-card" :class="`kind-${cardKind}`" @click="handleClick">
    <span class="hw-head">
      <span v-if="subjectName" class="subject-pill" :class="getSubjectClass(subjectName)">{{ subjectName }}</span>
      <template v-if="item.homeworkType === 'VocabularyPlan'">
        <span class="hw-pill accent">背单词</span>
        <span v-if="planStats && !planStats.missing" class="hw-pill">{{ statusLabel }}</span>
      </template>
      <span v-else-if="item.homeworkType === 'PeriodicCheckIn'" class="hw-pill">打卡任务</span>
      <span v-else class="hw-pill" :class="`status-${statusKey}`">{{ statusLabel }}</span>
      <span class="hw-time">{{ headTime }}</span>
    </span>

    <span class="hw-title">{{ item.title || '未命名作业' }}</span>

    <!-- 背单词 -->
    <template v-if="item.homeworkType === 'VocabularyPlan'">
      <template v-if="planStats && !planStats.missing">
        <span class="hw-progress">
          <span class="hw-meter"><i :style="{ width: `${Math.min(100, planStats.learningProgress * 100)}%` }"></i></span>
          <b>{{ planStats.learnedWords }} / {{ planStats.totalWords }} 词 · {{ vocabularyPercent(planStats.learningProgress) }}</b>
        </span>
        <span class="hw-sub">
          <span>打卡 {{ planStats.checkInDays }} / {{ planStats.elapsedDays }} 天 · {{ vocabularyPercent(planStats.checkInRate) }}</span>
          <span class="hw-link">进入每日学习 <ChevronIcon /></span>
        </span>
        <span class="hw-sub muted">此前计划已学 {{ planStats.previouslyLearnedWords }} 词</span>
      </template>
      <template v-else>
        <span class="hw-sub">
          <span v-if="!item.planId || planStats?.missing">计划不存在</span>
          <span v-else-if="statsLoading">正在读取词汇进度…</span>
          <span v-else>词汇进度暂时不可用</span>
          <span class="hw-link">进入每日学习 <ChevronIcon /></span>
        </span>
      </template>
      <span v-if="statsError" class="hw-sub muted">进度未刷新，可重试</span>
    </template>

    <!-- 打卡任务 -->
    <template v-else-if="item.homeworkType === 'PeriodicCheckIn'">
      <span class="hw-sub">
        <span>每天上传一张学习照片</span>
        <span v-if="checkedToday" class="hw-pill ok small">今天已打卡</span>
        <span v-else-if="inWindowToday" class="hw-pill warn small">今天待打卡</span>
      </span>
      <span v-if="calendar" class="checkin-week" aria-hidden="true">
        <span v-for="day in weekDays" :key="day.iso" class="checkin-day">
          <span class="wd">{{ day.weekday }}</span>
          <span class="d" :class="day.state">{{ day.date }}</span>
        </span>
      </span>
      <span class="hw-foot">
        <span v-if="calendar" class="meta">已打卡 <b>{{ checkedDays }}</b> / {{ calendar.requiredDays }} 天</span>
        <span v-else class="meta">打卡任务</span>
        <span class="hw-link">查看日历 <ChevronIcon /></span>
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
        <span class="hw-link">{{ item.status === 1 ? '去提交' : '查看详情' }} <ChevronIcon /></span>
      </span>
    </template>
  </button>
</template>

<script setup lang="ts">
import { computed, h } from 'vue'
import { vocabularyPercent, vocabularyPlanStatus, type VocabularyPlanStats } from '../types/vocabularyStats'
import type { CalendarViewModel, HomeworkDetailView, HomeworkView } from '@/composables/useHomework'
import { getSubjectClass } from '@/utils/record'

const props = defineProps<{
  item: HomeworkView
  planStats?: VocabularyPlanStats
  statsLoading?: boolean
  statsError?: boolean
  calendar?: CalendarViewModel
  detail?: HomeworkDetailView
}>()

const emit = defineEmits<{
  click: [item: HomeworkView]
}>()

const ChevronIcon = () => h('svg', { width: 13, height: 13, viewBox: '0 0 24 24', fill: 'none', stroke: 'currentColor', 'stroke-width': 1.8, 'stroke-linecap': 'round', 'stroke-linejoin': 'round', 'aria-hidden': 'true' }, [h('polyline', { points: '9 18 15 12 9 6' })])

const SUBJECT_NAMES: Record<number, string> = {
  1: '语文', 2: '数学', 3: '英语', 4: '物理', 5: '化学',
  6: '生物', 7: '历史', 8: '地理', 9: '政治',
}
const WEEKDAYS = ['日', '一', '二', '三', '四', '五', '六']

const subjectName = computed(() => SUBJECT_NAMES[props.item.subject] || '')

const statusKey = computed(() => {
  const map: Record<number, string> = { 1: 'pending', 2: 'submitted', 3: 'reviewed' }
  return map[props.item.status] || 'pending'
})

const statusLabel = computed(() => {
  if (props.item.homeworkType === 'VocabularyPlan') return props.planStats && !props.planStats.missing ? vocabularyPlanStatus(props.planStats.status, props.planStats.learningProgress) : '背单词计划'
  const map: Record<number, string> = { 1: '待提交', 2: '已提交', 3: '已批阅' }
  return map[props.item.status] || '待提交'
})

const cardKind = computed(() => {
  if (props.item.homeworkType === 'VocabularyPlan') return 'vocabulary'
  if (props.item.homeworkType === 'PeriodicCheckIn') return 'checkin'
  return statusKey.value
})

const pad = (n: number) => String(n).padStart(2, '0')
const ymd = (d: Date) => `${d.getFullYear()}-${pad(d.getMonth() + 1)}-${pad(d.getDate())}`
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
  if (props.item.homeworkType === 'PeriodicCheckIn' && props.calendar?.windowStart && props.calendar.windowEnd) {
    const start = parseDay(props.calendar.windowStart), end = parseDay(props.calendar.windowEnd)
    return `${start.getMonth() + 1}月${start.getDate()}日 — ${end.getMonth() + 1}月${end.getDate()}日`
  }
  return props.item.createdAt ? dayLabel(new Date(props.item.createdAt)) : ''
})

const deadlineText = computed(() => {
  if (!props.item.deadline) return '不限截止'
  const date = new Date(props.item.deadline)
  return `截止 ${dayLabel(date)} ${pad(date.getHours())}:${pad(date.getMinutes())}`
})

const overdue = computed(() => !!props.item.deadline && props.item.status !== 3 && new Date(props.item.deadline).getTime() < Date.now())

const gradingType = computed(() => props.item.gradingType ?? 'Points')
const gradingText = computed(() => {
  if (gradingType.value === 'Percentage') return '正确率（0–100%）'
  if (gradingType.value === 'CommentOnly') return '仅评语，不打分'
  return `分数制 · 满分 ${props.item.maxScore ?? 100} 分`
})

const scoreText = computed(() => {
  if (props.item.status !== 3 || !props.detail || gradingType.value === 'CommentOnly') return ''
  const value = props.detail.gradeValue ?? props.detail.score
  if (value === undefined || value === null) return ''
  return gradingType.value === 'Percentage' ? `${value}%` : String(value)
})
const scoreUnit = computed(() => gradingType.value === 'Percentage' ? '正确率' : `/ ${props.item.maxScore ?? 100} 分`)
const reviewedText = computed(() => props.detail?.reviewedAt ? `${dayLabel(new Date(props.detail.reviewedAt))} 批阅` : '')

const submissionText = computed(() => {
  const count = new Set(props.detail?.imagePaths ?? []).size
  if (count > 0) return `已提交 ${count} 张图片`
  return props.item.status === 1 ? '尚未提交' : '已提交'
})

const todayIso = computed(() => ymd(new Date()))
const submittedDates = computed(() => new Set((props.calendar?.submissions ?? []).filter(s => s.status === 'submitted').map(s => s.date.slice(0, 10))))
const checkedDays = computed(() => submittedDates.value.size)
const checkedToday = computed(() => submittedDates.value.has(todayIso.value))
const inWindowToday = computed(() => {
  const c = props.calendar
  return !!c && c.windowStart.slice(0, 10) <= todayIso.value && todayIso.value <= c.windowEnd.slice(0, 10)
})

// The seven days ending today; days outside the task window are drawn as dashed placeholders.
const weekDays = computed(() => {
  const c = props.calendar
  const today = startOfDay(new Date())
  return Array.from({ length: 7 }, (_, i) => {
    const d = new Date(today); d.setDate(today.getDate() - 6 + i)
    const iso = ymd(d)
    const outside = !c || iso < c.windowStart.slice(0, 10) || iso > c.windowEnd.slice(0, 10)
    const state = submittedDates.value.has(iso) ? 'ok' : iso === todayIso.value && !outside ? 'today' : outside ? 'out' : 'absent'
    return { iso, weekday: WEEKDAYS[d.getDay()], date: d.getDate(), state }
  })
})

const handleClick = () => {
  emit('click', props.item)
}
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
  border-radius: 6px;
  font-size: 11px;
  font-weight: 600;
  white-space: nowrap;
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
.hw-pill.ok,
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

.checkin-week {
  display: grid;
  grid-template-columns: repeat(7, 1fr);
  gap: 4px;
  margin-top: 11px;
}
.checkin-day {
  display: flex;
  flex-direction: column;
  align-items: center;
  gap: 3px;
}
.checkin-day .wd {
  font-family: var(--font-mono);
  font-size: 9px;
  color: var(--color-text-muted);
}
.checkin-day .d {
  width: 100%;
  height: 25px;
  display: grid;
  place-items: center;
  border: 1px solid var(--color-border);
  border-radius: 5px;
  background: var(--color-surface-subtle);
  color: var(--color-text-muted);
  font-family: var(--font-mono);
  font-size: 10px;
}
.checkin-day .d.ok {
  border-color: var(--color-accent-green-border);
  background: var(--color-accent-green-bg);
  color: var(--color-accent-green);
}
.checkin-day .d.today {
  box-shadow: inset 0 0 0 1.5px var(--color-brand);
  background: var(--color-surface-elevated);
  color: var(--color-brand);
  font-weight: 600;
}
.checkin-day .d.out {
  border-style: dashed;
  background: transparent;
  opacity: 0.45;
}

@media (min-width: 1024px) {
  .homework-card { padding: 18px 18px 18px 20px; }
}
</style>
