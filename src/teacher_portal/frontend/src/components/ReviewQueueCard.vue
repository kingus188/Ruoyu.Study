<template>
  <div
    class="queue-card"
    role="button"
    tabindex="0"
    :aria-label="`审核 ${studentName} 的${subjectName || ''}错题`"
    @click="emit('view-detail', record)"
    @keydown.enter.self="emit('view-detail', record)"
  >
    <span ref="imageContainerRef" class="queue-thumb" @click.stop="emit('view-images', record)">
      <MistakeImage
        v-if="imgState.shouldLoad.value"
        :src="record.thumbnailUrl || placeholderImage"
        alt=""
        @load="onImgLoad"
        @error="handleImgError"
      />
      <span class="queue-imgcount">{{ record.imageCount || 1 }}</span>
    </span>

    <span class="queue-content">
      <span class="queue-top">
        <span class="queue-student">
          <span class="queue-avatar" aria-hidden="true">{{ studentName.slice(0, 1) }}</span>
          <span class="queue-student-name">{{ studentName }}</span>
        </span>
        <span v-if="subjectName" class="subject-pill" :class="getSubjectClass(subjectName)">{{ subjectName }}</span>
        <span v-if="gradeName" class="queue-grade">{{ gradeName }}</span>
        <span class="queue-time">{{ timeLabel }}</span>
      </span>

      <span v-if="record.description" class="queue-cause"><span class="queue-ai">AI</span>{{ record.description }}</span>
      <span v-else class="queue-cause muted">逐条核对原图与 AI 错因</span>

      <span class="queue-foot">
        <span v-if="reanalyzeStatus === 'pending' || reanalyzeStatus === 'running'" class="queue-reanalyze">
          <span class="queue-spinner" aria-hidden="true"></span>AI 分析中
        </span>
        <span v-else-if="reanalyzeStatus === 'failed'" class="queue-reanalyze failed">AI 重新分析失败</span>
        <span v-else>逐条审核</span>
        <span class="queue-open">
          审核
          <svg width="12" height="12" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.8" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true">
            <polyline points="9 18 15 12 9 6"/>
          </svg>
        </span>
      </span>
    </span>
  </div>
</template>

<script setup lang="ts">
import MistakeImage from '@shared/components/common/MistakeImage.vue'
import { computed, ref } from 'vue'
import type { RecordItem, ReanalyzeJobUiStatus } from '@/types'
import { getSubjectClass } from '@shared/utils/record'
import { useReanalyzePolling } from '@/composables/useReanalyzePolling'
import { useLazyImage } from '@shared/composables/useLazyImage'

const props = defineProps<{
  record: RecordItem
}>()

const emit = defineEmits<{
  'view-detail': [record: RecordItem]
  'view-images': [record: RecordItem]
}>()

const placeholderImage = 'data:image/svg+xml,%3Csvg xmlns=%22http://www.w3.org/2000/svg%22 width=%2288%22 height=%2288%22%3E%3Crect width=%2288%22 height=%2288%22 fill=%22%23f1f5f9%22/%3E%3C/svg%3E'

const imageContainerRef = ref<HTMLElement | null>(null)
const { state: imgState, onLoad: onImgLoad, onError: onImgError } = useLazyImage(imageContainerRef)

const handleImgError = (e: Event) => {
  onImgError()
  ;(e.target as HTMLImageElement).src = placeholderImage
}

const { getStatusForItem } = useReanalyzePolling()
const reanalyzeStatus = computed<ReanalyzeJobUiStatus | null>(() => getStatusForItem(props.record.id)?.status ?? null)

const studentName = computed(() => String(props.record.studentName || '学生'))
const subjectName = computed(() => String(props.record.subjectName || props.record.subject || ''))
const gradeName = computed(() => String(props.record.gradeName || props.record.grade || ''))

const timeLabel = computed(() => {
  if (!props.record.createdAt) return ''
  const date = new Date(props.record.createdAt)
  if (Number.isNaN(date.getTime())) return ''
  const time = `${String(date.getHours()).padStart(2, '0')}:${String(date.getMinutes()).padStart(2, '0')}`
  const startOfDay = (d: Date) => new Date(d.getFullYear(), d.getMonth(), d.getDate()).getTime()
  const days = Math.round((startOfDay(new Date()) - startOfDay(date)) / 86400000)
  if (days === 0) return `今天 ${time}`
  if (days === 1) return `昨天 ${time}`
  // Older items show the date only, so the student name keeps its room on phones.
  return `${date.getMonth() + 1}月${date.getDate()}日`
})
</script>

