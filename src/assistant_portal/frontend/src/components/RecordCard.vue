<template>
  <div
    class="record-card"
    :class="[`status-${record.status}`, `type-${record.recordType || record.type}`]"
    @click="handleCardClick"
  >
    <div ref="imageContainerRef" class="card-image" @click.stop="handleImageClick">
      <div v-if="imgState.loading.value" class="img-loading" aria-label="图片加载中">
        <div class="img-loading-spinner"></div>
      </div>
      <MistakeImage
        v-if="imgState.shouldLoad.value"
        :src="record.thumbnailUrl || placeholderImage"
        alt="记录图片"
        @load="onImgLoad"
        @error="handleImgError"
      />
      <div v-if="record.imageCount > 1" class="image-count">
        <svg width="12" height="12" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2">
          <rect x="3" y="3" width="18" height="18" rx="2"/>
          <circle cx="8.5" cy="8.5" r="1.5"/>
          <path d="M21 15l-5-5L5 21"/>
        </svg>
        <span>{{ record.imageCount }}</span>
      </div>
    </div>

    <div class="card-info">
      <div class="info-header">
        <div v-if="getStatusLabel(record)" class="header-left">
          <div class="status-tag" :class="getStatusTagClass(record)">
            {{ getStatusLabel(record) }}
          </div>
        </div>
        <div v-else class="header-left header-tags">
          <span v-if="record.subjectName || record.subject" class="subject-pill" :class="getSubjectClass(String(record.subjectName || record.subject))">{{ record.subjectName || record.subject }}</span>
          <span v-if="record.gradeName || record.grade" class="subject-pill default">{{ record.gradeName || record.grade }}</span>
        </div>
        <span class="upload-time">{{ formatTime(record.createdAt) }}</span>
      </div>

      <div v-if="getStatusLabel(record)" class="info-tags-row">
        <span v-if="record.subjectName || record.subject" class="subject-pill" :class="getSubjectClass(String(record.subjectName || record.subject))">{{ record.subjectName || record.subject }}</span>
        <span v-if="record.gradeName || record.grade" class="subject-pill default">{{ record.gradeName || record.grade }}</span>
      </div>

      <!-- Reanalyze Job status badge — applies to both 'mistake' and 'pending' type items.
           useReanalyzePolling is a singleton keyed by item.id, so the status is independent
           of card type. Only shown when a non-terminal job exists for this item. -->
      <div v-if="reanalyzeStatus && reanalyzeStatus !== 'done'" class="reanalyze-badge" :class="`badge-${reanalyzeStatus}`">
        <span v-if="reanalyzeStatus === 'pending' || reanalyzeStatus === 'running'" class="badge-spinner"></span>
        <svg v-else-if="reanalyzeStatus === 'failed'" width="12" height="12" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2">
          <circle cx="12" cy="12" r="10"/>
          <line x1="12" y1="8" x2="12" y2="12"/>
          <line x1="12" y1="16" x2="12.01" y2="16"/>
        </svg>
        <span v-if="reanalyzeStatus === 'pending'">AI 分析中</span>
        <span v-else-if="reanalyzeStatus === 'running'">AI 分析中...</span>
        <span v-else-if="reanalyzeStatus === 'failed'">AI 重新分析失败</span>
      </div>

      <div class="info-body">
        <!-- Pending cards keep the AI root-cause summary (description); reanalysis updates it in place. -->
        <template v-if="record.type === 'pending'">
          <p class="record-comments pending-copy">
            <span class="pending-student">{{ record.studentName || '学生' }}</span>
            <span v-if="!record.description" class="pending-hint">逐条核对原图与 AI 错因</span>
          </p>
          <p v-if="record.description" class="record-comments pending-summary">{{ record.description }}</p>
        </template>
        <p v-else class="record-comments">{{ record.description || recordDesc(record) }}</p>
      </div>
    </div>
  </div>
</template>

<script setup lang="ts">
import MistakeImage from '@shared/components/common/MistakeImage.vue'
import { computed, ref } from 'vue'
import type { RecordItem, ReanalyzeJobUiStatus } from '@/types'
import { formatTime, getSubjectClass } from '@shared/utils/record'
import { useReanalyzePolling } from '@/composables/useReanalyzePolling'
import { useLazyImage } from '@shared/composables/useLazyImage'

const props = defineProps<{
  record: RecordItem
}>()

const emit = defineEmits<{
  'view-detail': [record: RecordItem]
  'view-images': [record: RecordItem]
}>()

const { getStatusForItem } = useReanalyzePolling()

const reanalyzeStatus = computed<ReanalyzeJobUiStatus | null>(() => {
  const s = getStatusForItem(props.record.id)
  return s?.status ?? null
})

