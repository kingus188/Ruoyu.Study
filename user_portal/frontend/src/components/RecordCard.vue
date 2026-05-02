<template>
  <div
    class="record-card"
    :class="[`status-${record.status}`, `type-${record.type}`]"
    @click="handleCardClick"
  >
    <div class="card-image">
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
      <!-- 处理中遮罩 -->
      <div v-if="record.status === 'processing'" class="status-overlay processing">
        <div class="spinner-small"></div>
      </div>
    </div>

    <div class="card-info">
      <div class="info-header">
        <div class="status-tag" :class="getStatusTagClass(record)">
          {{ getStatusLabel(record) }}
        </div>
        <span class="upload-time">{{ formatTime(record.createdAt) }}</span>
      </div>

      <div class="info-body">
        <h4 class="record-title">{{ getRecordTitle(record) }}</h4>
        <p class="record-desc">{{ getRecordDesc(record) }}</p>
      </div>

      <div class="info-footer">
        <div class="tags">
          <span v-if="record.subject" class="tag subject-tag" :class="getSubjectClass(record.subject)">
            {{ record.subject }}
          </span>
          <span v-if="record.grade" class="tag">{{ record.grade }}</span>
          <span v-if="record.type === 'homework' && record.homeworkInfo?.score !== undefined" class="tag score-tag">
            {{ record.homeworkInfo.score }}分
          </span>
        </div>
      </div>

      <!-- 操作按钮区 -->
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
          v-else-if="record.status !== 'processing'"
          class="action-btn view"
          @click.stop="handleViewDetail"
        >
          <svg width="14" height="14" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round">
            <path d="M1 12s4-8 11-8 11 8 11 8-4 8-11 8-11-8-11-8z"/>
            <circle cx="12" cy="12" r="3"/>
          </svg>
          查看详情
        </button>
        <button
          v-if="record.status === 'processing'"
          class="action-btn delete"
          @click.stop="handleDelete"
        >
          <svg width="14" height="14" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round">
            <polyline points="3 6 5 6 21 6"/>
            <path d="M19 6v14a2 2 0 0 1-2 2H7a2 2 0 0 1-2-2V6m3 0V4a2 2 0 0 1 2-2h4a2 2 0 0 1 2 2v2"/>
          </svg>
          删除
        </button>
        <button
          v-else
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

<script setup>
import { ref } from 'vue'

const props = defineProps({
  record: {
    type: Object,
    required: true,
  },
})

const emit = defineEmits(['view-detail', 'reupload', 'delete'])

const placeholderImage = 'data:image/svg+xml,%3Csvg xmlns=%22http://www.w3.org/2000/svg%22 width=%2288%22 height=%2288%22%3E%3Crect width=%2288%22 height=%2288%22 fill=%22%23f5f5f4%22/%3E%3C/svg%3E'

const handleImageError = (e) => {
  e.target.src = placeholderImage
}

const getStatusLabel = (record) => {
  const map = {
    processing: '处理中',
    completed: record.type === 'mistake' ? '错题' : '作业',
    failed: '处理失败',
  }
  return map[record.status] || record.status
}

const getStatusTagClass = (record) => {
  if (record.status === 'processing') return 'processing'
  if (record.status === 'failed') return 'failed'
  if (record.type === 'mistake') return 'mistake'
  if (record.type === 'homework') return 'homework'
  return 'default'
}

const getRecordTitle = (record) => {
  if (record.status === 'processing') return 'AI 识别中...'
  if (record.status === 'failed') return record.failReason || '处理失败'
  if (record.type === 'mistake') return record.knowledgePoint || '未识别知识点'
  if (record.type === 'homework') return record.knowledgePoint || '作业'
  return '未知记录'
}

