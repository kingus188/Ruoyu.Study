<template>
  <BaseDrawer :visible="visible" max-width="520px" drawer-class="review-detail-drawer" @close="handleClose">
    <template #header>
      <CloseButton variant="floating" @click="handleClose" />
    </template>

    <div v-if="loading" class="detail-loading">
      <div class="global-spinner"></div>
      <span>加载中...</span>
    </div>

    <div v-else-if="detail" class="detail-content">
      <div class="detail-main">
        <!-- Image section -->
        <div class="detail-image-section" v-if="imageUrls.length > 0">
          <div class="detail-image-wrapper">
            <img :src="imageUrls[currentImageIndex]" alt="错题图片" loading="lazy" @click="openImagePreview" />
            <div class="image-zoom-btn" @click.stop="openImagePreview">
              <svg width="16" height="16" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round">
                <circle cx="11" cy="11" r="8"/>
                <line x1="21" y1="21" x2="16.65" y2="16.65"/>
                <line x1="11" y1="8" x2="11" y2="14"/>
                <line x1="8" y1="11" x2="14" y2="11"/>
              </svg>
            </div>
            <div v-if="imageUrls.length > 1" class="image-nav-overlay" @click.stop>
              <button class="nav-btn prev" @click="prevImage">
                <svg width="20" height="20" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2">
                  <polyline points="15 18 9 12 15 6"/>
                </svg>
              </button>
              <span class="image-counter">{{ currentImageIndex + 1 }} / {{ imageUrls.length }}</span>
              <button class="nav-btn next" @click="nextImage">
                <svg width="20" height="20" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2">
                  <polyline points="9 18 15 12 9 6"/>
                </svg>
              </button>
            </div>
          </div>

          <div v-if="imageUrls.length > 1" ref="thumbnailStrip" class="thumbnail-strip">
            <div
              v-for="(url, idx) in imageUrls"
              :key="idx"
              class="thumbnail-item"
              :class="{ active: idx === currentImageIndex }"
              @click="currentImageIndex = idx"
            >
              <img :src="url" alt="缩略图" loading="lazy" />
            </div>
          </div>
        </div>

        <!-- Metadata section -->
        <div class="detail-info">
          <div class="detail-header">
            <span class="detail-time">{{ formatTime(detail.createdAt || '') }}</span>
          </div>

          <!-- Editable Subject/Grade -->
          <div class="detail-meta-edit">
            <div class="meta-edit-item">
              <label class="meta-edit-label">科目</label>
              <select v-model="editSubject" class="meta-edit-select">
                <option v-for="opt in subjectOptions" :key="opt.value" :value="opt.value">
                  {{ opt.displayName }}
                </option>
              </select>
            </div>
            <div class="meta-edit-item">
              <label class="meta-edit-label">年级</label>
              <select v-model="editGrade" class="meta-edit-select">
                <option v-for="opt in gradeOptions" :key="opt.value" :value="opt.value">
                  {{ opt.displayName }}
                </option>
              </select>
            </div>
          </div>

          <!-- Root Cause section -->
          <div class="root-cause-section">
            <label class="root-cause-label">
              <svg width="14" height="14" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round">
                <circle cx="12" cy="12" r="10"/>
                <line x1="12" y1="8" x2="12" y2="12"/>
                <line x1="12" y1="16" x2="12.01" y2="16"/>
              </svg>
              错误根因（AI 分析）
            </label>
            <textarea
              v-model="editRootCause"
              class="root-cause-textarea"
              placeholder="AI 分析的错误根因..."
              rows="4"
            ></textarea>
          </div>

          <!-- Action buttons -->
          <div class="review-actions">
            <button
              class="action-btn reject-btn"
              :disabled="isSubmitting"
              @click="handleReject"
            >
              <svg width="16" height="16" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round">
                <line x1="18" y1="6" x2="6" y2="18"/>
                <line x1="6" y1="6" x2="18" y2="18"/>
              </svg>
              <span>{{ isSubmitting && submittingAction === 'reject' ? '处理中...' : '驳回' }}</span>
            </button>
            <button
              class="action-btn confirm-btn"
              :disabled="isSubmitting"
              @click="handleConfirm"
            >
              <svg width="16" height="16" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round">
                <polyline points="20 6 9 17 4 12"/>
              </svg>
              <span>{{ isSubmitting && submittingAction === 'confirm' ? '处理中...' : '确认' }}</span>
            </button>
          </div>
        </div>
      </div>
    </div>

    <ImagePreview
      v-model:visible="showImagePreview"
      :image-urls="imageUrls"
      :initial-index="currentImageIndex"
    />
  </BaseDrawer>
