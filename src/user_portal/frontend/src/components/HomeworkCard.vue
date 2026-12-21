<template>
  <!-- One row of the homework list: subject mark · title with a single meta line · the next step. -->
  <button type="button" class="homework-card" :class="[`kind-${cardKind}`, { 'is-overdue': overdue }]" @click="handleClick">
    <span class="hw-mark" :class="getSubjectClass(subjectName)" :aria-hidden="subjectName ? undefined : 'true'">{{ subjectName || '作业' }}</span>

    <span class="hw-main">
      <span class="hw-title">{{ item.title || '未命名作业' }}</span>

      <!-- 打卡任务 -->
      <span v-if="item.homeworkType === 'PeriodicCheckIn'" class="hw-meta">
        <span class="hw-pill checkin-badge">打卡任务</span>
        <span v-if="windowText" class="hw-meta-item">{{ windowText }}</span>
        <span v-if="checkedToday || inWindowToday" class="hw-meta-item">每天传一张照片</span>
        <!-- The last fact and the 布置 time wrap as one unit, so a wrapped line never holds the date alone. -->
        <span class="hw-meta-tail">
          <span v-if="!checkedToday && !inWindowToday" class="hw-meta-item">每天传一张照片</span>
          <span v-if="checkedToday" class="hw-pill ok">今天已打卡</span>
          <span v-else-if="inWindowToday" class="hw-pill warn">今天待打卡</span>
          <span class="hw-meta-item hw-time">{{ headTime }}</span>
        </span>
      </span>

      <!-- 普通作业 -->
      <span v-else class="hw-meta">
        <span class="hw-status" :class="`status-${statusKey}`"><i aria-hidden="true"></i>{{ statusLabel }}<template v-if="imageCount"> · {{ imageCount }} 张图片</template></span>
        <span v-if="!scoreText" class="hw-pill grading-badge" :aria-label="`批阅方式：${gradingText}`">{{ gradingText }}</span>
        <span class="hw-meta-tail">
          <span v-if="item.status === 1" class="hw-meta-item hw-deadline" :class="{ 'is-soon': dueSoon }">{{ deadlineText }}</span>
          <span v-if="overdue" class="hw-pill late">已过截止</span>
          <span v-if="reviewedText" class="hw-meta-item">{{ reviewedText }}</span>
          <span class="hw-meta-item hw-time">{{ headTime }}</span>
        </span>
      </span>
    </span>

    <span class="hw-trail">
      <template v-if="item.homeworkType === 'PeriodicCheckIn'">
        <span v-if="calendar" class="checkin-week" aria-hidden="true">
          <span v-for="day in weekDays" :key="day.iso" class="checkin-day">
            <span class="wd">{{ day.weekday }}</span>
            <span class="d" :class="day.state">{{ day.date }}</span>
          </span>
        </span>
        <span class="checkin-foot">
          <span v-if="calendar" class="meta">已打卡 <b>{{ checkedDays }}</b> / {{ calendar.requiredDays }} 天</span>
          <span class="hw-link">查看日历 <ChevronIcon /></span>
        </span>
      </template>
      <span v-else-if="item.status === 1" class="hw-cta">去提交 <ChevronIcon /></span>
      <template v-else>
        <span v-if="scoreText" class="hw-score">
          <b>{{ scoreText }}</b>
          <small>{{ scoreUnit }}</small>
        </span>
        <span class="hw-link"><span class="hw-link-text">查看详情</span> <ChevronIcon /></span>
      </template>
    </span>
  </button>
</template>

<script setup lang="ts">
import { computed, h } from 'vue'
import type { CalendarViewModel, HomeworkDetailView, HomeworkView } from '@/composables/useHomework'
import { getSubjectClass } from '@/utils/record'
import { clockLabel, dayLabel } from '@shared/utils/dateTime'

const props = defineProps<{
  item: HomeworkView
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
  const map: Record<number, string> = { 1: '待提交', 2: '已提交', 3: '已批阅' }
  return map[props.item.status] || '待提交'
})

const cardKind = computed(() => {
  if (props.item.homeworkType === 'PeriodicCheckIn') return 'checkin'
  return statusKey.value
})

