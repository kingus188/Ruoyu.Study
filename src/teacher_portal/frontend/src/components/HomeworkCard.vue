<template>
  <!-- One row of the board. 催一下 sits beside the row button, not inside it: a button cannot contain another button. -->
  <div class="homework-card-shell" :class="{ 'has-nudge': !!nudge }">
  <button type="button" class="homework-card" :class="[`kind-${cardKind}`, { 'is-late': overdue }]" @click="emit('click', item)">
    <span class="hw-mark" aria-hidden="true">
      <CalendarIcon v-if="kind === 'checkin'" />
      <ReviewIcon v-else-if="status === 2" />
      <CheckIcon v-else-if="status === 3" />
      <DocIcon v-else />
    </span>

    <span class="hw-main">
      <span class="hw-title">{{ item.title || '未命名任务' }}</span>

      <!-- 打卡任务 -->
      <span v-if="kind === 'checkin'" class="hw-meta">
        <span v-if="subjectName && !hideSubject" class="subject-pill" :class="getSubjectClass(subjectName)">{{ subjectName }}</span>
        <span class="hw-pill status-checkin"><i aria-hidden="true"></i>打卡任务</span>
        <span v-if="item.startDate" class="hw-meta-item">{{ item.startDate }} 开始</span>
        <span v-if="item.periodDays" class="hw-meta-item">连续 {{ item.periodDays }} 天</span>
        <!-- The last fact and the 布置 time wrap as one unit, so a wrapped line never holds the date alone. -->
        <span class="hw-meta-tail">
          <span class="hw-meta-item">{{ item.studentCount ? `${item.studentCount} 名学生 · 每人每天一次` : '每人每天一次' }}</span>
          <span class="hw-meta-item hw-time">{{ headTime }}</span>
        </span>
      </span>

      <!-- 普通作业 -->
      <span v-else class="hw-meta">
        <span v-if="subjectName && !hideSubject" class="subject-pill" :class="getSubjectClass(subjectName)">{{ subjectName }}</span>
        <span v-if="statusLabel" class="hw-pill" :class="`status-${statusKey}`"><i aria-hidden="true"></i>{{ statusLabel }}</span>
        <span v-if="overdue" class="hw-pill warn">已过截止</span>
        <span v-if="status !== 3" class="hw-meta-item hw-deadline" :class="deadlineTone"><ClockIcon />{{ deadlineText }}</span>
        <span class="hw-meta-tail">
          <span v-if="!scoreText" class="hw-meta-item hw-grading">{{ gradingText }}</span>
          <span class="hw-meta-item hw-time">{{ headTime }}</span>
        </span>
      </span>

      <span v-if="noteText" class="hw-note" :title="noteText"><NoteIcon /><span>{{ noteText }}</span></span>
      <span v-else-if="reviewCommentText" class="hw-note is-review" :title="reviewCommentText"><NoteIcon /><span>评语：{{ reviewCommentText }}</span></span>
    </span>

    <span class="hw-trail">
      <template v-if="kind === 'checkin'">
        <span v-if="progress" class="hw-checkin">
          <span class="hw-sub-side">{{ studentName }} {{ progress.actualDays }} / {{ progress.requiredDays }} 天</span>
          <span class="hw-progress">
            <span class="hw-meter"><i :style="{ width: `${checkinPercent}%` }"></i></span>
            <b>{{ checkinPercent }}%</b>
          </span>
        </span>
        <span class="hw-link">查看进度 <ChevronIcon /></span>
      </template>
      <template v-else>
        <span v-if="scoreText" class="hw-score">
          <b>{{ scoreText }}</b>
          <small>{{ scoreUnit }}</small>
        </span>
        <span v-if="status > 1" class="hw-submission">
          <!-- What was handed in, then when: the submission or review time sits on its own line, like the review date. -->
          <span class="meta"><PhotoIcon />{{ submissionText }}</span>
          <span v-if="reviewedText" class="hw-score-note">{{ reviewedText }}</span>
          <span v-else-if="submittedText" class="hw-score-note meta-time">{{ submittedText }}</span>
        </span>
        <span v-if="nudge" class="hw-nudge-slot" aria-hidden="true"></span>
        <span class="hw-link" :class="{ 'is-primary': status === 2 }">{{ actionText }} <ChevronIcon /></span>
      </template>
    </span>
  </button>
  <NudgeButton v-if="nudge" class="hw-nudge" :request="nudge" />
  </div>
</template>

