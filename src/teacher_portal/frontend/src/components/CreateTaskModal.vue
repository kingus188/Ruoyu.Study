<template>
  <BaseDrawer :visible="visible" max-width="560px" drawer-class="create-task-drawer" @close="handleClose">
    <template #header>
      <CloseButton variant="floating" @click="handleClose" />
    </template>

    <!-- Title -->
    <div class="modal-title-section">
      <h2 class="modal-title">新建任务</h2>
      <p class="modal-subtitle">为学生指派作业或打卡任务</p>
    </div>

    <!-- Segmented: 通用作业 / 打卡任务 / 背单词 -->
    <div class="segmented-bar">
      <button
        class="segmented-btn"
        :class="{ active: taskType === 'normal' }"
        @click="switchTaskType('normal')"
      >
        通用作业
      </button>
      <button
        class="segmented-btn"
        :class="{ active: taskType === 'periodic' }"
        @click="switchTaskType('periodic')"
      >
        打卡任务
      </button>
      <button
        class="segmented-btn"
        :class="{ active: taskType === 'vocabulary' }"
        @click="switchTaskType('vocabulary')"
      >
        背单词
      </button>
    </div>

    <!-- Student multi-select -->
    <div class="form-section">
      <div class="section-label">
        <span>选择学生</span>
        <span v-if="selectedStudentIds.length > 0" class="section-count">已选 {{ selectedStudentIds.length }} 人</span>
      </div>
      <div v-if="students.length === 0" class="empty-hint">暂无可指派的学生</div>
      <div v-else class="student-checkbox-list">
        <label
          v-for="student in students"
          :key="student.id"
          class="student-checkbox-item"
          :class="{ checked: selectedStudentIds.includes(student.id) }"
        >
          <input
            type="checkbox"
            :value="student.id"
            :checked="selectedStudentIds.includes(student.id)"
            @change="toggleStudent(student.id)"
          />
          <span class="checkbox-mark"></span>
          <span class="student-name-text">{{ student.name }}</span>
          <span v-if="student.isDefault" class="default-badge">默认</span>
        </label>
      </div>
    </div>

    <!-- Subject selector (only when multiple subjects) -->
    <div v-if="teacherSubjects.length > 1" class="form-section">
      <div class="section-label">
        <span>学科 <span class="required-mark">*</span></span>
      </div>
      <div class="subject-select-wrapper">
        <select v-model="selectedSubjectValue" class="subject-select">
          <option :value="null" disabled>请选择学科</option>
          <option v-for="subj in teacherSubjects" :key="subj" :value="subj">
            {{ getSubjectName(subj) }}
          </option>
        </select>
      </div>
    </div>

    <!-- Title input -->
    <div class="form-section">
      <div class="section-label">
        <span>作业标题 <span class="required-mark">*</span></span>
      </div>
      <input
        v-model="title"
        type="text"
        class="text-input"
        placeholder="请输入作业标题"
        maxlength="100"
      />
    </div>

    <div class="form-section">
      <div class="section-label">
        <span>详情及要求（可选）</span>
        <span class="section-hint">学生可在作业详情中查看</span>
      </div>
      <textarea
        v-model="assignmentInstructions"
        class="text-input textarea-input"
        placeholder="例如：完成第 1—5 题，书写过程清晰；打卡时上传当天练习照片"
        maxlength="2000"
        rows="4"
      ></textarea>
      <div class="input-counter">{{ assignmentInstructions.length }}/2000</div>
    </div>

    <template v-if="taskType === 'normal'">
      <div class="form-section task-specific-section">
        <div class="section-label">
          <span>批阅方式 <span class="required-mark">*</span></span>
          <span class="section-hint">学生提交前可见</span>
        </div>
        <div class="grading-options">
          <label
            v-for="option in gradingOptions"
            :key="option.value"
            class="grading-option"
            :class="{ active: gradingType === option.value }"
          >
            <input v-model="gradingType" type="radio" :value="option.value" />
            <span>{{ option.label }}</span>
          </label>
        </div>
        <label v-if="gradingType === 'Points'" class="max-score-field">
          <span>满分</span>
          <input
            v-model.number="maxScore"
            type="number"
            min="0.01"
            max="10000"
            step="0.01"
            class="text-input"
          />
          <span>分</span>
        </label>
      </div>

      <!-- Normal: deadline date; submitted as the end of the selected local day. -->
      <div class="form-section task-specific-section">
        <div class="section-label">
          <span>截止日期（可选）</span>
          <span class="section-hint">截止至当日 24:00</span>
        </div>
        <input
          v-model="deadline"
          type="date"
          class="text-input"
        />
      </div>
    </template>

    <!-- Periodic: task parameters -->
    <template v-else-if="taskType === 'periodic'">
      <div class="form-row task-specific-section">
        <div class="form-section form-col">
          <div class="section-label">
            <span>连续天数 <span class="required-mark">*</span></span>
          </div>
          <input
            v-model.number="periodDays"
            type="number"
            min="1"
            class="text-input"
            placeholder="如 10"
          />
        </div>
        <div class="form-section form-col">
          <div class="section-label">
            <span>开始日期 <span class="required-mark">*</span></span>
          </div>
          <input
            v-model="startDate"
            type="date"
            class="text-input"
          />
        </div>
      </div>
    </template>

    <!-- Vocabulary: 背单词计划参数 -->
    <template v-else>
      <div v-if="!hasEnglishSubject" class="empty-hint vocab-subject-hint">
        背单词任务需要英语学科权限，当前账号未授权英语学科
      </div>
      <template v-else>
        <div class="form-section task-specific-section">
          <div class="section-label">
            <span>选择词书 <span class="required-mark">*</span></span>
            <span class="section-hint">词库来自背单词词库</span>
          </div>
          <select v-model="selectedBookId" class="subject-select">
            <option :value="''" disabled>{{ vocabBooksLoading ? '词书加载中...' : '请选择词书' }}</option>
            <option v-for="book in vocabBooks" :key="book.id" :value="book.id">
              {{ book.bookName }}
            </option>
          </select>
        </div>

        <div v-if="selectedBookId" class="form-section">
          <div class="section-label">
            <span>单元范围（可选）</span>
            <span class="section-hint">不选 = 整本书</span>
          </div>
          <div v-if="vocabUnitsLoading" class="empty-hint">单元加载中...</div>
          <div v-else-if="vocabUnits.length === 0" class="empty-hint">该书没有可选单元，将按整本书学习</div>
          <div v-else class="unit-chip-list">
            <label
              v-for="unit in vocabUnits"
              :key="unit.id"
              class="unit-chip"
              :class="{ checked: selectedUnitIds.includes(unit.id) }"
            >
              <input
                type="checkbox"
                :value="unit.id"
                :checked="selectedUnitIds.includes(unit.id)"
                @change="toggleUnit(unit.id)"
              />
              <span>{{ getVocabUnitDisplayName(unit) }}</span>
            </label>
          </div>
        </div>

        <div class="form-section">
          <div class="section-label">
            <span>每日新词数量 <span class="required-mark">*</span></span>
            <span class="section-hint">1 - 200</span>
          </div>
          <input
            v-model.number="dailyNewWords"
            type="number"
            min="1"
            max="200"
            class="text-input"
            placeholder="如 20"
          />
        </div>

        <!-- 选中学生时显示其已有计划（教师将接管） -->
        <div v-if="vocabPlanHints.length > 0" class="form-section">
          <div class="section-label">
            <span>已有计划</span>
            <span class="section-hint">指派后将由教师接管</span>
          </div>
          <div class="plan-hint-list">
            <div v-for="hint in vocabPlanHints" :key="hint.studentId" class="plan-hint-item">
              <span class="plan-hint-name">{{ hint.studentName }}</span>
              <span v-if="hint.state === 'loading'" class="plan-hint-text">查询中...</span>
              <span v-else-if="hint.state === 'error'" class="plan-hint-text plan-hint-error">计划信息获取失败</span>
              <span v-else-if="hint.plan" class="plan-hint-text">
                将接管该计划（每日 {{ hint.plan.dailyNewWords }} 词{{ hint.plan.controller === 'Teacher' ? '，当前由教师控制' : '' }}）
              </span>
              <span v-else class="plan-hint-text">无进行中计划，将新建</span>
            </div>
          </div>
        </div>
      </template>
    </template>

    <!-- Submit button -->
    <div class="submit-section">
      <button
        class="submit-btn"
        :disabled="!canSubmit || isSubmitting"
        @click="handleSubmit"
      >
        <span v-if="isSubmitting" class="btn-spinner"></span>
        <span>{{ isSubmitting ? '创建中...' : '创建' }}</span>
      </button>
    </div>

    <!-- Result panel -->
    <div v-if="resultPanel" class="result-panel" :class="{ success: resultPanel.success, fail: !resultPanel.success }">
      <div class="result-header">
        <div class="result-icon">
          <svg v-if="resultPanel.success" width="24" height="24" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2.5">
            <polyline points="20 6 9 17 4 12"/>
          </svg>
          <svg v-else width="24" height="24" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2.5">
            <circle cx="12" cy="12" r="10"/>
            <line x1="15" y1="9" x2="9" y2="15"/>
            <line x1="9" y1="9" x2="15" y2="15"/>
          </svg>
        </div>
        <span class="result-title">{{ resultPanel.success ? `已给 ${resultPanel.createdCount} 名学生创建任务` : '创建失败' }}</span>
      </div>

      <div v-if="resultPanel.success" class="result-list">
        <div v-for="(item, idx) in resultPanel.results" :key="idx" class="result-item">
          <span class="result-student-name">{{ item.studentName }}</span>
          <div class="result-item-right">
            <span v-if="item.statusLabel" class="result-status-label">{{ item.statusLabel }}</span>
            <span v-else-if="item.success" class="result-homework-id">{{ item.homeworkId }}</span>
            <span v-else class="result-error-text">{{ item.errorMessage || '创建失败' }}</span>
          </div>
        </div>
      </div>

      <div v-else class="result-error-detail">
        {{ resultPanel.errorMessage }}
      </div>
    </div>
  </BaseDrawer>
