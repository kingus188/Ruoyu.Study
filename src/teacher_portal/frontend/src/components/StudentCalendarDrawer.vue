<template>
  <BaseDrawer :visible="visible" max-width="560px" drawer-class="student-calendar-drawer" @close="handleClose">
    <template #header>
      <CloseButton variant="floating" @click="handleClose" />
    </template>

    <div class="calendar-title-section">
      <h2 class="calendar-title">{{ studentName || '学生' }} 的打卡记录</h2>
      <p class="calendar-subtitle">{{ taskTitle || '打卡任务' }}</p>
    </div>

    <!-- Loading -->
    <div v-if="loading" class="calendar-loading">
      <div class="global-spinner"></div>
      <span>加载中...</span>
    </div>

    <!-- Error -->
    <div v-else-if="errorMessage" class="calendar-error">
      <svg width="32" height="32" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.5">
        <circle cx="12" cy="12" r="10"/>
        <line x1="12" y1="8" x2="12" y2="12"/>
        <line x1="12" y1="16" x2="12.01" y2="16"/>
      </svg>
      <span>{{ errorMessage }}</span>
      <button class="retry-btn" @click="loadCalendar">重试</button>
    </div>

    <template v-else>
      <div class="calendar-header">
        <div class="header-stat">
          <span class="stat-label">要求天数</span>
          <span class="stat-value">{{ requiredDays }}</span>
        </div>
        <div class="header-stat">
          <span class="stat-label">已打卡</span>
          <span class="stat-value" :class="{ complete: actualDays >= requiredDays }">{{ actualDays }}</span>
        </div>
        <div class="header-stat">
          <span class="stat-label">完成率</span>
          <span class="stat-value" :class="{ complete: completionRate >= 100 }">{{ completionRate }}%</span>
        </div>
      </div>

      <div class="calendar-weekdays">
        <span v-for="d in weekdays" :key="d" class="weekday-cell">{{ d }}</span>
      </div>
      <div class="calendar-days">
        <button
          v-for="day in calendarCells"
          :key="day.date"
          class="day-cell"
          :class="[`status-${day.status}`, { disabled: !day.isClickable, 'is-placeholder': day.isPlaceholder }]"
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

      <div class="calendar-legend">
        <span class="legend-item"><span class="legend-dot status-submitted"></span>已打卡（点击查看照片）</span>
        <span class="legend-item"><span class="legend-dot status-absent"></span>未打卡</span>
      </div>
    </template>

    <ImagePreview
      v-model:visible="showImagePreview"
      :image-urls="previewImageUrls"
      :thumbnail-urls="previewThumbUrls"
      :initial-index="previewImageIndex"
    />
  </BaseDrawer>
</template>

<script setup lang="ts">
import { ref, computed, watch } from 'vue'
import { useHomework, type CalendarDay, type CalendarViewModel } from '@/composables/useHomework'
import { useToast } from '@shared/composables/useToast'
import { resolveImageUrl } from '@shared/utils/url'
import BaseDrawer from '@shared/components/data/BaseDrawer.vue'
import CloseButton from '@shared/components/common/CloseButton.vue'
import ImagePreview from '@shared/components/data/ImagePreview.vue'

const props = defineProps<{
  visible: boolean
  /** 打卡批次的 representativeHomeworkId */
  homeworkId: string | null
  studentId: string | null
  studentName?: string
  taskTitle?: string
}>()

const emit = defineEmits<{
  close: []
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

const requiredDays = computed(() => calendarView.value?.requiredDays ?? calendarDays.value.length)

const actualDays = computed(() => calendarDays.value.filter(d => d.status === 'submitted').length)

const completionRate = computed(() => {
  if (requiredDays.value === 0) return 0
  return Math.round((actualDays.value / requiredDays.value) * 100)
})

/** Convert "YYYY-MM-DD" to Monday-first weekday index (Mon=0..Sun=6). */
const mondayWeekdayIndex = (dateStr: string): number => {
  const [y, m, d] = dateStr.split('-').map(Number)
  if (!y || !m || !d) return 0
  const dt = new Date(y, m - 1, d) // local-time to avoid a UTC shift on the date
  return (dt.getDay() + 6) % 7
}

interface CalendarCell extends CalendarDay {
  dayOfMonth: number
  isPlaceholder: boolean
  /** 教师视角只读：仅有照片的日期可点开查看 */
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
        dayOfMonth: 0,
        isPlaceholder: true,
        isClickable: false,
        hint: '',
      })
    }
  }

  for (const d of calendarDays.value) {
    const dayNum = parseInt(d.date.split('-')[2], 10) || 0
    const hasImages = d.imagePaths.length > 0
    cells.push({
      ...d,
      dayOfMonth: dayNum,
      isPlaceholder: false,
      isClickable: hasImages,
      hint: hasImages ? '查看当天打卡照片' : d.status === 'submitted' ? '当天没有照片' : '未打卡',
    })
  }

  return cells
})

const loadCalendar = async () => {
  if (!props.homeworkId || !props.studentId) return
  loading.value = true
  errorMessage.value = ''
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

const handleClose = () => {
  showImagePreview.value = false
  emit('close')
}

watch(() => props.visible, (newVal) => {
  if (newVal) {
    loadCalendar()
  } else {
    calendarView.value = null
    errorMessage.value = ''
    showImagePreview.value = false
  }
})
</script>

<style scoped>
.calendar-title-section {
  margin-bottom: 20px;
}

.calendar-title {
  font-size: 20px;
  font-weight: 600;
  color: var(--color-text-primary);
  margin: 0 0 4px 0;
}

.calendar-subtitle {
  font-size: 13px;
  color: var(--color-text-muted);
  margin: 0;
}

.calendar-loading,
.calendar-error {
  display: flex;
  flex-direction: column;
  align-items: center;
  justify-content: center;
  padding: 48px 20px;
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

.calendar-header {
  display: flex;
  gap: 20px;
  padding: 12px 16px;
  margin-bottom: 12px;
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
  font-variant-numeric: tabular-nums;
}

.stat-value.complete {
  color: var(--color-accent-green);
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
  margin-top: 4px;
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
  cursor: default;
}

.day-cell.is-placeholder {
  visibility: hidden;
  pointer-events: none;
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
  padding: 12px 0 0;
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
