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
            <div v-if="showDelete && canDelete" class="image-delete-btn" @click.stop="$emit('delete-image', currentImageIndex)">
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
                v-if="showDelete && canDelete"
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
              <span v-if="statusLabel" class="detail-status-tag" :class="statusClass">
                {{ statusLabel }}
              </span>
            </div>
            <span class="detail-time">{{ formatTime(displayRecord.createdAt) }}</span>
          </div>

          <div class="detail-meta-list">
            <div v-if="displayRecord.knowledgePoint" class="detail-meta-item">
              <span class="detail-meta-label">知识点</span>
              <span class="detail-meta-value">{{ displayRecord.knowledgePoint }}</span>
            </div>
            <div v-if="displayRecord.errorType && displayRecord.errorType !== '其他'" class="detail-meta-item">
              <span class="detail-meta-label">错误类型</span>
              <span class="detail-meta-value">{{ displayRecord.errorType }}</span>
            </div>
            <div v-if="displayRecord.description" class="detail-meta-item">
              <span class="detail-meta-label">错题原因</span>
              <span class="detail-meta-value">{{ displayRecord.description }}</span>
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

          <div v-if="showDelete && canDelete" class="detail-actions">
            <button class="detail-delete-btn" @click="$emit('delete-record', record)">
              <svg width="14" height="14" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round">
                <polyline points="3 6 5 6 21 6"/>
                <path d="M19 6v14a2 2 0 0 1-2 2H7a2 2 0 0 1-2-2V6m3 0V4a2 2 0 0 1 2-2h4a2 2 0 0 1 2 2v2"/>
              </svg>
              删除此记录
            </button>
            <button
              v-if="canResubmit"
              class="detail-resubmit-btn"
              :disabled="isResubmitting"
              @click="handleResubmit"
            >
              <svg width="14" height="14" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round">
                <polyline points="23 4 23 10 17 10"/>
                <path d="M20.49 15a9 9 0 1 1-2.12-9.36L23 10"/>
              </svg>
              {{ isResubmitting ? '提交中...' : '再次提交' }}
            </button>
          </div>

          <div v-if="canAppendImages" class="detail-actions">
            <button class="detail-append-btn" @click="showAppendDrawer = true">
              <svg width="14" height="14" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round">
                <line x1="12" y1="5" x2="12" y2="19"/>
                <line x1="5" y1="12" x2="19" y2="12"/>
              </svg>
              追加图片
            </button>
          </div>
        </div>
      </div>
    </div>

    <AppendImages
      :visible="showAppendDrawer"
      :record-id="record?.id || null"
      :current-image-count="imageUrls.length"
      @close="showAppendDrawer = false"
      @append-success="handleAppendSuccess"
    />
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
import AppendImages from './AppendImages.vue'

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
  'resubmitted': [record: RecordItem]
}>()

const { apiFetch, selectedStudent } = useAuth()
const { showToast } = useToast()

const currentImageIndex = ref(0)
const thumbnailStrip = ref<HTMLElement | null>(null)
const thumbnailItems = ref<HTMLElement[]>([])
const showAppendDrawer = ref(false)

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

watch(imageUrls, (newUrls) => {
  if (newUrls.length === 0) {
    currentImageIndex.value = 0
  } else if (currentImageIndex.value >= newUrls.length) {
    currentImageIndex.value = newUrls.length - 1
  }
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
  if (r.type === 'mistake') return '' // 错题本不显示状态标签
  if (r.status === 'pending' || r.status === 'processing') return 'processing'
  if (r.status === 'failed') return 'failed'
  if (r.status === 'returned') return 'returned'
  if (r.type === 'homework') return 'homework'
  return 'default'
})

