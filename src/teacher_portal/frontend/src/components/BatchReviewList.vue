<template>
  <div class="batch-review-wrapper">
    <div class="review-stats">
      <div class="review-badge">
        <svg width="12" height="12" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2.5" stroke-linecap="round" stroke-linejoin="round">
          <path d="M20 21v-2a4 4 0 0 0-4-4H8a4 4 0 0 0-4 4v2"/>
          <circle cx="12" cy="7" r="4"/>
        </svg>
        <span>待审核</span>
      </div>
      <span class="stats-total">共 <strong>{{ totalCount }}</strong> 道待审核</span>
    </div>

    <div v-if="teacherSubjects.length > 0" class="subject-selector">
      <span class="subject-label">选择科目：</span>
      <div class="subject-tags">
        <button
          v-for="(option, index) in filteredSubjectOptions"
          :key="index"
          class="subject-tag-btn"
          :class="{ active: selectedSubjects.includes(option.value) }"
          @click="toggleSubject(option.value)"
        >
          {{ option.displayName }}
        </button>
      </div>
      <div class="subject-actions">
        <button class="action-link" @click="selectAllSubjects">全选</button>
        <button class="action-link" @click="clearSubjectSelection">清除</button>
      </div>
    </div>

    <div v-if="itemList.length > 0" class="select-all-bar">
      <label class="checkbox-label" @click.prevent="toggleSelectAll">
        <span class="checkbox-box" :class="{ checked: isAllSelected }">
          <svg v-if="isAllSelected" width="12" height="12" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="3" stroke-linecap="round" stroke-linejoin="round"><polyline points="20 6 9 17 4 12"/></svg>
        </span>
        <span class="checkbox-text">全选当前页</span>
      </label>
      <span class="selected-count" v-if="selectedCount > 0">已选 {{ selectedCount }} 道</span>
    </div>

    <div class="review-list-container">
      <Transition name="content-fade" mode="out-in">
        <div v-if="isLoading" key="loading" class="loading-state">
          <div class="global-spinner"></div>
          <span>加载中...</span>
        </div>
        <div v-else-if="itemList.length === 0" key="empty" class="empty-state">
          <div class="empty-icon-wrapper">
            <svg class="empty-icon" viewBox="0 0 24 24" fill="none" stroke-width="1.5">
              <path d="M22 11.08V12a10 10 0 1 1-5.93-9.14"/>
              <polyline points="22 4 12 14.01 9 11.01"/>
            </svg>
          </div>
          <p class="empty-title">暂无待审核记录</p>
        </div>
        <TransitionGroup v-else key="list" name="list" tag="div" class="list-items-wrapper">
          <div
            v-for="(item, index) in itemList"
            :key="item.id"
            class="review-card"
            :class="{ selected: item.isSelected }"
            :style="{ '--stagger-index': index }"
          >
            <div class="review-card-checkbox" @click.prevent="toggleSelect(item)">
              <span class="checkbox-box" :class="{ checked: item.isSelected }">
                <svg v-if="item.isSelected" width="12" height="12" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="3" stroke-linecap="round" stroke-linejoin="round"><polyline points="20 6 9 17 4 12"/></svg>
              </span>
            </div>
            <div class="review-card-thumb" v-if="item.thumbnailUrl" @click="showImageViewer(item)">
              <img :src="resolveImageUrl(item.thumbnailUrl)" alt="缩略图" loading="lazy" />
            </div>
            <div class="review-card-main">
              <div class="review-card-header">
                <select v-model="item.editSubject" class="inline-select" @click.stop>
                  <option v-for="opt in subjectOptions" :key="opt.value" :value="opt.value">
                    {{ opt.displayName }}
                  </option>
                </select>
                <select v-model="item.editGrade" class="inline-select" @click.stop>
                  <option v-for="opt in gradeOptions" :key="opt.value" :value="opt.value">
                    {{ opt.displayName }}
                  </option>
                </select>
                <span v-if="item.errorTypeName" class="error-type-tag">{{ item.errorTypeName }}</span>
              </div>
              <div class="review-card-meta">
                <span class="image-count">{{ item.imageCount }} 张图片</span>
                <span class="review-time">{{ formatTime(item.createdAt) }}</span>
              </div>
            </div>
          </div>
        </TransitionGroup>
      </Transition>
    </div>

    <div v-if="selectedCount > 0" class="batch-actions">
      <div class="batch-info">
        已选择 <strong>{{ selectedCount }}</strong> 道错题
      </div>
      <div class="batch-buttons">
        <button class="btn btn-reject" :disabled="isBatchProcessing" @click="batchReview(3)">
          <span v-if="isBatchProcessing">处理中...</span>
          <span v-else>批量驳回</span>
        </button>
        <button class="btn btn-confirm" :disabled="isBatchProcessing" @click="batchReview(2)">
          <span v-if="isBatchProcessing">处理中...</span>
          <span v-else>批量确认</span>
        </button>
      </div>
    </div>

    <div v-if="totalPages > 1" class="pagination">
      <button class="page-btn" :disabled="currentPage === 1" @click="goToPage(currentPage - 1)">
        <svg width="16" height="16" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2"><polyline points="15 18 9 12 15 6"/></svg>
        <span class="page-btn-text">上一页</span>
      </button>
      <div class="page-indicator">
        <span class="page-current">{{ currentPage }}</span>
        <span class="page-separator">/</span>
        <span class="page-total">{{ totalPages }}</span>
      </div>
      <button class="page-btn" :disabled="currentPage === totalPages" @click="goToPage(currentPage + 1)">
        <span class="page-btn-text">下一页</span>
        <svg width="16" height="16" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2"><polyline points="9 18 15 12 9 6"/></svg>
      </button>
    </div>

    <ImageViewer :visible="imageViewerVisible" @close="imageViewerVisible = false" :images="currentImages" />
  </div>
