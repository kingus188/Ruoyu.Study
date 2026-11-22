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
        <div class="detail-image-section" v-if="imageUrls.length > 0">
          <div class="detail-image-wrapper">
            <MistakeImage :src="imageUrls[currentImageIndex]" alt="记录图片" loading="lazy" @click="openImagePreview" />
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
              <MistakeImage :src="thumb" alt="缩略图" loading="lazy" />
            </div>
          </div>
        </div>

        <div class="detail-info">
          <div class="detail-header">
            <span class="detail-time">{{ formatTime(displayRecord.createdAt) }}</span>
          </div>

          <div class="detail-meta-list">
            <div v-if="displayRecord.rootCause || displayRecord.description" class="detail-meta-item">
              <span class="detail-meta-label">错题原因</span>
              <span class="detail-meta-value">{{ displayRecord.rootCause || displayRecord.description }}</span>
            </div>
            <div v-if="reanalyzeStatus && reanalyzeStatus !== 'done'" class="detail-reanalyze-status" :class="`status-${reanalyzeStatus}`">
              <span v-if="reanalyzeStatus === 'pending' || reanalyzeStatus === 'running'" class="status-spinner"></span>
              <span v-if="reanalyzeStatus === 'pending'">AI 分析中</span>
              <span v-else-if="reanalyzeStatus === 'running'">AI 分析中</span>
              <span v-else-if="reanalyzeStatus === 'failed'">AI 重新分析失败</span>
            </div>
            <button
              v-if="canReanalyze"
              class="detail-reanalyze-btn"
              :disabled="isReanalyzing || reanalyzeStatus === 'pending' || reanalyzeStatus === 'running'"
              @click="showReanalyzeModal = true"
            >
              <svg width="14" height="14" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round">
                <polyline points="23 4 23 10 17 10"/>
                <path d="M20.49 15a9 9 0 1 1-2.12-9.36L23 10"/>
              </svg>
              {{ reanalyzeStatus === 'pending' || reanalyzeStatus === 'running' ? 'AI 分析中...' : 'AI 重新分析根因' }}
            </button>
          </div>

          <!-- 重新分析模态框 -->
          <div v-if="showReanalyzeModal" class="modal-overlay" @click.self="closeReanalyzeModal">
            <div class="modal-content">
              <h3 class="modal-title">AI 重新分析根因</h3>
              <p class="modal-desc">
                AI 将结合图片、当前根因和您补充的描述（可选）重新分析。
              </p>
              <textarea
                v-model="reanalyzeNote"
                class="modal-textarea"
                placeholder="补充描述（可选）：例如'学生明显没读懂题意'、'计算过程没错但单位漏了'"
                rows="4"
                maxlength="500"
              ></textarea>
              <div class="modal-actions">
                <button class="modal-btn cancel" :disabled="isReanalyzing" @click="closeReanalyzeModal">取消</button>
                <button class="modal-btn confirm" :disabled="isReanalyzing" @click="handleReanalyze">
                  {{ isReanalyzing ? '分析中...' : '开始分析' }}
                </button>
              </div>
            </div>
          </div>

          <div class="detail-tags">
            <span v-if="displayRecord.subjectName || displayRecord.subject" class="tag">{{ displayRecord.subjectName || displayRecord.subject }}</span>
            <span v-if="displayRecord.gradeName || displayRecord.grade" class="tag">{{ displayRecord.gradeName || displayRecord.grade }}</span>
          </div>
        </div>
      </div>
    </div>
  </BaseDrawer>
</template>

<script setup lang="ts">
import MistakeImage from '@shared/components/common/MistakeImage.vue'
import { ref, computed, watch, onMounted, onUnmounted } from 'vue'
import { useAuth } from '@/composables/useAuth'
import { useStudentContext } from '@shared/composables/useStudentContext'
import { useToast } from '@shared/composables/useToast'
import { useReanalyzePolling } from '@/composables/useReanalyzePolling'
import type { RecordItem } from '@/types'
import { formatTime } from '@shared/utils/record'
import BaseDrawer from '@shared/components/data/BaseDrawer.vue'
import CloseButton from '@shared/components/common/CloseButton.vue'

const props = defineProps<{
  visible: boolean
  record: RecordItem | null
  detailData: RecordItem | null
  loading: boolean
}>()

const emit = defineEmits<{
  close: []
  'open-preview': [urls: string[], index: number]
  reanalyzed: [payload: { itemId: string; newRootCause: string }]
}>()

const currentImageIndex = ref(0)
const thumbnailStrip = ref<HTMLElement | null>(null)
const thumbnailItems = ref<HTMLElement[]>([])

