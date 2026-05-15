<template>
  <div class="pending-record-list-wrapper">
    <div class="list-stats">
      <div class="list-badge">
        <svg width="12" height="12" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2.5" stroke-linecap="round" stroke-linejoin="round">
          <circle cx="12" cy="12" r="10"/>
          <line x1="12" y1="8" x2="12" y2="12"/>
          <line x1="12" y1="16" x2="12.01" y2="16"/>
        </svg>
        <span>待分配</span>
      </div>
      <span class="stats-total">共 <strong>{{ totalCount }}</strong> 条记录</span>
      <span v-if="selectedStudent" class="stats-student">· {{ selectedStudent.name }}</span>
    </div>

    <div class="record-list-container">
      <Transition name="content-fade" mode="out-in">
        <div v-if="isLoading" key="loading" class="loading-state">
          <div class="global-spinner"></div>
          <span>加载中...</span>
        </div>
        <div v-else-if="recordList.length === 0" key="empty" class="empty-state">
          <div class="empty-icon-wrapper">
            <svg class="empty-icon" viewBox="0 0 24 24" fill="none" stroke-width="1.5">
              <path d="M21 15v4a2 2 0 0 1-2 2H5a2 2 0 0 1-2-2v-4"/>
              <polyline points="17 8 12 3 7 8"/>
              <line x1="12" y1="3" x2="12" y2="15"/>
            </svg>
          </div>
          <p class="empty-title">暂无待分配记录</p>
          <p class="empty-desc">该学生暂无待分配科目的上传记录</p>
        </div>
        <TransitionGroup
          v-else
          key="list"
          name="list"
          tag="div"
          class="list-items-wrapper"
        >
          <div
            v-for="(item, index) in recordList"
            :key="item.id"
            class="pending-record-card"
            :style="{ '--stagger-index': index }"
            @click="handleRecordClick(item)"
          >
            <div class="card-image">
              <img
                :src="item.thumbnailUrls[0] || placeholderImage"
                alt="上传图片"
                loading="lazy"
                @error="handleImageError"
              />
              <div v-if="item.imageCount > 1" class="image-count">
                <svg width="12" height="12" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2">
                  <rect x="3" y="3" width="18" height="18" rx="2"/>
                  <circle cx="8.5" cy="8.5" r="1.5"/>
                  <path d="M21 15l-5-5L5 21"/>
                </svg>
                <span>{{ item.imageCount }}</span>
              </div>
            </div>

            <div class="card-info">
              <div class="info-header">
                <div class="status-tag" :class="item.classification === 0 ? 'awaiting' : 'pending'">{{ item.statusName }}</div>
                <span class="upload-time">{{ formatTime(item.createdAt) }}</span>
              </div>
              <div v-if="item.comments" class="card-comments">{{ item.comments }}</div>
              <div class="card-actions">
                <button class="convert-btn" @click.stop="handleConvert(item)">
                  <svg width="14" height="14" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round">
                    <polyline points="9 11 12 14 22 4"/>
                    <path d="M21 12v7a2 2 0 0 1-2 2H5a2 2 0 0 1-2-2V5a2 2 0 0 1 2-2h11"/>
                  </svg>
                  <span>转为错题</span>
                </button>
              </div>
            </div>
          </div>
        </TransitionGroup>
      </Transition>
    </div>

    <div v-if="totalPages > 1" class="pagination">
      <button
        class="page-btn"
        :disabled="currentPage === 1"
        @click="goToPage(currentPage - 1)"
      >
        <svg width="16" height="16" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2">
          <polyline points="15 18 9 12 15 6"/>
        </svg>
        <span class="page-btn-text">上一页</span>
      </button>

      <div class="page-indicator">
        <span class="page-current">{{ currentPage }}</span>
        <span class="page-separator">/</span>
        <span class="page-total">{{ totalPages }}</span>
      </div>

      <button
        class="page-btn"
        :disabled="currentPage === totalPages"
        @click="goToPage(currentPage + 1)"
      >
        <span class="page-btn-text">下一页</span>
        <svg width="16" height="16" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2">
          <polyline points="9 18 15 12 9 6"/>
        </svg>
      </button>
    </div>

    <BaseDrawer :visible="showDetail" max-width="520px" drawer-class="detail-drawer" @close="showDetail = false">
      <template #header>
        <CloseButton variant="floating" @click="showDetail = false" />
      </template>

      <div v-if="detailRecord" class="detail-content">
        <div class="detail-image-section" v-if="detailRecord.imageUrls.length > 0">
          <div class="detail-image-wrapper">
            <img :src="detailRecord.imageUrls[currentImageIndex]" alt="上传图片" loading="lazy" />
            <div v-if="detailRecord.imageUrls.length > 1" class="image-nav-overlay" @click.stop>
              <button class="nav-btn prev" @click="prevImage">
                <svg width="20" height="20" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2">
                  <polyline points="15 18 9 12 15 6"></polyline>
                </svg>
              </button>
              <span class="image-counter">{{ currentImageIndex + 1 }} / {{ detailRecord.imageUrls.length }}</span>
              <button class="nav-btn next" @click="nextImage">
                <svg width="20" height="20" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2">
                  <polyline points="9 18 15 12 9 6"></polyline>
                </svg>
              </button>
            </div>
          </div>

          <div v-if="detailRecord.thumbnailUrls.length > 1" class="thumbnail-strip">
            <div
              v-for="(thumb, idx) in detailRecord.thumbnailUrls"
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
              <span class="detail-status-tag" :class="detailRecord.classification === 0 ? 'awaiting' : 'pending'">{{ detailRecord.statusName }}</span>
            </div>
            <span class="detail-time">{{ formatTime(detailRecord.createdAt) }}</span>
          </div>

          <div class="detail-meta-list">
            <div class="detail-meta-item">
              <span class="detail-meta-label">图片数量</span>
              <span class="detail-meta-value">{{ detailRecord.imageCount }} 张</span>
            </div>
          </div>

          <p v-if="detailRecord.comments" class="detail-comments">{{ detailRecord.comments }}</p>

          <button class="detail-convert-btn" @click="handleConvert(detailRecord)">
            <svg width="16" height="16" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round">
              <polyline points="9 11 12 14 22 4"/>
              <path d="M21 12v7a2 2 0 0 1-2 2H5a2 2 0 0 1-2-2V5a2 2 0 0 1 2-2h11"/>
            </svg>
            <span>转为错题</span>
          </button>
        </div>
      </div>
    </BaseDrawer>

    <ConvertToMistakeDialog
      :visible="showConvertDialog"
      :record="convertingRecord"
      @close="showConvertDialog = false"
      @converted="handleConverted"
    />
  </div>
