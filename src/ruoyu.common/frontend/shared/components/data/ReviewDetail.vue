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
            <MistakeImage :src="imageUrls[currentImageIndex]" alt="错题图片" loading="lazy" @click="openImagePreview" />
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
              <MistakeImage :src="url" alt="缩略图" loading="lazy" />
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
            <div v-if="reanalyzeJobStatus" class="reanalyze-status" :class="`status-${reanalyzeJobStatus}`">
              <span v-if="reanalyzeJobStatus === 'pending' || reanalyzeJobStatus === 'running'" class="status-spinner"></span>
              <span v-if="reanalyzeJobStatus === 'pending'">AI 分析中</span>
              <span v-else-if="reanalyzeJobStatus === 'running'">AI 分析中</span>
              <span v-else-if="reanalyzeJobStatus === 'done'">AI 重新分析完成 ✓</span>
              <span v-else-if="reanalyzeJobStatus === 'failed'">AI 重新分析失败：{{ reanalyzeJobError }}</span>
            </div>
            <button
              v-if="canReanalyze"
              class="reanalyze-btn"
              :disabled="isReanalyzing || isSubmitting || reanalyzeJobStatus === 'pending' || reanalyzeJobStatus === 'running'"
              @click="showReanalyzeModal = true"
            >
              <svg width="14" height="14" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round">
                <polyline points="23 4 23 10 17 10"/>
                <path d="M20.49 15a9 9 0 1 1-2.12-9.36L23 10"/>
              </svg>
              {{ reanalyzeJobStatus === 'pending' || reanalyzeJobStatus === 'running' ? 'AI 分析中...' : 'AI 重新分析' }}
            </button>
          </div>

          <!-- Re-analyze modal -->
          <div v-if="showReanalyzeModal" class="modal-overlay" @click.self="closeReanalyzeModal">
            <div class="modal-content">
              <h3 class="modal-title">AI 重新分析根因</h3>
              <p class="modal-desc">
                AI 将结合图片、当前根因和您补充的描述（可选）重新分析。<br/>
                重新分析不会改变审核状态，仅更新根因。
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

          <!-- Return reason modal -->
          <div v-if="showReturnModal" class="modal-overlay" @click.self="closeReturnModal">
            <div class="modal-content">
              <h3 class="modal-title">退回错题</h3>
              <p class="modal-desc">
                请填写退回原因，学生会在退回记录中看到该原因（必填）。
              </p>
              <textarea
                v-model="returnReason"
                class="modal-textarea"
                placeholder="请输入退回原因"
                rows="4"
                maxlength="500"
              ></textarea>
              <div class="modal-actions">
                <button class="modal-btn cancel" :disabled="isSubmitting" @click="closeReturnModal">取消</button>
                <button class="modal-btn confirm" :disabled="isSubmitting || !returnReason.trim()" @click="submitReturn">
                  {{ isSubmitting && submittingAction === 'reject' ? '处理中...' : '确认退回' }}
                </button>
              </div>
            </div>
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
              <span>{{ isSubmitting && submittingAction === 'reject' ? '处理中...' : '退回' }}</span>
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
import MistakeImage from '@shared/components/common/MistakeImage.vue'
import { ref, computed, watch, onMounted, onUnmounted } from 'vue'
import { useAuth } from '@/composables/useAuth'
import { useStudentContext } from '@shared/composables/useStudentContext'
import { useEnumOptions } from '@/composables/useEnumOptions'
import { useToast } from '@shared/composables/useToast'
import { useReanalyzePolling } from '@/composables/useReanalyzePolling'
import { toReanalyzeUiStatus, type ReanalyzeJobUiStatus } from '@/types'
import type { ReviewDetailData } from '@/types'
import { formatTime } from '@shared/utils/record'
import BaseDrawer from '@shared/components/data/BaseDrawer.vue'
import CloseButton from '@shared/components/common/CloseButton.vue'
import ImagePreview from '@shared/components/data/ImagePreview.vue'
import { resolveImageUrl } from '@shared/utils/url'

const props = defineProps<{
  visible: boolean
  itemId: string | null
}>()

