<template>
  <BaseDrawer
    :visible="visible"
    max-width="760px"
    drawer-class="teacher-task-drawer homework-detail-drawer"
    :dialog-label="heading"
    :dismissal-locked="submitting || assignmentActive || confirmingClose || resting"
    @close="requestClose"
  >
    <template #header>
      <div class="task-heading">
        <h2 ref="headingRef" class="dialog-title" :class="{ 'is-whole': wholeHeading }" tabindex="-1">{{ heading }}</h2>
        <button v-if="longHeading" type="button" class="heading-toggle" :aria-expanded="wholeHeading" @click="wholeHeading = !wholeHeading">{{ wholeHeading ? '收起标题' : '展开标题' }}</button>
        <div v-if="homework && !loading && !finished" class="task-heading-meta">
          <HomeworkContextTags :homework="homework" :student-name="studentName" :subject-name="subjectName" />
          <p v-if="deadlineText" class="task-heading-note">{{ deadlineText }}</p>
        </div>
      </div>
      <div class="task-dialog-tools">
        <HomeworkAssignmentActions v-if="homework && !loading && !finished" :homework="homework" :student-name="studentName" :subject-name="subjectName" :disabled="submitting" :reload="refreshKeepingDraft" @active-change="assignmentActive = $event" @saved="handleAssignmentSaved" @deleted="handleAssignmentDeleted" />
        <CloseButton variant="quiet" aria-label="关闭作业详情" :disabled="submitting || assignmentActive" @click="requestClose" />
      </div>
    </template>
    <SkeletonCard v-if="loading" variant="detail" :count="3" />
    <p v-else-if="loadError" class="ip-alert load-error" role="alert">{{ loadError }} <button type="button" @click="reload">重试</button></p>
    <!-- The review is saved: say what was recorded, then offer the next submission. -->
    <div v-else-if="homework && finished" :id="finishedId" class="finished">
      <span class="finished-seal" aria-hidden="true"><svg viewBox="0 0 24 24"><path d="m5 12.5 4.5 4.5L19 7.5"/></svg></span>
      <h3 class="finished-title">{{ finished.title }}</h3>
      <p v-if="studentName" class="finished-work">{{ studentName }}</p>
      <p v-if="finished.grade" class="finished-grade"><span>{{ finished.gradeLabel }}</span><b>{{ finished.grade }}</b><span>{{ finished.gradeUnit }}</span></p>
      <p v-if="finished.comments" class="finished-comments">评语：{{ finished.comments }}</p>
      <button type="button" class="finished-edit" @click="reload">修改这次批阅</button>
    </div>
    <div v-else-if="homework" class="content">
      <section v-if="homework.assignmentInstructions || homework.detail?.assignmentInstructions" class="assignment-section">
        <h3 class="ip-group-title">作业要求</h3>
        <p class="text">{{ homework.assignmentInstructions || homework.detail?.assignmentInstructions }}</p>
      </section>

      <HomeworkAttachments ref="attachmentsRef" @preview-change="showAttachment = $event" :fetcher="apiFetch" :student-id="homework.studentId" :attachments="homework.attachments" />

      <p v-if="nothingYet" class="ip-note state">等学生提交后，就可以在这里批阅。</p>

      <section v-if="imagePaths.length || submissionComments || submittedText" class="submission">
        <div class="section-head">
          <h3 class="ip-group-title">学生提交<span v-if="imagePaths.length" class="ip-group-count">{{ imagePaths.length }} 张</span></h3>
          <span v-if="submittedText" class="submission-meta">
            <time class="submission-time" :datetime="homework.detail?.submittedAt" :title="exactLabel(homework.detail?.submittedAt)" :aria-label="`提交时间：${submittedText}`">{{ submittedText }}</time>
            <span v-if="submissionTiming" class="submission-timing" :class="`is-${submissionTiming.tone}`">{{ submissionTiming.text }}</span>
          </span>
        </div>
        <div v-if="imagePaths.length" class="thumb-grid">
          <div v-for="(path, index) in imagePaths" :key="`${index}:${path}`" class="thumb" :class="{ 'is-annotated': isAnnotated(path) }">
            <HomeworkAnnotationThumbnail
              :image-url="buildImageUrl(path, 'medium')"
              :document-json="annotationFor(path)?.documentJson"
              :alt="`${canManage ? '在线批改' : '查看'}第 ${index + 1} 张${isAnnotated(path) ? '（已批注）' : ''}`"
              @click="openImage(index)"
            >
              <span class="thumb-index">{{ index + 1 }}</span>
              <span class="thumb-action" aria-hidden="true">
                <svg v-if="!canManage" viewBox="0 0 24 24"><circle cx="11" cy="11" r="6.5"/><path d="m20 20-4.2-4.2M11 8.5v5M8.5 11h5"/></svg>
                <svg v-else-if="isAnnotated(path)" viewBox="0 0 24 24"><path d="m5 12.5 4.5 4.5L19 7.5"/></svg>
                <svg v-else viewBox="0 0 24 24"><path d="M4 20h4L19 9a2.8 2.8 0 0 0-4-4L4 16v4Z"/><path d="m13.5 6.5 4 4"/></svg>
                {{ !canManage ? '查看' : isAnnotated(path) ? '已批注' : '批改' }}
              </span>
            </HomeworkAnnotationThumbnail>
          </div>
        </div>
        <p v-if="imagePaths.length && canManage" class="review-note">点图片在线批改，批注自动保存。</p>
        <blockquote v-if="submissionComments" class="student-message">
          <span class="student-message-label"><svg viewBox="0 0 24 24" aria-hidden="true"><path d="M21 12a8 8 0 0 1-11.6 7.1L4 20l1-4.6A8 8 0 1 1 21 12Z"/></svg>学生留言</span>
          <p class="student-note">{{ submissionComments }}</p>
        </blockquote>
      </section>

      <section v-if="homework.status === 2 || (homework.status === 3 && (canReview || reviewResultText || homework.detail?.reviewComments))" class="review-section">
        <template v-if="(homework.status === 2 || homework.status === 3) && canReview">
          <div class="section-head">
            <h3 class="ip-group-title">评语<span class="ip-group-count">选填</span></h3>
            <span v-if="homework.status === 3" class="section-hint">修改后覆盖当前结果</span>
            <span class="comment-count" :class="{ 'is-near': reviewComments.length > 900 }">{{ reviewComments.length }} / 1000</span>
          </div>
          <div class="review-form">
            <label class="comment-field">
              <textarea v-model="reviewComments" :readonly="locked" rows="3" maxlength="1000" aria-label="评语（选填，最多 1000 字）" placeholder="写点鼓励或改进建议。" />
            </label>
          </div>
        </template>
        <p v-else-if="homework.status === 2" class="ip-note state">你没有批阅这份作业的权限，只能查看。</p>
        <template v-else-if="homework.status === 3 && (reviewResultText || homework.detail?.reviewComments)">
          <div class="section-head">
            <h3 class="ip-group-title">批阅结果</h3>
            <time v-if="reviewedText" class="submission-time" :datetime="homework.detail?.reviewedAt" :title="exactLabel(homework.detail?.reviewedAt)" :aria-label="`批阅时间：${reviewedText}`">{{ reviewedText }}</time>
          </div>
          <div class="ip-note review-result" data-tone="green">
            <strong v-if="reviewResultText">{{ reviewResultText }}</strong>
            <p v-if="homework.detail?.reviewComments">{{ homework.detail.reviewComments }}</p>
          </div>
        </template>
      </section>
    </div>

    <template v-if="homework && !loading && finished" #footer>
      <p v-if="next" class="next-note"><b>还有 {{ next.remaining }} 份待批阅</b><span v-if="next.title">下一份：{{ next.title }}</span></p>
      <button type="button" class="task-button task-button--secondary" @click="requestClose">返回列表</button>
      <button v-if="next" ref="nextRef" type="button" :aria-describedby="finishedId" :aria-disabled="nextLoading" class="task-button task-button--primary" @click="goNext">
        <template v-if="nextLoading"><span class="task-button-spinner" aria-hidden="true"></span>正在打开…</template>
        <template v-else>批下一份<svg viewBox="0 0 24 24" aria-hidden="true"><path d="m9 6 6 6-6 6"/></svg></template>
      </button>
    </template>
    <template v-else-if="homework && !loading && (showReviewAction || nudgeRequest)" #footer>
      <p v-if="submitError" class="ip-alert submit-error" role="alert">{{ submitError }} <button v-if="submitConflict" type="button" :aria-disabled="refreshing" @click="refreshKeepingDraft">{{ refreshing ? '读取中…' : '读取最新内容' }}</button></p>
      <p v-if="recordedNote && !submitError" class="ip-note recorded-note" role="status">{{ recordedNote }}</p>
      <NudgeButton v-if="nudgeRequest" variant="task" :request="nudgeRequest" />
      <div v-if="showReviewAction && gradingType !== 'CommentOnly'" class="grade-dock" :class="{ 'is-invalid': !isReviewValid }">
        <span class="grade-dock-copy">
          <b>{{ gradingType === 'Percentage' ? '正确率' : '得分' }}</b>
          <small :id="hintId" role="status">{{ gradeHint }}</small>
        </span>
        <span class="grade-stepper">
          <button type="button" class="grade-step" :aria-label="`减 ${gradeStep}${gradeUnitWord}`" :aria-disabled="locked || !canStep(-1)" @click="stepGrade(-1)">
            <svg viewBox="0 0 24 24" aria-hidden="true"><path d="M6 12h12"/></svg>
          </button>
          <input
            v-model.number="gradeValue"
            class="grade-input"
            :style="{ '--digits': gradeDigits, '--grade-size': gradeSize }"
            type="number"
            inputmode="decimal"
            min="0"
            :max="gradeMaximum"
            step="any"
            :aria-label="gradingType === 'Percentage' ? '正确率（%）' : `得分（满分 ${maxScore} 分）`"
            :aria-invalid="!isReviewValid"
            :aria-describedby="hintId"
            :readonly="locked"
            @focus="selectGrade"
            @click="settleSelection"
            @keydown="focusedGrade = null"
            @wheel="($event.target as HTMLElement).blur()"
            @keydown.up.prevent="stepGrade(1)"
            @keydown.down.prevent="stepGrade(-1)"
          />
          <button type="button" class="grade-step" :aria-label="`加 ${gradeStep}${gradeUnitWord}`" :aria-disabled="locked || !canStep(1)" @click="stepGrade(1)">
            <svg viewBox="0 0 24 24" aria-hidden="true"><path d="M6 12h12M12 6v12"/></svg>
          </button>
        </span>
        <span class="grade-unit">{{ gradingType === 'Percentage' ? '%' : `/ ${maxScore}` }}</span>
      </div>
      <button v-if="showReviewAction" type="button" class="task-button task-button--primary" :aria-busy="submitting" :aria-disabled="locked" :disabled="!isReviewValid" @click="submitReview">
        <span v-if="submitting" class="task-button-spinner" aria-hidden="true"></span>
        <svg v-else viewBox="0 0 24 24" aria-hidden="true"><path d="m5 12 4 4L19 6"/></svg>
        {{ submitting ? '提交中…' : submitLabel }}
      </button>
    </template>

    <ConfirmDialog
      :visible="confirmingClose"
      title="不提交就关闭？"
      :description="closeWarning"
      confirm-text="放弃并关闭"
      cancel-text="继续批阅"
      managed-focus
      dialog-class="teacher-action-confirm"
      @cancel="confirmingClose = false"
      @confirm="discardAndClose"
    />

    <ImagePreview
      v-model:visible="showImagePreview"
      :image-urls="imagePaths.map(path => buildImageUrl(path, 'full'))"
      :thumbnail-urls="imagePaths.map(path => buildImageUrl(path, 'medium'))"
      v-model:index="currentImageIndex"
      :initial-index="currentImageIndex"
    >
      <template #tools>
        <HomeworkPageNotes :key="currentImageIndex" :document-json="annotationFor(imagePaths[currentImageIndex])?.documentJson" />
      </template>
      <template #overlay="{ index, scale }">
        <HomeworkAnnotationOverlay
          v-if="annotationFor(imagePaths[index])"
          :document-json="annotationFor(imagePaths[index])?.documentJson"
          :scale="scale"
        />
      </template>
    </ImagePreview>

    <ImageAnnotationEditor
      v-if="annotationSourcePath && canManage"
      :visible="showAnnotationEditor"
      :page-key="annotationSourcePath"
      :load-page="loadAnnotationPage"
      :save-page="saveAnnotationPage"
      :thumbnail-url="buildImageUrl(annotationSourcePath, 'medium')"
      :image-index="currentImageIndex"
      :image-count="imagePaths.length"
      @close="showAnnotationEditor = false"
      @navigate="navigateAnnotation"
      @abandon="abandonAnnotation"
    />
  </BaseDrawer>
