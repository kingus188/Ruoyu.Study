<template>
  <!-- 催一下 sits beside the card button, not inside it: a button cannot contain another button. -->
  <div class="homework-card-shell">
  <button type="button" class="homework-card" :class="`kind-${cardKind}`" @click="emit('click', item)">
    <span class="hw-head">
      <span v-if="subjectName && !hideSubject" class="subject-pill" :class="getSubjectClass(subjectName)">{{ subjectName }}</span>
      <span v-if="kind === 'checkin'" class="hw-pill status-checkin"><i aria-hidden="true"></i>打卡任务</span>
      <span v-else-if="statusLabel" class="hw-pill" :class="`status-${statusKey}`"><i aria-hidden="true"></i>{{ statusLabel }}</span>
      <span v-if="overdue" class="hw-pill warn">已过截止</span>
      <span class="hw-time">{{ headTime }}</span>
    </span>

    <span class="hw-title">{{ item.title || '未命名任务' }}</span>

    <!-- 打卡任务 -->
    <template v-if="kind === 'checkin'">
      <span v-if="item.startDate" class="hw-sub">{{ item.startDate }} 开始</span>
      <span class="hw-sub">
        <span v-if="item.studentCount">{{ item.studentCount }} 名学生 · 每人每天一次</span>
        <span v-else>每人每天一次</span>
        <span v-if="progress" class="hw-sub-side">{{ studentName }} {{ progress.actualDays }} / {{ progress.requiredDays }} 天</span>
      </span>
      <span v-if="progress" class="hw-progress">
        <span class="hw-meter"><i :style="{ width: `${checkinPercent}%` }"></i></span>
        <b>{{ checkinPercent }}%</b>
      </span>
      <span class="hw-spacer" aria-hidden="true"></span>
      <span class="hw-foot">
        <span class="meta">{{ item.periodDays ? `连续 ${item.periodDays} 天 · ` : '' }}查看逐人日历</span>
        <span class="hw-link">查看进度 <ChevronIcon /></span>
      </span>
    </template>

    <!-- 普通作业 -->
    <template v-else>
      <span class="hw-sub">
        <span class="hw-deadline" :class="deadlineTone"><ClockIcon />{{ deadlineText }}</span>
        <span class="hw-grading">{{ gradingText }}</span>
      </span>
      <span v-if="noteText" class="hw-note" :title="noteText"><NoteIcon /><span>{{ noteText }}</span></span>
      <span v-else-if="reviewCommentText" class="hw-note is-review" :title="reviewCommentText"><NoteIcon /><span>评语：{{ reviewCommentText }}</span></span>
      <span v-if="scoreText" class="hw-score">
        <b>{{ scoreText }}</b>
        <small>{{ scoreUnit }}</small>
        <span v-if="reviewedText" class="hw-score-note">{{ reviewedText }}</span>
      </span>
      <span class="hw-spacer" aria-hidden="true"></span>
      <span class="hw-foot" :class="{ 'has-nudge': !!nudge }">
        <span class="meta"><PhotoIcon v-if="status > 1" />{{ submissionText }}<span v-if="submittedText" class="meta-time">{{ submittedText }}</span></span>
        <span class="hw-link" :class="{ 'is-primary': status === 2 }">{{ actionText }} <ChevronIcon /></span>
      </span>
    </template>
  </button>
  <NudgeButton v-if="nudge" class="hw-nudge" :request="nudge" />
  </div>
</template>

<script setup lang="ts">
import { computed, h } from 'vue'
import type { RecordItem } from '@/types'
import type { HomeworkListItem, StudentProgress } from '@/composables/useHomework'
import { getSubjectClass } from '@shared/utils/record'
import type { NudgeRequest } from '@/composables/useNudge'
import NudgeButton from './NudgeButton.vue'

const props = defineProps<{
  item: RecordItem
  /** Submitted or reviewed detail, read in the background; absent until then. */
  detail?: HomeworkListItem['detail']
  /** The current student's check-in progress, read in the background. */
  progress?: StudentProgress
  studentName?: string
  /** 催一下 for a normal homework still waiting for the student. */
  nudge?: NudgeRequest | null
  /** The board is already scoped to one subject, so the subject label would repeat on every card. */
  hideSubject?: boolean
}>()

const emit = defineEmits<{
  click: [item: RecordItem]
}>()

const icon = (size: number, ...children: ReturnType<typeof h>[]) => h('svg', { width: size, height: size, viewBox: '0 0 24 24', fill: 'none', stroke: 'currentColor', 'stroke-width': 1.8, 'stroke-linecap': 'round', 'stroke-linejoin': 'round', 'aria-hidden': 'true' }, children)
const ChevronIcon = () => icon(13, h('polyline', { points: '9 18 15 12 9 6' }))
const ClockIcon = () => icon(13, h('circle', { cx: 12, cy: 12, r: 9 }), h('polyline', { points: '12 7 12 12 15 14' }))
const PhotoIcon = () => icon(13, h('rect', { x: 3, y: 5, width: 18, height: 14, rx: 2 }), h('circle', { cx: 9, cy: 10, r: 1.6 }), h('path', { d: 'm21 16-5-5-9 8' }))
const NoteIcon = () => icon(13, h('path', { d: 'M21 12a8 8 0 0 1-11.6 7.1L4 20l1-4.6A8 8 0 1 1 21 12Z' }))

