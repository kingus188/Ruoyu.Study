<template>
  <BaseDrawer
    :visible="visible"
    max-width="760px"
    drawer-class="teacher-task-drawer homework-detail-drawer"
    :dismissal-locked="submitting || assignmentActive"
    @close="emit('close')"
  >
    <template #header>
      <h2 class="dialog-title">作业详情</h2>
      <div class="task-dialog-tools">
        <HomeworkAssignmentActions v-if="homework && !loading" :homework="homework" :student-name="studentName" :subject-name="subjectName" :disabled="submitting" @active-change="assignmentActive = $event" @saved="handleAssignmentSaved" @deleted="handleAssignmentDeleted" />
        <CloseButton variant="quiet" aria-label="关闭作业详情" :disabled="submitting || assignmentActive" @click="emit('close')" />
      </div>
    </template>
    <SkeletonCard v-if="loading" variant="detail" :count="3" />
    <div v-else-if="homework" class="content">
      <header class="detail-heading">
        <h2>{{ homework.title || '作业' }}</h2>
        <HomeworkContextTags :homework="homework" :student-name="studentName" :subject-name="subjectName" />
        <p v-if="deadlineText" class="heading-sub">{{ deadlineText }}</p>
      </header>

      <section v-if="homework.assignmentInstructions || homework.detail?.assignmentInstructions" class="assignment-section">
        <h3>作业要求</h3>
        <p class="text">{{ homework.assignmentInstructions || homework.detail?.assignmentInstructions }}</p>
      </section>

      <HomeworkAttachments :fetcher="apiFetch" :student-id="homework.studentId" :attachments="homework.attachments" />

      <section v-if="imagePaths.length || submissionComments || submittedText" class="submission">
        <div class="section-head">
          <h3>学生提交</h3>
          <span v-if="imagePaths.length" class="section-count">{{ imagePaths.length }} 张</span>
          <time v-if="submittedText" class="submission-time" :datetime="homework.detail?.submittedAt" :aria-label="`提交时间：${submittedText}`">{{ submittedText }}</time>
        </div>
        <div v-if="imagePaths.length" class="thumb-grid">
          <div v-for="(path, index) in imagePaths" :key="path" class="thumb">
            <HomeworkAnnotationThumbnail
              :image-url="buildImageUrl(path, 'medium')"
              :document-json="annotationFor(path)?.documentJson"
              :alt="canManage ? `在线批改第 ${index + 1} 张` : `查看第 ${index + 1} 张`"
              @click="openImage(index)"
            />
            <span class="thumb-index">{{ index + 1 }}</span>
          </div>
        </div>
        <p v-if="submissionComments" class="student-note">{{ submissionComments }}</p>
      </section>

      <section v-if="homework.status === 2 || (homework.status === 3 && (canReview || reviewResultText || homework.detail?.reviewComments))" class="review-section">
        <template v-if="(homework.status === 2 || homework.status === 3) && canReview">
          <div class="section-head">
            <h3>批阅</h3>
            <span v-if="homework.status === 3" class="section-hint">修改后覆盖当前结果</span>
          </div>
          <div class="review-form">
            <label v-if="gradingType !== 'CommentOnly'" class="grade-row">
              <span class="grade-copy">
                <b>{{ gradingType === 'Percentage' ? '正确率' : '得分' }}</b>
                <small>{{ gradingType === 'Percentage' ? '0–100%，最多两位小数' : `0–${maxScore} 分，最多两位小数` }}</small>
              </span>
              <span class="value-input">
                <input v-model.number="gradeValue" type="number" min="0" :max="gradingType === 'Percentage' ? 100 : maxScore" step="0.01" />
                {{ gradingType === 'Percentage' ? '%' : `/ ${maxScore} 分` }}
              </span>
            </label>
            <label class="comment-field">
              <span>评语 <small>（可选，最多 1000 字）</small></span>
              <textarea v-model="reviewComments" rows="3" maxlength="1000" placeholder="写点鼓励或改进建议。" />
            </label>
            <p v-if="imagePaths.length" class="review-note">图片批注自动保存。</p>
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
      :initial-index="currentImageIndex"
    />

    <HomeworkAnnotationEditor
      v-if="annotationSourcePath && canManage"
      :visible="showAnnotationEditor"
      :homework-id="homeworkId ?? ''"
      :source-image-path="annotationSourcePath"
      :thumbnail-url="buildImageUrl(annotationSourcePath, 'medium')"
      :annotation="annotationFor(annotationSourcePath)"
      :image-index="annotationImageIndex"
      :image-count="homework?.detail?.imagePaths?.length ?? 0"
      @close="showAnnotationEditor = false"
      @navigate="navigateAnnotation"
      @saved="handleAnnotationSaved"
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
import ImagePreview from '@shared/components/data/ImagePreview.vue'
import { useEnumOptions } from '@/composables/useEnumOptions'
import CloseButton from '@shared/components/common/CloseButton.vue'
import SkeletonCard from '@shared/components/common/SkeletonCard.vue'
import HomeworkAnnotationEditor from './HomeworkAnnotationEditor.vue'
import NudgeButton from './NudgeButton.vue'
import { studentLink, type NudgeRequest } from '@/composables/useNudge'
import { homeworkNudge, nudgeKey } from '@/utils/nudge'
import HomeworkAnnotationThumbnail from '@shared/components/data/HomeworkAnnotationThumbnail.vue'

const assignmentActive = ref(false)

