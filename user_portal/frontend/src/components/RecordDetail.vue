<template>
  <BaseDrawer :visible="visible" max-width="520px" drawer-class="detail-drawer" @close="handleClose">
    <template #header>
      <CloseButton variant="floating" @click="handleClose" />
    </template>

    <div v-if="loading" class="detail-loading">
      <div class="global-spinner"></div>
      <span>加载中...</span>
    </div>

    <div v-else-if="record" class="detail-content">
      <div class="detail-main">
        <div v-if="isTask" class="detail-task-section">
          <div class="task-detail-header">
            <div class="task-icon-large">
              <span>{{ taskEmoji }}</span>
            </div>
            <div class="task-meta">
              <h3 class="detail-knowledge">{{ displayRecord.title || '任务详情' }}</h3>
              <p class="detail-desc">{{ displayRecord.description || '' }}</p>
            </div>
          </div>

          <div v-if="displayRecord.pdfUrl" class="pdf-preview-section">
            <iframe
              :src="displayRecord.pdfUrl"
              class="pdf-iframe"
              frameborder="0"
            ></iframe>
          </div>

          <div class="task-actions">
            <button v-if="displayRecord.pdfUrl" class="task-action-btn print" @click="printPdf">
              <svg width="16" height="16" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round">
                <polyline points="6 9 6 2 18 2 18 9"/>
                <path d="M6 18H4a2 2 0 0 1-2-2v-5a2 2 0 0 1 2-2h16a2 2 0 0 1 2 2v5a2 2 0 0 1-2 2h-2"/>
                <rect x="6" y="14" width="12" height="8"/>
              </svg>
              打印
            </button>
            <button v-if="displayRecord.pdfUrl" class="task-action-btn open" @click="openPdfNewTab">
              <svg width="16" height="16" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round">
                <path d="M18 13v6a2 2 0 0 1-2 2H5a2 2 0 0 1-2-2V8a2 2 0 0 1 2-2h6"/>
                <polyline points="15 3 21 3 21 9"/>
                <line x1="10" y1="14" x2="21" y2="3"/>
              </svg>
              新窗口打开
            </button>
            <button v-if="displayRecord.status === 'pending'" class="task-action-btn complete" @click="$emit('mark-complete', record)">
              <svg width="16" height="16" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round">
                <polyline points="20 6 9 17 4 12"/>
              </svg>
              标记完成
            </button>
          </div>

          <div class="detail-tags" style="margin-top: 16px;">
            <span v-if="displayRecord.subject" class="tag">{{ displayRecord.subject }}</span>
            <span v-if="displayRecord.gradeName" class="tag">{{ displayRecord.gradeName }}</span>
            <span v-if="displayRecord.taskType" class="tag">{{ getTaskTypeLabel(displayRecord.taskType) }}</span>
          </div>
        </div>

        <div class="detail-image-section" v-if="!isTask && imageUrls.length > 0">
          <div class="detail-image-wrapper">
            <img :src="imageUrls[currentImageIndex]" alt="记录图片" loading="lazy" @click="openImagePreview" />
            <div v-if="showDelete" class="image-delete-btn" @click.stop="$emit('delete-image', currentImageIndex)">
              <svg width="14" height="14" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round">
                <polyline points="3 6 5 6 21 6"/>
                <path d="M19 6v14a2 2 0 0 1-2 2H7a2 2 0 0 1-2-2V6m3 0V4a2 2 0 0 1 2-2h4a2 2 0 0 1 2 2v2"/>
              </svg>
            </div>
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

          <div v-if="thumbnailUrls.length > 1" ref="thumbnailStrip" class="thumbnail-strip">
            <div
              v-for="(thumb, idx) in thumbnailUrls"
              :key="idx"
              ref="thumbnailItems"
              class="thumbnail-item"
              :class="{ active: idx === currentImageIndex }"
              @click="currentImageIndex = idx"
            >
              <img :src="thumb" alt="缩略图" loading="lazy" />
              <button
                v-if="showDelete"
                class="thumbnail-delete-btn"
                @click.stop="$emit('delete-image', idx)"
              >
                <svg width="10" height="10" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="3" stroke-linecap="round" stroke-linejoin="round">
                  <line x1="18" y1="6" x2="6" y2="18"/>
                  <line x1="6" y1="6" x2="18" y2="18"/>
                </svg>
              </button>
            </div>
          </div>
        </div>

        <div v-if="!isTask" class="detail-info">
          <div class="detail-header">
            <div class="detail-tags-row">
              <span class="detail-status-tag" :class="statusClass">
                {{ statusLabel }}
              </span>
            </div>
            <span class="detail-time">{{ formatTime(displayRecord.createdAt) }}</span>
          </div>

          <div class="detail-meta-list">
            <div v-if="displayRecord.subject" class="detail-meta-item">
              <span class="detail-meta-label">学科</span>
              <span class="detail-meta-value">{{ displayRecord.subject }}</span>
            </div>
            <div v-if="displayRecord.grade || displayRecord.gradeName" class="detail-meta-item">
              <span class="detail-meta-label">年级</span>
              <span class="detail-meta-value">{{ displayRecord.grade || displayRecord.gradeName }}</span>
            </div>
            <div v-if="displayRecord.knowledgePoint" class="detail-meta-item">
              <span class="detail-meta-label">知识点</span>
              <span class="detail-meta-value">{{ displayRecord.knowledgePoint }}</span>
            </div>
            <div v-if="displayRecord.errorType" class="detail-meta-item">
              <span class="detail-meta-label">错误类型</span>
              <span class="detail-meta-value">{{ displayRecord.errorType }}</span>
            </div>
          </div>

          <div v-if="displayRecord.homeworkInfo" class="homework-detail">
            <div class="homework-score-section">
              <div class="score-ring">
                <svg width="72" height="72" viewBox="0 0 72 72">
                  <circle class="score-ring-bg" cx="36" cy="36" r="30"/>
                  <circle
                    class="score-ring-fill"
                    cx="36"
                    cy="36"
                    r="30"
                    :stroke-dasharray="2 * Math.PI * 30"
                    :stroke-dashoffset="getScoreRingOffset(displayRecord.homeworkInfo.score)"
                  />
                </svg>
                <div class="score-value-absolute">
                  <span class="score-value">{{ displayRecord.homeworkInfo.score }}</span>
                  <span class="score-label">分</span>
                </div>
              </div>
              <div class="score-info">
                <span class="score-status" :class="getScoreStatusClass(displayRecord.homeworkInfo.score)">
                  {{ getScoreStatusText(displayRecord.homeworkInfo.score) }}
                </span>
                <span v-if="displayRecord.homeworkInfo.correctedAt" class="corrected-time">
                  批改于 {{ formatDateTime(displayRecord.homeworkInfo.correctedAt) }}
                </span>
              </div>
            </div>
            <div v-if="displayRecord.homeworkInfo.teacherComment" class="teacher-comment">
              <div class="comment-label">
                <svg width="14" height="14" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round">
                  <path d="M21 15a2 2 0 0 1-2 2H7l-4 4V5a2 2 0 0 1 2-2h14a2 2 0 0 1 2 2z"/>
                </svg>
                老师评语
              </div>
              <p class="comment-text">{{ displayRecord.homeworkInfo.teacherComment }}</p>
            </div>
          </div>

          <p v-if="displayRecord.comments" class="detail-comments">{{ displayRecord.comments }}</p>

          <div class="detail-tags">
            <span v-if="displayRecord.subject" class="tag">{{ displayRecord.subject }}</span>
            <span v-if="displayRecord.grade || displayRecord.gradeName" class="tag">{{ displayRecord.grade || displayRecord.gradeName }}</span>
          </div>

          <div v-if="showDelete" class="detail-actions">
            <button class="detail-delete-btn" @click="$emit('delete-record', record)">
              <svg width="14" height="14" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round">
                <polyline points="3 6 5 6 21 6"/>
                <path d="M19 6v14a2 2 0 0 1-2 2H7a2 2 0 0 1-2-2V6m3 0V4a2 2 0 0 1 2-2h4a2 2 0 0 1 2 2v2"/>
              </svg>
              删除此记录
            </button>
          </div>

          <div v-if="canAppendImages" class="detail-actions">
            <button class="detail-append-btn" @click="triggerAppendUpload" :disabled="isAppending">
              <svg width="14" height="14" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round">
                <line x1="12" y1="5" x2="12" y2="19"/>
                <line x1="5" y1="12" x2="19" y2="12"/>
              </svg>
              {{ isAppending ? '追加中...' : '追加图片' }}
            </button>
          </div>

          <input
            ref="appendFileInputRef"
            type="file"
            accept="image/*"
            class="file-input"
            multiple
            @change="handleAppendFiles"
          />
        </div>
      </div>
    </div>
  </BaseDrawer>
