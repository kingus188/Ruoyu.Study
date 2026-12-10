<template>
  <BaseDrawer :visible="visible" :max-width="taskType === 'vocabulary' ? '680px' : '620px'" :drawer-class="taskType === 'vocabulary' ? 'teacher-task-drawer create-task-drawer vocab-settings-drawer' : 'teacher-task-drawer create-task-drawer homework-form-drawer'" :dismissal-locked="isSubmitting || attachmentDraft.busy || showHandBack || handingBack" @close="handleClose">
    <template #header>
      <div v-if="taskType !== 'vocabulary'" class="hw-form-header">
        <h2 class="dialog-title">新建任务</h2>
        <p>{{ homeworkStudentId ? `为 ${studentName(homeworkStudentId)} 布置作业或打卡任务` : '请先在页面顶部选择学生' }}</p>
      </div>
      <div v-else class="hw-form-header">
        <h2 class="dialog-title">{{ studentTabs ? studentName(vocabSingle!) : vocabTitle }}</h2>
        <p>{{ studentTabs ? studentSubtitle : '按顺序选择教材，设置每组词数' }}</p>
      </div>
      <CloseButton variant="quiet" :aria-label="taskType === 'vocabulary' ? '关闭学习计划' : '关闭新建任务'" :disabled="isSubmitting || attachmentDraft.busy || showHandBack || handingBack" @click="handleClose" />
    </template>

    <!-- Daily roster: one student's vocabulary in one drawer, the settings form being one of its tabs. -->
    <nav v-if="studentTabs" ref="studentTabsNav" class="segmented-bar" role="tablist" aria-label="学生背单词">
      <button
        v-for="tab in STUDENT_TABS"
        :key="tab.id"
        type="button"
        role="tab"
        class="segmented-btn"
        :class="{ active: studentView === tab.id }"
        :aria-selected="studentView === tab.id"
        :disabled="isSubmitting || handingBack"
        @click="studentView = tab.id"
      >{{ tab.label }}</button>
    </nav>
    <VocabularyLearningStatus v-if="studentTabs && studentView === 'status'" :key="`status:${vocabSingle!}`" :student-id="vocabSingle!" :initial-view="initialStatusView" :initial-counts="statusCounts" />
    <template v-else>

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
    <div v-if="initialTaskType !== 'vocabulary'" class="segmented-bar hw-type-tabs" role="group" aria-label="作业类型">
      <button
        class="segmented-btn"
        :class="{ active: taskType === 'normal' }"
        :aria-pressed="taskType === 'normal'"
        :disabled="isSubmitting || attachmentDraft.busy"
        type="button"
        @click="switchTaskType('normal')"
      >
        通用作业
      </button>
      <button
        class="segmented-btn"
        :class="{ active: taskType === 'periodic' }"
        :aria-pressed="taskType === 'periodic'"
        :disabled="isSubmitting || attachmentDraft.busy"
        type="button"
        @click="switchTaskType('periodic')"
      >
        打卡任务
      </button>

    </div>

    <!-- Vocabulary: settings apply only to the student the drawer was opened for. -->
    <div v-if="taskType === 'vocabulary' && !studentTabs" class="form-section" :class="{ divided: !studentTabs }">
      <div class="section-label">
        <span>学生</span>
        <span v-if="selectedStudentIds.length > 1" class="section-count">共 {{ selectedStudentIds.length }} 人</span>
      </div>
      <div v-if="vocabTargets.length === 0" class="empty-hint">请先选择学生</div>
      <ul v-else-if="selectedStudentIds.length > 0" class="vocab-target-list" aria-label="设置的学生">
        <li v-for="id in selectedStudentIds" :key="id" class="vocab-target">
          <span class="student-name-text">{{ studentName(id) }}</span>
          <span v-if="vocabPlanStates[id] === 'hasPlan' && !vocabPrefill" class="plan-state-badge has-plan">已有计划</span>
          <span v-else-if="vocabPlanStates[id] === 'loading'" class="plan-state-badge">查询中</span>
          <span v-else-if="vocabPlanStates[id] === 'error'" class="plan-state-badge plan-state-error">计划状态未获取</span>
        </li>
      </ul>
    </div>

    <template v-if="taskType !== 'vocabulary'">
      <div v-if="teacherSubjects.length > 1" class="hw-field">
        <label for="new-homework-subject" class="hw-label"><span>学科 <span class="required-mark">*</span></span></label>
        <select id="new-homework-subject" v-model="selectedSubjectValue" class="hw-input" :disabled="isSubmitting">
          <option :value="null" disabled>请选择学科</option>
          <option v-for="subj in teacherSubjects" :key="subj" :value="subj">{{ getSubjectName(subj) }}</option>
        </select>
      </div>
      <div class="hw-field">
        <label for="new-homework-title" class="hw-label"><span>作业标题 <span class="required-mark">*</span></span></label>
        <input id="new-homework-title" v-model="title" type="text" class="hw-input" placeholder="请输入作业标题" maxlength="100" :disabled="isSubmitting" />
      </div>
      <div v-if="taskType === 'normal'" class="hw-field">
        <div class="hw-label">
          <label for="new-homework-deadline">截止日期<span class="hw-optional">可选</span></label>
          <button v-if="deadline" type="button" class="hw-clear" :disabled="isSubmitting" @click="deadline = ''">清除截止日期</button>
        </div>
        <input id="new-homework-deadline" v-model="deadline" type="date" :data-empty="!deadline || undefined" class="hw-input" :disabled="isSubmitting" aria-describedby="new-homework-deadline-hint" />
        <p id="new-homework-deadline-hint" class="hw-help">当天 23:59 截止，留空则不限日期。</p>
      </div>
      <div v-else class="hw-row">
        <div class="hw-field">
          <label for="new-homework-start" class="hw-label">开始日期</label>
          <input id="new-homework-start" v-model="startDate" type="date" :data-empty="!startDate || undefined" class="hw-input" :disabled="isSubmitting" />
        </div>
        <div class="hw-field">
          <label for="new-homework-days" class="hw-label">打卡天数</label>
          <input id="new-homework-days" v-model.number="periodDays" type="number" min="1" class="hw-input" placeholder="如 10" :disabled="isSubmitting" />
        </div>
      </div>
      <div class="hw-field">
        <label for="new-homework-instructions" class="hw-label"><span>详情及要求<span class="hw-optional">可选</span></span></label>
        <textarea id="new-homework-instructions" v-model="assignmentInstructions" class="hw-input" placeholder="写下练习范围、完成要求，或打卡时需要提交的内容" maxlength="2000" rows="3" :disabled="isSubmitting"></textarea>
        <div class="hw-counter">{{ assignmentInstructions.length }} / 2000</div>
      </div>
      <WorksheetPicker ref="worksheetPicker" v-if="visible && taskType==='normal' && homeworkStudentId" :key="homeworkStudentId+':'+selectedSubjectValue"
        :student-id="homeworkStudentId" :student-name="studentName(homeworkStudentId)" :student-grade="selectedStudent?.grade || selectedStudent?.gradeName"
        :subject="selectedSubjectValue ?? 0" :subject-name="getSubjectName(selectedSubjectValue ?? 0)" :title="title" :disabled="isSubmitting"
        @change="(count,id)=>{worksheetCount=count;worksheetId=id}" />
      <AssignmentAttachmentEditor v-if="visible" :key="homeworkStudentId" v-model="attachmentDraft" :disabled="isSubmitting" />
      <div v-if="taskType === 'normal'" class="hw-field hw-grading">
        <div class="hw-label"><span>批阅方式</span><span class="hw-optional">学生提交前可见</span></div>
        <div class="grading-options" role="radiogroup" aria-label="批阅方式">
          <label v-for="option in gradingOptions" :key="option.value" class="grading-option" :class="{ active: gradingType === option.value }">
            <input v-model="gradingType" type="radio" name="homework-grading" :value="option.value" :disabled="isSubmitting" />
            <span>{{ option.label }}</span>
          </label>
        </div>
        <div class="grading-details">
          <label class="grading-detail max-score-field" :class="{ active: gradingType === 'Points' }" :aria-hidden="gradingType !== 'Points'">
            <span>满分</span>
            <input v-model.number="maxScore" type="number" min="0.01" max="10000" step="0.01" class="hw-input" :disabled="isSubmitting || gradingType !== 'Points'" />
            <span>分</span>
          </label>
          <p class="grading-detail grading-hint" :class="{ active: gradingType === 'Percentage' }" :aria-hidden="gradingType !== 'Percentage'">按答对比例批阅，范围为 0–100%。</p>
          <p class="grading-detail grading-hint" :class="{ active: gradingType === 'CommentOnly' }" :aria-hidden="gradingType !== 'CommentOnly'">仅填写评语，不记录分数。</p>
        </div>
      </div>
    </template>

    <!-- Vocabulary: 背单词计划参数 -->
    <template v-else>
      <div v-if="!hasEnglishSubject" class="empty-hint vocab-subject-hint">
        背单词任务需要英语学科权限，当前账号未授权英语学科
      </div>
      <template v-else>
        <VocabularyPlanCount v-if="studentTabs && scopeReadable" :value="vocabPrefill?.dailyNewWords ?? initialCount"
          :persisted="!!vocabPrefill" :save="saveCount" @editing="editingCount = $event"
          :disabled="isSubmitting || handingBack || (!!vocabPrefill && editingScope)"
          :note="!vocabPrefill ? '选好词书并创建计划后生效。' : vocabPrefill.controller === 'Student' ? '保存后，计划转为由你管理，学习和打卡记录保留。' : undefined" />
        <component :is="studentTabs ? VocabularyPlanScope : 'section'" :editing="editingScope"
          :action="studentTabs && scopeReadable ? (editingScope ? '取消调整' : vocabPrefill ? '调整范围' : '选择词书') : undefined"
          :disabled="isSubmitting || handingBack || editingCount" @toggle="editingScope = !editingScope">
          <p v-if="!vocabEditorReady" class="empty-hint" role="status">正在读取当前设置…</p>
          <p v-else-if="studentTabs && !scopeReadable" class="ip-alert" role="alert">词书范围读取失败。<button type="button" @click="loadVocabPlanStates">重试</button></p>
          <div v-else-if="studentTabs && !editingScope" class="scope-summary">
            <template v-if="vocabPrefill">
              <p>{{ vocabPrefill.controller === 'Teacher' ? '老师安排' : '学生管理' }}</p>
              <ul><li v-for="segment in vocabPrefill.segments" :key="segment.bookId">
                <strong>{{ vocabBooks.find(book => book.id === segment.bookId)?.bookName || '已选词书' }}</strong>
                <span>{{ segment.unitIds?.length ? segment.unitIds.length + ' 个单元' : '整本书' }}</span>
              </li></ul>
              <p v-if="!vocabPrefill.segments.length">尚未选择词书</p>
            </template>
            <p v-else>选择词书和单元，为学生开启日常背单词。</p>
          </div>
          <template v-else>
            <p v-if="vocabPrefill" v-show="vocabPrefill.controller === 'Student'" class="vocab-plan-notice" role="note">
              {{ studentName(vocabSingle!) }} 的设置原本由学生自己管理，保存后转为由你管理；学习和打卡记录保留。
            </p>
            <p v-else-if="savesSettings && selectedWithPlan.length > 0" class="vocab-plan-notice" role="note">
              {{ selectedWithPlan.join('、') }} 已有学习设置，保存后改为这里的设置；学生自己管理的设置会转为由你管理，学习和打卡记录保留。
            </p>
            <p v-else-if="!props.updateExisting && vocabStudentsWithPlan.length > 0" class="vocab-plan-notice" role="note">
              {{ vocabStudentsWithPlan.join('、') }} 已有进行中的背单词计划，不能再指派。可在背单词概览中直接调整。
            </p>
            <div class="form-section vocab-parameters">
              <VocabScopeEditor
                :key="vocabEditorKey"
                :scope-only="studentTabs"
                :disabled="isSubmitting || handingBack"
                :books="vocabBooks"
                :books-loading="vocabBooksLoading"
                :books-error="vocabBooksError"
                :initial-segments="vocabPrefill?.segments ?? null"
                :initial-daily="vocabPrefill?.dailyNewWords ?? null"
                @change="vocabScope = $event"
                @retry-books="loadVocabBooks"
              />
              <button v-if="studentTabs" class="task-button task-button--primary scope-save" type="button" :disabled="!canSubmit || isSubmitting || editingCount || (vocabPrefill?.controller === 'Teacher' && !vocabScope?.scopeChanged)" @click="handleSubmit">{{ isSubmitting ? '保存中…' : vocabPrefill?.controller === 'Student' && vocabScope && !vocabScope.scopeChanged ? '接管当前计划' : '保存教材' }}</button>
            </div>
            <section v-if="studentTabs && vocabPrefill && vocabPrefill.controller === 'Teacher'" class="task-secondary-action">
              <div><h3>交还学生管理</h3><p>撤销指派后，学习和打卡记录会保留。</p></div>
              <button type="button" class="task-button task-button--danger task-button--compact" :disabled="handingBack || isSubmitting" @click="showHandBack = true">
                <svg viewBox="0 0 24 24" aria-hidden="true"><path d="m9 10-4 4 4 4M5 14h10a5 5 0 0 0 0-10"/></svg>
                撤销指派
              </button>
            </section>
          </template>
        </component>
        <VocabularyNotebook v-if="studentTabs" :key="`${userInfo?.userId}:${vocabSingle}`" :student-id="vocabSingle!" :fetcher="apiFetch" teacher />
      </template>
    </template>
    </template>

    <ConfirmDialog
      :visible="showHandBack"
      title="撤销指派"
      description="将学习设置的控制权交还学生，学习和打卡记录保留。是否继续？"
      icon="warning"
      :confirm-disabled="handingBack"
      :cancel-disabled="handingBack"
      managed-focus
      :confirm-loading-text="'撤销中...'"
      confirm-text="撤销指派"
      confirm-btn-class="danger"
      dialog-class="teacher-action-confirm"
      icon-type="warning"
      @confirm="executeHandBack"
      @cancel="cancelHandBack"
    />

    <template v-if="!studentTabs" #footer>
      <button type="button" class="task-button task-button--secondary" :disabled="isSubmitting || attachmentDraft.busy || handingBack" @click="handleClose">取消</button>
      <button type="button" class="task-button task-button--primary" :disabled="!canSubmit || isSubmitting || handingBack" :aria-busy="isSubmitting" @click="handleSubmit">
        <span v-if="isSubmitting" class="task-button-spinner" aria-hidden="true"></span>
        <svg v-else-if="savesSettings" viewBox="0 0 24 24" aria-hidden="true"><path d="m5 12 4 4L19 6"/></svg>
        <svg v-else width="15" height="15" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.8" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true"><path d="m22 2-7 20-4-9-9-4Z"/><path d="M22 2 11 13"/></svg>
        <span>{{ savesSettings ? (isSubmitting ? '保存中...' : '保存设置') : isSubmitting ? '创建中...' : worksheetId && taskType==='normal' ? '布置作业' : '创建任务' }}</span>
      </button>
    </template>
  </BaseDrawer>
