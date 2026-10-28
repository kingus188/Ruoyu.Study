<template>
  <section class="checkins" aria-label="背单词打卡记录">
    <button type="button" class="strip" :aria-expanded="open" aria-controls="vocabulary-checkin-calendar" @click="toggle">
      <span class="totals">
        <span v-if="week && week.currentStreak > 0" class="total">已连续打卡 <b>{{ week.currentStreak }}</b> 天</span>
        <span v-else class="total">已打卡 <b>{{ week ? week.totalCheckInDays : '—' }}</b> 天</span>
        <span class="streak">{{ week ? week.currentStreak > 0 ? `累计已打卡 ${week.totalCheckInDays} 天` : week.totalCheckInDays > 0 ? '每一天的坚持都算数' : '从今天开始积累' : '正在加载打卡记录…' }}</span>
      </span>
      <span class="week" aria-label="本周打卡">
        <span v-for="(day, index) in weekDays" :key="day.date" class="week-day">
          <i class="dot" :data-state="day.state" :aria-label="`周${weekdays[index]} ${checkInStateLabel[day.state] || '未到'}`"></i>
          <small aria-hidden="true">{{ weekdays[index] }}</small>
        </span>
      </span>
      <span class="chevron" aria-hidden="true"><span class="toggle-label">{{ open ? '收起日历' : '查看日历' }}</span> {{ open ? '▴' : '▾' }}</span>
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
.strip { display: flex; align-items: center; gap: 12px; width: 100%; padding: 10px 14px; font: inherit; text-align: left; color: var(--color-text-primary); background: var(--color-surface-elevated); border: 1px solid var(--color-border); border-radius: var(--radius-lg); box-shadow: var(--shadow-rest); cursor: pointer; }
.strip:hover { border-color: var(--color-border-hover); }
.strip:focus-visible { outline: 2px solid var(--color-brand); outline-offset: 2px; }
.totals { display: flex; flex-direction: column; gap: 2px; flex-shrink: 0; }
.total { font-size: 14px; font-weight: 600; } .total b { font-size: 24px; font-variant-numeric: tabular-nums; }
.streak { font-size: 12px; color: var(--color-text-tertiary); }
.week { flex: 1; display: grid; grid-template-columns: repeat(7, minmax(0, 1fr)); gap: 4px; min-width: 0; }
.week-day { display: flex; flex-direction: column; align-items: center; gap: 3px; }
.week-day small { font-size: 10px; color: var(--color-text-tertiary); }
.dot { width: 12px; height: 12px; border-radius: var(--radius-full); background: var(--color-surface-subtle); border: 1px solid var(--color-border); }
.dot[data-state="checkedIn"] { background: var(--color-accent-green); border-color: var(--color-accent-green); }
.dot[data-state="pending"] { border: 2px solid var(--color-brand); background: var(--color-surface-elevated); }
.dot[data-state="future"] { background: transparent; border-style: dashed; }
.chevron { flex-shrink: 0; font-size: 12px; color: var(--color-text-tertiary); }
.error { font-size: 12px; color: var(--color-accent-red); }
.loading { font-size: 12px; color: var(--color-text-tertiary); text-align: center; }
button.link { padding: 4px 8px; border: none; background: transparent; font: inherit; font-size: 14px; color: var(--color-text-secondary); cursor: pointer; }
button.link:disabled { opacity: 0.4; cursor: default; }
.calendar { display: flex; flex-direction: column; gap: 10px; padding: 14px; background: var(--color-surface-elevated); border: 1px solid var(--color-border); border-radius: var(--radius-lg); }
.calendar-nav { display: flex; align-items: center; justify-content: space-between; }
.calendar-nav h3 { font-size: 15px; font-weight: 600; }
/* Same look as the homework check-in CalendarGrid. */
.calendar-weekdays, .calendar-days { display: grid; grid-template-columns: repeat(7, 1fr); gap: 4px; }
.weekday-cell { text-align: center; font-size: 12px; font-weight: 500; color: var(--color-text-muted); padding: 4px 0; }
.day-cell { position: relative; aspect-ratio: 1; min-height: 36px; display: flex; flex-direction: column; align-items: center; justify-content: center; gap: 2px; border: 1px solid var(--color-border); border-radius: var(--radius-sm); background: var(--color-surface-elevated); }
.day-cell.is-placeholder { visibility: hidden; }
.day-cell.today { border-color: var(--color-brand); border-width: 2px; }
.day-cell.status-checkedIn { background: var(--color-accent-green-bg); border-color: var(--color-accent-green-border); }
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
.legend-dot.status-checkedIn { background: var(--color-accent-green-bg); border-color: var(--color-accent-green-border); }
.legend-dot.status-missed { background: var(--color-surface-subtle); }
.legend-dot.status-noPlan { border-style: dashed; }
.legend-dot.status-pending { border: 2px solid var(--color-brand); }
@media (max-width: 480px) { .strip { gap: 8px; padding: 8px 10px; } .total b { font-size: 20px; } .toggle-label { display: none; } }
</style>
