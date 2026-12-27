<template>
  <BaseDrawer :visible="visible" max-width="520px" :drawer-class="['detail-drawer', drawerClass].filter(Boolean).join(' ')" @close="handleClose">
    <template #header>
      <CloseButton variant="floating" :aria-label="record?.type === 'mistake' ? '关闭错题详情' : '关闭'" @click="handleClose" />
    </template>

    <SkeletonCard v-if="loading" variant="detail" media :count="2" />

    <p v-else-if="error" class="ip-alert detail-error" role="alert">{{ error }} <button type="button" @click="$emit('retry')">重试</button></p>

    <div v-else-if="record" class="detail-content">
      <div class="detail-main">
        <div v-if="isTask" class="detail-task-section">
          <div class="task-detail-header">
            <div class="task-icon-large">
              <span>{{ taskEmoji }}</span>
            </div>
            <div class="task-meta">
              <h3 class="detail-knowledge">{{ displayRecord.title || '任务详情' }}</h3>
              <p class="detail-desc">{{ displayRecord.description || '' }}</p>
            </div>
          </div>

          <div v-if="displayRecord.pdfUrl" class="pdf-preview-section">
            <iframe
              :src="displayRecord.pdfUrl"
              class="pdf-iframe"
              frameborder="0"
            ></iframe>
          </div>

          <div class="task-actions">
            <button v-if="displayRecord.pdfUrl" class="task-action-btn print" @click="printPdf">
              <svg width="16" height="16" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round">
                <polyline points="6 9 6 2 18 2 18 9"/>
                <path d="M6 18H4a2 2 0 0 1-2-2v-5a2 2 0 0 1 2-2h16a2 2 0 0 1 2 2v5a2 2 0 0 1-2 2h-2"/>
                <rect x="6" y="14" width="12" height="8"/>
              </svg>
              打印
            </button>
            <button v-if="displayRecord.pdfUrl" class="task-action-btn open" @click="openPdfNewTab">
              <svg width="16" height="16" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round">
                <path d="M18 13v6a2 2 0 0 1-2 2H5a2 2 0 0 1-2-2V8a2 2 0 0 1 2-2h6"/>
                <polyline points="15 3 21 3 21 9"/>
                <line x1="10" y1="14" x2="21" y2="3"/>
              </svg>
              新窗口打开
            </button>
            <button v-if="displayRecord.status === 'pending'" class="task-action-btn complete" @click="$emit('mark-complete', record)">
              <svg width="16" height="16" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round">
                <polyline points="20 6 9 17 4 12"/>
              </svg>
              标记完成
            </button>
          </div>

          <div class="detail-tags" style="margin-top: 16px;">
            <span v-if="displayRecord.subject" class="tag">{{ displayRecord.subject }}</span>
            <span v-if="displayRecord.gradeName" class="tag">{{ displayRecord.gradeName }}</span>
            <span v-if="displayRecord.taskType" class="tag">{{ getTaskTypeLabel(displayRecord.taskType) }}</span>
          </div>
        </div>

        <RecordPhotoGallery
          ref="gallery"
          v-if="!isTask && imageUrls.length"
          :key="displayRecord.id"
          v-model:index="photo"
          :images="imageUrls"
          :thumbnails="thumbnailUrls"
          :can-delete="showDelete && canDelete"
          @delete="$emit('delete-image', $event)"
          @preview="$emit('open-preview', imageUrls, $event)"
        />

        <div v-if="!isTask" class="detail-info">
          <button v-if="displayRecord.sourceExam" type="button" class="task-action-btn"
            @click="emit('open-exam', displayRecord.sourceExam.id)">
            来源考试：{{ displayRecord.sourceExam.title || '未命名试卷' }}
          </button>
          <MistakeRecap :record="displayRecord">
            <template #metadata>
              <span>{{ [displayRecord.subject, displayRecord.grade || displayRecord.gradeName].filter(Boolean).join(' · ') }}</span>
              <time :datetime="displayRecord.createdAt" :title="exactLabel(displayRecord.createdAt)">{{ momentLabel(displayRecord.createdAt) }}</time>
            </template>
          </MistakeRecap>
          <slot name="practice" />

          <p v-if="displayRecord.status === 'returned' && displayRecord.returnReason" class="detail-comments">{{ displayRecord.returnReason }}</p>
          <p v-else-if="displayRecord.comments" class="detail-comments">{{ displayRecord.comments }}</p>

          <div v-if="showDelete && canDelete" class="detail-actions">
            <button class="detail-delete-btn" @click="$emit('delete-record', record)">
              <svg width="14" height="14" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round">
                <polyline points="3 6 5 6 21 6"/>
                <path d="M19 6v14a2 2 0 0 1-2 2H7a2 2 0 0 1-2-2V6m3 0V4a2 2 0 0 1 2-2h4a2 2 0 0 1 2 2v2"/>
              </svg>
              删除此记录
            </button>
          </div>
        </div>
      </div>
    </div>

  </BaseDrawer>
