<template>
  <BaseDrawer
    :visible="visible"
    max-width="1040px"
    drawer-class="homework-detail-drawer"
    @close="emit('close')"
  >
    <template #header><CloseButton variant="floating" @click="emit('close')" /></template>
    <div v-if="loading" class="state">加载中...</div>
    <div v-else-if="homework" class="content">
      <header class="detail-heading">
        <span class="eyebrow">作业详情</span>
        <h2>{{ homework.title || '一次性作业' }}</h2>
      </header>

      <div class="detail-main" :class="{ 'without-image': !currentImagePath }">
        <section v-if="currentImagePath" class="image-section">
          <div class="image-stage">
            <HomeworkAnnotationThumbnail
              class="homework-preview"
              :image-url="buildImageUrl(currentImagePath, 'medium')"
              :document-json="annotationFor(currentImagePath)?.documentJson"
              fit="contain"
              :alt="canManage ? '打开在线批改' : '学生作业图片'"
              @click="openCurrentAnnotation"
            />

            <div v-if="imagePaths.length > 1" class="image-navigation" @click.stop>
              <button type="button" aria-label="上一张" @click="selectRelativeImage(-1)">
                <svg viewBox="0 0 24 24" aria-hidden="true"><polyline points="15 18 9 12 15 6" /></svg>
              </button>
              <span>{{ currentImageIndex + 1 }} / {{ imagePaths.length }}</span>
              <button type="button" aria-label="下一张" @click="selectRelativeImage(1)">
                <svg viewBox="0 0 24 24" aria-hidden="true"><polyline points="9 18 15 12 9 6" /></svg>
              </button>
            </div>
          </div>

          <p v-if="canManage" class="image-hint">点击当前图片进入原图批阅</p>

          <div v-if="imagePaths.length > 1" class="thumbnail-strip" aria-label="作业图片列表">
            <button
              v-for="(path, index) in imagePaths"
              :key="path"
              type="button"
              class="thumbnail-item"
              :class="{ active: index === currentImageIndex }"
              :aria-label="`查看第 ${index + 1} 张图片`"
              :aria-current="index === currentImageIndex ? 'true' : undefined"
              @click="selectImage(index)"
            >
              <img :src="buildImageUrl(path, 'medium')" alt="" loading="lazy" />
            </button>
          </div>
        </section>

        <section class="detail-info">
          <div v-if="homework.detail?.assignmentInstructions" class="info-block">
            <span class="info-label">作业要求</span>
            <p class="text">{{ homework.detail.assignmentInstructions }}</p>
          </div>
          <div v-if="homework.detail?.submissionComments || homework.detail?.comments" class="info-block">
            <span class="info-label">学生备注</span>
            <p class="text">{{ homework.detail.submissionComments || homework.detail.comments }}</p>
          </div>
          <div v-if="homework.status === 2 && canReview" class="review-form">
            <label>得分（0–100）<input v-model.number="score" type="number" min="0" max="100" /></label>
            <label>评语<textarea v-model="reviewComments" rows="4" maxlength="1000" /></label>
            <button :disabled="submitting || score < 0 || score > 100" @click="submitReview">
              {{ submitting ? '提交中...' : '完成批阅' }}
            </button>
          </div>
          <p v-else-if="homework.status === 2" class="state">当前教师无权批阅该学生的作业。</p>
          <div v-else-if="homework.status === 3" class="review-result">
            <span class="info-label">批阅结果</span>
            <strong>得分：{{ homework.detail?.score ?? '-' }}</strong>
            <p>{{ homework.detail?.reviewComments || '无评语' }}</p>
          </div>
          <p v-else class="state">学生尚未提交</p>
        </section>
      </div>
    </div>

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
import { computed, ref, watch } from 'vue'
import {
  useHomework,
  type HomeworkAnnotation,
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
const currentImageIndex = ref(0)

const buildImageUrl = (path: string, size: 'medium' | 'full'): string =>
  resolveImageUrl(`/api/image?path=${encodeURIComponent(path)}&size=${size}`) ?? ''

const annotationFor = (sourcePath: string) => homework.value?.detail?.annotations?.find(item => item.sourceImagePath === sourcePath) ?? null
const canManage = computed(() => homework.value?.canManage === true)
const canReview = computed(() => homework.value?.canReview === true)
const imagePaths = computed(() => homework.value?.detail?.imagePaths ?? [])
const currentImagePath = computed(() => imagePaths.value[currentImageIndex.value] ?? null)
const selectImage = (index: number) => {
  if (index >= 0 && index < imagePaths.value.length) currentImageIndex.value = index
}
const selectRelativeImage = (offset: number) => {
  if (imagePaths.value.length <= 1) return
  currentImageIndex.value = (currentImageIndex.value + offset + imagePaths.value.length) % imagePaths.value.length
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
  score.value = homework.value?.detail?.score ?? 100
  reviewComments.value = homework.value?.detail?.reviewComments ?? ''
  currentImageIndex.value = 0
  annotationSourcePath.value = null
  loading.value = false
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
    annotationSourcePath.value = null
    currentImageIndex.value = 0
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
.content { display: flex; flex-direction: column; gap: 20px; }
.detail-heading { padding: 0 4px; }
.detail-heading h2 { margin: 4px 0 0; color: var(--color-text-primary); font-size: 22px; line-height: 1.35; }
.eyebrow, .info-label { color: var(--color-text-muted); font-size: 12px; font-weight: 600; letter-spacing: .08em; }
.detail-main { display: grid; gap: 20px; }
.image-section { min-width: 0; }
.image-stage { position: relative; overflow: hidden; border: 1px solid var(--color-border); border-radius: var(--radius-lg); background: linear-gradient(180deg, var(--color-surface) 0%, var(--color-surface-subtle) 100%); }
.homework-preview { height: clamp(280px, 52vh, 580px); aspect-ratio: auto; border-radius: 0; background: transparent; }
.homework-preview:hover { transform: none; }
.image-navigation { position: absolute; bottom: 14px; left: 50%; display: flex; align-items: center; gap: 10px; padding: 7px 12px; border: 1px solid rgba(255,255,255,.18); border-radius: var(--radius-full); background: rgba(15,23,42,.72); color: white; box-shadow: var(--shadow-elevated); backdrop-filter: blur(8px); transform: translateX(-50%); }
.image-navigation button { width: 32px; height: 32px; display: inline-flex; align-items: center; justify-content: center; padding: 0; border: 0; border-radius: 50%; background: rgba(255,255,255,.12); color: white; cursor: pointer; }
.image-navigation button:hover { background: rgba(255,255,255,.24); }
.image-navigation svg { width: 18px; height: 18px; fill: none; stroke: currentColor; stroke-width: 2; stroke-linecap: round; stroke-linejoin: round; }
.image-navigation span { min-width: 42px; font-size: 12px; font-variant-numeric: tabular-nums; text-align: center; }
.image-hint { margin: 9px 0 0; color: var(--color-text-muted); font-size: 12px; text-align: center; }
.thumbnail-strip { display: flex; gap: 8px; margin-top: 10px; padding: 4px 2px; overflow-x: auto; scrollbar-width: thin; }
.thumbnail-item { width: 62px; height: 62px; flex: none; padding: 0; overflow: hidden; border: 2px solid transparent; border-radius: var(--radius-md); background: var(--color-surface); opacity: .62; cursor: pointer; transition: border-color .2s var(--ease-out-quart), opacity .2s var(--ease-out-quart), box-shadow .2s var(--ease-out-quart); }
.thumbnail-item:hover { opacity: .88; }
.thumbnail-item.active { border-color: var(--color-brand); opacity: 1; box-shadow: 0 0 0 3px color-mix(in srgb, var(--color-brand) 10%, transparent); }
.thumbnail-item img { display: block; width: 100%; height: 100%; object-fit: cover; }
.detail-info { display: flex; flex-direction: column; gap: 14px; }
.info-block, .review-result { padding: 14px; border-radius: var(--radius-md); background: var(--color-surface); }
.text, .state, .review-result { color: var(--color-text-secondary); white-space: pre-wrap; }
.text, .review-result p { margin: 8px 0 0; line-height: 1.65; }
.review-result { display: flex; flex-direction: column; gap: 8px; }
.review-result p { margin: 0; }
.review-form { display: flex; flex-direction: column; gap: 12px; }
.review-form label { display: flex; flex-direction: column; gap: 6px; color: var(--color-text-secondary); }
.review-form input, .review-form textarea { padding: 10px; border: 1px solid var(--color-border); border-radius: var(--radius-sm); background: var(--color-surface); color: var(--color-text-primary); }
.review-form button { padding: 11px; border: 0; border-radius: var(--radius-sm); background: var(--color-brand); color: white; cursor: pointer; }
.review-form button:disabled { opacity: .5; cursor: not-allowed; }
:deep(.drawer-container.homework-detail-drawer) { max-height: 92vh; }
:deep(.drawer-container.homework-detail-drawer .drawer-body) { padding-top: 8px; }
@media (min-width: 900px) {
  .detail-main { grid-template-columns: minmax(0, 1.45fr) minmax(280px, .75fr); align-items: start; }
  .detail-main.without-image { grid-template-columns: minmax(0, 560px); }
  .detail-info { position: sticky; top: 0; }
}
@media (max-width: 600px) {
  .content { gap: 14px; }
  .detail-heading h2 { font-size: 19px; }
  .homework-preview { height: min(50vh, 420px); min-height: 240px; }
}
</style>
