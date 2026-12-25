<template>
  <BaseDrawer
    :visible="visible"
    max-width="760px"
    drawer-class="teacher-task-drawer homework-detail-drawer"
    :dismissal-locked="submitting || assignmentActive"
    @close="emit('close')"
  >
    <template #header>
      <div class="task-heading">
        <h2 class="dialog-title">{{ homework && !loading ? homework.title || '作业' : '作业详情' }}</h2>
        <div v-if="homework && !loading" class="task-heading-meta">
          <HomeworkContextTags :homework="homework" :student-name="studentName" :subject-name="subjectName" />
          <p v-if="deadlineText" class="task-heading-note">{{ deadlineText }}</p>
        </div>
      </div>
      <div class="task-dialog-tools">
        <HomeworkAssignmentActions v-if="homework && !loading" :homework="homework" :student-name="studentName" :subject-name="subjectName" :disabled="submitting" @active-change="assignmentActive = $event" @saved="handleAssignmentSaved" @deleted="handleAssignmentDeleted" />
        <CloseButton variant="quiet" aria-label="关闭作业详情" :disabled="submitting || assignmentActive" @click="emit('close')" />
      </div>
    </template>
    <SkeletonCard v-if="loading" variant="detail" :count="3" />
    <div v-else-if="homework" class="content">
      <section v-if="homework.assignmentInstructions || homework.detail?.assignmentInstructions" class="assignment-section">
        <h3>作业要求</h3>
        <p class="text">{{ homework.assignmentInstructions || homework.detail?.assignmentInstructions }}</p>
      </section>

      <HomeworkAttachments :fetcher="apiFetch" :student-id="homework.studentId" :attachments="homework.attachments" />

      <section v-if="imagePaths.length || submissionComments || submittedText" class="submission">
        <div class="section-head">
          <h3>学生提交</h3>
          <span v-if="imagePaths.length" class="section-count">{{ imagePaths.length }} 张</span>
          <span v-if="submittedText" class="submission-meta">
            <time class="submission-time" :datetime="homework.detail?.submittedAt" :title="exactLabel(homework.detail?.submittedAt)" :aria-label="`提交时间：${submittedText}`">{{ submittedText }}</time>
            <span v-if="submissionTiming" class="submission-timing" :class="`is-${submissionTiming.tone}`">{{ submissionTiming.text }}</span>
          </span>
        </div>
        <div v-if="imagePaths.length" class="thumb-grid">
          <div v-for="(path, index) in imagePaths" :key="path" class="thumb" :class="{ 'is-annotated': !!annotationFor(path) }">
            <HomeworkAnnotationThumbnail
              :image-url="buildImageUrl(path, 'medium')"
              :document-json="annotationFor(path)?.documentJson"
              :alt="canManage ? `在线批改第 ${index + 1} 张` : `查看第 ${index + 1} 张`"
              @click="openImage(index)"
            >
              <span class="thumb-index">{{ index + 1 }}</span>
              <span class="thumb-action" aria-hidden="true">
                <svg v-if="!canManage" viewBox="0 0 24 24"><circle cx="11" cy="11" r="6.5"/><path d="m20 20-4.2-4.2M11 8.5v5M8.5 11h5"/></svg>
                <svg v-else-if="annotationFor(path)" viewBox="0 0 24 24"><path d="m5 12.5 4.5 4.5L19 7.5"/></svg>
                <svg v-else viewBox="0 0 24 24"><path d="M4 20h4L19 9a2.8 2.8 0 0 0-4-4L4 16v4Z"/><path d="m13.5 6.5 4 4"/></svg>
                {{ !canManage ? '查看' : annotationFor(path) ? '已批注' : '批改' }}
              </span>
            </HomeworkAnnotationThumbnail>
          </div>
        </div>
        <blockquote v-if="submissionComments" class="student-message">
          <span class="student-message-label"><svg viewBox="0 0 24 24" aria-hidden="true"><path d="M21 12a8 8 0 0 1-11.6 7.1L4 20l1-4.6A8 8 0 1 1 21 12Z"/></svg>学生留言</span>
          <p class="student-note">{{ submissionComments }}</p>
        </blockquote>
      </section>

      <section v-if="homework.status === 2 || (homework.status === 3 && (canReview || reviewResultText || homework.detail?.reviewComments))" class="review-section">
        <template v-if="(homework.status === 2 || homework.status === 3) && canReview">
          <div class="section-head">
            <h3>评语</h3>
            <span class="section-optional">选填</span>
            <span v-if="homework.status === 3" class="section-hint">修改后覆盖当前结果</span>
          </div>
          <div class="review-form">
            <label class="comment-field">
              <textarea v-model="reviewComments" rows="3" maxlength="1000" aria-label="评语（选填，最多 1000 字）" placeholder="写点鼓励或改进建议。" />
              <span class="comment-count" :class="{ 'is-near': reviewComments.length > 900 }">{{ reviewComments.length }} / 1000</span>
            </label>
            <p v-if="imagePaths.length" class="review-note">点缩略图在线批改，批注自动保存。</p>
          </div>
        </template>
        <p v-else-if="homework.status === 2" class="state">当前教师无权批阅该学生的作业。</p>
        <div v-else-if="homework.status === 3 && (reviewResultText || homework.detail?.reviewComments)" class="review-result">
          <span class="info-label">批阅结果</span>
          <strong v-if="reviewResultText">{{ reviewResultText }}</strong>
          <p v-if="homework.detail?.reviewComments">{{ homework.detail.reviewComments }}</p>
        </div>
      </section>
    </div>

    <template v-if="homework && !loading && (showReviewAction || nudgeRequest)" #footer>
      <NudgeButton v-if="nudgeRequest" variant="task" :request="nudgeRequest" />
      <div v-if="showReviewAction && gradingType !== 'CommentOnly'" class="grade-dock" :class="{ 'is-invalid': !isReviewValid }">
        <span class="grade-dock-copy">
          <b>{{ gradingType === 'Percentage' ? '正确率' : '得分' }}</b>
          <small role="status">{{ gradeHint }}</small>
        </span>
        <span class="grade-stepper">
          <button type="button" class="grade-step" :aria-label="`减 ${gradeStep}${gradeUnitWord}`" :disabled="submitting || !canStep(-1)" @click="stepGrade(-1)">
            <svg viewBox="0 0 24 24" aria-hidden="true"><path d="M6 12h12"/></svg>
          </button>
          <input
            v-model.number="gradeValue"
            class="grade-input"
            type="number"
            inputmode="decimal"
            min="0"
            :max="gradeMaximum"
            step="0.01"
            :aria-label="gradingType === 'Percentage' ? '正确率（%）' : `得分（满分 ${maxScore} 分）`"
            :aria-invalid="!isReviewValid"
            :disabled="submitting"
          />
          <button type="button" class="grade-step" :aria-label="`加 ${gradeStep}${gradeUnitWord}`" :disabled="submitting || !canStep(1)" @click="stepGrade(1)">
            <svg viewBox="0 0 24 24" aria-hidden="true"><path d="M6 12h12M12 6v12"/></svg>
          </button>
        </span>
        <span class="grade-unit">{{ gradingType === 'Percentage' ? '%' : `/ ${maxScore}` }}</span>
      </div>
      <button v-if="showReviewAction" type="button" class="task-button task-button--primary" :aria-busy="submitting" :disabled="submitting || !isReviewValid" @click="submitReview">
        <span v-if="submitting" class="task-button-spinner" aria-hidden="true"></span>
        <svg v-else viewBox="0 0 24 24" aria-hidden="true"><path d="m5 12 4 4L19 6"/></svg>
        {{ submitting ? '提交中…' : homework.status === 3 ? '更新批阅' : '完成批阅' }}
      </button>
    </template>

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
      :image-index="annotationImageIndex"
      :image-count="homework?.detail?.imagePaths?.length ?? 0"
      @close="showAnnotationEditor = false"
      @navigate="navigateAnnotation"
    />
  </BaseDrawer>
