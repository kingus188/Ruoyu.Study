<template>
  <div class="checkin-calendar" :aria-busy="loading">
    <p v-if="error" class="ip-alert" role="alert">{{ error }} <button type="button" :disabled="loading" @click="emit('retry')">重试</button></p>

    <template v-else>
      <!-- Where the student stands: the share of days done, today's state and what is left. -->
      <div v-if="view" class="cal-summary" :class="`tone-${summary.tone}`">
        <span class="cal-ring" role="img" :aria-label="`已打卡 ${checkedDays} 天，共 ${requiredDays} 天`">
          <svg viewBox="0 0 48 48" aria-hidden="true">
            <circle class="ring-track" cx="24" cy="24" r="20" />
            <!-- A round cap would still draw a dot at zero days. -->
            <circle v-if="checkedDays" class="ring-value" cx="24" cy="24" r="20" :stroke-dasharray="`${ringLength} ${RING}`" />
          </svg>
          <span class="ring-label" aria-hidden="true"><b>{{ checkedDays }}</b><small>/{{ requiredDays }}</small></span>
        </span>
        <span class="cal-status">
          <strong>{{ summary.title }}</strong>
          <span class="cal-facts">
            <span v-for="fact in summary.facts" :key="fact" class="cal-fact">{{ fact }}</span>
          </span>
        </span>
        <span v-if="$slots.action" class="cal-action"><slot name="action" /></span>
      </div>
      <div v-else class="cal-summary is-loading" aria-hidden="true">
        <span class="cal-ring"></span>
        <span class="cal-status"><span class="sk-line"></span><span class="sk-line is-short"></span></span>
      </div>

      <div class="cal-weekdays" aria-hidden="true"><span v-for="d in weekdays" :key="d">{{ d }}</span></div>
      <div class="cal-days" :class="{ 'is-loading': !view }">
        <template v-if="view">
          <span v-for="index in leadingBlanks" :key="`blank-${index}`" class="cal-day is-placeholder" aria-hidden="true"></span>
          <button
            v-for="cell in cells"
            :key="cell.date"
            type="button"
            class="cal-day"
            :class="[`is-${cell.state}`, { 'is-today': cell.isToday, 'join-prev': cell.joinPrev, 'join-next': cell.joinNext }]"
            :disabled="!cell.clickable"
            :aria-label="cell.label"
            :title="cell.hint || undefined"
            @click="onDayClick(cell)"
          >
            <span v-if="cell.month" class="cal-month" aria-hidden="true">{{ cell.month }}</span>
            <span class="cal-num" aria-hidden="true">{{ cell.isToday ? '今' : cell.day }}</span>
            <span class="cal-mark" aria-hidden="true"><template v-if="cell.state === 'done' && cell.imageCount > 0">{{ cell.imageCount }} 张</template></span>
          </button>
        </template>
        <span v-for="n in 14" v-else :key="`loading-${n}`" class="cal-day" aria-hidden="true"></span>
      </div>

      <div v-if="view" class="cal-foot">
        <span class="cal-legend" aria-hidden="true">
          <span class="legend-item"><i class="legend-dot is-done"></i>已打卡</span>
          <span class="legend-item"><i class="legend-dot is-missed"></i>漏打</span>
          <span class="legend-item"><i class="legend-dot is-today"></i>今天</span>
          <span class="legend-item"><i class="legend-dot is-upcoming"></i>未开始</span>
        </span>
        <span v-if="hasPhotos" class="cal-hint">点已打卡的日子查看照片</span>
      </div>
    </template>
  </div>
</template>

<script setup lang="ts">
// The check-in task calendar both portals show: a summary of where the student stands and one row per
// week of the task window. The portal reads the calendar; this component only draws it.
import { computed } from 'vue'

export interface CheckInDay {
  date: string
  status: 'absent' | 'submitted'
  imageCount: number
  imagePaths: string[]
}