</template>

<script setup lang="ts">
import { ref, computed, watch } from 'vue'
import { useAuth } from '@/composables/useAuth'
import { useEnumOptions } from '@/composables/useEnumOptions'
import { useHomework, type GradingType, type TaskType } from '@/composables/useHomework'
import {
  useVocabulary,
  getVocabErrorMessage,
  getVocabUnitDisplayName,
  type VocabCatalogBook,
  type VocabCatalogUnit,
  type VocabPlan,
  type VocabAssignStatus,
} from '@/composables/useVocabulary'
import { useToast } from '@shared/composables/useToast'
import BaseDrawer from '@shared/components/data/BaseDrawer.vue'
import CloseButton from '@shared/components/common/CloseButton.vue'

const props = defineProps<{
  visible: boolean
}>()

const emit = defineEmits<{
  close: []
  created: []
}>()

const { students, teacherSubjects } = useAuth()
const { enumOptions } = useEnumOptions()
const { showToast } = useToast()
const { createNormalHomework, createPeriodicTask } = useHomework()
const {
  fetchStudentPlan,
  fetchCatalogBooks,
  fetchCatalogUnits,
  assignVocabularyPlans,
} = useVocabulary()

const taskType = ref<TaskType>('normal')
const selectedStudentIds = ref<string[]>([])
const selectedSubjectValue = ref<number | null>(null)
const title = ref('')
const assignmentInstructions = ref('')
const deadline = ref('')
const gradingType = ref<GradingType>('Points')
const maxScore = ref<number>(100)
const gradingOptions: { value: GradingType; label: string }[] = [
  { value: 'Percentage', label: '正确率' },
  { value: 'Points', label: '分数制' },
  { value: 'CommentOnly', label: '仅评语' },
]