<script setup lang="ts">
import { computed, h } from 'vue'
import type { RecordItem } from '@/types'
import type { HomeworkListItem, StudentProgress } from '@/composables/useHomework'
import { getSubjectClass } from '@shared/utils/record'
import { dayLabel, momentLabel } from '@shared/utils/dateTime'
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
const DocIcon = () => icon(18, h('path', { d: 'M14 3H7a2 2 0 0 0-2 2v14a2 2 0 0 0 2 2h10a2 2 0 0 0 2-2V8Z' }), h('polyline', { points: '14 3 14 8 19 8' }), h('line', { x1: 9, y1: 13, x2: 15, y2: 13 }), h('line', { x1: 9, y1: 17, x2: 13, y2: 17 }))
const ReviewIcon = () => icon(18, h('path', { d: 'M12 20h9' }), h('path', { d: 'M16.5 3.5a2.1 2.1 0 0 1 3 3L7 19l-4 1 1-4Z' }))
const CheckIcon = () => icon(18, h('circle', { cx: 12, cy: 12, r: 9 }), h('polyline', { points: '8 12.5 11 15.5 16 9.5' }))
const CalendarIcon = () => icon(18, h('rect', { x: 3, y: 5, width: 18, height: 16, rx: 2 }), h('line', { x1: 3, y1: 10, x2: 21, y2: 10 }), h('line', { x1: 8, y1: 3, x2: 8, y2: 7 }), h('line', { x1: 16, y1: 3, x2: 16, y2: 7 }))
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

const startOfDay = (d: Date) => new Date(d.getFullYear(), d.getMonth(), d.getDate())
const headTime = computed(() => {
  const assignedAt = props.item.assignedAt || props.item.createdAt
  return assignedAt ? `${dayLabel(new Date(assignedAt))} 布置` : ''
})

const deadline = computed(() => typeof props.item.deadline === 'string' && props.item.deadline ? new Date(props.item.deadline) : null)
const deadlineText = computed(() => deadline.value ? `截止 ${momentLabel(deadline.value)}` : '不限截止')
const overdue = computed(() => status.value === 1 && !!deadline.value && deadline.value.getTime() < Date.now())
const dueToday = computed(() => status.value === 1 && !overdue.value && !!deadline.value && startOfDay(deadline.value).getTime() === startOfDay(new Date()).getTime())
const deadlineTone = computed(() => overdue.value ? 'is-overdue' : dueToday.value ? 'is-due-today' : '')

const gradingType = computed(() => String(props.item.gradingType || 'Points'))
const maxScore = computed(() => Number(props.item.maxScore) || 100)
const gradingText = computed(() => {
  if (gradingType.value === 'Percentage') return '正确率（0–100%）'
  if (gradingType.value === 'CommentOnly') return '不计分'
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
  const count = new Set(props.detail?.imagePaths ?? []).size
  return count > 0 ? `已提交 ${count} 张图片` : '已提交'
})
const submittedText = computed(() => {
  const at = status.value > 1 ? props.detail?.submittedAt : undefined
  if (!at) return ''
  const d = new Date(at)
  return `${momentLabel(d)} 提交`
})
/** The student's note is what the teacher reads first, so a waiting submission quotes it on the card. */
const noteText = computed(() => status.value === 2 ? (props.detail?.submissionComments ?? '').trim() : '')
/** Comment-only work has no score, so the reviewed card shows the comment as its result. */
const reviewCommentText = computed(() => status.value === 3 && gradingType.value === 'CommentOnly' ? (props.detail?.reviewComments ?? '').trim() : '')
</script>

<style scoped>
/* A list row: the group surface draws the card and the hairlines between rows. The row lays itself out
   by its own width, so a tablet in portrait keeps the one-line desktop row like the student list does. */
.homework-card-shell { position: relative; min-width: 0; container: homework-row / inline-size; }

.homework-card {
  display: grid;
  grid-template-columns: auto minmax(0, 1fr) auto;
  grid-template-areas: "mark main trail";
  align-items: center;
  column-gap: 14px;
  width: 100%;
  min-height: 74px;
  padding: 15px 20px 15px 16px;
  position: relative;
  text-align: left;
  font: inherit;
  color: var(--color-text-primary);
  cursor: pointer;
  background: transparent;
  border: 0;
  border-radius: inherit;
  transition: background-color 0.2s var(--ease-out-quart);
  -webkit-tap-highlight-color: transparent;
}
.homework-card:focus-visible { z-index: 1; outline: 2px solid var(--color-brand); outline-offset: -2px; }
.homework-card:active { background: color-mix(in srgb, var(--color-surface-subtle) 70%, transparent); }