const pad = (n: number) => String(n).padStart(2, '0')
const ymd = (d: Date) => `${d.getFullYear()}-${pad(d.getMonth() + 1)}-${pad(d.getDate())}`
const startOfDay = (d: Date) => new Date(d.getFullYear(), d.getMonth(), d.getDate())
const parseDay = (iso: string) => {
  const [y, m, d] = iso.slice(0, 10).split('-').map(Number)
  return new Date(y, m - 1, d)
}

const windowText = computed(() => {
  if (props.item.homeworkType === 'PeriodicCheckIn' && props.calendar?.windowStart && props.calendar.windowEnd) {
    const start = parseDay(props.calendar.windowStart), end = parseDay(props.calendar.windowEnd)
    return `${start.getMonth() + 1}月${start.getDate()}日 — ${end.getMonth() + 1}月${end.getDate()}日`
  }
  return ''
})
const headTime = computed(() => {
  const assignedAt = props.item.assignedAt || props.item.createdAt
  return assignedAt ? `${dayLabel(new Date(assignedAt))} 布置` : ''
})

const deadlineText = computed(() => {
  if (!props.item.deadline) return '不限截止'
  const date = new Date(props.item.deadline)
  return `截止 ${dayLabel(date)} ${clockLabel(date)}`
})

const dueSoon = computed(() => {
  if (!props.item.deadline || props.item.status !== 1) return false
  const left = new Date(props.item.deadline).getTime() - Date.now()
  return left > 0 && left < 36 * 3600e3
})

const overdue = computed(() => !!props.item.deadline && props.item.status !== 3 && new Date(props.item.deadline).getTime() < Date.now())

const gradingType = computed(() => props.item.gradingType ?? 'Points')
const gradingText = computed(() => {
  if (gradingType.value === 'Percentage') return '正确率'
  if (gradingType.value === 'CommentOnly') return '不计分'
  return `${props.item.maxScore ?? 100} 分制`
})

const scoreText = computed(() => {
  if (props.item.status !== 3 || !props.detail || gradingType.value === 'CommentOnly') return ''
  const value = props.detail.gradeValue ?? props.detail.score
  if (value === undefined || value === null) return ''
  return gradingType.value === 'Percentage' ? `${value}%` : String(value)
})
const scoreUnit = computed(() => gradingType.value === 'Percentage' ? '正确率' : `/ ${props.item.maxScore ?? 100} 分`)
const reviewedText = computed(() => props.detail?.reviewedAt ? `${dayLabel(new Date(props.detail.reviewedAt))} 批阅` : '')

const imageCount = computed(() => new Set(props.detail?.imagePaths ?? []).size)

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
/* A list row, not a tile: the group container draws the surface and the hairlines between rows. */
.homework-card {
  display: grid;
  grid-template-columns: auto minmax(0, 1fr) auto;
  grid-template-areas: "mark main trail";
  align-items: center;
  column-gap: 14px;
  width: 100%;
  min-height: 72px;
  padding: 14px 18px 14px 16px;
  position: relative;
  text-align: left;
  font: inherit;
  color: var(--color-text-primary);
  cursor: pointer;
  background: transparent;
  border: 0;
  border-radius: 0;
  transition: background-color 0.2s var(--ease-out-quart);
  -webkit-tap-highlight-color: transparent;
}

.homework-card:focus-visible {
  z-index: 1;
  outline: 2px solid var(--color-brand);
  outline-offset: -2px;
  border-radius: inherit;
}

.homework-card:active { background: color-mix(in srgb, var(--color-surface-subtle) 70%, transparent); }

@media (hover: hover) {
  .homework-card:hover { background: color-mix(in srgb, var(--color-surface-subtle) 55%, transparent); }
  .homework-card:hover .hw-title { color: var(--color-brand); }
  .homework-card:hover .hw-link { color: var(--color-brand); }
  .homework-card:hover .hw-link svg { transform: translateX(2px); }
  .homework-card:hover .hw-cta { background: color-mix(in srgb, var(--color-brand) 86%, black); }
  .homework-card:hover .hw-cta svg { transform: translateX(2px); }
}

