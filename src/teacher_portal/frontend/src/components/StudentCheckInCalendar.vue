<template>
  <div class="student-checkin-calendar">
    <CheckInCalendar
      :view="calendarView"
      :loading="loading"
      :error="errorMessage"
      :today="today"
      viewer="teacher"
      @day-click="onDayClick"
      @retry="loadCalendar"
    >
      <template v-if="$slots.action" #action><slot name="action" /></template>
    </CheckInCalendar>

    <ImagePreview
      v-model:visible="showImagePreview"
      :image-urls="previewImageUrls"
      :thumbnail-urls="previewThumbUrls"
      :initial-index="previewImageIndex"
    />
  </div>
</template>

<script setup lang="ts">
// Reads one student's check-in calendar for the teacher; the shared CheckInCalendar draws it read-only.
import { ref, computed, watch, onMounted } from 'vue'
import { useHomework, type CalendarDay, type CalendarViewModel } from '@/composables/useHomework'
import { resolveImageUrl } from '@shared/utils/url'
import CheckInCalendar from '@shared/components/data/CheckInCalendar.vue'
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

const loading = ref(false)
const errorMessage = ref('')
const calendarView = ref<CalendarViewModel | null>(null)

const showImagePreview = ref(false)
const previewImageUrls = ref<string[]>([])
const previewThumbUrls = ref<string[]>([])
const previewImageIndex = ref(0)

const pad = (n: number) => String(n).padStart(2, '0')
const ymd = (d: Date) => `${d.getFullYear()}-${pad(d.getMonth() + 1)}-${pad(d.getDate())}`
// Refreshed on every read, so a drawer left open past midnight moves on to the new day.
const today = ref(ymd(new Date()))

/** Today for the shown student, so the drawer can offer 催一下; null until the calendar is read. */
const todayState = computed<'submitted' | 'absent' | 'future' | 'out' | null>(() => {
  const view = calendarView.value
  if (!view) return null
  const start = view.windowStart?.slice(0, 10) || view.submissions[0]?.date.slice(0, 10) || ''
  const end = view.windowEnd?.slice(0, 10) || view.submissions[view.submissions.length - 1]?.date.slice(0, 10) || ''
  if (!start || today.value > end) return 'out'
  if (today.value < start) return 'future'
  return view.submissions.some(day => day.date.slice(0, 10) === today.value && day.status === 'submitted') ? 'submitted' : 'absent'
})
watch(todayState, state => emit('today-state', state), { immediate: true })

let generation = 0
const loadCalendar = async () => {
  if (!props.homeworkId || !props.studentId) return
  const current = ++generation
  loading.value = true
  errorMessage.value = ''
  today.value = ymd(new Date())
  // 切学生时先清空，避免短暂显示上一名学生的日历
  calendarView.value = null

  try {
    const result = await fetchStudentCalendar(props.homeworkId, props.studentId)
    // A slower answer for the student shown before never replaces this one.
    if (current !== generation) return
    if (result.success && result.data) {
      calendarView.value = result.data
    } else {
      errorMessage.value = result.message || '获取打卡日历失败'
    }
  } catch {
    if (current === generation) errorMessage.value = '获取打卡日历失败，请稍后重试'
  } finally {
    if (current === generation) loading.value = false
  }
}

/** 大图看全尺寸，缩略图先占位，复用 ImagePreview 的渐进加载 */
const onDayClick = (day: CalendarDay) => {
  if (day.imagePaths.length === 0) return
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
