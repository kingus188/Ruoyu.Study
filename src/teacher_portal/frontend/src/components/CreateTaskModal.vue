<template>
  <BaseDrawer :visible="visible" max-width="560px" drawer-class="create-task-drawer" @close="handleClose">
    <template #header>
      <CloseButton variant="floating" @click="handleClose" />
    </template>

    <!-- Title -->
    <div class="modal-title-section">
      <h2 class="modal-title">{{ taskType === 'vocabulary' ? '设置日常背单词' : '新建任务' }}</h2>
      <p class="modal-subtitle">{{ taskType === 'vocabulary' ? '设置每组词数与可选的新词范围' : '选择学生与任务类型，逐人返回创建结果' }}</p>
    </div>

    <!-- Result panel: kept under the title so it is visible without scrolling. -->
    <div v-if="resultPanel" class="result-panel" :class="{ success: resultPanel.success, fail: !resultPanel.success && !resultPanel.notice, notice: !resultPanel.success && !!resultPanel.notice }">
      <div class="result-header">
        <div class="result-icon">
          <svg v-if="resultPanel.success" width="24" height="24" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2.5">
            <polyline points="20 6 9 17 4 12"/>
          </svg>
          <svg v-else-if="resultPanel.notice" width="24" height="24" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2.5">
            <line x1="12" y1="8" x2="12" y2="13"/>
            <line x1="12" y1="16.5" x2="12" y2="16.5"/>
          </svg>
          <svg v-else width="24" height="24" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2.5">
            <circle cx="12" cy="12" r="10"/>
            <line x1="15" y1="9" x2="9" y2="15"/>
            <line x1="9" y1="9" x2="15" y2="15"/>
          </svg>
        </div>
        <span class="result-title">{{ resultPanel.success ? (savesSettings ? `已保存 ${resultPanel.createdCount} 名学生的设置` : `已给 ${resultPanel.createdCount} 名学生创建任务`) : resultPanel.notice || (savesSettings ? '保存失败' : '创建失败') }}</span>
      </div>

      <div v-if="resultPanel.success || resultPanel.notice" class="result-list">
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

    <!-- Segmented: 通用作业 / 打卡任务 / 背单词 -->
    <div v-if="initialTaskType !== 'vocabulary'" class="segmented-bar">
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

    </div>

    <!-- Student multi-select -->
    <div class="form-section divided">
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
          :class="{ checked: selectedStudentIds.includes(student.id), disabled: hasActiveVocabPlan(student.id) }"
        >
          <input
            type="checkbox"
            :value="student.id"
            :checked="selectedStudentIds.includes(student.id)"
            :disabled="hasActiveVocabPlan(student.id)"
            @change="toggleStudent(student.id)"
          />
          <span class="checkbox-mark"></span>
          <span class="student-name-text">{{ student.name }}</span>
          <span v-if="student.isDefault" class="default-badge">默认</span>
          <template v-if="taskType === 'vocabulary'">
            <span v-if="vocabPlanStates[student.id] === 'hasPlan'" class="plan-state-badge has-plan">已有计划</span>
            <span v-else-if="vocabPlanStates[student.id] === 'loading'" class="plan-state-badge">查询中</span>
            <span v-else-if="vocabPlanStates[student.id] === 'error'" class="plan-state-badge plan-state-error">计划状态未获取</span>
          </template>
        </label>
      </div>
      <!-- 背单词：已有进行中计划的学生不能再指派，只能在概览中调整（显示在参数之前） -->
      <p v-if="savesSettings && selectedWithPlan.length > 0" class="vocab-plan-notice" role="note">
        {{ selectedWithPlan.join('、') }} 已有学习设置，保存后改为这里的设置；学生自己管理的设置会转为由你管理，学习和打卡记录保留。
      </p>
      <p v-else-if="taskType === 'vocabulary' && !props.updateExisting && vocabStudentsWithPlan.length > 0" class="vocab-plan-notice" role="note">
        {{ vocabStudentsWithPlan.join('、') }} 已有进行中的背单词计划，不能再指派。可在背单词概览中直接调整。
      </p>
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
    <template v-if="taskType !== 'vocabulary'">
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

    </template>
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
        <div class="vocab-parameters"><h3>学习安排</h3>
        <label class="section-hint"><input v-model="reviewOnly" type="checkbox" /> 暂不学习新词，只复习已学词</label>
        <div v-show="!reviewOnly" class="form-section task-specific-section">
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

        <div v-if="selectedBookId && !reviewOnly" class="form-section">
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
              <span class="unit-order">{{ selectedUnitIds.includes(unit.id) ? selectedUnitIds.indexOf(unit.id) + 1 : '+' }}</span><span>{{ getVocabUnitDisplayName(unit) }}<small>{{ unit.wordCount }} 词</small></span>
            </label>
          </div>
        </div>

        <div class="form-section">
          <div class="section-label">
            <span>每组词数 <span class="required-mark">*</span></span>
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
        </div>
      </template>
    </template>

    <template #footer>
      <button type="button" class="footer-btn secondary" @click="handleClose">取消</button>
      <button type="button" class="footer-btn submit-btn" :disabled="!canSubmit || isSubmitting" @click="handleSubmit">
        <span v-if="isSubmitting" class="btn-spinner"></span>
        <svg v-else width="15" height="15" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.8" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true"><path d="m22 2-7 20-4-9-9-4Z"/><path d="M22 2 11 13"/></svg>
        <span>{{ savesSettings ? (isSubmitting ? '保存中...' : '保存设置') : isSubmitting ? '创建中...' : '创建任务' }}</span>
      </button>
    </template>
  </BaseDrawer>
