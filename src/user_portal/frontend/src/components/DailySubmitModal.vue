<template>
  <BaseDrawer :visible="visible" max-width="560px" drawer-class="daily-submit-drawer" @close="handleClose">
    <template #header>
      <CloseButton variant="floating" @click="handleClose" />
    </template>

    <div class="modal-title-section">
      <h2 class="modal-title">每日打卡</h2>
      <p class="modal-subtitle">{{ formatDate(date) }}</p>
    </div>

    <!-- Image upload (single) -->
    <div class="form-section">
      <div class="section-label">
        <span>签到图片 <span class="required-mark">*</span></span>
      </div>

      <div class="upload-area">
        <div v-if="imageItem" class="preview-single">
          <img :src="imageItem.previewUrl" alt="预览" />
          <button v-if="imageItem.status === 'uploading'" class="upload-status uploading">上传中...</button>
          <button v-else-if="imageItem.status === 'error'" class="upload-status error" @click="retryUpload">重试</button>
          <button class="remove-btn" @click="removeImage">×</button>
        </div>
        <button
          v-else
          class="add-btn"
          :disabled="isUploading"
          @click="triggerFileInput"
        >
          <svg width="24" height="24" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.5" stroke-linecap="round" stroke-linejoin="round">
            <path d="M21 15v4a2 2 0 0 1-2 2H5a2 2 0 0 1-2-2v-4"/>
            <polyline points="17 8 12 3 7 8"/>
            <line x1="12" y1="3" x2="12" y2="15"/>
          </svg>
          <span>上传签到图片</span>
        </button>
        <input ref="fileInputRef" type="file" accept="image/*" class="file-input" @change="handleFileChange" />
      </div>
    </div>

    <!-- Comments (optional, but backend DTO has no comments field — kept for future) -->
    <div class="form-section">
      <div class="section-label">
        <span>备注（可选）</span>
      </div>
      <textarea
        v-model="comments"
        class="comments-input"
        placeholder="补充说明..."
        rows="2"
        maxlength="500"
      ></textarea>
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

interface ImageItem {
  file: File
  previewUrl: string
  ossPath: string | null
  status: 'uploading' | 'done' | 'error'
}

const fileInputRef = ref<HTMLInputElement | null>(null)
const imageItem = ref<ImageItem | null>(null)
const comments = ref('')
const isUploading = ref(false)
const isSubmitting = ref(false)
const objectUrls = ref<string[]>([])

const canSubmit = computed(() => {
  return imageItem.value?.ossPath !== null && imageItem.value?.status === 'done'
})

// Reset when modal opens
watch(() => props.visible, (val) => {
  if (val) {
    comments.value = ''
    resetImage()
  }
})

onBeforeUnmount(() => {
  objectUrls.value.forEach(url => URL.revokeObjectURL(url))
})

const resetImage = () => {
  if (imageItem.value) {
    const urlIdx = objectUrls.value.indexOf(imageItem.value.previewUrl)
    if (urlIdx !== -1) {
      URL.revokeObjectURL(imageItem.value.previewUrl)
      objectUrls.value.splice(urlIdx, 1)
    }
  }
  imageItem.value = null
}

const formatDate = (dateStr: string): string => {
  if (!dateStr) return ''
  const parts = dateStr.split('-')
  if (parts.length !== 3) return dateStr
  return `${parts[1]}月${parts[2]}日`
}

const triggerFileInput = () => {
  fileInputRef.value?.click()
}

const handleFileChange = async (e: Event) => {
  const input = e.target as HTMLInputElement
  const file = Array.from(input.files || []).find(f => f.type.startsWith('image/'))
  input.value = ''
  if (!file) return

  resetImage()

  const previewUrl = URL.createObjectURL(file)
  objectUrls.value.push(previewUrl)
  imageItem.value = { file, previewUrl, ossPath: null, status: 'uploading' }
  await uploadSingleImage(imageItem.value)
}

const uploadSingleImage = async (item: ImageItem) => {
  isUploading.value = true
  try {
    const formData = new FormData()
    formData.append('image', item.file)

    const response = await apiFetch('/api/image/upload-part', {
      method: 'POST',
      body: formData,
    })

    if (!response.ok) {
      item.status = 'error'
      showToast('图片上传失败', 'warning')
      return
    }

    const result = await response.json()
    item.ossPath = result.ossPath
    item.status = 'done'
  } catch {
    item.status = 'error'
    showToast('图片上传失败，请重试', 'warning')
  } finally {
    isUploading.value = false
  }
}

const retryUpload = async () => {
  if (!imageItem.value) return
  imageItem.value.status = 'uploading'
  imageItem.value.ossPath = null
  await uploadSingleImage(imageItem.value)
}

const removeImage = () => {
  resetImage()
}

const handleClose = () => {
  emit('close')
}

const handleSubmit = async () => {
  if (!canSubmit.value || isSubmitting.value || !imageItem.value?.ossPath) return

  isSubmitting.value = true
  try {
    const result = await dailySubmit(props.homeworkId, {
      date: props.date,
      imagePaths: [imageItem.value.ossPath],
      comments: comments.value.trim() || undefined,
    })

    if (result.success) {
      showToast('签到成功', 'success')
      emit('submitted')
      emit('close')
    } else {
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
  margin-bottom: 8px;
}

.required-mark {
  color: var(--color-accent-red);
}

.preview-single {
  position: relative;
  width: 100%;
  max-width: 200px;
  aspect-ratio: 1;
  border-radius: var(--radius-md);
  overflow: hidden;
  border: 1px solid var(--color-border);
}

.preview-single img {
  width: 100%;
  height: 100%;
  object-fit: cover;
}

.upload-status {
  position: absolute;
  inset: 0;
  display: flex;
  align-items: center;
  justify-content: center;
  background: rgba(0, 0, 0, 0.5);
  color: var(--color-surface-elevated);
  font-size: 12px;
  border: none;
  cursor: pointer;
}

.upload-status.error {
  background: rgba(220, 38, 38, 0.7);
}

.remove-btn {
  position: absolute;
  top: 4px;
  right: 4px;
  width: 24px;
  height: 24px;
  border-radius: 50%;
  background: rgba(0, 0, 0, 0.6);
  color: var(--color-surface-elevated);
  border: none;
  cursor: pointer;
  display: flex;
  align-items: center;
  justify-content: center;
  font-size: 16px;
  line-height: 1;
}

.add-btn {
  width: 100%;
  max-width: 200px;
  aspect-ratio: 1;
  border: 1.5px dashed var(--color-border-hover);
  border-radius: var(--radius-md);
  background: var(--color-surface);
  display: flex;
  flex-direction: column;
  align-items: center;
  justify-content: center;
  gap: 6px;
  cursor: pointer;
  color: var(--color-text-muted);
  transition: all 0.2s var(--ease-out-quart);
  font-size: 12px;
}

.add-btn:hover:not(:disabled) {
  border-color: var(--color-brand);
  color: var(--color-brand);
  background: var(--color-surface-subtle);
}

.add-btn:disabled {
  opacity: 0.5;
  cursor: not-allowed;
}

.file-input {
  display: none;
}

.comments-input {
  width: 100%;
  padding: 10px 12px;
  border: 1px solid var(--color-border);
  border-radius: var(--radius-sm);
  background: var(--color-surface);
  color: var(--color-text-primary);
  font-size: 14px;
  resize: vertical;
  font-family: inherit;
  min-height: 50px;
}

.comments-input:focus {
  outline: none;
  border-color: var(--color-brand);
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
