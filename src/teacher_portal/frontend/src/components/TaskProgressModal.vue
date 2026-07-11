<template>
  <BaseDrawer :visible="visible" max-width="640px" drawer-class="task-progress-drawer" @close="handleClose">
    <template #header>
      <CloseButton variant="floating" @click="handleClose" />
    </template>

    <div class="progress-title-section">
      <h2 class="progress-title">学生打卡进度</h2>
      <p class="progress-subtitle">作业 {{ shortHomeworkId }}</p>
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

    <!-- Progress table -->
    <template v-else>
      <div class="progress-summary">
        <span>共 {{ resolvedProgressList.length }} 名学生</span>
        <button class="refresh-btn" :disabled="loading" @click="loadProgress">
          <svg width="14" height="14" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round">
            <polyline points="23 4 23 10 17 10"/>
            <path d="M20.49 15a9 9 0 1 1-2.12-9.36L23 10"/>
          </svg>
          刷新
        </button>
      </div>

      <div class="progress-table">
        <div class="table-head">
          <div class="col-name">学生</div>
          <div class="col-days">天数</div>
          <div class="col-rate">完成率</div>
          <div class="col-score">总分</div>
          <div class="col-status">状态</div>
          <div class="col-last">最后提交</div>
        </div>
        <div class="table-body">
          <div v-for="item in resolvedProgressList" :key="item.studentId" class="table-row">
            <div class="col-name">
              <span class="student-avatar">{{ getAvatarText(item.studentName) }}</span>
              <span class="student-name-text">{{ item.studentName || '未知' }}</span>
            </div>
            <div class="col-days">
              <span class="days-value">{{ item.actualDays }}/{{ item.requiredDays }}</span>
            </div>
            <div class="col-rate">
              <div class="rate-bar-wrapper">
                <div class="rate-bar">
                  <div class="rate-bar-fill" :style="{ width: `${Math.min(100, item.completionRate)}%` }" :class="getRateClass(item.completionRate)"></div>
                </div>
                <span class="rate-text">{{ item.completionRate }}%</span>
              </div>
            </div>
            <div class="col-score">
              <span class="score-value" :class="getScoreClass(item.finalScore)">{{ item.finalScore }}</span>
            </div>
            <div class="col-status">
              <span class="status-badge" :class="getStatusClass(item.status)">{{ getStatusText(item.status) }}</span>
            </div>
            <div class="col-last">
              <span class="last-text">{{ item.lastSubmittedOn ? formatDate(item.lastSubmittedOn) : '—' }}</span>
            </div>
          </div>
        </div>
      </div>
    </template>
  </BaseDrawer>
</template>

<script setup lang="ts">
import { ref, watch, computed } from 'vue'
import { useAuth } from '@/composables/useAuth'
import { useHomework, type StudentProgress } from '@/composables/useHomework'
import BaseDrawer from '@shared/components/data/BaseDrawer.vue'
import CloseButton from '@shared/components/common/CloseButton.vue'

const props = defineProps<{
  visible: boolean
  homeworkId: string | null
}>()

const emit = defineEmits<{
  close: []
}>()

const { students } = useAuth()
const { getStudentsProgress } = useHomework()

const loading = ref(false)
const errorMessage = ref('')
const progressList = ref<StudentProgress[]>([])

// Fix 3: 用 useAuth.students 本地列表反查学生姓名，避免后端 StudentProgressModel 无 name 字段时显示"未知"
const resolvedProgressList = computed(() =>
  progressList.value.map((item) => {
    if (item.studentName) return item
    const local = students.value.find((s) => s.id === item.studentId)
    return { ...item, studentName: local?.name || item.studentId }
  })
)

const shortHomeworkId = ref('')

const loadProgress = async () => {
  if (!props.homeworkId) return
  loading.value = true
  errorMessage.value = ''
  progressList.value = []

  try {
    const result = await getStudentsProgress(props.homeworkId)
    if (result.success) {
      progressList.value = result.data || []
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
    shortHomeworkId.value = props.homeworkId.slice(0, 8)
    loadProgress()
  } else {
    progressList.value = []
    errorMessage.value = ''
  }
})

const handleClose = () => {
  emit('close')
}

const getAvatarText = (name: string): string => {
  if (!name) return '?'
  return name.slice(0, 1)
}

const formatDate = (dateStr: string): string => {
  try {
    const date = new Date(dateStr)
    if (isNaN(date.getTime())) return dateStr
    const month = String(date.getMonth() + 1).padStart(2, '0')
    const day = String(date.getDate()).padStart(2, '0')
    return `${month}-${day}`
  } catch {
    return dateStr
  }
}

const getRateClass = (rate: number): string => {
  if (rate >= 80) return 'rate-high'
  if (rate >= 50) return 'rate-mid'
  return 'rate-low'
}

const getScoreClass = (score: number): string => {
  if (score >= 80) return 'score-high'
  if (score >= 60) return 'score-mid'
  return 'score-low'
}

const getStatusClass = (status: string): string => {
  const normalized = (status || '').toLowerCase()
  if (normalized === 'completed' || normalized === 'done' || normalized === '已完成') return 'status-done'
  if (normalized === 'in_progress' || normalized === 'active' || normalized === '进行中') return 'status-active'
  if (normalized === 'expired' || normalized === 'overdue' || normalized === '已过期') return 'status-expired'
  if (normalized === 'pending' || normalized === '待开始') return 'status-pending'
  return 'status-default'
}

const getStatusText = (status: string): string => {
  const normalized = (status || '').toLowerCase()
  if (normalized === 'completed' || normalized === 'done') return '已完成'
  if (normalized === 'in_progress' || normalized === 'active') return '进行中'
  if (normalized === 'expired' || normalized === 'overdue') return '已过期'
  if (normalized === 'pending') return '待开始'
  return status || '未知'
}
</script>

