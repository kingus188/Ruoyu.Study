<template>
  <BaseDrawer :visible="visible" max-width="560px" drawer-class="daily-submit-drawer" @close="handleClose">
    <template #header>
      <CloseButton variant="floating" @click="handleClose" />
    </template>

    <div class="modal-title-section">
      <h2 class="modal-title">每日打卡</h2>
      <p class="modal-subtitle">{{ formatDate(date) }}</p>
    </div>

    <!-- Image upload (multi) -->
    <div class="form-section">
      <div class="section-label">
        <span>签到图片 <span class="required-mark">*</span></span>
        <span class="count-hint">{{ imageList.length }}/{{ MAX_COUNT }}</span>
      </div>

      <div class="upload-actions-row">
        <button
          class="upload-source-btn"
          :disabled="imageList.length >= MAX_COUNT || isUploading"
          @click="cameraInputRef?.click()"
        >
          <svg width="20" height="20" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.5" stroke-linecap="round" stroke-linejoin="round">
            <path d="M23 19a2 2 0 0 1-2 2H3a2 2 0 0 1-2-2V8a2 2 0 0 1 2-2h4l2-3h6l2 3h4a2 2 0 0 1 2 2z"/>
            <circle cx="12" cy="13" r="4"/>
          </svg>
          <span>拍照</span>
        </button>
        <button
          class="upload-source-btn"
          :disabled="imageList.length >= MAX_COUNT || isUploading"
          @click="albumInputRef?.click()"
        >
          <svg width="20" height="20" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.5" stroke-linecap="round" stroke-linejoin="round">
            <rect x="3" y="3" width="18" height="18" rx="2" ry="2"/>
            <circle cx="8.5" cy="8.5" r="1.5"/>
            <polyline points="21 15 16 10 5 21"/>
          </svg>
          <span>相册</span>
        </button>
      </div>

      <input
        ref="cameraInputRef"
        type="file"
        accept="image/*"
        capture="environment"
        class="file-input"
        @change="handleFileChange"
      />
      <input
        ref="albumInputRef"
        type="file"
        accept="image/*"
        multiple
        class="file-input"
        @change="handleFileChange"
      />

      <div class="preview-wrapper">
        <PreviewGrid
          :image-list="imageList"
          :max-count="MAX_COUNT"
          @remove="removeImage"
          @add-more="albumInputRef?.click()"
          @limit-reached="showLimitToast"
        />
      </div>
    </div>

    <!-- Submit -->
    <div class="submit-section">
      <button
        class="submit-btn"
        :disabled="!canSubmit || isSubmitting"
        @click="handleSubmit"
      >
        <span v-if="isSubmitting" class="btn-spinner"></span>
        <span>{{ isSubmitting ? '签到中...' : '签到' }}</span>
      </button>
    </div>
  </BaseDrawer>
</template>

<script setup lang="ts">
import { ref, computed, watch, onBeforeUnmount } from 'vue'
import { useAuth } from '@/composables/useAuth'
import { useHomework } from '@/composables/useHomework'
import { useToast } from '@shared/composables/useToast'
import BaseDrawer from '@shared/components/data/BaseDrawer.vue'
import CloseButton from '@shared/components/common/CloseButton.vue'
import PreviewGrid from '@/components/PreviewGrid.vue'
import type { ImageItem } from '@/components/PreviewGrid.vue'

interface DailyImageItem extends ImageItem {
  partId: string | null
}

const props = defineProps<{
  visible: boolean
  homeworkId: string
  date: string
}>()

const emit = defineEmits<{
  close: []
  submitted: []
}>()

const { apiFetch } = useAuth()
const { dailySubmit } = useHomework()
const { showToast } = useToast()

const MAX_COUNT = 9

const cameraInputRef = ref<HTMLInputElement | null>(null)
const albumInputRef = ref<HTMLInputElement | null>(null)
const imageList = ref<DailyImageItem[]>([])
const isUploading = ref(false)
const isSubmitting = ref(false)
const objectUrls = ref<string[]>([])

const canSubmit = computed(() => {
  return imageList.value.length > 0 && imageList.value.every(item => item.status === 'success')
})

// Reset when modal opens
watch(() => props.visible, (val) => {
  if (val) {
    resetImages()
  }
})

onBeforeUnmount(() => {
  objectUrls.value.forEach(url => URL.revokeObjectURL(url))
})

const generateId = () => Math.random().toString(36).slice(2, 10)

const resetImages = () => {
  objectUrls.value.forEach(url => URL.revokeObjectURL(url))
  objectUrls.value = []
  imageList.value = []
}

const formatDate = (dateStr: string): string => {
  if (!dateStr) return ''
  const parts = dateStr.split('-')
  if (parts.length !== 3) return dateStr
  return `${parts[1]}月${parts[2]}日`
}

const showLimitToast = () => {
  showToast(`最多只能上传 ${MAX_COUNT} 张图片`, 'warning', 3000)
}

