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
      <div class="detail-header-actions" v-if="showActions">
        <div class="detail-badge">
          <svg width="12" height="12" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2.5" stroke-linecap="round" stroke-linejoin="round">
            <path d="M20 21v-2a4 4 0 0 0-4-4H8a4 4 0 0 0-4 4v2"/>
            <circle cx="12" cy="7" r="4"/>
          </svg>
          <span>教师视图</span>
        </div>
        <button class="edit-btn" @click="openEdit">
          <svg width="16" height="16" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round">
            <path d="M17 3a2.85 2.85 0 1 1 4 4L7.5 20.5 2 22l1.5-5.5Z"></path>
            <path d="m15 5 4 4"></path>
          </svg>
          编辑
        </button>
      </div>

      <div class="detail-main">
        <div class="detail-image-section" v-if="imageUrls.length > 0">
          <div class="detail-image-wrapper">
            <img :src="imageUrls[currentImageIndex]" alt="错题图片" loading="lazy" @click="openImagePreview" />
            <button class="image-zoom-btn" @click.stop="openImagePreview">
              <svg width="16" height="16" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round">
                <circle cx="11" cy="11" r="8"></circle>
                <line x1="21" y1="21" x2="16.65" y2="16.65"></line>
                <line x1="11" y1="8" x2="11" y2="14"></line>
                <line x1="8" y1="11" x2="14" y2="11"></line>
              </svg>
            </button>
            <div v-if="imageUrls.length > 1" class="image-nav-overlay" @click.stop>
              <button class="nav-btn prev" @click="prevImage">
                <svg width="20" height="20" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2">
                  <polyline points="15 18 9 12 15 6"></polyline>
                </svg>
              </button>
              <span class="image-counter">{{ currentImageIndex + 1 }} / {{ imageUrls.length }}</span>
              <button class="nav-btn next" @click="nextImage">
                <svg width="20" height="20" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2">
                  <polyline points="9 18 15 12 9 6"></polyline>
                </svg>
              </button>
            </div>
          </div>

          <div v-if="thumbnailUrls.length > 1" class="thumbnail-strip">
            <div
              v-for="(thumb, idx) in thumbnailUrls"
              :key="idx"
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
              <span class="detail-status-tag" :class="statusClass">
                {{ statusLabel }}
              </span>
            </div>
            <span class="detail-time">{{ formatTime(displayRecord.createdAt) }}</span>
          </div>

          <div class="detail-meta-list">
            <div v-if="displayRecord.subjectName" class="detail-meta-item">
              <span class="detail-meta-label">科目</span>
              <span class="detail-meta-value">{{ displayRecord.subjectName }}</span>
            </div>
            <div v-if="displayRecord.gradeName" class="detail-meta-item">
              <span class="detail-meta-label">年级</span>
              <span class="detail-meta-value">{{ displayRecord.gradeName }}</span>
            </div>
            <div v-if="displayRecord.errorTypeName" class="detail-meta-item">
              <span class="detail-meta-label">错误类型</span>
              <span class="detail-meta-value">{{ displayRecord.errorTypeName }}</span>
            </div>
          </div>

          <p v-if="displayRecord.description" class="detail-comments">{{ displayRecord.description }}</p>
        </div>
      </div>
    </div>
  </BaseDrawer>

  <BaseDrawer :visible="showEdit" max-width="520px" drawer-class="edit-drawer" @close="showEdit = false">
    <MistakeEdit
      :record="{
        id: displayRecord?.id || '',
        subject: Number(displayRecord?.subject) || 0,
        grade: Number(displayRecord?.grade) || 0,
        type: Number(displayRecord?.type) || 0,
        description: displayRecord?.description || '',
      }"
      @save="handleSave"
      @close="showEdit = false"
    />
  </BaseDrawer>

  <ImageViewer
    :visible="showViewer"
    :images="imageUrls"
    :initial-index="currentImageIndex"
    @close="showViewer = false"
  />
</template>

