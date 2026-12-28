<template>
  <section class="checkins" aria-label="背单词打卡记录">
    <button type="button" class="strip" :class="{ 'is-open': open, 'has-streak': !!week && week.currentStreak > 0 }" :aria-expanded="open" aria-controls="vocabulary-checkin-calendar" ref="strip" @click="toggle">
      <span class="badge" aria-hidden="true">
        <svg width="20" height="20" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.8" stroke-linecap="round" stroke-linejoin="round"><path d="M12 3c.6 3.2 4.5 5 4.5 9.4A4.5 4.5 0 0 1 12 17a4.5 4.5 0 0 1-4.5-4.6c0-1.7.8-3 1.9-4 .2 1.6 1 2.5 2 2.9C11 9 11 6 12 3Z"/><path d="M6 21h12"/></svg>
      </span>
      <span class="totals">
        <span v-if="week && week.currentStreak > 0" class="total">已连续打卡 <b>{{ week.currentStreak }}</b> 天</span>
        <span v-else class="total">已打卡 <b v-if="week">{{ week.totalCheckInDays }}</b><b v-else class="ip-unknown">–</b> 天</span>
        <span class="streak">{{ week ? week.currentStreak > 0 ? `累计已打卡 ${week.totalCheckInDays} 天` : week.totalCheckInDays > 0 ? '每一天的坚持都算数' : '从今天开始积累' : weekError ? '暂时无法显示' : '正在加载打卡记录…' }}</span>
      </span>
      <span class="week" role="img" :aria-label="weekLabel">
        <span v-for="(day, index) in weekDays" :key="day.date" class="week-day" :class="[`is-${day.state}`, { 'is-today': day.date === week?.today }]">
          <small aria-hidden="true">{{ weekdays[index] }}</small>
          <i class="dot" :data-state="day.state" :aria-label="`周${weekdays[index]} ${checkInStateLabel[day.state] || '未到'}`"></i>
        </span>
      </span>
      <span class="chevron" aria-hidden="true"><span class="toggle-label">{{ open ? '收起日历' : '查看日历' }}</span><svg width="14" height="14" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round"><path d="m6 9 6 6 6-6"/></svg></span>
    </button>
    <p v-if="weekError" class="ip-alert" role="alert">{{ weekError }} <button type="button" :disabled="weekLoading" @click="retryRead(loadWeek)">重试</button></p>

    <!-- Without the strip's record there is no month to show, and its error above already offers the retry. -->
    <div v-if="open && (shownMonth || !weekError)" id="vocabulary-checkin-calendar" ref="calendar" class="calendar" :aria-busy="monthLoading">
      <div class="calendar-nav">
        <button ref="prevButton" type="button" class="nav" aria-label="上个月" :disabled="!canGoBack" @click="go(-1)">
          <svg width="16" height="16" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true"><path d="m15 6-6 6 6 6"/></svg>
        </button>
        <div class="calendar-title">
          <div class="title-row">
            <h3>{{ monthTitle }}</h3>
            <button v-if="shownMonth < currentMonth" type="button" class="this-month" @click="goToCurrent">回到本月</button>
          </div>
          <small v-if="monthDays.length" class="month-stats">
            <template v-if="monthStats.checked">已打卡 <b>{{ monthStats.checked }}</b> 天</template><template v-else>这个月还没有打卡</template><template v-if="monthStats.missed"> · 未打卡 {{ monthStats.missed }} 天</template>
          </small>
          <small v-else-if="(monthLoading || !shownMonth && weekLoading) && !monthError" class="month-stats" role="status">加载日历…</small>
        </div>
        <button ref="nextButton" type="button" class="nav" aria-label="下个月" :disabled="!canGoForward" @click="go(1)">
          <svg width="16" height="16" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true"><path d="m9 6 6 6-6 6"/></svg>
        </button>
      </div>
      <p v-if="monthError" class="ip-alert" role="alert">{{ monthError }} <button type="button" :disabled="monthLoading" @click="retryRead(loadMonth)">重试</button></p>
      <template v-else-if="cells.length">
        <div class="calendar-weekdays" aria-hidden="true"><span v-for="d in weekdays" :key="d" class="weekday-cell">{{ d }}</span></div>
        <div class="calendar-days" :class="{ 'is-loading': !monthDays.length }" :aria-hidden="!monthDays.length || undefined">
          <span v-for="index in leadingBlanks" :key="`blank-${index}`" class="day-cell is-placeholder" aria-hidden="true"></span>
          <span v-for="day in cells" :key="day.date" class="day-cell"
            :class="[`status-${day.state}`, { today: day.date === today, 'join-prev': day.joinPrev, 'join-next': day.joinNext }]"
            :role="day.state === 'loading' ? undefined : 'img'" :aria-label="day.state === 'loading' ? undefined : `${Number(day.date.slice(8))}日 ${checkInStateLabel[day.state] || '未到'}${day.date === today ? '（今天）' : ''}`">
            <span class="day-number">{{ Number(day.date.slice(8)) }}</span>
            <span class="day-mark" aria-hidden="true"></span>
          </span>
        </div>
        <div class="calendar-legend" aria-hidden="true">
          <span class="legend-item"><span class="legend-dot status-checkedIn"></span>已打卡</span>
          <span class="legend-item"><span class="legend-dot status-missed"></span>未打卡</span>
          <span class="legend-item"><span class="legend-dot status-noPlan"></span>无计划</span>
          <span class="legend-item"><span class="legend-dot status-pending"></span>今天未完成</span>
        </div>
      </template>
    </div>
  </section>
