<template>
  <div class="upload-zone-wrapper">
    <!-- 空状态：上传区域 -->
    <Transition name="fade" mode="out-in">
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

      <!-- 有图片：缩略图网格 + 继续添加 -->
      <div v-else class="upload-preview-panel">
        <!-- 上传成功后的完成状态 -->
        <Transition name="success-state" mode="out-in">
          <div v-if="uploadedMistakeId" class="upload-success-state" key="success">
            <div class="success-illustration">
              <div class="success-ring">
                <svg class="success-check" width="40" height="40" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2.5" stroke-linecap="round" stroke-linejoin="round">
                  <polyline points="20 6 9 17 4 12"/>
                </svg>
              </div>
            </div>
            <div class="success-content">
              <h3 class="success-title">上传完成</h3>
              <p class="success-desc">
                已提交 <strong>{{ successCount }}</strong> 张图片，正在处理中，稍后请在我的页面查看结果
              </p>
            </div>
            <div class="success-actions">
              <button class="btn-secondary" @click="resetUpload">
                <svg width="16" height="16" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round">
                  <line x1="12" y1="5" x2="12" y2="19"/>
                  <line x1="5" y1="12" x2="19" y2="12"/>
                </svg>
                继续上传
              </button>
              <button class="btn-primary" @click="goToMistakeList">
                <svg width="16" height="16" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round">
                  <line x1="8" y1="6" x2="21" y2="6"/>
                  <line x1="8" y1="12" x2="21" y2="12"/>
                  <line x1="8" y1="18" x2="21" y2="18"/>
                  <line x1="3" y1="6" x2="3.01" y2="6"/>
                  <line x1="3" y1="12" x2="3.01" y2="12"/>
                  <line x1="3" y1="18" x2="3.01" y2="18"/>
                </svg>
                查看我的
              </button>
            </div>
          </div>

          <!-- 正常的上传/预览状态 -->
          <div v-else class="upload-active-state" key="active">
            <div class="preview-grid">
              <div
                v-for="(item, index) in imageList"
                :key="item.id"
                class="preview-item"
                :class="{
                  uploading: item.status === 'uploading',
                  success: item.status === 'success',
                  error: item.status === 'error',
                  duplicate: item.status === 'duplicate',
                  checking: item.status === 'checking'
                }"
              >
                <img :src="item.previewUrl" alt="预览" class="preview-thumb" />
                <button
                  v-if="item.status !== 'uploading'"
                  class="preview-remove"
                  @click="removeImage(index)"
                  title="移除"
                >
                  <svg width="14" height="14" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2.5">
                    <line x1="18" y1="6" x2="6" y2="18"/>
                    <line x1="6" y1="6" x2="18" y2="18"/>
                  </svg>
                </button>

                <!-- 正在校验 -->
                <div v-if="item.status === 'checking'" class="status-overlay checking">
                  <div class="spinner"></div>
                  <span class="overlay-text">校验中</span>
                </div>

                <!-- 上传进度 -->
                <div v-if="item.status === 'uploading'" class="upload-progress">
                  <div class="progress-ring">
                    <svg width="32" height="32" viewBox="0 0 32 32">
                      <circle cx="16" cy="16" r="12" fill="none" stroke="rgba(255,255,255,0.3)" stroke-width="2"/>
                      <circle
                        cx="16" cy="16" r="12" fill="none" stroke="#ffffff"
                        stroke-width="2"
                        stroke-linecap="round"
                        stroke-dasharray="75.4"
                        :stroke-dashoffset="75.4 - (75.4 * item.progress / 100)"
                        transform="rotate(-90 16 16)"
                      />
                    </svg>
                  </div>
                </div>

                <!-- 重复标记 -->
                <div v-if="item.status === 'duplicate'" class="status-overlay duplicate">
                  <svg width="20" height="20" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2">
                    <circle cx="12" cy="12" r="10"/>
                    <line x1="12" y1="8" x2="12" y2="12"/>
                    <line x1="12" y1="16" x2="12.01" y2="16"/>
                  </svg>
                  <span class="overlay-text">已存在</span>
                </div>
                <div v-if="item.status === 'duplicate'" class="duplicate-hint">
                  {{ item.duplicateHint }}
                </div>

                <!-- 成功标记 -->
                <div v-if="item.status === 'success'" class="status-badge success">
                  <svg width="14" height="14" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2.5">
                    <polyline points="20 6 9 17 4 12"/>
                  </svg>
                </div>

                <!-- 错误标记 -->
                <div v-if="item.status === 'error'" class="status-badge error">
                  <svg width="14" height="14" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2.5">
                    <line x1="12" y1="8" x2="12" y2="12"/>
                    <line x1="12" y1="16" x2="12.01" y2="16"/>
                  </svg>
                </div>
              </div>

              <!-- 继续添加按钮 -->
              <div
                v-if="imageList.length < MAX_COUNT"
                class="preview-item add-more"
                @click="handleAddMore"
              >
                <svg class="add-icon" width="28" height="28" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.5">
                  <line x1="12" y1="5" x2="12" y2="19"/>
                  <line x1="5" y1="12" x2="19" y2="12"/>
                </svg>
                <span class="add-text">添加</span>
              </div>

              <!-- 已满9张时的占位提示 -->
              <div
                v-else
                class="preview-item limit-reached"
                @click="showLimitToast"
              >
                <svg class="limit-icon" width="28" height="28" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.5">
                  <circle cx="12" cy="12" r="10"/>
                  <line x1="12" y1="8" x2="12" y2="12"/>
                  <line x1="12" y1="16" x2="12.01" y2="16"/>
                </svg>
                <span class="limit-text">已满</span>
              </div>
            </div>

            <!-- 数量进度条 -->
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

    <!-- 隐藏的文件输入（用于继续添加） -->
    <input
      ref="addMoreInputRef"
      type="file"
      accept="image/*"
      class="file-input"
      multiple
      @change="handleAddMoreChange"
    />

    <!-- 轻量 Toast 提示 -->
    <Transition name="toast">
      <div v-if="toastVisible" class="toast-message" :class="toastType">
        <svg v-if="toastType === 'warning'" width="18" height="18" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2">
          <circle cx="12" cy="12" r="10"/>
          <line x1="12" y1="8" x2="12" y2="12"/>
          <line x1="12" y1="16" x2="12.01" y2="16"/>
        </svg>
        <svg v-else-if="toastType === 'success'" width="18" height="18" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2">
          <polyline points="20 6 9 17 4 12"/>
        </svg>
        <span>{{ toastMessage }}</span>
      </div>
    </Transition>
  </div>