const placeholderImage = 'data:image/svg+xml,%3Csvg xmlns=%22http://www.w3.org/2000/svg%22 width=%2288%22 height=%2288%22%3E%3Crect width=%2288%22 height=%2288%22 fill=%22%23f1f5f9%22/%3E%3C/svg%3E'

const imageContainerRef = ref<HTMLElement | null>(null)
const { state: imgState, onLoad: onImgLoad, onError: onImgError } = useLazyImage(imageContainerRef)

// On error: update lazy state and swap to placeholder so the card still renders something coherent.
const handleImgError = (e: Event) => {
  onImgError()
  ;(e.target as HTMLImageElement).src = placeholderImage
}

const getStatusLabel = (record: RecordItem): string => {
  if (record.type === 'pending') return '待审核'
  if (record.type === 'mistake') return ''
  const map: Record<string, string> = {
    processing: '处理中',
    completed: '待老师确认',
    failed: '处理失败',
    returned: '已退回',
    pending: '待处理',
  }
  return map[record.status] || record.status
}

const getStatusTagClass = (record: RecordItem): string => {
  if (record.status === 'processing') return 'processing'
  if (record.status === 'failed') return 'failed'
  if (record.status === 'returned') return 'returned'
  if (record.status === 'pending') return 'pending'
  if (record.type === 'mistake') return ''
  return 'default'
}


const recordDesc = (record: RecordItem): string => {
  if (record.type === 'mistake') return record.description || ''
  const map: Record<string, string> = {
    processing: '正在识别题目、学科与错因。',
    completed: 'AI 已完成识别，等待老师确认。',
    pending: '等待系统处理。',
    failed: '图片质量或服务异常，重新上传后可再次识别。',
    returned: String(record.returnReason || '老师已退回，请补拍或重新上传。'),
  }
  return map[record.status] || '点击查看记录详情。'
}

const handleCardClick = () => {
  emit('view-detail', props.record)
}

const handleImageClick = () => {
  emit('view-images', props.record)
}
</script>

<style scoped>
.record-card {
  display: flex;
  gap: 14px;
  padding: 14px;
  background: var(--color-surface-elevated);
  border: 1px solid var(--color-border);
  border-radius: var(--radius-lg);
  cursor: pointer;
  transition: all 0.3s var(--ease-out-quart);
  position: relative;
  box-shadow: var(--shadow-rest);
}

.record-card:hover {
  border-color: var(--color-border-hover);
  transform: translateY(-2px);
  box-shadow: var(--shadow-hover);
}

.record-card.status-processing {
  border-color: var(--color-border);
  background: var(--color-surface-elevated);
}

.record-card.status-failed,
.record-card.status-returned {
  border-color: var(--color-accent-orange-border);
  background: var(--color-surface-elevated);
  box-shadow: inset 3px 0 0 var(--color-accent-orange), var(--shadow-rest);
}

.record-card.status-failed:hover,
.record-card.status-returned:hover {
  border-color: var(--color-accent-orange-border);
  box-shadow: 0 8px 24px -6px color-mix(in srgb, var(--color-accent-orange) 8%, transparent);
}

.card-image {
  position: relative;
  width: 96px;
  height: 96px;
  border-radius: 14px;
  overflow: hidden;
  flex-shrink: 0;
  background: var(--color-surface-subtle);
}

.card-image img {
  width: 100%;
  height: 100%;
  object-fit: cover;
  display: block;
  transition: transform 0.3s var(--ease-out-quart);
}

.record-card:hover .card-image img {
  transform: scale(1.03);
}

.img-loading {
  position: absolute;
  inset: 0;
  display: flex;
  align-items: center;
  justify-content: center;
  background: var(--color-surface-subtle);
}

.img-loading-spinner {
  width: 22px;
  height: 22px;
  border: 2px solid var(--color-border);
  border-top-color: var(--color-brand);
  border-radius: 50%;
  animation: card-img-spin 0.8s linear infinite;
}

@keyframes card-img-spin {
  to { transform: rotate(360deg); }
}

.image-count {
  position: absolute;
  top: 6px;
  right: 6px;
  display: flex;
  align-items: center;
  gap: 2px;
  padding: 2px 6px;
  background: color-mix(in srgb, var(--color-brand) 70%, transparent);
  backdrop-filter: blur(4px);
  border-radius: 6px;
  color: var(--color-surface-elevated);
  font-size: 11px;
  font-weight: 500;
}

.card-info {
  flex: 1;
  min-width: 0;
  display: flex;
  flex-direction: column;
  justify-content: flex-start;
  gap: 4px;
}

.info-header {
  display: flex;
  align-items: center;
  justify-content: space-between;
  gap: 8px;
}

.header-left {
  display: inline-flex;
  align-items: center;
  gap: 6px;
  flex-shrink: 0;
}

.header-tags {
  flex-wrap: wrap;
}

