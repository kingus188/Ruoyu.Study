<template>
  <div
    class="record-card"
    :class="[`type-${record.type}`]"
    @click="handleCardClick"
  >
    <div class="card-image">
      <img
        :src="record.thumbnailUrl || placeholderImage"
        alt="错题图片"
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
        <div class="status-tag" :class="getStatusTagClass(record)">
          {{ getStatusLabel(record) }}
        </div>
        <span class="upload-time">{{ formatTime(record.createdAt) }}</span>
      </div>

      <div class="info-tags-row">
        <span v-if="record.subject" class="subject-pill" :class="getSubjectClass(String(record.subject))">{{ record.subject }}</span>
        <span v-if="record.gradeName" class="subject-pill default">{{ record.gradeName }}</span>
      </div>

      <div class="info-body">
        <p v-if="record.errorTypeName" class="error-type">错误类型: {{ record.errorTypeName }}</p>
        <p v-if="record.description" class="record-comments">{{ record.description }}</p>
      </div>
    </div>
  </div>
</template>

<script setup lang="ts">
import type { RecordItem } from '@/types'
import { formatTime, getSubjectClass } from '@/utils/record'

const props = defineProps<{
  record: RecordItem
}>()

const emit = defineEmits<{
  'view-detail': [record: RecordItem]
}>()

const placeholderImage = 'data:image/svg+xml,%3Csvg xmlns=%22http://www.w3.org/2000/svg%22 width=%2288%22 height=%2288%22%3E%3Crect width=%2288%22 height=%2288%22 fill=%22%23f5f5f4%22/%3E%3C/svg%3E'

const handleImageError = (e: Event) => {
  ;(e.target as HTMLImageElement).src = placeholderImage
}

const getStatusLabel = (record: RecordItem): string => {
  const map: Record<string, string> = {
    '1': '待处理',
    '2': '已处理',
  }
  return map[record.status] || record.status
}

const getStatusTagClass = (record: RecordItem): string => {
  if (record.status === '1') return 'pending'
  if (record.status === '2') return 'completed'
  return 'default'
}

const handleCardClick = () => {
  emit('view-detail', props.record)
}
</script>

<style scoped>
.record-card {
  display: flex;
  gap: 14px;
  padding: 14px;
  background: var(--color-surface-elevated);
  border: 1px solid var(--color-border-subtle);
  border-radius: var(--radius-lg);
  cursor: pointer;
  transition: all 0.35s var(--ease-out-expo);
  position: relative;
  box-shadow: var(--shadow-rest);
  -webkit-tap-highlight-color: transparent;
}

.record-card:active {
  transform: scale(0.985);
  box-shadow: var(--shadow-active);
  transition-duration: 0.1s;
}

@media (hover: hover) and (pointer: fine) {
  .record-card:hover {
    border-color: var(--color-border-hover);
    transform: translateY(-2px);
    box-shadow: var(--shadow-hover);
  }
}

.card-image {
  position: relative;
  width: 88px;
  height: 88px;
  border-radius: var(--radius-md);
  overflow: hidden;
  flex-shrink: 0;
  background: var(--color-surface-subtle);
}

.card-image img {
  width: 100%;
  height: 100%;
  object-fit: cover;
  display: block;
  transition: transform 0.4s var(--ease-out-expo);
}

@media (hover: hover) and (pointer: fine) {
  .record-card:hover .card-image img {
    transform: scale(1.04);
  }
}

.image-count {
  position: absolute;
  top: 6px;
  right: 6px;
  display: flex;
  align-items: center;
  gap: 3px;
  padding: 3px 7px;
  background: rgba(15, 23, 42, 0.65);
  backdrop-filter: blur(6px);
  -webkit-backdrop-filter: blur(6px);
  border-radius: var(--radius-sm);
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
  gap: 6px;
}

.info-header {
  display: flex;
  align-items: center;
  justify-content: space-between;
  gap: 8px;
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

.status-tag.pending { background: var(--color-accent-orange-bg); color: var(--color-accent-orange); }
.status-tag.completed { background: var(--color-accent-green-bg); color: var(--color-accent-green); }
.status-tag.default { background: var(--color-surface-subtle); color: var(--color-text-secondary); }

.upload-time {
  font-size: 11px;
  color: var(--color-text-muted);
  background: var(--color-surface-subtle);
  padding: 3px 8px;
  border-radius: var(--radius-sm);
  flex-shrink: 0;
  font-weight: 500;
}

.info-body {
  flex: 1;
  min-width: 0;
}

.error-type {
  font-size: 12px;
  color: var(--color-text-tertiary);
  margin-bottom: 4px;
  font-weight: 500;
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

.info-tags-row {
  display: flex;
  gap: 6px;
  flex-wrap: wrap;
}

.subject-pill {
  padding: 3px 10px;
  border-radius: var(--radius-sm);
  font-size: 11px;
  font-weight: 600;
  letter-spacing: 0.02em;
  border: 1px solid transparent;
}

.subject-pill.math { background: #eff6ff; color: #1d4ed8; border-color: #dbeafe; }
.subject-pill.chinese { background: #fefce8; color: #a16207; border-color: #fef08a; }
.subject-pill.english { background: #f0fdf4; color: #15803d; border-color: #bbf7d0; }
.subject-pill.physics { background: #fff7ed; color: #c2410c; border-color: #fed7aa; }
.subject-pill.chemistry { background: #fdf4ff; color: #a21caf; border-color: #f0abfc; }
.subject-pill.biology { background: #ecfdf5; color: #047857; border-color: #a7f3d0; }
.subject-pill.history { background: #fff1f2; color: #be123c; border-color: #fecdd3; }
.subject-pill.geography { background: #f0f9ff; color: #0369a1; border-color: #bae6fd; }
.subject-pill.politics { background: #faf5ff; color: #7c3aed; border-color: #ddd6fe; }
.subject-pill.default { background: var(--color-surface-subtle); color: var(--color-text-secondary); border-color: var(--color-border); }

@media (max-width: 380px) {
  .record-card {
    gap: 10px;
    padding: 12px;
  }

  .card-image {
    width: 72px;
    height: 72px;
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
</style>