</template>

<script setup lang="ts">
import HomeworkAssignmentActions from './HomeworkAssignmentActions.vue'
import HomeworkContextTags from './HomeworkContextTags.vue'
import { useAuth } from '@/composables/useAuth'
const { apiFetch } = useAuth()
import HomeworkAttachments from '@shared/components/data/HomeworkAttachments.vue'
import { computed, ref, watch } from 'vue'
import {
  useHomework,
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
import SkeletonCard from '@shared/components/common/SkeletonCard.vue'
import ImageAnnotationEditor from './ImageAnnotationEditor.vue'
import NudgeButton from './NudgeButton.vue'
import { studentLink, type NudgeRequest } from '@/composables/useNudge'
import { homeworkNudge, nudgeKey } from '@/utils/nudge'
import { exactLabel, momentLabel } from '@shared/utils/dateTime'
import HomeworkAnnotationThumbnail from '@shared/components/data/HomeworkAnnotationThumbnail.vue'

const assignmentActive = ref(false)

const props = defineProps<{ visible: boolean; homeworkId: string | null; studentId?: string | null; studentName?: string | null }>()
const emit = defineEmits<{ close: []; reviewed: [] }>()
const { fetchHomeworkDetail, reviewHomework, saveHomeworkAnnotation } = useHomework()
const { showToast } = useToast()
const { getSubjectName } = useEnumOptions()
const homework = ref<HomeworkListItem | null>(null)
const loading = ref(false)
const submitting = ref(false)
const gradeValue = ref<number | null>(null)
const reviewComments = ref('')
const showAnnotationEditor = ref(false)
const annotationSourcePath = ref<string | null>(null)
const currentImageIndex = ref(0)
const showImagePreview = ref(false)

const buildImageUrl = (path: string, size: 'medium' | 'full'): string =>
  resolveImageUrl(`/api/image?path=${encodeURIComponent(path)}&size=${size}`) ?? ''

const annotationFor = (sourcePath: string) => homework.value?.detail?.annotations?.find(item => item.sourceImagePath === sourcePath) ?? null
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
  const value = currentGrade() ?? gradeMaximum.value
  const next = Math.round((value + direction * gradeStep.value) * 100) / 100
  gradeValue.value = Math.min(gradeMaximum.value, Math.max(0, next))
}
const gradeHint = computed(() => {
  if (!isReviewValid.value) return `填 0–${gradeMaximum.value}${gradingType.value === 'Percentage' ? '%' : ''}，最多两位小数`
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
  selectImage(index)
  if (canManage.value) openCurrentAnnotation()
  else showImagePreview.value = true
}
const currentImagePath = computed(() => imagePaths.value[currentImageIndex.value] ?? null)
const selectImage = (index: number) => {
  if (index >= 0 && index < imagePaths.value.length) currentImageIndex.value = index
}
const openAnnotation = (sourcePath: string) => {
  const index = imagePaths.value.indexOf(sourcePath)
  if (index >= 0) currentImageIndex.value = index
  annotationSourcePath.value = sourcePath
  showAnnotationEditor.value = true

}
const openCurrentAnnotation = () => {
  if (canManage.value && currentImagePath.value) openAnnotation(currentImagePath.value)
}
const annotationImageIndex = computed(() => {
  return annotationSourcePath.value ? Math.max(0, imagePaths.value.indexOf(annotationSourcePath.value)) : 0
})
const navigateAnnotation = (index: number) => {
  const path = imagePaths.value[index]
  if (path) {
    currentImageIndex.value = index
    annotationSourcePath.value = path
  }
}

const staleAnnotationPaths = new Set<string>()
const loadDetail = async (id: string) => {
  staleAnnotationPaths.clear()
  loading.value = true
  const result = await fetchHomeworkDetail(id)
  homework.value = result.success ? result.data ?? null : null
  if (!result.success) showToast(result.message || '获取作业详情失败', 'warning')
  if (gradingType.value === 'CommentOnly') {
    gradeValue.value = null
  } else {
    gradeValue.value = homework.value?.detail?.gradeValue
      ?? homework.value?.detail?.score
      ?? (gradingType.value === 'Percentage' ? 100 : maxScore.value)
  }
  reviewComments.value = homework.value?.detail?.reviewComments ?? ''
  currentImageIndex.value = 0
  annotationSourcePath.value = null
  loading.value = false
}

const handleAssignmentSaved = async () => {
  if (props.homeworkId) await loadDetail(props.homeworkId)
  emit('reviewed')
}
const handleAssignmentDeleted = () => { emit('reviewed'); emit('close') }

async function loadAnnotationPage() {
  const path = annotationSourcePath.value!
  const detail = homework.value?.detail
  if (detail && staleAnnotationPaths.has(path)) {
    // Refresh only the conflicting image. Reloading the drawer would reset the teacher's grade and comments.
    const result = await fetchHomeworkDetail(props.homeworkId!)
    if (!result.success || !result.data?.detail?.imagePaths?.includes(path) || detail !== homework.value?.detail) {
      throw new Error(result.message || '无法刷新批注')
    }
    const latest = result.data.detail.annotations?.find(item => item.sourceImagePath === path)
    if (latest) handleAnnotationSaved(latest)
    else detail.annotations = detail.annotations?.filter(item => item.sourceImagePath !== path)
    staleAnnotationPaths.delete(path)
  }
  const annotation = annotationFor(path)
  const response = await apiFetch(`/api/homework/${props.homeworkId}/annotation-source?sourceImagePath=${encodeURIComponent(path)}`)
  if (!response.ok) throw new Error('Image unavailable')
  return { image: await response.blob(), documentJson: annotation?.documentJson, editToken: annotation?.editToken }
}

async function saveAnnotationPage(documentJson: string, baseEditToken?: string) {
  const path = annotationSourcePath.value!
  const detail = homework.value?.detail
  const result = await saveHomeworkAnnotation(props.homeworkId!, path, documentJson, baseEditToken)
  if (detail !== homework.value?.detail) throw new Error('作业已切换')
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

const handleAnnotationSaved = (saved: HomeworkAnnotation) => {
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
    return
  }
  await loadDetail(id)
}, { immediate: true })

