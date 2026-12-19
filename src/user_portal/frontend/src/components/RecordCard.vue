<template>
  <div
    class="record-card"
    :class="[`status-${record.status}`, `type-${record.recordType || record.type}`]"
    :role="record.type === 'mistake' ? 'button' : undefined"
    :tabindex="record.type === 'mistake' ? 0 : undefined"
    @keydown.enter.self="record.type === 'mistake' && handleCardClick()"
    @keydown.space.self.prevent="record.type === 'mistake' && handleCardClick()"
    @click="handleCardClick"
  >
    <!-- A mistake reads as its question: the statement text, or the top of the crop for items saved without one.
         The full crop, with the learner's own working, stays in the detail. -->
    <div v-if="isMistake" class="mistake-body">
      <p v-if="record.questionText" class="mistake-stem">{{ record.questionText }}</p>
      <div v-else-if="hasImage" ref="imageContainerRef" class="mistake-slice">
        <MistakeImage v-if="imgState.shouldLoad.value" :src="record.thumbnailUrl || placeholderImage" alt="题目原图" @load="onImgLoad" @error="handleImgError" />
      </div>
      <p v-if="record.description" class="mistake-cause">
        <span v-if="record.questionText" class="mistake-cause-label">错因</span>{{ record.description }}
      </p>
      <p v-else-if="!record.questionText && !hasImage" class="mistake-cause">未记录题目内容</p>
      <div class="mistake-foot">
        <span v-if="!record.questionText && hasImage" class="mistake-tag">原图</span>
        <span v-if="record.grade || record.gradeName" class="mistake-grade">{{ record.grade || record.gradeName }}</span>
        <span class="upload-time">{{ formatTime(record.createdAt) }}</span>
        <svg class="record-open-icon" width="14" height="14" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.8" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true"><path d="m9 6 6 6-6 6"/></svg>
      </div>
    </div>
    <div v-else-if="isTask" class="card-task-icon" :class="taskIconClass">
      <span class="task-emoji">{{ taskEmoji }}</span>
    </div>
    <div v-else-if="record.thumbnailUrl || record.imageUrl || record.imageCount > 0" ref="imageContainerRef" class="card-image" @click.stop="handleImageClick">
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
      <div v-if="record.status === 'processing'" class="processing-badge">
        <div class="processing-spinner"></div>
        <span>处理中</span>
      </div>
    </div>

    <div v-if="!isMistake" class="card-info">
      <div class="info-header">
        <div v-if="getStatusLabel(record)" class="header-left">
          <div class="status-tag" :class="getStatusTagClass(record)">
            {{ getStatusLabel(record) }}
          </div>
        </div>
        <div v-else class="header-left header-tags">
          <span v-if="record.subject" class="subject-pill" :class="getSubjectClass(record.subject)">{{ record.subject }}</span>
          <span v-if="record.grade" class="subject-pill default">{{ record.grade }}</span>
          <span v-else-if="record.gradeName" class="subject-pill default">{{ record.gradeName }}</span>
        </div>
        <span class="upload-time">{{ formatTime(record.createdAt) }}</span>
        <svg v-if="record.type === 'mistake'" class="record-open-icon" width="14" height="14" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.8" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true"><path d="m9 6 6 6-6 6"/></svg>
      </div>

      <div v-if="getStatusLabel(record)" class="info-tags-row">
        <span v-if="record.subject" class="subject-pill" :class="getSubjectClass(record.subject)">{{ record.subject }}</span>
        <span v-if="record.grade" class="subject-pill default">{{ record.grade }}</span>
        <span v-else-if="record.gradeName" class="subject-pill default">{{ record.gradeName }}</span>
      </div>

      <div class="info-body">
        <p v-if="record.questionText" class="record-comments">{{ record.questionText }}</p>
        <p v-if="record.status === 'returned' && record.returnReason" class="record-comments">{{ record.returnReason }}</p>
        <p v-else-if="record.comments" class="record-comments">{{ record.comments }}</p>
        <p v-else-if="!record.questionText" class="record-comments">{{ getRecordDesc(record) }}</p>
      </div>

      <div class="card-actions">
        <button
          v-if="record.status === 'failed'"
          class="action-btn reupload"
          @click.stop="handleReupload"
        >
          <svg width="14" height="14" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round">
            <path d="M21 15v4a2 2 0 0 1-2 2H5a2 2 0 0 1-2-2v-4"/>
            <polyline points="17 8 12 3 7 8"/>
            <line x1="12" y1="3" x2="12" y2="15"/>
          </svg>
          重新上传
        </button>
        <button
          v-if="isTask && record.pdfUrl"
          class="action-btn view"
          @click.stop="handleCardClick"
        >
          <svg width="14" height="14" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round">
            <path d="M14 2H6a2 2 0 0 0-2 2v16a2 2 0 0 0 2 2h12a2 2 0 0 0 2-2V8z"/>
            <polyline points="14 2 14 8 20 8"/>
          </svg>
          查看详情
        </button>
        <button
          v-if="showDelete && !isTask && canDelete"
          class="action-btn delete"
          @click.stop="handleDelete"
        >
          <svg width="14" height="14" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round">
            <polyline points="3 6 5 6 21 6"/>
            <path d="M19 6v14a2 2 0 0 1-2 2H7a2 2 0 0 1-2-2V6m3 0V4a2 2 0 0 1 2-2h4a2 2 0 0 1 2 2v2"/>
          </svg>
          删除
        </button>
      </div>
    </div>
  </div>
