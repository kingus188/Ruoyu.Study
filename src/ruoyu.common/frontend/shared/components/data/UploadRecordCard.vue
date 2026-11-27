<template>
  <div
    class="upload-card"
    :class="`status-${record.status}`"
    role="button"
    tabindex="0"
    :aria-label="`查看上传记录，${statusLabel}`"
    @click="emit('view-detail', record)"
    @keydown.space.self.prevent="emit('view-detail', record)"
    @keydown.enter.self.prevent="emit('view-detail', record)"
  >
    <span ref="imageContainerRef" class="upload-thumb" @click.stop="emit('view-images', record)">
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
      <span class="upload-desc">{{ description }}</span>
      <span class="upload-foot">
        <span class="upload-hint">{{ actionable ? '需要你处理' : '学科由 AI 识别' }}</span>
        <button
          v-if="record.status === 'returned'"
          type="button"
          class="upload-action primary"
          @click.stop="emit('view-detail', record)"
        >处理</button>
        <button
          v-else-if="record.status === 'failed' && !reviewer"
          type="button"
          class="upload-action"
          @click.stop="emit('reupload', record)"
        >
          <svg width="13" height="13" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.8" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true">
            <path d="M21 12a9 9 0 1 1-2.64-6.36"/>
            <polyline points="21 3 21 9 15 9"/>
          </svg>
          重新拍摄
        </button>
        <span v-else-if="reviewer && record.status === 'failed'" class="upload-activity">查看详情 ›</span>
        <span v-else-if="record.status === 'completed'" class="upload-activity waiting">
          <svg width="12" height="12" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.8" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true">
            <circle cx="12" cy="12" r="9"/>
            <polyline points="12 7 12 12 15 14"/>
          </svg>
          待老师确认
        </span>
        <span v-else-if="record.status === 'recognized'" class="upload-activity">去核对 ›</span>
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
}>()

const emit = defineEmits<{
  'view-detail': [record: RecordItem]
  'view-images': [record: RecordItem]
  'reupload': [record: RecordItem]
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
  pending: '等待处理',
  recognized: '识别完成',
  unknown: '状态待确认',
  processing: 'AI 识别中',
  completed: '待老师确认',
  failed: '识别失败',
  returned: '老师已退回',
}

const statusLabel = computed(() => STATUS_LABELS[props.record.status] || props.record.status)

const actionable = computed(() => !props.reviewer && (props.record.status === 'failed' || props.record.status === 'returned'))

const description = computed(() => {
  const { status, returnReason } = props.record
  if (status === 'recognized') return '查看这组照片的识别结果与逐题反馈。'
  if (status === 'unknown') return '打开记录查看最新识别进度。'
  if (status === 'returned') return returnReason || '教师已退回此记录，请重新上传'
  if (status === 'failed') return '图片质量或网络异常，识别未能完成。'
  if (status === 'completed') return 'AI 已完成识别，等待老师审核入库。'
  if (status === 'pending') return '已进入处理队列，请稍候。'
  return '正在识别题目、学科与错因。'
})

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
  display: flex;
  gap: 12px;
  width: 100%;
  height: 100%;
  padding: 12px;
  position: relative;
  overflow: hidden;
  text-align: left;
  cursor: pointer;
  background: var(--color-surface-elevated);
  border: 1px solid var(--color-border);
  border-radius: var(--radius-md);
  box-shadow: var(--shadow-rest);
  transition: border-color 0.2s var(--ease-out-quart), transform 0.3s var(--ease-out-quart), box-shadow 0.3s var(--ease-out-quart);
}

.upload-card::before {
  content: "";
  position: absolute;
  left: 0;
  top: 12px;
  bottom: 12px;
  width: 2px;
  border-radius: 2px;
  background: var(--status-color);
  opacity: 0.8;
}

.upload-card.status-processing,
.upload-card.status-pending {
  --status-color: var(--color-accent-blue);
  --status-bg: var(--color-accent-blue-bg);
  --status-border: var(--color-accent-blue-border);
}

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
  .upload-card:hover {
    transform: translateY(-1px);
    border-color: var(--color-border-hover);
    box-shadow: var(--shadow-hover);
  }
}

.upload-thumb {
  position: relative;
  flex: none;
  width: 82px;
  height: 76px;
  overflow: hidden;
  border-radius: var(--radius-sm);
  border: 1px solid var(--color-border);
  background: var(--color-surface-subtle);
}

.worksheet-icon { position: absolute; inset: 0; margin: auto; color: var(--ink-muted); }

.upload-thumb img {
  width: 100%;
  height: 100%;
  object-fit: cover;
}

.upload-thumb-badge {
  position: absolute;
  right: 5px;
  bottom: 5px;
  padding: 1px 5px;
  border-radius: 4px;
  background: rgba(24, 33, 29, 0.7);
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
  gap: 5px;
}

.upload-top {
  display: flex;
  align-items: center;
  gap: 6px;
}

.upload-status {
  display: inline-flex;
  align-items: center;
  gap: 5px;
  flex: none;
  padding: 2px 8px;
  border-radius: var(--radius-full);
  border: 1px solid var(--status-border);
  background: var(--status-bg);
  color: var(--status-color);
  font-size: 11px;
  font-weight: 500;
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
  font-size: 10px;
  color: var(--color-text-muted);
}

.upload-title {
  font-size: 13.5px;
  font-weight: 600;
  line-height: 1.4;
  color: var(--color-text-primary);
}

.upload-desc {
  display: -webkit-box;
  -webkit-line-clamp: 2;
  -webkit-box-orient: vertical;
  overflow: hidden;
  font-size: 12px;
  line-height: 1.6;
  color: var(--color-text-tertiary);
}

.upload-foot {
  display: flex;
  align-items: center;
  gap: 7px;
  margin-top: auto;
}

.upload-hint {
  font-size: 11px;
  color: var(--color-text-muted);
}

.upload-action {
  margin-left: auto;
  display: inline-flex;
  align-items: center;
  gap: 5px;
  height: 30px;
  padding: 0 12px;
  border-radius: var(--radius-sm);
  border: 1px solid var(--color-border-hover);
  background: var(--color-surface-elevated);
  color: var(--color-text-primary);
  font-size: 12.5px;
  font-weight: 600;
  cursor: pointer;
}

.upload-action.primary {
  border-color: var(--color-brand);
  background: var(--color-brand);
  color: #fffdf8;
}

.upload-activity {
  margin-left: auto;
  display: inline-flex;
  align-items: center;
  gap: 6px;
  font-size: 11px;
  color: var(--color-accent-blue);
}

.upload-activity.waiting {
  color: var(--color-accent-yellow);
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
  .upload-card { padding: 14px; }
  .upload-thumb { width: 94px; height: 86px; }
}
</style>
