<template>
  <div class="calendar-grid">
    <!-- Header: window period + stats -->
    <div class="calendar-header">
      <div class="header-stat">
        <span class="stat-label">要求天数</span>
        <span class="stat-value">{{ requiredDays }}</span>
      </div>
      <div class="header-stat">
        <span class="stat-label">已提交</span>
        <span class="stat-value" :class="{ complete: actualDays >= requiredDays }">{{ actualDays }}</span>
      </div>
      <div class="header-stat">
        <span class="stat-label">完成率</span>
        <span class="stat-value" :class="{ complete: completionRate >= 100 }">{{ completionRate }}%</span>
      </div>
    </div>

    <!-- Loading -->
    <div v-if="isLoading" class="calendar-loading">
      <div class="global-spinner"></div>
      <span>加载日历...</span>
    </div>

    <!-- Calendar -->
    <template v-else>
      <div class="calendar-weekdays">
        <span v-for="d in weekdays" :key="d" class="weekday-cell">{{ d }}</span>
      </div>
      <div class="calendar-days">
        <button
          v-for="day in calendarCells"
          :key="day.date"
          class="day-cell"
          :class="[`status-${day.status}`, { today: day.isToday, disabled: !day.isClickable, 'is-placeholder': day.isPlaceholder }]"
          :disabled="!day.isClickable"
          :title="day.hint"
          @click="onDayClick(day)"
        >
          <template v-if="!day.isPlaceholder">
            <span class="day-number">{{ day.dayOfMonth }}</span>
            <span v-if="day.imageCount > 0" class="day-badge">{{ day.imageCount }}</span>
            <span v-else-if="day.status === 'submitted'" class="day-check">✓</span>
          </template>
        </button>
      </div>

      <!-- Legend -->
      <div class="calendar-legend">
        <span class="legend-item"><span class="legend-dot status-submitted"></span>已提交</span>
        <span class="legend-item"><span class="legend-dot status-absent"></span>未提交</span>
      </div>
    </template>
  </div>
</template>

<script setup lang="ts">
import { ref, computed, onMounted, watch } from 'vue'
import { useHomework, type CalendarDay, type CalendarViewModel } from '@/composables/useHomework'
import { useToast } from '@shared/composables/useToast'

const props = defineProps<{
  homeworkId: string
}>()

const emit = defineEmits<{
  'day-click': [day: CalendarDay]
  /** 日历加载完成后回传给父组件，避免父组件为了判断"今天是否已打卡"重复请求接口 */
  loaded: [view: CalendarViewModel]
}>()

const { fetchCalendar } = useHomework()
const { showToast } = useToast()

const weekdays = ['一', '二', '三', '四', '五', '六', '日']
const calendarView = ref<CalendarViewModel | null>(null)
const isLoading = ref(false)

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

// 每次拉日历时重算，避免长时间挂载后跨零点仍把昨天当成"今天"。
const todayDateStr = ref(localDateStr(new Date()))

const calendarDays = computed<CalendarDay[]>(() => calendarView.value?.submissions ?? [])

const requiredDays = computed(() => calendarView.value?.requiredDays ?? calendarDays.value.length)

const actualDays = computed(() => {
  return calendarDays.value.filter(d => d.status === 'submitted').length
})

const completionRate = computed(() => {
  if (requiredDays.value === 0) return 0
  return Math.round((actualDays.value / requiredDays.value) * 100)
})

interface CalendarCell extends CalendarDay {
  isToday: boolean
  dayOfMonth: number
  isPlaceholder: boolean
  /** 已打卡的日期可点开查看照片；今天未打卡时可点开签到；其余日期不可点 */
  isClickable: boolean
  hint: string
}

const calendarCells = computed<CalendarCell[]>(() => {
  const cells: CalendarCell[] = []

  // Prepend empty placeholder cells so the first date aligns under its weekday column.
  if (calendarDays.value.length > 0) {
    const offset = mondayWeekdayIndex(calendarDays.value[0].date)
    for (let i = 0; i < offset; i++) {
      cells.push({
        date: `placeholder-${i}`,
        status: 'absent',
        imageCount: 0,
        imagePaths: [],
        isToday: false,
        dayOfMonth: 0,
        isPlaceholder: true,
        isClickable: false,
        hint: '',
      })
    }
  }

  for (const d of calendarDays.value) {
    const parts = d.date.split('-')
    const dayNum = parseInt(parts[2], 10) || 0
    const isToday = d.date === todayDateStr.value
    const isSubmitted = d.status === 'submitted'
    cells.push({
      ...d,
      isToday,
      dayOfMonth: dayNum,
      isPlaceholder: false,
      isClickable: isSubmitted || isToday,
      hint: isSubmitted ? '查看当天打卡照片' : isToday ? '今日签到' : '',
    })
  }

  return cells
})

