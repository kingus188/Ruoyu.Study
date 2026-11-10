<template>
  <div class="checkin-calendar">
    <!-- Loading -->
    <div v-if="loading" class="calendar-loading">
      <div class="global-spinner"></div>
      <span>加载打卡日历...</span>
    </div>

    <!-- Error -->
    <div v-else-if="errorMessage" class="calendar-error">
      <svg width="28" height="28" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.5">
        <circle cx="12" cy="12" r="10"/>
        <line x1="12" y1="8" x2="12" y2="12"/>
        <line x1="12" y1="16" x2="12.01" y2="16"/>
      </svg>
      <span>{{ errorMessage }}</span>
      <button class="retry-btn" @click="loadCalendar">重试</button>
    </div>

    <template v-else-if="months.length">
      <div v-for="month in months" :key="month.key" class="calendar-month">
        <div class="month-head">
          <span class="month-title">{{ month.title }}</span>
          <span class="month-range">{{ rangeText }}</span>
        </div>
        <div class="calendar-weekdays">
          <span v-for="d in weekdays" :key="d" class="weekday-cell">{{ d }}</span>
        </div>
        <div class="calendar-days">
          <template v-for="(day, index) in month.cells" :key="day?.date ?? `blank-${index}`">
            <span v-if="!day" class="day-cell is-placeholder" aria-hidden="true"></span>
            <button
              v-else
              type="button"
              class="day-cell"
              :class="[`status-${day.state}`, { today: day.isToday, clickable: day.isClickable }]"
              :disabled="!day.isClickable"
              :title="day.hint"
              :aria-label="`${day.date} ${day.hint}`"
              @click="onDayClick(day)"
            >
              <span class="day-number">{{ day.dayOfMonth }}</span>
              <span v-if="day.imageCount > 0" class="day-badge">{{ day.imageCount }}</span>
            </button>
          </template>
        </div>
      </div>

      <div class="calendar-legend">
        <span class="legend-item"><span class="legend-dot status-submitted"></span>已打卡，点击看照片</span>
        <span class="legend-item"><span class="legend-dot status-absent"></span>未打卡</span>
        <span class="legend-item"><span class="legend-dot status-future"></span>未到日期</span>
        <span class="legend-item"><span class="legend-dot today"></span>今天</span>
      </div>
    </template>
    <p v-else class="calendar-empty">暂无打卡日历</p>

    <ImagePreview
      v-model:visible="showImagePreview"
      :image-urls="previewImageUrls"
      :thumbnail-urls="previewThumbUrls"
      :initial-index="previewImageIndex"
    />
  </div>
</template>

<script setup lang="ts">
import { ref, computed, watch, onMounted } from 'vue'
import { useHomework, type CalendarDay, type CalendarViewModel } from '@/composables/useHomework'
import { useToast } from '@shared/composables/useToast'
import { resolveImageUrl } from '@shared/utils/url'
import ImagePreview from '@shared/components/data/ImagePreview.vue'

const props = defineProps<{
  /** 打卡批次的 representativeHomeworkId */
  homeworkId: string | null
  studentId: string | null
}>()

const emit = defineEmits<{
  'today-state': [state: 'submitted' | 'absent' | 'future' | 'out' | null]
}>()

const { fetchStudentCalendar } = useHomework()
const { showToast } = useToast()

const weekdays = ['一', '二', '三', '四', '五', '六', '日']

const loading = ref(false)
const errorMessage = ref('')
const calendarView = ref<CalendarViewModel | null>(null)

const showImagePreview = ref(false)
const previewImageUrls = ref<string[]>([])
const previewThumbUrls = ref<string[]>([])
const previewImageIndex = ref(0)

const calendarDays = computed<CalendarDay[]>(() => calendarView.value?.submissions ?? [])


const pad = (n: number) => String(n).padStart(2, '0')
const ymd = (d: Date) => `${d.getFullYear()}-${pad(d.getMonth() + 1)}-${pad(d.getDate())}`
const parseDay = (iso: string) => {
  const [y, m, d] = iso.slice(0, 10).split('-').map(Number)
  return y && m && d ? new Date(y, m - 1, d) : null
}

interface CalendarCell extends CalendarDay {
  dayOfMonth: number
  /** out: outside the task window; future: in the window but not reached yet. */
  state: 'submitted' | 'absent' | 'future' | 'out'
  isToday: boolean
  /** 教师视角只读：仅有照片的日期可点开查看 */
  isClickable: boolean
  hint: string
}