</template>

<script setup lang="ts">
import WorksheetPicker from './WorksheetPicker.vue'
import AssignmentAttachmentEditor, { type AssignmentDraft } from './AssignmentAttachmentEditor.vue'

import { ref, computed, watch, onUnmounted } from 'vue'
import { useAuth } from '@/composables/useAuth'
import { useEnumOptions } from '@/composables/useEnumOptions'
import { useHomework, type GradingType, type TaskType } from '@/composables/useHomework'
import {
  useVocabulary,
  getVocabErrorMessage,
  type VocabCatalogBook,
  planSegments,
  type VocabPlanSegment,
  type VocabScopeValue,
  type VocabAssignStatus,
} from '@/composables/useVocabulary'
import { useToast } from '@shared/composables/useToast'
import BaseDrawer from '@shared/components/data/BaseDrawer.vue'
import CloseButton from '@shared/components/common/CloseButton.vue'
import VocabScopeEditor from './VocabScopeEditor.vue'
import VocabularyPlanCount from '@shared/components/data/VocabularyPlanCount.vue'
import VocabularyPlanScope from '@shared/components/data/VocabularyPlanScope.vue'
import VocabularyNotebook from '@shared/components/data/VocabularyNotebook.vue'
import VocabularyLearningStatus from './VocabularyLearningStatus.vue'
import type { LearningStatusView } from '@/types/vocabularyWords'
import ConfirmDialog from '@shared/components/common/ConfirmDialog.vue'