@media (hover: hover) {
  .homework-card:hover { background: color-mix(in srgb, var(--color-surface-subtle) 55%, transparent); }
  .homework-card:hover .hw-title { color: var(--color-brand); }
  .homework-card:hover .hw-link:not(.is-primary) { color: var(--color-brand); }
  .homework-card:hover .hw-link svg { transform: translateX(2px); }
  .homework-card:hover .hw-link.is-primary { background: color-mix(in srgb, var(--color-brand) 86%, black); }
}
@media (prefers-reduced-motion: reduce) {
  .homework-card, .hw-link, .hw-link svg { transition: none; }
}

/* Lead mark: the task's state as an icon seal, so a scan down the left edge reads the board. */
.hw-mark {
  grid-area: mark;
  display: grid;
  place-items: center;
  width: 42px;
  height: 42px;
  border-radius: 12px;
  background: var(--color-surface-subtle);
  color: var(--color-text-tertiary);
  box-shadow: inset 0 0 0 1px color-mix(in srgb, currentColor 14%, transparent);
}
.kind-pending .hw-mark { background: var(--color-accent-yellow-bg); color: var(--color-accent-yellow); }
.kind-submitted .hw-mark { background: var(--color-accent-blue-bg); color: var(--color-accent-blue); }
.kind-reviewed .hw-mark { background: var(--color-accent-green-bg); color: var(--color-accent-green); }
.kind-checkin .hw-mark { background: color-mix(in srgb, var(--color-brand) 9%, var(--color-surface-elevated)); color: var(--color-brand); }
.is-late .hw-mark { background: var(--color-accent-red-bg); color: var(--color-accent-red); }

.hw-main {
  grid-area: main;
  display: flex;
  flex-direction: column;
  gap: 5px;
  min-width: 0;
  /* Clips the separator dot that would otherwise lead a wrapped meta line. */
  overflow: hidden;
}

.hw-title {
  font-family: var(--font-display);
  font-size: 15.5px;
  font-weight: 600;
  line-height: 1.4;
  letter-spacing: 0.015em;
  overflow: hidden;
  text-overflow: ellipsis;
  white-space: nowrap;
  transition: color 0.2s var(--ease-out-quart);
}

/* Meta line: short facts separated by thin dots; pills sit next to each other without one. */
.hw-meta {
  display: flex;
  flex-wrap: wrap;
  align-items: center;
  gap: 4px 0;
  min-width: 0;
  margin-left: -15px;
  font-size: 12px;
  line-height: 20px;
  color: var(--color-text-tertiary);
}
.hw-meta > * { position: relative; display: inline-flex; align-items: center; margin-left: 15px; white-space: nowrap; }
.hw-meta > *::before {
  content: "";
  position: absolute;
  left: -9px;
  top: 50%;
  width: 3px;
  height: 3px;
  margin-top: -1.5px;
  border-radius: 50%;
  background: var(--color-border-hover);
}
.hw-meta > :first-child::before,
.hw-meta > .hw-pill + .hw-pill::before,
.hw-meta > .subject-pill + .hw-pill::before { display: none; }
.hw-meta > .hw-pill + .hw-pill,
.hw-meta > .subject-pill + .hw-pill { margin-left: 6px; }
/* The tail moves to the next line as one unit; it breaks inside only when it alone is wider than a line.
   Its items carry the spacing and dots themselves, so a line it starts hides the dot like any other line. */
.hw-meta > .hw-meta-tail { flex-wrap: wrap; row-gap: 4px; margin-left: 0; }
.hw-meta > .hw-meta-tail::before { display: none; }
.hw-meta-tail > * { position: relative; display: inline-flex; align-items: center; margin-left: 15px; }
.hw-meta-tail > *::before {
  content: "";
  position: absolute;
  left: -9px;
  top: 50%;
  width: 3px;
  height: 3px;
  margin-top: -1.5px;
  border-radius: 50%;
  background: var(--color-border-hover);
}
.hw-time { color: var(--color-text-muted); }

