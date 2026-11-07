<template>
  <BaseDrawer
    :visible="visible"
    max-width="760px"
    drawer-class="homework-detail-drawer"
    @close="emit('close')"
  >
    <template #header><CloseButton variant="floating" @click="emit('close')" /></template>
    <div v-if="loading" class="state">加载中...</div>
    <div v-else-if="homework" class="content">
      <header class="detail-heading">
        <div class="heading-pills">
          <span v-if="subjectName" class="subject-pill" :class="getSubjectClass(subjectName)">{{ subjectName }}</span>
          <span v-if="statusLabel" class="status-pill" :class="`status-${homework.status}`">{{ statusLabel }}</span>
        </div>
        <h2>{{ homework.title || '一次性作业' }}</h2>
        <p class="heading-sub">{{ deadlineText }} · {{ gradingDescription }}</p>
      </header>

      <HomeworkAssignmentActions :homework="homework" @saved="handleAssignmentSaved" @deleted="handleAssignmentDeleted" />
      <HomeworkAttachments :attachments="homework.attachments" />

      <dl class="summary-row">
        <div><dt>学生</dt><dd>{{ studentName || '—' }}</dd></div>
        <div><dt>提交时间</dt><dd class="mono">{{ submittedText }}</dd></div>
        <div><dt>批阅方式</dt><dd>{{ gradingDescription }}</dd></div>
        <div><dt>图片</dt><dd class="mono">{{ imagePaths.length }} 张</dd></div>
      </dl>

      <div v-if="homework.assignmentInstructions || homework.detail?.assignmentInstructions" class="info-block">
        <span class="info-label">作业要求</span>
        <p class="text">{{ homework.assignmentInstructions || homework.detail?.assignmentInstructions }}</p>
      </div>
      <p v-if="homework.detail?.submissionComments || homework.detail?.comments" class="student-note">
        <svg viewBox="0 0 24 24" aria-hidden="true"><circle cx="12" cy="12" r="9"/><path d="M12 11v5M12 8h.01"/></svg>
        <span><b>学生备注：</b>{{ homework.detail?.submissionComments || homework.detail?.comments }}</span>
      </p>

      <section v-if="imagePaths.length" class="submission">
        <div class="section-head">
          <h3>学生提交</h3>
          <span class="section-count">{{ imagePaths.length }} 张</span>
          <span class="section-hint">{{ canManage ? '点击图片进入在线批改' : '点击图片查看原图' }}</span>
        </div>
        <div class="thumb-grid">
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
      </section>

      <section class="review-section">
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
              <textarea v-model="reviewComments" rows="4" maxlength="1000" placeholder="写点鼓励或改进建议。" />
            </label>
            <p class="review-note">
              <svg viewBox="0 0 24 24" aria-hidden="true"><circle cx="12" cy="12" r="9"/><path d="M12 11v5M12 8h.01"/></svg>
              <span>在线批改的批注单独保存；“{{ homework.status === 3 ? '更新批阅' : '完成批阅' }}”会覆盖当前结果并记录本次批阅教师与时间。</span>
            </p>
          </div>
        </template>
        <p v-else-if="homework.status === 2" class="state">当前教师无权批阅该学生的作业。</p>
        <div v-else-if="homework.status === 3" class="review-result">
          <span class="info-label">批阅结果</span>
          <strong>{{ reviewResultText }}</strong>
          <p>{{ homework.detail?.reviewComments || '无评语' }}</p>
        </div>
        <p v-else class="state">学生尚未提交</p>
      </section>
    </div>

    <template v-if="homework && !loading && (showAnnotationAction || showReviewAction)" #footer>
      <button v-if="showAnnotationAction" type="button" class="footer-btn secondary" aria-label="在线批改" @click="openCurrentAnnotation">
        <svg viewBox="0 0 24 24" aria-hidden="true"><path d="M4 20l4.2-1L19 8.2a2.2 2.2 0 0 0-3.1-3.1L5 16z"/><path d="m14.5 6.5 3 3"/></svg>
        在线批改
      </button>
      <button v-if="showReviewAction" type="button" class="footer-btn primary" :disabled="submitting || !isReviewValid" @click="submitReview">
        {{ submitting ? '提交中...' : homework.status === 3 ? '更新批阅' : '完成批阅' }}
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
import { getSubjectClass } from '@shared/utils/record'
import { useEnumOptions } from '@/composables/useEnumOptions'
import CloseButton from '@shared/components/common/CloseButton.vue'
import HomeworkAnnotationEditor from './HomeworkAnnotationEditor.vue'
import HomeworkAnnotationThumbnail from '@shared/components/data/HomeworkAnnotationThumbnail.vue'

