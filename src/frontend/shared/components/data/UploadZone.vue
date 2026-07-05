<template>
  <div class="upload-zone-wrapper">
    <div v-if="props.studentSelectionMode === 'manual-input' && !currentStudentId" class="upload-zone-prompt">
      <svg class="prompt-icon" viewBox="0 0 24 24" fill="none" stroke-width="1.5">
        <rect x="3" y="11" width="18" height="11" rx="2" ry="2"/>
        <path d="M7 11V7a5 5 0 0 1 10 0v4"/>
      </svg>
      <p class="prompt-text">请先在上方输入学生 ID</p>
    </div>
    <Transition v-else name="fade" mode="out-in">
      <div v-if="imageList.length === 0" class="upload-zone-empty">
        <div
          ref="uploadZoneRef"
          class="upload-zone"
          :class="{ dragging: isDragging }"
          @click="handleZoneClick"
          @dragover.prevent="handleDragOver"
          @dragleave="handleDragLeave"
          @drop.prevent="handleDrop"
          @mousemove="handleZoneMouseMove"
          @mouseleave="handleZoneMouseLeave"
        >
          <input
            ref="fileInputRef"
            type="file"
            accept="image/*"
            class="file-input"
            multiple
            @change="handleFileChange"
          />

          <div class="upload-content">
            <svg class="upload-icon" viewBox="0 0 24 24" fill="none" stroke-width="1.5">
              <path d="M21 15v4a2 2 0 0 1-2 2H5a2 2 0 0 1-2-2v-4"/>
              <polyline points="17 8 12 3 7 8"/>
              <line x1="12" y1="3" x2="12" y2="15"/>
            </svg>
            <div class="upload-text">
              点击上传或拍照
              <span class="upload-hint">最多 9 张</span>
              <span class="upload-hint desktop-only">支持 JPG、PNG 格式</span>
            </div>
          </div>
        </div>
      </div>

      <div v-else class="upload-preview-panel">
        <Transition name="success-state" mode="out-in">
          <UploadSuccess
            v-if="uploadedRecordId"
            key="success"
            :success-count="successCount"
            @reset="resetUpload"
            @view-list="goToRecordList"
          />

          <div v-else class="upload-active-state" key="active">
            <PreviewGrid
              :image-list="imageList"
              :max-count="MAX_COUNT"
              @remove="removeImage"
              @add-more="handleAddMore"
              @limit-reached="showLimitToast"
            />

            <div class="count-bar-wrapper">
              <div class="count-bar-track">
                <div class="count-bar-fill" :style="{ width: (imageList.length / MAX_COUNT * 100) + '%' }"></div>
              </div>
              <div class="count-bar-label">
                <span class="count-current">{{ imageList.length }}</span>
                <span class="count-separator">/</span>
                <span class="count-max">{{ MAX_COUNT }}</span>
                <span v-if="imageList.length >= MAX_COUNT" class="count-full-tag">已达上限</span>
              </div>
            </div>

            <div class="upload-actions">
              <div class="action-buttons">
                <button
                  class="btn-secondary"
                  :disabled="isDeleting"
                  @click="clearAll"
                >
                  {{ isDeleting ? '删除中...' : '清空' }}
                </button>
                <button
                  class="btn-primary"
                  :disabled="!canUpload || isUploading || hasDuplicates || isChecking"
                  @click="startUpload"
                >
                  {{ uploadButtonText }}
                </button>
              </div>
              <div v-if="hasDuplicates" class="duplicate-banner">
                <svg width="14" height="14" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2">
                  <circle cx="12" cy="12" r="10"/>
                  <line x1="12" y1="8" x2="12" y2="12"/>
                  <line x1="12" y1="16" x2="12.01" y2="16"/>
                </svg>
                <span>存在重复图片，请移除标记为「已存在」的图片后再上传</span>
              </div>
            </div>
          </div>
        </Transition>
      </div>
    </Transition>

    <input
      ref="addMoreInputRef"
      type="file"
      accept="image/*"
      class="file-input"
      multiple
      @change="handleFileChange"
    />
  </div>
</template>

