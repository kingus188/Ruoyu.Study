<template>
  <BaseDrawer :visible="visible" max-width="560px" drawer-class="teacher-task-drawer task-progress-drawer" :dismissal-locked="assignmentActive" @close="handleClose">
    <template #header>
      <h2 class="task-dialog-title">打卡详情</h2>
      <div class="task-dialog-tools">
        <HomeworkAssignmentActions v-if="homework" :homework="homework" :student-name="assignmentStudentName" :subject-name="getSubjectName(homework.subject)" @active-change="assignmentActive = $event" @saved="refreshAssignment" @deleted="assignmentDeleted" />
        <CloseButton variant="default" aria-label="关闭打卡详情" :disabled="assignmentActive" @click="handleClose" />
      </div>
    </template>

    <div class="progress-title-section">
      <span class="task-pill">打卡任务</span>
      <h2 class="progress-title">{{ homework?.title || taskTitle || '打卡任务' }}</h2>
      <p class="progress-subtitle">{{ subtitleText }}</p>
    </div>

    <template v-if="homework">
      <p v-if="homework.assignmentInstructions" class="assignment-instructions">{{ homework.assignmentInstructions }}</p>
      <HomeworkAttachments :attachments="homework.attachments" />
    </template>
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
      <button type="button" class="task-button task-button--secondary" @click="loadProgress">重试</button>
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
      <section class="progress-section">
        <div class="section-head">
          <h3>学生进度</h3>
          <span class="section-count">{{ resolvedProgressList.length }} 人</span>
        </div>
        <div class="student-rows" role="tablist" aria-label="选择学生">
          <button
            v-for="item in resolvedProgressList"
            :key="item.studentId"
            type="button"
            class="student-row"
            :class="{ active: item.studentId === selectedStudentId }"
            role="tab"
            :aria-selected="item.studentId === selectedStudentId"
            @click="selectedStudentId = item.studentId"
          >
            <span class="row-name">{{ item.studentName || '未知' }}</span>
            <span class="row-meter"><i :style="{ width: `${percentOf(item)}%` }"></i></span>
            <span class="row-days">{{ item.actualDays }} / {{ item.requiredDays }} 天</span>
            <span class="row-rate" :class="getRateClass(item.completionRate)">{{ percentOf(item) }}%</span>
          </button>
        </div>
      </section>

      <section class="progress-section">
        <div class="section-head">
          <h3>{{ selectedStudent?.studentName || '学生' }}的打卡日历</h3>
          <span v-if="selectedStudent" class="section-count">{{ selectedStudent.actualDays }} / {{ selectedStudent.requiredDays }} 天</span>
          <NudgeButton v-if="nudgeRequest" class="section-nudge" :request="nudgeRequest" />
        </div>
        <StudentCheckInCalendar
          :homework-id="homeworkId"
          :student-id="selectedStudentId"
          @today-state="calendarToday = $event"
        />
      </section>

      <p class="progress-note">
        <svg width="14" height="14" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.8" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true"><circle cx="12" cy="12" r="9"/><path d="M12 11v5M12 8h.01"/></svg>
        <span>打卡任务只能当天提交，教师在此只读查看日历与当天照片。点击已打卡日期查看照片。</span>
      </p>
    </template>
  </BaseDrawer>
</template>

<script setup lang="ts">
import HomeworkAssignmentActions from './HomeworkAssignmentActions.vue'
import HomeworkAttachments from '@shared/components/data/HomeworkAttachments.vue'
import { ref, watch, computed } from 'vue'
import { useAuth } from '@/composables/useAuth'
import { useEnumOptions } from '@/composables/useEnumOptions'
import { useHomework, type StudentProgress, type HomeworkListItem } from '@/composables/useHomework'
import BaseDrawer from '@shared/components/data/BaseDrawer.vue'
import CloseButton from '@shared/components/common/CloseButton.vue'
import StudentCheckInCalendar from './StudentCheckInCalendar.vue'
import NudgeButton from './NudgeButton.vue'
import { studentLink, type NudgeRequest } from '@/composables/useNudge'
import { checkInNudge, nudgeKey } from '@/utils/nudge'

const assignmentActive = ref(false)

const props = defineProps<{
  visible: boolean
  homeworkId: string | null
  studentId: string | null
  taskTitle?: string
}>()

const emit = defineEmits<{
  close: []
  changed: []
}>()

const { students } = useAuth()
const { getSubjectName } = useEnumOptions()
const { getStudentsProgress, fetchHomeworkDetail } = useHomework()
const homework = ref<HomeworkListItem | null>(null)
let detailGeneration = 0
const loadAssignment = async () => {
  const generation = ++detailGeneration
  homework.value = null
  if (!props.visible || !props.homeworkId) return
  try {
    const result = await fetchHomeworkDetail(props.homeworkId)
    if (generation === detailGeneration && props.visible) homework.value = result.success ? result.data ?? null : null
  } catch { /* Progress remains independently available. */ }
}
const refreshAssignment = async () => { await loadAssignment(); await loadProgress(); emit('changed') }
const assignmentDeleted = () => { emit('changed'); emit('close') }
watch(() => [props.visible, props.homeworkId], loadAssignment)

