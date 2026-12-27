<template>
  <BaseDrawer :visible="visible" max-width="520px" drawer-class="detail-drawer legacy-upload" @close="handleClose">
    <template #header>
      <div class="upload-heading"><h2 class="dialog-title">上传记录详情</h2><small v-if="record"><time :datetime="displayRecord.createdAt" :title="exactLabel(displayRecord.createdAt)">{{ momentLabel(displayRecord.createdAt) }}</time><template v-if="imageUrls.length"> · {{ imageUrls.length }} 张原图</template></small></div>
      <CloseButton class="upload-close" aria-label="关闭上传详情" variant="quiet" @click="handleClose" />
    </template>

    <SkeletonCard v-if="loading" variant="detail" media :count="1" />

    <div v-else-if="record" class="detail-content">
      <div class="detail-main">
        <div class="detail-image-section" v-if="imageUrls.length > 0">
          <div class="detail-image-wrapper">
            <img v-image-state :src="imageUrls[currentImageIndex]" alt="记录图片" loading="lazy" @click="openImagePreview" />
            <div v-if="showDelete && canDelete" class="image-delete-btn" @click.stop="$emit('delete-image', currentImageIndex)">
              <svg width="14" height="14" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round">
                <polyline points="3 6 5 6 21 6"/>
                <path d="M19 6v14a2 2 0 0 1-2 2H7a2 2 0 0 1-2-2V6m3 0V4a2 2 0 0 1 2-2h4a2 2 0 0 1 2 2v2"/>
              </svg>
            </div>
            <button type="button" class="record-photo-zoom" :aria-label="`放大第 ${currentImageIndex + 1} 张图片`" title="查看大图" @click.stop="openImagePreview">
              <PhotoZoomIcon badge />
            </button>
            <div v-if="imageUrls.length > 1" class="image-nav-overlay" @click.stop>
              <button class="nav-btn prev" @click="prevImage">
                <svg width="20" height="20" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2">
                  <polyline points="15 18 9 12 15 6"/>
                </svg>
              </button>
              <span class="image-counter">{{ currentImageIndex + 1 }} / {{ imageUrls.length }}</span>
              <button class="nav-btn next" @click="nextImage">
                <svg width="20" height="20" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2">
                  <polyline points="9 18 15 12 9 6"/>
                </svg>
              </button>
            </div>
          </div>

          <div v-if="thumbnailUrls.length > 1" ref="thumbnailStrip" class="thumbnail-strip">
            <div
              v-for="(thumb, idx) in thumbnailUrls"
              :key="idx"
              ref="thumbnailItems"
              class="thumbnail-item"
              :class="{ active: idx === currentImageIndex }"
              @click="currentImageIndex = idx"
            >
              <img v-image-state :src="thumb" alt="缩略图" loading="lazy" />
              <button
                v-if="showDelete && canDelete"
                class="thumbnail-delete-btn"
                @click.stop="$emit('delete-image', idx)"
              >
                <svg width="10" height="10" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="3" stroke-linecap="round" stroke-linejoin="round">
                  <line x1="18" y1="6" x2="6" y2="18"/>
                  <line x1="6" y1="6" x2="18" y2="18"/>
                </svg>
              </button>
            </div>
          </div>
        </div>

        <div class="detail-info">
          <div class="detail-header">
            <div class="detail-tags-row">
              <span v-if="statusLabel" class="detail-status-tag" :class="statusClass">
                {{ statusLabel }}
              </span>
            </div>

          </div>

          <div class="detail-meta-list">
            <div v-if="displayRecord.knowledgePoint" class="detail-meta-item">
              <span class="detail-meta-label">知识点</span>
              <span class="detail-meta-value">{{ displayRecord.knowledgePoint }}</span>
            </div>
            <div v-if="displayRecord.description" class="detail-meta-item">
              <span class="detail-meta-label">错题原因</span>
              <span class="detail-meta-value">{{ displayRecord.description }}</span>
            </div>
          </div>

          <p v-if="displayRecord.status === 'returned' && displayRecord.returnReason" class="detail-comments">{{ displayRecord.returnReason }}</p>
          <p v-else-if="displayRecord.comments" class="detail-comments">{{ displayRecord.comments }}</p>

          <div class="detail-tags">
            <span v-if="displayRecord.subject" class="tag">{{ displayRecord.subject }}</span>
            <span v-if="displayRecord.grade || displayRecord.gradeName" class="tag">{{ displayRecord.grade || displayRecord.gradeName }}</span>
          </div>

          <template v-if="showDelete && displayRecord.status === 'failed'">
            <p class="detail-comments">这次上传未能生成识别结果。<template v-if="canUpload">请按页序重新上传整组照片。</template></p>
            <button v-if="canUpload" type="button" class="detail-resubmit-btn" @click="emit('reupload', displayRecord)">重新上传照片</button>
          </template>
          <div v-if="showDelete && canDelete" class="detail-actions">
            <button class="detail-delete-btn" @click="$emit('delete-record', record)">
              <svg width="14" height="14" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round">
                <polyline points="3 6 5 6 21 6"/>
                <path d="M19 6v14a2 2 0 0 1-2 2H7a2 2 0 0 1-2-2V6m3 0V4a2 2 0 0 1 2-2h4a2 2 0 0 1 2 2v2"/>
              </svg>
              删除此记录
            </button>
            <button
              class="detail-resubmit-btn"
              @click="emit('reupload', displayRecord)"
            >整组重新提交</button>
          </div>
        </div>
      </div>
    </div>
  </BaseDrawer>