const submitReview = async () => {
  if (!props.homeworkId || submitting.value) return
  submitting.value = true
  const result = await reviewHomework(
    props.homeworkId,
    gradingType.value === 'CommentOnly' ? undefined : gradeValue.value ?? undefined,
    reviewComments.value.trim() || undefined,
    homework.value?.assignmentVersion,
  )
  submitting.value = false
  if (!result.success) {
    showToast(result.message || '批阅失败', 'warning')
    return
  }
  showToast('批阅完成', 'success')
  emit('reviewed')
  emit('close')
}
</script>

<style>
/* BaseDrawer teleports to <body>, so scoped :deep() rules never reach its container. */
.drawer-overlay > .drawer-container.homework-detail-drawer { max-height: 92vh; }
.drawer-overlay > .drawer-container.homework-detail-drawer .drawer-body { padding-top: 18px; }
@media (min-width: 768px) {
  .drawer-overlay > .drawer-container.homework-detail-drawer { width: min(760px, calc(100vw - 48px)); }
}
</style>

<style scoped>
.content { display: flex; flex-direction: column; gap: 16px; }
.assignment-section h3 { margin: 0; font-family: var(--font-display); font-size: 16px; font-weight: 600; }
.info-label { color: var(--color-text-muted); font-size: 11.5px; font-weight: 600; letter-spacing: .06em; }
.review-result { padding: 13px 14px; border: 1px solid var(--color-border); border-radius: var(--radius-md); background: var(--color-surface-elevated); }
.text, .state, .review-result { color: var(--color-text-secondary); white-space: pre-wrap; }
.text { overflow-wrap: anywhere; margin: 6px 0 0; font-size: 13px; line-height: 1.65; }
.state { margin: 0; font-size: 13px; }
.section-head { display: flex; flex-wrap: wrap; align-items: baseline; gap: 6px 8px; margin-bottom: 9px; }
.section-head h3 { margin: 0; font-family: var(--font-display); font-size: 16px; font-weight: 600; }
.section-count { font-variant-numeric: tabular-nums; font-size: 11px; color: var(--color-text-muted); }
.section-optional { font-size: 11.5px; color: var(--color-text-muted); }
.section-hint { margin-left: auto; font-size: 11.5px; color: var(--color-text-muted); }
.review-result { display: flex; flex-direction: column; gap: 8px; }
.review-result p { margin: 0; }
.submission-meta { display: inline-flex; align-items: baseline; gap: 8px; margin-left: auto; }
.submission-time { font-size: 11px; line-height: 1.6; color: var(--color-text-tertiary); font-variant-numeric: tabular-nums; }
.submission-timing { font-size: 11px; font-weight: 600; line-height: 1.6; white-space: nowrap; }
.submission-timing.is-on-time { color: var(--color-accent-green); }
.submission-timing.is-late { padding: 0 7px; border-radius: var(--radius-full); background: var(--color-accent-red-bg); color: var(--color-accent-red); }
.thumb-grid { display: grid; grid-template-columns: repeat(auto-fill, minmax(148px, 1fr)); gap: 10px; }
.thumb { position: relative; border: 1px solid var(--color-border); border-radius: var(--radius-sm); overflow: hidden; background: var(--color-surface); transition: border-color .2s var(--ease-out-quart), box-shadow .2s var(--ease-out-quart), transform .2s var(--ease-out-quart); }
.thumb:hover { border-color: var(--color-border-hover); box-shadow: var(--shadow-rest); transform: translateY(-1px); }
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
.comment-field textarea { display: block; width: 100%; box-sizing: border-box; min-height: 92px; padding: 11px 12px 24px; border: 1px solid var(--color-border); border-radius: var(--radius-sm); background: var(--color-surface-elevated); color: var(--color-text-primary); font: inherit; font-size: 13.5px; line-height: 1.65; resize: vertical; transition: border-color .2s var(--ease-out-quart), box-shadow .2s var(--ease-out-quart); }
.comment-field textarea:focus { outline: none; border-color: var(--color-brand); box-shadow: 0 0 0 3px color-mix(in srgb, var(--color-brand) 14%, transparent); }
.comment-count { position: absolute; right: 10px; bottom: 6px; color: var(--color-text-muted); font-variant-numeric: tabular-nums; font-size: 10.5px; pointer-events: none; }
.comment-count.is-near { color: var(--color-accent-red); }
.review-note { margin: 0; color: var(--color-text-tertiary); font-size: 11.5px; line-height: 1.6; }