</template>

<script setup lang="ts">
import { ref, watch, onMounted } from 'vue'
import { useAuth } from '@/composables/useAuth'
import type { PendingRecordItem } from '@/types'
import { formatTime } from '@/utils/record'
import BaseDrawer from './BaseDrawer.vue'
import CloseButton from './CloseButton.vue'
import ConvertToMistakeDialog from './ConvertToMistakeDialog.vue'

const { selectedStudent, apiFetch, resolveImageUrl } = useAuth()

const recordList = ref<PendingRecordItem[]>([])
const isLoading = ref(false)
const totalCount = ref(0)
const currentPage = ref(1)
const pageSize = ref(20)
const totalPages = ref(0)

const showDetail = ref(false)
const detailRecord = ref<PendingRecordItem | null>(null)
const currentImageIndex = ref(0)

const showConvertDialog = ref(false)
const convertingRecord = ref<PendingRecordItem | null>(null)

const placeholderImage = 'data:image/svg+xml,%3Csvg xmlns=%22http://www.w3.org/2000/svg%22 width=%2288%22 height=%2288%22%3E%3Crect width=%2288%22 height=%2288%22 fill=%22%23f5f5f4%22/%3E%3C/svg%3E'

onMounted(() => {
  loadRecords()
})

watch(selectedStudent, () => {
  currentPage.value = 1
  loadRecords()
})

const goToPage = (page: number) => {
  if (page < 1 || page > totalPages.value) return
  currentPage.value = page
  loadRecords()
}

const MIN_LOADING_TIME = 250

const loadRecords = async () => {
  if (!selectedStudent.value?.id) {
    recordList.value = []
    totalCount.value = 0
    totalPages.value = 0
    return
  }

  const startTime = Date.now()
  isLoading.value = true
  try {
    const params = new URLSearchParams({
      studentId: selectedStudent.value.id,
      page: currentPage.value.toString(),
      pageSize: pageSize.value.toString(),
    })

    const response = await apiFetch(`/api/upload-record/pending?${params}`)
    const result = await response.json()

    if (result.Success || result.success) {
      recordList.value = (result.Data || result.data || []).map((item: any) => ({
        ...item,
        thumbnailUrls: item.thumbnailUrls?.map((url: string) => resolveImageUrl(url)) || [],
        imageUrls: item.imageUrls?.map((url: string) => resolveImageUrl(url)) || [],
      }))
      totalCount.value = result.Total || result.total || 0
      totalPages.value = result.TotalPages || result.totalPages || 0
    } else {
      recordList.value = []
      totalCount.value = 0
      totalPages.value = 0
    }

    const elapsed = Date.now() - startTime
    if (elapsed < MIN_LOADING_TIME) {
      await new Promise(resolve => setTimeout(resolve, MIN_LOADING_TIME - elapsed))
    }
  } catch {
    recordList.value = []
    totalCount.value = 0
    totalPages.value = 0
  } finally {
    isLoading.value = false
  }
}