<script setup lang="ts">
import { ref, computed, watch } from 'vue'
import type { RecordItem } from '@/types'
import { formatTime } from '@/utils/record'
import BaseDrawer from './BaseDrawer.vue'
import CloseButton from './CloseButton.vue'
import MistakeEdit from './MistakeEdit.vue'
import ImageViewer from './ImageViewer.vue'
import { useAuth } from '@/composables/useAuth'

const { selectedStudent, apiFetch } = useAuth()

const props = defineProps<{
  visible: boolean
  record: RecordItem | null
  detailData: RecordItem | null
  loading: boolean
}>()

const emit = defineEmits<{
  close: []
  refresh: []
}>()

const currentImageIndex = ref(0)
const showEdit = ref(false)
const showViewer = ref(false)

const displayRecord = computed<RecordItem>(() => {
  return props.detailData || props.record || ({} as RecordItem)
})

const showActions = computed(() => {
  return selectedStudent.value?.id && displayRecord.value?.id
})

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

const statusClass = computed(() => {
  const r = displayRecord.value
  if (!r) return 'default'
  if (r.status === '1') return 'pending'
  if (r.status === '2') return 'completed'
  return 'default'
})

const statusLabel = computed(() => {
  const r = displayRecord.value
  if (!r) return ''
  const map: Record<string, string> = {
    '1': '待处理',
    '2': '已处理',
  }
  return map[r.status] || r.status
})

watch(() => props.visible, (newVal) => {
  if (newVal) {
    currentImageIndex.value = 0
  }
})

const handleClose = () => {
  emit('close')
}

const openEdit = () => {
  showEdit.value = true
}

const handleSave = () => {
  emit('refresh')
  emit('close')
}

const prevImage = () => {
  if (!imageUrls.value.length) return
  currentImageIndex.value = (currentImageIndex.value - 1 + imageUrls.value.length) % imageUrls.value.length
}

const nextImage = () => {
  if (!imageUrls.value.length) return
  currentImageIndex.value = (currentImageIndex.value + 1) % imageUrls.value.length
}