</template>

<script setup lang="ts">
import MistakeImage from '@shared/components/common/MistakeImage.vue'
import { computed, ref } from 'vue'
import type { RecordItem } from '@/types'
import { formatTime, getSubjectClass, getTaskEmoji } from '@/utils/record'
import { useLazyImage } from '@shared/composables/useLazyImage'

const props = defineProps<{
  record: RecordItem
  showDelete?: boolean
}>()

const emit = defineEmits<{
  'view-detail': [record: RecordItem]
  'view-images': [record: RecordItem]
  'reupload': [record: RecordItem]
  'delete': [record: RecordItem]
}>()

const handleImageClick = () => {
  emit('view-images', props.record)
}

const placeholderImage = 'data:image/svg+xml,%3Csvg xmlns=%22http://www.w3.org/2000/svg%22 width=%2288%22 height=%2288%22%3E%3Crect width=%2288%22 height=%2288%22 fill=%22%23f5f5f4%22/%3E%3C/svg%3E'

const imageContainerRef = ref<HTMLElement | null>(null)
const { state: imgState, onLoad: onImgLoad, onError: onImgError } = useLazyImage(imageContainerRef)

// On error: update lazy state and swap to placeholder so the card still renders something coherent.
const handleImgError = (e: Event) => {
  onImgError()
  ;(e.target as HTMLImageElement).src = placeholderImage
}

const isTask = computed(() => {
  return props.record.recordType === 'task' || props.record.type === 'task'
})

const isMistake = computed(() => props.record.type === 'mistake')
const hasImage = computed(() => !!(props.record.thumbnailUrl || props.record.imageUrl))

const canDelete = computed(() => {
  return props.record.status === 'returned'
})

const taskEmoji = computed(() => getTaskEmoji(props.record.taskType))

const taskIconClass = computed(() => {
  const map: Record<string, string> = {
    vocabulary: 'vocabulary',
  }
  return map[props.record.taskType || ''] || 'default'
})

const getStatusLabel = (record: RecordItem): string => {
  if (record.recordType === 'task' || record.type === 'task') {
    const map: Record<string, string> = { pending: '待完成', completed: '已完成' }
    return map[record.status] || record.status
  }
  // 错题本不显示状态标签
  if (record.type === 'mistake') return ''
  const map: Record<string, string> = {
    pending: '待系统处理',
    processing: '待系统处理',
    completed: '已完成',
    failed: '处理失败',
    returned: '已退回',
  }
  return map[record.status] || record.status
}

const getStatusTagClass = (record: RecordItem): string => {
  if (record.status === 'processing') return 'processing'
  if (record.status === 'failed') return 'failed'
  if (record.status === 'returned') return 'returned'
  if (record.status === 'pending') return 'pending'
  if (record.recordType === 'task' || record.type === 'task') return 'task'
  // 错题本不显示状态标签
  if (record.type === 'mistake') return ''
  return 'default'
}

const getRecordDesc = (record: RecordItem): string => {
  if (record.recordType === 'task' || record.type === 'task') {
    return record.description || '点击查看详情'
  }
  if (record.status === 'processing') return '图片正在处理，请稍后查看结果'
  if (record.status === 'failed') return '图片质量不佳或无法识别，建议重新上传'
  if (record.status === 'returned') return record.returnReason || '教师已退回此记录，请重新上传'
  // 错题本不显示"暂无描述"
  if (record.type === 'mistake') return record.description || ''
  return record.description || '暂无描述'
}