</template>

<script setup lang="ts">
import { computed, nextTick, ref, watch } from 'vue'
import { useVocabularyCheckIns } from '../composables/useVocabularyCheckIns'
import { addDays, checkInStateLabel, mondayIndex, monthRange, shiftMonth, type VocabularyCheckInDay, type VocabularyCheckInState } from '../types/vocabularyCheckIns'

// Changes when today's check-in may have changed (for example after answering), to refresh the strip.
const props = defineProps<{ refreshKey?: unknown }>()
const { studentId, week, month, monthKey, weekError, monthError, weekLoading, monthLoading, loadWeek, loadMonth, refresh } = useVocabularyCheckIns()
const weekdays = ['一', '二', '三', '四', '五', '六', '日']
const open = ref(false)
watch(studentId, () => { open.value = false }, { flush: 'sync' })
watch(() => props.refreshKey, () => { void refresh() })

const weekDays = computed<VocabularyCheckInDay[]>(() => week.value?.days.length === 7 ? week.value.days
  : weekdays.map((_, index) => ({ date: `placeholder-${index}`, state: 'future' as const })))
// The strip is one button, which is read as a single name: the seven days need their own words in it.
const weekLabel = computed(() => week.value ? `本周打卡：${weekDays.value.map((day, index) => `周${weekdays[index]}${checkInStateLabel[day.state] || '未到'}`).join('，')}` : '本周打卡')
const currentMonth = computed(() => (week.value?.today ?? month.value?.today ?? '').slice(0, 7))
const shownMonth = computed(() => monthKey.value || currentMonth.value)
const firstMonth = computed(() => (month.value?.firstPlanDate ?? week.value?.firstPlanDate ?? currentMonth.value).slice(0, 7))
// Navigation stays between the month of the first plan and the current month.
const canGoBack = computed(() => !!shownMonth.value && shownMonth.value > firstMonth.value)
const canGoForward = computed(() => shownMonth.value < currentMonth.value)
const monthTitle = computed(() => !shownMonth.value ? '打卡日历' : `${Number(shownMonth.value.slice(0, 4))}年${Number(shownMonth.value.slice(5, 7))}月`)
const monthDays = computed(() => month.value && month.value.days[0]?.date.slice(0, 7) === shownMonth.value ? month.value.days : [])
const today = computed(() => month.value?.today ?? week.value?.today ?? '')
const leadingBlanks = computed(() => shownMonth.value ? mondayIndex(`${shownMonth.value}-01`) : 0)
const monthStats = computed(() => ({
  checked: monthDays.value.filter(day => day.state === 'checkedIn').length,
  missed: monthDays.value.filter(day => day.state === 'missed').length,
}))