</template>

<script setup lang="ts">
import { vImageState } from '@shared/utils/imageState'
import PhotoZoomIcon from '../common/PhotoZoomIcon.vue'
import { ref, computed, toRef, watch } from 'vue'
import type { RecordItem } from '@/types'
import { exactLabel, momentLabel } from '@shared/utils/dateTime'
import BaseDrawer from '@shared/components/data/BaseDrawer.vue'
import CloseButton from '@shared/components/common/CloseButton.vue'
import { useBackClose } from '@shared/composables/useBackClose'
import SkeletonCard from '@shared/components/common/SkeletonCard.vue'

const props = defineProps<{
  visible: boolean
  record: RecordItem | null
  detailData: RecordItem | null
  /** Picture shown in the viewer over this record; the photo here follows it. */
  previewIndex?: number
  loading: boolean
  showDelete: boolean
  canUpload?: boolean
}>()

const emit = defineEmits<{
  close: []
  'delete-image': [index: number]
  'delete-record': [record: RecordItem]
  'open-preview': [urls: string[], index: number]
  reupload: [record: RecordItem]
}>()

const currentImageIndex = ref(0)
const thumbnailStrip = ref<HTMLElement | null>(null)
const thumbnailItems = ref<HTMLElement[]>([])

const displayRecord = computed<RecordItem>(() => {
  return props.detailData || props.record || {} as RecordItem
})

const imageUrls = computed(() => {
  if (props.detailData?.imageUrls) return props.detailData.imageUrls
  if (props.record?.imageUrl) return [props.record.imageUrl]
  return []
})

watch(imageUrls, (newUrls) => {
  if (newUrls.length === 0) {
    currentImageIndex.value = 0
  } else if (currentImageIndex.value >= newUrls.length) {
    currentImageIndex.value = newUrls.length - 1
  }
})

const thumbnailUrls = computed(() => {
  if (props.detailData?.thumbnailUrls) return props.detailData.thumbnailUrls
  if (props.detailData?.imageUrls) return props.detailData.imageUrls
  if (props.record?.thumbnailUrl) return [props.record.thumbnailUrl]
  if (props.record?.imageUrl) return [props.record.imageUrl]
  return []
})