</template>

<script setup lang="ts">
import { ref, computed, watch } from 'vue'
import { useAuth } from '@/composables/useAuth'
import { useToast } from '@/composables/useToast'
import type { RecordItem } from '@/types'
import { formatTime, formatDateTime, getScoreStatusClass, getScoreStatusText, getScoreRingOffset, getTaskEmoji, getTaskTypeLabel } from '@/utils/record'
import BaseDrawer from './BaseDrawer.vue'
import CloseButton from './CloseButton.vue'

const props = defineProps<{
  visible: boolean
  record: RecordItem | null
  detailData: RecordItem | null
  loading: boolean
  showDelete: boolean
}>()

const emit = defineEmits<{
  close: []
  'delete-image': [index: number]
  'delete-record': [record: RecordItem]
  'mark-complete': [record: RecordItem]
  'open-preview': [urls: string[], index: number]
  'images-appended': []
}>()

const { apiFetch, selectedStudent } = useAuth()
const { showToast } = useToast()

const currentImageIndex = ref(0)
const thumbnailStrip = ref<HTMLElement | null>(null)
const thumbnailItems = ref<HTMLElement[]>([])
const appendFileInputRef = ref<HTMLInputElement | null>(null)
const isAppending = ref(false)

const displayRecord = computed<RecordItem>(() => {
  return props.detailData || props.record || {} as RecordItem
})