</template>

<script setup lang="ts">
import { ref, computed, watch } from 'vue'
import { useAuth } from '@/composables/useAuth'
import { useEnumOptions } from '@/composables/useEnumOptions'
import { useToast } from '@/composables/useToast'
import type { ReviewDetailData } from '@/types'
import { formatTime } from '@/utils/record'
import BaseDrawer from './BaseDrawer.vue'
import CloseButton from './CloseButton.vue'
import ImagePreview from './ImagePreview.vue'

const props = defineProps<{
  visible: boolean
  itemId: string | null
}>()

const emit = defineEmits<{
  close: []
  reviewed: []
}>()

const { apiFetch, resolveImageUrl } = useAuth()
const { enumOptions } = useEnumOptions()
const { showToast } = useToast()

const loading = ref(false)
const detail = ref<ReviewDetailData | null>(null)
const currentImageIndex = ref(0)
const showImagePreview = ref(false)
const isSubmitting = ref(false)
const submittingAction = ref<'confirm' | 'reject' | null>(null)

const editSubject = ref<number>(0)
const editGrade = ref<number>(0)
const editRootCause = ref('')

const subjectOptions = computed(() => enumOptions.value.subjects)
const gradeOptions = computed(() => enumOptions.value.grades)

const thumbnailStrip = ref<HTMLElement | null>(null)

const imageUrls = computed(() => {
  if (!detail.value) return []
  const urls: string[] = []
  if (detail.value.imageUrls && detail.value.imageUrls.length > 0) {
    detail.value.imageUrls.forEach(u => {
      const resolved = resolveImageUrl(u)
      if (resolved) urls.push(resolved)
    })
  } else if (detail.value.imageUrl) {
    const resolved = resolveImageUrl(detail.value.imageUrl)
    if (resolved) urls.push(resolved)
  }
  return urls
})

const loadDetail = async (id: string) => {
  loading.value = true
  detail.value = null
  try {
    const response = await apiFetch(`/api/mistake/${id}`)
    if (!response.ok) {
      console.error('Failed to load mistake detail: HTTP', response.status, response.statusText)
      showToast(`加载详情失败 (HTTP ${response.status})`, 'warning')
      return
    }
    const result = await response.json()
    if (result.success && result.data) {
      detail.value = result.data
      editSubject.value = result.data.subject || 0
      editGrade.value = result.data.grade || 0
      editRootCause.value = result.data.rootCause || result.data.root_cause || ''
    } else {
      showToast(result.message || '加载详情失败', 'warning')
    }
  } catch (e) {
    console.error('Failed to load mistake detail:', e)
    showToast('加载详情失败，请重试', 'warning')
  } finally {
    loading.value = false
  }
}

watch([() => props.visible, () => props.itemId], ([newVisible, newItemId]) => {
  if (newVisible && newItemId) {
    currentImageIndex.value = 0
    loadDetail(newItemId)
  } else if (!newVisible) {
    detail.value = null
  }
})

const handleClose = () => {
  emit('close')
}

const prevImage = () => {
  if (!imageUrls.value.length) return
  currentImageIndex.value = (currentImageIndex.value - 1 + imageUrls.value.length) % imageUrls.value.length
}

const nextImage = () => {
  if (!imageUrls.value.length) return
  currentImageIndex.value = (currentImageIndex.value + 1) % imageUrls.value.length
}

const openImagePreview = () => {
  if (!imageUrls.value.length) return
  showImagePreview.value = true
}