// Periodic fields
const periodDays = ref<number>(7)
const startDate = ref('')

// Vocabulary fields
const vocabBooks = ref<VocabCatalogBook[]>([])
const vocabBooksLoading = ref(false)
const vocabBooksLoaded = ref(false)
const vocabUnits = ref<VocabCatalogUnit[]>([])
const vocabUnitsLoading = ref(false)
const selectedBookId = ref('')
const selectedUnitIds = ref<string[]>([])
const dailyNewWords = ref<number>(20)
const vocabOperationId = ref('')
const vocabAttemptFailed = ref(false)

interface VocabPlanHint {
  studentId: string
  studentName: string
  state: 'loading' | 'ready' | 'error'
  plan: VocabPlan | null
}
const vocabPlanHints = ref<VocabPlanHint[]>([])

const hasEnglishSubject = computed(() => teacherSubjects.value.includes(3))

const newOperationId = (): string =>
  (typeof crypto !== 'undefined' && 'randomUUID' in crypto)
    ? crypto.randomUUID()
    : `${Date.now()}-${Math.random().toString(16).slice(2)}`

const todayDateString = (): string => {
  const d = new Date()
  const y = d.getFullYear()
  const m = String(d.getMonth() + 1).padStart(2, '0')
  const day = String(d.getDate()).padStart(2, '0')
  return `${y}-${m}-${day}`
}

const endOfLocalDayIso = (date: string): string => {
  const [year, month, day] = date.split('-').map(Number)
  return new Date(year, month - 1, day, 23, 59, 59, 999).toISOString()
}

const isSubmitting = ref(false)
const resultPanel = ref<{
  success: boolean
  createdCount: number
  results: { studentName: string; success: boolean; homeworkId?: string; errorMessage?: string; statusLabel?: string }[]
  errorMessage?: string
} | null>(null)

const VOCAB_STATUS_LABELS: Record<VocabAssignStatus, string> = {
  created: '已新建计划',
  adopted: '已接管计划',
  alreadyAssigned: '已指派（作业已存在）',
  failed: '',
}

// Auto-fill subject when only one subject
watch(teacherSubjects, (subjects) => {
  if (subjects.length === 1) {
    selectedSubjectValue.value = subjects[0]
  }
}, { immediate: true })