<script setup lang="ts">
import { ref, watch, computed, onBeforeUnmount } from 'vue'
import { useAuth } from '@/composables/useAuth'
import { useStudentContext } from '@shared/composables/useStudentContext'
import { useToast } from '@shared/composables/useToast'
import { computeImageHashes } from '@/composables/useImageFingerprint'
import PreviewGrid from '@/components/PreviewGrid.vue'
import type { ImageItem } from '@/components/PreviewGrid.vue'
import UploadSuccess from '@/components/UploadSuccess.vue'

interface Props {
  studentSelectionMode?: 'selector' | 'manual-input'
}

const props = withDefaults(defineProps<Props>(), {
  studentSelectionMode: 'selector'
})

const emit = defineEmits<{
  'upload-success': []
  'need-select-student': []
  'view-record-list': []
}>()

const { isLoggedIn, showLoginDialog, showLogin, apiFetch } = useAuth()
const { currentStudentId, students } = useStudentContext()
const { showToast } = useToast()

const MAX_COUNT = 9
const fileInputRef = ref<HTMLInputElement | null>(null)
const addMoreInputRef = ref<HTMLInputElement | null>(null)
const uploadZoneRef = ref<HTMLElement | null>(null)
const isDragging = ref(false)

const pendingFileAction = ref<(() => void) | null>(null)
const pendingFiles = ref<File[]>([])

const imageList = ref<ImageItem[]>([])
const isUploading = ref(false)
const isChecking = ref(false)
const uploadedRecordId = ref<string | null>(null)
const isDeleting = ref(false)

const objectUrls = ref<string[]>([])

const canUpload = computed(() => {
  return imageList.value.length > 0 && imageList.value.some(item => item.status === 'pending') && !uploadedRecordId.value
})

const hasDuplicates = computed(() => {
  return imageList.value.some(item => item.status === 'duplicate')
})

const uploadButtonText = computed(() => {
  if (isChecking.value) return '校验中...'
  if (isUploading.value) return '上传中...'
  const pendingCount = imageList.value.filter(item => item.status === 'pending').length
  if (pendingCount === 0) return '已全部上传'
  return `上传 ${pendingCount} 张图片`
})

const successCount = computed(() => {
  return imageList.value.filter(item => item.status === 'success').length
})

watch(showLoginDialog, (newVal) => {
  if (!newVal && isLoggedIn.value && pendingFileAction.value) {
    pendingFileAction.value()
    pendingFileAction.value = null
  }
})

// selector 模式：监听 currentStudentId 变化触发 pendingFiles 处理
// manual-input 模式无此逻辑（用户手动输入 student ID 时不会触发 emit need-select-student）
watch(currentStudentId, (newId) => {
  if (props.studentSelectionMode !== 'selector') return
  if (newId && pendingFiles.value.length > 0) {
    const files = pendingFiles.value
    pendingFiles.value = []
    processFiles(files)
  }
})

onBeforeUnmount(() => {
  objectUrls.value.forEach(url => URL.revokeObjectURL(url))
})

const generateId = () => Math.random().toString(36).slice(2, 10)

const createImageItem = (file: File): ImageItem => {
  const previewUrl = URL.createObjectURL(file)
  objectUrls.value.push(previewUrl)
  return {
    id: generateId(),
    file,
    previewUrl,
    status: 'checking',
    progress: 0,
    hash: null,
    duplicateHint: '',
  }
}

const showLimitToast = () => {
  showToast(`最多只能上传 ${MAX_COUNT} 张图片，请先删除部分图片`, 'warning', 4000)
}

const handleZoneClick = () => {
  if (!isLoggedIn.value) {
    showLogin('upload')
    pendingFileAction.value = () => {
      fileInputRef.value?.click()
    }
  } else {
    fileInputRef.value?.click()
  }
}

const handleAddMore = () => {
  if (imageList.value.length >= MAX_COUNT) {
    showLimitToast()
    return
  }
  addMoreInputRef.value?.click()
}

const handleDragOver = () => {
  isDragging.value = true
}

const handleDragLeave = () => {
  isDragging.value = false
}

const handleZoneMouseMove = (e: MouseEvent) => {
  const zone = uploadZoneRef.value
  if (!zone) return
  const rect = zone.getBoundingClientRect()
  const x = ((e.clientX - rect.left) / rect.width) * 100
  const y = ((e.clientY - rect.top) / rect.height) * 100
  zone.style.setProperty('--mouse-x', `${x}%`)
  zone.style.setProperty('--mouse-y', `${y}%`)
}