export interface CheckInCalendarView {
  requiredDays: number
  windowStart?: string
  windowEnd?: string
  submissions: CheckInDay[]
}

const props = withDefaults(defineProps<{
  view: CheckInCalendarView | null
  loading?: boolean
  error?: string
  /** The student opens today to check in; a teacher only looks. */
  viewer?: 'student' | 'teacher'
  /** Local "YYYY-MM-DD"; the portal refreshes it on every read so a page left open past midnight moves on. */
  today: string
}>(), { loading: false, error: '', viewer: 'student' })

const emit = defineEmits<{
  'day-click': [day: CheckInDay]
  retry: []
}>()

const weekdays = ['一', '二', '三', '四', '五', '六', '日']
const weekdayNames = ['周一', '周二', '周三', '周四', '周五', '周六', '周日']
// A window is at most a few months; this bound only stops malformed dates from drawing years of cells.
const MAX_DAYS = 400

const pad = (n: number) => String(n).padStart(2, '0')
const ymd = (date: Date) => `${date.getFullYear()}-${pad(date.getMonth() + 1)}-${pad(date.getDate())}`
const parseDay = (value?: string) => {
  const [y, m, d] = (value ?? '').slice(0, 10).split('-').map(Number)
  return y && m && d ? new Date(y, m - 1, d) : null
}
/** Monday-first weekday index (Mon=0..Sun=6), in local time so the date never shifts. */
const mondayWeekdayIndex = (date: string) => ((parseDay(date)?.getDay() ?? 1) + 6) % 7
const monthDay = (date: string) => `${Number(date.slice(5, 7))}月${Number(date.slice(8, 10))}日`

/** Every day of the window; a day the read leaves out was not checked in. */
const days = computed<CheckInDay[]>(() => {
  const recorded = props.view?.submissions ?? []
  const byDate = new Map(recorded.map(day => [day.date.slice(0, 10), day]))
  const first = parseDay(props.view?.windowStart) ?? parseDay(recorded[0]?.date)
  const last = parseDay(props.view?.windowEnd) ?? parseDay(recorded[recorded.length - 1]?.date)
  if (!first || !last || last < first) return recorded.map(day => ({ ...day, date: day.date.slice(0, 10) }))
  const result: CheckInDay[] = []
  for (let cursor = first; cursor <= last && result.length < MAX_DAYS; cursor = new Date(cursor.getFullYear(), cursor.getMonth(), cursor.getDate() + 1)) {
    const date = ymd(cursor), day = byDate.get(date)
    result.push(day ? { ...day, date, imagePaths: day.imagePaths ?? [] } : { date, status: 'absent', imageCount: 0, imagePaths: [] })
  }
  return result
})

const requiredDays = computed(() => props.view?.requiredDays || days.value.length)
const checkedDays = computed(() => days.value.filter(d => d.status === 'submitted').length)
const hasPhotos = computed(() => days.value.some(d => d.status === 'submitted' && d.imagePaths.length > 0))

/** done: checked in; open: today without a check-in yet; missed: a past day without one; upcoming: not reached. */
type CellState = 'done' | 'open' | 'missed' | 'upcoming'
const stateOf = (day: CheckInDay): CellState => {
  if (day.status === 'submitted') return 'done'
  if (day.date === props.today) return 'open'
  return day.date < props.today ? 'missed' : 'upcoming'
}

const leadingBlanks = computed(() => days.value.length ? mondayWeekdayIndex(days.value[0].date) : 0)

interface CalendarCell extends CheckInDay {
  state: CellState
  isToday: boolean
  day: number
  /** Marks the 1st when the window runs into a new month. */
  month: string
  joinPrev: boolean
  joinNext: boolean
  clickable: boolean
  label: string
  hint: string
}