interface CalendarCell { date: string; state: VocabularyCheckInState | 'loading'; joinPrev: boolean; joinNext: boolean }
// While a month loads, its dates are drawn as placeholders so the calendar keeps its height.
const cells = computed<CalendarCell[]>(() => {
  let days: { date: string; state: VocabularyCheckInState | 'loading' }[] = monthDays.value
  if (!days.length && monthLoading.value && shownMonth.value) {
    const { from, to } = monthRange(shownMonth.value)
    days = []
    for (let date = from; date <= to; date = addDays(date, 1)) days.push({ date, state: 'loading' })
  }
  const checked = (index: number) => days[index]?.state === 'checkedIn'
  // Consecutive check-ins in the same Monday-to-Sunday row join into one band.
  return days.map((day, index) => {
    const column = mondayIndex(day.date)
    return { ...day, joinPrev: checked(index) && column > 0 && checked(index - 1), joinNext: checked(index) && column < 6 && checked(index + 1) }
  })
})

const prevButton = ref<HTMLButtonElement | null>(null), nextButton = ref<HTMLButtonElement | null>(null)
// Month buttons stay usable while a month loads (each load replaces the one in flight). When the pressed
// button reaches the first or current month it is disabled, so focus moves to the other one.
function go(delta: number) {
  const pressed = delta < 0 ? prevButton.value : nextButton.value, other = delta < 0 ? nextButton.value : prevButton.value
  const hadFocus = typeof document !== 'undefined' && !!pressed && document.activeElement === pressed
  void loadMonth(shiftMonth(shownMonth.value, delta))
  if (hadFocus) void nextTick(() => { if (pressed?.disabled) other?.focus() })
}
function goToCurrent() {
  void loadMonth(currentMonth.value)
  void nextTick(() => prevButton.value?.focus())
}

const strip = ref<HTMLButtonElement | null>(null)
// A successful retry removes its own button. The keyboard goes on from the strip, or stays with a second failure.
async function retryRead(read: () => Promise<unknown>) {
  await read()
  void nextTick(() => {
    if (document.activeElement !== document.body) return
    (strip.value?.parentElement?.querySelector<HTMLElement>('.ip-alert button:not(:disabled)') ?? strip.value)?.focus({ preventScroll: true })
  })
}
const calendar = ref<HTMLElement | null>(null)
// Opened before the first read returned, the calendar did not know its month yet.
watch(currentMonth, key => { if (open.value && key && !monthKey.value) { void loadMonth(key); reveal() } })
// The strip stands low on the page, so the calendar may open below the fold.
function reveal() {
  void nextTick(() => calendar.value?.scrollIntoView?.({ block: 'nearest', behavior: window.matchMedia('(prefers-reduced-motion: reduce)').matches ? 'auto' : 'smooth' }))
}
function toggle() {
  open.value = !open.value
  if (open.value && !monthDays.value.length) void loadMonth(currentMonth.value)
  if (open.value) reveal()
}
</script>

