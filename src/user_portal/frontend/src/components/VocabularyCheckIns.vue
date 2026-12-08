<template>
  <section class="checkins" aria-label="背单词打卡记录">
    <button type="button" class="strip" :class="{ 'is-open': open, 'has-streak': !!week && week.currentStreak > 0 }" :aria-expanded="open" aria-controls="vocabulary-checkin-calendar" @click="toggle">
      <span class="badge" aria-hidden="true">
        <svg width="20" height="20" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.8" stroke-linecap="round" stroke-linejoin="round"><path d="M12 3c.6 3.2 4.5 5 4.5 9.4A4.5 4.5 0 0 1 12 17a4.5 4.5 0 0 1-4.5-4.6c0-1.7.8-3 1.9-4 .2 1.6 1 2.5 2 2.9C11 9 11 6 12 3Z"/><path d="M6 21h12"/></svg>
      </span>
      <span class="totals">
        <span v-if="week && week.currentStreak > 0" class="total">已连续打卡 <b>{{ week.currentStreak }}</b> 天</span>
        <span v-else class="total">已打卡 <b>{{ week ? week.totalCheckInDays : '—' }}</b> 天</span>
        <span class="streak">{{ week ? week.currentStreak > 0 ? `累计已打卡 ${week.totalCheckInDays} 天` : week.totalCheckInDays > 0 ? '每一天的坚持都算数' : '从今天开始积累' : '正在加载打卡记录…' }}</span>
      </span>
      <span class="week" aria-label="本周打卡">
        <span v-for="(day, index) in weekDays" :key="day.date" class="week-day" :class="[`is-${day.state}`, { 'is-today': day.date === week?.today }]">
          <small aria-hidden="true">{{ weekdays[index] }}</small>
          <i class="dot" :data-state="day.state" :aria-label="`周${weekdays[index]} ${checkInStateLabel[day.state] || '未到'}`"></i>
        </span>
      </span>
      <span class="chevron" aria-hidden="true"><span class="toggle-label">{{ open ? '收起日历' : '查看日历' }}</span><svg width="14" height="14" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round"><path d="m6 9 6 6 6-6"/></svg></span>
    </button>
    <p v-if="weekError" class="error" role="alert">{{ weekError }} <button type="button" class="link" :disabled="weekLoading" @click="loadWeek()">重试</button></p>

    <div v-if="open" id="vocabulary-checkin-calendar" class="calendar">
      <div class="calendar-nav">
        <button type="button" class="link" aria-label="上个月" :disabled="!canGoBack || monthLoading" @click="loadMonth(shiftMonth(shownMonth, -1))">‹</button>
        <h3>{{ monthTitle }}</h3>
        <button type="button" class="link" aria-label="下个月" :disabled="!canGoForward || monthLoading" @click="loadMonth(shiftMonth(shownMonth, 1))">›</button>
      </div>
      <p v-if="monthError" class="error" role="alert">{{ monthError }} <button type="button" class="link" :disabled="monthLoading" @click="loadMonth()">重试</button></p>
      <p v-else-if="monthLoading && !monthDays.length" class="loading" role="status">加载日历…</p>
      <template v-if="monthDays.length">
        <div class="calendar-weekdays"><span v-for="d in weekdays" :key="d" class="weekday-cell">{{ d }}</span></div>
        <div class="calendar-days">
          <span v-for="index in leadingBlanks" :key="`blank-${index}`" class="day-cell is-placeholder" aria-hidden="true"></span>
          <span v-for="day in monthDays" :key="day.date" class="day-cell" :class="[`status-${day.state}`, { today: day.date === month?.today }]"
            :aria-label="`${Number(day.date.slice(8))}日 ${checkInStateLabel[day.state] || '未到'}`">
            <span class="day-number">{{ Number(day.date.slice(8)) }}</span>
            <span v-if="day.state === 'checkedIn'" class="day-check" aria-hidden="true">✓</span>
          </span>
        </div>
        <div class="calendar-legend">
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
import { computed, ref, watch } from 'vue'
import { useVocabularyCheckIns } from '../composables/useVocabularyCheckIns'
import { checkInStateLabel, mondayIndex, shiftMonth, type VocabularyCheckInDay } from '../types/vocabularyCheckIns'

