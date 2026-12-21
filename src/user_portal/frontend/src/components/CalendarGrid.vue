<template>
  <CheckInCalendar
    :view="calendarView"
    :loading="isLoading"
    :error="loadError"
    :today="todayDateStr"
    @day-click="emit('day-click', $event)"
    @retry="loadCalendar"
  />
</template>

<script setup lang="ts">
// Reads the student's own check-in calendar; the shared CheckInCalendar draws it.
import { ref, onMounted, watch } from 'vue'
import CheckInCalendar from '@shared/components/data/CheckInCalendar.vue'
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

const calendarView = ref<CalendarViewModel | null>(null)
const isLoading = ref(false)
const loadError = ref('')

const localDateStr = (date: Date): string =>
  `${date.getFullYear()}-${String(date.getMonth() + 1).padStart(2, '0')}-${String(date.getDate()).padStart(2, '0')}`

// 每次拉日历时重算，避免长时间挂载后跨零点仍把昨天当成"今天"。
const todayDateStr = ref(localDateStr(new Date()))

let generation = 0
const loadCalendar = async () => {
  const current = ++generation
  isLoading.value = true
  loadError.value = ''
  todayDateStr.value = localDateStr(new Date())
  try {
    const result = await fetchCalendar(props.homeworkId)
    // A slower answer for the task shown before never replaces this one.
    if (current !== generation) return
    if (result.success && result.data) {
      calendarView.value = result.data
      emit('loaded', result.data)
    } else {
      loadError.value = result.message || '暂时读不到打卡日历'
    }
  } catch {
    if (current === generation) loadError.value = '暂时读不到打卡日历，请稍后重试'
  } finally {
    if (current === generation) isLoading.value = false
  }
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