const kind = computed(() => {
  if (props.item.taskType === 'PeriodicCheckIn') return 'checkin'
  return 'normal'
})

const subjectName = computed(() => String(props.item.subjectName || ''))
const status = computed(() => Number(props.item.status) || 0)
const statusKey = computed(() => ({ 1: 'pending', 2: 'submitted', 3: 'reviewed' } as Record<number, string>)[status.value] || 'pending')
const statusLabel = computed(() => ({ 1: '待学生提交', 2: '待批阅', 3: '已批阅' } as Record<number, string>)[status.value] || '')
const cardKind = computed(() => kind.value === 'normal' ? statusKey.value : kind.value)
const actionText = computed(() => status.value === 2 ? '去批阅' : status.value === 3 ? '查看批阅' : '查看详情')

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
const headTime = computed(() => {
  const assignedAt = props.item.assignedAt || props.item.createdAt
  return assignedAt ? `${dayLabel(new Date(assignedAt))} 布置` : ''
})

const deadline = computed(() => typeof props.item.deadline === 'string' && props.item.deadline ? new Date(props.item.deadline) : null)
const deadlineText = computed(() => deadline.value ? `截止 ${dayLabel(deadline.value)} ${pad(deadline.value.getHours())}:${pad(deadline.value.getMinutes())}` : '不限截止')
const overdue = computed(() => status.value === 1 && !!deadline.value && deadline.value.getTime() < Date.now())
const dueToday = computed(() => status.value === 1 && !overdue.value && !!deadline.value && startOfDay(deadline.value).getTime() === startOfDay(new Date()).getTime())
const deadlineTone = computed(() => overdue.value ? 'is-overdue' : dueToday.value ? 'is-due-today' : '')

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
  return count > 0 ? `已提交 ${count} 张图片` : '已提交'
})
const submittedText = computed(() => {
  const at = status.value > 1 ? props.detail?.submittedAt : undefined
  if (!at) return ''
  const d = new Date(at)
  return `${dayLabel(d)} ${pad(d.getHours())}:${pad(d.getMinutes())} 提交`
})
/** The student's note is what the teacher reads first, so a waiting submission quotes it on the card. */
const noteText = computed(() => status.value === 2 ? (props.detail?.submissionComments ?? '').trim() : '')
/** Comment-only work has no score, so the reviewed card shows the comment as its result. */
const reviewCommentText = computed(() => status.value === 3 && gradingType.value === 'CommentOnly' ? (props.detail?.reviewComments ?? '').trim() : '')
</script>

<style scoped>
.homework-card-shell { position: relative; min-width: 0; }
/* Over the footer, left of 查看详情; the footer's content box keeps the chip's height below the dashed line. */
.hw-nudge { position: absolute; right: 92px; bottom: 14px; }
.hw-foot.has-nudge { box-sizing: content-box; min-height: 28px; }

.homework-card {
  container: hwcard / inline-size;
  display: flex;
  flex-direction: column;
  width: 100%;
  height: 100%;
  padding: 15px 16px 14px 18px;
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
.homework-card.kind-reviewed::before { background: var(--color-accent-green); }
.homework-card.kind-checkin::before { background: var(--color-brand); }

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
  .homework-card:hover .hw-link { gap: 4px; }
  .homework-card:hover .hw-link.is-primary { background: color-mix(in srgb, var(--color-brand) 86%, black); }
}

@media (prefers-reduced-motion: reduce) {
  .homework-card, .hw-link { transition: none; }
  .homework-card:hover { transform: none; }
}

.hw-head {
  display: flex;
  flex-wrap: wrap;
  align-items: center;
  gap: 6px;
  margin-bottom: 8px;
}

.hw-time {
  margin-left: auto;
  font-size: 11px;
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
  gap: 5px;
  height: 22px;
  padding: 0 9px;
  border: 1px solid var(--color-border);
  border-radius: var(--radius-full);
  background: var(--color-surface);
  color: var(--color-text-secondary);
  font-size: 11.5px;
  font-weight: 500;
  white-space: nowrap;
}
.hw-pill > i { width: 6px; height: 6px; border-radius: 50%; background: currentColor; }
.hw-pill.status-reviewed { border-color: var(--color-accent-green-border); background: var(--color-accent-green-bg); color: var(--color-accent-green); }
.hw-pill.status-pending { border-color: var(--color-accent-yellow-border); background: var(--color-accent-yellow-bg); color: var(--color-accent-yellow); }
.hw-pill.status-submitted { border-color: var(--color-accent-blue-border); background: var(--color-accent-blue-bg); color: var(--color-accent-blue); }
.hw-pill.status-checkin { border-color: color-mix(in srgb, var(--color-brand) 28%, transparent); background: color-mix(in srgb, var(--color-brand) 8%, var(--color-surface-elevated)); color: var(--color-brand); }
.hw-pill.warn { border-color: var(--color-accent-red-border); background: var(--color-accent-red-bg); color: var(--color-accent-red); }