// Changes when today's check-in may have changed (for example after answering), to refresh the strip.
const props = defineProps<{ refreshKey?: unknown }>()
const { studentId, week, month, monthKey, weekError, monthError, weekLoading, monthLoading, loadWeek, loadMonth, refresh } = useVocabularyCheckIns()
const weekdays = ['一', '二', '三', '四', '五', '六', '日']
const open = ref(false)
watch(studentId, () => { open.value = false }, { flush: 'sync' })
watch(() => props.refreshKey, () => { void refresh() })

const weekDays = computed<VocabularyCheckInDay[]>(() => week.value?.days.length === 7 ? week.value.days
  : weekdays.map((_, index) => ({ date: `placeholder-${index}`, state: 'future' as const })))
const currentMonth = computed(() => (week.value?.today ?? month.value?.today ?? '').slice(0, 7))
const shownMonth = computed(() => monthKey.value || currentMonth.value)
const firstMonth = computed(() => (month.value?.firstPlanDate ?? week.value?.firstPlanDate ?? currentMonth.value).slice(0, 7))
// Navigation stays between the month of the first plan and the current month.
const canGoBack = computed(() => shownMonth.value > firstMonth.value)
const canGoForward = computed(() => shownMonth.value < currentMonth.value)
const monthTitle = computed(() => `${Number(shownMonth.value.slice(0, 4))}年${Number(shownMonth.value.slice(5, 7))}月`)
const monthDays = computed(() => month.value && month.value.days[0]?.date.slice(0, 7) === shownMonth.value ? month.value.days : [])
const leadingBlanks = computed(() => monthDays.value.length ? mondayIndex(monthDays.value[0]!.date) : 0)

function toggle() {
  open.value = !open.value
  if (open.value && !monthDays.value.length) void loadMonth(currentMonth.value)
}
</script>