/* Subject mark: the subject name set in a small tinted seal, the row's only colour cue besides status. */
.hw-mark {
  grid-area: mark;
  display: grid;
  place-items: center;
  width: 44px;
  height: 44px;
  border-radius: 12px;
  font-family: var(--font-display);
  font-size: 13px;
  font-weight: 600;
  letter-spacing: 0.04em;
  white-space: nowrap;
  box-shadow: inset 0 0 0 1px color-mix(in srgb, currentColor 14%, transparent);
}
.hw-mark.math { background: var(--color-accent-blue-bg); color: var(--color-accent-blue); }
.hw-mark.chinese { background: var(--color-accent-red-bg); color: var(--color-accent-red); }
.hw-mark.english { background: color-mix(in srgb, var(--color-brand) 9%, var(--color-surface-elevated)); color: var(--color-brand); }
.hw-mark.physics { background: var(--color-accent-orange-bg); color: var(--color-accent-orange); }
.hw-mark.chemistry { background: var(--color-accent-green-bg); color: var(--color-accent-green); }
.hw-mark.biology { background: var(--color-accent-green-bg); color: var(--color-accent-green); }
.hw-mark.history { background: var(--color-accent-yellow-bg); color: var(--color-accent-yellow); }
.hw-mark.geography { background: var(--color-accent-blue-bg); color: var(--color-accent-blue); }
.hw-mark.politics { background: var(--color-accent-red-bg); color: var(--color-accent-red); }
.hw-mark.default { background: var(--color-surface-subtle); color: var(--color-text-secondary); }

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

/* Meta line: short facts separated by thin dots, wrapping cleanly on narrow screens. */
.hw-meta {
  display: flex;
  flex-wrap: wrap;
  align-items: center;
  gap: 4px 0;
  min-width: 0;
  font-size: 12px;
  line-height: 18px;
  color: var(--color-text-tertiary);
}
.hw-meta > * { display: inline-flex; align-items: center; white-space: nowrap; }
.hw-meta { margin-left: -15px; }
.hw-meta > * { position: relative; margin-left: 15px; }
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
/* Pills sit next to the fact they qualify without a dot between them. */
.hw-meta > :first-child::before { display: none; }
.hw-meta-tail > .hw-pill.late::before,
.hw-meta > .hw-pill + .hw-pill::before { display: none; }
.hw-time { color: var(--color-text-muted); }

.hw-deadline.is-soon { color: var(--color-accent-yellow); font-weight: 600; }

.hw-status { gap: 6px; font-weight: 600; color: var(--color-text-secondary); }
.hw-status i { width: 7px; height: 7px; border-radius: 50%; background: currentColor; box-shadow: 0 0 0 3px color-mix(in srgb, currentColor 16%, transparent); }
.hw-status.status-pending { color: var(--color-accent-yellow); }
.hw-status.status-submitted { color: var(--color-accent-blue); }
.hw-status.status-reviewed { color: var(--color-accent-green); }

.hw-pill {
  height: 20px;
  padding: 0 7px;
  border: 1px solid var(--color-border);
  border-radius: 6px;
  background: var(--color-surface);
  color: var(--color-text-secondary);
  font-size: 11px;
  font-weight: 500;
  line-height: 18px;
}
.hw-pill.ok { border-color: var(--color-accent-green-border); background: var(--color-accent-green-bg); color: var(--color-accent-green); }
.hw-pill.warn { border-color: var(--color-accent-yellow-border); background: var(--color-accent-yellow-bg); color: var(--color-accent-yellow); font-weight: 600; }
.hw-pill.late { border-color: color-mix(in srgb, var(--color-accent-red) 28%, transparent); background: var(--color-accent-red-bg); color: var(--color-accent-red); font-weight: 600; }
.hw-pill.checkin-badge { border-color: color-mix(in srgb, var(--color-brand) 26%, transparent); background: color-mix(in srgb, var(--color-brand) 7%, var(--color-surface-elevated)); color: var(--color-brand); font-weight: 600; }

/* Trail: the one next step for this row. */
.hw-trail {
  grid-area: trail;
  display: flex;
  align-items: center;
  justify-content: flex-end;
  gap: 16px;
  min-width: 0;
}

.hw-cta {
  display: inline-flex;
  align-items: center;
  gap: 2px;
  height: 32px;
  padding: 0 10px 0 15px;
  border-radius: var(--radius-full);
  background: var(--color-brand);
  color: var(--color-surface-elevated);
  font-size: 12.5px;
  font-weight: 600;
  letter-spacing: 0.06em;
  white-space: nowrap;
  box-shadow: 0 1px 2px color-mix(in srgb, var(--color-brand) 30%, transparent), inset 0 1px 0 rgba(255, 255, 255, 0.12);
  transition: background-color 0.2s var(--ease-out-quart);
}
.is-overdue .hw-cta { background: var(--color-accent-red); box-shadow: 0 1px 2px color-mix(in srgb, var(--color-accent-red) 30%, transparent); }
@media (hover: hover) {
  .homework-card.is-overdue:hover .hw-cta { background: color-mix(in srgb, var(--color-accent-red) 86%, black); }
}