</template>

<script setup lang="ts">
import { ref, watch, computed } from 'vue'
import { useAuth } from '@/composables/useAuth'
import { computeImageHashes } from '@/composables/useImageFingerprint'

type ImageStatus = 'checking' | 'pending' | 'uploading' | 'success' | 'error' | 'duplicate'

interface ImageItem {
  id: string
  file: File
  previewUrl: string
  status: ImageStatus
  progress: number
  hash: string | null
  duplicateHint: string
}

const emit = defineEmits<{
  'upload-success': [file: File]
  'need-select-student': []
  'view-mistake-list': []
}>()

const { isLoggedIn, showLoginDialog, showLogin, students, selectedStudent, apiFetch, pendingAction } = useAuth()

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
const uploadedMistakeId = ref<string | null>(null)
const isDeleting = ref(false)

const toastVisible = ref(false)
const toastMessage = ref('')
const toastType = ref<'info' | 'warning' | 'success'>('info')
let toastTimer: ReturnType<typeof setTimeout> | null = null

const canUpload = computed(() => {
  return imageList.value.length > 0 && imageList.value.some(item => item.status === 'pending') && !uploadedMistakeId.value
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

watch(selectedStudent, (newVal) => {
  if (newVal && pendingFiles.value.length > 0) {
    processFiles(pendingFiles.value)
    pendingFiles.value = []
  }
})

const generateId = () => Math.random().toString(36).slice(2, 10)

const createImageItem = (file: File): Promise<ImageItem> => {
  return new Promise((resolve) => {
    const reader = new FileReader()
    reader.onload = (e) => {
      resolve({
        id: generateId(),
        file,
        previewUrl: e.target!.result as string,
        status: 'checking',
        progress: 0,
        hash: null,
        duplicateHint: '',
      })
    }
    reader.readAsDataURL(file)
  })
}

const showToast = (message: string, type: 'info' | 'warning' | 'success' = 'info', duration = 3000) => {
  toastMessage.value = message
  toastType.value = type
  toastVisible.value = true
  if (toastTimer) clearTimeout(toastTimer)
  toastTimer = setTimeout(() => {
    toastVisible.value = false
  }, duration)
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
  const files = Array.from((e.target as HTMLInputElement).files || []).filter(f => f.type.startsWith('image/'))
  if (files.length > 0) {
    handleFiles(files)
  }
  ;(e.target as HTMLInputElement).value = ''
}

const handleAddMoreChange = (e: Event) => {
  const files = Array.from((e.target as HTMLInputElement).files || []).filter(f => f.type.startsWith('image/'))
  if (files.length > 0) {
    handleFiles(files)
  }
  ;(e.target as HTMLInputElement).value = ''
}

const handleFiles = async (files: File[]) => {
  if (students.value.length > 1 && !selectedStudent.value) {
    pendingFiles.value = files
    emit('need-select-student')
    return
  }
  await processFiles(files)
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

  const newItems = await Promise.all(filesToProcess.map(createImageItem))
  imageList.value.push(...newItems)

  // 计算哈希并预检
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

  if (!selectedStudent.value?.id) {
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
        studentId: selectedStudent.value.id,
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
        ri.duplicateHint = createdAt ? `已存在于 ${createdAt}` : '已存在于错题本'
        dupCount++
      } else {
        ri.status = 'pending'
      }
    }

    if (dupCount > 0) {
      showToast(`${dupCount} 张图片已存在于错题本中`, 'warning', 4000)
    }
  } catch (error) {
    setItemsPending(itemIds)
  } finally {
    isChecking.value = false
  }
}