</template>

<script lang="ts">
/** Kept in memory only, so the words never outlive the page. */
let rescued: { id: string; teacher?: string; version?: number; grade?: number | null; comments?: string } | null = null
</script>

<script setup lang="ts">
import HomeworkAssignmentActions from './HomeworkAssignmentActions.vue'
import HomeworkContextTags from './HomeworkContextTags.vue'
import { useAuth } from '@/composables/useAuth'
import HomeworkAttachments from '@shared/components/data/HomeworkAttachments.vue'
import { computed, nextTick, onBeforeUnmount, ref, toRef, useId, watch } from 'vue'
import {
  getHomeworkErrorMessage,
  useHomework,
  withTimeout,
  type HomeworkAnnotation,
  type HomeworkListItem,
} from '@/composables/useHomework'
import { useToast } from '@shared/composables/useToast'
import { resolveImageUrl } from '@shared/utils/url'
import BaseDrawer from '@shared/components/data/BaseDrawer.vue'
import HomeworkPageNotes from '@shared/components/data/HomeworkPageNotes.vue'
import HomeworkAnnotationOverlay from '@shared/components/data/HomeworkAnnotationOverlay.vue'
import ImagePreview from '@shared/components/data/ImagePreview.vue'
import { useEnumOptions } from '@/composables/useEnumOptions'
import CloseButton from '@shared/components/common/CloseButton.vue'
import ConfirmDialog from '@shared/components/common/ConfirmDialog.vue'
import SkeletonCard from '@shared/components/common/SkeletonCard.vue'
import ImageAnnotationEditor from './ImageAnnotationEditor.vue'
import NudgeButton from './NudgeButton.vue'
import { studentLink, type NudgeRequest } from '@/composables/useNudge'
import { homeworkNudge, nudgeKey } from '@/utils/nudge'
import { hasAnnotationMarks, sameAnnotationDocument } from '@shared/utils/homeworkAnnotation'
import { useBackClose } from '@/composables/useBackClose'
import { useLeaveGuard } from '@/composables/useLeaveGuard'
import { exactLabel, momentLabel } from '@shared/utils/dateTime'
import HomeworkAnnotationThumbnail from '@shared/components/data/HomeworkAnnotationThumbnail.vue'

