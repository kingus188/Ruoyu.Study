<template>
  <BaseDrawer :visible="visible" max-width="560px" drawer-class="task-progress-drawer" @close="handleClose">
    <template #header>
      <CloseButton variant="floating" @click="handleClose" />
    </template>

    <div class="progress-title-section">
      <h2 class="progress-title">{{ taskTitle || '打卡任务' }}</h2>
      <p class="progress-subtitle">{{ subtitleText }}</p>
    </div>

    <!-- Loading -->
    <div v-if="loading" class="progress-loading">
      <div class="global-spinner"></div>
      <span>加载中...</span>
    </div>

    <!-- Error -->
    <div v-else-if="errorMessage" class="progress-error">
      <svg width="32" height="32" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.5">
        <circle cx="12" cy="12" r="10"/>
        <line x1="12" y1="8" x2="12" y2="12"/>
        <line x1="12" y1="16" x2="12.01" y2="16"/>
      </svg>
      <span>{{ errorMessage }}</span>
      <button class="retry-btn" @click="loadProgress">重试</button>
    </div>

    <!-- Empty -->
    <div v-else-if="resolvedProgressList.length === 0" class="progress-empty">
      <svg width="40" height="40" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.5">
        <path d="M17 21v-2a4 4 0 0 0-4-4H5a4 4 0 0 0-4 4v2"/>
        <circle cx="9" cy="7" r="4"/>
        <path d="M23 21v-2a4 4 0 0 0-3-3.87"/>
        <path d="M16 3.13a4 4 0 0 1 0 7.75"/>
      </svg>
      <span>暂无学生进度数据</span>
    </div>

    <template v-else>
      <!-- 学生切换：单学生任务不展示，避免多一层无意义的选择 -->
      <div v-if="resolvedProgressList.length > 1" class="student-tabs" role="tablist">
        <button
          v-for="item in resolvedProgressList"
          :key="item.studentId"
          class="student-tab"
          :class="{ active: item.studentId === selectedStudentId }"
          role="tab"
          :aria-selected="item.studentId === selectedStudentId"
          :title="`${item.studentName || '未知'} · ${item.actualDays}/${item.requiredDays} 天`"
          @click="selectedStudentId = item.studentId"
        >
          <span class="tab-avatar">{{ getAvatarText(item.studentName) }}</span>
          <span class="tab-name">{{ item.studentName || '未知' }}</span>
          <span class="tab-rate" :class="getRateClass(item.completionRate)">
            {{ Math.round(item.completionRate * 100) }}%
          </span>
        </button>
      </div>

      <StudentCheckInCalendar
        :homework-id="homeworkId"
        :student-id="selectedStudentId"
      />
    </template>
  </BaseDrawer>
</template>

<script setup lang="ts">
import { ref, watch, computed } from 'vue'
import { useAuth } from '@/composables/useAuth'
import { useHomework, type StudentProgress } from '@/composables/useHomework'
import BaseDrawer from '@shared/components/data/BaseDrawer.vue'
import CloseButton from '@shared/components/common/CloseButton.vue'
import StudentCheckInCalendar from './StudentCheckInCalendar.vue'

const props = defineProps<{
  visible: boolean
  homeworkId: string | null
  studentId: string | null
  taskTitle?: string
}>()

const emit = defineEmits<{
  close: []
}>()

const { students } = useAuth()
const { getStudentsProgress } = useHomework()

const loading = ref(false)
const errorMessage = ref('')
const progressList = ref<StudentProgress[]>([])
const selectedStudentId = ref<string | null>(null)

// 用 useAuth.students 本地列表反查学生姓名，避免后端 StudentProgressModel 无 name 字段时显示"未知"
const resolvedProgressList = computed(() =>
  progressList.value.map((item) => {
    if (item.studentName) return item
    const local = students.value.find((s) => s.id === item.studentId)
    return { ...item, studentName: local?.name || item.studentId }
  })
)

const selectedStudent = computed(() =>
  resolvedProgressList.value.find((item) => item.studentId === selectedStudentId.value) ?? null
)