const submitReview = async (reviewStatus: number) => {
  if (!detail.value || isSubmitting.value) return

  isSubmitting.value = true
  submittingAction.value = reviewStatus === 2 ? 'confirm' : 'reject'

  try {
    const body = {
      id: detail.value.id,
      reviewStatus,
      rootCause: editRootCause.value,
      grade: editGrade.value,
      subject: editSubject.value,
    }
    const response = await apiFetch('/api/mistake/review-item', {
      method: 'POST',
      headers: { 'Content-Type': 'application/json' },
      body: JSON.stringify(body),
    })
    const result = await response.json()
    if (result.success) {
      showToast(reviewStatus === 2 ? '已确认' : '已驳回', 'success')
      emit('reviewed')
      emit('close')
    } else {
      showToast(result.message || '操作失败', 'warning')
    }
  } catch (e) {
    console.error('Failed to submit review action:', e)
    showToast('操作失败，请重试', 'warning')
  } finally {
    isSubmitting.value = false
    submittingAction.value = null
  }
}

const handleConfirm = () => submitReview(2)
const handleReject = () => submitReview(3)
</script>

<style scoped>
:deep(.drawer-container.review-detail-drawer) {
  max-height: 85vh;
}

:deep(.drawer-container.review-detail-drawer .drawer-header) {
  padding: 12px 12px 0;
}

:deep(.drawer-container.review-detail-drawer .drawer-handle) {
  margin-bottom: 0;
  border-radius: 100px;
}

:deep(.drawer-container.review-detail-drawer .drawer-body) {
  padding: 12px 20px max(20px, env(safe-area-inset-bottom));
}

@media (min-width: 768px) {
  :deep(.drawer-container.review-detail-drawer) {
    border-radius: var(--radius-xl);
    max-height: 90vh;
  }
  :deep(.drawer-container.review-detail-drawer .drawer-handle) {
    display: none;
  }
}

@media (min-width: 1024px) {
  :deep(.drawer-overlay) {
    padding: 24px;
  }
  :deep(.drawer-container.review-detail-drawer) {
    max-width: 1100px;
  }
  :deep(.drawer-container.review-detail-drawer .drawer-header) {
    padding: 12px 12px 0;
  }
  :deep(.drawer-container.review-detail-drawer .drawer-body) {
    padding: 0 20px 20px;
  }
}

.detail-loading {
  display: flex;
  flex-direction: column;
  align-items: center;
  justify-content: center;
  padding: 48px 20px;
  gap: 12px;
  color: var(--color-text-muted);
  font-size: 13px;
}

.detail-main {
  display: flex;
  flex-direction: column;
}

@media (min-width: 1024px) {
  .detail-main {
    flex-direction: row;
    height: 90vh;
    max-height: 800px;
  }
}

/* Image section */
.detail-image-section {
  display: flex;
  flex-direction: column;
  background: linear-gradient(180deg, var(--color-surface-subtle) 0%, var(--color-surface) 100%);
  border-radius: var(--radius-lg);
  padding: 16px;
  margin-bottom: 16px;
}

@media (min-width: 1024px) {
  .detail-image-section {
    flex: 1.4;
    background: var(--color-surface-subtle);
    justify-content: center;
    padding: 32px;
    min-height: 0;
    margin-bottom: 0;
    border-radius: 0;
  }
}

.detail-image-wrapper {
  width: 100%;
  border-radius: var(--radius-lg);
  overflow: hidden;
  background: var(--color-surface);
  margin-bottom: 16px;
  position: relative;
}

@media (min-width: 1024px) {
  .detail-image-wrapper {
    border-radius: var(--radius-xl);
    margin-bottom: 20px;
    max-height: calc(90vh - 140px);
    display: flex;
    align-items: center;
    justify-content: center;
  }
}

.detail-image-wrapper img {
  width: 100%;
  height: auto;
  display: block;
  cursor: zoom-in;
  transition: transform 0.3s var(--ease-out-quart);
}

@media (min-width: 1024px) {
  .detail-image-wrapper img {
    max-height: calc(90vh - 140px);
    width: auto;
    max-width: 100%;
    object-fit: contain;
  }
}