const emit = defineEmits<{
  close: []
  reviewed: []
  reanalyzed: [payload: { itemId: string; newRootCause: string }]
}>()

const { apiFetch } = useAuth()
const { currentStudentId } = useStudentContext()
const { enumOptions } = useEnumOptions()
const { showToast } = useToast()
const { canReanalyze, trackJob, getStatusForItem, onJobDone, loadActiveOnMount, clearTerminalStatusForItem } = useReanalyzePolling()

const loading = ref(false)
const detail = ref<ReviewDetailData | null>(null)
const currentImageIndex = ref(0)
const showImagePreview = ref(false)
const isSubmitting = ref(false)
const submittingAction = ref<'confirm' | 'reject' | null>(null)

const editSubject = ref<number>(0)
const editGrade = ref<number>(0)
const editRootCause = ref('')

// AI 重新分析状态
const showReanalyzeModal = ref(false)
const reanalyzeNote = ref('')
const isReanalyzing = ref(false) // 仅用于"提交中"按钮转圈；不阻塞 UI

// 退回原因状态（FR-05: 退回时必填）
const showReturnModal = ref(false)
const returnReason = ref('')
const reanalyzeJobStatus = ref<ReanalyzeJobUiStatus | null>(null)
const reanalyzeJobError = ref<string | null>(null)

// 监听当前 item 的 Job 状态变化（来自 useReanalyzePolling）
const currentItemStatus = computed(() => {
  if (!detail.value?.id) return null
  return getStatusForItem(detail.value.id)
})

watch(currentItemStatus, (status) => {
  if (!status) {
    reanalyzeJobStatus.value = null
    reanalyzeJobError.value = null
    return
  }
  reanalyzeJobStatus.value = status.status
  reanalyzeJobError.value = status.errorMessage ?? null
  if (status.status === 'done' && status.newRootCause) {
    // Job 完成：刷新根因字段
    detail.value = { ...detail.value!, rootCause: status.newRootCause }
    editRootCause.value = status.newRootCause
  }
})

// 监听 onJobDone：弹 toast + 触发上级刷新列表
const unsubscribe = onJobDone(({ itemId, status, newRootCause, errorMessage }) => {
  if (itemId !== detail.value?.id) return
  if (status === 'done') {
    showToast('AI 重新分析成功', 'success')
    if (newRootCause) {
      detail.value = { ...detail.value!, rootCause: newRootCause }
      editRootCause.value = newRootCause
    }
    // 局部更新：通知父组件只改这个 item 的展示，不刷新整个列表。
    // 抽屉保持打开，用户可以继续修改 subject/grade 再点"确认"。
    emit('reanalyzed', { itemId, newRootCause: newRootCause ?? '' })
    // P2-3: 父组件响应后再清理终态角标（短暂保留以便 UI 显示"完成 ✓"）
    setTimeout(() => clearTerminalStatusForItem(itemId), 1500)
  } else if (status === 'failed') {
    showToast(`AI 重新分析失败：${errorMessage ?? '未知错误'}`, 'warning')
  }
})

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

// 组件挂载时拉取教师所有活跃 Job（用于恢复角标）
onMounted(async () => {
  await loadActiveOnMount()
})

onUnmounted(() => {
  unsubscribe()
})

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

