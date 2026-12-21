<template>
  <div class="checkin-calendar" :aria-busy="isLoading">
    <p v-if="loadError" class="ip-alert" role="alert">{{ loadError }} <button type="button" :disabled="isLoading" @click="loadCalendar">重试</button></p>

    <template v-else>
      <!-- Where the student stands: the share of days done, today's state and what is left. -->
      <div v-if="calendarView" class="cal-summary" :class="`tone-${summary.tone}`">
        <span class="cal-ring" role="img" :aria-label="`已打卡 ${checkedDays} 天，共 ${requiredDays} 天`">
          <svg viewBox="0 0 48 48" aria-hidden="true">
            <circle class="ring-track" cx="24" cy="24" r="20" />
            <circle class="ring-value" cx="24" cy="24" r="20" :stroke-dasharray="`${ringLength} ${RING}`" />
          </svg>
          <span class="ring-label" aria-hidden="true"><b>{{ checkedDays }}</b><small>/{{ requiredDays }}</small></span>
        </span>
        <span class="cal-status">
          <strong>{{ summary.title }}</strong>
          <span class="cal-facts">
            <span v-for="fact in summary.facts" :key="fact" class="cal-fact">{{ fact }}</span>
          </span>
        </span>
      </div>
      <div v-else class="cal-summary is-loading" aria-hidden="true">
        <span class="cal-ring"></span>
        <span class="cal-status"><span class="sk-line"></span><span class="sk-line is-short"></span></span>
      </div>

      <div class="cal-weekdays" aria-hidden="true"><span v-for="d in weekdays" :key="d">{{ d }}</span></div>
      <div class="cal-days" :class="{ 'is-loading': !calendarView }">
        <template v-if="calendarView">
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

      <div v-if="calendarView" class="cal-foot">
        <span class="cal-legend" aria-hidden="true">
          <span class="legend-item"><i class="legend-dot is-done"></i>已打卡</span>
          <span class="legend-item"><i class="legend-dot is-missed"></i>漏打</span>
          <span class="legend-item"><i class="legend-dot is-today"></i>今天</span>
          <span class="legend-item"><i class="legend-dot is-upcoming"></i>未开始</span>
        </span>
        <span v-if="checkedDays" class="cal-hint">点已打卡的日子查看照片</span>
      </div>
    </template>
  </div>
</template>

<script setup lang="ts">
import { ref, computed, onMounted, watch } from 'vue'
import { useHomework, type CalendarDay, type CalendarViewModel } from '@/composables/useHomework'

const props = defineProps<{
  homeworkId: string
}>()

const emit = defineEmits<{
  'day-click': [day: CalendarDay]
  /** 日历加载完成后回传给父组件，避免父组件为了判断"今天是否已打卡"重复请求接口 */
  loaded: [view: CalendarViewModel]
}>()

const { fetchCalendar } = useHomework()

const weekdays = ['一', '二', '三', '四', '五', '六', '日']
const weekdayNames = ['周一', '周二', '周三', '周四', '周五', '周六', '周日']
const calendarView = ref<CalendarViewModel | null>(null)
const isLoading = ref(false)
const loadError = ref('')

/** Convert "YYYY-MM-DD" to Monday-first weekday index (Mon=0..Sun=6). */
const mondayWeekdayIndex = (dateStr: string): number => {
  const [y, m, d] = dateStr.split('-').map(Number)
  if (!y || !m || !d) return 0
  const dt = new Date(y, m - 1, d) // local-time to avoid UTC shift on the date
  return (dt.getDay() + 6) % 7 // Mon=0..Sun=6
}

const localDateStr = (date: Date): string => {
  const y = date.getFullYear()
  const m = String(date.getMonth() + 1).padStart(2, '0')
  const d = String(date.getDate()).padStart(2, '0')
  return `${y}-${m}-${d}`
}

const monthDay = (date: string) => `${Number(date.slice(5, 7))}月${Number(date.slice(8, 10))}日`

// 每次拉日历时重算，避免长时间挂载后跨零点仍把昨天当成"今天"。
const todayDateStr = ref(localDateStr(new Date()))

const calendarDays = computed<CalendarDay[]>(() => calendarView.value?.submissions ?? [])
const requiredDays = computed(() => calendarView.value?.requiredDays ?? calendarDays.value.length)
const checkedDays = computed(() => calendarDays.value.filter(d => d.status === 'submitted').length)

/** done: photos sent; open: today without photos yet; missed: a past day without photos; upcoming: not yet reached. */
type CellState = 'done' | 'open' | 'missed' | 'upcoming'
const stateOf = (day: CalendarDay): CellState => {
  if (day.status === 'submitted') return 'done'
  if (day.date === todayDateStr.value) return 'open'
  return day.date < todayDateStr.value ? 'missed' : 'upcoming'
}

