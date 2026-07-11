<template>
  <BaseDrawer :visible="visible" max-width="560px" drawer-class="submit-modal-drawer" @close="handleClose">
    <template #header>
      <CloseButton variant="floating" @click="handleClose" />
    </template>

    <div class="modal-title-section">
      <h2 class="modal-title">提交作业</h2>
      <p class="modal-subtitle">{{ homework?.title || '上传图片和备注' }}</p>
    </div>

    <!-- Image upload -->
    <div class="form-section">
      <div class="section-label">
        <span>作业图片</span>
        <span class="section-hint">{{ uploadedPaths.length }}/9 张</span>
      </div>

      <div class="upload-area">
        <div class="preview-grid">
          <div v-for="(img, idx) in imageList" :key="idx" class="preview-item">
            <img :src="img.previewUrl" alt="预览" />
            <button v-if="img.status === 'uploading'" class="upload-status uploading">...</button>
            <button v-else-if="img.status === 'error'" class="upload-status error" @click="retryUpload(idx)">重试</button>
            <button class="remove-btn" @click="removeImage(idx)">×</button>
          </div>
          <button
            v-if="imageList.length < 9"
            class="add-btn"
            :disabled="isUploading"
            @click="triggerFileInput"
          >
            <svg width="24" height="24" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.5" stroke-linecap="round" stroke-linejoin="round">
              <path d="M21 15v4a2 2 0 0 1-2 2H5a2 2 0 0 1-2-2v-4"/>
              <polyline points="17 8 12 3 7 8"/>
              <line x1="12" y1="3" x2="12" y2="15"/>
            </svg>
            <span>添加图片</span>
          </button>
        </div>
        <input ref="fileInputRef" type="file" accept="image/*" multiple class="file-input" @change="handleFileChange" />
      </div>
    </div>

    <!-- Comments -->
    <div class="form-section">
      <div class="section-label">
        <span>备注（可选）</span>
      </div>
      <textarea
        v-model="comments"
        class="comments-input"
        placeholder="补充说明..."
        rows="3"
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
        <span>{{ isSubmitting ? '提交中...' : '提交作业' }}</span>
      </button>
    </div>
  </BaseDrawer>
</template>

<script setup lang="ts">
import { ref, computed, watch, onBeforeUnmount } from 'vue'
import { useAuth } from '@/composables/useAuth'
import { useHomework, type HomeworkView } from '@/composables/useHomework'
import { useToast } from '@shared/composables/useToast'
import BaseDrawer from '@shared/components/data/BaseDrawer.vue'
import CloseButton from '@shared/components/common/CloseButton.vue'

const props = defineProps<{
  visible: boolean
  homework: HomeworkView | null
}>()

const emit = defineEmits<{
  close: []
  submitted: []
}>()

const { apiFetch } = useAuth()
const { submitHomework } = useHomework()
const { showToast } = useToast()

interface ImageItem {
  file: File
  previewUrl: string
  ossPath: string | null
  status: 'uploading' | 'done' | 'error'
}

const MAX_COUNT = 9
const fileInputRef = ref<HTMLInputElement | null>(null)
const imageList = ref<ImageItem[]>([])
const comments = ref('')
const isUploading = ref(false)
const isSubmitting = ref(false)
const objectUrls = ref<string[]>([])

const uploadedPaths = computed(() => imageList.value.filter(i => i.ossPath).map(i => i.ossPath!))

const canSubmit = computed(() => {
  return uploadedPaths.value.length > 0 || comments.value.trim().length > 0
})

// Reset when modal opens
watch(() => props.visible, (val) => {
  if (val) {
    comments.value = ''
    resetImages()
  }
})

onBeforeUnmount(() => {
  objectUrls.value.forEach(url => URL.revokeObjectURL(url))
})

const resetImages = () => {
  objectUrls.value.forEach(url => URL.revokeObjectURL(url))
  objectUrls.value = []
  imageList.value = []
}

const triggerFileInput = () => {
  fileInputRef.value?.click()
}

const handleFileChange = async (e: Event) => {
  const input = e.target as HTMLInputElement
  const files = Array.from(input.files || []).filter(f => f.type.startsWith('image/'))
  input.value = ''
  if (files.length === 0) return

  const remaining = MAX_COUNT - imageList.value.length
  if (remaining <= 0) {
    showToast(`最多上传 ${MAX_COUNT} 张图片`, 'warning')
    return
  }

  const filesToProcess = files.slice(0, remaining)
  if (files.length > remaining) {
    showToast(`仅添加前 ${remaining} 张，已达上限`, 'warning')
  }

  for (const file of filesToProcess) {
    const previewUrl = URL.createObjectURL(file)
    objectUrls.value.push(previewUrl)
    const item: ImageItem = { file, previewUrl, ossPath: null, status: 'uploading' }
    imageList.value.push(item)
    await uploadSingleImage(item)
  }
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

const retryUpload = async (idx: number) => {
  const item = imageList.value[idx]
  if (!item) return
  item.status = 'uploading'
  item.ossPath = null
  await uploadSingleImage(item)
}

const removeImage = (idx: number) => {
  const item = imageList.value[idx]
  if (item) {
    const urlIdx = objectUrls.value.indexOf(item.previewUrl)
    if (urlIdx !== -1) {
      URL.revokeObjectURL(item.previewUrl)
      objectUrls.value.splice(urlIdx, 1)
    }
  }
  imageList.value.splice(idx, 1)
}

const handleClose = () => {
  emit('close')
}

const handleSubmit = async () => {
  if (!canSubmit.value || isSubmitting.value || !props.homework) return

  // Ensure all images are uploaded
  const pendingImages = imageList.value.filter(i => i.status === 'uploading')
  if (pendingImages.length > 0) {
    showToast('请等待图片上传完成', 'warning')
    return
  }

  const errorImages = imageList.value.filter(i => i.status === 'error')
  if (errorImages.length > 0) {
    showToast('有图片上传失败，请移除或重试', 'warning')
    return
  }

  isSubmitting.value = true
  try {
    const result = await submitHomework(props.homework.id, {
      imagePaths: uploadedPaths.value,
      comments: comments.value.trim() || undefined,
    })

    if (result.success) {
      showToast('提交成功', 'success')
      emit('submitted')
      emit('close')
    } else {
      showToast(result.message || '提交失败', 'warning')
    }
  } catch {
    showToast('提交失败，请稍后重试', 'warning')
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

.section-hint {
  font-size: 12px;
  color: var(--color-text-muted);
}

.preview-grid {
  display: grid;
  grid-template-columns: repeat(auto-fill, minmax(80px, 1fr));
  gap: 8px;
}

.preview-item {
  position: relative;
  aspect-ratio: 1;
  border-radius: var(--radius-sm);
  overflow: hidden;
  border: 1px solid var(--color-border);
}

.preview-item img {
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
  top: 2px;
  right: 2px;
  width: 20px;
  height: 20px;
  border-radius: 50%;
  background: rgba(0, 0, 0, 0.6);
  color: var(--color-surface-elevated);
  border: none;
  cursor: pointer;
  display: flex;
  align-items: center;
  justify-content: center;
  font-size: 14px;
  line-height: 1;
}

.add-btn {
  aspect-ratio: 1;
  border: 1.5px dashed var(--color-border-hover);
  border-radius: var(--radius-sm);
  background: var(--color-surface);
  display: flex;
  flex-direction: column;
  align-items: center;
  justify-content: center;
  gap: 4px;
  cursor: pointer;
  color: var(--color-text-muted);
  transition: all 0.2s var(--ease-out-quart);
  font-size: 11px;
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
  min-height: 60px;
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