.subject-pill {
  height: 20px;
  padding: 0 7px;
  border: 1px solid transparent;
  border-radius: 6px;
  font-size: 11px;
  font-weight: 600;
}
.subject-pill.math { background: var(--color-accent-blue-bg); color: var(--color-accent-blue); border-color: var(--color-accent-blue-border); }
.subject-pill.chinese { background: var(--color-accent-yellow-bg); color: var(--color-accent-yellow); border-color: var(--color-accent-yellow-border); }
.subject-pill.english { background: var(--color-accent-green-bg); color: var(--color-accent-green); border-color: var(--color-accent-green-border); }
.subject-pill.physics { background: var(--color-accent-orange-bg); color: var(--color-accent-orange); border-color: var(--color-accent-orange-border); }
.subject-pill.chemistry { background: var(--color-accent-plum-bg); color: var(--color-accent-plum); border-color: var(--color-accent-plum-border); }
.subject-pill.biology { background: var(--color-accent-green-bg); color: var(--color-accent-green); border-color: var(--color-accent-green-border); }
.subject-pill.history { background: var(--color-accent-red-bg); color: var(--color-accent-red); border-color: var(--color-accent-red-border); }
.subject-pill.geography { background: var(--color-accent-blue-bg); color: var(--color-accent-blue); border-color: var(--color-accent-blue-border); }
.subject-pill.politics { background: var(--color-accent-violet-bg); color: var(--color-accent-violet); border-color: var(--color-accent-violet-border); }
.subject-pill.default { background: var(--color-surface-subtle); color: var(--color-text-secondary); border-color: var(--color-border); }

.hw-pill {
  gap: 5px;
  height: 20px;
  padding: 0 8px;
  border: 1px solid var(--color-border);
  border-radius: var(--radius-full);
  background: var(--color-surface);
  color: var(--color-text-secondary);
  font-size: 11px;
  font-weight: 600;
}
.hw-pill > i { width: 6px; height: 6px; border-radius: 50%; background: currentColor; }
.hw-pill.status-reviewed { border-color: var(--color-accent-green-border); background: var(--color-accent-green-bg); color: var(--color-accent-green); }
.hw-pill.status-pending { border-color: var(--color-accent-yellow-border); background: var(--color-accent-yellow-bg); color: var(--color-accent-yellow); }
.hw-pill.status-submitted { border-color: var(--color-accent-blue-border); background: var(--color-accent-blue-bg); color: var(--color-accent-blue); }
.hw-pill.status-checkin { border-color: color-mix(in srgb, var(--color-brand) 28%, transparent); background: color-mix(in srgb, var(--color-brand) 8%, var(--color-surface-elevated)); color: var(--color-brand); }
.hw-pill.warn { border-color: var(--color-accent-red-border); background: var(--color-accent-red-bg); color: var(--color-accent-red); }

.hw-deadline { gap: 4px; color: var(--color-text-secondary); font-variant-numeric: tabular-nums; }
.hw-deadline svg { flex: none; color: var(--color-text-muted); }
.hw-deadline.is-due-today,
.hw-deadline.is-due-today svg { color: var(--color-accent-yellow); font-weight: 600; }
.hw-deadline.is-overdue,
.hw-deadline.is-overdue svg { color: var(--color-accent-red); font-weight: 600; }
.hw-grading { color: var(--color-text-muted); }

/* The student's note (or the comment-only result): one quoted line under the meta. */
.hw-note {
  display: flex;
  align-items: center;
  gap: 7px;
  max-width: 100%;
  margin-top: 3px;
  padding: 4px 10px 4px 9px;
  align-self: flex-start;
  border-radius: 8px;
  background: var(--color-accent-blue-bg);
  color: var(--color-text-secondary);
  font-size: 12.5px;
  line-height: 1.45;
}
.hw-note svg { flex: none; color: var(--color-accent-blue); }
.hw-note.is-review { background: var(--color-accent-green-bg); }
.hw-note.is-review svg { color: var(--color-accent-green); }
.hw-note span { min-width: 0; overflow: hidden; text-overflow: ellipsis; white-space: nowrap; }

/* Trail: score, submission facts and the next step. */
.hw-trail {
  grid-area: trail;
  display: flex;
  align-items: center;
  justify-content: flex-end;
  gap: 18px;
  min-width: 0;
}

.hw-score { display: inline-flex; align-items: baseline; gap: 4px; white-space: nowrap; }
.hw-score b {
  font-family: var(--font-display);
  font-size: 26px;
  line-height: 1;
  font-weight: 600;
  color: var(--color-accent-green);
  font-variant-numeric: tabular-nums;
}
.hw-score small { font-size: 11.5px; color: var(--color-text-tertiary); }