const handleZoneMouseLeave = () => {
  const zone = uploadZoneRef.value
  if (!zone) return
  zone.style.setProperty('--mouse-x', '50%')
  zone.style.setProperty('--mouse-y', '50%')
}

const handleDrop = (e: DragEvent) => {
  isDragging.value = false
  const files = Array.from(e.dataTransfer!.files).filter(f => f.type.startsWith('image/'))
  if (files.length > 0) {
    if (!isLoggedIn.value) {
      showLogin('upload')
      pendingFileAction.value = () => {
        handleFiles(files)
      }
    } else {
      handleFiles(files)
    }
  }
}

const handleFileChange = (e: Event) => {
  const input = e.target as HTMLInputElement
  const files = Array.from(input.files || []).filter(f => f.type.startsWith('image/'))
  if (files.length > 0) {
    handleFiles(files)
  }
  input.value = ''
}

const handleFiles = async (files: FileList | File[]) => {
  const fileArray = Array.from(files)
  if (fileArray.length === 0) return

  // selector 模式：多学生且未选中时，暂存 pendingFiles 并通知外部打开选择器
  if (props.studentSelectionMode === 'selector') {
    if (students.value.length > 1 && !currentStudentId.value) {
      pendingFiles.value = fileArray
      emit('need-select-student')
      return
    }
  }

  await processFiles(fileArray)
}

const processFiles = async (files: File[]) => {
  const remainingSlots = MAX_COUNT - imageList.value.length
  if (remainingSlots <= 0) {
    showLimitToast()
    return
  }

  const filesToProcess = files.slice(0, remainingSlots)
  const skippedCount = files.length - filesToProcess.length

  if (skippedCount > 0) {
    if (imageList.value.length === 0) {
      showToast(`一次最多上传 ${MAX_COUNT} 张图片，已自动选取前 ${MAX_COUNT} 张`, 'warning', 4000)
    } else {
      showToast(`已达到 ${MAX_COUNT} 张上限，仅添加 ${filesToProcess.length} 张，跳过 ${skippedCount} 张`, 'warning', 4000)
    }
  } else {
    if (filesToProcess.length > 1) {
      showToast(`已添加 ${filesToProcess.length} 张图片`, 'success', 2000)
    }
  }

  const newItems = filesToProcess.map(createImageItem)
  imageList.value.push(...newItems)

  await checkDuplicates(newItems)
}

const findReactiveItem = (id: string): ImageItem | undefined => imageList.value.find(i => i.id === id)

const setItemsPending = (ids: string[]) => {
  for (const id of ids) {
    const ri = findReactiveItem(id)
    if (ri) ri.status = 'pending'
  }
}