const isTask = computed(() => {
  const r = displayRecord.value
  return r && (r.recordType === 'task' || r.type === 'task')
})

const taskEmoji = computed(() => {
  return getTaskEmoji(displayRecord.value.taskType)
})

const imageUrls = computed(() => {
  if (props.detailData?.imageUrls) return props.detailData.imageUrls
  if (props.record?.imageUrl) return [props.record.imageUrl]
  return []
})

const thumbnailUrls = computed(() => {
  if (props.detailData?.thumbnailUrls) return props.detailData.thumbnailUrls
  if (props.detailData?.imageUrls) return props.detailData.imageUrls
  if (props.record?.thumbnailUrl) return [props.record.thumbnailUrl]
  if (props.record?.imageUrl) return [props.record.imageUrl]
  return []
})

const statusClass = computed(() => {
  const r = displayRecord.value
  if (!r) return 'default'
  if (r.status === 'processing') return 'processing'
  if (r.status === 'failed') return 'failed'
  if (r.type === 'mistake') return 'mistake'
  if (r.type === 'homework') return 'homework'
  return 'default'
})

const statusLabel = computed(() => {
  const r = displayRecord.value
  if (!r) return ''
  const map: Record<string, string> = {
    processing: '待系统处理',
    completed: r.type === 'mistake' ? '错题' : r.type === 'upload' ? '已完成' : '作业',
    failed: '处理失败',
  }
  return map[r.status] || r.status
})

watch(() => props.visible, (newVal) => {
  if (newVal) {
    currentImageIndex.value = 0
  }
})

const handleClose = () => {
  emit('close')
}

const scrollThumbnailIntoView = (index: number) => {
  if (!thumbnailStrip.value || !thumbnailItems.value[index]) return
  const strip = thumbnailStrip.value
  const item = thumbnailItems.value[index]
  const stripRect = strip.getBoundingClientRect()
  const itemRect = item.getBoundingClientRect()
  const itemLeft = itemRect.left - stripRect.left + strip.scrollLeft
  const itemRight = itemLeft + itemRect.width
  if (itemLeft < strip.scrollLeft) {
    strip.scrollTo({ left: itemLeft - 8, behavior: 'smooth' })
  } else if (itemRight > strip.scrollLeft + stripRect.width) {
    strip.scrollTo({ left: itemRight - stripRect.width + 8, behavior: 'smooth' })
  }
}

const prevImage = () => {
  if (!imageUrls.value.length) return
  currentImageIndex.value = (currentImageIndex.value - 1 + imageUrls.value.length) % imageUrls.value.length
  scrollThumbnailIntoView(currentImageIndex.value)
}

