<template>
  <div
    class="upload-card"
    :class="[`status-${record.status}`, `tone-${tone}`]"
    role="button"
    :tabindex="locked ? -1 : 0"
    :aria-disabled="locked || undefined"
    :aria-label="locked ? statusLabel : `查看上传记录，${statusLabel}`"
    @click="!locked && emit('view-detail', record)"
    @keydown.space.self.prevent="!locked && emit('view-detail', record)"
    @keydown.enter.self.prevent="!locked && emit('view-detail', record)"
  >
    <span ref="imageContainerRef" class="upload-thumb" :class="{ 'is-stack': record.imageCount > 1 }" @click.stop="!locked && emit('view-images', record)">
      <span class="upload-sheet">
        <template v-if="record.type === 'extraction'">
          <img v-if="thumbnail && thumbnail !== brokenThumbnail" :key="thumbnail" :src="thumbnail" alt="" @error="onThumbnailError" />
          <svg v-else-if="!record.thumbnailUrl || thumbnailFailed || thumbnail && thumbnail === brokenThumbnail" class="worksheet-icon" aria-hidden="true" width="26" height="30" viewBox="0 0 24 28" fill="none" stroke="currentColor" stroke-width="1.4" stroke-linecap="round" stroke-linejoin="round">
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
      </span>
      <span class="upload-badge" aria-hidden="true">
        <span v-if="tone === 'active'" class="upload-spinner"></span>
        <svg v-else width="12" height="12" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2.6" stroke-linecap="round" stroke-linejoin="round">
          <path v-if="tone === 'ready'" d="m5 12.5 4.5 4.5L19 7.5"/>
          <path v-else-if="tone === 'waiting'" d="M12 6.5V12l3.5 2"/>
          <path v-else-if="tone === 'returned'" d="M9 8 5 12l4 4M5 12h10a4 4 0 0 1 0 8h-1"/>
          <path v-else-if="tone === 'attention'" d="M12 6v7M12 17.5v.5"/>
          <path v-else d="M9.5 9a2.5 2.5 0 1 1 3.5 2.3c-.7.3-1 .9-1 1.7M12 17.5v.5"/>
        </svg>
      </span>
    </span>

    <span class="upload-main">
      <span class="upload-status">{{ statusLabel }}</span>
      <span class="upload-meta">
        <span class="upload-title">{{ record.imageCount || 1 }} 张图片</span>
        <span v-if="timeLabel" class="upload-time">{{ timeLabel }}</span>
      </span>
      <span v-if="record.status === 'returned'" class="upload-desc">{{ record.returnReason || '教师已退回此记录，请重新上传' }}</span>
    </span>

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
      <span v-else-if="record.status === 'recognized' || record.status === 'reanalysisFailed' || record.status === 'unknown'" class="upload-open">
        {{ record.status !== 'unknown' && record.type !== 'extraction' ? '去核对' : '查看结果' }}
        <svg aria-hidden="true" width="14" height="14" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2.2" stroke-linecap="round" stroke-linejoin="round"><path d="M5 12h14M13 6l6 6-6 6"/></svg>
      </span>
      <span v-else class="upload-activity">{{ record.type === 'extraction' && record.status === 'pending' ? '排队中' : '识别中' }}</span>
    </span>
    <span v-if="tone === 'active'" class="upload-progress" aria-hidden="true"></span>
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
/** Groups statuses into the visual tone of the badge, accent and progress line. */
const TONES: Record<string, 'active' | 'ready' | 'waiting' | 'attention' | 'returned'> = {
  pending: 'active', processing: 'active', reanalysisQueued: 'active', reanalysisRunning: 'active',
  recognized: 'ready',
  awaitingStart: 'waiting', completed: 'waiting',
  failed: 'attention', reanalysisFailed: 'attention',
  returned: 'returned',
}
const tone = computed(() => TONES[props.record.status] ?? 'neutral')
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
  --tone: var(--color-text-tertiary);
  --tone-bg: var(--color-surface-subtle);
  --tone-border: var(--color-border);
  position: relative;
  display: grid;
  grid-template-columns: auto minmax(0, 1fr) auto;
  grid-template-areas: "thumb main foot";
  align-items: center;
  column-gap: 16px;
  width: 100%;
  height: 100%;
  /* Upload record cards fill their grid row; other lists keep their own sizing. */
  align-self: stretch;
  padding: 14px 16px 14px 14px;
  overflow: hidden;
  border: 1px solid var(--color-border);
  border-radius: 16px;
  background: var(--color-surface-elevated);
  box-shadow: var(--shadow-rest);
  text-align: left;
  cursor: pointer;
  -webkit-tap-highlight-color: transparent;
  transition: border-color 0.2s var(--ease-out-quart), transform 0.3s var(--ease-out-quart), box-shadow 0.3s var(--ease-out-quart), background-color 0.2s var(--ease-out-quart);
}