const windowStart = computed(() => calendarView.value?.windowStart?.slice(0, 10) || calendarDays.value[0]?.date.slice(0, 10) || '')
const windowEnd = computed(() => calendarView.value?.windowEnd?.slice(0, 10) || calendarDays.value[calendarDays.value.length - 1]?.date.slice(0, 10) || '')
const rangeText = computed(() => windowStart.value && windowEnd.value ? `${windowStart.value} — ${windowEnd.value}` : '')

/** Whole months covering the task window, Monday first; days outside the window are shown faded. */
const months = computed(() => {
  const start = parseDay(windowStart.value), end = parseDay(windowEnd.value)
  if (!start || !end || end < start) return []
  const byDate = new Map(calendarDays.value.map(day => [day.date.slice(0, 10), day]))
  const today = ymd(new Date())
  const result: { key: string; title: string; cells: (CalendarCell | null)[] }[] = []
  for (let cursor = new Date(start.getFullYear(), start.getMonth(), 1); cursor <= end; cursor = new Date(cursor.getFullYear(), cursor.getMonth() + 1, 1)) {
    const year = cursor.getFullYear(), month = cursor.getMonth()
    const cells: (CalendarCell | null)[] = Array.from({ length: (cursor.getDay() + 6) % 7 }, () => null)
    const days = new Date(year, month + 1, 0).getDate()
    for (let dayOfMonth = 1; dayOfMonth <= days; dayOfMonth++) {
      const iso = ymd(new Date(year, month, dayOfMonth))
      const recorded = byDate.get(iso)
      const inWindow = iso >= windowStart.value && iso <= windowEnd.value
      const imagePaths = recorded?.imagePaths ?? []
      const state: CalendarCell['state'] = !inWindow ? 'out'
        : recorded?.status === 'submitted' ? 'submitted'
        : iso > today ? 'future' : 'absent'
      cells.push({
        date: iso,
        status: recorded?.status ?? 'absent',
        imageCount: recorded?.imageCount ?? 0,
        imagePaths,
        dayOfMonth,
        state,
        isToday: iso === today,
        isClickable: state === 'submitted' && imagePaths.length > 0,
        hint: state === 'submitted' ? (imagePaths.length ? '查看当天打卡照片' : '当天没有照片')
          : state === 'future' ? '未到日期' : state === 'out' ? '不在打卡周期内' : '未打卡',
      })
    }
    result.push({ key: `${year}-${month + 1}`, title: `${year} 年 ${month + 1} 月`, cells })
  }
  return result
})

/** Today's cell for the shown student, so the drawer can offer 催一下; null until read or outside the month grid. */
const todayState = computed<CalendarCell['state'] | null>(() => {
  const today = ymd(new Date())
  for (const month of months.value) {
    const cell = month.cells.find(item => item?.date === today)
    if (cell) return cell.state
  }
  return null
})
watch(todayState, state => emit('today-state', state), { immediate: true })

const loadCalendar = async () => {
  if (!props.homeworkId || !props.studentId) return
  loading.value = true
  errorMessage.value = ''
  // 切学生时先清空，避免短暂显示上一名学生的日历
  calendarView.value = null

  try {
    const result = await fetchStudentCalendar(props.homeworkId, props.studentId)
    if (result.success && result.data) {
      calendarView.value = result.data
    } else {
      errorMessage.value = result.message || '获取打卡日历失败'
    }
  } catch {
    errorMessage.value = '获取打卡日历失败，请稍后重试'
  } finally {
    loading.value = false
  }
}

/** 大图看全尺寸，缩略图先占位，复用 ImagePreview 的渐进加载 */
const onDayClick = (day: CalendarCell) => {
  if (!day.isClickable) return
  if (day.imagePaths.length === 0) {
    showToast('当天没有可查看的打卡照片', 'warning')
    return
  }
  previewImageUrls.value = day.imagePaths.map(p => buildImageUrl(p, 'full'))
  previewThumbUrls.value = day.imagePaths.map(p => buildImageUrl(p, 'medium'))
  previewImageIndex.value = 0
  showImagePreview.value = true
}

const buildImageUrl = (path: string, size: 'medium' | 'full'): string =>
  resolveImageUrl(`/api/image?path=${encodeURIComponent(path)}&size=${size}`) ?? ''

// 切学生/切任务时重新拉日历；挂载时的首次加载走 onMounted，不重复请求。
watch([() => props.homeworkId, () => props.studentId], () => {
  showImagePreview.value = false
  loadCalendar()
})

onMounted(loadCalendar)

defineExpose({ refresh: loadCalendar })
</script>

<style scoped>
.checkin-calendar {
  display: flex;
  flex-direction: column;
}

.calendar-loading,
.calendar-error {
  display: flex;
  flex-direction: column;
  align-items: center;
  justify-content: center;
  padding: 40px 20px;
  gap: 12px;
  color: var(--color-text-muted);
  font-size: 13px;
  text-align: center;
}

