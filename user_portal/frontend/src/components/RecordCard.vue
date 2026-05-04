<template>
  <div
    class="record-card"
    :class="[`status-${record.status}`, `type-${record.recordType || record.type}`]"
    @click="handleCardClick"
  >
    <div v-if="isTask" class="card-task-icon" :class="taskIconClass">
      <span class="task-emoji">{{ taskEmoji }}</span>
    </div>
    <div v-else class="card-image">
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
      <div v-if="record.status === 'processing'" class="processing-badge">
        <div class="processing-spinner"></div>
        <span>处理中</span>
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
        <span v-if="record.subject" class="subject-pill" :class="getSubjectClass(record.subject)">{{ record.subject }}</span>
        <span v-if="record.grade" class="subject-pill default">{{ record.grade }}</span>
        <span v-else-if="record.gradeName" class="subject-pill default">{{ record.gradeName }}</span>
      </div>

      <div class="info-body">
        <p v-if="record.comments" class="record-comments">{{ record.comments }}</p>
        <p v-else class="record-comments">{{ getRecordDesc(record) }}</p>
      </div>

      <div class="card-actions">
        <button
          v-if="record.status === 'failed' || record.status === 'user_action'"
          class="action-btn reupload"
          @click.stop="handleReupload"
        >
          <svg width="14" height="14" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round">
            <path d="M21 15v4a2 2 0 0 1-2 2H5a2 2 0 0 1-2-2v-4"/>
            <polyline points="17 8 12 3 7 8"/>
            <line x1="12" y1="3" x2="12" y2="15"/>
          </svg>
          {{ record.status === 'user_action' ? '重新上传' : '重新上传' }}
        </button>
        <button
          v-if="isTask && record.pdfUrl"
          class="action-btn view"
          @click.stop="handleViewDetail"
        >
          <svg width="14" height="14" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round">
            <path d="M14 2H6a2 2 0 0 0-2 2v16a2 2 0 0 0 2 2h12a2 2 0 0 0 2-2V8z"/>
            <polyline points="14 2 14 8 20 8"/>
          </svg>
          查看详情
        </button>
        <button
          v-if="showDelete && !isTask"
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
import { computed } from 'vue'

interface RecordItem {
  id: string
  recordType?: string
  type?: string
  status: string
  taskType?: string
  thumbnailUrl?: string
  imageUrl?: string
  imageCount: number
  subject?: string
  grade?: string
  gradeName?: string
  comments?: string
  description?: string
  knowledgePoint?: string
  failReason?: string
  pdfUrl?: string
  title?: string
  homeworkInfo?: {
    score: number
    teacherComment?: string
    correctedAt?: string
  }
  createdAt: string
  [key: string]: unknown
}

const props = defineProps<{
  record: RecordItem
  showDelete?: boolean
}>()

const emit = defineEmits<{
  'view-detail': [record: RecordItem]
  'reupload': [record: RecordItem]
  'delete': [record: RecordItem]
}>()

const placeholderImage = 'data:image/svg+xml,%3Csvg xmlns=%22http://www.w3.org/2000/svg%22 width=%2288%22 height=%2288%22%3E%3Crect width=%2288%22 height=%2288%22 fill=%22%23f5f5f4%22/%3E%3C/svg%3E'

const isTask = computed(() => {
  return props.record.recordType === 'task' || props.record.type === 'task'
})

const taskEmoji = computed(() => {
  const map = {
    vocabulary: '📖',
    homework: '📋',
  }
  return map[props.record.taskType as keyof typeof map] || '📌'
})

const taskIconClass = computed(() => {
  const map = {
    vocabulary: 'vocabulary',
    homework: 'homework-task',
  }
  return map[props.record.taskType as keyof typeof map] || 'default'
})

const taskTypeLabel = computed(() => {
  const map = {
    vocabulary: '背单词',
    homework: '作业任务',
  }
  return map[props.record.taskType as keyof typeof map] || '任务'
})

const handleImageError = (e: Event) => {
  ;(e.target as HTMLImageElement).src = placeholderImage
}

const getStatusLabel = (record: RecordItem): string => {
  if (record.recordType === 'task' || record.type === 'task') {
    const map = { pending: '待完成', completed: '已完成' }
    return map[record.status as keyof typeof map] || record.status
  }
  const map = {
    processing: '待系统处理',
    completed: '已完成',
    failed: '处理失败',
    user_action: '待处理',
  }
  return map[record.status as keyof typeof map] || record.status
}

const getStatusTagClass = (record: RecordItem): string => {
  if (record.status === 'processing') return 'processing'
  if (record.status === 'failed') return 'failed'
  if (record.status === 'user_action') return 'user_action'
  if (record.status === 'pending') return 'pending'
  if (record.recordType === 'task' || record.type === 'task') return 'task'
  if (record.type === 'mistake') return 'mistake'
  if (record.type === 'homework') return 'homework'
  return 'default'
}