const { apiFetch, userInfo, isLoggedIn } = useAuth()
const assignmentActive = ref(false)

const props = defineProps<{
  visible: boolean
  homeworkId: string | null
  studentId?: string | null
  studentName?: string | null
  /** The homework's name, known to the list before the detail arrives. */
  title?: string | null
  /** What else waits for review, besides this homework. Null when nothing does or the opener has no list. */
  next?: { title?: string; remaining: number } | null
  /** The next one is being looked up on another page of the list. */
  nextLoading?: boolean
}>()
/** `reviewed` carries the homework whose review was recorded, or nothing when only the task or its pictures changed. */
const emit = defineEmits<{ close: []; reviewed: [homeworkId?: string, waiting?: boolean]; next: [] }>()
const { fetchHomeworkDetail, reviewHomework, saveHomeworkAnnotation } = useHomework()
const { showToast } = useToast()
const { getSubjectName } = useEnumOptions()
const homework = ref<HomeworkListItem | null>(null)
const loading = ref(false)
const loadError = ref('')
const submitting = ref(false)
const submitError = ref('')
const submitConflict = ref(false)
const refreshing = ref(false)
/** What is on its way to or from the server is fixed: nothing typed meanwhile could be part of it. */
const locked = computed(() => submitting.value || refreshing.value)
/** A review found on the server while this one was being written. */
const recordedNote = ref('')
/** The homework changed or went away elsewhere, so the list behind is out of date. */
let changedElsewhere = false
/** The review last sent, to recognise it when its answer was lost but it was recorded. */
let lastSent: { grade?: number; comments: string } | null = null
const confirmingClose = ref(false)
/** What the last submit recorded; set only while the finished view is up. */
const finished = ref<{ title: string; gradeLabel: string; grade: string; gradeUnit: string; comments: string } | null>(null)
/** Focus moves to 批下一份, which then reads out what was recorded. */
const finishedId = useId()
const hintId = useId()
/**
 * A panel that has just replaced the one under the finger ignores presses for a moment: a second tap on 完成批阅
 * must not skip the result, close the drawer or submit the next homework unread.
 */
const resting = ref(false)
let restTimer: ReturnType<typeof setTimeout> | undefined
const rest = (ms: number) => {
  resting.value = true
  clearTimeout(restTimer)
  restTimer = setTimeout(() => { resting.value = false }, ms)
}
/** It waited for a review when the drawer opened on it, so whatever happened since, its review leads on to the next one. */
let openedWaiting = false
/** Pictures were marked since the drawer opened on this homework. */
let markedHere = false
const nextRef = ref<HTMLButtonElement | null>(null)
const headingRef = ref<HTMLElement | null>(null)
/** On a phone a long title is cut after two lines, which a press on 展开标题 undoes. */
const longHeading = ref(false)
const wholeHeading = ref(false)
const heading = computed(() => (homework.value && !loading.value ? homework.value.title : props.title) || '作业详情')
watch([heading, headingRef], async () => {
  wholeHeading.value = false
  await nextTick()
  const el = headingRef.value
  longHeading.value = !!el && el.scrollHeight > el.clientHeight + 2
}, { flush: 'post' })
const gradeValue = ref<number | null>(null)
const reviewComments = ref('')
const showAnnotationEditor = ref(false)
const annotationSourcePath = ref<string | null>(null)
const currentImageIndex = ref(0)
const showImagePreview = ref(false)
const showAttachment = ref(false)
const attachmentsRef = ref<InstanceType<typeof HomeworkAttachments> | null>(null)

const buildImageUrl = (path: string, size: 'medium' | 'full'): string =>
  resolveImageUrl(`/api/image?path=${encodeURIComponent(path)}&size=${size}`) ?? ''

const annotationFor = (sourcePath: string) => homework.value?.detail?.annotations?.find(item => item.sourceImagePath === sourcePath) ?? null
const isAnnotated = (sourcePath: string) => hasAnnotationMarks(annotationFor(sourcePath)?.documentJson)
const canManage = computed(() => homework.value?.canManage === true)
const canReview = computed(() => homework.value?.canReview === true)
const gradingType = computed(() => homework.value?.gradingType ?? 'Points')
const maxScore = computed(() => homework.value?.maxScore ?? 100)
const isReviewValid = computed(() => {
  if (gradingType.value === 'CommentOnly') return true
  if (typeof gradeValue.value !== 'number' || !Number.isFinite(gradeValue.value)) return false
  const maximum = gradingType.value === 'Percentage' ? 100 : maxScore.value
  const scaledValue = gradeValue.value * 100
  return gradeValue.value >= 0
    && gradeValue.value <= maximum
    && Math.abs(scaledValue - Math.round(scaledValue)) <= 1e-8
})
/** The field grows for two decimals and no further, so a mistyped grade never pushes the button to another line. */
const gradeDigits = computed(() => {
  const full = String(gradeMaximum.value).length, typed = String(gradeValue.value ?? '').length
  return Math.min(Math.max(typed, full), Math.max(typed > 6 ? 6 : 5, full))
})
/** A longer grade, such as 9999.75, is set smaller instead. */
const gradeSize = computed(() => { const length = String(gradeValue.value ?? '').length; return length > 6 ? '16px' : length > 5 ? '18px' : undefined })
const gradeMaximum = computed(() => gradingType.value === 'Percentage' ? 100 : maxScore.value)
/** The stepper moves whole points, or 5% at a time on a percentage. */
const gradeStep = computed(() => gradingType.value === 'Percentage' ? 5 : 1)
const gradeUnitWord = computed(() => gradingType.value === 'Percentage' ? '%' : ' 分')
const currentGrade = () => typeof gradeValue.value === 'number' && Number.isFinite(gradeValue.value) ? gradeValue.value : null
const canStep = (direction: 1 | -1) => {
  const value = currentGrade()
  if (value === null) return true
  return direction < 0 ? value > 0 : value < gradeMaximum.value
}
const stepGrade = (direction: 1 | -1) => {
  if (locked.value) return
  const value = currentGrade() ?? gradeMaximum.value
  const next = Math.round((value + direction * gradeStep.value) * 100) / 100
  gradeValue.value = Math.min(gradeMaximum.value, Math.max(0, next))
}
/**
 * Typing replaces the grade. A press places its caret after focusing the field, and Safari does so even after the
 * click, so the press that brought the focus selects once more when it is over.
 */