.retry-btn {
  padding: 6px 16px;
  border: 1px solid var(--color-border-hover);
  background: var(--color-surface);
  color: var(--color-text-secondary);
  border-radius: var(--radius-sm);
  font-size: 13px;
  cursor: pointer;
  transition: all 0.2s var(--ease-out-quart);
}

.retry-btn:hover {
  border-color: var(--color-brand);
  color: var(--color-brand);
}

.calendar-month {
  padding: 12px;
  border: 1px solid var(--color-border);
  border-radius: var(--radius-md);
  background: var(--color-surface-elevated);
}

.calendar-month + .calendar-month {
  margin-top: 10px;
}

.month-head {
  display: flex;
  align-items: baseline;
  justify-content: space-between;
  gap: 8px;
  margin-bottom: 10px;
}

.month-title {
  font-family: var(--font-display);
  font-size: 15px;
  font-weight: 600;
  color: var(--color-text-primary);
}

.month-range {
  font-family: var(--font-mono);
  font-size: 10.5px;
  color: var(--color-text-muted);
}

.calendar-weekdays {
  display: grid;
  grid-template-columns: repeat(7, 1fr);
  gap: 5px;
  margin-bottom: 5px;
}

.weekday-cell {
  text-align: center;
  font-size: 11px;
  color: var(--color-text-muted);
}

.calendar-days {
  display: grid;
  grid-template-columns: repeat(7, 1fr);
  gap: 5px;
}

.day-cell {
  position: relative;
  display: flex;
  flex-direction: column;
  align-items: center;
  justify-content: center;
  gap: 2px;
  aspect-ratio: 1;
  min-height: 38px;
  padding: 0;
  border: 1px solid var(--color-border);
  border-radius: var(--radius-sm);
  background: var(--color-surface);
  color: var(--color-text-tertiary);
  font: inherit;
  cursor: default;
}

.day-cell.is-placeholder {
  border: 0;
  background: transparent;
}

.day-cell.status-submitted {
  border-color: var(--color-accent-green-border);
  background: var(--color-accent-green-bg);
  color: var(--color-accent-green);
}

.day-cell.status-absent {
  background: var(--color-surface-subtle);
}

.day-cell.status-future {
  border-style: dashed;
  background: transparent;
  color: var(--color-text-muted);
  opacity: 0.7;
}

.day-cell.status-out {
  border-color: transparent;
  background: transparent;
  color: var(--color-text-muted);
  opacity: 0.45;
}

.day-cell.today {
  box-shadow: inset 0 0 0 1.5px var(--color-brand);
  color: var(--color-brand);
  font-weight: 600;
}

.day-cell.clickable {
  cursor: pointer;
  transition: transform 0.2s var(--ease-out-quart), box-shadow 0.2s var(--ease-out-quart);
}

.day-cell.clickable:hover {
  transform: translateY(-1px);
  box-shadow: var(--shadow-hover);
}

.day-number {
  font-family: var(--font-mono);
  font-size: 12px;
  line-height: 1;
}

.day-badge {
  min-width: 14px;
  padding: 0 4px;
  border-radius: var(--radius-full);
  background: var(--color-accent-green);
  color: var(--paper-high);
  font-family: var(--font-mono);
  font-size: 9px;
  line-height: 14px;
  text-align: center;
}

.calendar-legend {
  display: flex;
  flex-wrap: wrap;
  gap: 6px 14px;
  margin-top: 10px;
}

.legend-item {
  display: inline-flex;
  align-items: center;
  gap: 5px;
  font-size: 11px;
  color: var(--color-text-tertiary);
}

.legend-dot {
  width: 9px;
  height: 9px;
  border-radius: 3px;
}

.legend-dot.status-submitted { background: var(--color-accent-green); }
.legend-dot.status-absent { background: var(--color-surface-subtle); border: 1px solid var(--color-border); }
.legend-dot.status-future { border: 1px dashed var(--color-border-hover); }
.legend-dot.today { box-shadow: inset 0 0 0 1.5px var(--color-brand); }

@media (min-width: 600px) {
  .day-cell { aspect-ratio: auto; height: 46px; }
}

.calendar-empty {
  margin: 0;
  padding: 24px 0;
  text-align: center;
  font-size: 13px;
  color: var(--color-text-muted);
}

.global-spinner {
  width: 28px;
  height: 28px;
  border: 2.5px solid var(--color-border);
  border-top-color: var(--color-brand);
  border-radius: 50%;
  animation: spin 0.7s linear infinite;
}

@keyframes spin {
  to { transform: rotate(360deg); }
}
</style>