const getRecordTitle = (record: RecordItem): string => {
  if (record.recordType === 'task' || record.type === 'task') {
    return record.title || taskTypeLabel.value
  }
  if (record.status === 'processing') return '待系统处理...'
  if (record.status === 'failed') return record.failReason || '处理失败'
  if (record.status === 'user_action') return record.comments || '需要您处理'
  if (record.type === 'upload') return '图片已处理完成'
  if (record.type === 'mistake') return record.knowledgePoint || '未识别知识点'
  if (record.type === 'homework') return record.knowledgePoint || '作业'
  return '未知记录'
}

const getRecordDesc = (record: RecordItem): string => {
  if (record.recordType === 'task' || record.type === 'task') {
    return record.description || '点击查看详情'
  }
  if (record.status === 'processing') return '图片正在处理，请稍后查看结果'
  if (record.status === 'failed') return '图片质量不佳或无法识别，建议重新上传'
  if (record.status === 'user_action') return record.comments || '系统处理遇到问题，需要您重新上传'
  if (record.type === 'homework' && record.homeworkInfo?.teacherComment) {
    return `评语：${record.homeworkInfo.teacherComment}`
  }
  return record.description || '暂无描述'
}

const getSubjectClass = (subject: string): string => {
  const map = {
    '数学': 'math',
    '语文': 'chinese',
    '英语': 'english',
    '物理': 'physics',
    '化学': 'chemistry',
    '生物': 'biology',
    '历史': 'history',
    '地理': 'geography',
    '政治': 'politics',
  }
  return map[subject as keyof typeof map] || 'default'
}

const formatTime = (dateStr: string): string => {
  if (!dateStr) return ''
  const date = new Date(dateStr)
  const now = new Date()
  const diff = now.getTime() - date.getTime()
  const day = 24 * 60 * 60 * 1000
  if (diff < day) return '今天'
  if (diff < 2 * day) return '昨天'
  if (diff < 7 * day) return `${Math.floor(diff / day)}天前`
  return date.toLocaleDateString('zh-CN', { month: 'short', day: 'numeric' })
}

const handleCardClick = () => {
  emit('view-detail', props.record)
}

const handleViewDetail = () => {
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
  background: #ffffff;
  border: 1px solid #e7e5e4;
  border-radius: 16px;
  cursor: pointer;
  transition: all 0.3s cubic-bezier(0.4, 0, 0.2, 1);
  position: relative;
  box-shadow: 0 1px 2px rgba(68, 64, 60, 0.04), 0 4px 8px rgba(68, 64, 60, 0.02);
}

.record-card:hover {
  border-color: #d6d3d1;
  transform: translateY(-2px);
  box-shadow: 0 8px 24px -6px rgba(68, 64, 60, 0.08), 0 2px 4px rgba(68, 64, 60, 0.04);
}

.record-card.status-processing {
  border-color: #e7e5e4;
  background: #fafaf9;
}

.record-card.status-failed,
.record-card.status-user_action {
  border-color: #fecaca;
  background: #fef2f2;
}

.record-card.status-failed:hover,
.record-card.status-user_action:hover {
  border-color: #fca5a5;
  box-shadow: 0 8px 24px -6px rgba(220, 38, 38, 0.08);
}

.record-card.status-pending {
  border-color: #bfdbfe;
  background: #eff6ff;
}

.record-card.status-pending:hover {
  border-color: #93c5fd;
  box-shadow: 0 8px 24px -6px rgba(29, 78, 216, 0.08);
}