const cells = computed<CalendarCell[]>(() => {
  const teacher = props.viewer === 'teacher'
  const states = days.value.map(stateOf)
  return days.value.map((d, i) => {
    const state = states[i]
    const column = (leadingBlanks.value + i) % 7
    const day = Number(d.date.slice(8, 10)) || 0
    const isToday = d.date === props.today
    const photos = d.imagePaths.length > 0
    // A day with photos opens them; the student also opens today to check in.
    const clickable = (state === 'done' && photos) || (state === 'open' && !teacher)
    const when = `${isToday ? '今天 ' : ''}${monthDay(d.date)} ${weekdayNames[mondayWeekdayIndex(d.date)]}`
    const what = {
      done: photos ? `已打卡，${d.imagePaths.length} 张照片，查看照片` : '已打卡',
      open: teacher ? '还没打卡' : '还没打卡，点击签到',
      missed: '漏打',
      upcoming: '未开始',
    }[state]
    return {
      ...d,
      state,
      isToday,
      day,
      month: day === 1 && i > 0 ? `${Number(d.date.slice(5, 7))}月` : '',
      // Consecutive days in one week row read as one streak.
      joinPrev: state === 'done' && column > 0 && states[i - 1] === 'done',
      joinNext: state === 'done' && column < 6 && states[i + 1] === 'done',
      clickable,
      label: `${when}，${what}`,
      hint: state === 'done' && photos ? '查看当天打卡照片' : clickable ? '今日签到' : '',
    }
  })
})

/** Days done in a row up to today, or up to yesterday while today is still open. */
const streak = computed(() => {
  const all = cells.value
  let i = all.findIndex(c => c.isToday)
  if (i < 0) return 0
  if (all[i].state !== 'done') i -= 1
  let count = 0
  while (i >= 0 && all[i].state === 'done') { count += 1; i -= 1 }
  return count
})

const summary = computed(() => {
  const all = cells.value
  const missed = all.filter(c => c.state === 'missed').length
  const upcoming = all.filter(c => c.state === 'upcoming').length
  const today = all.find(c => c.isToday)
  const facts: string[] = []
  const start = all[0]?.date ?? ''
  if (!today && start > props.today) {
    return { tone: 'idle', title: `${monthDay(start)}开始打卡`, facts: [`共 ${requiredDays.value} 天`] }
  }
  if (!today) {
    const rate = requiredDays.value ? Math.round(checkedDays.value / requiredDays.value * 100) : 0
    const complete = checkedDays.value >= requiredDays.value
    if (missed) facts.push(`漏打 ${missed} 天`)
    facts.push(`完成率 ${rate}%`)
    return { tone: complete ? 'done' : 'idle', title: complete ? '全部打卡完成' : '打卡已结束', facts }
  }
  if (streak.value > 1) facts.push(`连续 ${streak.value} 天`)
  if (missed) facts.push(`漏打 ${missed} 天`)
  facts.push(upcoming ? `还剩 ${upcoming} 天` : '今天是最后一天')
  return today.state === 'done'
    ? { tone: 'done', title: '今天已打卡', facts }
    : { tone: 'today', title: '今天还没打卡', facts }
})

const RING = 2 * Math.PI * 20
const ringLength = computed(() => requiredDays.value ? Math.min(1, checkedDays.value / requiredDays.value) * RING : 0)

const onDayClick = (cell: CalendarCell) => {
  if (!cell.clickable) return
  emit('day-click', { date: cell.date, status: cell.status, imageCount: cell.imageCount, imagePaths: cell.imagePaths })
}

defineExpose({ days, cells, summary })
</script>

<style scoped>
.checkin-calendar {
  display: flex;
  flex-direction: column;
  gap: 12px;
  container-type: inline-size;
}