</template>

<script setup lang="ts">
import MistakeRecap from '@shared/components/data/MistakeRecap.vue'
import RecordPhotoGallery from '@shared/components/data/RecordPhotoGallery.vue'
import { computed, ref, toRef, watch } from 'vue'
import type { RecordItem } from '@/types'
import { getTaskEmoji, getTaskTypeLabel } from '@/utils/record'
import { exactLabel, momentLabel } from '@shared/utils/dateTime'
import BaseDrawer from '@shared/components/data/BaseDrawer.vue'
import CloseButton from '@shared/components/common/CloseButton.vue'
import { useBackClose } from '@shared/composables/useBackClose'
import SkeletonCard from '@shared/components/common/SkeletonCard.vue'

const props = defineProps<{
  visible: boolean
  record: RecordItem | null
  detailData: RecordItem | null
  loading: boolean
  /** Picture shown in the viewer over this record; the photo here follows it. */
  previewIndex?: number
  showDelete: boolean
  error?: string
  drawerClass?: string
}>()

const emit = defineEmits<{
  close: []
  retry: []
  'open-exam': [id: string]
  'delete-image': [index: number]
  'delete-record': [record: RecordItem]
  'mark-complete': [record: RecordItem]
  'open-preview': [urls: string[], index: number]
}>()


const displayRecord = computed<RecordItem>(() => {
  return props.detailData || props.record || {} as RecordItem
})

const isTask = computed(() => {
  const r = displayRecord.value
  return r && (r.recordType === 'task' || r.type === 'task')
})

const taskEmoji = computed(() => {
  return getTaskEmoji(displayRecord.value.taskType)
})

const photo = ref(0)
const gallery = ref<InstanceType<typeof RecordPhotoGallery> | null>(null)
defineExpose({ resume: () => gallery.value?.resume() })
watch(() => displayRecord.value.id, () => { photo.value = 0 })
watch(() => props.previewIndex, index => { if (index !== undefined && index < imageUrls.value.length) photo.value = index })

const imageUrls = computed(() => {
  if (props.detailData?.imageUrls) return props.detailData.imageUrls
  if (props.record?.imageUrl) return [props.record.imageUrl]
  return []
})

const thumbnailUrls = computed(() => {
  if (props.detailData?.thumbnailUrls) return props.detailData.thumbnailUrls
  if (props.detailData?.imageUrls) return props.detailData.imageUrls
  if (props.record?.thumbnailUrl) return [props.record.thumbnailUrl]
  if (props.record?.imageUrl) return [props.record.imageUrl]
  return []
})

const handleClose = () => {
  emit('close')
}
useBackClose(toRef(props, 'visible'), handleClose)

const printPdf = () => {
  const r = displayRecord.value
  if (!r?.pdfUrl) return
  const printWindow = window.open(r.pdfUrl, '_blank')
  if (printWindow) {
    printWindow.addEventListener('load', () => {
      printWindow.print()
    })
  }
}

const openPdfNewTab = () => {
  const r = displayRecord.value
  if (!r?.pdfUrl) return
  window.open(r.pdfUrl, '_blank')
}

const canDelete = computed(() => {
  const r = displayRecord.value
  if (!r) return false
  return r.status === 'returned'
})

</script>

<style>
/* BaseDrawer teleports to <body>, so scoped :deep() rules never reach its container;
   these rules are global and keyed by this drawer's class instead. */