.tone-active { --tone: var(--color-accent-blue); --tone-bg: var(--color-accent-blue-bg); --tone-border: var(--color-accent-blue-border); }
.tone-ready { --tone: var(--color-brand); --tone-bg: var(--color-accent-green-bg); --tone-border: var(--color-accent-green-border); }
.tone-waiting { --tone: var(--color-accent-yellow); --tone-bg: var(--color-accent-yellow-bg); --tone-border: var(--color-accent-yellow-border); }
.tone-returned { --tone: var(--color-accent-orange); --tone-bg: var(--color-accent-orange-bg); --tone-border: var(--color-accent-orange-border); }
.tone-attention { --tone: var(--color-accent-red); --tone-bg: var(--color-accent-red-bg); --tone-border: var(--color-accent-red-border); }

/* States that ask the learner to act carry a faint wash of their tone from the leading edge. */
.tone-attention,
.tone-returned {
  border-color: var(--tone-border);
  background: linear-gradient(90deg, color-mix(in srgb, var(--tone-bg) 80%, transparent), var(--color-surface-elevated) 46%);
}

.upload-card[aria-disabled="true"] { cursor: default; }

.upload-card:focus-visible {
  outline: 2px solid var(--color-brand);
  outline-offset: 2px;
}

@media (hover: hover) {
  .upload-card:not([aria-disabled="true"]):hover {
    transform: translateY(-2px);
    border-color: var(--color-border-hover);
    box-shadow: var(--shadow-hover);
  }

  .upload-card:not([aria-disabled="true"]):hover .upload-open svg { transform: translateX(3px); }
  .upload-card:not([aria-disabled="true"]):hover .upload-sheet { transform: rotate(-1.5deg); }
  .upload-card:not([aria-disabled="true"]):hover .upload-thumb.is-stack::before { transform: rotate(7deg) translate(4px, -1px); }
}

.upload-card:not([aria-disabled="true"]):active {
  transform: scale(0.992);
  box-shadow: var(--shadow-active);
  transition-duration: 0.08s;
}

/* A loose sheet of paper; uploads with several pages show a second sheet tucked behind. */
.upload-thumb {
  grid-area: thumb;
  position: relative;
  width: 58px;
  height: 74px;
}

.upload-thumb.is-stack::before {
  content: "";
  position: absolute;
  inset: 0;
  border: 1px solid var(--color-border);
  border-radius: 9px;
  background: var(--paper-deep);
  transform: rotate(5deg) translate(3px, 0);
  transform-origin: bottom left;
  transition: transform 0.35s var(--ease-out-expo);
}

.upload-sheet {
  position: relative;
  display: block;
  width: 100%;
  height: 100%;
  overflow: hidden;
  border: 1px solid var(--color-border);
  border-radius: 9px;
  background: var(--paper);
  box-shadow: 0 1px 2px rgba(32, 43, 38, 0.06);
  transform-origin: bottom left;
  transition: transform 0.35s var(--ease-out-expo);
}

.worksheet-icon { position: absolute; inset: 0; margin: auto; color: var(--ink-muted); opacity: 0.8; }

.upload-sheet img {
  display: block;
  width: 100%;
  height: 100%;
  object-fit: cover;
  object-position: top center;
}

/* The badge repeats the status for sighted scanning; the status text carries it for assistive technology. */
.upload-badge {
  position: absolute;
  right: -7px;
  bottom: -6px;
  z-index: 1;
  display: grid;
  place-items: center;
  width: 22px;
  height: 22px;
  border-radius: 50%;
  border: 2px solid var(--color-surface-elevated);
  background: var(--tone);
  color: #fffdf8;
  box-shadow: 0 2px 6px -2px rgba(32, 43, 38, 0.3);
}

.upload-main {
  grid-area: main;
  min-width: 0;
  display: flex;
  flex-direction: column;
  gap: 3px;
}

.upload-status {
  overflow: hidden;
  color: var(--tone);
  font-size: 15px;
  font-weight: 650;
  line-height: 1.4;
  letter-spacing: 0.01em;
  text-overflow: ellipsis;
  white-space: nowrap;
}

.tone-neutral .upload-status { color: var(--color-text-primary); }

.upload-meta {
  display: flex;
  flex-wrap: wrap;
  align-items: baseline;
  gap: 2px 10px;
  color: var(--color-text-tertiary);
  font-size: 12.5px;
  line-height: 1.5;
}

.upload-title { color: var(--color-text-secondary); font-weight: 500; }

.upload-time {
  position: relative;
  font-variant-numeric: tabular-nums;
  color: var(--color-text-muted);
  white-space: nowrap;
}