.card-image {
  position: relative;
  width: 96px;
  height: 96px;
  border-radius: 14px;
  overflow: hidden;
  flex-shrink: 0;
  background: #f5f5f4;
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
  background: linear-gradient(135deg, #f0fdf4 0%, #dcfce7 100%);
  border: 1px solid #bbf7d0;
}

.card-task-icon.homework-task {
  background: linear-gradient(135deg, #eff6ff 0%, #dbeafe 100%);
  border: 1px solid #bfdbfe;
}

.card-task-icon.default {
  background: linear-gradient(135deg, #faf5ff 0%, #f3e8ff 100%);
  border: 1px solid #e9d5ff;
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
  background: rgba(68, 64, 60, 0.7);
  backdrop-filter: blur(4px);
  border-radius: 6px;
  color: #ffffff;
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
  background: rgba(68, 64, 60, 0.75);
  backdrop-filter: blur(6px);
  border-radius: 6px;
  color: #ffffff;
  font-size: 10px;
  font-weight: 500;
}

.processing-spinner {
  width: 10px;
  height: 10px;
  border: 1.5px solid rgba(255, 255, 255, 0.3);
  border-top-color: #ffffff;
  border-radius: 50%;
  animation: spin 0.8s linear infinite;
}

@keyframes spin {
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

.status-tag.processing {
  background: #f3f4f6;
  color: #6b7280;
}

.status-tag.mistake {
  background: #f0fdf4;
  color: #15803d;
}

.status-tag.homework {
  background: #eff6ff;
  color: #1d4ed8;
}

.status-tag.failed {
  background: #fef2f2;
  color: #dc2626;
}

.status-tag.user_action {
  background: #fff7ed;
  color: #c2410c;
}

.status-tag.pending {
  background: #eff6ff;
  color: #2563eb;
}

.status-tag.task {
  background: #eff6ff;
  color: #1d4ed8;
}

.status-tag.default {
  background: #f5f5f4;
  color: #57534e;
}

.upload-time {
  font-size: 11px;
  color: #a8a29e;
  background: rgba(250, 250, 249, 0.8);
  padding: 2px 6px;
  border-radius: 6px;
  flex-shrink: 0;
}

.info-body {
  flex: 1;
  min-width: 0;
}

.record-comments {
  font-size: 13px;
  color: #57534e;
  line-height: 1.6;
  display: -webkit-box;
  -webkit-line-clamp: 2;
  -webkit-box-orient: vertical;
  overflow: hidden;
}

.record-card.status-failed .record-comments {
  color: #991b1b;
}

.info-footer {
  display: flex;
  align-items: center;
  justify-content: space-between;
  margin-top: 8px;
}

.tags {
  display: flex;
  gap: 6px;
  flex-wrap: wrap;
}

.tag {
  padding: 2px 8px;
  background: #f5f5f4;
  border-radius: 6px;
  font-size: 11px;
  color: #78716c;
}

.task-type-tag {
  background: #eff6ff;
  color: #1d4ed8;
  font-weight: 500;
}

.subject-tag.math { background: #eff6ff; color: #1d4ed8; }
.subject-tag.chinese { background: #fefce8; color: #a16207; }
.subject-tag.english { background: #f0fdf4; color: #15803d; }
.subject-tag.physics { background: #fff7ed; color: #c2410c; }
.subject-tag.chemistry { background: #fdf4ff; color: #a21caf; }
.subject-tag.biology { background: #ecfdf5; color: #047857; }
.subject-tag.history { background: #fff1f2; color: #be123c; }
.subject-tag.geography { background: #f0f9ff; color: #0369a1; }
.subject-tag.politics { background: #faf5ff; color: #7c3aed; }
.subject-tag.default { background: #f5f5f4; color: #57534e; }

.score-tag {
  background: #fefce8;
  color: #a16207;
  font-weight: 600;
}

.card-actions {
  display: flex;
  align-items: center;
  justify-content: flex-end;
  gap: 8px;
  margin-top: 10px;
}

.action-btn {
  display: inline-flex;
  align-items: center;
  justify-content: center;
  gap: 4px;
  padding: 6px 12px;
  border-radius: 8px;
  font-size: 12px;
  font-weight: 500;
  cursor: pointer;
  transition: all 0.2s ease;
  border: none;
}

.action-btn:active {
  transform: scale(0.96);
}

.action-btn.view {
  background: #f5f5f4;
  color: #57534e;
  border: 1px solid #e7e5e4;
}

.action-btn.view:hover {
  background: #e7e5e4;
}

.action-btn.reupload {
  background: #fff7ed;
  color: #c2410c;
  border: 1px solid #fed7aa;
}

.action-btn.reupload:hover {
  background: #ffedd5;
}

.action-btn.delete {
  background: transparent;
  color: #a8a29e;
  border: 1px solid transparent;
}

.action-btn.delete:hover {
  background: #fef2f2;
  color: #dc2626;
  border-color: #fecaca;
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

  .record-title {
    font-size: 13px;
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
    border-radius: 16px;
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

.subject-pill.math { background: #eff6ff; color: #1d4ed8; border-color: #dbeafe; }
.subject-pill.chinese { background: #fefce8; color: #a16207; border-color: #fef08a; }
.subject-pill.english { background: #f0fdf4; color: #15803d; border-color: #bbf7d0; }
.subject-pill.physics { background: #fff7ed; color: #c2410c; border-color: #fed7aa; }
.subject-pill.chemistry { background: #fdf4ff; color: #a21caf; border-color: #f0abfc; }
.subject-pill.biology { background: #ecfdf5; color: #047857; border-color: #a7f3d0; }
.subject-pill.history { background: #fff1f2; color: #be123c; border-color: #fecdd3; }
.subject-pill.geography { background: #f0f9ff; color: #0369a1; border-color: #bae6fd; }
.subject-pill.politics { background: #faf5ff; color: #7c3aed; border-color: #ddd6fe; }
.subject-pill.default { background: #f5f5f4; color: #57534e; border-color: #e7e5e4; }
</style>