const loadCalendar = async () => {
  isLoading.value = true
  todayDateStr.value = localDateStr(new Date())
  try {
    const result = await fetchCalendar(props.homeworkId)
    if (result.success && result.data) {
      calendarView.value = result.data
      emit('loaded', result.data)
    } else {
      showToast(result.message || '获取日历失败', 'warning')
    }
  } catch {
    showToast('获取日历失败，请稍后重试', 'warning')
  } finally {
    isLoading.value = false
  }
}

const onDayClick = (day: CalendarCell) => {
  if (!day.isClickable) return
  emit('day-click', day)
}

onMounted(() => {
  loadCalendar()
})

watch(() => props.homeworkId, () => {
  loadCalendar()
})

defineExpose({
  refresh: loadCalendar,
})
</script>

<style scoped>
.calendar-grid {
  display: flex;
  flex-direction: column;
  gap: 12px;
}

.calendar-header {
  display: flex;
  gap: 16px;
  padding: 12px 16px;
  background: var(--color-surface-subtle);
  border-radius: var(--radius-md);
}

.header-stat {
  display: flex;
  flex-direction: column;
  gap: 2px;
}

.stat-label {
  font-size: 11px;
  color: var(--color-text-muted);
}

.stat-value {
  font-size: 18px;
  font-weight: 600;
  color: var(--color-text-primary);
}

.stat-value.complete {
  color: var(--color-accent-green);
}

.calendar-loading {
  display: flex;
  align-items: center;
  justify-content: center;
  gap: 8px;
  padding: 32px;
  color: var(--color-text-muted);
  font-size: 14px;
}

.calendar-weekdays {
  display: grid;
  grid-template-columns: repeat(7, minmax(0, 1fr));
  gap: 4px;
}

.weekday-cell {
  text-align: center;
  font-size: 12px;
  font-weight: 500;
  color: var(--color-text-muted);
  padding: 4px 0;
}

.calendar-days {
  display: grid;
  grid-template-columns: repeat(7, minmax(0, 1fr));
  gap: 4px;
}

.day-cell {
  position: relative;
  aspect-ratio: 1;
  border: 1px solid var(--color-border);
  border-radius: var(--radius-sm);
  background: var(--color-surface-elevated);
  cursor: pointer;
  transition: all 0.2s var(--ease-out-quart);
  display: flex;
  flex-direction: column;
  align-items: center;
  justify-content: center;
  gap: 2px;
  min-height: 40px;
  min-width: 0;
}

.day-cell:hover:not(.disabled) {
  border-color: var(--color-border-hover);
  transform: scale(1.05);
}

.day-cell.disabled {
  opacity: 0.4;
  cursor: not-allowed;
}

.day-cell.is-placeholder {
  visibility: hidden;
  pointer-events: none;
}

.day-cell.today {
  border-color: var(--color-brand);
  border-width: 2px;
}

.day-cell.status-submitted {
  background: var(--color-accent-green-bg);
  border-color: var(--color-accent-green-border);
}

.day-cell.status-absent {
  background: var(--color-surface-subtle);
}

.day-number {
  font-size: 13px;
  font-weight: 500;
  color: var(--color-text-primary);
}

.day-badge {
  font-size: 10px;
  color: var(--color-surface-elevated);
  background: var(--color-brand);
  border-radius: var(--radius-full);
  padding: 0 5px;
  min-width: 16px;
  text-align: center;
}

.day-check {
  font-size: 14px;
  color: var(--color-accent-green);
}

.calendar-legend {
  display: flex;
  flex-wrap: wrap;
  gap: 12px;
  padding: 8px 0;
}

.legend-item {
  display: inline-flex;
  align-items: center;
  gap: 4px;
  font-size: 12px;
  color: var(--color-text-muted);
}

.legend-dot {
  width: 10px;
  height: 10px;
  border-radius: var(--radius-sm);
}

.legend-dot.status-submitted { background: var(--color-accent-green); }
.legend-dot.status-absent { background: var(--color-surface-subtle); border: 1px solid var(--color-border); }

.global-spinner {
  width: 20px;
  height: 20px;
  border: 2px solid var(--color-border);
  border-top-color: var(--color-brand-lighter);
  border-radius: 50%;
  animation: spin 0.7s linear infinite;
}

@keyframes spin {
  to { transform: rotate(360deg); }
}
</style>
