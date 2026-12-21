<template>
  <BaseDrawer :visible="visible" max-width="560px" drawer-class="teacher-task-drawer task-progress-drawer" :dismissal-locked="assignmentActive" @close="handleClose">
    <template #header>
      <h2 class="dialog-title">打卡详情</h2>
      <div class="task-dialog-tools">
        <HomeworkAssignmentActions v-if="homework" :homework="homework" :student-name="assignmentStudentName" :subject-name="getSubjectName(homework.subject)" @active-change="assignmentActive = $event" @saved="refreshAssignment" @deleted="assignmentDeleted" />
        <CloseButton variant="quiet" aria-label="关闭打卡详情" :disabled="assignmentActive" @click="handleClose" />
      </div>
    </template>

    <SkeletonCard v-if="loading" variant="detail" :count="3" />

    <p v-else-if="errorMessage" class="ip-alert" role="alert">{{ errorMessage }} <button type="button" @click="loadProgress">重试</button></p>

    <div v-else class="content">
      <header class="detail-heading">
        <h2>{{ homework?.title || taskTitle || '打卡任务' }}</h2>
        <HomeworkContextTags v-if="homework" :homework="homework" :student-name="assignmentStudentName" :subject-name="getSubjectName(homework.subject)" />
        <p v-if="windowText" class="heading-sub">{{ windowText }}</p>
      </header>

      <!-- Historical batches may hold several students; a current task has one, so it goes straight to the calendar. -->
      <section v-if="resolvedProgressList.length > 1" class="student-section">
        <div class="section-head">
          <h3>学生</h3>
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
            <span class="row-meter" aria-hidden="true"><i :style="{ width: `${percentOf(item)}%` }"></i></span>
            <span class="row-days">已打卡 <b>{{ item.actualDays }}</b> / {{ item.requiredDays }} 天</span>
          </button>
        </div>
      </section>

      <section v-if="selectedStudentId" class="calendar-section">
        <div class="section-head">
          <h3>打卡日历</h3>
          <span v-if="resolvedProgressList.length > 1 && selectedStudent" class="section-count">{{ selectedStudent.studentName }}</span>
        </div>
        <StudentCheckInCalendar
          :homework-id="homeworkId"
          :student-id="selectedStudentId"
          @today-state="calendarToday = $event"
        >
          <template v-if="nudgeRequest" #action><NudgeButton class="section-nudge" :request="nudgeRequest" /></template>
        </StudentCheckInCalendar>
      </section>
      <p v-else class="progress-empty">还没有学生的打卡记录</p>

      <section v-if="homework?.assignmentInstructions" class="assignment-section">
        <h3>打卡要求</h3>
        <p class="text">{{ homework.assignmentInstructions }}</p>
      </section>
      <HomeworkAttachments v-if="homework" :fetcher="apiFetch" :student-id="homework.studentId" :attachments="homework.attachments" />
    </div>
  </BaseDrawer>
</template>

<script setup lang="ts">
import HomeworkAssignmentActions from './HomeworkAssignmentActions.vue'
import HomeworkContextTags from './HomeworkContextTags.vue'
import HomeworkAttachments from '@shared/components/data/HomeworkAttachments.vue'
import { ref, watch, computed } from 'vue'
import { useAuth } from '@/composables/useAuth'
import { useEnumOptions } from '@/composables/useEnumOptions'
import { useHomework, type StudentProgress, type HomeworkListItem } from '@/composables/useHomework'
import BaseDrawer from '@shared/components/data/BaseDrawer.vue'
import CloseButton from '@shared/components/common/CloseButton.vue'
import SkeletonCard from '@shared/components/common/SkeletonCard.vue'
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

const { students, apiFetch } = useAuth()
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