.detail-image-wrapper:hover img {
  transform: scale(1.02);
}

@media (min-width: 1024px) {
  .detail-image-wrapper:hover img {
    transform: scale(1.01);
  }
}

.image-zoom-btn {
  position: absolute;
  top: 12px;
  right: 12px;
  width: 32px;
  height: 32px;
  border-radius: 50%;
  background: color-mix(in srgb, var(--color-brand) 75%, transparent);
  backdrop-filter: blur(6px);
  border: 1.5px solid color-mix(in srgb, var(--color-surface-elevated) 30%, transparent);
  color: var(--color-surface-elevated);
  cursor: pointer;
  display: flex;
  align-items: center;
  justify-content: center;
  opacity: 0;
  transition: all 0.2s var(--ease-out-quart);
  z-index: 5;
}

.detail-image-wrapper:hover .image-zoom-btn {
  opacity: 1;
}

@media (hover: none) {
  .image-zoom-btn {
    opacity: 1;
  }
}

.image-zoom-btn:hover {
  background: color-mix(in srgb, var(--color-brand-light) 90%, transparent);
  transform: scale(1.1);
}

.image-nav-overlay {
  position: absolute;
  bottom: 12px;
  left: 50%;
  transform: translateX(-50%);
  display: flex;
  align-items: center;
  gap: 12px;
  padding: 6px 14px;
  background: color-mix(in srgb, var(--color-brand) 70%, transparent);
  backdrop-filter: blur(8px);
  border-radius: 100px;
}

.nav-btn {
  width: 32px;
  height: 32px;
  border: none;
  background: color-mix(in srgb, var(--color-surface-elevated) 20%, transparent);
  border-radius: 50%;
  cursor: pointer;
  display: flex;
  align-items: center;
  justify-content: center;
  color: var(--color-surface-elevated);
  transition: all 0.2s var(--ease-out-quart);
}

.nav-btn:hover {
  background: color-mix(in srgb, var(--color-surface-elevated) 35%, transparent);
}

.image-counter {
  font-size: 13px;
  color: var(--color-surface-elevated);
  font-weight: 500;
  min-width: 40px;
  text-align: center;
}

.thumbnail-strip {
  display: flex;
  gap: 8px;
  padding: 12px 4px;
  overflow-x: auto;
  -webkit-overflow-scrolling: touch;
  scrollbar-width: none;
}

.thumbnail-strip::-webkit-scrollbar {
  display: none;
}

@media (min-width: 1024px) {
  .thumbnail-strip {
    justify-content: center;
    padding: 8px 0 0;
  }
}

.thumbnail-item {
  width: 64px;
  height: 64px;
  border-radius: var(--radius-md);
  flex-shrink: 0;
  cursor: pointer;
  border: 2px solid transparent;
  transition: all 0.2s var(--ease-out-quart);
  opacity: 0.6;
  overflow: hidden;
}

.thumbnail-item:hover {
  opacity: 0.85;
}

.thumbnail-item.active {
  border-color: var(--color-brand);
  opacity: 1;
  box-shadow: 0 0 0 3px color-mix(in srgb, var(--color-brand) 10%, transparent);
}

.thumbnail-item img {
  width: 100%;
  height: 100%;
  object-fit: cover;
  border-radius: inherit;
}

/* Info section */
.detail-info {
  padding: 0 4px;
}

@media (min-width: 1024px) {
  .detail-info {
    flex: 1;
    padding: 40px;
    display: flex;
    flex-direction: column;
    justify-content: center;
    overflow-y: auto;
    scrollbar-width: thin;
    scrollbar-color: color-mix(in srgb, var(--color-border) 60%, transparent) transparent;
  }
}

.detail-info::-webkit-scrollbar {
  width: 6px;
}

.detail-info::-webkit-scrollbar-track {
  background: transparent;
}

.detail-info::-webkit-scrollbar-thumb {
  background: color-mix(in srgb, var(--color-border) 60%, transparent);
  border-radius: 3px;
}