/* Summary: a progress ring beside today's state and the counts that matter. */
.cal-summary {
  display: flex;
  align-items: center;
  gap: 14px;
  padding: 12px 16px 12px 12px;
  border: 1px solid var(--color-border-subtle);
  border-radius: var(--radius-lg);
  background: var(--color-surface-elevated);
}
.cal-ring {
  position: relative;
  flex: none;
  width: 56px;
  height: 56px;
  border-radius: var(--radius-full);
}
.cal-ring svg { width: 100%; height: 100%; transform: rotate(-90deg); }
.ring-track { fill: none; stroke: var(--color-surface-subtle); stroke-width: 5; }
.ring-value {
  fill: none;
  stroke: var(--color-accent-green);
  stroke-width: 5;
  stroke-linecap: round;
  transition: stroke-dasharray 0.6s var(--ease-out-quart);
}
.ring-label {
  position: absolute;
  inset: 0;
  display: flex;
  flex-direction: column;
  align-items: center;
  justify-content: center;
  gap: 2px;
  font-variant-numeric: tabular-nums;
  color: var(--color-text-primary);
}
.ring-label b { font-size: 16px; font-weight: 700; line-height: 1; }
.ring-label small { font-size: 9.5px; line-height: 1; color: var(--color-text-tertiary); }
.cal-status { display: flex; flex-direction: column; gap: 6px; min-width: 0; }
.cal-status strong { font-size: 15.5px; font-weight: 600; color: var(--color-text-primary); }
.tone-today .cal-status strong { color: var(--color-brand); }
.tone-done .cal-status strong { color: var(--color-accent-green); }
.cal-facts { display: flex; flex-wrap: wrap; gap: 6px; }
.cal-fact {
  padding: 2px 9px;
  border-radius: var(--radius-full);
  background: var(--color-surface-subtle);
  color: var(--color-text-secondary);
  font-size: 12px;
  line-height: 1.6;
  white-space: nowrap;
}
.cal-action { flex: none; margin-left: auto; align-self: center; }
.cal-summary.is-loading .cal-ring { background: var(--color-surface-subtle); }
.sk-line { display: block; width: 120px; height: 12px; border-radius: var(--radius-full); background: var(--color-surface-subtle); }
.sk-line.is-short { width: 180px; height: 10px; }

/* Grid: Monday first, one row per week. */
.cal-weekdays, .cal-days {
  display: grid;
  grid-template-columns: repeat(7, minmax(0, 1fr));
  column-gap: 6px;
}
.cal-days { row-gap: 6px; }
.cal-weekdays span { padding: 2px 0; text-align: center; font-size: 12px; color: var(--color-text-tertiary); }

.cal-day {
  position: relative;
  display: flex;
  flex-direction: column;
  align-items: center;
  justify-content: center;
  gap: 3px;
  height: 48px;
  min-width: 0;
  padding: 0;
  border: 0;
  border-radius: 12px;
  background: transparent;
  color: var(--color-text-secondary);
  font: inherit;
  cursor: default;
}
.cal-day.is-placeholder { visibility: hidden; }
.cal-num { font-variant-numeric: tabular-nums; font-size: 14px; line-height: 1; }
.cal-mark { display: block; min-height: 4px; font-size: 10px; line-height: 1; white-space: nowrap; }
.cal-month {
  position: absolute;
  top: 4px;
  left: 6px;
  font-size: 9.5px;
  line-height: 1;
  color: var(--color-text-tertiary);
}

.cal-day.is-done { background: var(--color-accent-green-bg); color: var(--color-brand); }
.cal-day.is-done:enabled { cursor: pointer; }
.cal-day.is-done .cal-num { font-weight: 700; }
.cal-day.is-done .cal-mark { color: var(--color-accent-green); }
.cal-day.is-done .cal-mark:empty { width: 8px; height: 4px; min-height: 0; margin-top: 1px; border: solid var(--color-accent-green); border-width: 0 0 2px 2px; transform: rotate(-45deg); }
.cal-day.join-next { border-top-right-radius: 0; border-bottom-right-radius: 0; }
.cal-day.join-prev { border-top-left-radius: 0; border-bottom-left-radius: 0; }
.cal-day.join-next::after { content: ''; position: absolute; top: 0; right: -6px; bottom: 0; width: 6px; background: var(--color-accent-green-bg); }