const getSubjectName = (subj: number): string => {
  const option = enumOptions.value.subjects.find(s => s.value === subj)
  return option?.displayName || `学科 ${subj}`
}

const canSubmit = computed(() => {
  if (selectedStudentIds.value.length === 0) return false
  if (!title.value.trim()) return false
  if (taskType.value === 'vocabulary') {
    // 背单词固定为英语学科，教师须有英语授权；学科选择器不适用。
    if (!hasEnglishSubject.value) return false
    if (!selectedBookId.value) return false
    if (!Number.isInteger(dailyNewWords.value) || dailyNewWords.value < 1 || dailyNewWords.value > 200) return false
    return true
  }
  if (teacherSubjects.value.length > 1 && selectedSubjectValue.value === null) return false
  if (taskType.value === 'normal' && gradingType.value === 'Points') {
    if (!Number.isFinite(maxScore.value) || maxScore.value < 0.01 || maxScore.value > 10000) return false
    const scaledMaxScore = maxScore.value * 100
    if (Math.abs(scaledMaxScore - Math.round(scaledMaxScore)) > 1e-8) return false
  }
  if (taskType.value === 'periodic') {
    if (periodDays.value < 1) return false
    if (!startDate.value) return false
  }
  return true
})

const switchTaskType = (type: TaskType) => {
  taskType.value = type
  resultPanel.value = null
}

const toggleStudent = (studentId: string) => {
  const idx = selectedStudentIds.value.indexOf(studentId)
  if (idx >= 0) {
    selectedStudentIds.value = selectedStudentIds.value.filter(id => id !== studentId)
  } else {
    selectedStudentIds.value = [...selectedStudentIds.value, studentId]
  }
}

const toggleUnit = (unitId: string) => {
  const idx = selectedUnitIds.value.indexOf(unitId)
  if (idx >= 0) {
    selectedUnitIds.value = selectedUnitIds.value.filter(id => id !== unitId)
  } else {
    selectedUnitIds.value = [...selectedUnitIds.value, unitId]
  }
}

// 背单词：懒加载词书列表（首次切到该类型时）。
watch(taskType, (type) => {
  if (type === 'vocabulary' && !vocabBooksLoaded.value && !vocabBooksLoading.value) {
    vocabBooksLoading.value = true
    fetchCatalogBooks()
      .then((result) => {
        if (result.success) vocabBooks.value = result.data ?? []
        else showToast(result.message || '词书列表加载失败', 'warning')
      })
      .finally(() => {
        vocabBooksLoading.value = false
        vocabBooksLoaded.value = true
      })
  }
})

// 背单词：切换词书后重置单元选择并加载单元。
watch(selectedBookId, (bookId) => {
  selectedUnitIds.value = []
  vocabUnits.value = []
  if (!bookId) return
  vocabUnitsLoading.value = true
  fetchCatalogUnits(bookId)
    .then((result) => {
      if (result.success) vocabUnits.value = result.data ?? []
      else showToast(result.message || '单元列表加载失败', 'warning')
    })
    .finally(() => {
      vocabUnitsLoading.value = false
    })
})

// 背单词：选中学生变化时查询其当前计划，提示"将接管该计划"。
watch(
  () => [taskType.value, selectedStudentIds.value.slice()] as const,
  ([type, studentIds]) => {
    if (type !== 'vocabulary') {
      vocabPlanHints.value = []
      return
    }
    const selected = studentIds.map((id) => ({
      studentId: id,
      studentName: students.value.find(s => s.id === id)?.name || id,
      state: 'loading' as const,
      plan: null as VocabPlan | null,
    }))
    vocabPlanHints.value = selected
    if (selected.length === 0) return

    void Promise.all(
      selected.map(async (hint) => {
        const result = await fetchStudentPlan(hint.studentId)
        const target = vocabPlanHints.value.find(h => h.studentId === hint.studentId)
        if (!target) return
        if (result.success) {
          target.state = 'ready'
          target.plan = result.data?.active ?? null
        } else {
          target.state = 'error'
        }
      })
    )
  }
)

// 背单词：失败后修改任何参数都会改变重放内容，需要新的 operationId；纯重试保持原值。
watch(
  () => [
    selectedStudentIds.value.slice(),
    selectedBookId.value,
    selectedUnitIds.value.slice(),
    dailyNewWords.value,
    title.value,
    assignmentInstructions.value,
  ] as const,
  () => {
    if (vocabAttemptFailed.value) {
      vocabOperationId.value = newOperationId()
    }
  },
  { deep: false }
)

const handleClose = () => {
  emit('close')
}