</template>

<script setup lang="ts">
import { ref, computed, watch, onUnmounted } from 'vue'
import { useAuth } from '@/composables/useAuth'
import { useEnumOptions } from '@/composables/useEnumOptions'
import { useHomework, type GradingType, type TaskType } from '@/composables/useHomework'
import {
  useVocabulary,
  getVocabErrorMessage,
  getVocabUnitDisplayName,
  type VocabCatalogBook,
  type VocabCatalogUnit,
  type VocabAssignStatus,
} from '@/composables/useVocabulary'
import { useToast } from '@shared/composables/useToast'
import BaseDrawer from '@shared/components/data/BaseDrawer.vue'
import CloseButton from '@shared/components/common/CloseButton.vue'

const props = defineProps<{
  visible: boolean
  /** 打开时切到的任务类型（背单词概览“去新建任务”入口传 vocabulary）。 */
  initialTaskType?: TaskType
  /** 打开时选中的学生（日常名单的“开启 / 批量设置”传入）；不传时预选当前学生。 */
  initialStudentIds?: string[]
  /** 背单词：已有设置的学生也可选，保存时改为同一设置（教师调整后转为教师控制）。 */
  updateExisting?: boolean
}>()

const emit = defineEmits<{
  close: []
  created: []
}>()

const { students, teacherSubjects, selectedStudent } = useAuth()
const { enumOptions } = useEnumOptions()
const { showToast } = useToast()
const { createNormalHomework, createPeriodicTask } = useHomework()
const {
  fetchStudentPlan,
  fetchCatalogBooks,
  fetchCatalogUnits,
  assignVocabularyPlans,
  updateVocabPlan,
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
const reviewOnly = ref(false)
const selectedBookId = ref('')
const selectedUnitIds = ref<string[]>([])
const dailyNewWords = ref<number>(20)
const vocabOperationId = ref('')
const vocabAttemptFailed = ref(false)

// 背单词：列表中每名学生的进行中计划状态（只在切到背单词或学生列表变化时读取）。
// hasPlan 的学生不能被选中；读取失败（error）的学生仍可选，最终以 BFF 结果为准。
type VocabPlanState = 'loading' | 'none' | 'hasPlan' | 'error'
const vocabPlanStates = ref<Record<string, VocabPlanState>>({})
// updateExisting：已有设置学生的计划 ID 与版本，保存时据此修改。
const vocabPlanRefs = ref<Record<string, { id: string; version: number; controller: string }>>({})
const savesSettings = computed(() => taskType.value === 'vocabulary' && !!props.updateExisting)
const VOCAB_PLAN_READ_CONCURRENCY = 4
let vocabPlanGeneration = 0
let vocabPlanController: AbortController | null = null
let disposed = false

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
  /** 没有失败也没有指派成功（例如学生都已有计划）时的标题。 */
  notice?: string
} | null>(null)