<style scoped>
.progress-title-section {
  margin-bottom: 20px;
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
  font-family: monospace;
}

.progress-loading {
  display: flex;
  flex-direction: column;
  align-items: center;
  justify-content: center;
  padding: 48px 20px;
  gap: 12px;
  color: var(--color-text-muted);
  font-size: 13px;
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

.progress-error {
  display: flex;
  flex-direction: column;
  align-items: center;
  justify-content: center;
  padding: 32px 20px;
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

.progress-empty {
  display: flex;
  flex-direction: column;
  align-items: center;
  justify-content: center;
  padding: 48px 20px;
  gap: 12px;
  color: var(--color-text-muted);
  font-size: 13px;
}

.progress-summary {
  display: flex;
  align-items: center;
  justify-content: space-between;
  padding: 8px 0 12px;
  font-size: 13px;
  color: var(--color-text-muted);
}

.refresh-btn {
  display: flex;
  align-items: center;
  gap: 4px;
  padding: 4px 10px;
  border: 1px solid var(--color-border);
  background: var(--color-surface);
  color: var(--color-text-secondary);
  border-radius: var(--radius-sm);
  font-size: 12px;
  cursor: pointer;
  transition: all 0.2s var(--ease-out-quart);
}

.refresh-btn:hover:not(:disabled) {
  border-color: var(--color-brand);
  color: var(--color-brand);
}

.refresh-btn:disabled {
  opacity: 0.5;
  cursor: not-allowed;
}

.progress-table {
  border: 1px solid var(--color-border-subtle);
  border-radius: var(--radius-md);
  overflow: hidden;
  background: var(--color-surface-elevated);
}

.table-head {
  display: grid;
  grid-template-columns: 1.4fr 0.8fr 1.2fr 0.6fr 0.9fr 0.9fr;
  gap: 4px;
  padding: 10px 12px;
  background: var(--color-surface-subtle);
  font-size: 12px;
  font-weight: 600;
  color: var(--color-text-muted);
  border-bottom: 1px solid var(--color-border-subtle);
}

.table-body {
  display: flex;
  flex-direction: column;
}

.table-row {
  display: grid;
  grid-template-columns: 1.4fr 0.8fr 1.2fr 0.6fr 0.9fr 0.9fr;
  gap: 4px;
  padding: 10px 12px;
  border-bottom: 1px solid var(--color-border-subtle);
  align-items: center;
  font-size: 13px;
  color: var(--color-text-primary);
}

.table-row:last-child {
  border-bottom: none;
}

.col-name {
  display: flex;
  align-items: center;
  gap: 8px;
  min-width: 0;
}

.student-avatar {
  width: 24px;
  height: 24px;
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

.student-name-text {
  font-size: 13px;
  font-weight: 500;
  color: var(--color-text-primary);
  white-space: nowrap;
  overflow: hidden;
  text-overflow: ellipsis;
}

.col-days {
  font-size: 13px;
  color: var(--color-text-secondary);
}

.days-value {
  font-variant-numeric: tabular-nums;
}

.col-rate {
  min-width: 0;
}

.rate-bar-wrapper {
  display: flex;
  align-items: center;
  gap: 6px;
}

.rate-bar {
  flex: 1;
  height: 6px;
  background: var(--color-border);
  border-radius: var(--radius-full);
  overflow: hidden;
  min-width: 40px;
}

.rate-bar-fill {
  height: 100%;
  border-radius: var(--radius-full);
  transition: width 0.3s var(--ease-out-quart);
}

.rate-bar-fill.rate-high {
  background: var(--color-accent-green);
}

.rate-bar-fill.rate-mid {
  background: var(--color-accent-orange, #f59e0b);
}

.rate-bar-fill.rate-low {
  background: var(--color-accent-red);
}

.rate-text {
  font-size: 12px;
  color: var(--color-text-muted);
  font-variant-numeric: tabular-nums;
  flex-shrink: 0;
}

.col-score {
  font-size: 13px;
}

.score-value {
  font-weight: 600;
  font-variant-numeric: tabular-nums;
}

.score-high {
  color: var(--color-accent-green);
}

.score-mid {
  color: var(--color-accent-orange, #f59e0b);
}

.score-low {
  color: var(--color-accent-red);
}

.col-status {
  display: flex;
}

.status-badge {
  display: inline-block;
  padding: 2px 8px;
  border-radius: var(--radius-full);
  font-size: 11px;
  font-weight: 500;
}

.status-done {
  background: var(--color-accent-green-bg);
  color: var(--color-accent-green);
}

.status-active {
  background: var(--color-accent-blue-bg);
  color: var(--color-accent-blue);
}

.status-expired {
  background: var(--color-accent-red-bg);
  color: var(--color-accent-red);
}

.status-pending {
  background: var(--color-surface-subtle);
  color: var(--color-text-muted);
}

.status-default {
  background: var(--color-surface-subtle);
  color: var(--color-text-muted);
}

.col-last {
  font-size: 12px;
  color: var(--color-text-muted);
}

.last-text {
  font-variant-numeric: tabular-nums;
}

@media (max-width: 540px) {
  .table-head,
  .table-row {
    grid-template-columns: 1.2fr 0.7fr 1fr 0.5fr 0.8fr 0.8fr;
    padding: 8px;
    font-size: 12px;
  }

  .student-avatar {
    width: 20px;
    height: 20px;
    font-size: 10px;
  }

  .student-name-text {
    font-size: 12px;
  }
}
</style>