const props = defineProps<{
  visible: boolean
  /** 打开时切到的任务类型（背单词概览“去新建任务”入口传 vocabulary）。 */
  initialTaskType?: TaskType
  /** Daily vocabulary targets; homework always uses the current page student. */
  initialStudentIds?: string[]
  /** 背单词：已有设置的学生也可选，保存时改为同一设置（教师调整后转为教师控制）。 */
  updateExisting?: boolean
  /** Daily roster opening one student: the drawer has 学习计划 and 学习情况 tabs and starts on this one. */
  initialView?: StudentView
  /** Which list the 学习情况 tab opens on: mastered, due or error-prone. */
  initialStatusView?: LearningStatusView
  /** Roster numbers shown on the 学习情况 sub-tabs until the lists report their own. */
  statusCounts?: { mastered?: number | null; due?: number | null; errorProne?: number | null }
  /** 学生名下的副标题（年级等）。 */
  studentSub?: string
}>()

const emit = defineEmits<{
  close: []
  created: []
}>()

const { students, teacherSubjects, selectedStudent, apiFetch, userInfo } = useAuth()
const { enumOptions } = useEnumOptions()
const { showToast } = useToast()
const { createNormalHomework, createPeriodicTask } = useHomework()
const {
  fetchStudentPlan,
  fetchCatalogBooks,
  assignVocabularyPlans,
  updateVocabPlan,
  revokeVocabAssignment,
} = useVocabulary()