const VOCAB_STATUS_LABELS: Record<VocabAssignStatus, string> = {
  created: '已新建计划',
  hasActivePlan: '已有计划，未指派',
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
  if (taskType.value !== 'vocabulary' && !title.value.trim()) return false
  if (taskType.value === 'vocabulary') {
    // 背单词固定为英语学科，教师须有英语授权；学科选择器不适用。
    if (!hasEnglishSubject.value) return false
    if (!reviewOnly.value && !selectedBookId.value) return false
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

const studentName = (studentId: string): string =>
  students.value.find(s => s.id === studentId)?.name || studentId

const hasActiveVocabPlan = (studentId: string): boolean =>
  taskType.value === 'vocabulary' && !props.updateExisting && vocabPlanStates.value[studentId] === 'hasPlan'

const selectedWithPlan = computed(() =>
  selectedStudentIds.value.filter(id => vocabPlanRefs.value[id]).map(studentName)
)

const vocabStudentsWithPlan = computed(() =>
  students.value.filter(s => vocabPlanStates.value[s.id] === 'hasPlan').map(s => s.name || s.id)
)

const toggleStudent = (studentId: string) => {
  if (hasActiveVocabPlan(studentId) && !selectedStudentIds.value.includes(studentId)) return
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

// 背单词：取消进行中的计划状态读取；迟到的结果按代次丢弃，不写回。
const cancelVocabPlanReads = () => {
  vocabPlanGeneration++
  vocabPlanController?.abort()
  vocabPlanController = null
}

const clearVocabPlanStates = () => {
  cancelVocabPlanReads()
  vocabPlanStates.value = {}
  vocabPlanRefs.value = {}
}

// 背单词：读取列表中所有学生的进行中计划（最多 4 个并发）。已选中但已有计划的学生自动取消选择并提示。
const loadVocabPlanStates = () => {
  cancelVocabPlanReads()
  const generation = vocabPlanGeneration
  const controller = new AbortController()
  vocabPlanController = controller
  const current = () =>
    !disposed && generation === vocabPlanGeneration && !controller.signal.aborted &&
    props.visible && taskType.value === 'vocabulary'
  const queue = students.value.map(s => s.id)
  vocabPlanStates.value = Object.fromEntries(queue.map(id => [id, 'loading' as VocabPlanState]))
  const deselected: string[] = []

  const worker = async () => {
    while (queue.length > 0) {
      const studentId = queue.shift()!
      let state: VocabPlanState
      try {
        const result = await fetchStudentPlan(studentId, controller.signal)
        state = result.success ? (result.data?.active ? 'hasPlan' : 'none') : 'error'
        const active = result.data?.active
        if (active && current()) {
          vocabPlanRefs.value = { ...vocabPlanRefs.value, [studentId]: { id: active.id, version: active.version, controller: active.controller } }
        }
      } catch {
        state = 'error'
      }
      if (!current()) return
      vocabPlanStates.value = { ...vocabPlanStates.value, [studentId]: state }
      if (state === 'hasPlan' && !props.updateExisting && selectedStudentIds.value.includes(studentId)) {
        selectedStudentIds.value = selectedStudentIds.value.filter(id => id !== studentId)
        deselected.push(studentName(studentId))
      }
    }
  }

  const workers = Array.from({ length: Math.min(VOCAB_PLAN_READ_CONCURRENCY, queue.length) }, () => worker())
  void Promise.all(workers).then(() => {
    if (current() && deselected.length > 0) {
      showToast(`${deselected.join('、')} 已有进行中的计划，已取消选择；可在背单词概览中直接调整`, 'warning')
    }
  })
}

// 只在切到背单词、学生列表变化或重新打开弹窗时读取；离开背单词、关闭弹窗或卸载时取消并清空。
watch(
  () => [props.visible, taskType.value, students.value.map(s => s.id).join('|')] as const,
  ([visible, type, studentIds], previous) => {
    if (previous && visible === previous[0] && type === previous[1] && studentIds === previous[2]) return
    if (visible && type === 'vocabulary') loadVocabPlanStates()
    else clearVocabPlanStates()
  }
)
onUnmounted(() => {
  disposed = true
  clearVocabPlanStates()
})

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
  reviewOnly.value = false
  selectedBookId.value = ''
  selectedUnitIds.value = []
  vocabUnits.value = []
  dailyNewWords.value = 20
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
    if (props.initialTaskType) taskType.value = props.initialTaskType
    // Start from the student the teacher is looking at; a kept draft selection wins.
    const current = selectedStudent.value?.id
    if (props.initialStudentIds?.length) {
      selectedStudentIds.value = props.initialStudentIds.filter(id => students.value.some(student => student.id === id))
    } else if (selectedStudentIds.value.length === 0 && current && students.value.some(student => student.id === current)) {
      selectedStudentIds.value = [current]
    }
    resultPanel.value = null
    isSubmitting.value = false
    vocabAttemptFailed.value = false
    vocabOperationId.value = newOperationId()
    if (!startDate.value) {
      startDate.value = todayDateString()
    }
  }
})