const submitReview = async (reviewStatus: number, returnReasonText?: string) => {
  if (!detail.value || isSubmitting.value) return

  isSubmitting.value = true
  submittingAction.value = reviewStatus === 2 ? 'confirm' : 'reject'

  try {
    const body: Record<string, unknown> = {
      id: detail.value.id,
      reviewStatus,
      rootCause: editRootCause.value,
      grade: editGrade.value,
      subject: editSubject.value,
    }
    if (reviewStatus === 3) {
      body.returnReason = returnReasonText ?? ''
    }
    const response = await apiFetch('/api/mistake/review-item', {
      method: 'POST',
      headers: { 'Content-Type': 'application/json' },
      body: JSON.stringify(body),
    })
    const result = await response.json()
    if (result.success) {
      showToast(reviewStatus === 2 ? '已确认' : '已退回', 'success')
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

// FR-05: 退回时弹模态框要求填写退回原因，未填写不允许提交。
const handleReject = () => {
  showReturnModal.value = true
  returnReason.value = ''
}

const closeReturnModal = () => {
  if (isSubmitting.value) return
  showReturnModal.value = false
  returnReason.value = ''
}

const submitReturn = () => {
  const reason = returnReason.value.trim()
  if (!reason) {
    showToast('退回原因不能为空', 'warning')
    return
  }
  showReturnModal.value = false
  void submitReview(3, reason)
}

const closeReanalyzeModal = () => {
  // Note: do NOT check isReanalyzing here. The cancel button is disabled
  // when isReanalyzing is true, and the modal-overlay only triggers close
  // via @click.self (so clicking inside the modal cannot accidentally close).
  // Auto-close on success needs to be allowed even though isReanalyzing is
  // still true at that moment (it's reset in the finally block AFTER close).
  showReanalyzeModal.value = false
  reanalyzeNote.value = ''
}

const handleReanalyze = async () => {
  if (!detail.value || isReanalyzing.value) return
  isReanalyzing.value = true
  try {
    const params = new URLSearchParams()
    if (currentStudentId.value) {
      params.append('studentId', currentStudentId.value)
    }
    const response = await apiFetch(`/api/mistake/${detail.value.id}/reanalyze?${params}`, {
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
      trackJob(jobId, detail.value.id)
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
.drawer-overlay > .drawer-container.review-detail-drawer {
  max-height: 85vh;
}

.drawer-overlay > .drawer-container.review-detail-drawer .drawer-header {
  padding: 12px 12px 0;
}

.drawer-overlay > .drawer-container.review-detail-drawer .drawer-handle {
  margin-bottom: 0;
  border-radius: 100px;
}

.drawer-overlay > .drawer-container.review-detail-drawer .drawer-body {
  padding: 12px 20px max(20px, env(safe-area-inset-bottom));
}

@media (min-width: 768px) {
  .drawer-overlay > .drawer-container.review-detail-drawer {
    border-radius: var(--radius-xl);
    max-height: 90vh;
  }
  .drawer-overlay > .drawer-container.review-detail-drawer .drawer-handle {
    display: none;
  }
}

@media (min-width: 1024px) {
  .drawer-overlay > .drawer-container.review-detail-drawer {
    width: min(1100px, calc(100vw - 48px));
    max-width: none;
  }
  .drawer-overlay > .drawer-container.review-detail-drawer .drawer-header {
    padding: 12px 12px 0;
  }
  .drawer-overlay > .drawer-container.review-detail-drawer .drawer-body {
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

.reanalyze-btn {
  display: inline-flex;
  align-items: center;
  gap: 6px;
  margin-top: 10px;
  padding: 8px 14px;
  background: var(--color-accent-blue-bg, #eff6ff);
  color: var(--color-accent-blue, #1e40af);
  border: 1px solid var(--color-accent-blue-border, #bfdbfe);
  border-radius: 8px;
  font-size: 13px;
  font-weight: 500;
  cursor: pointer;
  transition: all 0.2s var(--ease-out-quart, ease);
}

.reanalyze-btn:hover:not(:disabled) {
  background: var(--color-accent-blue-border, #bfdbfe);
}

.reanalyze-btn:disabled {
  opacity: 0.6;
  cursor: not-allowed;
}

.reanalyze-status {
  margin-top: 10px;
  display: flex;
  align-items: center;
  gap: 8px;
  padding: 8px 12px;
  border-radius: 8px;
  font-size: 12px;
  line-height: 1.4;
}

.reanalyze-status.status-pending,
.reanalyze-status.status-running {
  background: #eff6ff;
  color: #1e40af;
  border: 1px solid #bfdbfe;
}

.reanalyze-status.status-done {
  background: #f0fdf4;
  color: #166534;
  border: 1px solid #bbf7d0;
}

.reanalyze-status.status-failed {
  background: #fef2f2;
  color: #991b1b;
  border: 1px solid #fecaca;
}

.status-spinner {
  width: 12px;
  height: 12px;
  border: 2px solid currentColor;
  border-top-color: transparent;
  border-radius: 50%;
  animation: spin 1s linear infinite;
  flex-shrink: 0;
}

@keyframes spin {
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