const loading = ref(false)
const errorMessage = ref('')
const progressList = ref<StudentProgress[]>([])
const assignmentStudentName = computed(() => students.value.find(student => student.id === props.studentId)?.name
  || progressList.value.find(student => student.studentId === props.studentId)?.studentName || '')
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

// Today's cell of the shown calendar; 催一下 appears only when today is inside the task and not checked in.
const calendarToday = ref<string | null>(null)
const nudgeRequest = computed<NudgeRequest | null>(() => {
  const student = selectedStudent.value
  const name = student ? students.value.find(item => item.id === student.studentId)?.name || student.studentName : ''
  if (!student || !props.homeworkId || calendarToday.value !== 'absent' || !name || name === student.studentId) return null
  // The batch id is not the student's own homework id, so the link opens their homework list.
  const text = checkInNudge({ title: homework.value?.title || props.taskTitle, actualDays: student.actualDays, requiredDays: student.requiredDays },
    name, studentLink({ go: 'homework', student: student.studentId }))
  return { key: nudgeKey('homework', student.studentId, props.homeworkId), studentName: name, text }
})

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

const percentOf = (item: StudentProgress): number =>
  item.requiredDays ? Math.min(100, Math.round(item.actualDays / item.requiredDays * 100)) : 0

const getRateClass = (rate: number): string => {
  const pct = rate * 100
  if (pct >= 80) return 'rate-high'
  if (pct >= 50) return 'rate-mid'
  return 'rate-low'
}
</script>

<style scoped>
.assignment-instructions { white-space: pre-wrap; overflow-wrap: anywhere; }
.progress-title-section {
  margin-bottom: 16px;
}

.progress-title {
  font-family: var(--font-display);
  font-size: 21px;
  font-weight: 600;
  color: var(--color-text-primary);
  margin: 9px 0 4px 0;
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

.task-pill {
  display: inline-flex;
  align-items: center;
  height: 22px;
  padding: 0 8px;
  border: 1px solid var(--color-border);
  border-radius: var(--radius-full);
  font-size: 11px;
  color: var(--color-text-secondary);
}

.progress-section {
  margin-top: 16px;
}

.section-head {
  display: flex;
  align-items: baseline;
  gap: 8px;
  margin-bottom: 8px;
}

.section-nudge { margin-left: auto; align-self: center; }

.section-head h3 {
  margin: 0;
  font-family: var(--font-display);
  font-size: 16px;
  font-weight: 600;
}

.section-count {
  font-family: var(--font-mono);
  font-size: 11px;
  color: var(--color-text-muted);
}

.student-rows {
  display: flex;
  flex-direction: column;
  gap: 2px;
}

.student-row {
  display: grid;
  grid-template-columns: minmax(48px, 5.5em) minmax(0, 1fr) auto 40px;
  align-items: center;
  gap: 10px;
  width: 100%;
  padding: 9px 8px;
  border: 0;
  border-radius: var(--radius-sm);
  background: transparent;
  font: inherit;
  text-align: left;
  cursor: pointer;
  transition: background 0.2s var(--ease-out-quart);
}

.student-row:hover {
  background: var(--color-surface-subtle);
}

.student-row.active {
  background: color-mix(in srgb, var(--color-brand) 10%, var(--color-surface-elevated));
}

.row-name {
  overflow: hidden;
  text-overflow: ellipsis;
  white-space: nowrap;
  font-size: 13px;
  font-weight: 600;
  color: var(--color-text-primary);
}

.row-meter {
  height: 6px;
  overflow: hidden;
  border-radius: var(--radius-full);
  background: var(--color-surface-subtle);
}

.row-meter i {
  display: block;
  height: 100%;
  border-radius: inherit;
  background: var(--color-brand);
}

.row-days {
  font-family: var(--font-mono);
  font-size: 11px;
  color: var(--color-text-tertiary);
  white-space: nowrap;
}

.row-rate {
  font-family: var(--font-mono);
  font-size: 11px;
  text-align: right;
}

.row-rate.rate-high { color: var(--color-accent-green); }
.row-rate.rate-mid { color: var(--color-accent-orange, #f59e0b); }
.row-rate.rate-low { color: var(--color-accent-red); }

.progress-note {
  display: flex;
  gap: 8px;
  margin: 14px 0 0;
  padding: 10px 12px;
  border: 1px solid var(--color-border);
  border-radius: var(--radius-sm);
  background: color-mix(in srgb, var(--color-surface-subtle) 60%, transparent);
  font-size: 12px;
  line-height: 1.6;
  color: var(--color-text-tertiary);
}

.progress-note svg {
  flex: none;
  margin-top: 3px;
}
</style>