// Clear the draft so the next open starts empty instead of repeating what was just created.
const resetForm = () => {
  selectedStudentIds.value = []
  title.value = ''
  assignmentInstructions.value = ''
  deadline.value = ''
  gradingType.value = 'Points'
  maxScore.value = 100
  periodDays.value = 7
  startDate.value = todayDateString()
  selectedBookId.value = ''
  selectedUnitIds.value = []
  vocabUnits.value = []
  dailyNewWords.value = 20
  vocabPlanHints.value = []
  vocabAttemptFailed.value = false
  resultPanel.value = null
}

// Fully successful creation closes the drawer, so a second click can no longer
// resubmit the same draft and produce duplicate tasks.
const finishWithSuccess = (message: string) => {
  showToast(message, 'success')
  emit('created')
  resetForm()
  emit('close')
}

// Reset form when modal opens
watch(() => props.visible, (newVal) => {
  if (newVal) {
    resultPanel.value = null
    isSubmitting.value = false
    vocabAttemptFailed.value = false
    vocabOperationId.value = newOperationId()
    if (!startDate.value) {
      startDate.value = todayDateString()
    }
  }
})

const handleSubmit = async () => {
  if (!canSubmit.value || isSubmitting.value) return

  isSubmitting.value = true
  resultPanel.value = null

  const subject = selectedSubjectValue.value ?? teacherSubjects.value[0] ?? 0

  try {
    if (taskType.value === 'normal') {
      // Normal: POST /api/homework for each student (one student per call)
      const results: { studentName: string; success: boolean; homeworkId?: string; errorMessage?: string }[] = []
      const createdStudentIds: string[] = []

      for (const studentId of selectedStudentIds.value) {
        const student = students.value.find(s => s.id === studentId)
        try {
          const result = await createNormalHomework({
            studentId,
            subject,
            title: title.value.trim(),
            assignmentInstructions: assignmentInstructions.value.trim() || undefined,
            gradingType: gradingType.value,
            maxScore: gradingType.value === 'Points' ? maxScore.value : undefined,
            deadline: deadline.value ? endOfLocalDayIso(deadline.value) : undefined,
          })

          if (result.success) {
            createdStudentIds.push(studentId)
            results.push({ studentName: student?.name || studentId, success: true, homeworkId: result.homeworkId })
          } else {
            results.push({ studentName: student?.name || studentId, success: false, errorMessage: result.message })
          }
        } catch {
          // One student failing must not abort the loop, otherwise the already
          // created students are lost from the result and get duplicated on retry.
          results.push({ studentName: student?.name || studentId, success: false, errorMessage: '创建失败，请稍后重试' })
        }
      }

      const successCount = createdStudentIds.length

      if (successCount === results.length) {
        // All students created: close the drawer instead of leaving the result panel open.
        finishWithSuccess(`已给 ${successCount} 名学生创建作业`)
      } else {
        // Keep the panel open so the teacher can see which students failed, but drop the
        // students already created so retrying only covers the ones that failed.
        selectedStudentIds.value = selectedStudentIds.value.filter(id => !createdStudentIds.includes(id))

        resultPanel.value = {
          success: successCount > 0,
          createdCount: successCount,
          results,
        }

        if (successCount > 0) {
          showToast(`已给 ${successCount} 名学生创建作业，${results.length - successCount} 名失败`, 'warning')
          emit('created')
        } else {
          showToast(results[0]?.errorMessage || '创建作业失败', 'warning')
        }
      }
    } else if (taskType.value === 'periodic') {
      // Periodic: POST /api/admin/homework/periodic (batch)
      const result = await createPeriodicTask({
        studentIds: selectedStudentIds.value,
        subject,
        title: title.value.trim(),
        assignmentInstructions: assignmentInstructions.value.trim() || undefined,
        periodDays: periodDays.value,
        startDate: startDate.value,
      })

      if (result.success) {
        // The periodic endpoint creates the whole batch in one transaction, so a
        // successful response means every selected student got a task: close the
        // drawer instead of leaving it open for an accidental second submit.
        // 打卡任务进度仍可从"作业本"列表点开对应批次卡片查看。
        const createdCount = result.homeworkIds?.length || selectedStudentIds.value.length
        finishWithSuccess(`已给 ${createdCount} 名学生创建打卡任务`)
      } else {
        const results = selectedStudentIds.value.map(studentId => {
          const student = students.value.find(s => s.id === studentId)
          return {
            studentName: student?.name || studentId,
            success: false,
            errorMessage: result.message,
          }
        })

        resultPanel.value = {
          success: false,
          createdCount: 0,
          results,
          errorMessage: result.message,
        }

        showToast(result.message || '创建打卡任务失败', 'warning')
      }
    } else {
      // Vocabulary: POST /api/admin/vocabulary/assign（BFF 编排：建/接管计划 + 布置作业）
      const operationId = vocabOperationId.value || newOperationId()
      const result = await assignVocabularyPlans({
        studentIds: selectedStudentIds.value,
        bookId: selectedBookId.value,
        unitIds: selectedUnitIds.value.slice(),
        dailyNewWords: dailyNewWords.value,
        title: title.value.trim(),
        assignmentInstructions: assignmentInstructions.value.trim() || undefined,
        operationId,
      })
      if (result.operationId) {
        vocabOperationId.value = result.operationId
      }

      const results = result.results.map(item => ({
        studentName: item.studentName,
        success: item.status !== 'failed',
        homeworkId: item.homeworkId,
        statusLabel: item.status === 'failed' ? undefined : VOCAB_STATUS_LABELS[item.status],
        errorMessage: item.status === 'failed'
          ? item.message || getVocabErrorMessage(item.errorCode, '指派失败，请重试')
          : undefined,
      }))

      const successCount = results.filter(r => r.success).length
      const failedCount = results.length - successCount

      if (failedCount === 0) {
        vocabAttemptFailed.value = false
        finishWithSuccess(`已给 ${successCount} 名学生指派背单词任务`)
      } else {
        // 保留面板展示逐学生结果；重试沿用同一 operationId（已成功的学生从选择中移除）。
        vocabAttemptFailed.value = true
        selectedStudentIds.value = selectedStudentIds.value.filter(id => {
          const item = result.results.find(r => r.studentId === id)
          return !item || item.status === 'failed'
        })

        resultPanel.value = {
          success: successCount > 0,
          createdCount: successCount,
          results,
        }

        if (successCount > 0) {
          showToast(`已指派 ${successCount} 名学生，${failedCount} 名失败`, 'warning')
          emit('created')
        } else if (results.length === 0) {
          resultPanel.value = {
            success: false,
            createdCount: 0,
            results: [],
            errorMessage: result.message || '指派失败，请稍后重试',
          }
          showToast(result.message || '指派失败，请稍后重试', 'warning')
        } else {
          showToast(results.find(r => !r.success)?.errorMessage || '指派失败，请重试', 'warning')
        }
      }
    }
  } catch {
    resultPanel.value = {
      success: false,
      createdCount: 0,
      results: [],
      errorMessage: '创建失败，请稍后重试',
    }
    showToast('创建失败，请稍后重试', 'warning')
  } finally {
    isSubmitting.value = false
  }
}
</script>