/* Footer grade dock: the score being handed in stays beside the submit button while the pages scroll. */
.grade-dock { display: flex; align-items: center; gap: 12px; margin-right: auto; min-width: 0; }
.grade-dock-copy { display: flex; flex-direction: column; gap: 1px; min-width: 0; }
.grade-dock-copy b { font-size: 13px; font-weight: 600; color: var(--color-text-primary); white-space: nowrap; }
.grade-dock-copy small { font-size: 11px; color: var(--color-text-muted); white-space: nowrap; }
.grade-dock.is-invalid .grade-dock-copy small { color: var(--color-accent-red); }
.grade-stepper { display: inline-flex; align-items: stretch; height: 44px; border: 1px solid var(--color-border); border-radius: var(--radius-sm); background: var(--color-surface); overflow: hidden; transition: border-color .2s var(--ease-out-quart), box-shadow .2s var(--ease-out-quart); }
.grade-stepper:focus-within { border-color: var(--color-brand); box-shadow: 0 0 0 3px color-mix(in srgb, var(--color-brand) 14%, transparent); }
.grade-dock.is-invalid .grade-stepper { border-color: var(--color-accent-red); box-shadow: 0 0 0 3px var(--color-accent-red-bg); }
.grade-step { display: grid; place-items: center; width: 36px; padding: 0; border: 0; background: transparent; color: var(--color-text-secondary); cursor: pointer; transition: background .2s var(--ease-out-quart), color .2s var(--ease-out-quart); }
.grade-step svg { width: 16px; height: 16px; fill: none; stroke: currentColor; stroke-width: 2; stroke-linecap: round; }
.grade-step:hover:not(:disabled) { background: var(--color-surface-subtle); color: var(--color-text-primary); }
.grade-step:focus-visible { outline: 2px solid var(--color-brand); outline-offset: -2px; }
.grade-step:disabled { color: var(--color-text-muted); opacity: .45; cursor: not-allowed; }
.grade-input { width: 64px; padding: 0 4px; border: 0; border-inline: 1px solid var(--color-border-subtle); background: var(--color-surface-elevated); color: var(--color-text-primary); font-family: var(--font-display); font-size: 22px; font-weight: 600; font-variant-numeric: tabular-nums; text-align: center; appearance: textfield; -moz-appearance: textfield; }
.grade-input::-webkit-inner-spin-button, .grade-input::-webkit-outer-spin-button { -webkit-appearance: none; margin: 0; }
.grade-input:focus { outline: none; }
.grade-dock.is-invalid .grade-input { color: var(--color-accent-red); }
.grade-unit { color: var(--color-text-tertiary); font-family: var(--font-display); font-size: 15px; white-space: nowrap; }


@media (max-width: 600px) {
  .content { gap: 14px; }
  .section-hint { display: none; }
  .thumb-grid { grid-template-columns: repeat(3, minmax(0, 1fr)); gap: 8px; }
  .thumb-action { padding: 2px 5px; font-size: 0; gap: 0; }
  .thumb-action svg { width: 13px; height: 13px; }
  .grade-dock { gap: 8px; }
  .grade-dock-copy { display: none; }
  .grade-step { width: 34px; }
  .grade-input { width: 52px; font-size: 20px; }
}
</style>
