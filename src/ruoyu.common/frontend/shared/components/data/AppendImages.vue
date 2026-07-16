<template>
  <BaseDrawer :visible="visible" max-width="420px" drawer-class="append-drawer" @close="handleClose">
    <template #header>
      <div class="append-header">
        <h3 class="append-title">追加图片</h3>
        <CloseButton variant="floating" @click="handleClose" />
      </div>
    </template>

    <div v-if="imageList.length === 0" class="append-empty">
      <div
        class="append-drop-zone"
        :class="{ dragging: isDragging }"
        @click="triggerFileInput"
        @dragover.prevent="isDragging = true"
        @dragleave="isDragging = false"
        @drop.prevent="handleDrop"
      >
        <svg class="drop-icon" width="40" height="40" viewBox="0 0 24 24" fill="none" stroke-width="1.5">
          <path d="M21 15v4a2 2 0 0 1-2 2H5a2 2 0 0 1-2-2v-4"/>
          <polyline points="17 8 12 3 7 8"/>
          <line x1="12" y1="3" x2="12" y2="15"/>
        </svg>
        <div class="drop-text">点击选择或拖拽图片</div>
        <div class="drop-hint">最多 {{ maxAppend }} 张</div>
      </div>
    </div>

    <div v-else class="append-content">
      <PreviewGrid
        :image-list="imageList"
        :max-count="maxAppend"
        @remove="removeImage"
        @add-more="triggerFileInput"
        @limit-reached="showLimitToast"
      />

      <div class="append-count">
        <span class="count-label">已选择 <strong>{{ imageList.length }}</strong> 张</span>
        <span v-if="hasDuplicates" class="count-duplicate">{{ duplicateCount }} 张重复</span>
      </div>

      <div v-if="hasDuplicates" class="duplicate-banner">
        <svg width="14" height="14" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2">
          <circle cx="12" cy="12" r="10"/>
          <line x1="12" y1="8" x2="12" y2="12"/>
          <line x1="12" y1="16" x2="12.01" y2="16"/>
        </svg>
        <span>存在重复图片，请移除后再上传</span>
      </div>

      <div class="append-actions">
        <button class="btn-secondary" :disabled="isUploading" @click="clearAll">清空</button>
        <button
          class="btn-primary"
          :disabled="!canUpload || isUploading || isChecking"
          @click="startAppend"
        >
          {{ appendButtonText }}
        </button>
      </div>
    </div>

    <input
      ref="fileInputRef"
      type="file"
      accept="image/*"
      class="hidden-input"
      multiple
      @change="handleFileChange"
    />
  </BaseDrawer>
</template>

<script setup lang="ts">
import { ref, computed, watch, onBeforeUnmount } from 'vue'
import { useAuth } from '@/composables/useAuth'
import { useStudentContext } from '@shared/composables/useStudentContext'
import { useToast } from '@shared/composables/useToast'
import { computeImageHashes } from '@/composables/useImageFingerprint'
import PreviewGrid from '@/components/PreviewGrid.vue'
import type { ImageItem } from '@/components/PreviewGrid.vue'
import BaseDrawer from '@shared/components/data/BaseDrawer.vue'
import CloseButton from '@shared/components/common/CloseButton.vue'

const props = defineProps<{
  visible: boolean
  recordId: string | null
  currentImageCount: number
}>()

const emit = defineEmits<{
  close: []
  'append-success': []
}>()

const { apiFetch } = useAuth()
const { currentStudentId } = useStudentContext()
const { showToast } = useToast()

const MAX_TOTAL = 9
const maxAppend = computed(() => Math.max(0, MAX_TOTAL - props.currentImageCount))

const fileInputRef = ref<HTMLInputElement | null>(null)
const isDragging = ref(false)
const imageList = ref<ImageItem[]>([])
const isUploading = ref(false)
const isChecking = ref(false)
const objectUrls = ref<string[]>([])

const hasDuplicates = computed(() => imageList.value.some(i => i.status === 'duplicate'))
const duplicateCount = computed(() => imageList.value.filter(i => i.status === 'duplicate').length)
const canUpload = computed(() =>
  imageList.value.length > 0 &&
  imageList.value.some(i => i.status === 'pending') &&
  !hasDuplicates.value
)

const appendButtonText = computed(() => {
  if (isChecking.value) return '校验中...'
  if (isUploading.value) return '上传中...'
  const pending = imageList.value.filter(i => i.status === 'pending').length
  if (pending === 0) return '无待上传图片'
  return `追加 ${pending} 张图片`
})

