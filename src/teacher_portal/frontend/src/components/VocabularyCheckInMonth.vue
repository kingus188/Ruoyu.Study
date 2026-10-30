<template>
  <section class="checkin-month" aria-label="背单词打卡月历">
    <header class="month-head">
      <h3>打卡月历</h3>
      <div class="month-nav">
        <button type="button" aria-label="上个月" :disabled="!canBack || loading" @click="move(-1)">‹</button>
        <span>{{ monthLabel }}</span>
        <button type="button" aria-label="下个月" :disabled="!canForward || loading" @click="move(1)">›</button>
      </div>
    </header>
    <p v-if="error" class="month-error" role="alert">{{ error }} <button type="button" @click="load">重试</button></p>
    <p v-else-if="loading && !calendar" class="month-note" role="status">正在读取打卡记录…</p>
    <template v-if="calendar">
      <p class="month-summary">
        累计打卡 <b>{{ calendar.totalCheckInDays }}</b> 天 · 连续 <b>{{ calendar.currentStreak }}</b> 天
        · 本月完成 <b>{{ monthDone }}</b> / {{ monthCovered }} 天
      </p>
      <div class="month-grid" role="grid">
        <span v-for="label in WEEK" :key="label" class="month-weekday" aria-hidden="true">{{ label }}</span>
        <span v-for="index in leading" :key="`blank-${index}`" class="month-day blank" aria-hidden="true"></span>
        <span
          v-for="day in calendar.days"
          :key="day.date"
          class="month-day"
          :class="[`s-${day.state}`, { today: day.date === calendar.today }]"
          role="gridcell"
          :aria-label="`${day.date} ${STATE_LABELS[day.state]}`"
        >{{ Number(day.date.slice(8)) }}</span>
      </div>
      <p class="month-legend" aria-hidden="true">
        <span><i class="s-checkedIn"></i>完成</span><span><i class="s-missed"></i>未完成</span>
        <span><i class="s-pending"></i>今天待完成</span><span><i class="s-noPlan"></i>无安排</span>
      </p>
    </template>
  </section>
</template>

<script setup lang="ts">
import { ref, computed, watch, onUnmounted } from 'vue'
import { useAuth } from '@/composables/useAuth'
import type { CheckInState, RosterCheckIns } from '@/types/dailyRoster'

const props = defineProps<{ studentId: string; today: string }>()
const { apiFetch } = useAuth()
const WEEK = ['一', '二', '三', '四', '五', '六', '日']
const STATE_LABELS: Record<CheckInState, string> = { checkedIn: '已完成', missed: '未完成', noPlan: '无安排', pending: '今天待完成', future: '未到日期' }

const month = ref(props.today.slice(0, 7))
const calendar = ref<RosterCheckIns | null>(null)
const error = ref('')
const loading = ref(false)
let controller: AbortController | null = null
let generation = 0

const lastDay = (value: string) => {
  const [y, m] = value.split('-').map(Number)
  return new Date(Date.UTC(y, m, 0)).getUTCDate()
}
const shiftMonth = (value: string, step: number) => {
  const [y, m] = value.split('-').map(Number)
  return new Date(Date.UTC(y, m - 1 + step, 1)).toISOString().slice(0, 7)
}
const monthLabel = computed(() => `${month.value.slice(0, 4)}年${Number(month.value.slice(5))}月`)
const firstMonth = computed(() => calendar.value?.firstPlanDate?.slice(0, 7) ?? null)
const canBack = computed(() => !!firstMonth.value && month.value > firstMonth.value)
const canForward = computed(() => month.value < props.today.slice(0, 7))
// Monday-first grid offset of the first day.
const leading = computed(() => (new Date(`${month.value}-01T00:00:00Z`).getUTCDay() + 6) % 7)
const monthDone = computed(() => calendar.value?.days.filter(day => day.state === 'checkedIn').length ?? 0)
const monthCovered = computed(() => calendar.value?.days.filter(day => day.state === 'checkedIn' || day.state === 'missed' || day.state === 'pending').length ?? 0)