const leadingBlanks = computed(() => calendarDays.value.length ? mondayWeekdayIndex(calendarDays.value[0].date) : 0)

interface CalendarCell extends CalendarDay {
  state: CellState
  isToday: boolean
  day: number
  /** Marks the 1st when the window runs into a new month. */
  month: string
  joinPrev: boolean
  joinNext: boolean
  /** 已打卡的日期可点开查看照片；今天未打卡时可点开签到；其余日期不可点 */
  clickable: boolean
  label: string
  hint: string
}

const cells = computed<CalendarCell[]>(() => {
  const days = calendarDays.value
  const states = days.map(stateOf)
  return days.map((d, i) => {
    const state = states[i]
    const column = (leadingBlanks.value + i) % 7
    const day = Number(d.date.slice(8, 10)) || 0
    const isToday = d.date === todayDateStr.value
    const clickable = state === 'done' || state === 'open'
    const when = `${isToday ? '今天 ' : ''}${monthDay(d.date)} ${weekdayNames[mondayWeekdayIndex(d.date)]}`
    const what = {
      done: d.imageCount > 0 ? `已打卡，${d.imageCount} 张照片，查看照片` : '已打卡',
      open: '还没打卡，点击签到',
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
      hint: state === 'done' ? '查看当天打卡照片' : state === 'open' ? '今日签到' : '',
    }
  })
})

/** Days done in a row up to today, or up to yesterday while today is still open. */
const streak = computed(() => {
  const states = cells.value
  let i = states.findIndex(c => c.isToday)
  if (i < 0) return 0
  if (states[i].state !== 'done') i -= 1
  let count = 0
  while (i >= 0 && states[i].state === 'done') { count += 1; i -= 1 }
  return count
})

const summary = computed(() => {
  const all = cells.value
  const missed = all.filter(c => c.state === 'missed').length
  const upcoming = all.filter(c => c.state === 'upcoming').length
  const today = all.find(c => c.isToday)
  const facts: string[] = []
  const view = calendarView.value
  if (!today && view && view.windowStart > todayDateStr.value) {
    return { tone: 'idle', title: `${monthDay(view.windowStart)}开始打卡`, facts: [`共 ${requiredDays.value} 天`] }
  }
  if (!today) {
    const rate = requiredDays.value ? Math.round(checkedDays.value / requiredDays.value * 100) : 0
    if (missed) facts.push(`漏打 ${missed} 天`)
    facts.push(`完成率 ${rate}%`)
    return { tone: checkedDays.value >= requiredDays.value ? 'done' : 'idle', title: checkedDays.value >= requiredDays.value ? '全部打卡完成' : '打卡已结束', facts }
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

const loadCalendar = async () => {
  isLoading.value = true
  loadError.value = ''
  todayDateStr.value = localDateStr(new Date())
  try {
    const result = await fetchCalendar(props.homeworkId)
    if (result.success && result.data) {
      calendarView.value = result.data
      emit('loaded', result.data)
    } else {
      loadError.value = result.message || '暂时读不到打卡日历'
    }
  } catch {
    loadError.value = '暂时读不到打卡日历，请稍后重试'
  } finally {
    isLoading.value = false
  }
}

const onDayClick = (cell: CalendarCell) => {
  if (!cell.clickable) return
  emit('day-click', { date: cell.date, status: cell.status, imageCount: cell.imageCount, imagePaths: cell.imagePaths })
}

onMounted(() => {
  loadCalendar()
})

watch(() => props.homeworkId, () => {
  calendarView.value = null
  loadCalendar()
})

defineExpose({
  refresh: loadCalendar,
})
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
  font-family: var(--font-mono);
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
.cal-num { font-family: var(--font-mono); font-size: 14px; line-height: 1; }
.cal-mark { display: block; min-height: 4px; font-size: 10px; line-height: 1; white-space: nowrap; }
.cal-month {
  position: absolute;
  top: 4px;
  left: 6px;
  font-size: 9.5px;
  line-height: 1;
  color: var(--color-text-tertiary);
}

.cal-day.is-done { background: var(--color-accent-green-bg); color: var(--color-brand); cursor: pointer; }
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
.cal-day.is-today { cursor: pointer; }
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
  .cal-day.is-done:hover { background: color-mix(in srgb, var(--color-accent-green) 22%, var(--color-accent-green-bg)); }
  .cal-day.is-done.join-next:hover::after { background: var(--color-accent-green-bg); }
  .cal-day.is-today:not(.is-done):hover { background: color-mix(in srgb, var(--color-brand) 8%, var(--color-surface-elevated)); }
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