<style scoped>
.checkins { container: checkins / inline-size; display: flex; flex-direction: column; gap: 8px; }
.strip { position: relative; display: flex; align-items: center; gap: 16px; width: 100%; padding: 14px 18px; font: inherit; text-align: left; color: var(--color-text-primary); background: var(--color-surface-elevated); border: 1px solid var(--color-border); border-radius: var(--radius-lg); box-shadow: var(--shadow-rest); cursor: pointer; transition: border-color .2s var(--ease-out-quart), box-shadow .25s var(--ease-out-quart); }
@media (hover: hover) { .strip:hover { border-color: var(--color-border-hover); box-shadow: var(--shadow-hover); } }
.strip:focus-visible { outline: 2px solid var(--color-brand); outline-offset: 2px; }
.strip.is-open { border-color: var(--color-border-hover); }
.badge { flex: none; display: grid; place-items: center; width: 44px; height: 44px; border-radius: 14px; color: var(--color-text-muted); background: var(--color-surface-subtle); }
.has-streak .badge { color: var(--color-accent-orange); background: var(--color-accent-orange-bg); box-shadow: inset 0 0 0 1px var(--color-accent-orange-border); }
.totals { display: flex; flex-direction: column; gap: 2px; flex-shrink: 0; min-width: 112px; }
.total { font-size: 14px; font-weight: 600; letter-spacing: .02em; } .total b { margin-inline: 2px; font-family: var(--font-display); font-size: 26px; font-weight: 600; line-height: 1.1; font-variant-numeric: tabular-nums; }
.has-streak .total b { color: var(--color-accent-orange); }
.streak { font-size: 12px; color: var(--color-text-tertiary); }
.week { flex: 1; display: grid; grid-template-columns: repeat(7, minmax(0, 1fr)); gap: 6px; min-width: 0; max-width: 420px; margin-inline: auto; padding: 6px; border-radius: var(--radius-md); background: color-mix(in srgb, var(--color-surface-subtle) 55%, transparent); }
.week-day { display: flex; flex-direction: column; align-items: center; gap: 5px; padding: 4px 0 6px; border-radius: 10px; }
.week-day small { font-size: 11px; line-height: 1; color: var(--color-text-tertiary); }
.week-day.is-today { background: var(--color-surface-elevated); box-shadow: 0 0 0 1px var(--color-border); }
.week-day.is-today small { color: var(--color-brand); font-weight: 700; }
.dot { position: relative; display: grid; place-items: center; width: 20px; height: 20px; border-radius: var(--radius-full); background: var(--color-surface-elevated); border: 1.5px solid var(--color-border-hover); }
.dot[data-state="checkedIn"] { background: var(--color-accent-green); border-color: var(--color-accent-green); box-shadow: 0 3px 8px -4px var(--color-accent-green); }
.dot[data-state="checkedIn"]::after { content: ''; width: 5px; height: 9px; margin-top: -2px; border: solid var(--paper-high); border-width: 0 2px 2px 0; transform: rotate(45deg); }
.dot[data-state="missed"] { background: var(--color-surface-subtle); border-color: var(--color-border); }
.dot[data-state="missed"]::after { content: ''; width: 6px; height: 1.5px; border-radius: 1px; background: var(--color-text-muted); }
.dot[data-state="pending"] { border: 2px solid var(--color-brand); background: var(--color-surface-elevated); }
.dot[data-state="pending"]::after { content: ''; width: 6px; height: 6px; border-radius: var(--radius-full); background: var(--color-brand); animation: today-pulse 2s var(--ease-in-out-quart) infinite; }
.dot[data-state="noPlan"] { background: transparent; border-style: dashed; border-color: var(--color-border); }
.dot[data-state="future"] { background: transparent; border-style: dashed; border-color: var(--color-border); }
.chevron { flex-shrink: 0; display: inline-flex; align-items: center; gap: 6px; min-height: 34px; padding: 0 12px; border-radius: var(--radius-full); font-size: 12px; color: var(--color-text-secondary); background: var(--color-surface-subtle); transition: background-color .2s var(--ease-out-quart), color .2s var(--ease-out-quart); }
@media (hover: hover) { .strip:hover .chevron { color: var(--color-text-primary); background: var(--color-border-subtle); } }
.chevron svg { transition: transform .25s var(--ease-out-quart); }
.is-open .chevron svg { transform: rotate(180deg); }
@keyframes today-pulse { 0%, 100% { opacity: 1; transform: scale(1); } 50% { opacity: .45; transform: scale(.7); } }
@media (prefers-reduced-motion: reduce) { .dot[data-state="pending"]::after { animation: none; } .chevron svg { transition: none; } }
.calendar { scroll-margin-block: 12px; container-type: inline-size; display: flex; flex-direction: column; gap: 12px; padding: 14px 16px 14px; background: var(--color-surface-elevated); border: 1px solid var(--color-border); border-radius: var(--radius-lg); box-shadow: var(--shadow-rest); animation: calendar-in .25s var(--ease-out-quart); }
@media (prefers-reduced-motion: reduce) { .calendar { animation: none; } }
@keyframes calendar-in { from { opacity: 0; transform: translateY(-4px); } to { opacity: 1; transform: none; } }
.calendar-nav { display: grid; grid-template-columns: 36px minmax(0, 1fr) 36px; align-items: center; gap: 8px; }
.nav { display: grid; place-items: center; width: 36px; height: 36px; padding: 0; border: none; border-radius: var(--radius-full); color: var(--color-text-secondary); background: transparent; cursor: pointer; transition: background-color .2s var(--ease-out-quart), color .2s var(--ease-out-quart); }
@media (hover: hover) { .nav:hover:not(:disabled) { color: var(--color-text-primary); background: var(--color-surface-subtle); } }
.nav:focus-visible, .this-month:focus-visible { outline: 2px solid var(--color-brand); outline-offset: 2px; }
.nav:disabled { opacity: .3; cursor: default; }
@media (pointer: coarse) { .calendar-nav { grid-template-columns: 44px minmax(0, 1fr) 44px; } .nav { width: 44px; height: 44px; } }
.calendar-title { display: flex; flex-direction: column; align-items: center; gap: 3px; min-width: 0; text-align: center; }
.title-row { display: flex; align-items: center; justify-content: center; flex-wrap: wrap; gap: 4px 8px; }
.calendar-title h3 { font-family: var(--font-display); font-size: 17px; font-weight: 600; letter-spacing: .04em; }
.this-month { min-height: 24px; padding: 0 10px; font: inherit; font-size: 12px; color: var(--color-brand); background: var(--color-surface-elevated); border: 1px solid var(--color-border); border-radius: var(--radius-full); cursor: pointer; }
@media (hover: hover) { .this-month:hover { border-color: var(--color-border-hover); background: var(--color-surface-subtle); } }
.month-stats { font-size: 12px; color: var(--color-text-tertiary); }
.month-stats b { margin-inline: 1px; font-weight: 700; color: var(--color-accent-green); font-variant-numeric: tabular-nums; }
.calendar-weekdays, .calendar-days { display: grid; grid-template-columns: repeat(7, minmax(0, 1fr)); column-gap: 6px; }
.calendar-days { row-gap: 6px; }
.weekday-cell { padding: 2px 0; text-align: center; font-size: 12px; color: var(--color-text-tertiary); }
/* Every state keeps the number on the same line; the mark row below carries the check, dash or today pulse. */
.day-cell { position: relative; display: flex; flex-direction: column; align-items: center; justify-content: center; gap: 4px; height: 44px; min-width: 0; border-radius: 12px; }
.day-cell.is-placeholder { visibility: hidden; }
.day-number { font-size: 14px; font-weight: 500; line-height: 1; color: var(--color-text-primary); font-variant-numeric: tabular-nums; }
.day-mark { display: block; width: 9px; height: 5px; }
.day-cell.status-checkedIn { background: var(--color-accent-green-bg); }
.day-cell.status-checkedIn .day-number { font-weight: 700; color: var(--color-accent-green); }
.day-cell.status-checkedIn .day-mark { width: 8px; height: 4px; margin-block: -1px 2px; border: solid var(--color-accent-green); border-width: 0 0 2px 2px; transform: rotate(-45deg); }
/* The band continues through the 6px column gap to the next checked-in day in the row. */
.day-cell.join-next { border-top-right-radius: 0; border-bottom-right-radius: 0; }
.day-cell.join-prev { border-top-left-radius: 0; border-bottom-left-radius: 0; }
.day-cell.join-next::after { content: ''; position: absolute; top: 0; right: -6px; bottom: 0; width: 6px; background: var(--color-accent-green-bg); }
.day-cell.status-missed { background: var(--color-surface-subtle); }
.day-cell.status-missed .day-number { color: var(--color-text-secondary); }
.day-cell.status-missed .day-mark { width: 8px; height: 2px; margin-block: 1.5px; border-radius: 1px; background: var(--color-text-muted); opacity: .7; }
.day-cell.status-noPlan { box-shadow: inset 0 0 0 1px var(--color-border); }
.day-cell.status-noPlan .day-number, .day-cell.status-future .day-number { color: var(--color-text-tertiary); }
.day-cell.status-pending { background: var(--color-surface-elevated); }
.day-cell.status-pending .day-number { font-weight: 700; color: var(--color-brand); }
.day-cell.status-pending .day-mark { width: 5px; height: 5px; border-radius: var(--radius-full); background: var(--color-brand); animation: today-pulse 2s var(--ease-in-out-quart) infinite; }
.day-cell.today { box-shadow: inset 0 0 0 2px var(--color-brand); }
.calendar-days.is-loading .day-cell:not(.is-placeholder) { background: linear-gradient(90deg, var(--color-surface-subtle) 0%, color-mix(in srgb, var(--color-surface-subtle) 40%, transparent) 50%, var(--color-surface-subtle) 100%); background-size: 200% 100%; animation: day-loading 1.4s linear infinite; }
.calendar-days.is-loading .day-number { color: var(--color-text-tertiary); }
@keyframes day-loading { from { background-position: 100% 0; } to { background-position: -100% 0; } }
.calendar-legend { display: flex; flex-wrap: wrap; justify-content: center; gap: 6px 16px; padding-top: 10px; border-top: 1px solid var(--color-border-subtle); font-size: 12px; color: var(--color-text-secondary); }
.legend-item { display: inline-flex; align-items: center; gap: 6px; }
.legend-dot { display: grid; place-items: center; width: 18px; height: 18px; border-radius: 6px; }
/* The legend shows the same marks as the calendar's cells. */
.legend-dot::after { content: ''; }
.legend-dot.status-checkedIn::after { width: 7px; height: 4px; margin-top: -2px; border: solid var(--color-accent-green); border-width: 0 0 2px 2px; transform: rotate(-45deg); }
.legend-dot.status-missed::after { width: 7px; height: 2px; border-radius: 1px; background: var(--color-text-muted); opacity: .7; }
.legend-dot.status-pending::after { width: 5px; height: 5px; border-radius: var(--radius-full); background: var(--color-brand); }
.legend-dot.status-checkedIn { background: var(--color-accent-green-bg); box-shadow: inset 0 0 0 1px var(--color-accent-green-border); }
.legend-dot.status-missed { background: var(--color-surface-subtle); box-shadow: inset 0 0 0 1px var(--color-border); }
.legend-dot.status-noPlan { box-shadow: inset 0 0 0 1px var(--color-border); }
.legend-dot.status-pending { box-shadow: inset 0 0 0 2px var(--color-brand); }
/* Forced colours drop the tints and shadows that carry every state but 已打卡. */
@media (forced-colors: active) {
  .day-cell:is(.status-missed, .status-pending) .day-mark, .legend-dot:is(.status-missed, .status-pending)::after { forced-color-adjust: none; opacity: 1; background: CanvasText; animation: none; }
  .day-cell.status-noPlan, .legend-dot.status-noPlan { outline: 1px dashed CanvasText; outline-offset: -1px; }
  .day-cell.today, .legend-dot.status-pending { outline: 2px solid Highlight; outline-offset: -2px; }
}
@container (min-width: 520px) { .day-cell { height: 52px; border-radius: 14px; } .day-number { font-size: 15px; } }
@media (prefers-reduced-motion: reduce) { .day-cell.status-pending .day-mark, .calendar-days.is-loading .day-cell { animation: none; } }
/* The strip can also share a wide page with another card, so it adapts to its own width. */
@container checkins (max-width: 600px) { .badge { display: none; } .week { max-width: none; padding: 4px; gap: 2px; background: transparent; } .toggle-label { position: absolute; width: 1px; height: 1px; overflow: hidden; clip-path: inset(50%); white-space: nowrap; } .chevron { padding: 0 9px; } }
@media (max-width: 480px) { .strip { gap: 8px; padding: 10px 12px; } .totals { min-width: 0; } .total b { font-size: 21px; } .chevron { min-height: 28px; padding: 0 7px; } .dot { width: 18px; height: 18px; } .week-day { gap: 4px; padding: 3px 0 5px; } }
@media (max-width: 360px) { .strip { gap: 6px; padding: 10px; } .total { font-size: 13px; } .total b { font-size: 19px; } .streak { font-size: 11px; } .week { gap: 0; padding: 0; } .dot { width: 14px; height: 14px; border-width: 1.5px; } .dot[data-state="checkedIn"]::after { width: 4px; height: 7px; border-width: 0 1.5px 1.5px 0; } .dot[data-state="pending"]::after { width: 4px; height: 4px; } .week-day small { font-size: 10px; } }
</style>
