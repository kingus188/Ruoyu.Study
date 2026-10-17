<template>
  <div
    class="record-card"
    :class="[`status-${record.status}`, `type-${record.recordType || record.type}`]"
    @click="handleCardClick"
  >
    <!-- 作业仅在确有已上传图片时展示缩略图；错题继续保持原有图片布局。 -->
    <div v-if="shouldShowImage(record)" ref="imageContainerRef" class="card-image" @click.stop="handleImageClick">
      <div v-if="imgState.loading.value" class="img-loading" aria-label="图片加载中">
        <div class="img-loading-spinner"></div>
      </div>
      <img
        v-if="imgState.shouldLoad.value"
        :src="record.thumbnailUrl || placeholderImage"
        alt="记录图片"
        @load="onImgLoad"
        @error="handleImgError"
      />
      <!-- 图片数量角标仅用于原有错题记录；作业列表只展示首图。 -->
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
      <!-- 通用作业与打卡任务使用同一标题结构。 -->
      <template v-if="isHomework(record)">
        <div class="info-header">
          <div class="header-left header-tags">
            <span v-if="record.subjectName || record.subject" class="subject-pill" :class="getSubjectClass(String(record.subjectName || record.subject))">{{ record.subjectName || record.subject }}</span>
            <span v-if="isVocabularyPlan(record)" class="subject-pill vocab-pill">背单词</span>
          </div>
          <span class="upload-time">{{ formatTime(record.createdAt) }}</span>
        </div>
        <div class="info-body">
          <p class="record-title">{{ record.title || '未命名任务' }}</p>
          <div class="homework-meta">
            <template v-if="isVocabularyPlan(record)">
              <span v-if="vocabPlanLabel(record)" class="meta-item">{{ vocabPlanLabel(record) }}</span>
              <span v-if="vocabDailyLabel(record)" class="meta-item">{{ vocabDailyLabel(record) }}</span>
              <span v-if="vocabStatusLabel(record)" class="meta-item">{{ vocabStatusLabel(record) }}</span>
              <span v-if="!record.vocabPlan" class="meta-item">计划信息不可用</span>
            </template>
            <template v-else-if="isPeriodicCheckIn(record)">
              <span v-if="record.startDate" class="meta-item">开始：{{ record.startDate }}</span>
              <span v-if="record.periodDays" class="meta-item">连续 {{ record.periodDays }} 天</span>
            </template>
            <template v-else>
              <span v-if="getStatusLabel(record)" class="meta-item">{{ getStatusLabel(record) }}</span>
              <span v-if="record.deadline" class="meta-item">截止：{{ formatDate(record.deadline) }}</span>
            </template>
          </div>
          <VocabularyPlanStatistics v-if="isVocabularyPlan(record)" :stats="record.vocabStats" :error="record.vocabStatsError" @retry="$emit('retry-statistics')" />
        </div>
      </template>

      <!-- 原有 pending/mistake 卡片 -->
      <template v-else>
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
      </template>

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
        <p v-else-if="record.description" class="record-comments">{{ record.description }}</p>
        <p v-else class="record-comments"></p>
      </div>
    </div>
  </div>
</template>

<script setup lang="ts">
import { computed, ref } from 'vue'
import VocabularyPlanStatistics from './VocabularyPlanStatistics.vue'
import type { RecordItem, ReanalyzeJobUiStatus } from '@/types'
import type { VocabPlan } from '@/composables/useVocabulary'
import { formatTime, getSubjectClass } from '@shared/utils/record'
import { useReanalyzePolling } from '@/composables/useReanalyzePolling'
import { useLazyImage } from '@shared/composables/useLazyImage'

const props = defineProps<{
  record: RecordItem
}>()