let focusedGrade: string | null = null
const selectGrade = (event: FocusEvent) => { const input = event.target as HTMLInputElement; input.select(); focusedGrade = input.value }
const settleSelection = (event: MouseEvent) => {
  const input = event.target as HTMLInputElement, untouched = focusedGrade
  focusedGrade = null
  if (untouched === null || input.value !== untouched) return
  input.select()
  setTimeout(() => { if (document.activeElement === input && input.value === untouched) input.select() })
}
/** The grade opens on full marks. Submitting that unchanged is said out loud, so a forgotten grade is not mistaken for one given. */
const submitLabel = computed(() => homework.value?.status === 3 ? '更新批阅'
  : gradingType.value !== 'CommentOnly' && homework.value?.detail?.gradeValue == null && homework.value?.detail?.score == null && gradeValue.value === gradeMaximum.value
    ? '按满分完成' : '完成批阅')
const gradeHint = computed(() => {
  const value = gradeValue.value, unit = gradingType.value === 'Percentage' ? '%' : ''
  if (typeof value !== 'number') return '请打分'
  if (!isReviewValid.value) return value < 0 || value > gradeMaximum.value ? `请填 0–${gradeMaximum.value}${unit}` : '最多两位小数'
  return gradingType.value === 'Percentage' ? '0–100%' : `满分 ${maxScore.value} 分`
})
const reviewResultText = computed(() => {
  if (gradingType.value === 'CommentOnly') return ''
  const value = homework.value?.detail?.gradeValue ?? homework.value?.detail?.score
  if (value == null) return ''
  return gradingType.value === 'Percentage'
    ? `正确率：${value}%`
    : `得分：${value} / ${maxScore.value} 分`
})
const imagePaths = computed(() => homework.value?.detail?.imagePaths ?? [])
const submissionComments = computed(() => homework.value?.detail?.submissionComments || homework.value?.detail?.comments || '')
const subjectName = computed(() => homework.value ? getSubjectName(homework.value.subject) : '')
const showReviewAction = computed(() => (homework.value?.status === 2 || homework.value?.status === 3) && canReview.value)
/** 催一下 while the student has not submitted: the only footer action of a pending homework. */
const nudgeRequest = computed<NudgeRequest | null>(() => {
  const item = homework.value
  if (!item || !props.studentId || !props.studentName) return null
  const text = homeworkNudge(item, props.studentName, studentLink({ go: 'homework', student: props.studentId, id: item.id }), new Date())
  return text ? { key: nudgeKey('homework', props.studentId, item.id), studentName: props.studentName, text } : null
})
const deadlineText = computed(() => {
  const value = homework.value?.deadline
  if (!value) return ''
  const date = new Date(value)
  if (!Number.isFinite(date.getTime())) return ''
  return `截止 ${momentLabel(date)}`
})
const submittedText = computed(() => {
  const value = homework.value?.detail?.submittedAt
  if (!value || homework.value?.status === 1) return ''
  const date = new Date(value)
  if (!Number.isFinite(date.getTime())) return ''
  return momentLabel(date)
})
const reviewedText = computed(() => {
  const date = new Date(homework.value?.detail?.reviewedAt ?? '')
  return Number.isFinite(date.getTime()) ? momentLabel(date) : ''
})
/** Unsubmitted work without requirements or attachments would otherwise open on a blank panel. */
const nothingYet = computed(() => {
  const item = homework.value
  return item?.status === 1 && !item.assignmentInstructions && !item.detail?.assignmentInstructions && !item.attachments?.length
})
/** On time, or how late the work came in, beside the submission time. */
const submissionTiming = computed(() => {
  const submitted = homework.value?.detail?.submittedAt, deadline = homework.value?.deadline
  if (!submittedText.value || !submitted || !deadline) return null
  const late = new Date(submitted).getTime() - new Date(deadline).getTime()
  if (!Number.isFinite(late)) return null
  if (late <= 0) return { tone: 'on-time', text: '按时提交' }
  const minutes = Math.max(1, Math.floor(late / 60000))
  const span = minutes < 60 ? `${minutes} 分钟` : minutes < 1440 ? `${Math.floor(minutes / 60)} 小时` : `${Math.floor(minutes / 1440)} 天`
  return { tone: 'late', text: `逾期 ${span}` }
})
// Managing teachers annotate the tapped picture; others only view it full size.
const openImage = (index: number) => {
  if (locked.value) return
  selectImage(index)
  if (canManage.value) openCurrentAnnotation()
  else showImagePreview.value = true
}
const currentImagePath = computed(() => imagePaths.value[currentImageIndex.value] ?? null)
const selectImage = (index: number) => {
  if (index >= 0 && index < imagePaths.value.length) currentImageIndex.value = index
}
const openCurrentAnnotation = () => {
  if (!canManage.value || !currentImagePath.value) return
  annotationSourcePath.value = currentImagePath.value
  showAnnotationEditor.value = true
}
const navigateAnnotation = (index: number) => {
  const path = imagePaths.value[index]
  if (path) {
    currentImageIndex.value = index
    annotationSourcePath.value = path
  }
}

const staleAnnotationPaths = new Set<string>()
/** The grade a homework opens with: the recorded one, or full marks. */
const initialGrade = (item: HomeworkListItem | null) => {
  if (item?.gradingType === 'CommentOnly') return null
  return item?.detail?.gradeValue ?? item?.detail?.score ?? (item?.gradingType === 'Percentage' ? 100 : item?.maxScore ?? 100)
}
/** Grade or comment differ from what the server holds, so closing would lose them. */
const gradeEdited = computed(() => gradeValue.value !== initialGrade(homework.value))
const commentEdited = computed(() => reviewComments.value.trim() !== (homework.value?.detail?.reviewComments ?? '').trim())
const hasDraft = computed(() => !loading.value && !finished.value && showReviewAction.value && (gradeEdited.value || commentEdited.value))

let detailTicket = 0
onBeforeUnmount(() => { detailTicket++; clearTimeout(restTimer); rescueDraft() })
useLeaveGuard(hasDraft)
/** An expired sign-in takes the panel away with the review in it; the same teacher finds it again on reopening the homework. */
const rescueDraft = () => {
  // Openers that mount the panel only while it is open take it away on every close.
  if (isLoggedIn.value) return
  if (props.visible && (hasDraft.value || submitting.value)) showToast(`登录已过期，批阅还没提交。${hasDraft.value ? '重新登录后再打开，内容还在。' : ''}`, 'warning', 6000)
  if (!hasDraft.value || !homework.value) return
  rescued = { id: homework.value.id, teacher, version: homework.value.assignmentVersion, grade: gradeEdited.value ? gradeValue.value : undefined, comments: commentEdited.value ? reviewComments.value : undefined }
}
let teacher: string | undefined
const restoreDraft = (item: HomeworkListItem) => {
  teacher = userInfo.value?.userId
  const draft = rescued
  if (!draft || draft.id !== item.id) return
  rescued = null
  if (draft.teacher !== teacher || !showReviewAction.value) return
  if (draft.grade !== undefined && draft.version === item.assignmentVersion) gradeValue.value = draft.grade
  if (draft.comments !== undefined) reviewComments.value = draft.comments
  if (hasDraft.value) showToast('已恢复上次没提交的内容', 'info')
}
/** A result or another homework starts at its head, wherever the last one was scrolled to. */
const toTop = () => {
  const panel = headingRef.value?.closest?.('.drawer-container')
  for (const el of [panel, panel?.querySelector('.drawer-body')]) if (el) el.scrollTop = 0
}
/** Keyboard and screen reader users carry on from the title when the control they were on is gone. */
const keepFocus = async () => {
  await nextTick()
  const active = globalThis.document?.activeElement
  if (props.visible && active && active === document.body) headingRef.value?.focus?.({ preventScroll: true })
}
/** Null when a newer read replaced this one. A dropped connection reads like any other failure. */
const readDetail = async (id: string) => {
  const ticket = ++detailTicket
  const result = await fetchHomeworkDetail(id).catch(() => null)
  if (ticket !== detailTicket) return null
  if (result?.success && result.data) return { item: result.data, message: '' }
  if (result?.errorCode === 'HOMEWORK_NOT_FOUND') { changedElsewhere = true; return { item: null, message: '这份作业已被删除。' } }
  return { item: null, message: getHomeworkErrorMessage(result?.errorCode, '暂时读不到这份作业，请重试。') }
}
const showDetail = (item: HomeworkListItem | null) => {
  staleAnnotationPaths.clear()
  homework.value = item
  gradeValue.value = initialGrade(item)
  reviewComments.value = item?.detail?.reviewComments ?? ''
  submitError.value = ''
  submitConflict.value = false
  recordedNote.value = ''
  finished.value = null
  currentImageIndex.value = 0
  annotationSourcePath.value = null
}
const loadDetail = async (id: string) => {
  loading.value = true
  loadError.value = ''
  const result = await readDetail(id)
  if (!result) return
  showDetail(result.item)
  openedWaiting ||= result.item?.status === 2
  loadError.value = result.message
  loading.value = false
  if (result.item) restoreDraft(result.item)
  await nextTick()
  toTop()
}
const reload = async () => {
  if (resting.value || !props.homeworkId) return
  await loadDetail(props.homeworkId)
  await keepFocus()
}