const nextImage = () => {
  if (!imageUrls.value.length) return
  currentImageIndex.value = (currentImageIndex.value + 1) % imageUrls.value.length
  scrollThumbnailIntoView(currentImageIndex.value)
}

const openImagePreview = () => {
  const urls = imageUrls.value
  if (!urls.length) return
  emit('open-preview', urls, currentImageIndex.value)
}

const printPdf = () => {
  const r = displayRecord.value
  if (!r?.pdfUrl) return
  const printWindow = window.open(r.pdfUrl, '_blank')
  if (printWindow) {
    printWindow.addEventListener('load', () => {
      printWindow.print()
    })
  }
}

const openPdfNewTab = () => {
  const r = displayRecord.value
  if (!r?.pdfUrl) return
  window.open(r.pdfUrl, '_blank')
}

const canAppendImages = computed(() => {
  const r = displayRecord.value
  if (!r) return false
  if (isTask.value) return false
  if (r.type === 'mistake') return false
  if (r.status === 'processing' || r.status === 'failed') return false
  return true
})

const triggerAppendUpload = () => {
  appendFileInputRef.value?.click()
}

const handleAppendFiles = async (e: Event) => {
  const input = e.target as HTMLInputElement
  const files = Array.from(input.files || []).filter(f => f.type.startsWith('image/'))
  input.value = ''
  if (files.length === 0) return

  const r = displayRecord.value
  if (!r?.id || !selectedStudent.value?.id) return

  isAppending.value = true
  const partIds: string[] = []
  let failedCount = 0

  for (const file of files) {
    try {
      const formData = new FormData()
      formData.append('image', file)
      const response = await apiFetch('/api/image/upload-part', {
        method: 'POST',
        body: formData,
      })
      if (!response.ok) {
        failedCount++
        continue
      }
      const result = await response.json()
      partIds.push(result.partId)
    } catch {
      failedCount++
    }
  }

  if (partIds.length === 0) {
    showToast('所有图片上传失败，请重试', 'warning', 3000)
    isAppending.value = false
    return
  }

  try {
    const appendResponse = await apiFetch(`/api/upload-record/${r.id}/append-images`, {
      method: 'POST',
      body: JSON.stringify({
        studentId: selectedStudent.value.id,
        partIds: partIds,
      }),
    })
    const appendResult = await appendResponse.json()

    if (appendResult.success) {
      const appendedCount = partIds.length
      if (failedCount > 0) {
        showToast(`${appendedCount} 张追加成功，${failedCount} 张失败`, 'warning', 4000)
      } else {
        showToast(`成功追加 ${appendedCount} 张图片`, 'success', 3000)
      }
      emit('images-appended')
    } else {
      showToast(appendResult.message || '追加图片失败', 'warning', 3000)
    }
  } catch {
    showToast('追加图片失败，请稍后重试', 'warning', 3000)
  } finally {
    isAppending.value = false
  }
}
</script>

<style scoped>
:deep(.drawer-container.detail-drawer) {
  max-height: 85vh;
}

:deep(.drawer-container.detail-drawer .drawer-header) {
  padding: 12px 12px 0;
}

:deep(.drawer-container.detail-drawer .drawer-handle) {
  margin-bottom: 0;
  border-radius: 100px;
}

:deep(.drawer-container.detail-drawer .drawer-body) {
  padding: 12px 20px max(20px, env(safe-area-inset-bottom));
}

@media (min-width: 768px) {
  :deep(.drawer-container.detail-drawer) {
    border-radius: 20px;
    max-height: 90vh;
  }
  :deep(.drawer-container.detail-drawer .drawer-handle) {
    display: none;
  }
}