const removeImage = (index: number) => {
  imageList.value.splice(index, 1)
}

const clearAll = async () => {
  imageList.value = []
}

const resetUpload = () => {
  uploadedMistakeId.value = null
  imageList.value = []
}

const goToMistakeList = () => {
  emit('view-mistake-list')
}

const deleteMistake = async () => {
  if (!uploadedMistakeId.value || isDeleting.value) return
  isDeleting.value = true

  try {
    const studentId = selectedStudent.value?.id || ''
    const response = await apiFetch(`/api/upload-record/${uploadedMistakeId.value}?studentId=${studentId}`, {
      method: 'DELETE',
    })
    const result = await response.json()

    if (result.success) {
      uploadedMistakeId.value = null
      imageList.value = []
      showToast('已删除', 'success', 2000)
    } else {
      showToast(result.message || '删除失败', 'warning', 3000)
    }
  } catch (error) {
    showToast('网络错误，请稍后重试', 'warning', 3000)
  }

  isDeleting.value = false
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
        const errResult = await response.json().catch(() => ({}))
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
        studentId: selectedStudent.value?.id || '',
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
      uploadedMistakeId.value = commitResult.uploadRecordId
      for (const item of pendingItems) {
        if (item.status === 'success') {
          emit('upload-success', item.file)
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
            item.duplicateHint = createdAt ? `已存在于 ${createdAt}` : '已存在于错题本'
          }
        }
        const remainingUploading = pendingItems.filter(i => i.status === 'uploading')
        for (const item of remainingUploading) {
          item.status = 'pending'
          item.progress = 0
        }
        showToast('部分图片已存在于错题本中，请移除后重试', 'warning', 4000)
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

// 暴露方法给父组件，用于登录成功后自动触发上传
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
  height: min(420px, 65vh);
  border: 1.5px dashed #dddad6;
  border-radius: 20px;
  background:
    radial-gradient(circle at 20% 80%, rgba(231, 229, 228, 0.4) 0%, transparent 50%),
    radial-gradient(circle at 80% 20%, rgba(245, 245, 244, 0.6) 0%, transparent 50%),
    linear-gradient(145deg, #ffffff 0%, #fafaf9 60%, #f5f5f4 100%);
  transition: all 0.4s cubic-bezier(0.4, 0, 0.2, 1);
  cursor: pointer;
  overflow: hidden;
  -webkit-touch-callout: none;
  user-select: none;
}

.upload-zone::before {
  content: '';
  position: absolute;
  inset: 0;
  background: radial-gradient(circle at var(--mouse-x, 50%) var(--mouse-y, 50%), rgba(168, 162, 158, 0.08) 0%, transparent 60%);
  opacity: 0;
  transition: opacity 0.3s ease;
  pointer-events: none;
}

.upload-zone.dragging {
  border-color: #a8a29e;
  background: #f5f5f4;
  transform: scale(1.03);
  box-shadow: 0 0 0 4px rgba(168, 162, 158, 0.1), 0 16px 40px -12px rgba(68, 64, 60, 0.08);
}

.upload-zone.dragging::before {
  opacity: 1;
}

@media (hover: none) {
  .upload-zone:active {
    transform: scale(0.98);
    background: #f5f5f4;
  }
}

@media (hover: hover) {
  .upload-zone:hover {
    border-color: #c4bfb9;
    transform: translateY(-4px);
    box-shadow: 0 16px 40px -12px rgba(68, 64, 60, 0.06);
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
  stroke: #a8a29e;
  stroke-linecap: round;
  stroke-linejoin: round;
  transition: all 0.4s cubic-bezier(0.4, 0, 0.2, 1);
}

@media (min-width: 768px) {
  .upload-icon {
    width: 64px;
    height: 64px;
  }
}

.upload-zone:hover .upload-icon {
  stroke: #8c857e;
  transform: translateY(-4px);
}

.upload-zone.dragging .upload-icon {
  stroke: #78716c;
  transform: translateY(-6px) scale(1.05);
}

.upload-text {
  text-align: center;
  color: #78716c;
  font-size: 14px;
  line-height: 1.8;
  font-weight: 400;
  transition: color 0.3s ease;
}

.upload-zone:hover .upload-text {
  color: #57534e;
}

.upload-zone.dragging .upload-text {
  color: #57534e;
}

.upload-hint {
  display: block;
  font-size: 12px;
  color: #a8a29e;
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

/* 预览面板 */
.upload-preview-panel {
  width: 100%;
  display: flex;
  flex-direction: column;
  gap: 16px;
}

.preview-grid {
  display: grid;
  grid-template-columns: repeat(3, 1fr);
  gap: 10px;
}

.preview-item {
  position: relative;
  aspect-ratio: 1;
  border-radius: 14px;
  overflow: hidden;
  background: #f5f5f4;
  border: 1.5px solid #e7e5e4;
  transition: all 0.3s cubic-bezier(0.4, 0, 0.2, 1);
}

.preview-item:hover {
  transform: translateY(-2px);
  box-shadow: 0 8px 20px -6px rgba(68, 64, 60, 0.1);
}

.preview-item.uploading {
  opacity: 0.8;
}

.preview-item.success {
  border-color: #86efac;
  box-shadow: 0 0 0 1px rgba(34, 197, 94, 0.1);
}

.preview-item.error {
  border-color: #fca5a5;
  box-shadow: 0 0 0 1px rgba(220, 38, 38, 0.1);
}

.preview-item.duplicate {
  border-color: #fca5a5;
}

.preview-item.checking {
  border-color: #d6d3d1;
}

.preview-thumb {
  width: 100%;
  height: 100%;
  object-fit: cover;
  display: block;
}

.preview-remove {
  position: absolute;
  top: 6px;
  right: 6px;
  width: 24px;
  height: 24px;
  background: rgba(68, 64, 60, 0.6);
  border: none;
  border-radius: 50%;
  cursor: pointer;
  display: flex;
  align-items: center;
  justify-content: center;
  color: #ffffff;
  opacity: 0;
  transform: scale(0.8);
  transition: all 0.25s cubic-bezier(0.4, 0, 0.2, 1);
  padding: 0;
  z-index: 2;
}

.preview-item:hover .preview-remove {
  opacity: 1;
  transform: scale(1);
}

.preview-remove:hover {
  background: rgba(68, 64, 60, 0.85);
  transform: scale(1.1);
}

.preview-remove:active {
  transform: scale(0.9);
}

/* 状态遮罩 */
.status-overlay {
  position: absolute;
  inset: 0;
  display: flex;
  flex-direction: column;
  align-items: center;
  justify-content: center;
  gap: 6px;
  backdrop-filter: blur(2px);
  z-index: 1;
}

.status-overlay.checking {
  background: rgba(68, 64, 60, 0.25);
  color: #ffffff;
}

.status-overlay.duplicate {
  background: rgba(220, 38, 38, 0.55);
  color: #ffffff;
}

.overlay-text {
  font-size: 12px;
  font-weight: 500;
}

.spinner {
  width: 20px;
  height: 20px;
  border: 2px solid rgba(255, 255, 255, 0.3);
  border-top-color: #ffffff;
  border-radius: 50%;
  animation: spin 0.8s linear infinite;
}

@keyframes spin {
  to { transform: rotate(360deg); }
}

/* 重复提示 */
.duplicate-hint {
  position: absolute;
  bottom: 0;
  left: 0;
  right: 0;
  padding: 4px 6px;
  background: rgba(220, 38, 38, 0.8);
  color: #ffffff;
  font-size: 10px;
  text-align: center;
  white-space: nowrap;
  overflow: hidden;
  text-overflow: ellipsis;
  z-index: 1;
}

/* 上传进度 */
.upload-progress {
  position: absolute;
  inset: 0;
  display: flex;
  align-items: center;
  justify-content: center;
  background: rgba(68, 64, 60, 0.35);
  backdrop-filter: blur(2px);
  z-index: 1;
}

.progress-ring {
  animation: pulse 1.5s ease-in-out infinite;
}

@keyframes pulse {
  0%, 100% { transform: scale(1); }
  50% { transform: scale(1.05); }
}

/* 状态徽章 */
.status-badge {
  position: absolute;
  top: 6px;
  right: 6px;
  width: 22px;
  height: 22px;
  border-radius: 50%;
  display: flex;
  align-items: center;
  justify-content: center;
  z-index: 1;
}

.status-badge.success {
  background: #22c55e;
  color: #ffffff;
}

.status-badge.error {
  background: #ef4444;
  color: #ffffff;
}

/* 继续添加 */
.add-more {
  display: flex;
  flex-direction: column;
  align-items: center;
  justify-content: center;
  gap: 6px;
  cursor: pointer;
  border: 1.5px dashed #d6d3d1;
  background: #fafaf9;
  transition: all 0.3s cubic-bezier(0.4, 0, 0.2, 1);
}

.add-more:hover {
  border-color: #a8a29e;
  background: #f5f5f4;
  transform: translateY(-2px);
  box-shadow: 0 8px 20px -6px rgba(68, 64, 60, 0.08);
}

.add-more:active {
  transform: scale(0.96);
}

.add-icon {
  color: #a8a29e;
  stroke-linecap: round;
  stroke-linejoin: round;
  transition: all 0.3s ease;
}

.add-more:hover .add-icon {
  color: #78716c;
  transform: scale(1.1);
}

.add-text {
  font-size: 12px;
  color: #a8a29e;
  transition: color 0.3s ease;
}

.add-more:hover .add-text {
  color: #78716c;
}

/* 已满提示 */
.limit-reached {
  display: flex;
  flex-direction: column;
  align-items: center;
  justify-content: center;
  gap: 6px;
  cursor: pointer;
  border: 1.5px dashed #fecaca;
  background: #fef2f2;
  transition: all 0.3s cubic-bezier(0.4, 0, 0.2, 1);
}

.limit-reached:hover {
  background: #fee2e2;
  transform: translateY(-2px);
}

.limit-icon {
  color: #f87171;
}

.limit-text {
  font-size: 12px;
  color: #f87171;
  font-weight: 500;
}

/* 数量进度条 */
.count-bar-wrapper {
  display: flex;
  align-items: center;
  gap: 12px;
  padding: 0 4px;
}

.count-bar-track {
  flex: 1;
  height: 6px;
  background: #f5f5f4;
  border-radius: 100px;
  overflow: hidden;
}

.count-bar-fill {
  height: 100%;
  background: linear-gradient(90deg, #a8a29e, #57534e);
  border-radius: 100px;
  transition: width 0.5s cubic-bezier(0.4, 0, 0.2, 1);
}

.count-bar-fill.full {
  background: linear-gradient(90deg, #f87171, #dc2626);
}

.count-bar-label {
  display: flex;
  align-items: center;
  gap: 2px;
  font-size: 13px;
  font-weight: 500;
  color: #78716c;
  white-space: nowrap;
}

.count-current {
  color: #44403c;
  font-weight: 600;
}

.count-separator {
  color: #a8a29e;
}

.count-max {
  color: #a8a29e;
}

.count-full-tag {
  margin-left: 6px;
  padding: 2px 8px;
  background: #fef2f2;
  color: #dc2626;
  font-size: 11px;
  font-weight: 500;
  border-radius: 100px;
}

/* 操作栏 */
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
  border-radius: 12px;
  font-size: 14px;
  font-weight: 500;
  cursor: pointer;
  transition: all 0.3s cubic-bezier(0.4, 0, 0.2, 1);
  border: none;
  flex: 1;
  letter-spacing: 0.02em;
}

.btn-secondary {
  background: #f5f5f4;
  color: #57534e;
  border: 1px solid #e7e5e4;
}

.btn-secondary:hover {
  background: #e7e5e4;
}

.btn-secondary.btn-danger {
  background: #fef2f2;
  color: #dc2626;
  border-color: #fecaca;
}

.btn-secondary.btn-danger:hover {
  background: #fee2e2;
  border-color: #fca5a5;
}

.btn-primary {
  background: #44403c;
  color: #ffffff;
}

.btn-primary:hover:not(:disabled) {
  background: #57534e;
  transform: translateY(-1px);
  box-shadow: 0 8px 20px -5px rgba(68, 64, 60, 0.2);
}

.btn-primary:disabled {
  opacity: 0.5;
  cursor: not-allowed;
}

/* 重复提示横幅 */
.duplicate-banner {
  display: flex;
  align-items: center;
  gap: 8px;
  padding: 10px 14px;
  background: #fef2f2;
  border: 1px solid #fecaca;
  border-radius: 10px;
  font-size: 12px;
  color: #991b1b;
}

.duplicate-banner svg {
  flex-shrink: 0;
  color: #dc2626;
}

/* 学生提示 */
/* Toast 提示 */
.toast-message {
  position: fixed;
  top: 20px;
  left: 50%;
  transform: translateX(-50%);
  display: flex;
  align-items: center;
  gap: 10px;
  padding: 12px 20px;
  border-radius: 12px;
  font-size: 13px;
  font-weight: 500;
  z-index: 1000;
  box-shadow: 0 8px 24px -6px rgba(0, 0, 0, 0.12);
  max-width: 90vw;
  white-space: nowrap;
}

.toast-message.warning {
  background: #fffbeb;
  color: #92400e;
  border: 1px solid #fde68a;
}

.toast-message.success {
  background: #f0fdf4;
  color: #166534;
  border: 1px solid #86efac;
}

.toast-message.info {
  background: #f5f5f4;
  color: #44403c;
  border: 1px solid #e7e5e4;
}

/* 上传成功状态 */
.upload-success-state {
  display: flex;
  flex-direction: column;
  align-items: center;
  gap: 24px;
  padding: 40px 24px;
  text-align: center;
}

.success-illustration {
  position: relative;
}

.success-ring {
  width: 80px;
  height: 80px;
  border-radius: 50%;
  background: linear-gradient(135deg, #86efac 0%, #22c55e 100%);
  display: flex;
  align-items: center;
  justify-content: center;
  box-shadow: 0 8px 32px -8px rgba(34, 197, 94, 0.4);
  animation: successPop 0.5s cubic-bezier(0.34, 1.56, 0.64, 1) forwards;
  position: relative;
}

.success-ring::after {
  content: '';
  position: absolute;
  inset: -4px;
  border-radius: 50%;
  border: 2px solid rgba(34, 197, 94, 0.3);
  animation: successRipple 1.5s ease-out infinite;
}

.success-ring::before {
  content: '';
  position: absolute;
  inset: -8px;
  border-radius: 50%;
  border: 1px solid rgba(34, 197, 94, 0.15);
  animation: successRipple 1.5s ease-out 0.3s infinite;
}

.success-check {
  color: #ffffff;
  stroke-dasharray: 30;
  stroke-dashoffset: 30;
  animation: drawCheck 0.4s ease forwards 0.3s;
}

.success-content {
  display: flex;
  flex-direction: column;
  gap: 8px;
}

.success-title {
  font-size: 20px;
  font-weight: 600;
  color: #1c1917;
  margin: 0;
}

.success-desc {
  font-size: 14px;
  color: #78716c;
  margin: 0;
  line-height: 1.6;
}

.success-desc strong {
  color: #22c55e;
  font-weight: 600;
}

.success-actions {
  display: flex;
  gap: 10px;
  width: 100%;
  margin-top: 8px;
}

.success-actions .btn-secondary,
.success-actions .btn-primary {
  flex: 1;
  height: 44px;
  border-radius: 12px;
  font-size: 14px;
  font-weight: 500;
  cursor: pointer;
  transition: all 0.3s cubic-bezier(0.4, 0, 0.2, 1);
  border: none;
  display: flex;
  align-items: center;
  justify-content: center;
  gap: 6px;
  letter-spacing: 0.02em;
}

.success-actions .btn-secondary {
  background: #f5f5f4;
  color: #57534e;
  border: 1px solid #e7e5e4;
}

.success-actions .btn-secondary:hover {
  background: #e7e5e4;
}

.success-actions .btn-primary {
  background: #44403c;
  color: #ffffff;
}

.success-actions .btn-primary:hover {
  background: #57534e;
  transform: translateY(-1px);
  box-shadow: 0 8px 20px -5px rgba(68, 64, 60, 0.2);
}

@keyframes successPop {
  from {
    transform: scale(0.5);
    opacity: 0;
  }
  to {
    transform: scale(1);
    opacity: 1;
  }
}

@keyframes successRipple {
  0% {
    transform: scale(1);
    opacity: 1;
  }
  100% {
    transform: scale(1.4);
    opacity: 0;
  }
}

@keyframes drawCheck {
  to {
    stroke-dashoffset: 0;
  }
}

/* 成功状态切换动画 */
.success-state-enter-active {
  transition: all 0.4s cubic-bezier(0.4, 0, 0.2, 1);
}

.success-state-leave-active {
  transition: all 0.25s cubic-bezier(0.4, 0, 0.2, 1);
}

.success-state-enter-from {
  opacity: 0;
  transform: translateY(20px) scale(0.96);
}

.success-state-leave-to {
  opacity: 0;
  transform: translateY(-10px) scale(0.98);
}

/* 动画 */
.fade-enter-active,
.fade-leave-active {
  transition: opacity 0.3s cubic-bezier(0.4, 0, 0.2, 1);
}

.fade-enter-from,
.fade-leave-to {
  opacity: 0;
}

.fade-slide-enter-active,
.fade-slide-leave-active {
  transition: all 0.3s cubic-bezier(0.4, 0, 0.2, 1);
}

.fade-slide-enter-from {
  opacity: 0;
  transform: scale(0.9);
}

.fade-slide-leave-to {
  opacity: 0;
  transform: scale(0.9);
}

.toast-enter-active {
  animation: toastIn 0.4s cubic-bezier(0.4, 0, 0.2, 1) forwards;
}

.toast-leave-active {
  animation: toastOut 0.3s cubic-bezier(0.4, 0, 0.2, 1) forwards;
}

@keyframes toastIn {
  from {
    opacity: 0;
    transform: translateX(-50%) translateY(-20px);
  }
  to {
    opacity: 1;
    transform: translateX(-50%) translateY(0);
  }
}

@keyframes toastOut {
  from {
    opacity: 1;
    transform: translateX(-50%) translateY(0);
  }
  to {
    opacity: 0;
    transform: translateX(-50%) translateY(-20px);
  }
}
</style>