.cal-day.is-missed { background: var(--color-surface-subtle); }
.cal-day.is-missed .cal-mark { width: 8px; height: 2px; min-height: 0; margin-block: 1px; border-radius: 1px; background: var(--color-accent-red); opacity: 0.55; }

.cal-day.is-upcoming { box-shadow: inset 0 0 0 1px var(--color-border-subtle); color: var(--color-text-tertiary); }

.cal-day.is-today { box-shadow: inset 0 0 0 2px var(--color-brand); }
.cal-day.is-today .cal-num { font-family: inherit; font-weight: 700; color: var(--color-brand); }
.cal-day.is-today:enabled { cursor: pointer; }
.cal-day.is-today:not(.is-done) { background: var(--color-surface-elevated); }
.cal-day.is-today:not(.is-done) .cal-mark {
  width: 6px;
  height: 6px;
  min-height: 0;
  border-radius: var(--radius-full);
  background: var(--color-brand);
  animation: today-pulse 2s var(--ease-in-out-quart) infinite;
}

@media (hover: hover) {
  .cal-day.is-done:enabled:hover { background: color-mix(in srgb, var(--color-accent-green) 22%, var(--color-accent-green-bg)); }
  .cal-day.is-done.join-next:enabled:hover::after { background: var(--color-accent-green-bg); }
  .cal-day.is-today:not(.is-done):enabled:hover { background: color-mix(in srgb, var(--color-brand) 8%, var(--color-surface-elevated)); }
}
.cal-day:focus-visible { outline: 2px solid var(--color-brand); outline-offset: 2px; z-index: 1; }

.cal-days.is-loading .cal-day {
  background: linear-gradient(90deg, var(--color-surface-subtle) 0%, color-mix(in srgb, var(--color-surface-subtle) 40%, transparent) 50%, var(--color-surface-subtle) 100%);
  background-size: 200% 100%;
  animation: day-loading 1.4s linear infinite;
}

.cal-foot {
  display: flex;
  flex-wrap: wrap;
  align-items: center;
  justify-content: space-between;
  gap: 6px 16px;
  padding-top: 10px;
  border-top: 1px solid var(--color-border-subtle);
  font-size: 12px;
  color: var(--color-text-secondary);
}
.cal-legend { display: flex; flex-wrap: wrap; gap: 6px 14px; }
.legend-item { display: inline-flex; align-items: center; gap: 6px; }
.legend-dot { width: 14px; height: 14px; border-radius: 5px; }
.legend-dot.is-done { background: var(--color-accent-green-bg); box-shadow: inset 0 0 0 1px var(--color-accent-green-border); }
.legend-dot.is-missed { background: var(--color-surface-subtle); box-shadow: inset 0 0 0 1px var(--color-border); }
.legend-dot.is-today { box-shadow: inset 0 0 0 2px var(--color-brand); }
.legend-dot.is-upcoming { box-shadow: inset 0 0 0 1px var(--color-border-subtle); }
.cal-hint { color: var(--color-text-tertiary); }

@keyframes today-pulse { 0%, 100% { opacity: 1; } 50% { opacity: 0.35; } }
@keyframes day-loading { from { background-position: 100% 0; } to { background-position: -100% 0; } }

@container (max-width: 420px) {
  .cal-weekdays, .cal-days { column-gap: 4px; }
  .cal-days { row-gap: 4px; }
  .cal-day { height: 44px; border-radius: 10px; }
  .cal-day.join-next::after { right: -4px; width: 4px; }
  .cal-num { font-size: 13px; }
  .cal-month { top: 3px; left: 4px; font-size: 9px; }
  .cal-summary { gap: 12px; padding: 10px 12px 10px 10px; }
  .cal-hint { display: none; }
}

@media (prefers-reduced-motion: reduce) {
  .ring-value { transition: none; }
  .cal-day.is-today .cal-mark, .cal-days.is-loading .cal-day { animation: none; }
}
</style>
