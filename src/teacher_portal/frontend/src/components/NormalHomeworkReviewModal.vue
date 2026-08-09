<template>
  <BaseDrawer :visible="visible" max-width="720px" @close="emit('close')">
    <template #header><CloseButton variant="floating" @click="emit('close')" /></template>
    <div v-if="loading" class="state">加载中...</div>
    <div v-else-if="homework" class="content">
      <h2>{{ homework.title || '一次性作业' }}</h2>
      <p v-if="homework.detail?.assignmentInstructions" class="text">{{ homework.detail.assignmentInstructions }}</p>
      <div v-if="homework.detail?.imagePaths?.length" class="images">
        <div
          v-for="path in homework.detail.imagePaths"
          :key="path"
          class="image-card"
        >
          <HomeworkAnnotationThumbnail
            :image-url="buildImageUrl(path, 'medium')"
            :document-json="annotationFor(path)?.currentDocumentJson"
            alt="打开在线批改"
            @click="openAnnotation(path)"
          />
          <span v-if="annotationFor(path)" class="annotated-badge">已批注 · 第 {{ annotationFor(path)?.currentRevisionNumber }} 版</span>
          <div class="image-actions">
            <button @click="openAnnotation(path)">{{ annotationFor(path) ? '继续批改' : '在线批改' }}</button>
          </div>
        </div>
      </div>
      <p v-if="homework.detail?.submissionComments || homework.detail?.comments" class="text">
        {{ homework.detail.submissionComments || homework.detail.comments }}
      </p>
      <div v-if="homework.status === 2" class="review-form">
        <label>得分（0–100）<input v-model.number="score" type="number" min="0" max="100" /></label>
        <label>评语<textarea v-model="reviewComments" rows="4" maxlength="1000" /></label>
        <button :disabled="submitting || score < 0 || score > 100" @click="submitReview">
          {{ submitting ? '提交中...' : '完成批阅' }}
        </button>
      </div>
      <div v-else-if="homework.status === 3" class="review-result">
        <strong>得分：{{ homework.detail?.score ?? '-' }}</strong>
        <p>{{ homework.detail?.reviewComments || '无评语' }}</p>
      </div>
      <p v-else class="state">学生尚未提交</p>
    </div>

    <HomeworkAnnotationEditor
      v-if="annotationSourcePath"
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
import { computed, ref, watch } from 'vue'
import {
  useHomework,
  type HomeworkAnnotationRevision,
  type HomeworkListItem,
} from '@/composables/useHomework'
import { useToast } from '@shared/composables/useToast'
import { resolveImageUrl } from '@shared/utils/url'
import BaseDrawer from '@shared/components/data/BaseDrawer.vue'
import CloseButton from '@shared/components/common/CloseButton.vue'
import HomeworkAnnotationEditor from './HomeworkAnnotationEditor.vue'
import HomeworkAnnotationThumbnail from './HomeworkAnnotationThumbnail.vue'

const props = defineProps<{ visible: boolean; homeworkId: string | null }>()
const emit = defineEmits<{ close: []; reviewed: [] }>()
const { fetchHomeworkDetail, reviewHomework } = useHomework()
const { showToast } = useToast()
const homework = ref<HomeworkListItem | null>(null)
const loading = ref(false)
const submitting = ref(false)
const score = ref(100)
const reviewComments = ref('')
const showAnnotationEditor = ref(false)
const annotationSourcePath = ref<string | null>(null)

const buildImageUrl = (path: string, size: 'medium' | 'full'): string =>
  resolveImageUrl(`/api/image?path=${encodeURIComponent(path)}&size=${size}`) ?? ''

const annotationFor = (sourcePath: string) => homework.value?.detail?.annotations?.find(item => item.sourceImagePath === sourcePath) ?? null
const openAnnotation = (sourcePath: string) => { annotationSourcePath.value = sourcePath; showAnnotationEditor.value = true }
const annotationImageIndex = computed(() => {
  const paths = homework.value?.detail?.imagePaths ?? []
  return annotationSourcePath.value ? Math.max(0, paths.indexOf(annotationSourcePath.value)) : 0
})
const navigateAnnotation = (index: number) => {
  const path = homework.value?.detail?.imagePaths?.[index]
  if (path) annotationSourcePath.value = path
}

const loadDetail = async (id: string) => {
  loading.value = true
  const result = await fetchHomeworkDetail(id)
  homework.value = result.success ? result.data ?? null : null
  if (!result.success) showToast(result.message || '获取作业详情失败', 'warning')
  score.value = homework.value?.detail?.score ?? 100
  reviewComments.value = homework.value?.detail?.reviewComments ?? ''
  loading.value = false
}

const handleAnnotationSaved = (saved: {
  sourceImagePath: string
  documentJson: string
  revision: HomeworkAnnotationRevision
}) => {
  const detail = homework.value?.detail
  if (!detail) return
  const annotations = detail.annotations ?? (detail.annotations = [])
  const current = annotations.find(item => item.sourceImagePath === saved.sourceImagePath)
  if (current) {
    current.currentRevisionId = saved.revision.id
    current.currentRevisionNumber = saved.revision.revisionNumber
    current.currentRenderedImagePath = null
    current.currentDocumentJson = saved.documentJson
    current.revisions = [saved.revision, ...current.revisions.filter(item => item.id !== saved.revision.id)]
    return
  }
  annotations.push({
    id: `local:${saved.sourceImagePath}`,
    sourceImagePath: saved.sourceImagePath,
    currentRevisionId: saved.revision.id,
    currentRevisionNumber: saved.revision.revisionNumber,
    currentRenderedImagePath: null,
    currentDocumentJson: saved.documentJson,
    revisions: [saved.revision],
  })
}

watch(() => [props.visible, props.homeworkId] as const, async ([visible, id]) => {
  if (!visible || !id) {
    showAnnotationEditor.value = false
    return
  }
  await loadDetail(id)
}, { immediate: true })

const submitReview = async () => {
  if (!props.homeworkId || submitting.value) return
  submitting.value = true
  const result = await reviewHomework(props.homeworkId, score.value, reviewComments.value.trim() || undefined)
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

<style scoped>
.content { display: flex; flex-direction: column; gap: 16px; }
.content h2 { margin: 0; color: var(--color-text-primary); }
.text, .state, .review-result { color: var(--color-text-secondary); white-space: pre-wrap; }
.images { display: grid; grid-template-columns: repeat(auto-fill, minmax(140px, 1fr)); gap: 10px; }
.image-card { position: relative; display: flex; flex-direction: column; gap: 7px; }
.annotated-badge { position: absolute; top: 7px; left: 7px; padding: 4px 7px; border-radius: var(--radius-full); background: color-mix(in srgb, var(--color-brand) 88%, transparent); color: white; font-size: 11px; }
.image-actions { display: flex; gap: 6px; }.image-actions button { flex: 1; padding: 7px; border: 1px solid var(--color-border); border-radius: var(--radius-sm); background: var(--color-surface-elevated); color: var(--color-text-secondary); cursor: pointer; }
.review-form { display: flex; flex-direction: column; gap: 12px; }
.review-form label { display: flex; flex-direction: column; gap: 6px; color: var(--color-text-secondary); }
.review-form input, .review-form textarea { padding: 10px; border: 1px solid var(--color-border); border-radius: var(--radius-sm); background: var(--color-surface); color: var(--color-text-primary); }
.review-form button { padding: 11px; border: 0; border-radius: var(--radius-sm); background: var(--color-brand); color: white; cursor: pointer; }
.review-form button:disabled { opacity: .5; cursor: not-allowed; }
</style>