.detail-header {
  display: flex;
  align-items: center;
  justify-content: space-between;
  margin-bottom: 16px;
  flex-wrap: wrap;
  gap: 8px;
}

.detail-time {
  font-size: 13px;
  color: var(--color-text-muted);
}

/* Editable metadata */
.detail-meta-edit {
  display: grid;
  grid-template-columns: repeat(2, 1fr);
  gap: 12px;
  margin-bottom: 16px;
}

.meta-edit-item {
  display: flex;
  flex-direction: column;
  gap: 6px;
}

.meta-edit-label {
  font-size: 11px;
  color: var(--color-text-muted);
  font-weight: 500;
}

.meta-edit-select {
  padding: 10px 12px;
  border: 1px solid var(--color-border);
  border-radius: 10px;
  background: var(--color-surface);
  font-size: 13px;
  font-weight: 600;
  color: var(--color-text-primary);
  cursor: pointer;
  transition: all 0.2s var(--ease-out-quart);
  appearance: auto;
}

.meta-edit-select:hover {
  border-color: var(--color-border-hover);
}

.meta-edit-select:focus {
  outline: none;
  border-color: var(--color-brand);
  box-shadow: 0 0 0 3px color-mix(in srgb, var(--color-brand) 6%, transparent);
}

/* Root cause section */
.root-cause-section {
  display: flex;
  flex-direction: column;
  gap: 8px;
  margin-bottom: 24px;
}

.root-cause-label {
  display: flex;
  align-items: center;
  gap: 6px;
  font-size: 13px;
  font-weight: 600;
  color: var(--color-text-primary);
}

.root-cause-label svg {
  color: var(--color-text-muted);
}

.root-cause-textarea {
  width: 100%;
  padding: 12px;
  border: 1px solid var(--color-border);
  border-radius: var(--radius-md);
  background: var(--color-surface);
  font-size: 14px;
  color: var(--color-text-primary);
  line-height: 1.6;
  resize: vertical;
  min-height: 80px;
  transition: all 0.2s var(--ease-out-quart);
  font-family: inherit;
}

.root-cause-textarea:hover {
  border-color: var(--color-border-hover);
}

.root-cause-textarea:focus {
  outline: none;
  border-color: var(--color-brand);
  box-shadow: 0 0 0 3px color-mix(in srgb, var(--color-brand) 6%, transparent);
}

.root-cause-textarea::placeholder {
  color: var(--color-text-muted);
}

/* Action buttons */
.review-actions {
  display: flex;
  gap: 12px;
  padding-top: 16px;
  border-top: 1px solid var(--color-border-subtle);
}

.action-btn {
  flex: 1;
  display: flex;
  align-items: center;
  justify-content: center;
  gap: 8px;
  height: 48px;
  border: none;
  border-radius: var(--radius-md);
  font-size: 15px;
  font-weight: 600;
  cursor: pointer;
  transition: all 0.2s var(--ease-out-quart);
  -webkit-tap-highlight-color: transparent;
}

.action-btn:active:not(:disabled) {
  transform: scale(0.97);
}

.action-btn:disabled {
  opacity: 0.5;
  cursor: not-allowed;
}

.reject-btn {
  background: var(--color-accent-red-bg);
  color: var(--color-accent-red);
  border: 1px solid var(--color-accent-red-border);
}

.reject-btn:hover:not(:disabled) {
  background: color-mix(in srgb, var(--color-accent-red-bg) 80%, var(--color-surface-elevated));
  border-color: color-mix(in srgb, var(--color-accent-red-border) 80%, var(--color-surface-elevated));
}

.confirm-btn {
  background: var(--color-brand);
  color: var(--color-surface-elevated);
  box-shadow: 0 1px 2px color-mix(in srgb, var(--color-brand) 8%, transparent);
}

.confirm-btn:hover:not(:disabled) {
  background: var(--color-brand-light);
  transform: translateY(-1px);
  box-shadow: var(--shadow-hover);
}

@media (max-width: 480px) {
  .action-btn {
    height: 44px;
    font-size: 14px;
  }
}
</style>