</template>

<script setup lang="ts">
import { ref, computed, onMounted, watch } from 'vue'
import { useAuth } from '@/composables/useAuth'
import { useEnumOptions } from '@/composables/useEnumOptions'
import { useToast } from '@/composables/useToast'
import ImageViewer from './ImageViewer.vue'
import type { PendingReviewItem, EditableReviewItem } from '@/types'
import { formatTime } from '@/utils/record'

const { apiFetch, resolveImageUrl, teacherSubjects, selectedSubjects, toggleSubject, selectAllSubjects, clearSubjectSelection } = useAuth()
const { enumOptions } = useEnumOptions()
const { showToast } = useToast()

const itemList = ref<EditableReviewItem[]>([])
const isLoading = ref(false)
const isBatchProcessing = ref(false)
const totalCount = ref(0)
const currentPage = ref(1)
const pageSize = ref(20)
const totalPages = ref(0)

const imageViewerVisible = ref(false)
const currentImages = ref<string[]>([])

const filteredSubjectOptions = computed(() => {
  return enumOptions.value.subjects.filter(opt => teacherSubjects.value.includes(opt.value))
})

const subjectOptions = computed(() => enumOptions.value.subjects)
const gradeOptions = computed(() => enumOptions.value.grades)

const isAllSelected = computed(() => {
  return itemList.value.length > 0 && itemList.value.every(item => item.isSelected)
})

const selectedCount = computed(() => {
  return itemList.value.filter(item => item.isSelected).length
})

const toggleSelect = (item: EditableReviewItem) => {
  item.isSelected = !item.isSelected
}

const toggleSelectAll = () => {
  const shouldSelect = !isAllSelected.value
  itemList.value.forEach(item => item.isSelected = shouldSelect)
}

const showImageViewer = (item: EditableReviewItem) => {
  const images: string[] = []
  if (item.imageUrl) {
    const url = resolveImageUrl(item.imageUrl)
    if (url) images.push(url)
  } else if (item.thumbnailUrl) {
    const url = resolveImageUrl(item.thumbnailUrl)
    if (url) images.push(url)
  }
  if (images.length > 0) {
    currentImages.value = images
    imageViewerVisible.value = true
  }
}