<style scoped>
.checkins { display: flex; flex-direction: column; gap: 8px; }
.strip { position: relative; display: flex; align-items: center; gap: 16px; width: 100%; padding: 14px 18px; font: inherit; text-align: left; color: var(--color-text-primary); background: var(--color-surface-elevated); border: 1px solid var(--color-border); border-radius: var(--radius-lg); box-shadow: var(--shadow-rest); cursor: pointer; transition: border-color .2s var(--ease-out-quart), box-shadow .25s var(--ease-out-quart); }
.strip:hover { border-color: var(--color-border-hover); box-shadow: var(--shadow-hover); }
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
.strip:hover .chevron { color: var(--color-text-primary); background: var(--color-border-subtle); }
.chevron svg { transition: transform .25s var(--ease-out-quart); }
.is-open .chevron svg { transform: rotate(180deg); }
@keyframes today-pulse { 0%, 100% { opacity: 1; transform: scale(1); } 50% { opacity: .45; transform: scale(.7); } }
@media (prefers-reduced-motion: reduce) { .dot[data-state="pending"]::after, .calendar { animation: none; } .chevron svg { transition: none; } }
@media (max-width: 360px) { .strip { gap: 6px; padding: 10px; } .total { font-size: 13px; } .total b { font-size: 19px; } .streak { font-size: 11px; } .week { gap: 0; padding: 0; } .dot { width: 14px; height: 14px; border-width: 1.5px; } .dot[data-state="checkedIn"]::after { width: 4px; height: 7px; border-width: 0 1.5px 1.5px 0; } .dot[data-state="pending"]::after { width: 4px; height: 4px; } .week-day small { font-size: 10px; } }
/* Wide screens: short day tiles instead of large squares. */
@media (min-width: 640px) { .calendar-days { gap: 6px; } .day-cell { aspect-ratio: auto; height: 48px; flex-direction: row; gap: 4px; } }
.error { font-size: 12px; color: var(--color-accent-red); }
.loading { font-size: 12px; color: var(--color-text-tertiary); text-align: center; }
button.link { padding: 4px 8px; border: none; background: transparent; font: inherit; font-size: 14px; color: var(--color-text-secondary); cursor: pointer; }
button.link:disabled { opacity: 0.4; cursor: default; }
.calendar { display: flex; flex-direction: column; gap: 10px; padding: 16px 18px; background: var(--color-surface-elevated); border: 1px solid var(--color-border); border-radius: var(--radius-lg); box-shadow: var(--shadow-rest); animation: calendar-in .25s var(--ease-out-quart); }
.calendar-nav button.link { display: grid; place-items: center; width: 34px; height: 34px; padding: 0; border-radius: var(--radius-full); font-size: 18px; }
.calendar-nav button.link:hover:not(:disabled) { background: var(--color-surface-subtle); color: var(--color-text-primary); }
@keyframes calendar-in { from { opacity: 0; transform: translateY(-4px); } to { opacity: 1; transform: none; } }
.calendar-nav { display: flex; align-items: center; justify-content: space-between; }
.calendar-nav h3 { font-family: var(--font-display); font-size: 16px; font-weight: 600; letter-spacing: .04em; }
/* Same look as the homework check-in CalendarGrid. */
.calendar-weekdays, .calendar-days { display: grid; grid-template-columns: repeat(7, 1fr); gap: 4px; }
.weekday-cell { text-align: center; font-size: 12px; font-weight: 500; color: var(--color-text-muted); padding: 4px 0; }
.day-cell { position: relative; aspect-ratio: 1; min-height: 36px; display: flex; flex-direction: column; align-items: center; justify-content: center; gap: 2px; border: 1px solid var(--color-border); border-radius: var(--radius-sm); background: var(--color-surface-elevated); }
.day-cell.is-placeholder { visibility: hidden; }
.day-cell.today { border-color: var(--color-brand); border-width: 2px; }
.day-cell.status-checkedIn { background: var(--color-accent-green-bg); border-color: var(--color-accent-green-border); }
.day-cell.status-checkedIn .day-number { color: var(--color-brand); font-weight: 600; }
.day-cell.status-missed { background: var(--color-surface-subtle); }
.day-cell.status-noPlan { background: transparent; border-style: dashed; }
.day-cell.status-noPlan .day-number, .day-cell.status-future .day-number { color: var(--color-text-tertiary); }
.day-cell.status-future { border-color: transparent; }
.day-cell.status-pending { border-color: var(--color-brand); border-width: 2px; }
.day-number { font-size: 13px; font-weight: 500; color: var(--color-text-primary); }
.day-check { font-size: 12px; color: var(--color-accent-green); }
.calendar-legend { display: flex; flex-wrap: wrap; gap: 12px; font-size: 12px; color: var(--color-text-secondary); }
.legend-item { display: inline-flex; align-items: center; gap: 4px; }
.legend-dot { width: 10px; height: 10px; border-radius: var(--radius-sm); border: 1px solid var(--color-border); }
.legend-dot.status-checkedIn { background: var(--color-accent-green-bg); border-color: var(--color-accent-green); }
.legend-dot.status-missed { background: var(--color-surface-subtle); }
.legend-dot.status-noPlan { border-style: dashed; }
.legend-dot.status-pending { border: 2px solid var(--color-brand); }
@media (max-width: 640px) { .badge { display: none; } .week { max-width: none; padding: 4px; gap: 2px; background: transparent; } }
@media (max-width: 480px) { .strip { gap: 8px; padding: 10px 12px; } .totals { min-width: 0; } .total b { font-size: 21px; } .toggle-label { display: none; } .chevron { min-height: 28px; padding: 0 7px; } .dot { width: 18px; height: 18px; } .week-day { gap: 4px; padding: 3px 0 5px; } }
</style>