.drawer-overlay > .drawer-container.detail-drawer {
  max-height: 85vh;
}

.drawer-overlay > .drawer-container.detail-drawer .drawer-header {
  padding: 12px 12px 0;
}

.drawer-overlay > .drawer-container.detail-drawer .drawer-handle {
  margin-bottom: 0;
  border-radius: 100px;
}

.drawer-overlay > .drawer-container.detail-drawer .drawer-body {
  padding: 12px 20px max(20px, env(safe-area-inset-bottom));
}

@media (min-width: 768px) {
  .drawer-overlay > .drawer-container.detail-drawer {
    border-radius: var(--radius-xl);
    max-height: 90vh;
  }
  .drawer-overlay > .drawer-container.detail-drawer .drawer-handle {
    display: none;
  }
}

@media (min-width: 1024px) {
  .drawer-overlay > .drawer-container.detail-drawer {
    width: min(1100px, calc(100vw - 48px));
    max-width: none;
  }
  .drawer-overlay > .drawer-container.detail-drawer .drawer-header {
    padding: 12px 12px 0;
  }
  .drawer-overlay > .drawer-container.detail-drawer .drawer-body {
    padding: 0 20px 20px;
  }
}
</style>

<style scoped>
/* The close button floats over the drawer's top corner; the alert starts below it. */
.detail-error { margin: 40px 0 8px; }

.detail-main {
  display: flex;
  flex-direction: column;
}

@media (min-width: 1024px) {
  .detail-main:has(.detail-task-section) {
    flex-direction: row;
    height: 90vh;
    max-height: 800px;
  }
}


.detail-info {
  min-width: 0;
  overflow-wrap: anywhere;
  padding: 0 4px;
}

@media (min-width: 768px) {
  .detail-info {
    min-width: 0;
    padding: 0;
    overflow-wrap: anywhere;
  }
}

.detail-header {
  display: flex;
  align-items: center;
  justify-content: space-between;
  margin-bottom: 12px;
  flex-wrap: wrap;
  gap: 8px;
}

@media (min-width: 1024px) {
  .detail-header {
    margin-bottom: 20px;
  }
}

.detail-tags-row {
  display: flex;
  gap: 8px;
  align-items: center;
}

.detail-status-tag {
  display: inline-flex;
  align-items: center;
  padding: 4px 12px;
  border-radius: 10px;
  font-size: 13px;
  font-weight: 600;
}

.detail-status-tag.processing { background: var(--color-surface-subtle); color: var(--color-text-tertiary); }
.detail-status-tag.mistake { background: var(--color-accent-green-bg); color: var(--color-accent-green); }
.detail-status-tag.failed { background: var(--color-accent-red-bg); color: var(--color-accent-red); }
.detail-status-tag.default { background: var(--color-surface-subtle); color: var(--color-text-secondary); }

.detail-time {
  font-size: 13px;
  color: var(--color-text-muted);
}

@media (min-width: 1024px) {
  .detail-time {
    font-size: 14px;
  }
}

.detail-comments {
  font-size: 14px;
  color: var(--color-text-secondary);
  line-height: 1.6;
  margin-bottom: 16px;
}

@media (min-width: 1024px) {
  .detail-comments {
    font-size: 15px;
    line-height: 1.7;
    margin-bottom: 24px;
  }
}

.detail-tags {
  display: flex;
  gap: 8px;
  flex-wrap: wrap;
}

.detail-tags .tag {
  padding: 4px 12px;
  background: var(--color-surface-subtle);
  border-radius: var(--radius-sm);
  font-size: 12px;
  color: var(--color-text-tertiary);
}

@media (min-width: 1024px) {
  .detail-tags {
    gap: 10px;
  }

  .detail-tags .tag {
    padding: 5px 14px;
    font-size: 13px;
    border-radius: 10px;
  }
}

.detail-actions {
  margin-top: 20px;
  padding-top: 16px;
  border-top: 1px solid var(--color-surface-subtle);
  display: flex;
  flex-wrap: wrap;
  gap: 10px;
}

.detail-delete-btn {
  display: flex;
  align-items: center;
  gap: 6px;
  padding: 10px 16px;
  background: var(--color-accent-red-bg);
  color: var(--color-accent-red);
  border: 1px solid var(--color-accent-red-border);
  border-radius: 10px;
  font-size: 13px;
  font-weight: 500;
  cursor: pointer;
  transition: all 0.2s var(--ease-out-quart);
}