type StudentView = 'settings' | 'status'
const STUDENT_TABS: { id: StudentView; label: string }[] = [
  { id: 'settings', label: '学习计划' },
  { id: 'status', label: '学习情况' },
]
const studentView = ref<StudentView>('settings')
const studentTabsNav = ref<HTMLElement | null>(null)
// Each tab starts at the top of the drawer rather than where the previous tab was scrolled to.
watch(studentView, () => { studentTabsNav.value?.closest('.drawer-body')?.scrollTo({ top: 0 }) })
const initialCount = ref(20)
const editingCount = ref(false)
const editingScope = ref(false)
const showHandBack = ref(false)
const handingBack = ref(false)

const taskType = ref<TaskType>('normal')
const homeworkStudentId = computed(() => students.value.find(student => student.id === selectedStudent.value?.id)?.id ?? '')
let homeworkGeneration = 0
const attachmentDraft = ref<AssignmentDraft>({ images: [], links: [] })
// Daily vocabulary settings keep their own target selection.
const selectedStudentIds = ref<string[]>([])
const worksheetPicker = ref<InstanceType<typeof WorksheetPicker>>()
const worksheetCount = ref(0), worksheetId = ref('')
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
const vocabBooksError = ref('')
// The settings form's current content; null until it reports.
const vocabScope = ref<VocabScopeValue | null>(null)
// Restarts the form on each open so a closed draft never carries over.
const vocabEditorEpoch = ref(0)
const vocabOperationId = ref('')
const vocabAttemptFailed = ref(false)