@media (min-width: 1024px) {
  :deep(.drawer-overlay) {
    padding: 24px;
  }
  :deep(.drawer-container.detail-drawer) {
    max-width: 1100px;
  }
  :deep(.drawer-container.detail-drawer .drawer-header) {
    padding: 12px 12px 0;
  }
  :deep(.drawer-container.detail-drawer .drawer-body) {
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
  color: #a8a29e;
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

.detail-image-section {
  display: flex;
  flex-direction: column;
  background: linear-gradient(180deg, #fafaf9 0%, #f5f5f4 100%);
  border-radius: 16px;
  padding: 16px;
  margin-bottom: 16px;
}

@media (min-width: 1024px) {
  .detail-image-section {
    flex: 1.4;
    background: #fafaf9;
    justify-content: center;
    padding: 32px;
    min-height: 0;
    margin-bottom: 0;
    border-radius: 0;
  }
}

.detail-image-wrapper {
  width: 100%;
  border-radius: 16px;
  overflow: hidden;
  background: #f5f5f4;
  margin-bottom: 16px;
  position: relative;
}

@media (min-width: 1024px) {
  .detail-image-wrapper {
    border-radius: 20px;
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
  transition: transform 0.3s ease;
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

.image-delete-btn {
  position: absolute;
  top: 12px;
  left: 12px;
  width: 32px;
  height: 32px;
  border-radius: 50%;
  background: rgba(220, 38, 38, 0.85);
  backdrop-filter: blur(6px);
  border: 1.5px solid rgba(255, 255, 255, 0.3);
  color: #ffffff;
  cursor: pointer;
  display: flex;
  align-items: center;
  justify-content: center;
  opacity: 0;
  transition: all 0.2s ease;
  z-index: 5;
}

.detail-image-wrapper:hover .image-delete-btn {
  opacity: 1;
}

@media (hover: none) {
  .image-delete-btn {
    opacity: 1;
  }
}

.image-delete-btn:hover {
  background: rgba(185, 28, 28, 0.95);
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
  background: rgba(68, 64, 60, 0.7);
  backdrop-filter: blur(8px);
  border-radius: 100px;
}

.nav-btn {
  width: 32px;
  height: 32px;
  border: none;
  background: rgba(255, 255, 255, 0.2);
  border-radius: 50%;
  cursor: pointer;
  display: flex;
  align-items: center;
  justify-content: center;
  color: #ffffff;
  transition: all 0.2s ease;
}

.nav-btn:hover {
  background: rgba(255, 255, 255, 0.35);
}

.image-counter {
  font-size: 13px;
  color: #ffffff;
  font-weight: 500;
  min-width: 40px;
  text-align: center;
}

.image-zoom-btn {
  position: absolute;
  top: 12px;
  right: 12px;
  width: 32px;
  height: 32px;
  border-radius: 50%;
  background: rgba(68, 64, 60, 0.75);
  backdrop-filter: blur(6px);
  border: 1.5px solid rgba(255, 255, 255, 0.3);
  color: #ffffff;
  cursor: pointer;
  display: flex;
  align-items: center;
  justify-content: center;
  opacity: 0;
  transition: all 0.2s ease;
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
  background: rgba(87, 83, 78, 0.9);
  transform: scale(1.1);
}

@media (max-width: 767px) {
  .image-delete-btn {
    top: 12px;
    left: 12px;
    right: auto;
  }

  .image-zoom-btn {
    top: 12px;
    right: 12px;
    left: auto;
  }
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
  position: relative;
  width: 64px;
  height: 64px;
  border-radius: 12px;
  flex-shrink: 0;
  cursor: pointer;
  border: 2px solid transparent;
  transition: all 0.2s ease;
  opacity: 0.6;
}

.thumbnail-item:hover {
  opacity: 0.85;
}

.thumbnail-item.active {
  border-color: #44403c;
  opacity: 1;
  box-shadow: 0 0 0 3px rgba(68, 64, 60, 0.1);
}

.thumbnail-item img {
  width: 100%;
  height: 100%;
  object-fit: cover;
  border-radius: inherit;
}

.thumbnail-delete-btn {
  position: absolute;
  top: -5px;
  right: -5px;
  width: 18px;
  height: 18px;
  border-radius: 50%;
  background: #dc2626;
  border: 1.5px solid #ffffff;
  color: #ffffff;
  cursor: pointer;
  display: flex;
  align-items: center;
  justify-content: center;
  opacity: 0;
  transition: all 0.2s ease;
  z-index: 2;
  box-shadow: 0 1px 4px rgba(0, 0, 0, 0.2);
}

.thumbnail-item:hover .thumbnail-delete-btn {
  opacity: 1;
}

@media (hover: none) {
  .thumbnail-delete-btn {
    opacity: 1;
  }
}

.thumbnail-delete-btn:hover {
  background: #b91c1c;
  transform: scale(1.15);
}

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
  }
}

.detail-header {
  display: flex;
  align-items: center;
  justify-content: space-between;
  margin-bottom: 12px;
  flex-wrap: wrap;
  gap: 8px;
}

@media (min-width: 1024px) {
  .detail-header {
    margin-bottom: 20px;
  }
}

.detail-meta-list {
  display: grid;
  grid-template-columns: repeat(2, 1fr);
  gap: 10px;
  margin-bottom: 16px;
}

@media (min-width: 1024px) {
  .detail-meta-list {
    gap: 12px;
    margin-bottom: 24px;
  }
}

.detail-meta-item {
  display: flex;
  flex-direction: column;
  gap: 4px;
  padding: 10px 12px;
  background: #fafaf9;
  border-radius: 10px;
}

@media (min-width: 1024px) {
  .detail-meta-item {
    padding: 12px 14px;
    border-radius: 12px;
  }
}

.detail-meta-label {
  font-size: 11px;
  color: #a8a29e;
  font-weight: 500;
}

.detail-meta-value {
  font-size: 13px;
  color: #44403c;
  font-weight: 600;
}

@media (min-width: 1024px) {
  .detail-meta-value {
    font-size: 14px;
  }
}

.detail-tags-row {
  display: flex;
  gap: 8px;
  align-items: center;
}

.detail-status-tag {
  display: inline-flex;
  align-items: center;
  padding: 4px 12px;
  border-radius: 10px;
  font-size: 13px;
  font-weight: 600;
}

.detail-status-tag.processing { background: #f3f4f6; color: #6b7280; }
.detail-status-tag.mistake { background: #f0fdf4; color: #15803d; }
.detail-status-tag.homework { background: #eff6ff; color: #1d4ed8; }
.detail-status-tag.failed { background: #fef2f2; color: #dc2626; }
.detail-status-tag.default { background: #f5f5f4; color: #57534e; }

.detail-time {
  font-size: 13px;
  color: #a8a29e;
}

@media (min-width: 1024px) {
  .detail-time {
    font-size: 14px;
  }
}

.detail-comments {
  font-size: 14px;
  color: #57534e;
  line-height: 1.6;
  margin-bottom: 16px;
}

@media (min-width: 1024px) {
  .detail-comments {
    font-size: 15px;
    line-height: 1.7;
    margin-bottom: 24px;
  }
}

.homework-detail {
  display: flex;
  flex-direction: column;
  gap: 16px;
  margin-bottom: 16px;
  padding: 16px;
  background: #fafaf9;
  border-radius: 16px;
  border: 1px solid #e7e5e4;
}

@media (min-width: 1024px) {
  .homework-detail {
    margin-bottom: 24px;
    padding: 20px;
  }
}

.homework-score-section {
  display: flex;
  align-items: center;
  gap: 16px;
}

.score-ring {
  width: 72px;
  height: 72px;
  position: relative;
  flex-shrink: 0;
}

.score-ring svg {
  transform: rotate(-90deg);
}

.score-ring-bg {
  fill: none;
  stroke: #e7e5e4;
  stroke-width: 5;
}

.score-ring-fill {
  fill: none;
  stroke: #22c55e;
  stroke-width: 5;
  stroke-linecap: round;
  transition: stroke-dashoffset 0.8s ease;
}

.score-value-absolute {
  position: absolute;
  inset: 0;
  display: flex;
  flex-direction: column;
  align-items: center;
  justify-content: center;
}

.score-value {
  font-size: 20px;
  font-weight: 700;
  color: #15803d;
  line-height: 1;
}

.score-label {
  font-size: 10px;
  color: #22c55e;
  font-weight: 500;
  margin-top: 2px;
}

.score-info {
  display: flex;
  flex-direction: column;
  gap: 4px;
}

.score-status {
  font-size: 14px;
  font-weight: 600;
}

.score-status.excellent { color: #15803d; }
.score-status.good { color: #1d4ed8; }
.score-status.pass { color: #a16207; }
.score-status.fail { color: #dc2626; }

.corrected-time {
  font-size: 12px;
  color: #a8a29e;
}

.teacher-comment {
  display: flex;
  flex-direction: column;
  gap: 8px;
}

.comment-label {
  display: flex;
  align-items: center;
  gap: 6px;
  font-size: 13px;
  font-weight: 600;
  color: #44403c;
}

.comment-label svg {
  color: #a8a29e;
}

.comment-text {
  font-size: 14px;
  color: #57534e;
  line-height: 1.6;
  padding: 12px;
  background: #ffffff;
  border-radius: 12px;
  border: 1px solid #e7e5e4;
}

.detail-tags {
  display: flex;
  gap: 8px;
  flex-wrap: wrap;
}

.detail-tags .tag {
  padding: 4px 12px;
  background: #f5f5f4;
  border-radius: 8px;
  font-size: 12px;
  color: #78716c;
}

@media (min-width: 1024px) {
  .detail-tags {
    gap: 10px;
  }

  .detail-tags .tag {
    padding: 5px 14px;
    font-size: 13px;
    border-radius: 10px;
  }
}

.detail-actions {
  margin-top: 20px;
  padding-top: 16px;
  border-top: 1px solid #f5f5f4;
}

.detail-delete-btn {
  display: flex;
  align-items: center;
  gap: 6px;
  padding: 10px 16px;
  background: #fef2f2;
  color: #dc2626;
  border: 1px solid #fecaca;
  border-radius: 10px;
  font-size: 13px;
  font-weight: 500;
  cursor: pointer;
  transition: all 0.2s ease;
}

.detail-delete-btn:hover {
  background: #fee2e2;
}

.detail-append-btn {
  display: flex;
  align-items: center;
  gap: 6px;
  padding: 10px 16px;
  background: #f5f5f4;
  color: #44403c;
  border: 1px solid #e7e5e4;
  border-radius: 10px;
  font-size: 13px;
  font-weight: 500;
  cursor: pointer;
  transition: all 0.2s ease;
}

.detail-append-btn:hover:not(:disabled) {
  background: #e7e5e4;
}

.detail-append-btn:disabled {
  opacity: 0.5;
  cursor: not-allowed;
}

.file-input {
  display: none;
}

.detail-task-section {
  display: flex;
  flex-direction: column;
  gap: 20px;
  padding: 8px 4px;
}

.task-detail-header {
  display: flex;
  gap: 16px;
  align-items: flex-start;
}

.task-icon-large {
  width: 56px;
  height: 56px;
  border-radius: 14px;
  display: flex;
  align-items: center;
  justify-content: center;
  background: linear-gradient(135deg, #eff6ff 0%, #dbeafe 100%);
  border: 1px solid #bfdbfe;
  flex-shrink: 0;
  font-size: 28px;
}

.task-meta {
  flex: 1;
  min-width: 0;
}

.pdf-preview-section {
  border-radius: 14px;
  overflow: hidden;
  border: 1px solid #e7e5e4;
  background: #f5f5f4;
}

.pdf-iframe {
  width: 100%;
  height: 500px;
  border: none;
  display: block;
}

@media (min-width: 1024px) {
  .pdf-iframe {
    height: 600px;
  }
}

.task-actions {
  display: flex;
  gap: 10px;
  flex-wrap: wrap;
}

.task-action-btn {
  display: inline-flex;
  align-items: center;
  gap: 6px;
  padding: 10px 18px;
  border-radius: 12px;
  font-size: 14px;
  font-weight: 500;
  cursor: pointer;
  transition: all 0.2s ease;
  border: none;
}

.task-action-btn.print {
  background: #44403c;
  color: #ffffff;
}

.task-action-btn.print:hover {
  background: #57534e;
  transform: translateY(-1px);
  box-shadow: 0 4px 12px rgba(68, 64, 60, 0.2);
}

.task-action-btn.open {
  background: #f5f5f4;
  color: #57534e;
  border: 1px solid #e7e5e4;
}

.task-action-btn.open:hover {
  background: #e7e5e4;
}

.task-action-btn.complete {
  background: #f0fdf4;
  color: #15803d;
  border: 1px solid #bbf7d0;
}

.task-action-btn.complete:hover {
  background: #dcfce7;
  border-color: #86efac;
}

@media (max-width: 480px) {
  .task-action-btn {
    padding: 8px 14px;
    font-size: 13px;
  }

  .pdf-iframe {
    height: 350px;
  }
}
</style>