/** The task window, read from the assignment: "12月12日 – 12月25日 · 共 14 天". */
const windowText = computed(() => {
  const start = homework.value?.startDate?.slice(0, 10), days = homework.value?.periodDays
  const [y, m, d] = (start ?? '').split('-').map(Number)
  if (!y || !m || !d || !days) return ''
  const end = new Date(y, m - 1, d + days - 1)
  return `${m}月${d}日 – ${end.getMonth() + 1}月${end.getDate()}日 · 共 ${days} 天`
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

</script>

<style scoped>
.content { display: flex; flex-direction: column; gap: 20px; }
.detail-heading { display: flex; flex-direction: column; gap: 9px; min-width: 0; }
.detail-heading h2 { margin: 0; font-family: var(--font-display); font-size: 22px; font-weight: 600; line-height: 1.45; color: var(--color-text-primary); overflow-wrap: anywhere; }
.heading-sub { margin: 0; font-size: 12px; line-height: 1.6; color: var(--color-text-tertiary); font-variant-numeric: tabular-nums; }

.section-head { display: flex; align-items: baseline; gap: 8px; margin-bottom: 10px; }
.section-head h3, .assignment-section h3 { margin: 0; font-family: var(--font-display); font-size: 16px; font-weight: 600; color: var(--color-text-primary); }
.section-count { font-size: 12px; color: var(--color-text-tertiary); }

.assignment-section .text { margin: 6px 0 0; font-size: 13px; line-height: 1.65; color: var(--color-text-secondary); white-space: pre-wrap; overflow-wrap: anywhere; }

.progress-empty { margin: 0; padding: 32px 0; text-align: center; font-size: 13px; color: var(--color-text-muted); }

/* Historical batches: one row per student, the shown one marked. */
.student-rows {
  display: flex;
  flex-direction: column;
  overflow: hidden;
  border: 1px solid var(--color-border-subtle);
  border-radius: var(--radius-lg);
  background: var(--color-surface-elevated);
}
.student-row {
  position: relative;
  display: grid;
  grid-template-columns: minmax(48px, 6em) minmax(0, 1fr) auto;
  align-items: center;
  gap: 12px;
  width: 100%;
  min-height: 44px;
  padding: 8px 14px;
  border: 0;
  background: transparent;
  font: inherit;
  text-align: left;
  cursor: pointer;
  transition: background 0.2s var(--ease-out-quart);
}
.student-row + .student-row { border-top: 1px solid var(--color-border-subtle); }
.student-row.active { background: color-mix(in srgb, var(--color-brand) 7%, var(--color-surface-elevated)); }
.student-row.active::before { content: ''; position: absolute; top: 8px; bottom: 8px; left: 0; width: 3px; border-radius: 0 3px 3px 0; background: var(--color-brand); }
.student-row:focus-visible { outline: 2px solid var(--color-brand); outline-offset: -2px; }
@media (hover: hover) {
  .student-row:not(.active):hover { background: var(--color-surface-subtle); }
}
.row-name { overflow: hidden; text-overflow: ellipsis; white-space: nowrap; font-size: 14px; font-weight: 600; color: var(--color-text-primary); }
.row-meter { height: 6px; overflow: hidden; border-radius: var(--radius-full); background: var(--color-surface-subtle); }
.row-meter i { display: block; height: 100%; border-radius: inherit; background: var(--color-accent-green); }
.row-days { font-size: 12px; color: var(--color-text-tertiary); white-space: nowrap; font-variant-numeric: tabular-nums; }
.row-days b { font-weight: 600; color: var(--color-text-primary); }

@media (max-width: 767px) {
  .content { gap: 18px; }
  .detail-heading h2 { font-size: 19px; }
  .student-row { gap: 10px; padding: 8px 12px; }
}
</style>

<style>
/* The calendar sizes to its container, so the drawer keeps its full width instead of shrinking to fit. */
@media (min-width: 768px) {
  .drawer-overlay > .drawer-container.task-progress-drawer { width: min(560px, calc(100vw - 48px)); }
}
</style>