// 日常名单：没有设置的学生新开启，已有设置的学生改为同一设置；逐人返回结果，失败的保留选择以便重试。
const submitVocabularySettings = async () => {
  isSubmitting.value = true
  resultPanel.value = null
  const selected = selectedStudentIds.value.slice()
  const existing = selected.filter(id => vocabPlanRefs.value[id])
  const fresh = selected.filter(id => !vocabPlanRefs.value[id])
  const results: { studentName: string; success: boolean; statusLabel?: string; errorMessage?: string }[] = []
  const saved: string[] = []
  try {
    if (fresh.length > 0) {
      const operationId = vocabOperationId.value || newOperationId()
      const result = await assignVocabularyPlans({
        studentIds: fresh,
        bookId: reviewOnly.value ? '' : selectedBookId.value,
        unitIds: reviewOnly.value ? [] : selectedUnitIds.value.slice(),
        dailyNewWords: dailyNewWords.value,
        operationId,
      })
      if (result.operationId) vocabOperationId.value = result.operationId
      if (!result.success) {
        for (const id of fresh) results.push({ studentName: studentName(id), success: false, errorMessage: result.message || '开启失败，请重试' })
      }
      for (const item of result.results) {
        if (item.status === 'created' || item.status === 'alreadyAssigned') {
          saved.push(item.studentId)
          results.push({ studentName: studentName(item.studentId), success: true, statusLabel: '已开启' })
        } else {
          results.push({
            studentName: studentName(item.studentId),
            success: false,
            errorMessage: item.status === 'hasActivePlan'
              ? '刚刚已有了学习设置，请关闭后重新打开再保存'
              : item.message || getVocabErrorMessage(item.errorCode, '开启失败，请重试'),
          })
        }
      }
    }
    const segments = reviewOnly.value ? [] : [{ bookId: selectedBookId.value, unitIds: selectedUnitIds.value.length ? selectedUnitIds.value.slice() : null }]
    for (const id of existing) {
      const plan = vocabPlanRefs.value[id]
      const result = await updateVocabPlan(plan.id, { version: plan.version, segments, dailyNewWords: dailyNewWords.value })
      if (result.success) {
        saved.push(id)
        if (result.data) vocabPlanRefs.value = { ...vocabPlanRefs.value, [id]: { id: plan.id, version: result.data.version, controller: result.data.controller } }
        results.push({ studentName: studentName(id), success: true, statusLabel: plan.controller === 'Student' ? '已修改，转为由你管理' : '已修改' })
      } else {
        results.push({ studentName: studentName(id), success: false, errorMessage: getVocabErrorMessage(result.errorCode, result.message || '保存失败，请重试') })
      }
    }
    if (results.length > 0 && results.every(item => item.success)) {
      finishWithSuccess(`已保存 ${saved.length} 名学生的背单词设置`)
      return
    }
    vocabAttemptFailed.value = true
    selectedStudentIds.value = selected.filter(id => !saved.includes(id))
    resultPanel.value = { success: saved.length > 0, createdCount: saved.length, results }
    if (saved.length > 0) emit('created')
    showToast(`${results.length - saved.length} 名学生没有保存成功，可重试`, 'warning')
  } catch {
    resultPanel.value = { success: false, createdCount: 0, results: [], errorMessage: '保存失败，请稍后重试' }
    showToast('保存失败，请稍后重试', 'warning')
  } finally {
    isSubmitting.value = false
  }
}