const loadPendingItems = async () => {
  isLoading.value = true
  try {
    const params = new URLSearchParams({
      page: currentPage.value.toString(),
      pageSize: pageSize.value.toString(),
    })
    if (selectedSubjects.value.length > 0 && selectedSubjects.value.length < teacherSubjects.value.length) {
      params.append('subjects', selectedSubjects.value.join(','))
    }
    const response = await apiFetch(`/api/mistake/pending-items?${params}`)
    const result = await response.json()
    if (result.success) {
      const rawItems = (result.data || []) as PendingReviewItem[]
      itemList.value = rawItems.map(item => ({
        ...item,
        isSelected: false,
        editSubject: item.subject,
        editGrade: item.grade,
      }))
      totalCount.value = result.total || 0
      totalPages.value = result.totalPages || 0
    } else {
      itemList.value = []
      totalCount.value = 0
      totalPages.value = 0
    }
  } catch {
    itemList.value = []
  } finally {
    isLoading.value = false
  }
}

const batchReview = async (reviewStatus: number) => {
  const selectedItems = itemList.value.filter(item => item.isSelected)
  if (selectedItems.length === 0) return

  isBatchProcessing.value = true
  try {
    const body: Record<string, unknown> = {
      items: selectedItems.map(item => ({
        id: item.id,
        subject: item.editSubject,
        grade: item.editGrade,
      })),
      reviewStatus,
    }
    if (reviewStatus === 3) {
      body.reviewComment = '批量驳回'
    }
    const response = await apiFetch('/api/mistake/batch-review', {
      method: 'POST',
      headers: { 'Content-Type': 'application/json' },
      body: JSON.stringify(body),
    })
    const result = await response.json()
    if (result.success) {
      showToast(reviewStatus === 2 ? `成功确认 ${result.processedCount} 道错题` : `成功驳回 ${result.processedCount} 道错题`, 'success')
      loadPendingItems()
    } else {
      showToast(result.message || '批量审核失败', 'warning')
    }
  } catch {
    showToast('批量审核失败，请重试', 'warning')
  } finally {
    isBatchProcessing.value = false
  }
}

watch(selectedSubjects, () => {
  currentPage.value = 1
  loadPendingItems()
}, { deep: true })

onMounted(() => { loadPendingItems() })

defineExpose({ refresh: loadPendingItems })

const goToPage = (page: number) => {
  if (page < 1 || page > totalPages.value) return
  currentPage.value = page
  loadPendingItems()
}
</script>

<style scoped>
.batch-review-wrapper {
  width: min(720px, 92vw);
  display: flex;
  flex-direction: column;
  gap: 16px;
}

.review-stats {
  display: flex;
  align-items: center;
  gap: 10px;
  font-size: 13px;
  color: var(--color-text-muted);
  padding: 8px 4px;
  border-bottom: 1px solid var(--color-border-subtle);
  margin-bottom: 4px;
}