<style scoped>
.queue-card {
  display: flex;
  gap: 12px;
  width: 100%;
  height: 100%;
  padding: 12px;
  text-align: left;
  cursor: pointer;
  background: var(--color-surface-elevated);
  border: 1px solid var(--color-border);
  border-radius: var(--radius-md);
  box-shadow: var(--shadow-rest);
  transition: border-color 0.2s var(--ease-out-quart), transform 0.3s var(--ease-out-quart), box-shadow 0.3s var(--ease-out-quart);
}

.queue-card:focus-visible {
  outline: 2px solid var(--color-brand);
  outline-offset: 2px;
}

@media (hover: hover) {
  .queue-card:hover {
    transform: translateY(-1px);
    border-color: var(--color-border-hover);
    box-shadow: var(--shadow-hover);
  }
}

.queue-thumb {
  position: relative;
  flex: none;
  width: 82px;
  height: 82px;
  overflow: hidden;
  border-radius: var(--radius-sm);
  border: 1px solid var(--color-border);
  background: var(--color-surface-subtle);
}

.queue-thumb img {
  width: 100%;
  height: 100%;
  object-fit: cover;
}

.queue-imgcount {
  position: absolute;
  right: 5px;
  bottom: 5px;
  min-width: 16px;
  padding: 1px 5px;
  border-radius: 4px;
  background: rgba(24, 33, 29, 0.7);
  color: #fffdf8;
  font-family: var(--font-mono);
  font-size: 10px;
  line-height: 1.5;
  text-align: center;
}

.queue-content {
  flex: 1;
  min-width: 0;
  display: flex;
  flex-direction: column;
  gap: 6px;
}

.queue-top {
  display: flex;
  align-items: center;
  gap: 6px;
  min-width: 0;
}

.queue-student {
  flex: none;
  display: inline-flex;
  align-items: center;
  gap: 6px;
  min-width: 0;
  font-size: 13px;
  font-weight: 600;
  color: var(--color-text-primary);
}

.queue-student-name {
  max-width: 6em;
  overflow: hidden;
  text-overflow: ellipsis;
  white-space: nowrap;
}

.queue-avatar {
  flex: none;
  display: inline-grid;
  place-items: center;
  width: 24px;
  height: 24px;
  border-radius: 50%;
  background: var(--color-brand);
  color: var(--paper-high);
  font-family: var(--font-display);
  font-size: 11px;
  font-weight: 600;
}

.subject-pill {
  flex: none;
  padding: 1px 8px;
  border-radius: 6px;
  font-size: 11px;
  font-weight: 600;
  line-height: 1.6;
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

.queue-grade {
  flex: none;
  padding: 1px 8px;
  border: 1px solid var(--color-border);
  border-radius: var(--radius-full);
  font-size: 11px;
  line-height: 1.6;
  color: var(--color-text-tertiary);
}

.queue-time {
  margin-left: auto;
  flex: none;
  font-family: var(--font-mono);
  font-size: 10px;
  color: var(--color-text-muted);
}

.queue-cause {
  display: -webkit-box;
  -webkit-line-clamp: 2;
  -webkit-box-orient: vertical;
  overflow: hidden;
  font-size: 13px;
  line-height: 1.6;
  color: var(--color-text-secondary);
}

.queue-cause.muted {
  color: var(--color-text-muted);
}

.queue-ai {
  margin-right: 5px;
  font-family: var(--font-mono);
  font-size: 10px;
  letter-spacing: 0.06em;
  color: var(--seal);
}

.queue-foot {
  display: flex;
  align-items: center;
  gap: 6px;
  margin-top: auto;
  padding-top: 7px;
  border-top: 1px dashed var(--color-border);
  font-size: 11px;
  color: var(--color-text-muted);
}

.queue-open {
  margin-left: auto;
  display: inline-flex;
  align-items: center;
  gap: 2px;
  font-weight: 600;
  color: var(--color-brand);
}

.queue-reanalyze {
  display: inline-flex;
  align-items: center;
  gap: 5px;
  color: var(--color-accent-blue);
}

.queue-reanalyze.failed {
  color: var(--color-accent-red);
}

.queue-spinner {
  width: 10px;
  height: 10px;
  border-radius: 50%;
  border: 1.5px solid color-mix(in srgb, currentColor 25%, transparent);
  border-top-color: currentColor;
  animation: queue-spin 0.9s linear infinite;
}

@keyframes queue-spin {
  to { transform: rotate(360deg); }
}

@media (prefers-reduced-motion: reduce) {
  .queue-spinner { animation: none; }
}

@media (min-width: 1024px) {
  .queue-card { padding: 14px; }
  .queue-thumb { width: 92px; height: 92px; }
}
</style>
