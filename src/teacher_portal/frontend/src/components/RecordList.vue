<template>
  <div class="record-list-wrapper">
    <div class="list-toolbar">
      <div class="search-box">
        <svg class="search-icon" width="16" height="16" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2">
          <circle cx="11" cy="11" r="8"/>
          <line x1="21" y1="21" x2="16.65" y2="16.65"/>
        </svg>
        <input
          v-model="searchKeyword"
          type="text"
          class="search-input"
          placeholder="搜索学科、知识点..."
          @input="handleSearchInput"
        />
        <button v-if="searchKeyword" class="search-clear" @click="clearSearch">
          <svg width="14" height="14" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2">
            <line x1="18" y1="6" x2="6" y2="18"/>
            <line x1="6" y1="6" x2="18" y2="18"/>
          </svg>
        </button>
      </div>
    </div>

    <!-- 科目选择器（单选） -->
    <div v-if="teacherSubjects.length > 1" class="subject-selector">
      <span class="subject-label">选择科目：</span>
      <div class="subject-tags">
        <button
          v-for="(option, index) in filteredSubjectOptions"
          :key="index"
          class="subject-tag-btn"
          :class="{ active: selectedSubject === option.value }"
          @click="setSelectedSubject(option.value)"
        >
          {{ option.displayName }}
        </button>
      </div>
    </div>

    <div class="list-stats">
      <div class="list-badge">
        <svg width="12" height="12" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2.5" stroke-linecap="round" stroke-linejoin="round">
          <path d="M20 21v-2a4 4 0 0 0-4-4H8a4 4 0 0 0-4 4v2"/>
          <circle cx="12" cy="7" r="4"/>
        </svg>
        <span>教师端</span>
      </div>
      <span class="stats-total">共 <strong>{{ totalCount }}</strong> 条错题</span>
      <span v-if="selectedStudent" class="stats-student">· {{ selectedStudent.name }}</span>
      <div class="page-size-selector">
        <span class="page-size-label">每页</span>
        <select v-model="pageSize" class="page-size-select" @change="handlePageSizeChange(pageSize)">
          <option v-for="size in pageSizeOptions" :key="size" :value="size">{{ size }}</option>
        </select>
        <span class="page-size-label">条</span>
      </div>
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
          <p class="empty-title">暂无错题记录</p>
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
            class="record-card"
            :class="['status-' + item.status, 'type-' + (item.type || 'mistake')]"
            :style="{ '--stagger-index': index }"
          >
            <div class="card-image" @click.stop="openImageViewer(item)">
              <img
                :src="item.thumbnailUrl || item.imageUrl"
                alt="记录图片"
                loading="lazy"
                @error="handleImageError($event, item)"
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

            <div class="card-info" @click="openDetail(item)">
              <div class="info-header">
                <div v-if="getStatusLabel(item)" class="status-tag" :class="getStatusTagClass(item)">
                  {{ getStatusLabel(item) }}
                </div>
                <span class="upload-time">{{ formatTime(item.createdAt) }}</span>
              </div>

              <div class="info-tags-row">
                <span v-if="item.subjectName || item.subject" class="subject-pill default">{{ item.subjectName || item.subject }}</span>
                <span v-if="item.gradeName || item.grade" class="subject-pill default">{{ item.gradeName || item.grade }}</span>
              </div>

              <div class="info-body">
                <p v-if="item.description" class="record-comments">{{ item.description }}</p>
                <p v-else class="record-comments">{{ item.errorTypeName || '暂无描述' }}</p>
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

    <ImageViewer
      v-model:visible="viewerVisible"
      :images="viewerImages"
      :initial-index="viewerInitialIndex"
      @close="viewerVisible = false"
    />
  </div>
</template>

<script setup lang="ts">
import { ref, computed, watch, onMounted } from 'vue'
import { useAuth } from '@/composables/useAuth'
import { useEnumOptions } from '@/composables/useEnumOptions'
import type { RecordItem } from '@/types'
import ImageViewer from './ImageViewer.vue'

const { selectedStudent, apiFetch, resolveImageUrl, teacherSubjects, selectedSubject, setSelectedSubject } = useAuth()
const { enumMap, enumOptions } = useEnumOptions()

const recordList = ref<RecordItem[]>([])
const isLoading = ref(false)
const totalCount = ref(0)
const currentPage = ref(1)
const pageSize = ref(20)
const totalPages = ref(0)

const viewerVisible = ref(false)
const viewerImages = ref<string[]>([])
const viewerInitialIndex = ref(0)

// 过滤后的科目选项
const filteredSubjectOptions = computed(() => {
  return enumOptions.value.subjects.filter(opt => teacherSubjects.value.includes(opt.value))
})

const searchKeyword = ref('')