const checkDuplicates = async (rawItems: ImageItem[]) => {
  const itemIds = rawItems.map(i => i.id)

  if (itemIds.length === 0) return

  if (!currentStudentId.value) {
    setItemsPending(itemIds)
    return
  }

  isChecking.value = true

  try {
    const files = rawItems.map(i => i.file)
    const hashes = await computeImageHashes(files)

    const seenHashes = new Map()
    const batchDuplicates = new Set()
    for (let i = 0; i < hashes.length; i++) {
      const h = hashes[i]
      if (seenHashes.has(h)) {
        batchDuplicates.add(i)
        const firstIdx = seenHashes.get(h)
        if (!batchDuplicates.has(firstIdx)) batchDuplicates.add(firstIdx)
      } else {
        seenHashes.set(h, i)
      }
    }

    const response = await apiFetch('/api/image/check-images', {
      method: 'POST',
      body: JSON.stringify({
        studentId: currentStudentId.value,
        imageHashes: hashes
      })
    })

    if (!response.ok) {
      setItemsPending(itemIds)
      return
    }

    const result = await response.json()
    const serverResults = result.results || []

    let dupCount = 0
    for (let i = 0; i < rawItems.length; i++) {
      const ri = findReactiveItem(rawItems[i].id)
      if (!ri) continue

      ri.hash = hashes[i]

      if (batchDuplicates.has(i)) {
        ri.status = 'duplicate'
        ri.duplicateHint = '同批次重复'
        dupCount++
        continue
      }

      const serverResult = serverResults[i]
      if (serverResult && serverResult.exists) {
        ri.status = 'duplicate'
        const createdAt = serverResult.createdAt
          ? new Date(serverResult.createdAt).toLocaleDateString('zh-CN')
          : ''
        ri.duplicateHint = createdAt ? `已存在于 ${createdAt}` : '已存在相同记录'
        dupCount++
      } else {
        ri.status = 'pending'
      }
    }

    if (dupCount > 0) {
      showToast(`${dupCount} 张图片已存在相同记录`, 'warning', 4000)
    }
  } catch (error) {
    setItemsPending(itemIds)
  } finally {
    isChecking.value = false
  }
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

const clearAll = async () => {
  objectUrls.value.forEach(url => URL.revokeObjectURL(url))
  objectUrls.value = []
  imageList.value = []
}

const resetUpload = () => {
  uploadedRecordId.value = null
  objectUrls.value.forEach(url => URL.revokeObjectURL(url))
  objectUrls.value = []
  imageList.value = []
}

const goToRecordList = () => {
  emit('view-record-list')
}

const startUpload = async () => {
  if (isUploading.value || hasDuplicates.value) return
  isUploading.value = true

  const pendingItems = imageList.value.filter(item => item.status === 'pending')

  for (const item of pendingItems) {
    item.status = 'uploading'
    item.progress = 0
  }

  const partIds = []
  const partIndexMap = new Map()
  let failedCount = 0

  for (let i = 0; i < pendingItems.length; i++) {
    const item = pendingItems[i]
    try {
      const formData = new FormData()
      formData.append('image', item.file)

      const response = await apiFetch('/api/image/upload-part', {
        method: 'POST',
        body: formData,
      })

      if (!response.ok) {
        item.status = 'error'
        item.progress = 0
        failedCount++
        continue
      }

      const result = await response.json()
      partIds.push(result.partId)
      partIndexMap.set(result.partId, i)
      item.progress = 100
    } catch (error) {
      item.status = 'error'
      item.progress = 0
      failedCount++
    }
  }

  if (partIds.length === 0) {
    showToast('所有图片上传失败，请重试', 'warning', 3000)
    isUploading.value = false
    return
  }

  try {
    const commitResponse = await apiFetch('/api/image/upload', {
      method: 'POST',
      body: JSON.stringify({
        studentId: currentStudentId.value || '',
        partIds: partIds,
      }),
    })

    const commitResult = await commitResponse.json()

    if (commitResult.success) {
      for (const item of pendingItems) {
        if (item.status === 'uploading') {
          item.status = 'success'
          item.progress = 100
        }
      }
      uploadedRecordId.value = commitResult.uploadRecordId
      for (const item of pendingItems) {
        if (item.status === 'success') {
          emit('upload-success')
        }
      }
      const successCount = pendingItems.filter(i => i.status === 'success').length
      if (failedCount > 0) {
        showToast(`${successCount} 张上传成功，${failedCount} 张失败`, 'warning', 4000)
      } else {
        showToast(`成功上传 ${successCount} 张图片`, 'success', 3000)
      }
    } else {
      if (commitResult.duplicates && commitResult.duplicates.length > 0) {
        for (const dup of commitResult.duplicates) {
          const idx = partIndexMap.get(partIds[dup.imageIndex])
          if (idx !== undefined) {
            const item = pendingItems[idx]
            item.status = 'duplicate'
            const createdAt = dup.createdAt
              ? new Date(dup.createdAt).toLocaleDateString('zh-CN')
              : ''
            item.duplicateHint = createdAt ? `已存在于 ${createdAt}` : '已存在相同记录'
          }
        }
        const remainingUploading = pendingItems.filter(i => i.status === 'uploading')
        for (const item of remainingUploading) {
          item.status = 'pending'
          item.progress = 0
        }
        showToast('部分图片已存在相同记录，请移除后重试', 'warning', 4000)
      } else {
        for (const item of pendingItems) {
          if (item.status === 'uploading') {
            item.status = 'error'
            item.progress = 0
          }
        }
        showToast(commitResult.message || '上传失败', 'warning', 3000)
      }
    }
  } catch (error) {
    for (const item of pendingItems) {
      if (item.status === 'uploading') {
        item.status = 'error'
        item.progress = 0
      }
    }
    showToast('提交失败，请稍后重试', 'warning', 3000)
  }

  isUploading.value = false
}

defineExpose({
  triggerPendingUpload: () => {
    if (pendingFileAction.value) {
      pendingFileAction.value()
      pendingFileAction.value = null
    }
  }
})
</script>

<style scoped>
.upload-zone-wrapper {
  display: flex;
  flex-direction: column;
  align-items: center;
  gap: 12px;
  width: min(360px, 90vw);
}

.upload-zone-empty {
  width: 100%;
  display: flex;
  justify-content: center;
}

.upload-zone {
  position: relative;
  width: min(320px, 85vw);
  height: min(420px, 60vh);
  border: 1.5px dashed var(--color-border-hover);
  border-radius: var(--radius-xl);
  background:
    radial-gradient(circle at 20% 80%, color-mix(in srgb, var(--color-border) 40%, transparent) 0%, transparent 50%),
    radial-gradient(circle at 80% 20%, color-mix(in srgb, var(--color-surface-subtle) 60%, transparent) 0%, transparent 50%),
    linear-gradient(145deg, var(--color-surface-elevated) 0%, var(--color-surface) 60%, var(--color-surface-subtle) 100%);
  transition: all 0.4s var(--ease-out-quart);
  cursor: pointer;
  overflow: hidden;
  -webkit-touch-callout: none;
  user-select: none;
}

.upload-zone::before {
  content: '';
  position: absolute;
  inset: 0;
  background: radial-gradient(circle at var(--mouse-x, 50%) var(--mouse-y, 50%), color-mix(in srgb, var(--color-text-muted) 8%, transparent) 0%, transparent 60%);
  opacity: 0;
  transition: opacity 0.3s var(--ease-out-quart);
  pointer-events: none;
}

.upload-zone.dragging {
  border-color: var(--color-text-muted);
  background: var(--color-surface-subtle);
  transform: scale(1.03);
  box-shadow: 0 0 0 4px color-mix(in srgb, var(--color-text-muted) 10%, transparent), var(--shadow-hover);
}

.upload-zone.dragging::before {
  opacity: 1;
}

@media (hover: none) {
  .upload-zone:active {
    transform: scale(0.98);
    background: var(--color-surface-subtle);
  }
}

@media (hover: hover) {
  .upload-zone:hover {
    border-color: var(--color-border-hover);
    transform: translateY(-4px);
    box-shadow: var(--shadow-hover);
  }
  .upload-zone:hover::before {
    opacity: 1;
  }
}

.file-input {
  display: none;
}

.upload-content {
  position: absolute;
  inset: 0;
  display: flex;
  flex-direction: column;
  align-items: center;
  justify-content: center;
  gap: 24px;
  padding: 32px;
}

.upload-icon {
  width: 56px;
  height: 56px;
  stroke: var(--color-text-muted);
  stroke-linecap: round;
  stroke-linejoin: round;
  transition: all 0.4s var(--ease-out-quart);
}

@media (min-width: 768px) {
  .upload-icon {
    width: 64px;
    height: 64px;
  }
}

.upload-zone:hover .upload-icon {
  stroke: var(--color-text-tertiary);
  transform: translateY(-4px);
}

.upload-zone.dragging .upload-icon {
  stroke: var(--color-text-secondary);
  transform: translateY(-6px) scale(1.05);
}

.upload-text {
  text-align: center;
  color: var(--color-text-tertiary);
  font-size: 14px;
  line-height: 1.8;
  font-weight: 400;
  transition: color 0.3s var(--ease-out-quart);
}

.upload-zone:hover .upload-text {
  color: var(--color-text-secondary);
}

.upload-zone.dragging .upload-text {
  color: var(--color-text-secondary);
}

.upload-hint {
  display: block;
  font-size: 12px;
  color: var(--color-text-muted);
  margin-top: 6px;
}

.desktop-only {
  display: none;
}

@media (min-width: 768px) {
  .desktop-only {
    display: block;
  }
}

.upload-preview-panel {
  width: 100%;
  display: flex;
  flex-direction: column;
  gap: 16px;
}

.count-bar-wrapper {
  display: flex;
  align-items: center;
  gap: 12px;
  padding: 0 4px;
}

.count-bar-track {
  flex: 1;
  height: 6px;
  background: var(--color-surface-subtle);
  border-radius: 100px;
  overflow: hidden;
}

.count-bar-fill {
  height: 100%;
  background: linear-gradient(90deg, var(--color-text-muted), var(--color-text-secondary));
  border-radius: 100px;
  transition: width 0.5s var(--ease-out-quart);
}

.count-bar-fill.full {
  background: linear-gradient(90deg, var(--color-accent-red-border), var(--color-accent-red));
}

.count-bar-label {
  display: flex;
  align-items: center;
  gap: 2px;
  font-size: 13px;
  font-weight: 500;
  color: var(--color-text-tertiary);
  white-space: nowrap;
}

.count-current {
  color: var(--color-text-primary);
  font-weight: 600;
}

.count-separator {
  color: var(--color-text-muted);
}

.count-max {
  color: var(--color-text-muted);
}

.count-full-tag {
  margin-left: 6px;
  padding: 2px 8px;
  background: var(--color-accent-red-bg);
  color: var(--color-accent-red);
  font-size: 11px;
  font-weight: 500;
  border-radius: 100px;
}

.upload-actions {
  display: flex;
  flex-direction: column;
  gap: 12px;
  padding: 0 4px;
}

.action-buttons {
  display: flex;
  gap: 10px;
}

.btn-secondary,
.btn-primary {
  height: 44px;
  border-radius: var(--radius-md);
  font-size: 14px;
  font-weight: 500;
  cursor: pointer;
  transition: all 0.3s var(--ease-out-quart);
  border: none;
  flex: 1;
  letter-spacing: 0.02em;
}

.btn-secondary {
  background: var(--color-surface-subtle);
  color: var(--color-text-secondary);
  border: 1px solid var(--color-border);
}

.btn-secondary:hover {
  background: var(--color-border);
}

.btn-primary {
  background: var(--color-brand);
  color: var(--color-surface-elevated);
}

.btn-primary:hover:not(:disabled) {
  background: var(--color-brand-light);
  transform: translateY(-1px);
  box-shadow: 0 8px 20px -5px color-mix(in srgb, var(--color-brand) 20%, transparent);
}

.btn-primary:disabled {
  opacity: 0.5;
  cursor: not-allowed;
}

.duplicate-banner {
  display: flex;
  align-items: center;
  gap: 8px;
  padding: 10px 14px;
  background: var(--color-accent-red-bg);
  border: 1px solid var(--color-accent-red-border);
  border-radius: 10px;
  font-size: 12px;
  color: var(--color-accent-red);
}

.duplicate-banner svg {
  flex-shrink: 0;
  color: var(--color-accent-red);
}

.success-state-enter-active {
  transition: all 0.4s var(--ease-out-quart);
}

.success-state-leave-active {
  transition: all 0.3s var(--ease-out-quart);
}

.success-state-enter-from {
  opacity: 0;
  transform: translateY(20px) scale(0.96);
}

.success-state-leave-to {
  opacity: 0;
  transform: translateY(-10px) scale(0.98);
}

.fade-enter-active,
.fade-leave-active {
  transition: opacity 0.3s var(--ease-out-quart);
}

.fade-enter-from,
.fade-leave-to {
  opacity: 0;
}

.upload-zone-prompt {
  display: flex;
  flex-direction: column;
  align-items: center;
  justify-content: center;
  gap: 16px;
  width: min(320px, 85vw);
  height: min(280px, 40vh);
  border: 1.5px dashed var(--color-border);
  border-radius: var(--radius-xl);
  background: var(--color-surface);
  color: var(--color-text-muted);
}

.upload-zone-prompt .prompt-icon {
  width: 48px;
  height: 48px;
  stroke: var(--color-text-muted);
  stroke-linecap: round;
  stroke-linejoin: round;
}

.upload-zone-prompt .prompt-text {
  margin: 0;
  font-size: 14px;
  text-align: center;
}
</style>