/** Reads the homework again under a review in progress. A grade is kept only while the scheme it was given on stands. */
const refreshKeepingDraft = async (): Promise<boolean> => {
  if (!props.homeworkId || locked.value) return false
  const before = homework.value
  const draft = { grade: gradeEdited.value ? gradeValue.value : undefined, comments: commentEdited.value ? reviewComments.value : undefined }
  refreshing.value = true
  const result = await readDetail(props.homeworkId)
  refreshing.value = false
  if (!result) return false
  if (!result.item) {
    if (showReviewAction.value) submitError.value = result.message
    else showToast(result.message, 'warning')
    return false
  }
  showDetail(result.item)
  void keepFocus()
  const sameScheme = before?.gradingType === result.item.gradingType && before?.maxScore === result.item.maxScore
  // A grade given on the old scheme is worth something else now; it must be given again, not replaced by full marks.
  if (draft.grade !== undefined) gradeValue.value = sameScheme ? draft.grade : null
  if (draft.comments !== undefined) reviewComments.value = draft.comments
  const recorded = result.item.detail
  const recordedAnew = before?.status === 2 || (recorded?.gradeValue ?? recorded?.score) !== (before?.detail?.gradeValue ?? before?.detail?.score)
    || (recorded?.reviewComments ?? '') !== (before?.detail?.reviewComments ?? '')
  if (before && result.item.status === 3 && recordedAnew) {
    const mine = !!lastSent && (recorded?.gradeValue ?? recorded?.score ?? undefined) === lastSent.grade && (recorded?.reviewComments ?? '').trim() === lastSent.comments
    // Their comment is quoted when the draft has taken its place in the field.
    const comment = draft.comments !== undefined && draft.comments.trim() !== recorded?.reviewComments?.trim() ? recorded?.reviewComments?.trim() ?? '' : ''
    const theirs = [reviewResultText.value.replace('：', ' '), comment && `评语“${comment.length > 60 ? `${comment.slice(0, 60)}…` : comment}”`].filter(Boolean)
    recordedNote.value = mine ? '刚才的批阅其实已经提交成功，不用再提交。'
      : `这份作业${before.status === 3 ? '刚被重新批阅' : '已经有批阅结果'}${theirs.length ? `（${theirs.join('，')}）` : ''}，再提交会覆盖它。`
    // Full marks nobody chose must not turn silently into somebody else's grade.
    if (!mine && before.status === 2 && draft.grade === undefined && result.item.gradingType !== 'CommentOnly') gradeValue.value = null
  }
  return true
}

const leave = () => {
  if (markedHere && homework.value?.status === 2 && !finished.value) {
    const lost = lostPages()
    if (lost) showToast(`${lost}的批注可能没存全，这份作业还没完成批阅`, 'warning')
    else if (imagePaths.value.some(isAnnotated)) showToast('批注已保存，这份作业还没完成批阅', 'info')
    emit('reviewed')
  } else if (changedElsewhere) emit('reviewed')
  emit('close')
}
const requestClose = () => {
  if (resting.value) return
  if (hasDraft.value) confirmingClose.value = true
  else leave()
}
const discardAndClose = () => {
  confirmingClose.value = false
  leave()
}
useBackClose(toRef(props, 'visible'), () => { if (!submitting.value && !assignmentActive.value) requestClose() })
useBackClose(confirmingClose, () => { confirmingClose.value = false })
useBackClose(showAttachment, () => attachmentsRef.value?.closePreview())
useBackClose(showImagePreview, () => {
  const notes = document.querySelector<HTMLDialogElement>('.image-preview-overlay dialog[open]')
  if (notes) notes.close()
  else showImagePreview.value = false
})
const goNext = () => { if (!resting.value && !props.nextLoading) emit('next') }
const closeWarning = computed(() => {
  const parts = [gradeEdited.value ? (gradingType.value === 'Percentage' ? '正确率' : '得分') : '', commentEdited.value ? '评语' : ''].filter(Boolean)
  return `改过的${parts.join('和')}还没提交，关闭后不会保留。${!imagePaths.value.length || !canManage.value ? '' : lostPages() ? `${lostPages()}的批注可能没存全。` : '图片上的批注已自动保存，不受影响。'}`
})

const handleAssignmentSaved = async () => {
  await refreshKeepingDraft()
  // Another way of grading puts reviewed work back among the waiting.
  if (homework.value) emit('reviewed', homework.value.id, homework.value.status === 2)
  else emit('reviewed')
}
const handleAssignmentDeleted = () => { emit('reviewed'); emit('close') }

/** Marks left behind before the server confirmed them, by homework and picture; cleared once they turn out stored or the picture is opened again. */
const abandoned = ref(new Map<string, string>())
/** What was sent without an answer: the server may hold it under a token this page never saw. */
const unanswered = new Map<string, string[]>()
/** Saves on their way, by homework and picture. */
const saving = new Map<string, Promise<void>>()
const pageKey = (path: string, id = props.homeworkId) => `${id}|${path}`
/** “第 1、3 张”, or nothing when every mark is known to be stored. */
const lostPages = () => {
  const pages = imagePaths.value.flatMap((path, index) => abandoned.value.has(pageKey(path)) ? [index + 1] : [])
  return pages.length ? `第 ${pages.join('、')} 张` : ''
}
const abandonAnnotation = (documentJson: string) => {
  markedHere = true
  abandoned.value.set(pageKey(annotationSourcePath.value!), documentJson)
  staleAnnotationPaths.add(annotationSourcePath.value!)
}