const pageSizeOptions = [10, 20, 50]

onMounted(() => {
  loadRecords()
})

let searchTimer: ReturnType<typeof setTimeout> | null = null

watch(selectedStudent, () => {
  currentPage.value = 1
  loadRecords()
})

watch(selectedSubject, () => {
  currentPage.value = 1
  loadRecords()
})

const handleSearchInput = () => {
  if (searchTimer) clearTimeout(searchTimer)
  searchTimer = setTimeout(() => {
    currentPage.value = 1
    loadRecords()
  }, 400)
}

const clearSearch = () => {
  searchKeyword.value = ''
  currentPage.value = 1
  loadRecords()
}

const goToPage = (page: number) => {
  if (page < 1 || page > totalPages.value) return
  currentPage.value = page
  loadRecords()
}

const handlePageSizeChange = (_newSize: number) => {
  currentPage.value = 1
  loadRecords()
}

const MIN_LOADING_TIME = 250

const loadRecords = async () => {
  const startTime = Date.now()
  isLoading.value = true
  try {
    await loadMistakeRecords()
    const elapsed = Date.now() - startTime
    if (elapsed < MIN_LOADING_TIME) {
      await new Promise(resolve => setTimeout(resolve, MIN_LOADING_TIME - elapsed))
    }
  } finally {
    isLoading.value = false
  }
}

defineExpose({ refresh: loadRecords })

const loadMistakeRecords = async () => {
  const params = new URLSearchParams({
    page: currentPage.value.toString(),
    pageSize: pageSize.value.toString(),
  })
  if (searchKeyword.value) params.append('keyword', searchKeyword.value)
  if (selectedStudent.value?.id) params.append('studentId', selectedStudent.value.id)
  if (selectedSubject.value) {
    params.append('subject', selectedSubject.value.toString())
  }

  const response = await apiFetch(`/api/mistake/list?${params}`)
  const result = await response.json()

  if (result.success) {
    recordList.value = (result.data || []).map((item: any) => ({
      ...item,
      thumbnailUrl: resolveImageUrl(item.thumbnailUrl || item.imageUrl),
      imageUrl: resolveImageUrl(item.imageUrl),
      imageUrls: (item.imageUrls || []).map((u: string) => resolveImageUrl(u)).filter(Boolean) as string[],
      imageCount: item.imageCount || 1,
      subject: item.subjectName || item.subject,
      type: 'mistake',
      status: String(item.status),
    }))
    totalCount.value = result.total || 0
    totalPages.value = result.totalPages || 0
  } else {
    recordList.value = []
    totalCount.value = 0
    totalPages.value = 0
  }
}

const openDetail = (item: RecordItem) => {
  console.log('View detail:', item)
}

const openImageViewer = (item: RecordItem) => {
  const urls = item.imageUrls
  viewerImages.value = urls && urls.length > 0 ? urls : [item.imageUrl || '']
  viewerInitialIndex.value = 0
  viewerVisible.value = true
}

const handleImageError = (e: Event, item: RecordItem) => {
  ;(e.target as HTMLImageElement).src = 'data:image/svg+xml,%3Csvg xmlns=%22http://www.w3.org/2000/svg%22 width=%2288%22 height=%2288%22%3E%3Crect width=%2288%22 height=%2288%22 fill=%22%23f5f5f4%22/%3E%3C/svg%3E'
}

const getStatusLabel = (record: RecordItem): string => {
  // 错题本不显示状态标签
  if (record.type === 'mistake') return ''
  const statusNum = Number(record.status)
  if (!isNaN(statusNum)) {
    return enumMap.value.uploadStatus.get(statusNum) ?? record.status
  }
  return record.status
}