const statusClass = computed(() => {
  const r = displayRecord.value
  if (!r) return 'default'
  if (r.status === 'pending' || r.status === 'processing') return 'processing'
  if (r.status === 'failed') return 'failed'
  if (r.status === 'returned') return 'returned'
  return 'default'
})

const statusLabel = computed(() => {
  const r = displayRecord.value
  if (!r) return ''
  const map: Record<string, string> = {
    pending: '待系统处理',
    processing: '系统处理中',
    completed: '已完成',
    failed: '处理失败',
    returned: '已退回',
  }
  return map[r.status] || r.status || ''
})

watch(() => props.previewIndex, index => {
  if (index === undefined || !props.visible || index >= imageUrls.value.length) return
  currentImageIndex.value = index
  scrollThumbnailIntoView(index)
})
watch(() => props.visible, (newVal) => {
  if (newVal) {
    currentImageIndex.value = 0
  }
})

const handleClose = () => {
  emit('close')
}
useBackClose(toRef(props, 'visible'), handleClose)

const scrollThumbnailIntoView = (index: number) => {
  if (!thumbnailStrip.value || !thumbnailItems.value[index]) return
  const strip = thumbnailStrip.value
  const item = thumbnailItems.value[index]
  const stripRect = strip.getBoundingClientRect()
  const itemRect = item.getBoundingClientRect()
  const itemLeft = itemRect.left - stripRect.left + strip.scrollLeft
  const itemRight = itemLeft + itemRect.width
  if (itemLeft < strip.scrollLeft) {
    strip.scrollTo({ left: itemLeft - 8, behavior: 'smooth' })
  } else if (itemRight > strip.scrollLeft + stripRect.width) {
    strip.scrollTo({ left: itemRight - stripRect.width + 8, behavior: 'smooth' })
  }
}

const prevImage = () => {
  if (!imageUrls.value.length) return
  currentImageIndex.value = (currentImageIndex.value - 1 + imageUrls.value.length) % imageUrls.value.length
  scrollThumbnailIntoView(currentImageIndex.value)
}

const nextImage = () => {
  if (!imageUrls.value.length) return
  currentImageIndex.value = (currentImageIndex.value + 1) % imageUrls.value.length
  scrollThumbnailIntoView(currentImageIndex.value)
}