const handleSubmit = async () => {
  if (!canSubmit.value || isSubmitting.value) return
  if (savesSettings.value) {
    await submitVocabularySettings()
    return
  }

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
      // Create daily settings through Student; vocabulary never creates homework.
      const operationId = vocabOperationId.value || newOperationId()
      const result = await assignVocabularyPlans({
        studentIds: selectedStudentIds.value,
        bookId: reviewOnly.value ? '' : selectedBookId.value,
        unitIds: reviewOnly.value ? [] : selectedUnitIds.value.slice(),
        dailyNewWords: dailyNewWords.value,
        title: title.value.trim(),
        assignmentInstructions: assignmentInstructions.value.trim() || undefined,
        operationId,
      })
      if (result.operationId) {
        vocabOperationId.value = result.operationId
      }

      const isAssigned = (status: string) => status === 'created' || status === 'alreadyAssigned'
      const results = result.results.map(item => ({
        studentName: item.studentName,
        success: isAssigned(item.status),
        homeworkId: item.homeworkId,
        statusLabel: item.status === 'failed'
          ? undefined
          : VOCAB_STATUS_LABELS[item.status] || `未知结果（${String(item.status)}）`,
        errorMessage: item.status === 'failed'
          ? item.message || getVocabErrorMessage(item.errorCode, '指派失败，请重试')
          : undefined,
      }))

      const successCount = results.filter(r => r.success).length
      const failedCount = result.results.filter(item => item.status === 'failed').length
      // hasActivePlan（及未知状态）既不算失败也没有指派：保留面板让教师看到原因。
      const skippedCount = result.results.length - successCount - failedCount

      // 已有计划（含刚指派成功）的学生在本次弹窗中标为“已有计划”，不能再选。
      const nowWithPlan = result.results
        .filter(item => isAssigned(item.status) || item.status === 'hasActivePlan')
        .map(item => item.studentId)
      if (nowWithPlan.length > 0) {
        vocabPlanStates.value = {
          ...vocabPlanStates.value,
          ...Object.fromEntries(nowWithPlan.map(id => [id, 'hasPlan' as VocabPlanState])),
        }
      }

      if (failedCount === 0 && skippedCount === 0 && results.length > 0) {
        vocabAttemptFailed.value = false
        finishWithSuccess(`已给 ${successCount} 名学生指派背单词任务`)
      } else if (results.length === 0) {
        vocabAttemptFailed.value = true
        resultPanel.value = {
          success: false,
          createdCount: 0,
          results: [],
          errorMessage: result.message || '指派失败，请稍后重试',
        }
        showToast(result.message || '指派失败，请稍后重试', 'warning')
      } else {
        // 保留面板展示逐学生结果；只保留失败的学生以便重试（已指派、已有计划的学生移出选择）。
        vocabAttemptFailed.value = failedCount > 0
        selectedStudentIds.value = selectedStudentIds.value.filter(id => {
          const item = result.results.find(r => r.studentId === id)
          return !item || item.status === 'failed'
        })

        resultPanel.value = {
          success: successCount > 0,
          createdCount: successCount,
          results,
          notice: successCount === 0 && failedCount === 0 ? '已有计划，未指派' : undefined,
        }

        const parts: string[] = []
        if (skippedCount > 0) parts.push(`${skippedCount} 名已有计划未指派`)
        if (failedCount > 0) parts.push(`${failedCount} 名失败`)
        if (successCount > 0) {
          showToast(`已指派 ${successCount} 名学生，${parts.join('，')}`, 'warning')
          emit('created')
        } else if (failedCount === 0) {
          showToast('所选学生已有进行中的计划，未指派；可在背单词概览中直接调整', 'warning')
        } else {
          showToast(results.find(r => r.errorMessage)?.errorMessage || '指派失败，请重试', 'warning')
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
.vocab-parameters { border: 1px solid var(--color-border); background: var(--color-surface); padding: 16px; border-radius: var(--radius-md); margin-bottom: 18px; }
.vocab-parameters h3 { color: var(--color-text-primary); font-size: 15px; margin: 0 0 16px; }
.vocab-parameters .unit-chip-list { display: grid; grid-template-columns: repeat(2, minmax(0, 1fr)); }
.vocab-parameters .unit-chip { border-radius: var(--radius-md); padding: 10px; }
.vocab-parameters .unit-chip.checked::before { display: none; }
.unit-order { display: grid; place-items: center; flex: 0 0 24px; height: 24px; border-radius: var(--radius-full); background: var(--color-surface-subtle); }
.unit-chip.checked .unit-order { background: var(--color-brand); color: var(--color-surface-elevated); }
.unit-chip small { display: block; color: var(--color-text-tertiary); font-size: 11px; font-weight: 400; margin-top: 4px; }
.unit-chip > span { min-width: 0; overflow-wrap: anywhere; }
.unit-chip:focus-within { outline: 2px solid var(--color-brand); outline-offset: 2px; }
@media (max-width: 480px) { .vocab-parameters { padding: 12px; } .vocab-parameters .unit-chip-list { grid-template-columns: minmax(0, 1fr); } }

:global(.drawer-overlay > .drawer-container.create-task-drawer) {
  width: min(560px, 100%);
  height: min(760px, 90vh);
}

@media (min-width: 768px) {
  /* Specific enough to beat BaseDrawer's desktop width: auto, which shrank the form to its minimum. */
  :global(.drawer-overlay > .drawer-container.create-task-drawer) {
    width: min(560px, calc(100vw - 48px));
  }
}

.form-section.divided {
  padding: 16px 0;
  border-top: 1px dashed var(--color-border);
  border-bottom: 1px dashed var(--color-border);
}

.footer-btn {
  display: inline-flex;
  align-items: center;
  justify-content: center;
  gap: 6px;
  flex: 1;
  height: 44px;
  border-radius: var(--radius-sm);
  font: inherit;
  font-size: 14px;
  font-weight: 600;
  cursor: pointer;
}

.footer-btn.secondary {
  border: 1px solid var(--color-border-hover);
  background: var(--color-surface-elevated);
  color: var(--color-text-primary);
}

.footer-btn.secondary:hover {
  background: var(--color-surface-subtle);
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
  display: grid;
  grid-template-columns: repeat(2, minmax(0, 1fr));
  gap: 8px;
  max-height: 220px;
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
  border-radius: 4px;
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

.student-checkbox-item.disabled {
  cursor: not-allowed;
  background: var(--color-surface-subtle);
}

.student-checkbox-item.disabled:hover {
  border-color: var(--color-border);
}

.student-checkbox-item.disabled .student-name-text,
.student-checkbox-item.disabled .checkbox-mark {
  opacity: 0.55;
}

.plan-state-badge {
  font-size: 11px;
  color: var(--color-text-muted);
  background: var(--color-surface-subtle);
  padding: 2px 8px;
  border-radius: var(--radius-full);
  flex-shrink: 0;
}

.plan-state-badge.has-plan {
  color: var(--color-accent-yellow);
  background: var(--color-accent-yellow-bg);
  border: 1px solid var(--color-accent-yellow-border);
}

.plan-state-badge.plan-state-error {
  color: var(--color-accent-orange);
  background: var(--color-accent-orange-bg);
}

.vocab-plan-notice {
  margin: 8px 0 0;
  padding: 8px 12px;
  font-size: 12px;
  line-height: 1.6;
  color: var(--color-accent-yellow);
  background: var(--color-accent-yellow-bg);
  border: 1px solid var(--color-accent-yellow-border);
  border-radius: var(--radius-sm);
  overflow-wrap: anywhere;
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

.submit-btn {
  border: 1px solid var(--color-brand);
  background: var(--color-brand);
  color: var(--color-surface-elevated);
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
  margin-bottom: 16px;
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

.result-panel.notice {
  background: var(--color-accent-yellow-bg);
  border-color: var(--color-accent-yellow-border);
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

.result-panel.notice .result-icon {
  background: var(--color-accent-yellow);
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

.result-panel.notice .result-status-label {
  color: var(--color-accent-yellow);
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