defineExpose({ refresh: loadRecords })

const handleImageError = (e: Event) => {
  ;(e.target as HTMLImageElement).src = placeholderImage
}

const handleRecordClick = (item: PendingRecordItem) => {
  detailRecord.value = item
  currentImageIndex.value = 0
  showDetail.value = true
}

const handleConvert = (item: PendingRecordItem) => {
  convertingRecord.value = item
  showConvertDialog.value = true
}

const handleConverted = () => {
  showConvertDialog.value = false
  showDetail.value = false
  detailRecord.value = null
  loadRecords()
}

const prevImage = () => {
  if (!detailRecord.value?.imageUrls.length) return
  currentImageIndex.value = (currentImageIndex.value - 1 + detailRecord.value.imageUrls.length) % detailRecord.value.imageUrls.length
}

const nextImage = () => {
  if (!detailRecord.value?.imageUrls.length) return
  currentImageIndex.value = (currentImageIndex.value + 1) % detailRecord.value.imageUrls.length
}
</script>

<style scoped>
.pending-record-list-wrapper {
  width: min(720px, 92vw);
  display: flex;
  flex-direction: column;
  gap: 16px;
}

.list-stats {
  display: flex;
  align-items: center;
  gap: 10px;
  font-size: 13px;
  color: var(--color-text-muted);
  padding: 8px 4px;
  border-bottom: 1px solid var(--color-border-subtle);
  margin-bottom: 4px;
}

.list-badge {
  display: inline-flex;
  align-items: center;
  gap: 4px;
  padding: 2px 8px;
  background: var(--color-accent-orange);
  color: #ffffff;
  border-radius: var(--radius-full);
  font-size: 10px;
  font-weight: 600;
  letter-spacing: 0.05em;
}

.list-stats strong {
  color: var(--color-text-primary);
  font-weight: 600;
}

.stats-student {
  color: var(--color-text-tertiary);
}

.record-list-container {
  display: flex;
  flex-direction: column;
  gap: 12px;
}

.empty-state {
  display: flex;
  flex-direction: column;
  align-items: center;
  justify-content: center;
  padding: 64px 20px;
  gap: 12px;
}

.empty-icon-wrapper {
  width: 80px;
  height: 80px;
  border-radius: 50%;
  background: var(--color-surface-subtle);
  display: flex;
  align-items: center;
  justify-content: center;
}

.empty-icon {
  width: 40px;
  height: 40px;
  stroke: var(--color-border-hover);
  stroke-linecap: round;
  stroke-linejoin: round;
}

.empty-title {
  font-size: 15px;
  color: var(--color-text-tertiary);
  font-weight: 500;
}

.empty-desc {
  font-size: 13px;
  color: var(--color-text-muted);
}

.loading-state {
  display: flex;
  flex-direction: column;
  align-items: center;
  justify-content: center;
  padding: 48px 20px;
  gap: 12px;
  color: var(--color-text-muted);
  font-size: 13px;
}

.pending-record-card {
  display: flex;
  gap: 14px;
  padding: 14px;
  background: var(--color-surface-elevated);
  border: 1px solid var(--color-border-subtle);
  border-radius: var(--radius-lg);
  cursor: pointer;
  transition: all 0.35s var(--ease-out-expo);
  box-shadow: var(--shadow-rest);
  -webkit-tap-highlight-color: transparent;
}

.pending-record-card:active {
  transform: scale(0.985);
  box-shadow: var(--shadow-active);
  transition-duration: 0.1s;
}