// 背单词：列表中每名学生的进行中计划状态（只在切到背单词或学生列表变化时读取）。
// hasPlan 的学生不能被选中；读取失败（error）的学生仍可选，最终以 BFF 结果为准。
type VocabPlanState = 'loading' | 'none' | 'hasPlan' | 'error'
const vocabPlanStates = ref<Record<string, VocabPlanState>>({})
// 背单词：本次打开所针对的学生（日常名单的学生），弹窗内不能改选。
const vocabTargets = ref<string[]>([])
// updateExisting：已有设置学生的计划 ID 与版本，保存时据此修改。
// 单名学生调整时，表单从其当前设置（segments / dailyNewWords）开始。
interface VocabPlanRef { id: string; version: number; controller: string; segments: VocabPlanSegment[]; dailyNewWords: number }
const vocabPlanRefs = ref<Record<string, VocabPlanRef>>({})
const savesSettings = computed(() => taskType.value === 'vocabulary' && !!props.updateExisting)
// One student with settings: adjust them. Several students start from an empty form (统一设置).
const vocabSingle = computed(() => vocabTargets.value.length === 1 ? vocabTargets.value[0]! : null)
const vocabPrefill = computed(() => savesSettings.value && vocabSingle.value ? vocabPlanRefs.value[vocabSingle.value] ?? null : null)
const vocabEditorReady = computed(() => !savesSettings.value || !vocabSingle.value
  || ['none', 'hasPlan', 'error'].includes(vocabPlanStates.value[vocabSingle.value] ?? ''))
const scopeReadable = computed(() => vocabEditorReady.value && !!vocabSingle.value && vocabPlanStates.value[vocabSingle.value] !== 'error')
const vocabEditorKey = computed(() => `${vocabEditorEpoch.value}:${vocabTargets.value.join('|')}:${vocabPrefill.value?.id ?? ''}`)
const studentTabs = computed(() => !!props.initialView && taskType.value === 'vocabulary' && !!vocabSingle.value)
watch(studentView, () => { editingCount.value = false })
const studentSubtitle = computed(() => ['背单词', props.studentSub].filter(Boolean).join(' · '))
const vocabTitle = computed(() => vocabPrefill.value ? '调整背单词设置' : '开启背单词')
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