const getStatusTagClass = (record: RecordItem): string => {
  if (record.status === 'processing') return 'processing'
  if (record.status === 'failed') return 'failed'
  if (record.status === 'returned') return 'returned'
  // 错题本不显示状态标签
  if (record.type === 'mistake') return ''
  return 'default'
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
</script>

<style scoped>
.record-list-wrapper {
  width: min(720px, 92vw);
  display: flex;
  flex-direction: column;
  gap: 16px;
}

.list-toolbar {
  display: flex;
  flex-direction: column;
  gap: 12px;
}

.subject-selector {
  display: flex;
  flex-direction: column;
  gap: 12px;
  padding: 12px;
  background: var(--color-surface-elevated);
  border-radius: var(--radius-lg);
  border: 1px solid var(--color-border-subtle);
}

.subject-label {
  font-size: 13px;
  color: var(--color-text-secondary);
  font-weight: 500;
}

.subject-tags {
  display: flex;
  flex-wrap: wrap;
  gap: 8px;
}

.subject-tag-btn {
  padding: 6px 12px;
  border-radius: var(--radius-full);
  font-size: 13px;
  font-weight: 500;
  background: var(--color-surface);
  color: var(--color-text-secondary);
  border: 1px solid var(--color-border);
  cursor: pointer;
  transition: all 0.2s ease;
}

.subject-tag-btn:hover {
  background: var(--color-surface-subtle);
  border-color: var(--color-border-hover);
}

.subject-tag-btn.active {
  background: var(--color-brand);
  color: #ffffff;
  border-color: var(--color-brand);
}

.subject-actions {
  display: flex;
  gap: 16px;
}

.action-link {
  font-size: 13px;
  color: var(--color-brand);
  background: none;
  border: none;
  cursor: pointer;
  padding: 0;
  font-weight: 500;
}

.action-link:hover {
  text-decoration: underline;
}

.search-box {
  position: relative;
  display: flex;
  align-items: center;
}

.search-icon {
  position: absolute;
  left: 14px;
  color: var(--color-text-muted);
  pointer-events: none;
  transition: all 0.3s var(--ease-out-expo);
}

.search-box:focus-within .search-icon {
  color: var(--color-text-tertiary);
  transform: scale(1.1);
}

.search-input {
  width: 100%;
  height: 46px;
  padding: 0 40px;
  border: 1px solid var(--color-border);
  border-radius: var(--radius-md);
  font-size: 16px;
  color: var(--color-text-primary);
  background: var(--color-surface-elevated);
  transition: all 0.3s var(--ease-out-expo);
  outline: none;
}

.search-input:focus {
  border-color: var(--color-border-hover);
  box-shadow: 0 0 0 3px rgba(168, 162, 158, 0.06);
}

.search-input::placeholder {
  color: var(--color-text-muted);
}

.search-clear {
  position: absolute;
  right: 10px;
  width: 28px;
  height: 28px;
  border: none;
  background: var(--color-surface-subtle);
  border-radius: 50%;
  cursor: pointer;
  display: flex;
  align-items: center;
  justify-content: center;
  color: var(--color-text-tertiary);
  transition: all 0.25s var(--ease-out-expo);
}

.search-clear:active {
  transform: scale(0.9);
}

@media (hover: hover) and (pointer: fine) {
  .search-clear:hover {
    background: var(--color-border);
    color: var(--color-text-secondary);
  }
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
  flex-wrap: wrap;
}

.list-badge {
  display: inline-flex;
  align-items: center;
  gap: 4px;
  padding: 2px 8px;
  background: var(--color-brand);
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

.page-size-selector {
  display: flex;
  align-items: center;
  gap: 6px;
  margin-left: auto;
}

.page-size-label {
  font-size: 12px;
  color: var(--color-text-muted);
}

.page-size-select {
  padding: 4px 8px;
  border: 1px solid var(--color-border);
  border-radius: var(--radius-sm);
  background: var(--color-surface-elevated);
  color: var(--color-text-primary);
  font-size: 12px;
  cursor: pointer;
  outline: none;
}

.page-size-select:focus {
  border-color: var(--color-border-hover);
}

.record-list-container {
  display: flex;
  flex-direction: column;
  gap: 12px;
  max-height: none;
  overflow-y: visible;
  -webkit-overflow-scrolling: touch;
  padding-right: 4px;
}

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

.status-tag.processing { background: #f3f4f6; color: #6b7280; }
.status-tag.mistake { background: #f0fdf4; color: #15803d; }
.status-tag.failed { background: #fef2f2; color: #dc2626; }
.status-tag.returned { background: #fff7ed; color: #c2410c; }
.status-tag.default { background: #f5f5f4; color: #57534e; }

.upload-time {
  font-size: 11px;
  color: #a8a29e;
  background: rgba(250, 250, 249, 0.8);
  padding: 2px 6px;
  border-radius: 6px;
  flex-shrink: 0;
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
  background: #f5f5f4;
  color: #57534e;
  border-color: #e7e5e4;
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

.empty-state {
  display: flex;
  flex-direction: column;
  align-items: center;
  justify-content: center;
  padding: 64px 20px;
  gap: 16px;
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

@media (hover: hover) and (pointer: fine) {
  .page-btn:hover:not(:disabled) {
    border-color: var(--color-border-hover);
    background: var(--color-surface-subtle);
  }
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

.list-enter-active .record-card {
  animation: cardStaggerIn 0.45s var(--ease-out-expo) both;
  animation-delay: calc(min(var(--stagger-index, 0), 8) * 50ms);
}

@keyframes cardStaggerIn {
  from {
    opacity: 0;
    transform: translateY(20px);
  }
  to {
    opacity: 1;
    transform: translateY(0);
  }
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
    border-radius: 16px;
  }
}
</style>