const getRecordDesc = (record) => {
  if (record.status === 'processing') return '图片正在处理，请稍后查看结果'
  if (record.status === 'failed') return '图片质量不佳或无法识别，建议重新上传'
  if (record.type === 'homework' && record.homeworkInfo?.teacherComment) {
    return `评语：${record.homeworkInfo.teacherComment}`
  }
  return record.description || '暂无描述'
}

const getSubjectClass = (subject) => {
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
  return map[subject] || 'default'
}

const formatTime = (dateStr) => {
  if (!dateStr) return ''
  const date = new Date(dateStr)
  const now = new Date()
  const diff = now - date
  const day = 24 * 60 * 60 * 1000
  if (diff < day) return '今天'
  if (diff < 2 * day) return '昨天'
  if (diff < 7 * day) return `${Math.floor(diff / day)}天前`
  return date.toLocaleDateString('zh-CN', { month: 'short', day: 'numeric' })
}

const handleCardClick = () => {
  if (props.record.status === 'failed') {
    // 处理失败状态下点击卡片不跳转，由按钮操作
    return
  }
  if (props.record.status === 'processing') {
    return
  }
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
}

.record-card:hover {
  border-color: #d6d3d1;
  transform: translateY(-2px);
  box-shadow: 0 8px 24px -6px rgba(68, 64, 60, 0.08);
}

.record-card.status-processing {
  border-color: #e7e5e4;
  background: #fafaf9;
}

.record-card.status-failed {
  border-color: #fecaca;
  background: #fef2f2;
}

.record-card.status-failed:hover {
  border-color: #fca5a5;
  box-shadow: 0 8px 24px -6px rgba(220, 38, 38, 0.08);
}

.card-image {
  position: relative;
  width: 88px;
  height: 88px;
  border-radius: 12px;
  overflow: hidden;
  flex-shrink: 0;
  background: #f5f5f4;
}

.card-image img {
  width: 100%;
  height: 100%;
  object-fit: cover;
  display: block;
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

.status-overlay {
  position: absolute;
  inset: 0;
  display: flex;
  align-items: center;
  justify-content: center;
  background: rgba(68, 64, 60, 0.35);
  backdrop-filter: blur(2px);
}

.spinner-small {
  width: 24px;
  height: 24px;
  border: 2px solid rgba(255, 255, 255, 0.3);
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
  justify-content: space-between;
}

.info-header {
  display: flex;
  align-items: center;
  justify-content: space-between;
  margin-bottom: 6px;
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

.status-tag.default {
  background: #f5f5f4;
  color: #57534e;
}

.upload-time {
  font-size: 12px;
  color: #a8a29e;
  flex-shrink: 0;
}

.info-body {
  flex: 1;
  min-width: 0;
}

.record-title {
  font-size: 14px;
  font-weight: 600;
  color: #44403c;
  margin-bottom: 4px;
  white-space: nowrap;
  overflow: hidden;
  text-overflow: ellipsis;
}

.record-card.status-failed .record-title {
  color: #991b1b;
}

.record-desc {
  font-size: 12px;
  color: #78716c;
  line-height: 1.5;
  display: -webkit-box;
  -webkit-line-clamp: 2;
  -webkit-box-orient: vertical;
  overflow: hidden;
}

.record-card.status-failed .record-desc {
  color: #b91c1c;
}

.record-card.status-processing .record-title,
.record-card.status-processing .record-desc {
  color: #78716c;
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

/* 操作按钮 */
.card-actions {
  display: flex;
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
  flex: 1;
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

/* PC端：hover时显示操作按钮 */
@media (hover: hover) {
  .card-actions {
    opacity: 0;
    transform: translateY(4px);
    transition: all 0.25s cubic-bezier(0.4, 0, 0.2, 1);
  }

  .record-card:hover .card-actions {
    opacity: 1;
    transform: translateY(0);
  }
}

/* 移动端适配 */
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

  .record-title {
    font-size: 13px;
  }

  .action-btn {
    padding: 5px 10px;
    font-size: 11px;
  }
}
</style>