// AI 重新分析状态
const showReanalyzeModal = ref(false)
const reanalyzeNote = ref('')
const isReanalyzing = ref(false) // 仅用于"提交中"按钮转圈；不阻塞 UI
const { apiFetch } = useAuth()
const { currentStudentId } = useStudentContext()
const { showToast } = useToast()
const { canReanalyze, trackJob, loadActiveOnMount, onJobDone, getStatusForItem, clearTerminalStatusForItem } = useReanalyzePolling()

// 当前 item 的 reanalyze 状态（来自轮询）
const reanalyzeStatus = computed(() => {
  const id = displayRecord.value?.id
  if (!id) return null
  return getStatusForItem(id)?.status ?? null
})

onMounted(async () => {
  await loadActiveOnMount()
})

// Job 完成后刷新详情
const unsubscribe = onJobDone(({ itemId, status, newRootCause }) => {
  if (itemId !== displayRecord.value?.id) return
  if (status === 'done') {
    showToast('AI 重新分析成功', 'success')
    // 局部更新：通知父组件只改这个 item 的展示（不刷新整个列表）。
    // 父组件的 handleReanalyzed 会同时更新 list/selectedRecord/detailData，
    // 本组件通过 displayRecord computed 响应 prop 变化。
    emit('reanalyzed', { itemId, newRootCause: newRootCause ?? '' })
    // 1.5s 后清理终态角标（失败状态）；done 状态不显示角标
    setTimeout(() => clearTerminalStatusForItem(itemId), 1500)
  } else if (status === 'failed') {
    showToast('AI 重新分析失败', 'warning')
  }
})

onUnmounted(() => {
  unsubscribe()
})