const emit = defineEmits<{
  'retry-statistics': []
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

// 判断是否为 PeriodicCheckIn 任务卡片（type==="homework" 且 taskType==="PeriodicCheckIn"）。
const isPeriodicCheckIn = (record: RecordItem): boolean => {
  return record.type === 'homework' && record.taskType === 'PeriodicCheckIn'
}

// 判断是否为背单词（VocabularyPlan）作业卡片。
const isVocabularyPlan = (record: RecordItem): boolean => {
  return record.type === 'homework'
    && (record.taskType === 'VocabularyPlan' || record.homeworkType === 'VocabularyPlan')
}

// 背单词卡片的计划数据（由 RecordList 按 planId 批量查询后写入；可能为 null）。
const vocabPlan = (record: RecordItem): VocabPlan | null => {
  const plan = record.vocabPlan
  return plan && typeof plan === 'object' ? (plan as VocabPlan) : null
}

const vocabPlanLabel = (record: RecordItem): string => {
  const plan = vocabPlan(record)
  if (!plan) return ''
  const scope = plan.unitIds && plan.unitIds.length > 0 ? `${plan.unitIds.length} 个单元` : '整本书'
  return `范围：${scope}`
}

const vocabDailyLabel = (record: RecordItem): string => {
  const plan = vocabPlan(record)
  if (!plan) return ''
  const total = typeof plan.totalWords === 'number' ? ` / 共 ${plan.totalWords} 词` : ''
  return `每日 ${plan.dailyNewWords} 词${total}`
}

const vocabStatusLabel = (record: RecordItem): string => {
  const plan = vocabPlan(record)
  if (!plan) return ''
  switch (plan.status) {
    case 'Active':
      return plan.controller === 'Teacher' ? '进行中 · 教师控制' : '进行中 · 学生自控'
    case 'Completed':
      return '已完成'
    case 'Ended':
      return '已结束'
    default:
      return ''
  }
}

const isHomework = (record: RecordItem): boolean => record.type === 'homework'

const shouldShowImage = (record: RecordItem): boolean => {
  return !isHomework(record) || Boolean(record.thumbnailUrl)
}

const formatDate = (value: unknown): string => {
  if (typeof value !== 'string' || !value) return ''
  const date = new Date(value)
  return Number.isNaN(date.getTime()) ? value : date.toLocaleDateString('zh-CN')
}

const getStatusLabel = (record: RecordItem): string => {
  if (record.type === 'pending') return '待审核'
  // PeriodicCheckIn 批次无稳定批次状态，不展示状态标签。
  if (isPeriodicCheckIn(record)) return ''
  if (record.type === 'mistake') return ''
  const map: Record<string, string> = {
    '1': '待提交',
    '2': '待批阅',
    '3': '已批阅',
    processing: '处理中',
    completed: '已完成',
    failed: '处理失败',
    returned: '已退回',
    pending: '待处理',
  }
  const status = record.status
  if (!status) return ''
  return map[status] || status
}

const getStatusTagClass = (record: RecordItem): string => {
  if (record.status === '1') return 'pending'
  if (record.status === '2') return 'processing'
  if (record.status === '3') return 'default'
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
  if (isHomework(props.record)) {
    emit('view-detail', props.record)
    return
  }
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

.subject-pill.vocab-pill {
  background: var(--color-accent-yellow-bg);
  color: var(--color-accent-yellow);
  border-color: var(--color-accent-yellow-border);
}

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

.record-title {
  font-family: var(--font-display);
  font-size: 16px;
  letter-spacing: 0.02em;
  font-weight: 600;
  color: var(--color-text-primary);
  line-height: 1.5;
  margin: 0 0 6px;
  display: -webkit-box;
  -webkit-line-clamp: 2;
  -webkit-box-orient: vertical;
  overflow: hidden;
}

.homework-meta {
  display: flex;
  flex-wrap: wrap;
  gap: 8px;
  margin-top: 4px;
}

.meta-item {
  font-size: 12px;
  color: var(--color-text-muted);
  background: var(--color-surface);
  padding: 2px 8px;
  border-radius: 6px;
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