.hw-link {
  display: inline-flex;
  align-items: center;
  gap: 2px;
  font-size: 12px;
  color: var(--color-text-tertiary);
  white-space: nowrap;
  transition: color 0.2s var(--ease-out-quart);
}
.hw-link svg, .hw-cta svg { transition: transform 0.2s var(--ease-out-quart); }

.hw-score {
  display: inline-flex;
  align-items: baseline;
  gap: 4px;
  white-space: nowrap;
}
.hw-score b {
  font-family: var(--font-display);
  font-size: 26px;
  line-height: 1;
  font-weight: 600;
  font-variant-numeric: tabular-nums;
  color: var(--color-brand);
}
.hw-score small { font-size: 11.5px; color: var(--color-text-tertiary); }

/* Check-in: the seven days ending today, beside the running count. */
.checkin-week {
  display: grid;
  grid-template-columns: repeat(7, 24px);
  gap: 4px;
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
  line-height: 1;
  color: var(--color-text-muted);
}
.checkin-day .d {
  width: 100%;
  height: 24px;
  display: grid;
  place-items: center;
  border: 1px solid var(--color-border);
  border-radius: 7px;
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
.checkin-foot {
  display: flex;
  flex-direction: column;
  align-items: flex-end;
  gap: 4px;
}
.checkin-foot .meta { font-size: 11.5px; color: var(--color-text-tertiary); white-space: nowrap; }
.checkin-foot .meta b { font-family: var(--font-mono); font-weight: 600; color: var(--color-text-primary); }

/* 明窗 from 900px: the homework list is a grid of cards (HomeworkList), so each card stacks its next
   step under the title, on a hairline at the card's foot. */
@media (min-width: 900px) {
  :root[data-skin="mingchuang"] .homework-card {
    grid-template-columns: auto minmax(0, 1fr);
    grid-template-areas: "mark main" "trail trail";
    align-items: start;
    row-gap: 14px;
    padding: 18px 18px 14px;
  }
  :root[data-skin="mingchuang"] .hw-trail {
    padding-top: 12px;
    border-top: 1px solid var(--color-border-subtle);
  }
  :root[data-skin="mingchuang"] .kind-checkin .hw-trail { justify-content: space-between; }
  :root[data-skin="mingchuang"] .hw-cta { border-radius: 10px; padding: 0 12px 0 14px; }
}

/* Phones: the mark shrinks, check-in days drop to their own line and the detail link keeps only its arrow. */
@media (max-width: 767px) {
  .homework-card {
    column-gap: 12px;
    min-height: 68px;
    padding: 13px 14px 13px 12px;
  }
  .hw-mark { width: 40px; height: 40px; border-radius: 11px; font-size: 12px; align-self: start; margin-top: 1px; }
  .hw-title { font-size: 15px; }
  .hw-meta { font-size: 11.5px; }
  .hw-meta { margin-left: -12px; }
  .hw-meta > *,
  .hw-meta-tail > * { margin-left: 12px; }
  .hw-meta > *::before,
  .hw-meta-tail > *::before { left: -7.5px; }
  .hw-meta > .hw-meta-tail { margin-left: 0; }
  .hw-trail { gap: 10px; }
  .hw-score b { font-size: 22px; }
  .hw-score small { font-size: 10.5px; }
  .hw-link-text { position: absolute; width: 1px; height: 1px; overflow: hidden; clip: rect(0 0 0 0); white-space: nowrap; }
  .hw-cta { height: 30px; padding: 0 8px 0 12px; font-size: 12px; letter-spacing: 0.04em; }

  .homework-card.kind-checkin {
    grid-template-columns: auto minmax(0, 1fr);
    grid-template-areas: "mark main" "mark trail";
    row-gap: 10px;
  }
  .kind-checkin .hw-trail { justify-content: space-between; gap: 8px; }
  .kind-checkin .checkin-week { grid-template-columns: repeat(7, minmax(0, 26px)); gap: 3px; }
  .kind-checkin .checkin-foot { gap: 2px; }
}
</style>