const props = defineProps<{ visible: boolean; homeworkId: string | null; studentId?: string | null; studentName?: string | null }>()
const emit = defineEmits<{ close: []; reviewed: [] }>()
const { fetchHomeworkDetail, reviewHomework } = useHomework()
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
const pad = (n: number) => String(n).padStart(2, '0')
const dayLabel = (date: Date) => {
  const startOfDay = (d: Date) => new Date(d.getFullYear(), d.getMonth(), d.getDate()).getTime()
  const days = Math.round((startOfDay(date) - startOfDay(new Date())) / 86400000)
  if (days === 0) return '今天'
  if (days === 1) return '明天'
  if (days === -1) return '昨天'
  return `${date.getMonth() + 1}月${date.getDate()}日`
}
const deadlineText = computed(() => {
  const value = homework.value?.deadline
  if (!value) return ''
  const date = new Date(value)
  if (!Number.isFinite(date.getTime())) return ''
  return `截止 ${dayLabel(date)} ${pad(date.getHours())}:${pad(date.getMinutes())}`
})
const submittedText = computed(() => {
  const value = homework.value?.detail?.submittedAt
  if (!value || homework.value?.status === 1) return ''
  const date = new Date(value)
  if (!Number.isFinite(date.getTime())) return ''
  return `${dayLabel(date)} ${pad(date.getHours())}:${pad(date.getMinutes())}`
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

const loadDetail = async (id: string) => {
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
.detail-heading { display: flex; flex-direction: column; gap: 9px; min-width: 0; }
.detail-heading h2 { margin: 0; font-family: var(--font-display); font-size: 22px; font-weight: 600; line-height: 1.45; color: var(--color-text-primary); overflow-wrap: anywhere; }
.heading-sub { margin: 0; font-size: 12px; line-height: 1.6; color: var(--color-text-tertiary); }
.assignment-section h3 { margin: 0; font-family: var(--font-display); font-size: 16px; font-weight: 600; }
.info-label { color: var(--color-text-muted); font-size: 11.5px; font-weight: 600; letter-spacing: .06em; }
.review-result { padding: 13px 14px; border: 1px solid var(--color-border); border-radius: var(--radius-md); background: var(--color-surface-elevated); }
.text, .state, .review-result { color: var(--color-text-secondary); white-space: pre-wrap; }
.text { overflow-wrap: anywhere; margin: 6px 0 0; font-size: 13px; line-height: 1.65; }
.state { margin: 0; font-size: 13px; }
.student-note { margin: 10px 0 0; font-size: 13px; line-height: 1.65; color: var(--color-text-secondary); white-space: pre-wrap; overflow-wrap: anywhere; }
.review-note { margin: 0; color: var(--color-text-tertiary); font-size: 11.5px; line-height: 1.6; }
.section-head { display: flex; flex-wrap: wrap; align-items: baseline; gap: 6px 8px; margin-bottom: 9px; }
.section-head h3 { margin: 0; font-family: var(--font-display); font-size: 16px; font-weight: 600; }
.section-count { font-family: var(--font-mono); font-size: 11px; color: var(--color-text-muted); }
.submission-time { margin-left: auto; font-size: 11px; line-height: 1.6; color: var(--color-text-tertiary); font-variant-numeric: tabular-nums; }
.section-hint { margin-left: auto; font-size: 11.5px; color: var(--color-text-muted); }
.thumb-grid { display: grid; grid-template-columns: repeat(3, minmax(0, 1fr)); gap: 8px; }
.thumb { position: relative; border: 1px solid var(--color-border); border-radius: var(--radius-sm); overflow: hidden; background: var(--color-surface); }
.thumb :deep(.homework-thumbnail) { aspect-ratio: 3 / 4; border-radius: 0; }
.thumb-index { position: absolute; left: 5px; bottom: 5px; min-width: 16px; padding: 1px 5px; border-radius: 4px; background: rgba(24, 33, 29, 0.7); color: #fffdf8; font-family: var(--font-mono); font-size: 10px; text-align: center; pointer-events: none; }
.review-result { display: flex; flex-direction: column; gap: 8px; }
.review-result p { margin: 0; }
.review-form { display: flex; flex-direction: column; gap: 12px; }
.grade-row { display: flex; flex-wrap: wrap; align-items: center; gap: 12px; padding: 12px 14px; border: 1px solid var(--color-border); border-radius: var(--radius-md); background: var(--color-surface-elevated); }
.grade-copy { display: flex; flex-direction: column; gap: 2px; flex: 1; min-width: 0; }
.grade-copy b { font-size: 13px; font-weight: 600; color: var(--color-text-primary); }
.grade-copy small { font-size: 11.5px; color: var(--color-text-muted); }
.value-input { display: flex; align-items: center; gap: 6px; flex: none; color: var(--color-text-muted); font-size: 12px; }
.value-input input { width: 96px; padding: 9px 10px; border: 1px solid var(--color-border); border-radius: var(--radius-sm); background: var(--color-surface); color: var(--color-text-primary); font-family: var(--font-mono); font-size: 15px; text-align: center; }
.comment-field { display: flex; flex-direction: column; gap: 6px; font-size: 12.5px; color: var(--color-text-secondary); }
.comment-field small { color: var(--color-text-muted); }
.comment-field textarea { padding: 10px; border: 1px solid var(--color-border); border-radius: var(--radius-sm); background: var(--color-surface-elevated); color: var(--color-text-primary); font: inherit; font-size: 13px; resize: vertical; }

@media (max-width: 600px) {
  .content { gap: 14px; }
  .detail-heading h2 { font-size: 19px; }
  .section-hint { display: none; }
}
</style>
