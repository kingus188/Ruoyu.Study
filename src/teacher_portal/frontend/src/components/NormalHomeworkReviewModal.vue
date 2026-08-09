<template>
  <BaseDrawer :visible="visible" max-width="720px" @close="emit('close')">
    <template #header><CloseButton variant="floating" @click="emit('close')" /></template>
    <div v-if="loading" class="state">加载中...</div>
    <div v-else-if="homework" class="content">
      <h2>{{ homework.title || '一次性作业' }}</h2>
      <p v-if="homework.detail?.assignmentInstructions" class="text">{{ homework.detail.assignmentInstructions }}</p>
      <div v-if="homework.detail?.imagePaths?.length" class="images">
        <div
          v-for="(path, index) in homework.detail.imagePaths"
          :key="path"
          class="image-card"
        >
          <img :src="buildImageUrl(displayPath(path), 'medium')" alt="学生作业" @click="openImagePreview(index)" />
          <span v-if="annotationFor(path)" class="annotated-badge">已批注 · 第 {{ annotationFor(path)?.currentRevisionNumber }} 版</span>
          <div class="image-actions">
            <button @click="openAnnotation(path)">{{ annotationFor(path) ? '继续批改' : '在线批改' }}</button>
            <button v-if="annotationFor(path)" @click="openOriginalPreview(index)">查看原图</button>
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

    <ImagePreview
      v-model:visible="showImagePreview"
      v-model:index="previewImageIndex"
      :image-urls="previewImageUrls"
      :thumbnail-urls="previewThumbUrls"
      :initial-index="previewImageIndex"
    />
    <HomeworkAnnotationEditor
      v-if="annotationSourcePath"
      :visible="showAnnotationEditor"
      :homework-id="homeworkId ?? ''"
      :source-image-path="annotationSourcePath"
      :thumbnail-url="buildImageUrl(annotationSourcePath, 'medium')"
      :annotation="annotationFor(annotationSourcePath)"
      @close="showAnnotationEditor = false"
      @saved="handleAnnotationSaved"
    />
  </BaseDrawer>
</template>

<script setup lang="ts">
import { ref, watch } from 'vue'
import { useHomework, type HomeworkListItem } from '@/composables/useHomework'
import { useToast } from '@shared/composables/useToast'
import { resolveImageUrl } from '@shared/utils/url'
import BaseDrawer from '@shared/components/data/BaseDrawer.vue'
import CloseButton from '@shared/components/common/CloseButton.vue'
import ImagePreview from '@shared/components/data/ImagePreview.vue'
import HomeworkAnnotationEditor from './HomeworkAnnotationEditor.vue'

const props = defineProps<{ visible: boolean; homeworkId: string | null }>()
const emit = defineEmits<{ close: []; reviewed: [] }>()
const { fetchHomeworkDetail, reviewHomework } = useHomework()
const { showToast } = useToast()
const homework = ref<HomeworkListItem | null>(null)
const loading = ref(false)
const submitting = ref(false)
const score = ref(100)
const reviewComments = ref('')
const showImagePreview = ref(false)
const previewImageUrls = ref<string[]>([])
const previewThumbUrls = ref<string[]>([])
const previewImageIndex = ref(0)
const showAnnotationEditor = ref(false)
const annotationSourcePath = ref<string | null>(null)

const buildImageUrl = (path: string, size: 'medium' | 'full'): string =>
  resolveImageUrl(`/api/image?path=${encodeURIComponent(path)}&size=${size}`) ?? ''

const openImagePreview = (index: number) => {
  const paths = homework.value?.detail?.imagePaths
  if (!paths?.length) return
  previewImageUrls.value = paths.map(path => buildImageUrl(displayPath(path), 'full'))
  previewThumbUrls.value = paths.map(path => buildImageUrl(displayPath(path), 'medium'))
  previewImageIndex.value = index
  showImagePreview.value = true
}

const openOriginalPreview = (index: number) => {
  const paths = homework.value?.detail?.imagePaths
  if (!paths?.length) return
  previewImageUrls.value = paths.map(path => buildImageUrl(path, 'full'))
  previewThumbUrls.value = paths.map(path => buildImageUrl(path, 'medium'))
  previewImageIndex.value = index
  showImagePreview.value = true
}

const annotationFor = (sourcePath: string) => homework.value?.detail?.annotations?.find(item => item.sourceImagePath === sourcePath) ?? null
const displayPath = (sourcePath: string) => annotationFor(sourcePath)?.currentRenderedImagePath || sourcePath
const openAnnotation = (sourcePath: string) => { annotationSourcePath.value = sourcePath; showAnnotationEditor.value = true }

const loadDetail = async (id: string) => {
  loading.value = true
  const result = await fetchHomeworkDetail(id)
  homework.value = result.success ? result.data ?? null : null
  if (!result.success) showToast(result.message || '获取作业详情失败', 'warning')
  score.value = homework.value?.detail?.score ?? 100
  reviewComments.value = homework.value?.detail?.reviewComments ?? ''
  loading.value = false
}

const handleAnnotationSaved = async () => {
  if (props.homeworkId) await loadDetail(props.homeworkId)
}

watch(() => [props.visible, props.homeworkId] as const, async ([visible, id]) => {
  if (!visible || !id) {
    showImagePreview.value = false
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
.image-card img { width: 100%; aspect-ratio: 1; object-fit: cover; border-radius: var(--radius-sm); cursor: pointer; transition: transform 0.2s var(--ease-out-quart); }
.image-card img:hover { transform: scale(1.03); }
.annotated-badge { position: absolute; top: 7px; left: 7px; padding: 4px 7px; border-radius: var(--radius-full); background: color-mix(in srgb, var(--color-brand) 88%, transparent); color: white; font-size: 11px; }
.image-actions { display: flex; gap: 6px; }.image-actions button { flex: 1; padding: 7px; border: 1px solid var(--color-border); border-radius: var(--radius-sm); background: var(--color-surface-elevated); color: var(--color-text-secondary); cursor: pointer; }
.review-form { display: flex; flex-direction: column; gap: 12px; }
.review-form label { display: flex; flex-direction: column; gap: 6px; color: var(--color-text-secondary); }
.review-form input, .review-form textarea { padding: 10px; border: 1px solid var(--color-border); border-radius: var(--radius-sm); background: var(--color-surface); color: var(--color-text-primary); }
.review-form button { padding: 11px; border: 0; border-radius: var(--radius-sm); background: var(--color-brand); color: white; cursor: pointer; }
.review-form button:disabled { opacity: .5; cursor: not-allowed; }
</style>