<style scoped>
:global(.create-task-drawer) {
  width: min(560px, 100%);
  height: min(760px, 90vh);
}

@media (min-width: 768px) {
  :global(.create-task-drawer) {
    width: min(560px, calc(100vw - 48px));
  }
}

.modal-title-section {
  margin-bottom: 20px;
}

.modal-title {
  font-size: 20px;
  font-weight: 600;
  color: var(--color-text-primary);
  margin: 0 0 4px 0;
}

.modal-subtitle {
  font-size: 13px;
  color: var(--color-text-muted);
  margin: 0;
}

.segmented-bar {
  display: flex;
  gap: 4px;
  padding: 4px;
  background: var(--color-surface);
  border-radius: var(--radius-md);
  border: 1px solid var(--color-border-subtle);
  margin-bottom: 20px;
}

.segmented-bar.segmented-sm {
  margin-bottom: 0;
}

.segmented-btn {
  flex: 1;
  padding: 8px 12px;
  border: none;
  background: transparent;
  border-radius: var(--radius-sm);
  font-size: 14px;
  font-weight: 500;
  color: var(--color-text-tertiary);
  cursor: pointer;
  transition: all 0.2s var(--ease-out-quart);
  white-space: nowrap;
}

.segmented-btn:hover {
  color: var(--color-text-secondary);
  background: var(--color-surface-subtle);
}

.segmented-btn.active {
  background: var(--color-brand);
  color: var(--color-surface-elevated);
}

.segmented-sm .segmented-btn {
  padding: 6px 10px;
  font-size: 13px;
}

.form-section {
  margin-bottom: 16px;
}

.form-row {
  display: flex;
  gap: 12px;
}

.form-col {
  flex: 1;
}

.task-specific-section {
  min-height: 67px;
}

.grading-options {
  display: grid;
  grid-template-columns: repeat(3, minmax(0, 1fr));
  gap: 8px;
}

.grading-option {
  padding: 9px 8px;
  border: 1px solid var(--color-border);
  border-radius: var(--radius-sm);
  background: var(--color-surface);
  color: var(--color-text-secondary);
  font-size: 13px;
  text-align: center;
  cursor: pointer;
  transition: all 0.2s var(--ease-out-quart);
}

.grading-option:hover {
  border-color: var(--color-border-hover);
}

.grading-option.active {
  border-color: var(--color-brand);
  background: color-mix(in srgb, var(--color-brand) 7%, var(--color-surface-elevated));
  color: var(--color-text-primary);
  font-weight: 600;
}