@media (hover: hover) and (pointer: fine) {
  .pending-record-card:hover {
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
}

.image-count {
  position: absolute;
  top: 6px;
  right: 6px;
  display: flex;
  align-items: center;
  gap: 3px;
  padding: 3px 7px;
  background: rgba(41, 37, 36, 0.65);
  backdrop-filter: blur(6px);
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

.status-tag.pending {
  background: var(--color-accent-orange-bg);
  color: var(--color-accent-orange);
}

.status-tag.awaiting {
  background: rgba(99, 102, 241, 0.1);
  color: #6366f1;
}

.upload-time {
  font-size: 11px;
  color: var(--color-text-muted);
  background: var(--color-surface-subtle);
  padding: 3px 8px;
  border-radius: var(--radius-sm);
  flex-shrink: 0;
  font-weight: 500;
}

.card-comments {
  font-size: 13px;
  color: var(--color-text-secondary);
  line-height: 1.6;
  display: -webkit-box;
  -webkit-line-clamp: 2;
  -webkit-box-orient: vertical;
  overflow: hidden;
}

.card-actions {
  margin-top: auto;
}

.convert-btn {
  display: inline-flex;
  align-items: center;
  gap: 5px;
  padding: 6px 14px;
  background: var(--color-brand);
  color: #ffffff;
  border: none;
  border-radius: var(--radius-md);
  font-size: 12px;
  font-weight: 500;
  cursor: pointer;
  transition: all 0.25s var(--ease-out-expo);
  -webkit-tap-highlight-color: transparent;
}

.convert-btn:active {
  transform: scale(0.95);
}

@media (hover: hover) and (pointer: fine) {
  .convert-btn:hover {
    opacity: 0.9;
    transform: translateY(-1px);
  }
}

.pagination {
  display: flex;
  align-items: center;
  justify-content: center;
  gap: 16px;
  padding: 12px 0;
}

.page-btn {
  display: flex;
  align-items: center;
  gap: 6px;
  height: 44px;
  padding: 0 18px;
  border: 1px solid var(--color-border);
  background: var(--color-surface-elevated);
  border-radius: var(--radius-md);
  cursor: pointer;
  color: var(--color-text-secondary);
  font-size: 14px;
  font-weight: 500;
  transition: all 0.25s var(--ease-out-expo);
  -webkit-tap-highlight-color: transparent;
}

.page-btn:active:not(:disabled) {
  transform: scale(0.97);
  background: var(--color-surface-subtle);
  border-color: var(--color-border-hover);
}

.page-btn:disabled {
  opacity: 0.35;
  cursor: not-allowed;
}

.page-btn-text {
  display: none;
}

@media (min-width: 480px) {
  .page-btn-text {
    display: inline;
  }
}

.page-indicator {
  display: flex;
  align-items: center;
  gap: 4px;
  font-size: 14px;
  color: var(--color-text-muted);
  min-width: 56px;
  justify-content: center;
}

.page-current {
  color: var(--color-text-primary);
  font-weight: 600;
}

.page-separator {
  margin: 0 2px;
}

.page-total {
  color: var(--color-text-tertiary);
}

.detail-content {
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

.image-counter {
  font-size: 13px;
  color: #ffffff;
  font-weight: 500;
  min-width: 40px;
  text-align: center;
}

.thumbnail-strip {
  display: flex;
  gap: 8px;
  padding: 12px 4px;
  overflow-x: auto;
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

.detail-status-tag.awaiting {
  background: rgba(99, 102, 241, 0.1);
  color: #6366f1;
}

.detail-time {
  font-size: 13px;
  color: var(--color-text-muted);
  font-weight: 500;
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

.detail-comments {
  font-size: 14px;
  color: var(--color-text-secondary);
  line-height: 1.7;
  margin-bottom: 16px;
}

.detail-convert-btn {
  display: flex;
  align-items: center;
  justify-content: center;
  gap: 8px;
  width: 100%;
  height: 48px;
  background: var(--color-brand);
  color: #ffffff;
  border: none;
  border-radius: var(--radius-md);
  font-size: 15px;
  font-weight: 500;
  cursor: pointer;
  transition: all 0.35s var(--ease-out-expo);
  -webkit-tap-highlight-color: transparent;
}

.detail-convert-btn:active {
  transform: scale(0.97);
}

@media (hover: hover) and (pointer: fine) {
  .detail-convert-btn:hover {
    opacity: 0.9;
    transform: translateY(-2px);
  }
}

.list-items-wrapper {
  display: flex;
  flex-direction: column;
  gap: 12px;
}

.list-enter-active,
.list-leave-active {
  transition: all 0.4s var(--ease-out-expo);
}

.list-enter-from {
  opacity: 0;
  transform: translateY(16px) scale(0.98);
}

.list-leave-to {
  opacity: 0;
  transform: translateY(-12px) scale(0.98);
}

.list-move {
  transition: transform 0.45s var(--ease-out-expo);
}

.content-fade-enter-active,
.content-fade-leave-active {
  transition: all 0.4s var(--ease-out-expo);
}

.content-fade-enter-from {
  opacity: 0;
  transform: translateY(10px);
}

.content-fade-leave-to {
  opacity: 0;
  transform: translateY(-6px);
}
</style>