async function loadAnnotationPage() {
  const path = annotationSourcePath.value!
  // A save of this picture that was left behind settles first: its marks belong on the page, and its answer brings the next token.
  await saving.get(pageKey(path))
  const detail = homework.value?.detail
  if (detail && staleAnnotationPaths.has(path)) {
    // Refresh only the conflicting image. Reloading the drawer would reset the teacher's grade and comments.
    const result = await fetchHomeworkDetail(props.homeworkId!)
    if (!result.success || !result.data?.detail?.imagePaths?.includes(path) || detail !== homework.value?.detail) {
      throw new Error(result.message || '无法刷新批注')
    }
    const latest = result.data.detail.annotations?.find(item => item.sourceImagePath === path)
    if (latest) applyAnnotation(latest)
    else detail.annotations = detail.annotations?.filter(item => item.sourceImagePath !== path)
    staleAnnotationPaths.delete(path)
  }
  abandoned.value.delete(pageKey(path))
  unanswered.delete(pageKey(path))
  const annotation = annotationFor(path)
  // A full picture over a weak connection is given longer than other answers.
  const image = await withTimeout(async signal => {
    const response = await apiFetch(`/api/homework/${props.homeworkId}/annotation-source?sourceImagePath=${encodeURIComponent(path)}`, { signal })
    if (!response.ok) throw new Error('Image unavailable')
    return response.blob()
  }, undefined, 60_000)
  return { image, documentJson: annotation?.documentJson, editToken: annotation?.editToken }
}

async function saveAnnotationPage(documentJson: string, baseEditToken?: string) {
  const path = annotationSourcePath.value!, id = props.homeworkId!, key = pageKey(path)
  const page = imagePaths.value.indexOf(path) + 1, title = homework.value?.title
  const request = sendAnnotation(id, path, documentJson, baseEditToken).catch(() => null)
  const answered = request.then(() => { if (saving.get(key) === answered) saving.delete(key) })
  saving.set(key, answered)
  const result = await request
  const left = abandoned.value.get(key)
  if (left !== undefined) {
    if (result?.success && sameAnnotationDocument(left, documentJson)) abandoned.value.delete(key)
    else showToast(`${id === props.homeworkId && props.visible ? '' : `“${title || '未命名作业'}”`}第 ${page} 张有批注没存上，请打开补上`, 'warning', 6000)
  }
  if (id !== props.homeworkId || !homework.value) throw new Error('作业已切换')
  if (!result) {
    const lost = Object.assign(new Error('没连上服务器，批注可能没存上'), { name: 'AnnotationUnanswered' })
    staleAnnotationPaths.add(path)
    throw lost
  }
  if (!result.success || !result.data) {
    const error = new Error(result.message)
    if (result.errorCode === 'HOMEWORK_ANNOTATION_CONFLICT') {
      staleAnnotationPaths.add(path)
      error.name = 'AnnotationConflict'
    }
    throw error
  }
  handleAnnotationSaved(result.data)
  return result.data.editToken
}

/** An answer that got lost leaves the page with an old token. When the server holds exactly what this page sent, that is no one else's change. */
async function sendAnnotation(id: string, path: string, documentJson: string, baseEditToken?: string) {
  const key = pageKey(path, id)
  const send = async (token?: string) => {
    try {
      return await saveHomeworkAnnotation(id, path, documentJson, token)
    } catch (error) {
      unanswered.set(key, [...unanswered.get(key) ?? [], documentJson])
      throw error
    }
  }
  let result = await send(baseEditToken)
  const sent = unanswered.get(key)
  if (result.errorCode === 'HOMEWORK_ANNOTATION_CONFLICT' && sent) {
    const latest = (await fetchHomeworkDetail(id)).data?.detail?.annotations?.find(item => item.sourceImagePath === path)
    if (latest && sent.some(document => sameAnnotationDocument(document, latest.documentJson))) result = await send(latest.editToken)
  }
  if (result.success) unanswered.delete(key)
  return result
}

const handleAnnotationSaved = (saved: HomeworkAnnotation) => {
  markedHere = true
  staleAnnotationPaths.delete(saved.sourceImagePath)
  applyAnnotation(saved)
}
const applyAnnotation = (saved: HomeworkAnnotation) => {
  const detail = homework.value?.detail
  if (!detail) return
  const annotations = detail.annotations ?? (detail.annotations = [])
  const current = annotations.find(item => item.sourceImagePath === saved.sourceImagePath)
  if (current) {
    Object.assign(current, saved)
    return
  }
  annotations.push(saved)
}

watch(() => [props.visible, props.homeworkId] as const, async ([visible, id]) => {
  if (!visible || !id) {
    showAnnotationEditor.value = false
    showImagePreview.value = false
    annotationSourcePath.value = null
    currentImageIndex.value = 0
    confirmingClose.value = false
    markedHere = false
    changedElsewhere = false
    lastSent = null
    // A read still on its way belongs to the homework that was just closed.
    detailTicket++
    return
  }
  // Moving on to the next submission removes the button that was pressed; carry on from the new title.
  const movingOn = !!finished.value
  openedWaiting = false
  markedHere = false
  changedElsewhere = false
  lastSent = null
  await loadDetail(id)
  if (movingOn) rest(1000)
  if (movingOn) headingRef.value?.focus?.({ preventScroll: true })
}, { immediate: true })

const submitReview = async () => {
  if (!props.homeworkId || locked.value || resting.value || !isReviewValid.value) return
  submitting.value = true
  submitError.value = ''
  submitConflict.value = false
  recordedNote.value = ''
  const again = homework.value?.status === 3
  const grade = gradingType.value === 'CommentOnly' ? undefined : gradeValue.value ?? undefined
  const comments = reviewComments.value.trim()
  const id = props.homeworkId
  lastSent = { grade, comments }
  // A request that never got an answer must not leave the drawer locked with the review in it.
  const result = await reviewHomework(id, grade, comments || undefined, homework.value?.assignmentVersion)
    .catch(() => null)
  submitting.value = false
  if (!result?.success) {
    const gone = result?.errorCode === 'HOMEWORK_NOT_FOUND'
    submitConflict.value = result?.errorCode === 'HOMEWORK_CONFLICT'
    // Without an answer the review may be recorded all the same, so the list is read again.
    if (!result || gone || submitConflict.value) changedElsewhere = true
    submitError.value = !result ? '没连上服务器，批阅可能没有提交。你填的内容还在，请再试一次。'
      : gone ? '这份作业已被删除，批阅没有提交。'
      : submitConflict.value ? '这份作业刚刚有变动，批阅没有提交。读取最新内容后再提交，你填的评语会保留。'
      : `${(result.message || '批阅失败，请重试').replace(/[。，]$/, '')}。你填的内容还在。`
    return
  }
  emit('reviewed', id)
  // Correcting an older review is a visit of its own, not a step in working through the waiting ones.
  if (!props.next || (again && !openedWaiting)) {
    showToast(again ? '批阅已更新' : '批阅完成', 'success')
    emit('close')
    return
  }
  rest(700)
  finished.value = {
    title: again ? '批阅已更新' : '批阅完成',
    gradeLabel: gradingType.value === 'Percentage' ? '正确率' : '得分',
    grade: grade === undefined ? '' : String(grade),
    gradeUnit: gradingType.value === 'Percentage' ? '%' : `/ ${maxScore.value} 分`,
    comments,
  }
  await nextTick()
  toTop()
  nextRef.value?.focus?.({ preventScroll: true })
}
</script>