.upload-time::before {
  content: "";
  position: absolute;
  top: 50%;
  left: -6px;
  width: 2px;
  height: 2px;
  border-radius: 50%;
  background: currentColor;
}

.upload-desc {
  display: -webkit-box;
  -webkit-line-clamp: 2;
  -webkit-box-orient: vertical;
  overflow: hidden;
  margin-top: 3px;
  font-size: 12.5px;
  line-height: 1.6;
  color: var(--color-text-secondary);
}

.upload-foot {
  grid-area: foot;
  display: flex;
  align-items: center;
  justify-content: flex-end;
}

.upload-action {
  display: inline-flex;
  align-items: center;
  justify-content: center;
  gap: 5px;
  min-height: 36px;
  padding: 0 15px;
  border-radius: var(--radius-full);
  border: 1px solid var(--color-border-hover);
  background: var(--color-surface-elevated);
  color: var(--color-text-primary);
  font-size: 13px;
  font-weight: 600;
  white-space: nowrap;
  cursor: pointer;
  transition: background 0.2s var(--ease-out-quart), border-color 0.2s var(--ease-out-quart), box-shadow 0.2s var(--ease-out-quart);
}

.tone-attention .upload-action:not(.primary) { border-color: var(--tone-border); color: var(--tone); }

.upload-action:hover:not(:disabled) {
  border-color: var(--tone);
  background: color-mix(in srgb, var(--tone) 7%, var(--color-surface-elevated));
}

.upload-action.primary {
  border-color: var(--color-brand);
  background: var(--color-brand);
  color: #fffdf8;
  box-shadow: 0 6px 14px -8px color-mix(in srgb, var(--color-brand) 70%, transparent);
}

.upload-action.primary:hover:not(:disabled) {
  border-color: var(--color-brand-light);
  background: var(--color-brand-light);
}

.upload-action:disabled { cursor: progress; opacity: 0.7; }

.upload-action:focus-visible {
  outline: 2px solid var(--color-brand);
  outline-offset: 2px;
}

.upload-open {
  display: inline-flex;
  align-items: center;
  gap: 4px;
  min-height: 36px;
  padding: 0 12px 0 14px;
  border-radius: var(--radius-full);
  background: var(--tone-bg);
  color: var(--tone);
  font-size: 13px;
  font-weight: 600;
  white-space: nowrap;
}

.tone-neutral .upload-open { background: var(--color-surface-subtle); color: var(--color-text-secondary); }

.upload-open svg { transition: transform 0.3s var(--ease-out-expo); }

.upload-activity {
  font-size: 12.5px;
  font-weight: 500;
  color: var(--color-text-tertiary);
  white-space: nowrap;
}

.upload-spinner {
  width: 10px;
  height: 10px;
  border-radius: 50%;
  border: 1.6px solid color-mix(in srgb, currentColor 30%, transparent);
  border-top-color: currentColor;
  animation: upload-spin 0.9s linear infinite;
}

/* An indeterminate line along the bottom edge while the upload is queued or being recognized. */
.upload-progress {
  position: absolute;
  right: 0;
  bottom: 0;
  left: 0;
  height: 2px;
  overflow: hidden;
  background: color-mix(in srgb, var(--tone) 12%, transparent);
}

.upload-progress::after {
  content: "";
  position: absolute;
  inset: 0 auto 0 0;
  width: 38%;
  border-radius: 2px;
  background: linear-gradient(90deg, transparent, var(--tone), transparent);
  animation: upload-sweep 1.6s var(--ease-in-out-quart) infinite;
}

@keyframes upload-spin {
  to { transform: rotate(360deg); }
}

@keyframes upload-sweep {
  from { transform: translateX(-100%); }
  to { transform: translateX(270%); }
}

@media (prefers-reduced-motion: reduce) {
  .upload-spinner,
  .upload-progress::after { animation: none; }
  .upload-progress::after { width: 100%; opacity: 0.5; }
  .upload-card,
  .upload-sheet,
  .upload-thumb.is-stack::before,
  .upload-open svg { transition: none; }
}

/* On a phone the action moves under the text so the status keeps the full line. */
@media (max-width: 559px) {
  .upload-card {
    grid-template-columns: auto minmax(0, 1fr);
    grid-template-areas: "thumb main" "thumb foot";
    row-gap: 10px;
    column-gap: 14px;
    padding: 13px 14px 13px 12px;
  }

  .upload-foot { justify-content: flex-start; }
  .upload-action,
  .upload-open { min-height: 34px; }
}

@media (min-width: 1024px) {
  .upload-card { padding: 16px 18px 16px 16px; column-gap: 18px; }
  .upload-thumb { width: 64px; height: 82px; }
}
</style>