const statusLabel = computed(() => {
  const r = displayRecord.value
  if (!r) return ''
  // 错题本不显示状态标签
  if (r.type === 'mistake') return ''
  const map: Record<string, string> = {
    pending: '待系统处理',
    processing: '待系统处理',
    completed: r.type === 'upload' ? '已完成' : '作业',
    failed: '处理失败',
    returned: '已退回',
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
  return r.status === 'returned'
})

const canDelete = computed(() => {
  const r = displayRecord.value
  if (!r) return false
  return r.status === 'returned'
})

// 仅在 returned 状态且非任务/错题时允许再次提交
const canResubmit = computed(() => {
  const r = displayRecord.value
  if (!r) return false
  if (isTask.value) return false
  if (r.type === 'mistake') return false
  return r.status === 'returned'
})

const isResubmitting = ref(false)

const handleResubmit = async () => {
  const r = displayRecord.value
  if (!r?.id || isResubmitting.value) return

  isResubmitting.value = true
  try {
    const params = new URLSearchParams()
    if (selectedStudent.value?.id) params.append('studentId', selectedStudent.value.id)
    const response = await apiFetch(`/api/upload-record/${r.id}/resubmit?${params}`, {
      method: 'POST',
    })
    const result = await response.json()
    if (result.success) {
      showToast(result.message || '已重新提交，等待处理', 'success')
      emit('resubmitted', r)
    } else {
      showToast(result.message || '再次提交失败', 'warning')
    }
  } catch (error) {
    showToast('再次提交失败，请稍后重试', 'warning')
  } finally {
    isResubmitting.value = false
  }
}

const handleAppendSuccess = () => {
  showAppendDrawer.value = false
  emit('images-appended')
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
    border-radius: var(--radius-xl);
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

.detail-image-section {
  display: flex;
  flex-direction: column;
  background: linear-gradient(180deg, var(--color-surface) 0%, var(--color-surface-subtle) 100%);
  border-radius: var(--radius-lg);
  padding: 16px;
  margin-bottom: 16px;
}

@media (min-width: 1024px) {
  .detail-image-section {
    flex: 1.4;
    background: var(--color-surface);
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
  background: var(--color-surface-subtle);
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

.image-delete-btn {
  position: absolute;
  top: 12px;
  left: 12px;
  width: 32px;
  height: 32px;
  border-radius: 50%;
  background: color-mix(in srgb, var(--color-accent-red) 85%, transparent);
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

.detail-image-wrapper:hover .image-delete-btn {
  opacity: 1;
}

@media (hover: none) {
  .image-delete-btn {
    opacity: 1;
  }
}

.image-delete-btn:hover {
  background: color-mix(in srgb, var(--color-accent-red) 95%, transparent);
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
  border-radius: var(--radius-md);
  flex-shrink: 0;
  cursor: pointer;
  border: 2px solid transparent;
  transition: all 0.2s var(--ease-out-quart);
  opacity: 0.6;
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

.thumbnail-delete-btn {
  position: absolute;
  top: -5px;
  right: -5px;
  width: 18px;
  height: 18px;
  border-radius: 50%;
  background: var(--color-accent-red);
  border: 1.5px solid var(--color-surface-elevated);
  color: var(--color-surface-elevated);
  cursor: pointer;
  display: flex;
  align-items: center;
  justify-content: center;
  opacity: 0;
  transition: all 0.2s var(--ease-out-quart);
  z-index: 2;
  box-shadow: 0 1px 4px color-mix(in srgb, var(--color-text-primary) 20%, transparent);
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
  background: var(--color-accent-red);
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
  background: var(--color-surface);
  border-radius: 10px;
}

@media (min-width: 1024px) {
  .detail-meta-item {
    padding: 12px 14px;
    border-radius: var(--radius-md);
  }
}

.detail-meta-label {
  font-size: 11px;
  color: var(--color-text-muted);
  font-weight: 500;
}

.detail-meta-value {
  font-size: 13px;
  color: var(--color-brand);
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

.detail-status-tag.processing { background: var(--color-surface-subtle); color: var(--color-text-tertiary); }
.detail-status-tag.mistake { background: var(--color-accent-green-bg); color: var(--color-accent-green); }
.detail-status-tag.homework { background: var(--color-accent-blue-bg); color: var(--color-accent-blue); }
.detail-status-tag.failed { background: var(--color-accent-red-bg); color: var(--color-accent-red); }
.detail-status-tag.default { background: var(--color-surface-subtle); color: var(--color-text-secondary); }

.detail-time {
  font-size: 13px;
  color: var(--color-text-muted);
}

@media (min-width: 1024px) {
  .detail-time {
    font-size: 14px;
  }
}

.detail-comments {
  font-size: 14px;
  color: var(--color-text-secondary);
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
  background: var(--color-surface);
  border-radius: var(--radius-lg);
  border: 1px solid var(--color-border);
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
  stroke: var(--color-border);
  stroke-width: 5;
}

.score-ring-fill {
  fill: none;
  stroke: var(--color-accent-green);
  stroke-width: 5;
  stroke-linecap: round;
  transition: stroke-dashoffset 0.8s var(--ease-out-quart);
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
  color: var(--color-accent-green);
  line-height: 1;
}

.score-label {
  font-size: 10px;
  color: var(--color-accent-green);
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

.score-status.excellent { color: var(--color-accent-green); }
.score-status.good { color: var(--color-accent-blue); }
.score-status.pass { color: var(--color-accent-yellow); }
.score-status.fail { color: var(--color-accent-red); }

.corrected-time {
  font-size: 12px;
  color: var(--color-text-muted);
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
  color: var(--color-brand);
}

.comment-label svg {
  color: var(--color-text-muted);
}

.comment-text {
  font-size: 14px;
  color: var(--color-text-secondary);
  line-height: 1.6;
  padding: 12px;
  background: var(--color-surface-elevated);
  border-radius: var(--radius-md);
  border: 1px solid var(--color-border);
}

.detail-tags {
  display: flex;
  gap: 8px;
  flex-wrap: wrap;
}

.detail-tags .tag {
  padding: 4px 12px;
  background: var(--color-surface-subtle);
  border-radius: var(--radius-sm);
  font-size: 12px;
  color: var(--color-text-tertiary);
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
  border-top: 1px solid var(--color-surface-subtle);
  display: flex;
  flex-wrap: wrap;
  gap: 10px;
}

.detail-delete-btn {
  display: flex;
  align-items: center;
  gap: 6px;
  padding: 10px 16px;
  background: var(--color-accent-red-bg);
  color: var(--color-accent-red);
  border: 1px solid var(--color-accent-red-border);
  border-radius: 10px;
  font-size: 13px;
  font-weight: 500;
  cursor: pointer;
  transition: all 0.2s var(--ease-out-quart);
}

.detail-delete-btn:hover {
  background: color-mix(in srgb, var(--color-accent-red-bg) 80%, var(--color-surface-elevated));
}

.detail-append-btn {
  display: flex;
  align-items: center;
  gap: 6px;
  padding: 10px 16px;
  background: var(--color-surface-subtle);
  color: var(--color-brand);
  border: 1px solid var(--color-border);
  border-radius: 10px;
  font-size: 13px;
  font-weight: 500;
  cursor: pointer;
  transition: all 0.2s var(--ease-out-quart);
}

.detail-append-btn:hover {
  background: var(--color-border);
}

.detail-resubmit-btn {
  display: flex;
  align-items: center;
  gap: 6px;
  padding: 10px 16px;
  background: var(--color-brand);
  color: var(--color-surface-elevated);
  border: 1px solid var(--color-brand);
  border-radius: 10px;
  font-size: 13px;
  font-weight: 500;
  cursor: pointer;
  transition: all 0.2s var(--ease-out-quart);
}

.detail-resubmit-btn:hover:not(:disabled) {
  background: color-mix(in srgb, var(--color-brand) 85%, var(--color-text-primary));
  transform: translateY(-1px);
  box-shadow: 0 4px 12px color-mix(in srgb, var(--color-brand) 25%, transparent);
}

.detail-resubmit-btn:disabled {
  opacity: 0.6;
  cursor: not-allowed;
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
  background: linear-gradient(135deg, var(--color-accent-blue-bg) 0%, color-mix(in srgb, var(--color-accent-blue-bg), var(--color-accent-blue-border)) 100%);
  border: 1px solid var(--color-accent-blue-border);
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
  border: 1px solid var(--color-border);
  background: var(--color-surface-subtle);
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
  border-radius: var(--radius-md);
  font-size: 14px;
  font-weight: 500;
  cursor: pointer;
  transition: all 0.2s var(--ease-out-quart);
  border: none;
}

.task-action-btn.print {
  background: var(--color-brand);
  color: var(--color-surface-elevated);
}

.task-action-btn.print:hover {
  background: var(--color-text-secondary);
  transform: translateY(-1px);
  box-shadow: 0 4px 12px color-mix(in srgb, var(--color-brand) 20%, transparent);
}

.task-action-btn.open {
  background: var(--color-surface-subtle);
  color: var(--color-text-secondary);
  border: 1px solid var(--color-border);
}

.task-action-btn.open:hover {
  background: var(--color-border);
}

.task-action-btn.complete {
  background: var(--color-accent-green-bg);
  color: var(--color-accent-green);
  border: 1px solid var(--color-accent-green-border);
}

.task-action-btn.complete:hover {
  background: color-mix(in srgb, var(--color-accent-green-bg) 80%, var(--color-surface-elevated));
  border-color: var(--color-accent-green-border);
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