.detail-delete-btn:hover {
  background: color-mix(in srgb, var(--color-accent-red-bg) 80%, var(--color-surface-elevated));
}

.detail-append-btn {
  display: flex;
  align-items: center;
  gap: 6px;
  padding: 10px 16px;
  background: var(--color-surface-subtle);
  color: var(--color-brand);
  border: 1px solid var(--color-border);
  border-radius: 10px;
  font-size: 13px;
  font-weight: 500;
  cursor: pointer;
  transition: all 0.2s var(--ease-out-quart);
}

.detail-append-btn:hover {
  background: var(--color-border);
}

.detail-resubmit-btn {
  display: flex;
  align-items: center;
  gap: 6px;
  padding: 10px 16px;
  background: var(--color-brand);
  color: var(--color-surface-elevated);
  border: 1px solid var(--color-brand);
  border-radius: 10px;
  font-size: 13px;
  font-weight: 500;
  cursor: pointer;
  transition: all 0.2s var(--ease-out-quart);
}

.detail-resubmit-btn:hover:not(:disabled) {
  background: color-mix(in srgb, var(--color-brand) 85%, var(--color-text-primary));
  transform: translateY(-1px);
  box-shadow: 0 4px 12px color-mix(in srgb, var(--color-brand) 25%, transparent);
}

.detail-resubmit-btn:disabled {
  opacity: 0.6;
  cursor: not-allowed;
}

.detail-task-section {
  display: flex;
  flex-direction: column;
  gap: 20px;
  padding: 8px 4px;
}

.task-detail-header {
  display: flex;
  gap: 16px;
  align-items: flex-start;
}

.task-icon-large {
  width: 56px;
  height: 56px;
  border-radius: 14px;
  display: flex;
  align-items: center;
  justify-content: center;
  background: linear-gradient(135deg, var(--color-accent-blue-bg) 0%, color-mix(in srgb, var(--color-accent-blue-bg), var(--color-accent-blue-border)) 100%);
  border: 1px solid var(--color-accent-blue-border);
  flex-shrink: 0;
  font-size: 28px;
}

.task-meta {
  flex: 1;
  min-width: 0;
}

.pdf-preview-section {
  border-radius: 14px;
  overflow: hidden;
  border: 1px solid var(--color-border);
  background: var(--color-surface-subtle);
}

.pdf-iframe {
  width: 100%;
  height: 500px;
  border: none;
  display: block;
}

@media (min-width: 1024px) {
  .pdf-iframe {
    height: 600px;
  }
}

.task-actions {
  display: flex;
  gap: 10px;
  flex-wrap: wrap;
}

.task-action-btn {
  display: inline-flex;
  align-items: center;
  gap: 6px;
  padding: 10px 18px;
  border-radius: var(--radius-md);
  font-size: 14px;
  font-weight: 500;
  cursor: pointer;
  transition: all 0.2s var(--ease-out-quart);
  border: none;
}

.task-action-btn.print {
  background: var(--color-brand);
  color: var(--color-surface-elevated);
}

.task-action-btn.print:hover {
  background: var(--color-text-secondary);
  transform: translateY(-1px);
  box-shadow: 0 4px 12px color-mix(in srgb, var(--color-brand) 20%, transparent);
}

.task-action-btn.open {
  background: var(--color-surface-subtle);
  color: var(--color-text-secondary);
  border: 1px solid var(--color-border);
}

.task-action-btn.open:hover {
  background: var(--color-border);
}

.task-action-btn.complete {
  background: var(--color-accent-green-bg);
  color: var(--color-accent-green);
  border: 1px solid var(--color-accent-green-border);
}

.task-action-btn.complete:hover {
  background: color-mix(in srgb, var(--color-accent-green-bg) 80%, var(--color-surface-elevated));
  border-color: var(--color-accent-green-border);
}

@media (max-width: 480px) {
  .task-action-btn {
    padding: 8px 14px;
    font-size: 13px;
  }

  .pdf-iframe {
    height: 350px;
  }
}
</style>