const openImagePreview = () => {
  if (!imageUrls.value.length) return
  showViewer.value = true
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

.detail-header-actions {
  display: flex;
  align-items: center;
  justify-content: space-between;
  margin-bottom: 12px;
}

.detail-badge {
  display: inline-flex;
  align-items: center;
  gap: 5px;
  padding: 3px 10px;
  background: var(--color-brand);
  color: #ffffff;
  border-radius: var(--radius-full);
  font-size: 11px;
  font-weight: 600;
  letter-spacing: 0.05em;
}

.edit-btn {
  display: flex;
  align-items: center;
  gap: 6px;
  padding: 8px 14px;
  background: var(--color-surface-subtle);
  border: none;
  border-radius: var(--radius-md);
  font-size: 13px;
  font-weight: 500;
  color: var(--color-text-secondary);
  cursor: pointer;
  transition: all 0.25s var(--ease-out-expo);
}

.edit-btn:active {
  transform: scale(0.96);
}

@media (hover: hover) and (pointer: fine) {
  .edit-btn:hover {
    background: var(--color-border);
    color: var(--color-text-primary);
  }
}

.detail-main {
  display: flex;
  flex-direction: column;
}

.detail-image-section {
  display: flex;
  flex-direction: column;
  background: linear-gradient(180deg, var(--color-surface) 0%, var(--color-surface-subtle) 100%);
  border-radius: var(--radius-lg);
  padding: 16px;
  margin-bottom: 16px;
}

.detail-image-wrapper {
  width: 100%;
  border-radius: var(--radius-lg);
  overflow: hidden;
  background: var(--color-surface-subtle);
  margin-bottom: 16px;
  position: relative;
}

.detail-image-wrapper img {
  width: 100%;
  height: auto;
  display: block;
  cursor: zoom-in;
  transition: transform 0.4s var(--ease-out-expo);
}

.image-zoom-btn {
  position: absolute;
  top: 12px;
  right: 12px;
  width: 36px;
  height: 36px;
  border-radius: 50%;
  background: rgba(41, 37, 36, 0.7);
  backdrop-filter: blur(8px);
  -webkit-backdrop-filter: blur(8px);
  border: 1.5px solid rgba(255, 255, 255, 0.25);
  color: #ffffff;
  cursor: pointer;
  display: flex;
  align-items: center;
  justify-content: center;
  transition: all 0.25s var(--ease-out-expo);
  z-index: 5;
}

@media (hover: hover) and (pointer: fine) {
  .image-zoom-btn {
    opacity: 0;
  }

  .detail-image-wrapper:hover .image-zoom-btn {
    opacity: 1;
  }
}

.image-zoom-btn:active {
  transform: scale(0.92);
}

@media (hover: hover) and (pointer: fine) {
  .image-zoom-btn:hover {
    background: rgba(41, 37, 36, 0.85);
    transform: scale(1.08);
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
  background: rgba(41, 37, 36, 0.65);
  backdrop-filter: blur(10px);
  -webkit-backdrop-filter: blur(10px);
  border-radius: var(--radius-full);
}

.nav-btn {
  width: 36px;
  height: 36px;
  border: none;
  background: rgba(255, 255, 255, 0.15);
  border-radius: 50%;
  cursor: pointer;
  display: flex;
  align-items: center;
  justify-content: center;
  color: #ffffff;
  transition: all 0.25s var(--ease-out-expo);
}

.nav-btn:active {
  transform: scale(0.9);
  background: rgba(255, 255, 255, 0.3);
}

@media (hover: hover) and (pointer: fine) {
  .nav-btn:hover {
    background: rgba(255, 255, 255, 0.3);
  }
}

.image-counter {
  font-size: 13px;
  color: #ffffff;
  font-weight: 500;
  min-width: 40px;
  text-align: center;
  letter-spacing: 0.05em;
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

.thumbnail-item {
  position: relative;
  width: 64px;
  height: 64px;
  border-radius: var(--radius-md);
  flex-shrink: 0;
  cursor: pointer;
  border: 2px solid transparent;
  transition: all 0.3s var(--ease-out-expo);
  opacity: 0.55;
}

.thumbnail-item:active {
  transform: scale(0.94);
}

@media (hover: hover) and (pointer: fine) {
  .thumbnail-item:hover {
    opacity: 0.85;
  }
}

.thumbnail-item.active {
  border-color: var(--color-brand);
  opacity: 1;
  box-shadow: 0 0 0 3px rgba(61, 56, 51, 0.08);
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

.detail-header {
  display: flex;
  align-items: center;
  justify-content: space-between;
  margin-bottom: 16px;
  flex-wrap: wrap;
  gap: 8px;
}

.detail-meta-list {
  display: grid;
  grid-template-columns: repeat(2, 1fr);
  gap: 10px;
  margin-bottom: 16px;
}

.detail-meta-item {
  display: flex;
  flex-direction: column;
  gap: 6px;
  padding: 12px 14px;
  background: var(--color-surface-subtle);
  border-radius: var(--radius-md);
  border: 1px solid var(--color-border-subtle);
}

.detail-meta-label {
  font-size: 11px;
  color: var(--color-text-muted);
  font-weight: 500;
  text-transform: uppercase;
  letter-spacing: 0.04em;
}

.detail-meta-value {
  font-size: 14px;
  color: var(--color-text-primary);
  font-weight: 600;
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
  border-radius: var(--radius-sm);
  font-size: 13px;
  font-weight: 600;
}

.detail-status-tag.pending {
  background: var(--color-accent-orange-bg);
  color: var(--color-accent-orange);
}

.detail-status-tag.completed {
  background: var(--color-accent-green-bg);
  color: var(--color-accent-green);
}

.detail-status-tag.default {
  background: var(--color-surface-subtle);
  color: var(--color-text-secondary);
}

.detail-time {
  font-size: 13px;
  color: var(--color-text-muted);
  font-weight: 500;
}

.detail-comments {
  font-size: 14px;
  color: var(--color-text-secondary);
  line-height: 1.7;
  margin-bottom: 16px;
}
</style>
