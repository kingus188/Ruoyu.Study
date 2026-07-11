<template>
  <div class="calendar-grid">
    <!-- Header: window period + stats -->
    <div class="calendar-header">
      <div class="header-stat">
        <span class="stat-label">要求天数</span>
        <span class="stat-value">{{ requiredDays }}</span>
      </div>
      <div class="header-stat">
        <span class="stat-label">已完成</span>
        <span class="stat-value" :class="{ complete: actualDays >= requiredDays }">{{ actualDays }}</span>
      </div>
      <div class="header-stat">
        <span class="stat-label">今日</span>
        <span class="stat-value">{{ todayStr }}</span>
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
          :class="[`status-${day.status}`, { today: day.isToday, disabled: day.isFuture }]"
          :disabled="day.isFuture"
          @click="onDayClick(day)"
        >
          <span class="day-number">{{ day.dayOfMonth }}</span>
          <span v-if="day.imageCount > 0" class="day-badge">{{ day.imageCount }}</span>
          <span v-else-if="day.status === 'submitted' || day.status === 'late' || day.status === 'reviewed'" class="day-check">✓</span>
        </button>
      </div>

      <!-- Legend -->
      <div class="calendar-legend">
        <span class="legend-item"><span class="legend-dot status-submitted"></span>已提交</span>
        <span class="legend-item"><span class="legend-dot status-late"></span>迟到</span>
        <span class="legend-item"><span class="legend-dot status-reviewed"></span>已批阅</span>
        <span class="legend-item"><span class="legend-dot status-absent"></span>未提交</span>
      </div>
    </template>
  </div>
</template>

<script setup lang="ts">
import { ref, computed, onMounted, watch } from 'vue'
import { useHomework, type CalendarDay, type CalendarDayStatus } from '@/composables/useHomework'
import { useToast } from '@shared/composables/useToast'

const props = defineProps<{
  homeworkId: string
}>()

const emit = defineEmits<{
  'day-click': [day: CalendarDay]
}>()

const { fetchCalendar } = useHomework()
const { showToast } = useToast()

const weekdays = ['一', '二', '三', '四', '五', '六', '日']
const calendarDays = ref<CalendarDay[]>([])
const isLoading = ref(false)

const today = new Date()
const todayStr = computed(() => {
  const y = today.getFullYear()
  const m = String(today.getMonth() + 1).padStart(2, '0')
  const d = String(today.getDate()).padStart(2, '0')
  return `${m}/${d}`
})

const todayDateStr = computed(() => {
  const y = today.getFullYear()
  const m = String(today.getMonth() + 1).padStart(2, '0')
  const d = String(today.getDate()).padStart(2, '0')
  return `${y}-${m}-${d}`
})

const actualDays = computed(() => {
  return calendarDays.value.filter(d => d.status !== 'absent').length
})

// Build a full calendar grid from the sparse calendar data
const requiredDays = computed(() => {
  // Approximate from calendar data: count days in window
  return calendarDays.value.length
})

interface CalendarCell extends CalendarDay {
  isToday: boolean
  isFuture: boolean
  dayOfMonth: number
}

const calendarCells = computed<CalendarCell[]>(() => {
  return calendarDays.value.map(d => {
    const parts = d.date.split('-')
    const dayNum = parseInt(parts[2], 10) || 0
    return {
      ...d,
      isToday: d.date === todayDateStr.value,
      isFuture: d.date > todayDateStr.value,
      dayOfMonth: dayNum,
    }
  })
})

const loadCalendar = async () => {
  isLoading.value = true
  try {
    const result = await fetchCalendar(props.homeworkId)
    if (result.success && result.data) {
      calendarDays.value = result.data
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
  if (day.isFuture) return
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
  grid-template-columns: repeat(7, 1fr);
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
  grid-template-columns: repeat(7, 1fr);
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
}

.day-cell:hover:not(.disabled) {
  border-color: var(--color-border-hover);
  transform: scale(1.05);
}

.day-cell.disabled {
  opacity: 0.4;
  cursor: not-allowed;
}

.day-cell.today {
  border-color: var(--color-brand);
  border-width: 2px;
}

.day-cell.status-submitted {
  background: var(--color-accent-green-bg);
  border-color: var(--color-accent-green-border);
}

.day-cell.status-late {
  background: var(--color-accent-orange-bg);
  border-color: var(--color-accent-orange-border);
}

.day-cell.status-reviewed {
  background: var(--color-accent-blue-bg);
  border-color: var(--color-accent-blue-border);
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
.legend-dot.status-late { background: var(--color-accent-orange); }
.legend-dot.status-reviewed { background: var(--color-accent-blue); }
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