const subtitleText = computed(() => {
  const count = resolvedProgressList.value.length
  if (count === 0) return '打卡记录'
  if (count === 1) return `${resolvedProgressList.value[0].studentName || '学生'} 的打卡记录`
  return `共 ${count} 名学生 · 当前查看 ${selectedStudent.value?.studentName || '学生'}`
})

const loadProgress = async () => {
  if (!props.homeworkId || !props.studentId) return
  loading.value = true
  errorMessage.value = ''
  progressList.value = []
  selectedStudentId.value = null

  try {
    const result = await getStudentsProgress(props.homeworkId, props.studentId)
    if (result.success) {
      progressList.value = result.data || []
      // 直接选中第一名学生，打开任务即可看到日历，不再多一层进入动作
      selectedStudentId.value = progressList.value[0]?.studentId ?? null
    } else {
      errorMessage.value = result.message || '获取进度失败'
    }
  } catch {
    errorMessage.value = '获取进度失败，请稍后重试'
  } finally {
    loading.value = false
  }
}

watch(() => props.visible, (newVal) => {
  if (newVal && props.homeworkId) {
    loadProgress()
  } else {
    progressList.value = []
    errorMessage.value = ''
    selectedStudentId.value = null
  }
})

const handleClose = () => {
  emit('close')
}

const getAvatarText = (name: string): string => {
  if (!name) return '?'
  return name.slice(0, 1)
}

const getRateClass = (rate: number): string => {
  const pct = rate * 100
  if (pct >= 80) return 'rate-high'
  if (pct >= 50) return 'rate-mid'
  return 'rate-low'
}
</script>

<style scoped>
.progress-title-section {
  margin-bottom: 16px;
}

.progress-title {
  font-size: 20px;
  font-weight: 600;
  color: var(--color-text-primary);
  margin: 0 0 4px 0;
}

.progress-subtitle {
  font-size: 13px;
  color: var(--color-text-muted);
  margin: 0;
}

.progress-loading,
.progress-error,
.progress-empty {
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

/* 学生较多时横向滚动，不挤压下方日历 */
.student-tabs {
  display: flex;
  gap: 6px;
  overflow-x: auto;
  padding-bottom: 10px;
  margin-bottom: 6px;
  scrollbar-width: thin;
  scrollbar-color: color-mix(in srgb, var(--color-border) 60%, transparent) transparent;
  -webkit-overflow-scrolling: touch;
}

.student-tabs::-webkit-scrollbar {
  height: 4px;
}

.student-tabs::-webkit-scrollbar-track {
  background: transparent;
}

.student-tabs::-webkit-scrollbar-thumb {
  background: color-mix(in srgb, var(--color-border) 60%, transparent);
  border-radius: 2px;
}

.student-tab {
  display: inline-flex;
  align-items: center;
  gap: 6px;
  flex-shrink: 0;
  padding: 6px 10px 6px 6px;
  border: 1px solid var(--color-border);
  border-radius: var(--radius-full);
  background: var(--color-surface-elevated);
  cursor: pointer;
  transition: all 0.2s var(--ease-out-quart);
}

.student-tab:hover {
  border-color: var(--color-border-hover);
}

.student-tab.active {
  border-color: var(--color-brand);
  background: var(--color-surface-subtle);
}

.tab-avatar {
  width: 22px;
  height: 22px;
  border-radius: 50%;
  background: var(--color-border);
  display: flex;
  align-items: center;
  justify-content: center;
  font-size: 11px;
  font-weight: 600;
  color: var(--color-text-secondary);
  flex-shrink: 0;
}

.student-tab.active .tab-avatar {
  background: var(--color-brand);
  color: var(--color-surface-elevated);
}

.tab-name {
  font-size: 13px;
  font-weight: 500;
  color: var(--color-text-primary);
  white-space: nowrap;
  max-width: 88px;
  overflow: hidden;
  text-overflow: ellipsis;
}

.tab-rate {
  font-size: 11px;
  font-variant-numeric: tabular-nums;
  flex-shrink: 0;
}

.tab-rate.rate-high { color: var(--color-accent-green); }
.tab-rate.rate-mid { color: var(--color-accent-orange, #f59e0b); }
.tab-rate.rate-low { color: var(--color-accent-red); }
</style>