.status-tag {
  display: inline-flex;
  align-items: center;
  gap: 4px;
  padding: 3px 10px;
  border-radius: var(--radius-sm);
  font-size: 12px;
  font-weight: 600;
}

.status-tag.processing { background: var(--color-surface-subtle); color: var(--color-text-muted); }
.status-tag.mistake { background: var(--color-accent-green-bg); color: var(--color-accent-green); }
.status-tag.failed { background: var(--color-accent-red-bg); color: var(--color-accent-red); }
.status-tag.returned { background: var(--color-accent-orange-bg); color: var(--color-accent-orange); }
.status-tag.pending { background: var(--color-accent-blue-bg); color: var(--color-accent-blue); }
.status-tag.default { background: var(--color-surface-subtle); color: var(--color-text-secondary); }

.upload-time {
  font-size: 11px;
  color: var(--color-text-muted);
  background: var(--color-surface);
  padding: 2px 6px;
  border-radius: 6px;
  flex-shrink: 0;
  margin-left: auto;
  letter-spacing: 0.01em;
}

.info-tags-row {
  display: flex;
  gap: 6px;
  flex-wrap: wrap;
  margin-bottom: 8px;
}

.subject-pill {
  padding: 2px 8px;
  border-radius: 6px;
  font-size: 11px;
  font-weight: 600;
  letter-spacing: 0.02em;
  border: 1px solid transparent;
}

.subject-pill.math { background: var(--color-accent-blue-bg); color: var(--color-accent-blue); border-color: var(--color-accent-blue-border); }
.subject-pill.chinese { background: var(--color-accent-yellow-bg); color: var(--color-accent-yellow); border-color: var(--color-accent-yellow-border); }
.subject-pill.english { background: var(--color-accent-green-bg); color: var(--color-accent-green); border-color: var(--color-accent-green-border); }
.subject-pill.physics { background: var(--color-accent-orange-bg); color: var(--color-accent-orange); border-color: var(--color-accent-orange-border); }
.subject-pill.chemistry { background: #fdf4ff; color: #a21caf; border-color: #f0abfc; }
.subject-pill.biology { background: var(--color-accent-green-bg); color: var(--color-accent-green); border-color: var(--color-accent-green-border); }
.subject-pill.history { background: var(--color-accent-red-bg); color: var(--color-accent-red); border-color: var(--color-accent-red-border); }
.subject-pill.geography { background: var(--color-accent-blue-bg); color: var(--color-accent-blue); border-color: var(--color-accent-blue-border); }
.subject-pill.politics { background: #faf5ff; color: #7c3aed; border-color: #ddd6fe; }
.subject-pill.default { background: var(--color-surface-subtle); color: var(--color-text-secondary); border-color: var(--color-border); }

.reanalyze-badge {
  display: inline-flex;
  align-items: center;
  gap: 4px;
  padding: 3px 8px;
  border-radius: 6px;
  font-size: 11px;
  font-weight: 500;
  margin-top: 4px;
  width: fit-content;
}

.reanalyze-badge.badge-pending,
.reanalyze-badge.badge-running {
  background: #eff6ff;
  color: #1e40af;
  border: 1px solid #bfdbfe;
}

.reanalyze-badge.badge-failed {
  background: #fef2f2;
  color: #991b1b;
  border: 1px solid #fecaca;
}

.badge-spinner {
  width: 10px;
  height: 10px;
  border: 2px solid currentColor;
  border-top-color: transparent;
  border-radius: 50%;
  animation: badge-spin 1s linear infinite;
  flex-shrink: 0;
}

@keyframes badge-spin {
  to { transform: rotate(360deg); }
}

.info-body {
  flex: 1;
  min-width: 0;
}

.record-comments {
  font-size: 13.5px;
  color: var(--color-text-secondary);
  line-height: 1.65;
  display: -webkit-box;
  -webkit-line-clamp: 2;
  -webkit-box-orient: vertical;
  overflow: hidden;
}

.record-card.status-failed .record-comments {
  color: var(--color-accent-red);
}

@media (max-width: 480px) {
  .record-card {
    gap: 12px;
    padding: 12px;
  }

  .card-image {
    width: 76px;
    height: 76px;
    border-radius: 10px;
  }
}

@media (min-width: 768px) {
  .card-image {
    width: 108px;
    height: 108px;
    border-radius: var(--radius-lg);
  }
}

.pending-copy {
  display: flex;
  align-items: center;
  gap: 7px;
  min-height: 20px;
  font-size: 11.5px;
  color: var(--color-text-tertiary);
}

.pending-student {
  color: var(--color-text-primary);
  font-weight: 500;
}

.pending-hint {
  position: relative;
  padding-left: 8px;
  color: var(--color-text-muted);
}

.pending-hint::before {
  content: "·";
  position: absolute;
  left: 0;
  color: var(--color-border-hover);
}

.pending-summary {
  margin-top: 2px;
}

</style>
