<template>
  <div
    class="upload-card"
    :class="`status-${record.status}`"
    role="button"
    :tabindex="locked ? -1 : 0"
    :aria-disabled="locked || undefined"
    :aria-label="locked ? statusLabel : `查看上传记录，${statusLabel}`"
    @click="!locked && emit('view-detail', record)"
    @keydown.space.self.prevent="!locked && emit('view-detail', record)"
    @keydown.enter.self.prevent="!locked && emit('view-detail', record)"
  >
    <span ref="imageContainerRef" class="upload-thumb" @click.stop="!locked && emit('view-images', record)">
      <template v-if="record.type === 'extraction'">
        <img v-if="thumbnail && thumbnail !== brokenThumbnail" :key="thumbnail" :src="thumbnail" alt="" @error="onThumbnailError" />
        <svg v-else-if="!record.thumbnailUrl || thumbnailFailed || thumbnail && thumbnail === brokenThumbnail" class="worksheet-icon" aria-hidden="true" width="32" height="36" viewBox="0 0 24 28" fill="none" stroke="currentColor" stroke-width="1.4" stroke-linecap="round" stroke-linejoin="round">
          <path d="M5 2h10l5 5v17H5zM15 2v6h5M8.5 12h8M8.5 16h8M8.5 20h5"/>
        </svg>
      </template>
      <img
        v-else-if="imgState.shouldLoad.value"
        :src="record.thumbnailUrl || placeholderImage"
        alt=""
        @load="onImgLoad"
        @error="handleImgError"
      />
      <span v-if="record.imageCount > 1" class="upload-thumb-badge">{{ record.imageCount }} 图</span>
    </span>

    <span class="upload-main">
      <span class="upload-top">
        <span class="upload-status">{{ statusLabel }}</span>
        <span class="upload-time">{{ timeLabel }}</span>
      </span>
      <span class="upload-title">{{ record.imageCount || 1 }} 张图片</span>
      <span v-if="record.status === 'returned'" class="upload-desc">{{ record.returnReason || '教师已退回此记录，请重新上传' }}</span>
      <span v-if="!['processing', 'completed', 'reanalysisQueued', 'reanalysisRunning'].includes(record.status)" class="upload-foot">
        <button
          v-if="record.status === 'returned'"
          type="button"
          class="upload-action primary"
          @click.stop="emit('view-detail', record)"
        >处理</button>
        <button
          v-else-if="record.status === 'awaitingStart' && canStart && !reviewer"
          type="button"
          class="upload-action primary"
          :disabled="starting"
          :aria-busy="starting || undefined"
          @click.stop="emit('start', record)"
        >{{ starting ? '正在开始…' : '分析' }}</button>
        <span v-else-if="record.status === 'awaitingStart'" class="upload-activity">等待开始分析</span>
        <button
          v-else-if="record.status === 'failed'"
          type="button"
          class="upload-action"
          @click.stop="record.type === 'extraction' || reviewer || !canUpload ? emit('view-detail', record) : emit('reupload', record)"
        >{{ reviewer || !canUpload ? '查看详情' : record.type === 'extraction' ? '查看并处理' : '重新上传照片' }}</button>
        <span v-else-if="record.status === 'recognized' || record.status === 'reanalysisFailed'" class="upload-activity">{{ record.type === 'extraction' ? '查看结果' : '去核对' }} ›</span>
        <span v-else-if="record.status === 'unknown'" class="upload-activity">查看结果 ›</span>
        <span v-else class="upload-activity">
          <span class="upload-spinner" aria-hidden="true"></span>
          {{ record.type === 'extraction' && record.status === 'pending' ? '排队中' : '识别中' }}
        </span>
      </span>
    </span>
  </div>
</template>

<script setup lang="ts">
import { computed, ref } from 'vue'
import type { UploadCardRecord as RecordItem } from '../../types/emenda'
import { useLazyImage } from '@shared/composables/useLazyImage'
import { useProtectedMistakeImage } from '@shared/composables/useProtectedMistakeImage'
import { useAuth } from '@/composables/useAuth'

const props = defineProps<{
  record: RecordItem
  reviewer?: boolean
  canUpload?: boolean
  canStart?: boolean
  starting?: boolean
}>()

const emit = defineEmits<{
  'view-detail': [record: RecordItem]
  'view-images': [record: RecordItem]
  'reupload': [record: RecordItem]
  'start': [record: RecordItem]
}>()

const placeholderImage = 'data:image/svg+xml,%3Csvg xmlns=%22http://www.w3.org/2000/svg%22 width=%2288%22 height=%2288%22%3E%3Crect width=%2288%22 height=%2288%22 fill=%22%23f5f5f4%22/%3E%3C/svg%3E'