.grading-option input {
  position: absolute;
  opacity: 0;
  pointer-events: none;
}

.max-score-field {
  display: grid;
  grid-template-columns: auto minmax(0, 150px) auto;
  align-items: center;
  gap: 8px;
  margin-top: 10px;
  color: var(--color-text-secondary);
  font-size: 13px;
}

.section-label {
  display: flex;
  align-items: center;
  justify-content: space-between;
  font-size: 13px;
  font-weight: 500;
  color: var(--color-text-secondary);
  margin-bottom: 8px;
}

.section-count {
  font-size: 12px;
  color: var(--color-accent-blue);
  font-weight: 400;
}

.section-hint {
  font-size: 12px;
  color: var(--color-text-muted);
  font-weight: 400;
}

.required-mark {
  color: var(--color-accent-red);
}

.empty-hint {
  font-size: 13px;
  color: var(--color-text-muted);
  padding: 16px 12px;
  text-align: center;
  background: var(--color-surface);
  border-radius: var(--radius-md);
  border: 1px dashed var(--color-border);
}

.student-checkbox-list {
  display: flex;
  flex-direction: column;
  gap: 6px;
  max-height: 200px;
  overflow-y: auto;
}

.student-checkbox-item {
  display: flex;
  align-items: center;
  gap: 10px;
  padding: 10px 12px;
  background: var(--color-surface);
  border: 1px solid var(--color-border);
  border-radius: var(--radius-sm);
  cursor: pointer;
  transition: all 0.2s var(--ease-out-quart);
}

.student-checkbox-item:hover {
  border-color: var(--color-border-hover);
  background: var(--color-surface-subtle);
}

.student-checkbox-item.checked {
  border-color: var(--color-brand);
  background: color-mix(in srgb, var(--color-brand) 5%, var(--color-surface-elevated));
}

.student-checkbox-item input[type="checkbox"] {
  position: absolute;
  opacity: 0;
  pointer-events: none;
}

.checkbox-mark {
  width: 18px;
  height: 18px;
  border: 2px solid var(--color-border-hover);
  border-radius: var(--radius-sm);
  flex-shrink: 0;
  display: flex;
  align-items: center;
  justify-content: center;
  transition: all 0.2s var(--ease-out-quart);
}

.student-checkbox-item.checked .checkbox-mark {
  background: var(--color-brand);
  border-color: var(--color-brand);
}

.student-checkbox-item.checked .checkbox-mark::after {
  content: '';
  width: 5px;
  height: 9px;
  border: solid var(--color-surface-elevated);
  border-width: 0 2px 2px 0;
  transform: rotate(45deg);
}

.student-name-text {
  font-size: 14px;
  color: var(--color-text-primary);
  flex: 1;
}

.default-badge {
  font-size: 11px;
  color: var(--color-text-muted);
  background: var(--color-surface-subtle);
  padding: 2px 8px;
  border-radius: var(--radius-full);
}

.vocab-subject-hint {
  text-align: left;
  color: var(--color-accent-orange);
  border-color: var(--color-accent-orange-border);
  background: var(--color-accent-orange-bg);
}

.unit-chip-list {
  display: flex;
  flex-wrap: wrap;
  gap: 8px;
}

.unit-chip {
  display: inline-flex;
  align-items: center;
  gap: 6px;
  padding: 6px 12px;
  background: var(--color-surface);
  border: 1px solid var(--color-border);
  border-radius: var(--radius-full);
  font-size: 13px;
  color: var(--color-text-secondary);
  cursor: pointer;
  transition: all 0.2s var(--ease-out-quart);
}

.unit-chip:hover {
  border-color: var(--color-border-hover);
}

.unit-chip.checked {
  border-color: var(--color-brand);
  background: color-mix(in srgb, var(--color-brand) 7%, var(--color-surface-elevated));
  color: var(--color-text-primary);
  font-weight: 600;
}

.unit-chip input {
  position: absolute;
  opacity: 0;
  pointer-events: none;
}

.unit-chip.checked::before {
  content: '';
  width: 6px;
  height: 6px;
  border-radius: 50%;
  background: var(--color-brand);
}

.plan-hint-list {
  display: flex;
  flex-direction: column;
  gap: 6px;
  max-height: 140px;
  overflow-y: auto;
}

.plan-hint-item {
  display: flex;
  align-items: center;
  gap: 8px;
  padding: 8px 12px;
  background: var(--color-surface);
  border: 1px solid var(--color-border-subtle);
  border-radius: var(--radius-sm);
}

.plan-hint-name {
  font-size: 13px;
  font-weight: 500;
  color: var(--color-text-primary);
  flex-shrink: 0;
}

.plan-hint-text {
  font-size: 12px;
  color: var(--color-text-muted);
}