.review-badge {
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

.stats-total strong {
  color: var(--color-text-primary);
  font-weight: 600;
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

.select-all-bar {
  display: flex;
  align-items: center;
  justify-content: space-between;
  padding: 8px 12px;
  background: var(--color-surface-elevated);
  border-radius: var(--radius-md);
  border: 1px solid var(--color-border-subtle);
}

.checkbox-label {
  display: flex;
  align-items: center;
  gap: 8px;
  cursor: pointer;
  user-select: none;
  -webkit-user-select: none;
}

.checkbox-box {
  width: 20px;
  height: 20px;
  border-radius: 4px;
  border: 2px solid var(--color-border);
  display: flex;
  align-items: center;
  justify-content: center;
  transition: all 0.2s ease;
  flex-shrink: 0;
}

.checkbox-box.checked {
  background: var(--color-brand);
  border-color: var(--color-brand);
  color: #ffffff;
}

.checkbox-text {
  font-size: 13px;
  color: var(--color-text-secondary);
  font-weight: 500;
}

.selected-count {
  font-size: 13px;
  color: var(--color-brand);
  font-weight: 600;
}

.review-list-container {
  display: flex;
  flex-direction: column;
  gap: 12px;
}

.review-card {
  display: flex;
  align-items: center;
  gap: 12px;
  padding: 12px 16px;
  background: var(--color-surface-elevated);
  border: 1px solid var(--color-border-subtle);
  border-radius: var(--radius-lg);
  transition: all 0.25s var(--ease-out-expo);
  -webkit-tap-highlight-color: transparent;
}

.review-card.selected {
  border-color: var(--color-brand);
  background: rgba(168, 162, 158, 0.04);
}

.review-card-checkbox {
  flex-shrink: 0;
  cursor: pointer;
  padding: 4px;
}

.review-card-thumb {
  width: 56px;
  height: 56px;
  flex-shrink: 0;
  border-radius: var(--radius-md);
  overflow: hidden;
  border: 1px solid var(--color-border-subtle);
  cursor: pointer;
}

.review-card-thumb img {
  width: 100%;
  height: 100%;
  object-fit: cover;
}

.review-card-main {
  flex: 1;
  min-width: 0;
}

.review-card-header {
  display: flex;
  align-items: center;
  gap: 6px;
  margin-bottom: 6px;
  flex-wrap: wrap;
}

.inline-select {
  padding: 4px 8px;
  border-radius: var(--radius-sm);
  border: 1px solid var(--color-border);
  background: var(--color-surface);
  font-size: 12px;
  color: var(--color-text-primary);
  font-weight: 500;
  cursor: pointer;
  transition: all 0.2s ease;
}

.inline-select:hover {
  border-color: var(--color-border-hover);
  background: var(--color-surface-subtle);
}

.inline-select:focus {
  outline: none;
  border-color: var(--color-brand);
}

.error-type-tag {
  display: inline-flex;
  align-items: center;
  padding: 1px 8px;
  background: var(--color-surface-subtle);
  color: var(--color-text-muted);
  border-radius: var(--radius-full);
  font-size: 11px;
  font-weight: 500;
}

.review-card-meta {
  display: flex;
  align-items: center;
  gap: 12px;
  font-size: 13px;
}

.image-count {
  color: var(--color-text-muted);
}

.review-time {
  color: var(--color-text-muted);
}

.batch-actions {
  position: sticky;
  bottom: 0;
  display: flex;
  align-items: center;
  justify-content: space-between;
  padding: 14px 16px;
  background: var(--color-surface-elevated);
  border: 1px solid var(--color-border);
  border-radius: var(--radius-lg);
  box-shadow: 0 -2px 12px rgba(0, 0, 0, 0.06);
  z-index: 10;
}

.batch-info {
  font-size: 13px;
  color: var(--color-text-secondary);
}

.batch-info strong {
  color: var(--color-brand);
}

.batch-buttons {
  display: flex;
  gap: 10px;
}

.btn {
  height: 40px;
  padding: 0 20px;
  border: none;
  border-radius: var(--radius-md);
  font-size: 14px;
  font-weight: 500;
  cursor: pointer;
  transition: all 0.25s var(--ease-out-expo);
  display: flex;
  align-items: center;
  justify-content: center;
  gap: 6px;
  -webkit-tap-highlight-color: transparent;
}

.btn-reject {
  background: var(--color-surface-subtle);
  color: var(--color-text-secondary);
  border: 1px solid var(--color-border);
}

.btn-reject:active:not(:disabled) { transform: scale(0.96); }

.btn-confirm {
  background: var(--color-brand);
  color: #ffffff;
}

.btn-confirm:active:not(:disabled) { transform: scale(0.97); }

.btn:disabled {
  opacity: 0.5;
  cursor: not-allowed;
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
  stroke: var(--color-accent-green);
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
}

.page-btn:disabled {
  opacity: 0.35;
  cursor: not-allowed;
}

.page-btn-text { display: none; }
@media (min-width: 480px) { .page-btn-text { display: inline; } }

.page-indicator {
  display: flex;
  align-items: center;
  gap: 4px;
  font-size: 14px;
  color: var(--color-text-muted);
  min-width: 56px;
  justify-content: center;
}

.page-current { color: var(--color-text-primary); font-weight: 600; }
.page-separator { margin: 0 2px; }
.page-total { color: var(--color-text-tertiary); }

.list-items-wrapper {
  display: flex;
  flex-direction: column;
  gap: 8px;
}

.list-enter-active, .list-leave-active { transition: all 0.4s var(--ease-out-expo); }
.list-enter-from { opacity: 0; transform: translateY(16px) scale(0.98); }
.list-leave-to { opacity: 0; transform: translateY(-12px) scale(0.98); }

.content-fade-enter-active, .content-fade-leave-active { transition: all 0.4s var(--ease-out-expo); }
.content-fade-enter-from { opacity: 0; transform: translateY(10px); }
.content-fade-leave-to { opacity: 0; transform: translateY(-6px); }
</style>