watch(() => props.visible, (val) => {
  if (!val) {
    clearAll()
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
  showToast(`最多只能追加 ${maxAppend.value} 张图片`, 'warning', 4000)
}

const triggerFileInput = () => {
  if (imageList.value.length >= maxAppend.value) {
    showLimitToast()
    return
  }
  fileInputRef.value?.click()
}

const handleDrop = (e: DragEvent) => {
  isDragging.value = false
  const files = Array.from(e.dataTransfer!.files).filter(f => f.type.startsWith('image/'))
  if (files.length > 0) processFiles(files)
}

const handleFileChange = (e: Event) => {
  const input = e.target as HTMLInputElement
  const files = Array.from(input.files || []).filter(f => f.type.startsWith('image/'))
  if (files.length > 0) processFiles(files)
  input.value = ''
}

const processFiles = async (files: File[]) => {
  const remaining = maxAppend.value - imageList.value.length
  if (remaining <= 0) {
    showLimitToast()
    return
  }

  const toProcess = files.slice(0, remaining)
  const skipped = files.length - toProcess.length

  if (skipped > 0) {
    showToast(`已达上限，仅添加 ${toProcess.length} 张`, 'warning', 4000)
  }

  const newItems = toProcess.map(createImageItem)
  imageList.value.push(...newItems)

  try {
    await checkDuplicates(newItems)
  } catch {
    newItems.forEach(i => { const ri = findItem(i.id); if (ri) ri.status = 'pending' })
  }
}

const findItem = (id: string) => imageList.value.find(i => i.id === id)

const checkDuplicates = async (items: ImageItem[]) => {
  if (!currentStudentId.value) {
    items.forEach(i => { if (findItem(i.id)) i.status = 'pending' })
    return
  }

  isChecking.value = true
  try {
    const files = items.map(i => i.file)
    const hashes = await computeImageHashes(files)

    const seenHashes = new Map<string, number>()
    const batchDups = new Set<number>()
    for (let i = 0; i < hashes.length; i++) {
      if (seenHashes.has(hashes[i])) {
        batchDups.add(i)
        const first = seenHashes.get(hashes[i])!
        if (!batchDups.has(first)) batchDups.add(first)
      } else {
        seenHashes.set(hashes[i], i)
      }
    }

    const response = await apiFetch('/api/image/check-images', {
      method: 'POST',
      body: JSON.stringify({
        studentId: currentStudentId.value,
        imageHashes: hashes,
      }),
    })

    if (!response.ok) {
      items.forEach(i => { const ri = findItem(i.id); if (ri) ri.status = 'pending' })
      return
    }

    const result = await response.json()
    const serverResults = result.Results || result.results || []

    let dupCount = 0
    for (let i = 0; i < items.length; i++) {
      const ri = findItem(items[i].id)
      if (!ri) continue

      ri.hash = hashes[i]

      if (batchDups.has(i)) {
        ri.status = 'duplicate'
        ri.duplicateHint = '同批次重复'
        dupCount++
        continue
      }

      const sr = serverResults[i]
      if (sr && sr.exists) {
        ri.status = 'duplicate'
        const date = sr.createdAt ? new Date(sr.createdAt).toLocaleDateString('zh-CN') : ''
        ri.duplicateHint = date ? `已存在于 ${date}` : '已存在相同记录'
        dupCount++
      } else {
        ri.status = 'pending'
      }
    }

    if (dupCount > 0) {
      showToast(`${dupCount} 张图片已存在`, 'warning', 4000)
    }
  } catch {
    items.forEach(i => { const ri = findItem(i.id); if (ri) ri.status = 'pending' })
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

const clearAll = () => {
  objectUrls.value.forEach(url => URL.revokeObjectURL(url))
  objectUrls.value = []
  imageList.value = []
}

const startAppend = async () => {
  if (isUploading.value || hasDuplicates.value) return
  isUploading.value = true

  const pendingItems = imageList.value.filter(i => i.status === 'pending')
  for (const item of pendingItems) {
    item.status = 'uploading'
    item.progress = 0
  }

  const partIds: string[] = []
  const partIndexMap = new Map<string, number>()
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
        failedCount++
        continue
      }
      const result = await response.json()
      partIds.push(result.partId)
      partIndexMap.set(result.partId, i)
      item.progress = 100
    } catch {
      item.status = 'error'
      failedCount++
    }
  }

  if (partIds.length === 0) {
    showToast('所有图片上传失败，请重试', 'warning', 3000)
    isUploading.value = false
    return
  }

  try {
    const appendResponse = await apiFetch(`/api/upload-record/${props.recordId}/append-images`, {
      method: 'POST',
      body: JSON.stringify({
        studentId: currentStudentId.value || '',
        partIds,
      }),
    })
    const appendResult = await appendResponse.json()

    if (appendResult.success) {
      for (const item of pendingItems) {
        if (item.status === 'uploading') {
          item.status = 'success'
          item.progress = 100
        }
      }
      const successCount = pendingItems.filter(i => i.status === 'success').length
      if (failedCount > 0) {
        showToast(`${successCount} 张追加成功，${failedCount} 张失败`, 'warning', 4000)
      } else {
        showToast(`成功追加 ${successCount} 张图片`, 'success', 3000)
      }
      emit('append-success')
    } else if (appendResult.duplicates && appendResult.duplicates.length > 0) {
      for (const dup of appendResult.duplicates) {
        const idx = partIndexMap.get(partIds[dup.imageIndex])
        if (idx !== undefined) {
          const item = pendingItems[idx]
          item.status = 'duplicate'
          const date = dup.createdAt ? new Date(dup.createdAt).toLocaleDateString('zh-CN') : ''
          item.duplicateHint = date ? `已存在于 ${date}` : '已存在'
        }
      }
      const remaining = pendingItems.filter(i => i.status === 'uploading')
      for (const item of remaining) {
        item.status = 'pending'
        item.progress = 0
      }
      showToast('部分图片已存在，请移除后重试', 'warning', 4000)
    } else {
      for (const item of pendingItems) {
        if (item.status === 'uploading') {
          item.status = 'error'
          item.progress = 0
        }
      }
      showToast(appendResult.message || '追加失败', 'warning', 3000)
    }
  } catch {
    for (const item of pendingItems) {
      if (item.status === 'uploading') {
        item.status = 'error'
        item.progress = 0
      }
    }
    showToast('追加失败，请稍后重试', 'warning', 3000)
  }

  isUploading.value = false
}

const handleClose = () => {
  if (isUploading.value) return
  emit('close')
}
</script>

<style scoped>
.append-header {
  display: flex;
  align-items: center;
  justify-content: space-between;
  width: 100%;
}

.append-title {
  font-size: 16px;
  font-weight: 600;
  color: var(--color-brand);
  margin: 0;
}

.append-empty {
  padding: 20px 0;
}

.append-drop-zone {
  display: flex;
  flex-direction: column;
  align-items: center;
  justify-content: center;
  gap: 12px;
  padding: 40px 20px;
  border: 1.5px dashed var(--color-border-hover);
  border-radius: var(--radius-lg);
  background: var(--color-surface);
  cursor: pointer;
  transition: all 0.3s var(--ease-out-quart);
}

.append-drop-zone:hover {
  border-color: var(--color-text-muted);
  background: var(--color-surface-subtle);
}

.append-drop-zone.dragging {
  border-color: var(--color-text-tertiary);
  background: var(--color-surface-subtle);
  transform: scale(1.02);
}

.drop-icon {
  stroke: var(--color-text-muted);
  stroke-linecap: round;
  stroke-linejoin: round;
}

.append-drop-zone:hover .drop-icon {
  stroke: var(--color-text-tertiary);
}

.drop-text {
  font-size: 14px;
  color: var(--color-text-tertiary);
}

.drop-hint {
  font-size: 12px;
  color: var(--color-text-muted);
}

.append-content {
  display: flex;
  flex-direction: column;
  gap: 14px;
}

.append-count {
  display: flex;
  align-items: center;
  justify-content: space-between;
  font-size: 13px;
  color: var(--color-text-tertiary);
}

.count-label strong {
  color: var(--color-brand);
}

.count-duplicate {
  color: var(--color-accent-red);
  font-weight: 500;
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

.append-actions {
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
}

.btn-secondary {
  background: var(--color-surface-subtle);
  color: var(--color-text-secondary);
  border: 1px solid var(--color-border);
}

.btn-secondary:hover:not(:disabled) {
  background: var(--color-border);
}

.btn-primary {
  background: var(--color-brand);
  color: var(--color-surface-elevated);
}

.btn-primary:hover:not(:disabled) {
  background: var(--color-brand-light);
}

.btn-primary:disabled,
.btn-secondary:disabled {
  opacity: 0.5;
  cursor: not-allowed;
}

.hidden-input {
  display: none;
}
</style>