const load = async () => {
  controller?.abort()
  const request = new AbortController()
  controller = request
  const epoch = ++generation
  const id = props.studentId
  const target = month.value
  const current = () => !request.signal.aborted && generation === epoch && props.studentId === id && month.value === target
  loading.value = true
  error.value = ''
  try {
    const query = `from=${target}-01&to=${target}-${String(lastDay(target)).padStart(2, '0')}`
    const response = await apiFetch(`/api/admin/vocabulary/students/${encodeURIComponent(id)}/check-ins?${query}`, { signal: request.signal })
    const body = await response.json()
    if (!current()) return
    if (response.status !== 200 || body?.success !== true || !Array.isArray(body.data?.days)) {
      error.value = response.status === 403 ? '无权查看该学生的打卡记录' : '暂时无法读取打卡记录'
      return
    }
    calendar.value = body.data as RosterCheckIns
  } catch {
    if (current()) error.value = '暂时无法读取打卡记录'
  } finally {
    if (current()) loading.value = false
  }
}
const move = (step: number) => { month.value = shiftMonth(month.value, step) }

watch(() => props.studentId, () => { calendar.value = null; month.value = props.today.slice(0, 7) })
watch([() => props.studentId, month], () => { void load() }, { immediate: true })
onUnmounted(() => { generation++; controller?.abort() })
</script>

<style scoped>
.checkin-month { padding: 16px; border: 1px solid var(--color-border); border-radius: var(--radius-lg); background: var(--color-surface-elevated); }
.month-head { display: flex; align-items: center; justify-content: space-between; gap: 10px; margin-bottom: 8px; }
.month-head h3 { margin: 0; font-family: var(--font-display); font-size: 15px; font-weight: 600; }
.month-nav { display: flex; align-items: center; gap: 6px; font-size: 12.5px; color: var(--color-text-secondary); }
.month-nav button { width: 28px; height: 28px; border: 1px solid var(--color-border); border-radius: var(--radius-full); background: var(--color-surface-elevated); color: var(--color-text-secondary); font: inherit; font-size: 15px; line-height: 1; cursor: pointer; }
.month-nav button:disabled { opacity: .35; cursor: default; }
.month-summary { margin: 0 0 12px; font-size: 12.5px; color: var(--color-text-secondary); }
.month-summary b { font-family: var(--font-display); font-size: 15px; color: var(--color-text-primary); }
.month-grid { display: grid; grid-template-columns: repeat(7, minmax(0, 1fr)); gap: 4px; }
.month-weekday { padding-bottom: 2px; text-align: center; font-size: 10.5px; color: var(--color-text-muted); }
.month-day { display: grid; place-items: center; min-height: 34px; border-radius: var(--radius-sm); background: var(--color-surface); font-family: var(--font-mono); font-size: 11.5px; color: var(--color-text-secondary); }
.month-day.blank { background: transparent; }
.month-day.s-checkedIn { background: var(--color-accent-green-bg); color: var(--color-accent-green); box-shadow: inset 0 0 0 1px var(--color-accent-green-border); }
.month-day.s-missed { background: var(--color-accent-red-bg); color: var(--color-accent-red); }
.month-day.s-noPlan, .month-day.s-future { background: transparent; color: var(--color-text-muted); }
.month-day.s-pending { background: var(--color-surface-elevated); }
.month-day.today { box-shadow: inset 0 0 0 1.5px var(--color-brand); }
.month-legend { display: flex; flex-wrap: wrap; gap: 6px 14px; margin: 10px 0 0; font-size: 11px; color: var(--color-text-tertiary); }
.month-legend span { display: inline-flex; align-items: center; gap: 5px; }
.month-legend i { width: 10px; height: 10px; border-radius: 3px; }
.month-legend i.s-checkedIn { background: var(--color-accent-green); }
.month-legend i.s-missed { background: var(--color-accent-red-bg); box-shadow: inset 0 0 0 1px var(--color-accent-red); }
.month-legend i.s-pending { background: var(--color-surface-elevated); box-shadow: inset 0 0 0 1.5px var(--color-brand); }
.month-legend i.s-noPlan { box-shadow: inset 0 0 0 1px var(--color-border-hover); }
.month-note, .month-error { margin: 0 0 8px; font-size: 12.5px; color: var(--color-text-tertiary); }
.month-error { color: var(--color-accent-red); }
.month-error button { margin-left: 6px; padding: 2px 8px; border: 1px solid currentColor; border-radius: var(--radius-full); background: transparent; color: inherit; font: inherit; cursor: pointer; }
</style>