const displayRecord = computed<RecordItem>(() => {
  return props.detailData || props.record || {} as RecordItem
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

const closeReanalyzeModal = () => {
  // Note: do NOT check isReanalyzing here. The cancel button is disabled
  // when isReanalyzing is true, and the modal-overlay only triggers close
  // via @click.self. Auto-close on success needs to be allowed even though
  // isReanalyzing is still true at that moment (reset in the finally block).
  showReanalyzeModal.value = false
  reanalyzeNote.value = ''
}

const handleReanalyze = async () => {
  if (!displayRecord.value?.id || isReanalyzing.value) return
  isReanalyzing.value = true
  try {
    const params = new URLSearchParams()
    if (currentStudentId.value) {
      params.append('studentId', currentStudentId.value)
    }
    const response = await apiFetch(`/api/mistake/${displayRecord.value.id}/reanalyze?${params}`, {
      method: 'POST',
      headers: { 'Content-Type': 'application/json' },
      body: JSON.stringify({
        teacherDescription: reanalyzeNote.value.trim() || null
      })
    })
    const result = await response.json()
    if (response.status === 202 && result.success && result.data?.jobId) {
      // 异步任务：立即关闭弹窗，jobId 加入轮询集合
      const jobId = result.data.jobId as string
      trackJob(jobId, displayRecord.value.id)
      showToast('AI 重新分析已提交，正在后台处理', 'success')
      closeReanalyzeModal()
    } else {
      showToast(result.message || '重新分析失败', 'warning')
    }
  } catch (e) {
    console.error('Failed to reanalyze root cause:', e)
    showToast('重新分析失败，请稍后重试', 'warning')
  } finally {
    isReanalyzing.value = false
  }
}
</script>

<style>
/* BaseDrawer teleports to <body>, so scoped :deep() rules never reach its container;
   these rules are global and keyed by this drawer's class instead. */
.drawer-overlay > .drawer-container.detail-drawer {
  max-height: 85vh;
}

.drawer-overlay > .drawer-container.detail-drawer .drawer-header {
  padding: 12px 12px 0;
}

.drawer-overlay > .drawer-container.detail-drawer .drawer-handle {
  margin-bottom: 0;
  border-radius: 100px;
}

.drawer-overlay > .drawer-container.detail-drawer .drawer-body {
  padding: 12px 20px max(20px, env(safe-area-inset-bottom));
}

@media (min-width: 768px) {
  .drawer-overlay > .drawer-container.detail-drawer {
    border-radius: var(--radius-xl);
    max-height: 90vh;
  }
  .drawer-overlay > .drawer-container.detail-drawer .drawer-handle {
    display: none;
  }
}

@media (min-width: 1024px) {
  .drawer-overlay > .drawer-container.detail-drawer {
    width: min(1100px, calc(100vw - 48px));
    max-width: none;
  }
  .drawer-overlay > .drawer-container.detail-drawer .drawer-header {
    padding: 12px 12px 0;
  }
  .drawer-overlay > .drawer-container.detail-drawer .drawer-body {
    padding: 0 20px 20px;
  }
}
</style>

<style scoped>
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


.detail-tags {
  display: flex;
  gap: 8px;
  flex-wrap: wrap;
  margin-top: 16px;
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
.detail-tags-row {
  display: flex;
  gap: 8px;
  align-items: center;
}

.detail-time {
  font-size: 13px;
  color: var(--color-text-muted);
}

@media (min-width: 1024px) {
  .detail-time {
    font-size: 14px;
  }
}

.detail-meta-list {
  display: grid;
  /* One column: the root cause is a sentence, and the reanalyze action sits below it. */
  grid-template-columns: minmax(0, 1fr);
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

.detail-reanalyze-btn {
  display: inline-flex;
  align-items: center;
  gap: 6px;
  margin-top: 12px;
  padding: 8px 14px;
  background: var(--color-accent-blue-bg, #eff6ff);
  color: var(--color-accent-blue, #1e40af);
  border: 1px solid var(--color-accent-blue-border, #bfdbfe);
  border-radius: 8px;
  font-size: 13px;
  font-weight: 500;
  cursor: pointer;
  transition: all 0.2s var(--ease-out-quart, ease);
  align-self: flex-start;
  justify-self: start;
}

.detail-reanalyze-btn:hover:not(:disabled) {
  background: var(--color-accent-blue-border, #bfdbfe);
}

.detail-reanalyze-btn:disabled {
  opacity: 0.6;
  cursor: not-allowed;
}

.detail-reanalyze-status {
  margin-top: 12px;
  display: flex;
  align-items: center;
  gap: 8px;
  padding: 8px 12px;
  border-radius: 8px;
  font-size: 12px;
  line-height: 1.4;
  align-self: flex-start;
  justify-self: start;
}

.detail-reanalyze-status.status-pending,
.detail-reanalyze-status.status-running {
  background: #eff6ff;
  color: #1e40af;
  border: 1px solid #bfdbfe;
}

.detail-reanalyze-status.status-failed {
  background: #fef2f2;
  color: #991b1b;
  border: 1px solid #fecaca;
}

.detail-reanalyze-status .status-spinner {
  width: 12px;
  height: 12px;
  border: 2px solid currentColor;
  border-top-color: transparent;
  border-radius: 50%;
  animation: detail-spin 1s linear infinite;
  flex-shrink: 0;
}

@keyframes detail-spin {
  to { transform: rotate(360deg); }
}

.modal-overlay {
  position: fixed;
  inset: 0;
  background: rgba(0, 0, 0, 0.5);
  display: flex;
  align-items: center;
  justify-content: center;
  z-index: 1000;
  padding: 16px;
}

.modal-content {
  background: var(--color-surface-elevated, #fff);
  border-radius: 12px;
  padding: 20px;
  max-width: 480px;
  width: 100%;
  box-shadow: 0 10px 40px rgba(0, 0, 0, 0.2);
}

.modal-title {
  margin: 0 0 8px 0;
  font-size: 16px;
  font-weight: 600;
  color: var(--color-text-primary);
}

.modal-desc {
  margin: 0 0 12px 0;
  font-size: 13px;
  line-height: 1.5;
  color: var(--color-text-secondary);
}

.modal-textarea {
  width: 100%;
  padding: 10px 12px;
  border: 1px solid var(--color-border);
  border-radius: 8px;
  font-family: inherit;
  font-size: 13px;
  line-height: 1.5;
  resize: vertical;
  margin-bottom: 16px;
  background: var(--color-surface);
  color: var(--color-text-primary);
}

.modal-actions {
  display: flex;
  justify-content: flex-end;
  gap: 8px;
}

.modal-btn {
  padding: 8px 16px;
  border-radius: 8px;
  font-size: 13px;
  font-weight: 500;
  cursor: pointer;
  border: 1px solid transparent;
  transition: all 0.2s var(--ease-out-quart, ease);
}

.modal-btn.cancel {
  background: var(--color-surface-subtle, #f5f5f4);
  color: var(--color-text-secondary, #57534e);
  border-color: var(--color-border, #e7e5e4);
}

.modal-btn.cancel:hover:not(:disabled) {
  background: var(--color-border, #e7e5e4);
}

.modal-btn.confirm {
  background: var(--color-brand, #1e40af);
  color: var(--color-surface-elevated, #fff);
}

.modal-btn.confirm:hover:not(:disabled) {
  filter: brightness(0.92);
}

.modal-btn:disabled {
  opacity: 0.6;
  cursor: not-allowed;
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
</style>