const imageContainerRef = ref<HTMLElement | null>(null)
const { state: imgState, onLoad: onImgLoad, onError: onImgError } = useLazyImage(imageContainerRef)
const { apiFetch, authToken, selectedStudent } = useAuth()
const studentId = computed(() => selectedStudent.value?.id ?? null)
const source = computed(() => props.record.type === 'extraction' && imgState.shouldLoad.value
  ? props.record.thumbnailUrl : undefined)
const { display: thumbnail, failed: thumbnailFailed } = useProtectedMistakeImage(source, authToken, studentId, apiFetch)
const brokenThumbnail = ref<string>()
function onThumbnailError(event: Event) {
  brokenThumbnail.value = (event.currentTarget as HTMLImageElement).src
}

const handleImgError = (e: Event) => {
  onImgError()
  ;(e.target as HTMLImageElement).src = placeholderImage
}

// The BFF maps Student UnderReview to "completed": the AI is done and a teacher still has to confirm.
const STATUS_LABELS: Record<string, string> = {
  reanalysisQueued: '重新分析已排队',
  reanalysisRunning: '正在重新分析',
  reanalysisFailed: '重新分析失败',
  awaitingStart: '待分析',
  pending: '等待处理',
  recognized: '识别完成',
  unknown: '状态待确认',
  processing: '系统处理中',
  completed: '待老师确认',
  failed: '处理失败',
  returned: '老师已退回',
}
const locked = computed(() => props.record.type === 'extraction' &&
  ['awaitingStart', 'pending', 'processing', 'reanalysisQueued', 'reanalysisRunning'].includes(props.record.status))
const adjustmentLabels: Record<string, string> = {
  reanalysisQueued: '单题修改已排队', reanalysisRunning: '正在修改题目', reanalysisFailed: '单题修改失败',
}
const statusLabel = computed(() => (props.record.reanalysisScope === 'question' && adjustmentLabels[props.record.status])
  || STATUS_LABELS[props.record.status] || props.record.status)

const timeLabel = computed(() => {
  if (!props.record.createdAt) return ''
  const date = new Date(props.record.createdAt)
  if (Number.isNaN(date.getTime())) return ''
  const time = `${String(date.getHours()).padStart(2, '0')}:${String(date.getMinutes()).padStart(2, '0')}`
  const startOfDay = (d: Date) => new Date(d.getFullYear(), d.getMonth(), d.getDate()).getTime()
  const days = Math.round((startOfDay(new Date()) - startOfDay(date)) / 86400000)
  if (days === 0) return `今天 ${time}`
  if (days === 1) return `昨天 ${time}`
  return `${date.getMonth() + 1}月${date.getDate()}日 ${time}`
})
</script>

<style scoped>
.upload-card {
  --status-color: var(--color-text-tertiary);
  --status-bg: var(--color-surface-subtle);
  --status-border: var(--color-border);
  position: relative;
  display: flex;
  gap: 14px;
  width: 100%;
  height: 100%;
  /* Upload record cards fill their grid row; other lists keep their own sizing. */
  align-self: stretch;
  padding: 12px 14px 12px 16px;
  overflow: hidden;
  border: 1px solid var(--color-border);
  border-radius: 14px;
  background: var(--color-surface-elevated);
  box-shadow: var(--shadow-rest);
  text-align: left;
  cursor: pointer;
  transition: border-color 0.2s var(--ease-out-quart), transform 0.3s var(--ease-out-quart), box-shadow 0.3s var(--ease-out-quart);
}

.upload-card::before {
  content: "";
  position: absolute;
  inset: 10px auto 10px 0;
  width: 3px;
  border-radius: 2px;
  background: var(--status-color);
  opacity: 0.85;
}

.upload-card[aria-disabled="true"] { cursor: default; }

.upload-card.status-reanalysisQueued,
.upload-card.status-reanalysisRunning,
.upload-card.status-processing,
.upload-card.status-pending {
  --status-color: var(--color-accent-blue);
  --status-bg: var(--color-accent-blue-bg);
  --status-border: var(--color-accent-blue-border);
}

.upload-card.status-awaitingStart,
.upload-card.status-completed {
  --status-color: var(--color-accent-yellow);
  --status-bg: var(--color-accent-yellow-bg);
  --status-border: var(--color-accent-yellow-border);
}

.upload-card.status-returned {
  --status-color: var(--color-accent-orange);
  --status-bg: var(--color-accent-orange-bg);
  --status-border: var(--color-accent-orange-border);
}