<style>
/* BaseDrawer teleports to <body>, so scoped :deep() rules never reach its container. */
.drawer-overlay > .drawer-container.homework-detail-drawer { max-height: 92vh; }
.drawer-overlay > .drawer-container.homework-detail-drawer .drawer-body { padding-top: 18px; }
/* A failed submit takes its own line above the grade and the button. */
.drawer-overlay > .drawer-container.homework-detail-drawer > .drawer-footer { flex-wrap: wrap; }
/* Enlarged to 400% (or on a very low screen) fixed bars would push the button out of reach: the whole panel scrolls. */
@media (max-height: 340px) {
  .drawer-overlay > .drawer-container.homework-detail-drawer { display: block; overflow-y: auto; }
  .drawer-overlay > .drawer-container.homework-detail-drawer > .drawer-body { overflow: visible; }
  .drawer-overlay > .drawer-container.homework-detail-drawer > .drawer-handle { display: none; }
}
@media (min-width: 768px) {
  .drawer-overlay > .drawer-container.homework-detail-drawer { width: min(760px, calc(100vw - 48px)); }
  .drawer-overlay > .drawer-container.homework-detail-drawer > .drawer-header { padding-block: 16px; }
}
@media (max-width: 767px) {
  /* A five-digit grade on a narrow phone sends the button to its own line instead of cutting its label. */
  .teacher-task-drawer.homework-detail-drawer > .drawer-footer .task-button--primary { min-width: max-content; }
  .teacher-task-drawer.homework-detail-drawer > .drawer-header { align-items: flex-start; }
  /* The 44px targets line up with the first line of the title. */
  .teacher-task-drawer.homework-detail-drawer > .drawer-header .task-dialog-tools { margin-top: -9px; }
}
</style>