const handleCardClick = () => {
  emit('view-detail', props.record)
}

const handleReupload = () => {
  emit('reupload', props.record)
}

const handleDelete = () => {
  emit('delete', props.record)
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

.record-card.status-pending {
  border-color: var(--color-accent-blue-border);
  background: var(--color-surface-elevated);
  box-shadow: inset 3px 0 0 var(--color-accent-blue), var(--shadow-rest);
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

.card-task-icon {
  width: 96px;
  height: 96px;
  border-radius: 14px;
  flex-shrink: 0;
  display: flex;
  align-items: center;
  justify-content: center;
}

.card-task-icon.vocabulary {
  background: linear-gradient(135deg, var(--color-accent-green-bg) 0%, color-mix(in srgb, var(--color-accent-green) 8%, var(--color-accent-green-bg)) 100%);
  border: 1px solid var(--color-accent-green-border);
}

.card-task-icon.default {
  background: linear-gradient(135deg, var(--color-accent-violet-bg) 0%, color-mix(in srgb, var(--color-accent-violet) 8%, var(--color-accent-violet-bg)) 100%);
  border: 1px solid var(--color-accent-violet-border);
}

.task-emoji {
  font-size: 32px;
  line-height: 1;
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

.processing-badge {
  position: absolute;
  bottom: 6px;
  left: 6px;
  display: flex;
  align-items: center;
  gap: 4px;
  padding: 3px 8px;
  background: color-mix(in srgb, var(--color-brand) 75%, transparent);
  backdrop-filter: blur(6px);
  border-radius: 6px;
  color: var(--color-surface-elevated);
  font-size: 10px;
  font-weight: 500;
}

.processing-spinner {
  width: 10px;
  height: 10px;
  border: 1.5px solid rgba(255, 255, 255, 0.3);
  border-top-color: var(--color-surface-elevated);
  border-radius: 50%;
  animation: globalSpin 0.8s linear infinite;
}

@keyframes globalSpin {
  to { transform: rotate(360deg); }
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
.status-tag.task { background: var(--color-accent-blue-bg); color: var(--color-accent-blue); }
.status-tag.default { background: var(--color-surface-subtle); color: var(--color-text-secondary); }

.upload-time {
  flex-shrink: 0;
  margin-left: auto;
  color: var(--color-text-tertiary);
  font-size: 11px;
  font-variant-numeric: tabular-nums;
  line-height: 22px;
  letter-spacing: 0.01em;
  white-space: nowrap;
}

/* ---------- Mistake: question first ---------- */
.mistake-body {
  flex: 1;
  min-width: 0;
  display: flex;
  flex-direction: column;
  gap: 8px;
}

.mistake-stem {
  margin: 0;
  font-size: 14.5px;
  line-height: 1.65;
  color: var(--color-text-primary);
  white-space: pre-line;
  overflow-wrap: anywhere;
  display: -webkit-box;
  -webkit-line-clamp: 3;
  -webkit-box-orient: vertical;
  overflow: hidden;
}

/* Only the top of an older crop shows, which is usually the statement; the learner's answer below stays in the detail. */
.mistake-slice {
  height: 62px;
  overflow: hidden;
  border-radius: var(--radius-sm);
  background: var(--color-surface-subtle);
  -webkit-mask-image: linear-gradient(to bottom, #000 55%, transparent);
  mask-image: linear-gradient(to bottom, #000 55%, transparent);
}

.mistake-slice :deep(img) {
  display: block;
  width: 100%;
  height: auto;
}

.mistake-cause {
  margin: 0;
  font-size: 12.5px;
  line-height: 1.6;
  color: var(--color-text-secondary);
  display: -webkit-box;
  -webkit-line-clamp: 2;
  -webkit-box-orient: vertical;
  overflow: hidden;
}

.mistake-cause-label {
  margin-right: 6px;
  padding: 1px 6px;
  border-radius: 4px;
  background: color-mix(in srgb, var(--seal) 10%, transparent);
  color: var(--seal);
  font-size: 11px;
  font-weight: 600;
}

.mistake-foot {
  display: flex;
  align-items: center;
  gap: 8px;
  margin-top: auto;
  padding-top: 8px;
  border-top: 1px dashed var(--color-border-subtle);
}

.mistake-tag,
.mistake-grade {
  font-size: 11px;
  color: var(--color-text-tertiary);
}

.mistake-tag {
  padding: 1px 6px;
  border: 1px solid var(--color-border);
  border-radius: 4px;
}

.mistake-foot .upload-time { line-height: 18px; }
.record-open-icon { flex: none; color: var(--color-text-muted); transition: color 0.2s var(--ease-out-quart), transform 0.2s var(--ease-out-quart); }
.record-card:focus-visible .record-open-icon { color: var(--color-brand); transform: translateX(2px); }
.record-card.type-mistake:active { transform: translateY(0); box-shadow: var(--shadow-active); }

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

.card-actions {
  display: flex;
  align-items: center;
  justify-content: flex-end;
  gap: 8px;
  margin-top: 10px;
}

.card-actions:empty { display: none; }

.action-btn {
  display: inline-flex;
  align-items: center;
  justify-content: center;
  gap: 4px;
  padding: 6px 12px;
  border-radius: var(--radius-sm);
  font-size: 12px;
  font-weight: 500;
  cursor: pointer;
  transition: all 0.2s var(--ease-out-quart);
  border: none;
}

.action-btn:active {
  transform: scale(0.96);
}

.action-btn.view {
  background: var(--color-surface-subtle);
  color: var(--color-text-secondary);
  border: 1px solid var(--color-border);
}

.action-btn.reupload {
  background: var(--color-accent-orange-bg);
  color: var(--color-accent-orange);
  border: 1px solid var(--color-accent-orange-border);
}

.action-btn.delete {
  background: transparent;
  color: var(--color-text-muted);
  border: 1px solid transparent;
}

@media (hover: hover) {
  .record-card:hover {
    border-color: var(--color-border-hover);
    transform: translateY(-2px);
    box-shadow: var(--shadow-hover);
  }

  .record-card.status-failed:hover,
  .record-card.status-returned:hover {
    border-color: var(--color-accent-orange-border);
    box-shadow: 0 8px 24px -6px color-mix(in srgb, var(--color-accent-orange) 8%, transparent);
  }

  .record-card.status-pending:hover {
    border-color: var(--color-accent-blue-border);
    box-shadow: 0 8px 24px -6px color-mix(in srgb, var(--color-accent-blue) 8%, transparent);
  }

  .record-card:hover .card-image img {
    transform: scale(1.03);
  }

  .record-card:hover .record-open-icon {
    color: var(--color-brand);
    transform: translateX(2px);
  }

  .action-btn.view:hover {
    background: var(--color-border);
  }

  .action-btn.reupload:hover {
    background: color-mix(in srgb, var(--color-accent-orange) 8%, var(--color-accent-orange-bg));
  }

  .action-btn.delete:hover {
    background: var(--color-accent-red-bg);
    color: var(--color-accent-red);
    border-color: var(--color-accent-red-border);
  }
}

@media (max-width: 480px) {
  .record-card {
    gap: 12px;
    padding: 12px;
  }

  .card-image,
  .card-task-icon {
    width: 76px;
    height: 76px;
    border-radius: 10px;
  }

  .task-emoji {
    font-size: 28px;
  }

  .action-btn {
    padding: 5px 10px;
    font-size: 11px;
  }
}

@media (min-width: 768px) {
  .card-image,
  .card-task-icon {
    width: 108px;
    height: 108px;
    border-radius: var(--radius-lg);
  }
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
.subject-pill.chemistry { background: var(--color-accent-plum-bg); color: var(--color-accent-plum); border-color: var(--color-accent-plum-border); }
.subject-pill.biology { background: var(--color-accent-green-bg); color: var(--color-accent-green); border-color: var(--color-accent-green-border); }
.subject-pill.history { background: var(--color-accent-red-bg); color: var(--color-accent-red); border-color: var(--color-accent-red-border); }
.subject-pill.geography { background: var(--color-accent-blue-bg); color: var(--color-accent-blue); border-color: var(--color-accent-blue-border); }
.subject-pill.politics { background: var(--color-accent-violet-bg); color: var(--color-accent-violet); border-color: var(--color-accent-violet-border); }
.subject-pill.default { background: var(--color-surface-subtle); color: var(--color-text-secondary); border-color: var(--color-border); }
</style>