.upload-card.status-reanalysisFailed,
.upload-card.status-failed {
  --status-color: var(--color-accent-red);
  --status-bg: var(--color-accent-red-bg);
  --status-border: var(--color-accent-red-border);
}

.upload-card:focus-visible {
  outline: 2px solid var(--color-brand);
  outline-offset: 2px;
}

@media (hover: hover) {
  .upload-card:not([aria-disabled="true"]):hover {
    transform: translateY(-1px);
    border-color: var(--color-border-hover);
    box-shadow: var(--shadow-hover);
  }
}

.upload-thumb {
  position: relative;
  flex: none;
  width: 68px;
  height: 88px;
  overflow: hidden;
  border: 1px solid var(--color-border);
  border-radius: 10px;
  background: var(--paper);
}

.worksheet-icon { position: absolute; inset: 0; margin: auto; color: var(--ink-muted); }

.upload-thumb img {
  width: 100%;
  height: 100%;
  object-fit: cover;
  object-position: top center;
}

.upload-thumb-badge {
  position: absolute;
  right: 5px;
  bottom: 5px;
  padding: 1px 5px;
  border-radius: 4px;
  background: rgba(24, 33, 29, 0.72);
  color: #fffdf8;
  font-family: var(--font-mono);
  font-size: 9px;
  line-height: 1.5;
}

.upload-main {
  flex: 1;
  min-width: 0;
  display: flex;
  flex-direction: column;
  gap: 6px;
}

.upload-top {
  display: flex;
  flex-wrap: wrap;
  align-items: center;
  gap: 4px 8px;
}

.upload-status {
  display: inline-flex;
  align-items: center;
  gap: 5px;
  flex: none;
  padding: 3px 9px;
  border-radius: var(--radius-full);
  border: 1px solid var(--status-border);
  background: var(--status-bg);
  color: var(--status-color);
  font-size: 11.5px;
  font-weight: 600;
  line-height: 1.5;
}

.upload-status::before {
  content: "";
  width: 5px;
  height: 5px;
  border-radius: 50%;
  background: currentColor;
}

.upload-time {
  margin-left: auto;
  flex: none;
  font-family: var(--font-mono);
  font-size: 10.5px;
  color: var(--color-text-muted);
  white-space: nowrap;
}

.upload-title {
  font-size: 14.5px;
  font-weight: 600;
  line-height: 1.4;
  color: var(--color-text-primary);
}

.upload-desc {
  display: -webkit-box;
  -webkit-line-clamp: 2;
  -webkit-box-orient: vertical;
  overflow: hidden;
  font-size: 12.5px;
  line-height: 1.6;
  color: var(--color-text-tertiary);
}

.upload-foot {
  display: flex;
  align-items: center;
  gap: 7px;
  margin-top: auto;
  padding-top: 2px;
}

.upload-action {
  margin-left: auto;
  display: inline-flex;
  align-items: center;
  gap: 5px;
  height: 32px;
  padding: 0 13px;
  border-radius: 9px;
  border: 1px solid var(--color-border-hover);
  background: var(--color-surface-elevated);
  color: var(--color-text-primary);
  font-size: 12.5px;
  font-weight: 600;
  cursor: pointer;
  transition: background 0.2s var(--ease-out-quart), border-color 0.2s var(--ease-out-quart);
}

.upload-action:hover:not(:disabled) {
  border-color: var(--color-brand);
  background: color-mix(in srgb, var(--color-brand) 6%, var(--color-surface-elevated));
}

.upload-action.primary {
  border-color: var(--color-brand);
  background: var(--color-brand);
  color: #fffdf8;
}

.upload-action.primary:hover:not(:disabled) {
  border-color: var(--color-brand-light);
  background: var(--color-brand-light);
}

.upload-activity {
  margin-left: auto;
  display: inline-flex;
  align-items: center;
  gap: 6px;
  font-size: 12px;
  font-weight: 500;
  color: var(--color-brand);
}

.upload-spinner {
  width: 11px;
  height: 11px;
  border-radius: 50%;
  border: 1.5px solid color-mix(in srgb, currentColor 25%, transparent);
  border-top-color: currentColor;
  animation: upload-spin 0.9s linear infinite;
}

@keyframes upload-spin {
  to { transform: rotate(360deg); }
}

@media (prefers-reduced-motion: reduce) {
  .upload-spinner { animation: none; }
}

@media (min-width: 1024px) {
  .upload-card { padding: 14px 16px 14px 18px; }
  .upload-thumb { width: 76px; height: 98px; }
}
</style>