const handleFileChange = (e: Event) => {
  const input = e.target as HTMLInputElement
  const files = Array.from(input.files || []).filter(f => f.type.startsWith('image/'))
  input.value = ''
  if (files.length === 0) return

  const remainingSlots = MAX_COUNT - imageList.value.length
  if (remainingSlots <= 0) {
    showLimitToast()
    return
  }

  const filesToAdd = files.slice(0, remainingSlots)
  const skippedCount = files.length - filesToAdd.length
  if (skippedCount > 0) {
    showToast(`已达到 ${MAX_COUNT} 张上限，仅添加 ${filesToAdd.length} 张`, 'warning', 3000)
  }

  for (const file of filesToAdd) {
    const previewUrl = URL.createObjectURL(file)
    objectUrls.value.push(previewUrl)
    imageList.value.push({
      id: generateId(),
      file,
      previewUrl,
      partId: null,
      status: 'pending',
      progress: 0,
      hash: null,
      duplicateHint: '',
    })
  }

  uploadPendingImages()
}

const uploadPendingImages = async () => {
  if (isUploading.value) return

  const pendingItems = imageList.value.filter(item => item.status === 'pending')
  if (pendingItems.length === 0) return

  isUploading.value = true
  try {
    for (const item of pendingItems) {
      item.status = 'uploading'
      const formData = new FormData()
      formData.append('image', item.file)

      const response = await apiFetch('/api/image/upload-part', {
        method: 'POST',
        body: formData,
      })

      if (!response.ok) {
        item.status = 'error'
        showToast('图片上传失败', 'warning')
        continue
      }

      const result = await response.json()
      if (!result.partId) {
        item.status = 'error'
        showToast('图片上传失败', 'warning')
        continue
      }
      item.partId = result.partId
      item.status = 'success'
    }
  } catch {
    for (const item of pendingItems) {
      if (item.status === 'uploading') {
        item.status = 'error'
      }
    }
    showToast('图片上传失败，请重试', 'warning')
  } finally {
    isUploading.value = false
  }
}

const restageImagesForRetry = () => {
  for (const item of imageList.value) {
    item.partId = null
    item.status = 'pending'
  }
  uploadPendingImages()
}

const removeImage = (index: number) => {
  const item = imageList.value[index]
  if (item) {
    const urlIdx = objectUrls.value.indexOf(item.previewUrl)
    if (urlIdx !== -1) {
      URL.revokeObjectURL(item.previewUrl)
      objectUrls.value.splice(urlIdx, 1)
    }
  }
  imageList.value.splice(index, 1)
}

const handleClose = () => {
  emit('close')
}

const timezoneOffsetMinutes = () => {
  // getTimezoneOffset returns minutes west of UTC; negate to get UTC offset (east positive).
  return -new Date().getTimezoneOffset()
}

const handleSubmit = async () => {
  if (!canSubmit.value || isSubmitting.value) return

  const partIds = imageList.value.map(item => item.partId).filter((partId): partId is string => !!partId)
  if (partIds.length === 0) return

  isSubmitting.value = true
  try {
    const result = await dailySubmit(props.homeworkId, {
      date: props.date,
      partIds,
      timezoneOffsetMinutes: timezoneOffsetMinutes(),
    })

    if (result.success) {
      showToast('签到成功', 'success')
      emit('submitted')
      emit('close')
    } else {
      // A failed submission may already have consumed the staged copies; stage the images again.
      restageImagesForRetry()
      showToast(result.message || '签到失败', 'warning')
    }
  } catch {
    showToast('签到失败，请稍后重试', 'warning')
  } finally {
    isSubmitting.value = false
  }
}
</script>

<style scoped>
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

.form-section {
  margin-bottom: 16px;
}

.section-label {
  display: flex;
  align-items: center;
  justify-content: space-between;
  font-size: 13px;
  font-weight: 500;
  color: var(--color-text-secondary);
  margin-bottom: 10px;
}

.count-hint {
  font-size: 12px;
  color: var(--color-text-muted);
  font-weight: 400;
}

.required-mark {
  color: var(--color-accent-red);
}

.upload-actions-row {
  display: flex;
  gap: 12px;
  margin-bottom: 12px;
}

.upload-source-btn {
  flex: 1;
  display: flex;
  align-items: center;
  justify-content: center;
  gap: 6px;
  padding: 12px;
  border: 1.5px dashed var(--color-border-hover);
  border-radius: var(--radius-md);
  background: var(--color-surface);
  color: var(--color-text-secondary);
  font-size: 14px;
  font-weight: 500;
  cursor: pointer;
  transition: all 0.2s var(--ease-out-quart);
}

.upload-source-btn:hover:not(:disabled) {
  border-color: var(--color-brand);
  color: var(--color-brand);
  background: var(--color-surface-subtle);
}

.upload-source-btn:disabled {
  opacity: 0.5;
  cursor: not-allowed;
}

.upload-source-btn svg {
  stroke-linecap: round;
  stroke-linejoin: round;
}

.file-input {
  display: none;
}

.preview-wrapper {
  margin-top: 8px;
}

.submit-section {
  margin-top: 24px;
}

.submit-btn {
  width: 100%;
  padding: 12px 20px;
  border: none;
  background: var(--color-brand);
  color: var(--color-surface-elevated);
  border-radius: var(--radius-md);
  font-size: 15px;
  font-weight: 600;
  cursor: pointer;
  display: flex;
  align-items: center;
  justify-content: center;
  gap: 8px;
  transition: all 0.2s var(--ease-out-quart);
}

.submit-btn:hover:not(:disabled) {
  background: var(--color-brand-light);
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
</style>