<style scoped>
.task-heading .dialog-title:focus { outline: none; }
.heading-toggle { display: none; }
@media (max-width: 767px) {
  .task-heading .dialog-title:not(.is-whole) { display: -webkit-box; overflow: hidden; -webkit-box-orient: vertical; -webkit-line-clamp: 2; }
  .heading-toggle { position: relative; display: block; padding: 2px 0; border: 0; background: transparent; color: var(--color-brand); font: inherit; font-size: 12px; font-weight: 600; cursor: pointer; }
  .heading-toggle::after { content: ""; position: absolute; inset: -6px -10px -8px; }
  .heading-toggle:focus-visible { outline: 2px solid var(--color-brand); outline-offset: 1px; border-radius: 4px; }
}
.content { display: flex; flex-direction: column; gap: 16px; }
.content h3 { padding: 0; }
.text, .state { color: var(--color-text-secondary); white-space: pre-wrap; }
.text { overflow-wrap: anywhere; margin: 6px 0 0; font-size: 13px; line-height: 1.65; }
.state { font-size: 13px; line-height: 1.65; }
.section-head { display: flex; flex-wrap: wrap; align-items: center; gap: 2px 14px; margin-bottom: 9px; }
/* The heading's hairline runs up to whatever closes the row. */
.section-head h3 { flex: 1; }
.section-hint { font-size: 11.5px; color: var(--color-text-muted); }
.review-result { display: flex; flex-direction: column; gap: 6px; }
.review-result strong { color: var(--color-accent-green); font-size: 15px; }
.review-result p { margin: 0; color: var(--color-text-primary); font-size: 13.5px; line-height: 1.65; white-space: pre-wrap; overflow-wrap: anywhere; }
.submission-meta { display: inline-flex; align-items: baseline; gap: 8px; }
.submission-time { font-size: 11px; line-height: 1.6; color: var(--color-text-tertiary); font-variant-numeric: tabular-nums; }
.submission-timing { font-size: 11px; font-weight: 600; line-height: 1.6; white-space: nowrap; }
.submission-timing.is-on-time { color: var(--color-accent-green); }
.submission-timing.is-late { padding: 0 7px; border-radius: var(--radius-full); background: var(--color-accent-red-bg); color: var(--color-accent-red); }
.thumb-grid { display: grid; grid-template-columns: repeat(auto-fill, minmax(148px, 1fr)); gap: 10px; }
.thumb { position: relative; border: 1px solid var(--color-border); border-radius: var(--radius-sm); overflow: hidden; background: var(--color-surface); transition: border-color .2s var(--ease-out-quart), box-shadow .2s var(--ease-out-quart), transform .2s var(--ease-out-quart); }
@media (hover: hover) {
  .thumb:hover { border-color: var(--color-border-hover); box-shadow: var(--shadow-rest); transform: translateY(-1px); }
}
.thumb:focus-within { outline: 2px solid var(--color-brand); outline-offset: 2px; }
.thumb.is-annotated { border-color: color-mix(in srgb, var(--color-accent-red) 34%, var(--color-border)); }
.thumb :deep(.homework-thumbnail) { --thumbnail-ratio: 3 / 4; border-radius: 0; }
.thumb-index { min-width: 16px; padding: 1px 5px; border-radius: 4px; background: rgba(24, 33, 29, 0.7); color: #fffdf8; font-variant-numeric: tabular-nums; font-size: 10px; text-align: center; pointer-events: none; }
.thumb-action { display: inline-flex; align-items: center; gap: 3px; padding: 2px 7px 2px 5px; border-radius: var(--radius-full); background: color-mix(in srgb, var(--color-surface-elevated) 92%, transparent); box-shadow: 0 1px 3px rgba(24, 33, 29, 0.16); color: var(--color-brand); font-size: 11px; font-weight: 600; line-height: 1.5; pointer-events: none; }
.thumb-action svg { width: 12px; height: 12px; fill: none; stroke: currentColor; stroke-width: 2; stroke-linecap: round; stroke-linejoin: round; }
.thumb.is-annotated .thumb-action { background: var(--color-accent-red); color: var(--color-on-accent); }
.student-message { position: relative; margin: 14px 0 0; padding: 9px 14px 10px; border: 1px solid var(--color-accent-blue-border); border-radius: 3px var(--radius-md) var(--radius-md) var(--radius-md); background: var(--color-accent-blue-bg); }
.student-message-label { display: flex; align-items: center; gap: 5px; margin-bottom: 3px; color: var(--color-accent-blue); font-size: 11px; font-weight: 600; letter-spacing: .06em; }
.student-message-label svg { width: 12px; height: 12px; fill: none; stroke: currentColor; stroke-width: 2; stroke-linejoin: round; }
.student-note { margin: 0; font-size: 13.5px; line-height: 1.65; color: var(--color-text-primary); white-space: pre-wrap; overflow-wrap: anywhere; }
.review-form { display: flex; flex-direction: column; gap: 8px; }
.comment-field { position: relative; display: block; }
.comment-field textarea { display: block; width: 100%; box-sizing: border-box; min-height: 92px; padding: 11px 12px; border: 1px solid var(--field-line); border-radius: var(--radius-md); background: var(--field-bg); color: var(--color-text-primary); font: inherit; font-size: 13.5px; line-height: 1.65; resize: vertical; transition: border-color .2s var(--ease-out-quart), box-shadow .2s var(--ease-out-quart); }
.comment-field textarea:focus { outline: none; border-color: var(--color-brand); box-shadow: var(--field-ring); }
.comment-count { color: var(--color-text-muted); font-variant-numeric: tabular-nums; font-size: 11px; }
.comment-count.is-near { color: var(--color-accent-red); }
.review-note { margin: 8px 0 0; color: var(--color-text-tertiary); font-size: 11.5px; line-height: 1.6; }

/* Footer grade dock: the score being handed in stays beside the submit button while the pages scroll. */
.grade-dock { display: flex; align-items: center; gap: 12px; margin-right: auto; min-width: 0; }
/* Wide enough for every hint, so the stepper stays put when a grade is rejected. */
.grade-dock-copy { display: flex; flex-direction: column; gap: 1px; min-width: 74px; }
.grade-dock-copy b { font-size: 13px; font-weight: 600; color: var(--color-text-primary); white-space: nowrap; }
.grade-dock-copy small { font-size: 11px; color: var(--color-text-muted); white-space: nowrap; }
.grade-dock.is-invalid .grade-dock-copy small { color: var(--color-accent-red); }
.grade-stepper { display: inline-flex; align-items: stretch; height: 44px; border: 1px solid var(--field-line); border-radius: var(--radius-md); background: var(--color-surface); overflow: hidden; transition: border-color .2s var(--ease-out-quart), box-shadow .2s var(--ease-out-quart); }
.grade-stepper:focus-within { border-color: var(--color-brand); box-shadow: 0 0 0 3px color-mix(in srgb, var(--color-brand) 14%, transparent); }
.grade-dock.is-invalid .grade-stepper { border-color: var(--color-accent-red); box-shadow: 0 0 0 3px var(--color-accent-red-bg); }
.grade-step { display: grid; place-items: center; width: 36px; padding: 0; border: 0; background: transparent; color: var(--color-text-secondary); cursor: pointer; transition: background .2s var(--ease-out-quart), color .2s var(--ease-out-quart); }
.grade-step svg { width: 16px; height: 16px; fill: none; stroke: currentColor; stroke-width: 2; stroke-linecap: round; }
/* A finger leaves no pointer behind, so hovering must not look like a pressed button after a tap. */
@media (hover: hover) {
  .grade-step:hover:not([aria-disabled="true"]) { background: var(--color-surface-subtle); color: var(--color-text-primary); }
}
.grade-step:active:not([aria-disabled="true"]) { background: var(--color-surface-subtle); color: var(--color-text-primary); }
.grade-step:focus-visible { outline: 2px solid var(--color-brand); outline-offset: -2px; }
.grade-step[aria-disabled="true"] { color: var(--color-text-muted); opacity: .45; cursor: not-allowed; }
.grade-input { box-sizing: border-box; width: max(64px, calc(var(--digits, 3) * 14.6px + 16px)); padding: 0 4px; border: 0; border-inline: 1px solid var(--color-border-subtle); background: var(--color-surface-elevated); color: var(--color-text-primary); font-family: var(--font-display); font-size: var(--grade-size, 22px); font-weight: 600; font-variant-numeric: tabular-nums; text-align: center; appearance: textfield; -moz-appearance: textfield; }
.grade-input::-webkit-inner-spin-button, .grade-input::-webkit-outer-spin-button { -webkit-appearance: none; margin: 0; }
.grade-input:focus { outline: none; }
.grade-dock.is-invalid .grade-input { color: var(--color-accent-red); }
.grade-unit { color: var(--color-text-tertiary); font-family: var(--font-display); font-size: 15px; white-space: nowrap; }

.recorded-note { flex: 1 1 100%; margin: 0; font-size: 13px; }
/* A failed submit is told where the button is and stays until the next try. */
.submit-error { flex: 1 1 100%; }
@media (max-width: 479px) {
  .submit-error { grid-auto-flow: row; row-gap: 6px; }
  .submit-error > button { grid-column: 2; justify-self: start; }
}
/* The drawer is no taller than its message while there is nothing to review. */
.load-error { margin-block: 4px; }

/* After a review is saved. */
.finished { display: flex; flex-direction: column; align-items: center; gap: 4px; padding: 14px 0 0; text-align: center; }
.finished-seal { display: grid; place-items: center; width: 52px; height: 52px; margin-bottom: 8px; border-radius: 50%; background: var(--color-accent-green-bg); color: var(--color-accent-green); }
.finished-seal svg { width: 26px; height: 26px; fill: none; stroke: currentColor; stroke-width: 2; stroke-linecap: round; stroke-linejoin: round; }
.finished-title { margin: 0; color: var(--color-text-primary); font-family: var(--font-display); font-size: 18px; font-weight: 600; }
.finished-work { max-width: 100%; margin: 0; color: var(--color-text-secondary); font-size: 13px; line-height: 1.6; overflow-wrap: anywhere; }
.finished-grade { display: flex; align-items: baseline; gap: 6px; margin: 10px 0 0; color: var(--color-text-tertiary); font-size: 13px; }
.finished-grade b { color: var(--color-accent-green); font-family: var(--font-display); font-size: 30px; font-weight: 600; line-height: 1.2; font-variant-numeric: tabular-nums; }
.finished-comments { display: -webkit-box; max-width: 46ch; margin: 6px 0 0; overflow: hidden; color: var(--color-text-secondary); font-size: 13px; line-height: 1.65; overflow-wrap: anywhere; -webkit-box-orient: vertical; -webkit-line-clamp: 3; }
.finished-edit { min-height: 44px; margin-top: 6px; padding: 0 12px; border: 0; background: transparent; color: var(--color-brand); font: inherit; font-size: 13px; font-weight: 600; cursor: pointer; }
.finished-edit:focus-visible { outline: 2px solid var(--color-brand); outline-offset: -4px; border-radius: var(--radius-md); }
.next-note { display: flex; flex: 1 1 0; flex-direction: column; gap: 1px; min-width: 0; margin: 0 auto 0 0; }
.next-note b { color: var(--color-text-primary); font-size: 13px; font-weight: 600; }
.next-note span { overflow: hidden; color: var(--color-text-tertiary); font-size: 12px; text-overflow: ellipsis; white-space: nowrap; }


@media (max-width: 600px) {
  .content { gap: 14px; }
  .section-hint { display: none; }
  .thumb-grid { grid-template-columns: repeat(3, minmax(0, 1fr)); gap: 8px; }
  .thumb-action { padding: 2px 5px; font-size: 0; gap: 0; }
  .thumb-action svg { width: 13px; height: 13px; }
  .grade-dock { gap: 8px; }
  .grade-dock:not(.is-invalid) .grade-dock-copy { position: absolute; width: 1px; min-width: 0; height: 1px; overflow: hidden; clip-path: inset(50%); }
  /* No room for the caption beside the stepper, but a rejected value still says why, on a line of its own.
     Hidden from sight only, so the change is announced. */
  .grade-dock.is-invalid { display: contents; }
  .grade-dock.is-invalid .grade-unit { margin-right: auto; }
  .grade-dock.is-invalid .grade-dock-copy { display: flex; flex: 1 1 100%; }
  .grade-dock.is-invalid .grade-dock-copy b { display: none; }
  .grade-dock.is-invalid .grade-dock-copy small { font-size: 12.5px; }
  .grade-step { width: 38px; }
  /* Fields are set at 16px on phones. */
  .grade-input { width: max(52px, calc(var(--digits, 3) * 11px + 8px)); padding: 0 1px; }
  .next-note { flex: 1 1 100%; margin: 0; }
}
</style>