const props = defineProps<{ visible: boolean; homeworkId: string | null; studentName?: string | null }>()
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
const gradingDescription = computed(() => {
  if (gradingType.value === 'Percentage') return '正确率（0–100%）'
  if (gradingType.value === 'CommentOnly') return '仅评语'
  return `分数制（满分 ${maxScore.value} 分）`
})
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
  if (gradingType.value === 'CommentOnly') return '仅评语'
  const value = homework.value?.detail?.gradeValue ?? homework.value?.detail?.score
  if (value === undefined) return '尚无数值结果'
  return gradingType.value === 'Percentage'
    ? `正确率：${value}%`
    : `得分：${value} / ${maxScore.value} 分`
})
const imagePaths = computed(() => homework.value?.detail?.imagePaths ?? [])
const subjectName = computed(() => homework.value ? getSubjectName(homework.value.subject) : '')
const statusLabel = computed(() => ({ 1: '待学生提交', 2: '待批阅', 3: '已批阅' } as Record<number, string>)[homework.value?.status ?? 0] ?? '')
const showAnnotationAction = computed(() => canManage.value && imagePaths.value.length > 0)
const showReviewAction = computed(() => (homework.value?.status === 2 || homework.value?.status === 3) && canReview.value)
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
  if (!value) return '不限截止'
  const date = new Date(value)
  return `截止 ${dayLabel(date)} ${pad(date.getHours())}:${pad(date.getMinutes())}`
})
const submittedText = computed(() => {
  const value = homework.value?.detail?.submittedAt
  if (!value) return homework.value?.status === 1 ? '尚未提交' : '—'
  const date = new Date(value)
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
.drawer-overlay > .drawer-container.homework-detail-drawer .drawer-body { padding-top: 8px; }
@media (min-width: 768px) {
  .drawer-overlay > .drawer-container.homework-detail-drawer { width: min(760px, calc(100vw - 48px)); }
}
</style>

<style scoped>
.content { display: flex; flex-direction: column; gap: 16px; }
.detail-heading { padding: 0 2px; }
.heading-pills { display: flex; flex-wrap: wrap; gap: 6px; }
.detail-heading h2 { margin: 9px 0 0; font-family: var(--font-display); font-size: 22px; font-weight: 600; line-height: 1.35; color: var(--color-text-primary); }
.heading-sub { margin: 4px 0 0; font-size: 12.5px; color: var(--color-text-tertiary); }
.subject-pill, .status-pill { display: inline-flex; align-items: center; height: 22px; padding: 0 8px; border: 1px solid var(--color-border); border-radius: 6px; font-size: 11px; font-weight: 600; background: var(--color-surface-subtle); color: var(--color-text-secondary); }
.status-pill { border-radius: var(--radius-full); font-weight: 500; }
.subject-pill.math, .subject-pill.geography { background: var(--color-accent-blue-bg); color: var(--color-accent-blue); border-color: var(--color-accent-blue-border); }
.subject-pill.english, .subject-pill.biology { background: var(--color-accent-green-bg); color: var(--color-accent-green); border-color: var(--color-accent-green-border); }
.subject-pill.chinese { background: var(--color-accent-yellow-bg); color: var(--color-accent-yellow); border-color: var(--color-accent-yellow-border); }
.subject-pill.physics { background: var(--color-accent-orange-bg); color: var(--color-accent-orange); border-color: var(--color-accent-orange-border); }
.subject-pill.history { background: var(--color-accent-red-bg); color: var(--color-accent-red); border-color: var(--color-accent-red-border); }
.status-pill.status-1 { background: var(--color-accent-yellow-bg); color: var(--color-accent-yellow); border-color: var(--color-accent-yellow-border); }
.status-pill.status-2 { background: var(--color-accent-blue-bg); color: var(--color-accent-blue); border-color: var(--color-accent-blue-border); }
.status-pill.status-3 { background: var(--color-accent-green-bg); color: var(--color-accent-green); border-color: var(--color-accent-green-border); }
.summary-row { display: grid; grid-template-columns: repeat(4, minmax(0, 1fr)); gap: 10px 14px; margin: 0; padding: 12px 2px 0; border-top: 1px dashed var(--color-border); }
.summary-row dt { font-size: 11px; color: var(--color-text-muted); }
.summary-row dd { margin: 3px 0 0; font-size: 13px; color: var(--color-text-primary); overflow-wrap: anywhere; }
.mono { font-family: var(--font-mono); }
.info-label { color: var(--color-text-muted); font-size: 11.5px; font-weight: 600; letter-spacing: .06em; }
.info-block, .review-result { padding: 13px 14px; border: 1px solid var(--color-border); border-radius: var(--radius-md); background: var(--color-surface-elevated); }
.text, .state, .review-result { color: var(--color-text-secondary); white-space: pre-wrap; }
.text { margin: 6px 0 0; font-size: 13px; line-height: 1.65; }
.state { margin: 0; font-size: 13px; }
.student-note, .review-note { display: flex; gap: 8px; margin: 0; padding: 10px 12px; border-radius: var(--radius-sm); font-size: 12.5px; line-height: 1.6; }
.student-note { border: 1px solid var(--color-accent-blue-border); background: var(--color-accent-blue-bg); color: var(--color-text-secondary); }
.student-note b { color: var(--color-text-primary); }
.review-note { border: 1px solid var(--color-border); background: color-mix(in srgb, var(--color-surface-subtle) 60%, transparent); color: var(--color-text-tertiary); font-size: 12px; }
.student-note svg, .review-note svg { flex: none; width: 14px; height: 14px; margin-top: 3px; fill: none; stroke: currentColor; stroke-width: 1.8; stroke-linecap: round; stroke-linejoin: round; }
.section-head { display: flex; align-items: baseline; gap: 8px; margin-bottom: 9px; }
.section-head h3 { margin: 0; font-family: var(--font-display); font-size: 16px; font-weight: 600; }
.section-count { font-family: var(--font-mono); font-size: 11px; color: var(--color-text-muted); }
.section-hint { margin-left: auto; font-size: 11.5px; color: var(--color-text-muted); }
.thumb-grid { display: grid; grid-template-columns: repeat(3, minmax(0, 1fr)); gap: 8px; }
.thumb { position: relative; border: 1px solid var(--color-border); border-radius: var(--radius-sm); overflow: hidden; background: var(--color-surface); }
.thumb :deep(.homework-thumbnail) { aspect-ratio: 3 / 4; border-radius: 0; }
.thumb-index { position: absolute; left: 5px; bottom: 5px; min-width: 16px; padding: 1px 5px; border-radius: 4px; background: rgba(24, 33, 29, 0.7); color: #fffdf8; font-family: var(--font-mono); font-size: 10px; text-align: center; pointer-events: none; }
.review-result { display: flex; flex-direction: column; gap: 8px; }
.review-result p { margin: 0; }
.review-form { display: flex; flex-direction: column; gap: 12px; }
.grade-row { display: flex; align-items: center; gap: 12px; padding: 12px 14px; border: 1px solid var(--color-border); border-radius: var(--radius-md); background: var(--color-surface-elevated); }
.grade-copy { display: flex; flex-direction: column; gap: 2px; flex: 1; min-width: 0; }
.grade-copy b { font-size: 13px; font-weight: 600; color: var(--color-text-primary); }
.grade-copy small { font-size: 11.5px; color: var(--color-text-muted); }
.value-input { display: flex; align-items: center; gap: 6px; flex: none; color: var(--color-text-muted); font-size: 12px; }
.value-input input { width: 96px; padding: 9px 10px; border: 1px solid var(--color-border); border-radius: var(--radius-sm); background: var(--color-surface); color: var(--color-text-primary); font-family: var(--font-mono); font-size: 15px; text-align: center; }
.comment-field { display: flex; flex-direction: column; gap: 6px; font-size: 12.5px; color: var(--color-text-secondary); }
.comment-field small { color: var(--color-text-muted); }
.comment-field textarea { padding: 10px; border: 1px solid var(--color-border); border-radius: var(--radius-sm); background: var(--color-surface-elevated); color: var(--color-text-primary); font: inherit; font-size: 13px; resize: vertical; }
.footer-btn { display: inline-flex; align-items: center; justify-content: center; gap: 6px; height: 42px; padding: 0 16px; border-radius: var(--radius-sm); font: inherit; font-size: 14px; font-weight: 600; cursor: pointer; }
.footer-btn svg { width: 15px; height: 15px; fill: none; stroke: currentColor; stroke-width: 1.8; stroke-linecap: round; stroke-linejoin: round; }
.footer-btn.secondary { flex: none; border: 1px solid var(--color-border-hover); background: var(--color-surface-elevated); color: var(--color-text-primary); }
.footer-btn.primary { flex: 1; border: 1px solid var(--color-brand); background: var(--color-brand); color: var(--paper-high); }
.footer-btn.primary:hover:not(:disabled) { background: var(--color-brand-light); }
.footer-btn:disabled { opacity: .5; cursor: not-allowed; }
@media (max-width: 600px) {
  .content { gap: 14px; }
  .detail-heading h2 { font-size: 19px; }
  .summary-row { grid-template-columns: repeat(2, minmax(0, 1fr)); }
  .section-hint { display: none; }
}
</style>