watch([homeworkStudentId,selectedSubjectValue,taskType,()=>props.visible],()=>{worksheetCount.value=0;worksheetId.value=''}, {flush:'sync'})
const canSubmit = computed(() => {
  if (!props.visible) return false
  if (taskType.value === 'vocabulary') {
    if (selectedStudentIds.value.length === 0) return false
    // 背单词固定为英语学科，教师须有英语授权；学科选择器不适用。
    if (!hasEnglishSubject.value) return false
    if (!vocabScope.value?.ready || !vocabScope.value.segments.length) return false
    return true
  }
  if (taskType.value==='normal' && worksheetCount.value && !worksheetId.value) return false
  if (!students.value.some(student => student.id === homeworkStudentId.value)) return false
  if (!title.value.trim() || attachmentDraft.value.busy) return false
  if (attachmentDraft.value.links.some(link => !/^https?:\/\/\S+$/i.test(link.trim()))) return false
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
  if (isSubmitting.value || attachmentDraft.value.busy || showHandBack.value || handingBack.value) return
  taskType.value = type
  resultPanel.value = null
}

const studentName = (studentId: string): string =>
  students.value.find(s => s.id === studentId)?.name || studentId

const selectedWithPlan = computed(() =>
  selectedStudentIds.value.filter(id => vocabPlanRefs.value[id]).map(studentName)
)

const vocabStudentsWithPlan = computed(() =>
  vocabTargets.value.filter(id => vocabPlanStates.value[id] === 'hasPlan').map(studentName)
)

// 背单词：懒加载词书列表（首次切到该类型时）；失败后可在表单中重试。
const loadVocabBooks = () => {
  if (vocabBooksLoading.value) return
  vocabBooksLoading.value = true
  vocabBooksError.value = ''
  fetchCatalogBooks()
    .then((result) => {
      if (result.success) vocabBooks.value = result.data ?? []
      else vocabBooksError.value = result.message || '词书列表加载失败'
    })
    .catch(() => { vocabBooksError.value = '词书列表加载失败' })
    .finally(() => {
      vocabBooksLoading.value = false
      vocabBooksLoaded.value = true
    })
}
watch(taskType, (type) => {
  if (type === 'vocabulary' && !vocabBooksLoaded.value) loadVocabBooks()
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

// 背单词：读取本次设置对象的进行中计划（最多 4 个并发）。不修改已有设置时，已有计划的学生自动移出并提示。
const loadVocabPlanStates = () => {
  cancelVocabPlanReads()
  const generation = vocabPlanGeneration
  const controller = new AbortController()
  vocabPlanController = controller
  const current = () =>
    !disposed && generation === vocabPlanGeneration && !controller.signal.aborted &&
    props.visible && taskType.value === 'vocabulary'
  const queue = vocabTargets.value.slice()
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
          vocabPlanRefs.value = { ...vocabPlanRefs.value, [studentId]: { id: active.id, version: active.version, controller: active.controller, segments: planSegments(active), dailyNewWords: active.dailyNewWords } }
        } else if (state === 'none' && current()) {
          const refs = { ...vocabPlanRefs.value }
          delete refs[studentId]
          vocabPlanRefs.value = refs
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

// Reset form when modal opens. This reads several props, so it runs after the parent has applied all of
// them in this update (a pre-flush watcher, still before this drawer renders) rather than synchronously
// on `visible`, which may change before `initialView` or the targets of the same update arrive.
// Pre-flush watchers run in registration order: this one must stay above the plan-state watcher below,
// which reads the targets and task type it sets.
watch(() => props.visible, (newVal) => {
  if (newVal) {
    editingScope.value = false
    editingCount.value = false
    initialCount.value = 20
    studentView.value = props.initialView ?? 'settings'
    showHandBack.value = false
    // Vocabulary is only opened for given students; a homework open never resumes it.
    if (props.initialTaskType) taskType.value = props.initialTaskType
    else if (taskType.value === 'vocabulary') taskType.value = 'normal'
    // Preset targets belong only to Daily vocabulary settings.
    const current = selectedStudent.value?.id
    const known = (id: string) => students.value.some(student => student.id === id)
    if (taskType.value === 'vocabulary') {
      // Vocabulary settings apply only to the given students, or the student being viewed; no draft carries over.
      selectedStudentIds.value = props.initialStudentIds?.length
        ? props.initialStudentIds.filter(known)
        : current && known(current) ? [current] : []
      vocabTargets.value = selectedStudentIds.value.slice()
      vocabEditorEpoch.value++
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

// 只在打开背单词、设置对象或学生列表变化时读取；离开背单词、关闭弹窗或卸载时取消并清空。
watch(
  () => [props.visible, taskType.value, students.value.map(s => s.id).join('|'), vocabTargets.value.join('|')] as const,
  ([visible, type, studentIds, targets], previous) => {
    if (previous && visible === previous[0] && type === previous[1] && studentIds === previous[2] && targets === previous[3]) return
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
    JSON.stringify(vocabScope.value ? [vocabScope.value.segments, vocabScope.value.dailyNewWords] : null),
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
  if (isSubmitting.value || attachmentDraft.value.busy || showHandBack.value || handingBack.value) return
  emit('close')
}

// Clear the draft so the next open starts empty instead of repeating what was just created.
const resetForm = () => {
  attachmentDraft.value = { images: [], links: [] }
  selectedStudentIds.value = []
  vocabTargets.value = []
  title.value = ''
  assignmentInstructions.value = ''
  deadline.value = ''
  gradingType.value = 'Points'
  maxScore.value = 100
  periodDays.value = 7
  startDate.value = todayDateString()
  vocabScope.value = null
  vocabAttemptFailed.value = false
  resultPanel.value = null
}

// A draft and its uploads belong to the student being viewed, never the next one.
watch(homeworkStudentId, () => {
  homeworkGeneration++
  if (taskType.value !== 'vocabulary') {
    resetForm()
    isSubmitting.value = false
  }
}, { flush: 'sync' })

// Fully successful creation closes the drawer, so a second click can no longer
// resubmit the same draft and produce duplicate tasks.
const finishWithSuccess = (message: string) => {
  showToast(message, 'success')
  emit('created')
  resetForm()
  emit('close')
}

// Hand the settings back to the student (the old plan detail's 撤销指派); the drawer closes like a save.
const cancelHandBack = () => { if (!handingBack.value) showHandBack.value = false }
const executeHandBack = async () => {
  const plan = vocabPrefill.value
  if (!plan || handingBack.value || isSubmitting.value) return
  handingBack.value = true
  try {
    const result = await revokeVocabAssignment(plan.id)
    if (result.success) {
      showHandBack.value = false
      finishWithSuccess('已撤销指派，学习设置交还学生管理')
    } else {
      showToast(getVocabErrorMessage(result.errorCode, result.message || '撤销失败，请重试'), 'warning')
    }
  } catch {
    showToast('操作失败，请重试', 'warning')
  } finally {
    handingBack.value = false
  }
}

// Opening or closing invalidates in-flight homework work at once, before anything else in the same tick.
watch(() => props.visible, (open) => {
  homeworkGeneration++
  if (!open && taskType.value !== 'vocabulary') {
    attachmentDraft.value = { ...attachmentDraft.value, busy: false }
    isSubmitting.value = false
  }
}, { flush: 'sync' })


async function saveCount(count: number) {
  const id = vocabSingle.value
  if (!id || !scopeReadable.value || isSubmitting.value || handingBack.value || !Number.isInteger(count) || count < 1 || count > 200) return false
  const plan = vocabPrefill.value
  if (!plan) { initialCount.value = count; return true }
  isSubmitting.value = true
  const epoch = vocabEditorEpoch.value
  const current = () => !disposed && props.visible && epoch === vocabEditorEpoch.value && id === vocabSingle.value
  try {
    const result = await updateVocabPlan(plan.id, { version: plan.version, dailyNewWords: count })
    if (!current()) return false
    if (!result.success) {
      showToast(getVocabErrorMessage(result.errorCode, result.message || '词数保存失败，请重试'), 'warning')
      if (result.errorCode === 'VOCAB_PLAN_VERSION_CONFLICT') { editingCount.value = false; loadVocabPlanStates() }
      return false
    }
    if (result.data) vocabPlanRefs.value = { ...vocabPlanRefs.value, [id]: { ...plan, controller: result.data.controller, version: result.data.version, dailyNewWords: result.data.dailyNewWords } }
    else loadVocabPlanStates()
    showToast('每日学习量已保存', 'success')
    emit('created')
    return true
  } catch {
    if (current()) showToast('词数保存失败，请重试', 'warning')
    return false
  } finally {
    if (current()) isSubmitting.value = false
  }
}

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
        segments: vocabScope.value!.segments,
        dailyNewWords: studentTabs.value ? initialCount.value : vocabScope.value!.dailyNewWords,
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
    const { segments, dailyNewWords, scopeChanged } = vocabScope.value!
    for (const id of existing) {
      const plan = vocabPlanRefs.value[id]
      // Adjusting one student without touching the books sends only the group size, so the scope is not
      // re-read and the "new words exhausted" mark stays.
      const keepScope = vocabPrefill.value?.id === plan.id && !scopeChanged
      const changes = keepScope ? { dailyNewWords: studentTabs.value ? plan.dailyNewWords : dailyNewWords }
        : studentTabs.value ? { segments } : { segments, dailyNewWords }
      const result = await updateVocabPlan(plan.id, { version: plan.version, ...changes })
      if (result.success) {
        saved.push(id)
        if (result.data) vocabPlanRefs.value = { ...vocabPlanRefs.value, [id]: { ...plan, version: result.data.version, controller: result.data.controller, segments: planSegments(result.data), dailyNewWords: result.data.dailyNewWords } }
        results.push({ studentName: studentName(id), success: true, statusLabel: plan.controller === 'Student' ? '已修改，转为由你管理' : '已修改' })
      } else {
        results.push({ studentName: studentName(id), success: false, errorMessage: getVocabErrorMessage(result.errorCode, result.message || '保存失败，请重试') })
        if (studentTabs.value && result.errorCode === 'VOCAB_PLAN_VERSION_CONFLICT') {
          editingScope.value = false
          loadVocabPlanStates()
        }
      }
    }
    if (results.length > 0 && results.every(item => item.success)) {
      if (studentTabs.value) {
        editingScope.value = false
        showToast(existing.length && !scopeChanged ? '已接管当前计划' : '教材已保存', 'success')
        if (fresh.length) loadVocabPlanStates()
        emit('created')
      } else {
        finishWithSuccess(`已保存 ${saved.length} 名学生的背单词设置`)
      }
      return
    }
    vocabAttemptFailed.value = true
    selectedStudentIds.value = selected.filter(id => !saved.includes(id))
    resultPanel.value = { success: saved.length > 0, createdCount: saved.length, results, errorMessage: results.find(item => !item.success)?.errorMessage }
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
  if (!canSubmit.value || isSubmitting.value || handingBack.value) return
  if (savesSettings.value) {
    await submitVocabularySettings()
    return
  }

  isSubmitting.value = true
  resultPanel.value = null

  const subject = selectedSubjectValue.value ?? teacherSubjects.value[0] ?? 0
  const isHomework = taskType.value !== 'vocabulary'
  const generation = homeworkGeneration
  const currentHomework = () => !disposed && props.visible && generation === homeworkGeneration

  try {
    if (isHomework) {
      const studentId = homeworkStudentId.value
      const taskLabel = taskType.value === 'normal' ? '作业' : '打卡任务'
      const common = {
        studentId,
        subject,
        title: title.value.trim(),
        assignmentInstructions: assignmentInstructions.value.trim() || undefined,
        assignmentImagePartIds: attachmentDraft.value.images.flatMap(image => image.partId ? [image.partId] : []),
        assignmentLinks: attachmentDraft.value.links.map(link => link.trim()),
      }
      const result = taskType.value === 'normal'
        ? await createNormalHomework({
          ...common,
          worksheetId: worksheetId.value || undefined,
          gradingType: gradingType.value,
          maxScore: gradingType.value === 'Points' ? maxScore.value : undefined,
          deadline: deadline.value ? endOfLocalDayIso(deadline.value) : undefined,
        })
        : await createPeriodicTask({
          ...common,
          periodDays: periodDays.value,
          startDate: startDate.value,
        })

      if (!currentHomework()) return
      if (result.success) {
        finishWithSuccess(`已给 ${studentName(studentId)} 创建${taskLabel}`)
      } else {
        if (result.errorCode === 'WORKSHEET_EXPIRED') worksheetPicker.value?.invalidate()
        const message = result.message || `创建${taskLabel}失败`
        resultPanel.value = {
          success: false,
          createdCount: 0,
          results: [{ studentName: studentName(studentId), success: false, errorMessage: message }],
          errorMessage: message,
        }
        showToast(message, 'warning')
      }
    } else {
      // Create daily settings through Student; vocabulary never creates homework.
      const operationId = vocabOperationId.value || newOperationId()
      const result = await assignVocabularyPlans({
        studentIds: selectedStudentIds.value,
        segments: vocabScope.value!.segments,
        dailyNewWords: vocabScope.value!.dailyNewWords,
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
    if (isHomework && !currentHomework()) return
    resultPanel.value = {
      success: false,
      createdCount: 0,
      results: [],
      errorMessage: '创建失败，请稍后重试',
    }
    showToast('创建失败，请稍后重试', 'warning')
  } finally {
    if (!isHomework || currentHomework()) isSubmitting.value = false
  }
}
</script>

<style scoped>
.vocab-parameters { margin: 12px 0 8px; }
.plan-count { margin-bottom: 14px; }
.scope-save { margin-top: 14px; }
.scope-summary p { margin: 8px 0; font-size: 14px; color: var(--color-text-secondary); }
.scope-summary ul { list-style: none; padding: 0; margin: 0; }
.scope-summary li { display: flex; align-items: baseline; flex-wrap: wrap; gap: 4px 12px; overflow-wrap: anywhere; }
.scope-summary li + li { margin-top: 8px; }
.scope-summary span { font-size: 13px; color: var(--color-text-secondary); }
.vocabulary-notebook { margin-top: 14px; }

:global(.drawer-overlay > .drawer-container.create-task-drawer) {
  width: min(560px, 100%);
  height: min(760px, 90vh);
}

@media (min-width: 768px) {
  /* Specific enough to beat BaseDrawer's desktop width: auto, which shrank the form to its minimum. */
  :global(.drawer-overlay > .drawer-container.create-task-drawer) {
    width: min(560px, calc(100vw - 48px));
  }
  /* The vocabulary form lays book and unit cards out in two columns. */
  :global(.drawer-overlay > .drawer-container.create-task-drawer.vocab-settings-drawer) {
    width: min(680px, calc(100vw - 48px));
    height: min(860px, 92vh);
  }
}

.form-section.divided {
  padding: 16px 0;
  border-top: 1px dashed var(--color-border);
  border-bottom: 1px dashed var(--color-border);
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

.grading-options {
  display: grid;
  grid-template-columns: repeat(3, minmax(0, 1fr));
  gap: 8px;
}

.grading-option {
  position: relative;
  padding: 9px 8px;
  border: 1px solid var(--color-border);
  border-radius: var(--radius-sm);
  background: var(--color-surface);
  color: var(--color-text-secondary);
  font-size: 13px;
  text-align: center;
  cursor: pointer;
  transition: border-color 0.2s var(--ease-out-quart), background-color 0.2s var(--ease-out-quart), color 0.2s var(--ease-out-quart);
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
  inset: 0;
  width: 100%;
  height: 100%;
  margin: 0;
  opacity: 0;
  cursor: inherit;
}

.grading-details {
  display: grid;
  margin-top: 12px;
}

/* Retain every panel's intrinsic height so switching cannot move the scroll boundary. */
.grading-detail {
  grid-area: 1 / 1;
  align-self: center;
  margin: 0;
  visibility: hidden;
}

.grading-detail.active {
  visibility: visible;
}

.grading-hint {
  color: var(--color-text-secondary);
  font-size: 13px;
  line-height: 1.7;
}

.max-score-field {
  display: grid;
  grid-template-columns: auto minmax(0, 150px) auto;
  align-items: center;
  gap: 8px;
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

.vocab-target-list {
  display: flex;
  flex-wrap: wrap;
  gap: 8px;
  margin: 0;
  padding: 0;
  list-style: none;
}

.vocab-target {
  display: inline-flex;
  align-items: center;
  gap: 8px;
  padding: 8px 12px;
  background: var(--color-surface);
  border: 1px solid var(--color-border);
  border-radius: var(--radius-sm);
}

.student-name-text {
  font-size: 14px;
  color: var(--color-text-primary);
  flex: 1;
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

<style src="../styles/homework-form.css"></style>