const openImagePreview = () => {
  const urls = imageUrls.value
  if (!urls.length) return
  emit('open-preview', urls, currentImageIndex.value)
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
.legacy-upload .detail-meta-list:empty { display: none; }
.upload-heading { padding: 2px 48px 8px 6px; }
.upload-heading small { color: var(--ink-muted); }
.legacy-upload .upload-close { position: absolute; right: 6px; top: 3px; }
@media (max-width: 767px) {
  .legacy-upload .detail-info { order: -1; padding-block: 8px 16px; }
  .legacy-upload .detail-image-wrapper img { max-height: 38dvh; object-fit: contain; }
  /* Loading keeps the same order on phones: details first, then the padded photo frame. */
  .skeleton-detail--media :deep(.bone-media) { order: 1; aspect-ratio: auto; height: calc(38dvh + 32px); max-height: none; }
}
.detail-main {
  display: flex;
  flex-direction: column;
}

@media (min-width: 1024px) {
  .detail-main {
    flex-direction: row;
    height: 90vh;
    max-height: 800px;
  }
}

.detail-image-section {
  display: flex;
  flex-direction: column;
  background: linear-gradient(180deg, var(--color-surface) 0%, var(--color-surface-subtle) 100%);
  border-radius: var(--radius-lg);
  padding: 16px;
  margin-bottom: 16px;
}

@media (min-width: 1024px) {
  .detail-image-section {
    flex: 1.4;
    background: var(--color-surface);
    justify-content: center;
    padding: 32px;
    min-height: 0;
    margin-bottom: 0;
    border-radius: 0;
  }
}

.detail-image-wrapper {
  width: 100%;
  border-radius: var(--radius-lg);
  overflow: hidden;
  background: var(--color-surface-subtle);
  margin-bottom: 16px;
  position: relative;
}

@media (min-width: 1024px) {
  .detail-image-wrapper {
    border-radius: var(--radius-xl);
    margin-bottom: 20px;
    max-height: calc(90vh - 140px);
    display: flex;
    align-items: center;
    justify-content: center;
  }
}

.detail-image-wrapper img {
  width: 100%;
  height: auto;
  display: block;
  cursor: zoom-in;
  transition: transform 0.3s var(--ease-out-quart);
}

@media (min-width: 1024px) {
  .detail-image-wrapper img {
    max-height: calc(90vh - 140px);
    width: auto;
    max-width: 100%;
    object-fit: contain;
  }
}

.detail-image-wrapper:hover img {
  transform: scale(1.02);
}

@media (min-width: 1024px) {
  .detail-image-wrapper:hover img {
    transform: scale(1.01);
  }
}

.image-delete-btn {
  position: absolute;
  top: 12px;
  left: 12px;
  width: 32px;
  height: 32px;
  border-radius: 50%;
  background: color-mix(in srgb, var(--color-accent-red) 85%, transparent);
  backdrop-filter: blur(6px);
  border: 1.5px solid color-mix(in srgb, var(--color-surface-elevated) 30%, transparent);
  color: var(--color-surface-elevated);
  cursor: pointer;
  display: flex;
  align-items: center;
  justify-content: center;
  opacity: 0;
  transition: all 0.2s var(--ease-out-quart);
  z-index: 5;
}

.detail-image-wrapper:hover .image-delete-btn {
  opacity: 1;
}

@media (hover: none) {
  .image-delete-btn {
    opacity: 1;
  }
}

.image-delete-btn:hover {
  background: color-mix(in srgb, var(--color-accent-red) 95%, transparent);
  transform: scale(1.1);
}

.image-nav-overlay {
  position: absolute;
  bottom: 12px;
  left: 50%;
  transform: translateX(-50%);
  display: flex;
  align-items: center;
  gap: 12px;
  padding: 6px 14px;
  background: color-mix(in srgb, var(--color-brand) 70%, transparent);
  backdrop-filter: blur(8px);
  border-radius: 100px;
}

.nav-btn {
  width: 32px;
  height: 32px;
  border: none;
  background: color-mix(in srgb, var(--color-surface-elevated) 20%, transparent);
  border-radius: 50%;
  cursor: pointer;
  display: flex;
  align-items: center;
  justify-content: center;
  color: var(--color-surface-elevated);
  transition: all 0.2s var(--ease-out-quart);
}

.nav-btn:hover {
  background: color-mix(in srgb, var(--color-surface-elevated) 35%, transparent);
}

.image-counter {
  font-size: 13px;
  color: var(--color-surface-elevated);
  font-weight: 500;
  min-width: 40px;
  text-align: center;
}


@media (max-width: 767px) {
  .image-delete-btn {
    top: 12px;
    left: 12px;
    right: auto;
  }

}

.thumbnail-strip {
  display: flex;
  gap: 8px;
  padding: 12px 4px;
  overflow-x: auto;
  -webkit-overflow-scrolling: touch;
  scrollbar-width: none;
}

.thumbnail-strip::-webkit-scrollbar {
  display: none;
}

@media (min-width: 1024px) {
  .thumbnail-strip {
    justify-content: center;
    padding: 8px 0 0;
  }
}

.thumbnail-item {
  position: relative;
  width: 64px;
  height: 64px;
  border-radius: var(--radius-md);
  flex-shrink: 0;
  cursor: pointer;
  border: 2px solid transparent;
  transition: all 0.2s var(--ease-out-quart);
  opacity: 0.6;
}

.thumbnail-item:hover {
  opacity: 0.85;
}

.thumbnail-item.active {
  border-color: var(--color-brand);
  opacity: 1;
  box-shadow: 0 0 0 3px color-mix(in srgb, var(--color-brand) 10%, transparent);
}

.thumbnail-item img {
  width: 100%;
  height: 100%;
  object-fit: cover;
  border-radius: inherit;
}

/* The main image sizes itself, so hold a frame for it until it has pixels. */
.detail-image-wrapper:not([data-image-state="loaded"]) {
  min-height: 240px;
}

.detail-image-wrapper:not([data-image-state="loaded"]) > img {
  position: absolute;
  inset: 0;
  width: 100%;
  height: 100%;
}

.thumbnail-item:not([data-image-state="loaded"]) {
  background: var(--color-surface-subtle);
}

/* A 64px thumbnail only has room for the icon. */
.thumbnail-item[data-image-state="failed"]::before {
  top: calc(50% - 11px);
}

.thumbnail-item[data-image-state="failed"]::after {
  display: none;
}

.thumbnail-delete-btn {
  position: absolute;
  top: -5px;
  right: -5px;
  width: 18px;
  height: 18px;
  border-radius: 50%;
  background: var(--color-accent-red);
  border: 1.5px solid var(--color-surface-elevated);
  color: var(--color-surface-elevated);
  cursor: pointer;
  display: flex;
  align-items: center;
  justify-content: center;
  opacity: 0;
  transition: all 0.2s var(--ease-out-quart);
  z-index: 2;
  box-shadow: 0 1px 4px color-mix(in srgb, var(--color-text-primary) 20%, transparent);
}

.thumbnail-item:hover .thumbnail-delete-btn {
  opacity: 1;
}

@media (hover: none) {
  .thumbnail-delete-btn {
    opacity: 1;
  }
}

.thumbnail-delete-btn:hover {
  background: var(--color-accent-red);
  transform: scale(1.15);
}

.detail-info {
  padding: 0 4px;
}

@media (min-width: 1024px) {
  .detail-info {
    flex: 1;
    padding: 40px;
    display: flex;
    flex-direction: column;
    justify-content: center;
    overflow-y: auto;
    scrollbar-width: thin;
    scrollbar-color: color-mix(in srgb, var(--color-border) 60%, transparent) transparent;
  }
}

.detail-info::-webkit-scrollbar {
  width: 6px;
}

.detail-info::-webkit-scrollbar-track {
  background: transparent;
}

.detail-info::-webkit-scrollbar-thumb {
  background: color-mix(in srgb, var(--color-border) 60%, transparent);
  border-radius: 3px;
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

.detail-meta-list {
  display: grid;
  grid-template-columns: repeat(2, 1fr);
  gap: 10px;
  margin-bottom: 16px;
}

@media (min-width: 1024px) {
  .detail-meta-list {
    gap: 12px;
    margin-bottom: 24px;
  }
}

.detail-meta-item {
  display: flex;
  flex-direction: column;
  gap: 4px;
  padding: 10px 12px;
  background: var(--color-surface);
  border-radius: 10px;
}

@media (min-width: 1024px) {
  .detail-meta-item {
    padding: 12px 14px;
    border-radius: var(--radius-md);
  }
}

.detail-meta-label {
  font-size: 11px;
  color: var(--color-text-muted);
  font-weight: 500;
}

.detail-meta-value {
  font-size: 13px;
  color: var(--color-brand);
  font-weight: 600;
}

@media (min-width: 1024px) {
  .detail-meta-value {
    font-size: 14px;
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
.detail-status-tag.failed { background: var(--color-accent-red-bg); color: var(--color-accent-red); }
.detail-status-tag.returned { background: var(--color-accent-yellow-bg); color: var(--color-accent-yellow); }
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

.detail-resubmit-btn:hover {
  background: color-mix(in srgb, var(--color-brand) 85%, var(--color-text-primary));
  transform: translateY(-1px);
  box-shadow: 0 4px 12px color-mix(in srgb, var(--color-brand) 25%, transparent);
}
</style>
