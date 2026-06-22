<template>
  <BaseDrawer :visible="visible" max-width="520px" drawer-class="detail-drawer" @close="handleClose">
    <template #header>
      <CloseButton variant="floating" @click="handleClose" />
    </template>

    <div v-if="loading" class="detail-loading">
      <div class="global-spinner"></div>
      <span>加载中...</span>
    </div>

    <div v-else-if="record" class="detail-content">
      <div class="detail-main">
        <div class="detail-image-section" v-if="imageUrls.length > 0">
          <div class="detail-image-wrapper">
            <img :src="imageUrls[currentImageIndex]" alt="记录图片" loading="lazy" @click="openImagePreview" />
            <div class="image-zoom-btn" @click.stop="openImagePreview">
              <svg width="16" height="16" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round">
                <circle cx="11" cy="11" r="8"/>
                <line x1="21" y1="21" x2="16.65" y2="16.65"/>
                <line x1="11" y1="8" x2="11" y2="14"/>
                <line x1="8" y1="11" x2="14" y2="11"/>
              </svg>
            </div>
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
              <img :src="thumb" alt="缩略图" loading="lazy" />
            </div>
          </div>
        </div>

        <div class="detail-info">
          <div class="detail-header">
            <div class="detail-tags-row">
              <span v-if="displayRecord.subjectName || displayRecord.subject" class="subject-pill" :class="getSubjectClass(String(displayRecord.subjectName || displayRecord.subject))">{{ displayRecord.subjectName || displayRecord.subject }}</span>
              <span v-if="displayRecord.gradeName || displayRecord.grade" class="subject-pill default">{{ displayRecord.gradeName || displayRecord.grade }}</span>
            </div>
            <span class="detail-time">{{ formatTime(displayRecord.createdAt) }}</span>
          </div>

          <div class="detail-meta-list">
            <div v-if="displayRecord.subjectName || displayRecord.subject" class="detail-meta-item">
              <span class="detail-meta-label">学科</span>
              <span class="detail-meta-value">{{ displayRecord.subjectName || displayRecord.subject }}</span>
            </div>
            <div v-if="displayRecord.gradeName || displayRecord.grade" class="detail-meta-item">
              <span class="detail-meta-label">年级</span>
              <span class="detail-meta-value">{{ displayRecord.gradeName || displayRecord.grade }}</span>
            </div>
            <div v-if="displayRecord.errorTypeName" class="detail-meta-item">
              <span class="detail-meta-label">错误类型</span>
              <span class="detail-meta-value">{{ displayRecord.errorTypeName }}</span>
            </div>
            <div v-if="displayRecord.description" class="detail-meta-item">
              <span class="detail-meta-label">根因分析</span>
              <span class="detail-meta-value">{{ displayRecord.description }}</span>
            </div>
          </div>
        </div>
      </div>
    </div>
  </BaseDrawer>
</template>

<script setup lang="ts">
import { ref, computed, watch } from 'vue'
import type { RecordItem } from '@/types'
import { formatTime, getSubjectClass } from '@/utils/record'
import BaseDrawer from './BaseDrawer.vue'
import CloseButton from './CloseButton.vue'

const props = defineProps<{
  visible: boolean
  record: RecordItem | null
  detailData: RecordItem | null
  loading: boolean
}>()

const emit = defineEmits<{
  close: []
  'open-preview': [urls: string[], index: number]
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

watch(() => props.visible, (newVal) => {
  if (newVal) {
    currentImageIndex.value = 0
  }
})

const handleClose = () => {
  emit('close')
}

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
</script>

<style scoped>
:deep(.drawer-container.detail-drawer) {
  max-height: 85vh;
}

:deep(.drawer-container.detail-drawer .drawer-header) {
  padding: 12px 12px 0;
}

:deep(.drawer-container.detail-drawer .drawer-handle) {
  margin-bottom: 0;
  border-radius: 100px;
}

:deep(.drawer-container.detail-drawer .drawer-body) {
  padding: 12px 20px max(20px, env(safe-area-inset-bottom));
}

@media (min-width: 768px) {
  :deep(.drawer-container.detail-drawer) {
    border-radius: var(--radius-xl);
    max-height: 90vh;
  }
  :deep(.drawer-container.detail-drawer .drawer-handle) {
    display: none;
  }
}

@media (min-width: 1024px) {
  :deep(.drawer-overlay) {
    padding: 24px;
  }
  :deep(.drawer-container.detail-drawer) {
    max-width: 1100px;
  }
  :deep(.drawer-container.detail-drawer .drawer-header) {
    padding: 12px 12px 0;
  }
  :deep(.drawer-container.detail-drawer .drawer-body) {
    padding: 0 20px 20px;
  }
}

.detail-loading {
  display: flex;
  flex-direction: column;
  align-items: center;
  justify-content: center;
  padding: 48px 20px;
  gap: 12px;
  color: var(--color-text-muted);
  font-size: 13px;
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

.image-zoom-btn {
  position: absolute;
  top: 12px;
  right: 12px;
  width: 32px;
  height: 32px;
  border-radius: 50%;
  background: color-mix(in srgb, var(--color-brand) 75%, transparent);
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

.detail-image-wrapper:hover .image-zoom-btn {
  opacity: 1;
}

@media (hover: none) {
  .image-zoom-btn {
    opacity: 1;
  }
}

.image-zoom-btn:hover {
  background: color-mix(in srgb, var(--color-brand-light) 90%, transparent);
  transform: scale(1.1);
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

.detail-tags-row {
  display: flex;
  gap: 8px;
  align-items: center;
}

.detail-time {
  font-size: 13px;
  color: var(--color-text-muted);
}

@media (min-width: 1024px) {
  .detail-time {
    font-size: 14px;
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

.subject-pill {
  padding: 4px 12px;
  border-radius: 10px;
  font-size: 13px;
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
</style>