/* A minimum-width column, so scores and actions line up down the list whatever the dates read. */
.hw-submission { display: flex; flex-direction: column; align-items: flex-end; gap: 2px; min-width: 120px; }
.hw-submission .meta { display: inline-flex; align-items: center; gap: 5px; font-size: 12px; color: var(--color-text-tertiary); white-space: nowrap; font-variant-numeric: tabular-nums; }
.hw-submission .meta svg { flex: none; color: var(--color-text-muted); }
.hw-score-note { font-size: 11.5px; color: var(--color-text-muted); white-space: nowrap; font-variant-numeric: tabular-nums; }

.hw-link {
  display: inline-flex;
  align-items: center;
  justify-content: flex-end;
  gap: 2px;
  min-width: 64px;
  font-size: 12.5px;
  font-weight: 500;
  color: var(--color-text-tertiary);
  white-space: nowrap;
  transition: color 0.2s var(--ease-out-quart), background-color 0.2s var(--ease-out-quart);
}
.hw-link svg { transition: transform 0.2s var(--ease-out-quart); }
/* Waiting submissions are the teacher's to-do: their action reads as a button. */
.hw-link.is-primary {
  height: 32px;
  padding: 0 10px 0 15px;
  border-radius: var(--radius-full);
  background: var(--color-brand);
  color: var(--color-surface-elevated);
  font-weight: 600;
  letter-spacing: 0.06em;
  box-shadow: 0 1px 2px color-mix(in srgb, var(--color-brand) 30%, transparent), inset 0 1px 0 rgba(255, 255, 255, 0.12);
}

/* 催一下 overlays the row, in the slot reserved left of 查看详情. */
.hw-nudge-slot { width: 92px; height: 28px; flex: none; }
.hw-nudge { position: absolute; top: 50%; right: 102px; transform: translateY(-50%); }

/* Check-in: this student's progress against the window. */
.hw-checkin { display: flex; flex-direction: column; align-items: flex-end; gap: 5px; }
.hw-sub-side { font-size: 12px; color: var(--color-text-secondary); white-space: nowrap; font-variant-numeric: tabular-nums; }
.hw-progress { display: flex; align-items: center; gap: 8px; }
.hw-meter { width: 120px; height: 6px; border-radius: var(--radius-full); background: var(--color-surface-subtle); overflow: hidden; }
.hw-meter i { display: block; height: 100%; border-radius: inherit; background: var(--color-brand); }
.hw-progress b { min-width: 32px; font-size: 12px; font-weight: 600; color: var(--color-text-secondary); text-align: right; font-variant-numeric: tabular-nums; white-space: nowrap; }

/* A narrow row keeps the image count and the action; the submission time is in the detail. */
@media (max-width: 479px) {
  .meta-time { display: none; }
  .hw-score + .hw-submission .meta { display: none; }
  .hw-score + .hw-submission .hw-score-note::before { content: none; }
}

/* A narrow row (a phone) drops the trail under the title so the meta keeps its width. */
@container homework-row (max-width: 639px) {
  .homework-card {
    grid-template-columns: auto minmax(0, 1fr);
    grid-template-areas: "mark main" "mark trail";
    align-items: start;
    row-gap: 10px;
    padding: 14px 14px 13px 12px;
    column-gap: 12px;
  }
  .hw-mark { width: 40px; height: 40px; border-radius: 11px; margin-top: 1px; }
  .hw-title { font-size: 15px; }
  .hw-meta { margin-left: -12px; font-size: 11.5px; }
  .hw-meta > *,
  .hw-meta-tail > * { margin-left: 12px; }
  .hw-meta > *::before,
  .hw-meta-tail > *::before { left: -7.5px; }
  .hw-meta > .hw-meta-tail { margin-left: 0; }
  .hw-trail { justify-content: flex-start; gap: 12px; min-height: 28px; }
  .hw-trail > .hw-link { margin-left: auto; }
  /* Under the title there is width to spare, so the submission facts run on one line. */
  .hw-submission { flex-direction: row; align-items: center; gap: 0; min-width: 0; overflow: hidden; }
  .hw-submission > .hw-score-note::before { content: "·"; margin: 0 5px 0 4px; }
  .hw-link { flex: none; }
  .hw-checkin { flex: 1; align-items: stretch; }
  .hw-meter { flex: 1; width: auto; }
  .hw-score b { font-size: 22px; }
  .hw-nudge { top: auto; bottom: 13px; right: 90px; transform: none; }
  .hw-nudge-slot { order: 9; margin-left: auto; }
  .hw-nudge-slot + .hw-link { margin-left: 0; order: 10; }
}
</style>