.plan-hint-error {
  color: var(--color-accent-red);
}

.subject-select-wrapper {
  position: relative;
}

.subject-select {
  width: 100%;
  padding: 10px 12px;
  border: 1px solid var(--color-border);
  border-radius: var(--radius-sm);
  background: var(--color-surface);
  color: var(--color-text-primary);
  font-size: 14px;
  cursor: pointer;
  appearance: none;
  background-image: url("data:image/svg+xml,%3Csvg xmlns='http://www.w3.org/2000/svg' width='12' height='12' viewBox='0 0 24 24' fill='none' stroke='%2364748b' stroke-width='2'%3E%3Cpolyline points='6 9 12 15 18 9'/%3E%3C/svg%3E");
  background-repeat: no-repeat;
  background-position: right 12px center;
  padding-right: 36px;
}

.subject-select:focus {
  outline: none;
  border-color: var(--color-brand);
}

.text-input {
  width: 100%;
  padding: 10px 12px;
  border: 1px solid var(--color-border);
  border-radius: var(--radius-sm);
  background: var(--color-surface);
  color: var(--color-text-primary);
  font-size: 14px;
  transition: border-color 0.2s var(--ease-out-quart);
}

.text-input:focus {
  outline: none;
  border-color: var(--color-brand);
}

.text-input::placeholder {
  color: var(--color-text-muted);
}

.textarea-input {
  min-height: 96px;
  resize: vertical;
  line-height: 1.6;
  font-family: inherit;
}

.input-counter {
  margin-top: 5px;
  text-align: right;
  font-size: 11px;
  color: var(--color-text-muted);
}

.field-error {
  font-size: 12px;
  color: var(--color-accent-red);
  margin-top: -8px;
  margin-bottom: 16px;
}

.submit-section {
  margin-top: 24px;
}

.submit-btn {
  width: 100%;
  padding: 12px 20px;
  border: none;
  background: var(--color-brand);
  color: var(--color-surface-elevated);
  border-radius: var(--radius-md);
  font-size: 15px;
  font-weight: 600;
  cursor: pointer;
  display: flex;
  align-items: center;
  justify-content: center;
  gap: 8px;
  transition: all 0.2s var(--ease-out-quart);
}

.submit-btn:hover:not(:disabled) {
  background: var(--color-brand-light);
}

.submit-btn:active:not(:disabled) {
  transform: scale(0.98);
}

.submit-btn:disabled {
  opacity: 0.5;
  cursor: not-allowed;
}

.btn-spinner {
  width: 16px;
  height: 16px;
  border: 2px solid color-mix(in srgb, var(--color-surface-elevated) 30%, transparent);
  border-top-color: var(--color-surface-elevated);
  border-radius: 50%;
  animation: spin 0.6s linear infinite;
}

@keyframes spin {
  to { transform: rotate(360deg); }
}

.result-panel {
  margin-top: 20px;
  padding: 16px;
  border-radius: var(--radius-md);
  border: 1px solid;
}

.result-panel.success {
  background: var(--color-accent-green-bg);
  border-color: var(--color-accent-green-border);
}

.result-panel.fail {
  background: var(--color-accent-red-bg);
  border-color: var(--color-accent-red-border);
}

.result-header {
  display: flex;
  align-items: center;
  gap: 8px;
  margin-bottom: 12px;
}

.result-icon {
  display: flex;
  align-items: center;
  justify-content: center;
  width: 28px;
  height: 28px;
  border-radius: 50%;
  flex-shrink: 0;
}

.result-panel.success .result-icon {
  background: var(--color-accent-green);
  color: var(--color-surface-elevated);
}

.result-panel.fail .result-icon {
  background: var(--color-accent-red);
  color: var(--color-surface-elevated);
}

.result-title {
  font-size: 15px;
  font-weight: 600;
  color: var(--color-text-primary);
}

.result-list {
  display: flex;
  flex-direction: column;
  gap: 8px;
}

.result-item {
  display: flex;
  align-items: center;
  justify-content: space-between;
  padding: 8px 12px;
  background: var(--color-surface-elevated);
  border-radius: var(--radius-sm);
  border: 1px solid var(--color-border-subtle);
}

.result-student-name {
  font-size: 14px;
  color: var(--color-text-primary);
  font-weight: 500;
}

.result-item-right {
  display: flex;
  align-items: center;
  gap: 8px;
}

.result-homework-id {
  font-size: 12px;
  color: var(--color-text-muted);
  font-family: monospace;
}

.result-status-label {
  font-size: 12px;
  color: var(--color-accent-green);
  font-weight: 500;
}

.result-error-text {
  font-size: 12px;
  color: var(--color-accent-red);
}

.result-error-detail {
  font-size: 13px;
  color: var(--color-accent-red);
  padding: 8px 0;
}
</style>
