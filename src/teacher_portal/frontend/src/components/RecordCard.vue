<template>
  <div
    class="record-card"
    :class="[`status-${record.status}`, `type-${record.recordType || record.type}`]"
    @click="handleCardClick"
  >
    <div class="card-image" @click.stop="handleImageClick">
      <img
        :src="record.thumbnailUrl || placeholderImage"
        alt="记录图片"
        loading="lazy"
        @error="handleImageError"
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
        <div v-if="getStatusLabel(record)" class="status-tag" :class="getStatusTagClass(record)">
          {{ getStatusLabel(record) }}
        </div>
        <span class="upload-time">{{ formatTime(record.createdAt) }}</span>
      </div>

      <div class="info-tags-row">
        <span v-if="record.subjectName || record.subject" class="subject-pill default">{{ record.subjectName || record.subject }}</span>
        <span v-if="record.gradeName || record.grade" class="subject-pill default">{{ record.gradeName || record.grade }}</span>
      </div>

      <div class="info-body">
        <p v-if="record.description" class="record-comments">{{ record.description }}</p>
        <p v-else-if="record.errorTypeName" class="record-comments">{{ record.errorTypeName }}</p>
        <p v-else class="record-comments"></p>
      </div>
    </div>
  </div>
</template>

<script setup lang="ts">
import type { RecordItem } from '@/types'
import { formatTime } from '@/utils/record'

const props = defineProps<{
  record: RecordItem
}>()

const emit = defineEmits<{
  'view-detail': [record: RecordItem]
  'view-images': [record: RecordItem]
}>()

const placeholderImage = 'data:image/svg+xml,%3Csvg xmlns=%22http://www.w3.org/2000/svg%22 width=%2288%22 height=%2288%22%3E%3Crect width=%2288%22 height=%2288%22 fill=%22%23f1f5f9%22/%3E%3C/svg%3E'

const handleImageError = (e: Event) => {
  (e.target as HTMLImageElement).src = placeholderImage
}

const getStatusLabel = (record: RecordItem): string => {
  if (record.type === 'mistake') return ''
  const map: Record<string, string> = {
    processing: '处理中',
    completed: '已完成',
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
  background: #ffffff;
  border: 1px solid var(--color-border);
  border-radius: 16px;
  cursor: pointer;
  transition: all 0.3s cubic-bezier(0.4, 0, 0.2, 1);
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
  background: var(--color-surface);
}

.record-card.status-failed,
.record-card.status-returned {
  border-color: #fed7aa;
  background: #fff7ed;
}

.record-card.status-failed:hover,
.record-card.status-returned:hover {
  border-color: #fdba74;
  box-shadow: 0 8px 24px -6px rgba(194, 65, 12, 0.08);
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
  transition: transform 0.3s ease;
}

.record-card:hover .card-image img {
  transform: scale(1.03);
}

.image-count {
  position: absolute;
  top: 6px;
  right: 6px;
  display: flex;
  align-items: center;
  gap: 2px;
  padding: 2px 6px;
  background: rgba(30, 41, 59, 0.7);
  backdrop-filter: blur(4px);
  border-radius: 6px;
  color: #ffffff;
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
}

.status-tag {
  display: inline-flex;
  align-items: center;
  gap: 4px;
  padding: 3px 10px;
  border-radius: 8px;
  font-size: 12px;
  font-weight: 600;
}

.status-tag.processing { background: #f3f4f6; color: #6b7280; }
.status-tag.mistake { background: #f0fdf4; color: #15803d; }
.status-tag.failed { background: #fef2f2; color: #dc2626; }
.status-tag.returned { background: #fff7ed; color: #c2410c; }
.status-tag.pending { background: #eff6ff; color: #2563eb; }
.status-tag.default { background: var(--color-surface-subtle); color: var(--color-text-secondary); }

.upload-time {
  font-size: 11px;
  color: var(--color-text-muted);
  background: var(--color-surface);
  padding: 2px 6px;
  border-radius: 6px;
  flex-shrink: 0;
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

.subject-pill.default {
  background: var(--color-surface-subtle);
  color: var(--color-text-secondary);
  border-color: var(--color-border);
}

.info-body {
  flex: 1;
  min-width: 0;
}

.record-comments {
  font-size: 13px;
  color: var(--color-text-secondary);
  line-height: 1.6;
  display: -webkit-box;
  -webkit-line-clamp: 2;
  -webkit-box-orient: vertical;
  overflow: hidden;
}

.record-card.status-failed .record-comments {
  color: #991b1b;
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
    border-radius: 16px;
  }
}
</style>