.hw-title {
  font-family: var(--font-display);
  font-size: 17px;
  font-weight: 600;
  line-height: 1.4;
  letter-spacing: 0.015em;
  overflow: hidden;
  text-overflow: ellipsis;
  white-space: nowrap;
}

.hw-sub {
  display: flex;
  align-items: center;
  flex-wrap: wrap;
  gap: 4px 8px;
  margin-top: 6px;
  font-size: 12.5px;
  color: var(--color-text-tertiary);
}
.hw-sub-side { margin-left: auto; white-space: nowrap; color: var(--color-text-secondary); font-variant-numeric: tabular-nums; }

.hw-deadline {
  display: inline-flex;
  align-items: center;
  gap: 5px;
  color: var(--color-text-secondary);
  font-variant-numeric: tabular-nums;
}
.hw-deadline svg { flex: none; color: var(--color-text-muted); }
.hw-deadline.is-due-today,
.hw-deadline.is-due-today svg { color: var(--color-accent-yellow); font-weight: 600; }
.hw-deadline.is-overdue,
.hw-deadline.is-overdue svg { color: var(--color-accent-red); font-weight: 600; }

.hw-grading { display: inline-flex; align-items: center; gap: 8px; color: var(--color-text-muted); }
.hw-grading::before { content: ""; width: 3px; height: 3px; border-radius: 50%; background: currentColor; opacity: 0.7; }

/* The student's note on a waiting submission: what the teacher should read before opening it. */
.hw-note {
  display: flex;
  align-items: center;
  gap: 7px;
  margin-top: 10px;
  padding: 7px 10px;
  border-radius: var(--radius-sm);
  background: var(--color-accent-blue-bg);
  color: var(--color-text-secondary);
  font-size: 12.5px;
  line-height: 1.4;
}
.hw-note svg { flex: none; color: var(--color-accent-blue); }
.hw-note.is-review { background: var(--color-accent-green-bg); }
.hw-note.is-review svg { color: var(--color-accent-green); }
.hw-note span { min-width: 0; overflow: hidden; text-overflow: ellipsis; white-space: nowrap; }

.hw-link {
  display: inline-flex;
  align-items: center;
  gap: 2px;
  margin-left: auto;
  font-size: 12.5px;
  font-weight: 500;
  color: var(--color-brand);
  white-space: nowrap;
  transition: gap 0.2s var(--ease-out-quart), background-color 0.2s var(--ease-out-quart);
}
/* Waiting submissions are the teacher's to-do: their action reads as a button. */
.hw-link.is-primary {
  height: 30px;
  padding: 0 10px 0 14px;
  border-radius: var(--radius-full);
  background: var(--color-brand);
  color: var(--color-surface-elevated);
  font-weight: 600;
  letter-spacing: 0.04em;
}

.hw-foot {
  display: flex;
  align-items: center;
  gap: 8px;
  min-height: 30px;
  padding-top: 11px;
  border-top: 1px dashed var(--color-border);
}
/* At least 12px above the footer; it grows so footers line up across a row of cards. */
.hw-spacer { flex: 1 0 12px; }
.hw-foot .meta {
  display: inline-flex;
  align-items: center;
  gap: 5px;
  min-width: 0;
  font-size: 12px;
  color: var(--color-text-tertiary);
  white-space: nowrap;
}
.hw-foot .meta svg { flex: none; color: var(--color-text-muted); }
.hw-foot .meta { overflow: hidden; }
.meta-time { color: var(--color-text-muted); }
.meta-time::before { content: "·"; margin: 0 5px 0 1px; }
/* A narrow card keeps the image count and the action; the submission time is in the detail. */
@container hwcard (max-width: 300px) {
  .meta-time { display: none; }
}

.hw-score {
  display: flex;
  align-items: baseline;
  gap: 5px;
  margin-top: 10px;
}
.hw-score b {
  font-family: var(--font-display);
  font-size: 30px;
  line-height: 1;
  font-weight: 600;
  color: var(--color-accent-green);
  font-variant-numeric: tabular-nums;
}
.hw-score small { font-size: 12px; color: var(--color-text-tertiary); }
.hw-score-note { margin-left: auto; font-size: 12px; color: var(--color-text-muted); }

.hw-progress {
  display: flex;
  align-items: center;
  gap: 10px;
  margin-top: 10px;
}
.hw-meter {
  flex: 1;
  height: 6px;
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
  font-size: 12px;
  font-weight: 600;
  color: var(--color-text-secondary);
  font-variant-numeric: tabular-nums;
  white-space: nowrap;
}

@media (min-width: 1024px) {
  .homework-card { padding: 18px 20px 16px 22px; }
  .hw-nudge { right: 100px; bottom: 16px; }
}
</style>
