<template>
  <div class="record-list-wrapper">
    <div class="list-toolbar">
      <div class="category-filter-bar">
        <div class="category-slider" :style="sliderStyle"></div>
        <button
          v-for="cat in categoryFilters"
          :key="cat.value"
          :ref="(el: any) => { if (el) categoryBtnRefs[categoryFilters.indexOf(cat)] = el as HTMLButtonElement }"
          class="category-btn"
          :class="{ active: activeCategory === cat.value }"
          @click="setCategory(cat.value)"
        >
          <span class="category-icon" v-html="cat.icon"></span>
          <span class="category-label">{{ cat.label }}</span>
        </button>
      </div>
    </div>

    <!-- Subject filter tags (only show when assistant has >1 authorized subjects) -->
    <div v-if="assistantSubjects.length > 1 && activeCategory !== 'upload' && activeCategory !== 'uploads'" class="subject-selector">
      <div class="subject-tags">
        <button
          class="subject-tag-btn"
          :class="{ active: selectedSubject === null }"
          @click="setSelectedSubject(null)"
        >
          全部
        </button>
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

    <!-- Login prompt (when not logged in, pending tab) -->
    <div v-if="!isLoggedIn" class="login-prompt-zone">
      <div class="login-prompt-card" @click="showLogin()">
        <svg class="login-prompt-icon" viewBox="0 0 24 24" fill="none" stroke-width="1.5">
          <rect x="3" y="11" width="18" height="11" rx="2" ry="2"/>
          <path d="M7 11V7a5 5 0 0 1 10 0v4"/>
        </svg>
        <div class="login-prompt-text">
          点击查看
          <span class="login-prompt-hint">登录后查看待审核记录</span>
        </div>
      </div>
    </div>

    <template v-else>
      <!-- Upload tab: assistant uploads mistakes on behalf of a student -->
      <div v-if="activeCategory === 'upload'" class="upload-tab-section">
        <div class="target-student-bar">
          <label class="target-student-label">目标学生 ID</label>
          <input
            :value="targetStudentId ?? ''"
            class="target-student-input"
            placeholder="请输入学生 ID"
            @input="onTargetStudentIdInput"
          />
        </div>
        <UploadZone
          student-selection-mode="manual-input"
          @upload-success="handleUploadSuccess"
          @view-record-list="handleViewRecordList"
        />
      </div>

      <!-- List tabs: pending / mistake / homework -->
      <template v-else>
    <div class="list-stats">
      <span class="stats-total">共 <strong>{{ totalCount }}</strong> 条记录</span>
      <span v-if="(activeCategory === 'uploads' || activeCategory === 'mistake') && targetStudentId" class="stats-student">· 学生 {{ targetStudentId }}</span>
    </div>

    <div class="record-list-container">
      <Transition name="content-fade" mode="out-in">
        <div v-if="isLoading" key="loading">
          <SkeletonCard :count="3" />
        </div>
        <EmptyState
          v-else-if="recordList.length === 0"
          key="empty"
          :icon="emptyStateIcon"
          :title="emptyStateTitle"
          :description="emptyStateDesc"
        />
        <TransitionGroup
          v-else
          key="list"
          name="list"
          tag="div"
          class="list-items-wrapper"
        >
          <RecordCard
            v-for="(item, index) in recordList"
            :key="item.id"
            :record="item"
            :style="{ '--stagger-index': index }"
            @view-detail="handleCardClick"
            @view-images="openImageViewer"
          />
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
      </button>

      <div class="page-numbers">
        <button
          v-for="page in visiblePages"
          :key="page"
          class="page-number"
          :class="{ active: page === currentPage }"
          @click="goToPage(page)"
        >
          {{ page }}
        </button>
      </div>

      <button
        class="page-btn"
        :disabled="currentPage === totalPages"
        @click="goToPage(currentPage + 1)"
      >
        <svg width="16" height="16" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2">
          <polyline points="9 18 15 12 9 6"/>
        </svg>
      </button>
    </div>
    </template>
    </template>

    <ImagePreview
      v-model:visible="showImagePreview"
      :image-urls="previewImageUrls"
      :initial-index="previewImageIndex"
    />

    <RecordDetail
      :visible="showDetail"
      :record="selectedRecord"
      :detail-data="detailData"
      :loading="detailLoading"
      @close="showDetail = false"
      @open-preview="openDetailPreview"
      @reanalyzed="handleReanalyzed"
    />

    <ReviewDetail
      :visible="showReviewDetail"
      :item-id="reviewDetailItemId"
      @close="showReviewDetail = false"
      @reviewed="handleReviewed"
      @reanalyzed="handleReanalyzed"
    />

    <UploadRecordDetail
      :visible="showUploadDetail"
      :record="selectedRecord"
      :detail-data="detailData"
      :loading="detailLoading"
      :show-delete="true"
      @close="showUploadDetail = false"
      @delete-image="deleteSingleImage"
      @delete-record="handleDetailDelete"
      @open-preview="openDetailPreview"
      @images-appended="handleImagesAppended"
      @resubmitted="handleResubmitted"
    />

    <ConfirmDialog
      :visible="showDeleteConfirm"
      title="确认删除"
      description="删除后将无法恢复，是否继续？"
      icon="warning"
      :confirm-disabled="isDeleting"
      :confirm-loading-text="'删除中...'"
      confirm-text="删除"
      @confirm="executeDelete"
      @cancel="cancelDelete"
    />

    <ConfirmDialog
      :visible="showImageDeleteConfirm"
      title="确认删除"
      :description="deleteImageMessage"
      icon="warning"
      :confirm-disabled="isDeletingImage"
      :confirm-loading-text="'删除中...'"
      confirm-text="删除"
      dialog-class="image-delete-dialog"
      @confirm="executeImageDelete"
      @cancel="cancelImageDelete"
    />
  </div>
</template>

<script setup lang="ts">
import { ref, computed, watch, onMounted, onUnmounted, nextTick } from 'vue'
import { useAuth } from '@/composables/useAuth'
import { useEnumOptions } from '@/composables/useEnumOptions'
import { useReanalyzePolling } from '@/composables/useReanalyzePolling'
import { useToast } from '@/composables/useToast'
import type { RecordItem } from '@/types'
import RecordCard from './RecordCard.vue'
import ImagePreview from '@shared/components/data/ImagePreview.vue'
import RecordDetail from '@shared/components/data/RecordDetail.vue'
import UploadRecordDetail from './UploadRecordDetail.vue'
import ReviewDetail from '@shared/components/data/ReviewDetail.vue'
import UploadZone from '@shared/components/data/UploadZone.vue'
import ConfirmDialog from '@shared/components/common/ConfirmDialog.vue'
import EmptyState from '@shared/components/data/EmptyState.vue'
import SkeletonCard from '@shared/components/common/SkeletonCard.vue'

interface CategoryFilter {
  value: string
  label: string
  icon: string
}

const { isLoggedIn, selectedStudent, apiFetch, resolveImageUrl, assistantSubjects, targetStudentId, setTargetStudentId, selectedSubject, setSelectedSubject, showLogin } = useAuth()
const { enumOptions, loadEnumOptions } = useEnumOptions()
const { showToast } = useToast()

const recordList = ref<RecordItem[]>([])
const isLoading = ref(false)
const totalCount = ref(0)
const currentPage = ref(1)
const pageSize = ref(20)
const totalPages = ref(0)

const activeCategory = ref('upload')

const showImagePreview = ref(false)
const previewImageUrls = ref<string[]>([])
const previewImageIndex = ref(0)

const showDetail = ref(false)
const selectedRecord = ref<RecordItem | null>(null)
const detailLoading = ref(false)
const detailData = ref<RecordItem | null>(null)

const showReviewDetail = ref(false)
const reviewDetailItemId = ref<string | null>(null)

const showUploadDetail = ref(false)
const showDeleteConfirm = ref(false)
const deleteTarget = ref<RecordItem | null>(null)
const isDeleting = ref(false)
const showImageDeleteConfirm = ref(false)
const deleteImageIndex = ref(-1)
const isDeletingImage = ref(false)
const deleteImageMessage = ref('')

const categoryBtnRefs = ref<HTMLButtonElement[]>([])
const sliderStyle = ref<Record<string, string>>({})

const categoryFilters: CategoryFilter[] = [
  { value: 'upload', label: '错题上传', icon: '<svg width="16" height="16" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round"><path d="M21 15v4a2 2 0 0 1-2 2H5a2 2 0 0 1-2-2v-4"/><polyline points="17 8 12 3 7 8"/><line x1="12" y1="3" x2="12" y2="15"/></svg>' },
  { value: 'uploads', label: '上传记录', icon: '<svg width="16" height="16" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round"><path d="M16 4h2a2 2 0 0 1 2 2v14a2 2 0 0 1-2 2H6a2 2 0 0 1-2-2V6a2 2 0 0 1 2-2h2"/><rect x="8" y="2" width="8" height="4" rx="1" ry="1"/></svg>' },
  { value: 'pending', label: '待审核', icon: '<svg width="16" height="16" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round"><circle cx="12" cy="12" r="10"/><polyline points="12 6 12 12 16 14"/></svg>' },
  { value: 'mistake', label: '错题本', icon: '<svg width="16" height="16" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round"><path d="M22 11.08V12a10 10 0 1 1-5.93-9.14"/><polyline points="22 4 12 14.01 9 11.01"/></svg>' },
  { value: 'homework', label: '作业本', icon: '<svg width="16" height="16" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round"><path d="M14 2H6a2 2 0 0 0-2 2v16a2 2 0 0 0 2 2h12a2 2 0 0 0 2-2V8z"/><polyline points="14 2 14 8 20 8"/><line x1="16" y1="13" x2="8" y2="13"/><line x1="16" y1="17" x2="8" y2="17"/><polyline points="10 9 9 9 8 9"/></svg>' },
]

const filteredSubjectOptions = computed(() => {
  return enumOptions.value.subjects.filter(opt => assistantSubjects.value.includes(opt.value))
})

const updateSlider = async () => {
  await nextTick()
  const buttons = categoryBtnRefs.value
  const activeIndex = categoryFilters.findIndex(f => f.value === activeCategory.value)
  const activeBtn = buttons[activeIndex]
  if (!activeBtn) return
  const parent = activeBtn.parentElement
  if (!parent) return
  const parentRect = parent.getBoundingClientRect()
  const btnRect = activeBtn.getBoundingClientRect()
  sliderStyle.value = {
    transform: `translateX(${btnRect.left - parentRect.left}px)`,
    width: `${btnRect.width}px`,
    height: `${btnRect.height}px`,
  }
}

watch(activeCategory, updateSlider, { immediate: true })

let resizeTimer: ReturnType<typeof setTimeout> | null = null
const handleResize = () => {
  if (resizeTimer) clearTimeout(resizeTimer)
  resizeTimer = setTimeout(updateSlider, 100)
}

const { onJobDone, loadActiveOnMount } = useReanalyzePolling()

onMounted(() => {
  window.addEventListener('resize', handleResize)
  if (isLoggedIn.value) {
    loadRecords()
  }
  // Restore active reanalyze jobs so the list can auto-refresh root cause
  // when a job completes — even if the teacher never opens a detail drawer
  // (e.g. after a page refresh with jobs still running from a prior session).
  void loadActiveOnMount()
})

onUnmounted(() => {
  window.removeEventListener('resize', handleResize)
  if (resizeTimer) clearTimeout(resizeTimer)
  if (unsubscribeJobDone) unsubscribeJobDone()
})

const visiblePages = computed(() => {
  const pages = []
  const maxVisible = 5
  let start = Math.max(1, currentPage.value - Math.floor(maxVisible / 2))
  let end = Math.min(totalPages.value, start + maxVisible - 1)
  if (end - start < maxVisible - 1) {
    start = Math.max(1, end - maxVisible + 1)
  }
  for (let i = start; i <= end; i++) {
    pages.push(i)
  }
  return pages
})

const emptyStateIcon = computed(() => {
  const map: Record<string, 'inbox' | 'search'> = {
    pending: 'inbox',
    uploads: 'inbox',
    mistake: 'search',
    homework: 'inbox',
  }
  return map[activeCategory.value] || 'inbox'
})

const emptyStateTitle = computed(() => {
  const map: Record<string, string> = {
    pending: '暂无待审核记录',
    uploads: '暂无上传记录',
    mistake: '暂无错题记录',
    homework: '暂无作业记录',
  }
  return map[activeCategory.value] || '暂无记录'
})

const emptyStateDesc = computed(() => {
  const map: Record<string, string> = {
    pending: '学生上传的错题将通过审核后进入错题本',
    uploads: '上传的记录将显示在这里，请先在上方指定学生 ID',
    mistake: '审核通过的错题将显示在这里',
    homework: '作业记录将显示在这里',
  }
  return map[activeCategory.value] || ''
})

watch(selectedStudent, () => {
  currentPage.value = 1
  loadRecords()
})

watch(isLoggedIn, async (newVal) => {
  if (newVal) {
    await loadEnumOptions()
    loadRecords()
  }
})

watch(selectedSubject, () => {
  currentPage.value = 1
  loadRecords()
})

const setCategory = (category: string) => {
 if (!isLoggedIn.value) {
    activeCategory.value = category
    showLogin()
    return
  }
  activeCategory.value = category
  currentPage.value = 1
  loadRecords()
}

const goToPage = (page: number) => {
  if (page < 1 || page > totalPages.value) return
  currentPage.value = page
  loadRecords()
}

const handleUploadSuccess = () => {
  // Stay on upload tab; UploadZone shows its own success state internally.
}

const handleViewRecordList = () => {
  setCategory('pending')
}

const onTargetStudentIdInput = (e: Event) => {
  const value = (e.target as HTMLInputElement).value.trim()
  setTargetStudentId(value || null)
}

const MIN_LOADING_TIME = 250

const loadRecords = async () => {
  if (activeCategory.value === 'upload') return
  const startTime = Date.now()
  isLoading.value = true
  try {
    if (activeCategory.value === 'pending') {
      await loadPendingItems()
    } else if (activeCategory.value === 'uploads') {
      await loadUploadRecords()
    } else if (activeCategory.value === 'mistake') {
      await loadMistakeRecords()
    } else if (activeCategory.value === 'homework') {
      await loadHomeworkRecords()
    }
    const elapsed = Date.now() - startTime
    if (elapsed < MIN_LOADING_TIME) {
      await new Promise(resolve => setTimeout(resolve, MIN_LOADING_TIME - elapsed))
    }
  } finally {
    isLoading.value = false
  }
}

defineExpose({ refresh: loadRecords })

const loadPendingItems = async () => {
  const params = new URLSearchParams({
    page: currentPage.value.toString(),
    pageSize: pageSize.value.toString(),
  })
  if (selectedSubject.value != null) {
    params.append('subjects', selectedSubject.value.toString())
  }

  const response = await apiFetch(`/api/mistake/pending-items?${params}`)
  const result = await response.json()

  if (result.success) {
    recordList.value = (result.data || []).map((item: RecordItem) => ({
      ...item,
      thumbnailUrl: resolveImageUrl(item.thumbnailUrl || item.imageUrl),
      imageUrl: resolveImageUrl(item.imageUrl),
      imageUrls: item.imageUrls ? item.imageUrls.map((u: string) => resolveImageUrl(u)).filter(Boolean) as string[] : [],
      imageCount: item.imageCount || 1,
      subject: item.subjectName || item.subject,
      type: 'pending',
      status: 'pending',
    }))
    totalCount.value = result.total || 0
    totalPages.value = result.totalPages || 0
  } else {
    recordList.value = []
    totalCount.value = 0
    totalPages.value = 0
  }
}

const loadMistakeRecords = async () => {
  if (!targetStudentId.value) {
    recordList.value = []
    totalCount.value = 0
    totalPages.value = 0
    showToast('请先在上方输入学生 ID', 'info', 4000)
    return
  }
  const params = new URLSearchParams({
    page: currentPage.value.toString(),
    pageSize: pageSize.value.toString(),
    studentId: targetStudentId.value,
  })
  if (selectedSubject.value != null) {
    params.append('subject', selectedSubject.value.toString())
  }

  const response = await apiFetch(`/api/mistake/list?${params}`)
  const result = await response.json()

  if (result.success) {
    recordList.value = (result.data || []).map((item: RecordItem) => ({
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

const loadHomeworkRecords = async () => {
  recordList.value = []
  totalCount.value = 0
  totalPages.value = 0
}

const loadUploadRecords = async () => {
  if (!targetStudentId.value) {
    recordList.value = []
    totalCount.value = 0
    totalPages.value = 0
    showToast('请先在上方输入学生 ID', 'info', 4000)
    return
  }
  const params = new URLSearchParams({
    page: currentPage.value.toString(),
    pageSize: pageSize.value.toString(),
    studentId: targetStudentId.value,
  })

  const response = await apiFetch(`/api/pending/list?${params}`)
  const result = await response.json()

  if (result.success) {
    recordList.value = (result.data || []).map((item: RecordItem) => ({
      ...item,
      thumbnailUrl: resolveImageUrl(item.thumbnailUrl || item.imageUrl),
      imageUrl: resolveImageUrl(item.imageUrl),
      imageUrls: item.imageUrls ? item.imageUrls.map((u: string) => resolveImageUrl(u)).filter(Boolean) as string[] : [],
      imageCount: item.imageCount || 1,
      subject: item.subjectName || item.subject,
      type: 'upload',
      status: String(item.status || 'pending'),
    }))
    totalCount.value = result.total || 0
    totalPages.value = result.totalPages || 0
    // 清理僵尸条目（已处理/已删除的记录）
    await checkPendingStatuses()
  } else {
    recordList.value = []
    totalCount.value = 0
    totalPages.value = 0
  }
}

/**
 * 批量检查待处理列表现状。对于非退回的记录，调用 batch-status 确认
 * 是否仍存在。若记录已被后端消费/完成，则局部移除，避免用户看到僵尸条目。
 */
const checkPendingStatuses = async () => {
  const pendingItems = recordList.value.filter(r => r.status !== 'returned')
  if (pendingItems.length === 0 || !targetStudentId.value) return

  try {
    const params = new URLSearchParams()
    params.append('studentId', targetStudentId.value)
    const response = await apiFetch(`/api/pending/batch-status?${params}`, {
      method: 'POST',
      headers: { 'Content-Type': 'application/json' },
      body: JSON.stringify({ ids: pendingItems.map(r => r.id) }),
    })
    const result = await response.json()
    if (!result.success || !result.data) return

    const statusById = new Map<string, { exists: boolean; status: string | null }>(
      (result.data as any[]).map((s: any) => [s.id, s])
    )

    let removed = 0
    recordList.value = recordList.value.filter(r => {
      const s = statusById.get(r.id)
      if (!s || !s.exists || s.status === 'completed') {
        removed++
        return false
      }
      if (s.status && s.status !== r.status) {
        ;(r as RecordItem).status = s.status
      }
      return true
    })
    totalCount.value = Math.max(0, totalCount.value - removed)
    if (removed > 0) {
      totalPages.value = Math.max(1, Math.ceil(totalCount.value / pageSize.value))
    }
  } catch {
    // best-effort; silently ignore failures
  }
}

const handleCardClick = (item: RecordItem) => {
  if (activeCategory.value === 'pending') {
    reviewDetailItemId.value = item.id
    showReviewDetail.value = true
  } else if (activeCategory.value === 'uploads') {
    openUploadDetail(item)
  } else if (activeCategory.value === 'mistake') {
    openDetail(item)
  }
}

const openDetail = async (item: RecordItem) => {
  selectedRecord.value = item
  showDetail.value = true
  detailLoading.value = true
  detailData.value = null

  try {
    const response = await apiFetch(`/api/mistake/${item.id}`)
    const result = await response.json()
    if (result.success && result.data) {
      const firstRegion = result.data.sourceRegions?.[0]
      detailData.value = {
        ...result.data,
        subject: result.data.subjectName || result.data.subject,
        subjectName: result.data.subjectName || result.data.subject,
        grade: result.data.gradeName || result.data.grade,
        gradeName: result.data.gradeName || result.data.grade,
        type: 'mistake',
        imageUrls: result.data.imageUrls || (result.data.imageUrl ? [result.data.imageUrl] : []),
        thumbnailUrls: result.data.thumbnailUrls || (result.data.thumbnailUrl ? [result.data.thumbnailUrl] : []),
      }
    }
  } catch (error) {
    // ignore
  } finally {
    detailLoading.value = false
  }
}

const openDetailPreview = (urls: string[], index: number) => {
  previewImageUrls.value = urls
  previewImageIndex.value = index
  showImagePreview.value = true
}

const openUploadDetail = async (item: RecordItem) => {
  selectedRecord.value = item
  showUploadDetail.value = true
  detailLoading.value = true
  detailData.value = null

  try {
    const params = new URLSearchParams()
    if (targetStudentId.value) params.append('studentId', targetStudentId.value)
    const response = await apiFetch(`/api/upload-record/${item.id}?${params}`)
    const result = await response.json()
    if (result.success && result.data) {
      detailData.value = {
        ...result.data,
        subject: result.data.subjectName || result.data.subject,
        grade: result.data.gradeName || result.data.grade,
        type: 'upload',
        imageUrls: result.data.imageUrls || (result.data.imageUrl ? [result.data.imageUrl] : []),
        thumbnailUrls: result.data.thumbnailUrls || (result.data.thumbnailUrl ? [result.data.thumbnailUrl] : []),
      }
    } else {
      showToast('该记录已被处理完成', 'success', 2000)
      recordList.value = recordList.value.filter(r => r.id !== item.id)
      totalCount.value = Math.max(0, totalCount.value - 1)
      showUploadDetail.value = false
      detailLoading.value = false
      return
    }
  } catch (error) {
    // ignore
  } finally {
    detailLoading.value = false
  }
}

const handleImagesAppended = () => {
  if (selectedRecord.value) {
    openUploadDetail(selectedRecord.value)
  }
}

const handleResubmitted = () => {
  showUploadDetail.value = false
  loadRecords()
}

const handleDetailDelete = (record: RecordItem) => {
  showUploadDetail.value = false
  confirmDelete(record)
}

const confirmDelete = (item: RecordItem) => {
  deleteTarget.value = item
  showDeleteConfirm.value = true
}

const cancelDelete = () => {
  showDeleteConfirm.value = false
  deleteTarget.value = null
}

const executeDelete = async () => {
  if (!deleteTarget.value) return
  if (!targetStudentId.value) {
    showToast('请先指定目标学生 ID', 'warning', 3000)
    return
  }
  isDeleting.value = true
  try {
    const response = await apiFetch(
      `/api/upload-record/${deleteTarget.value.id}?studentId=${targetStudentId.value}`,
      { method: 'DELETE' }
    )
    const result = await response.json()
    if (result.success) {
      recordList.value = recordList.value.filter(m => m.id !== deleteTarget.value!.id)
      totalCount.value = Math.max(0, totalCount.value - 1)
      showDeleteConfirm.value = false
      deleteTarget.value = null
      showToast('已删除', 'success', 2000)
    } else {
      showToast(result.message || '删除失败', 'warning', 3000)
    }
  } catch (error) {
    showToast('删除失败，请稍后重试', 'warning', 3000)
  } finally {
    isDeleting.value = false
  }
}

const deleteSingleImage = (imageIndex: number) => {
  const record = detailData.value || selectedRecord.value
  if (!record) return

  const totalImages = (detailData.value?.imageUrls || []).length || (selectedRecord.value?.imageUrl ? 1 : 0)
  const isLastImage = totalImages === 1
  const remaining = totalImages - 1
  deleteImageMessage.value = isLastImage
    ? '这是最后一张图片，删除后记录将被移除'
    : `确定删除第 ${imageIndex + 1} 张图片？删除后还剩 ${remaining} 张`
  deleteImageIndex.value = imageIndex
  showImageDeleteConfirm.value = true
}

const cancelImageDelete = () => {
  showImageDeleteConfirm.value = false
  deleteImageIndex.value = -1
  deleteImageMessage.value = ''
}

const executeImageDelete = async () => {
  const record = detailData.value || selectedRecord.value
  const imageIndex = deleteImageIndex.value
  if (!record || imageIndex < 0) return
  if (!targetStudentId.value) {
    showToast('请先指定目标学生 ID', 'warning', 3000)
    return
  }

  isDeletingImage.value = true
  try {
    const response = await apiFetch(
      `/api/upload-record/${record.id}/image/${imageIndex}?studentId=${targetStudentId.value}`,
      { method: 'DELETE' }
    )
    const result = await response.json()

    if (result.success) {
      showImageDeleteConfirm.value = false
      deleteImageIndex.value = -1
      deleteImageMessage.value = ''

      if (result.recordDeleted) {
        showUploadDetail.value = false
        recordList.value = recordList.value.filter(r => r.id !== record.id)
        totalCount.value = Math.max(0, totalCount.value - 1)
        showToast('已删除', 'success', 2000)
      } else {
        if (detailData.value) {
          const newImageUrls = [...(detailData.value.imageUrls || [])]
          const newThumbnailUrls = [...(detailData.value.thumbnailUrls || [])]
          newImageUrls.splice(imageIndex, 1)
          newThumbnailUrls.splice(imageIndex, 1)
          detailData.value = {
            ...detailData.value,
            imageUrls: newImageUrls,
            thumbnailUrls: newThumbnailUrls,
            imageCount: newImageUrls.length,
          }
        }
        const listIdx = recordList.value.findIndex(r => r.id === record.id)
        if (listIdx !== -1) {
          recordList.value[listIdx] = {
            ...recordList.value[listIdx],
            imageCount: result.imageCount,
          }
        }
        showToast('图片已删除', 'success', 2000)
      }
    } else {
      showToast(result.message || '删除失败', 'warning', 3000)
    }
  } catch (error) {
    showToast('删除失败，请稍后重试', 'warning', 3000)
  } finally {
    isDeletingImage.value = false
  }
}

const handleReviewed = () => {
  showReviewDetail.value = false
  reviewDetailItemId.value = null
  loadRecords()
}

/**
 * 局部更新：Reanalyze Job 完成时，只把列表/选中项里那一条 item 说明
 * 字段刷新，不重新拉整个列表。applyToItem 同时设置 rootCause 和
 * description 两个字段，因为 RecordCard 展示的是 description。
 * 不改变列表项顺序。
 */
const handleReanalyzed = ({ itemId, newRootCause }: { itemId: string; newRootCause: string }) => {
  const applyToItem = (item: RecordItem): RecordItem => {
    if (item.id !== itemId) return item
    return {
      ...item,
      rootCause: newRootCause,
      description: newRootCause,
    }
  }

  // 1) 更新 recordList（卡片用）
  const idx = recordList.value.findIndex(i => i.id === itemId)
  if (idx >= 0) {
    const next = [...recordList.value]
    const updated = applyToItem(next[idx])
    next[idx] = updated
    recordList.value = next
  }

  // 2) 更新 selectedRecord（如果抽屉正是这个 item）
  if (selectedRecord.value?.id === itemId) {
    selectedRecord.value = applyToItem(selectedRecord.value)
  }

  // 3) 更新 detailData（如果详情视图已加载了这个 item）
  if (detailData.value?.id === itemId) {
    detailData.value = applyToItem(detailData.value)
  }
}

// List-level job-done listener: directly patches recordList for any completed job,
// not relying on detail drawer being open to the matching item.
// Handles both 'done' and 'failed' statuses. When a detail drawer (ReviewDetail or
// RecordDetail) is open for the same item, the detail's own onJobDone callback shows
// the toast — here we skip the toast to avoid duplicates, but still patch recordList.
const unsubscribeJobDone = onJobDone(({ itemId, status, newRootCause, errorMessage }) => {
  if (status === 'done') {
    handleReanalyzed({ itemId, newRootCause: newRootCause ?? '' })
    // Show toast only if no detail drawer is open for this item (avoid duplicate toast)
    const detailOpen = (showReviewDetail.value && reviewDetailItemId.value === itemId)
      || (showDetail.value && selectedRecord.value?.id === itemId)
    if (!detailOpen) {
      showToast('AI 重新分析成功', 'success')
    }
  } else if (status === 'failed') {
    const detailOpen = (showReviewDetail.value && reviewDetailItemId.value === itemId)
      || (showDetail.value && selectedRecord.value?.id === itemId)
    if (!detailOpen) {
      showToast(`AI 重新分析失败：${errorMessage ?? '未知错误'}`, 'warning')
    }
  }
})

const openImageViewer = (item: RecordItem) => {
  const urls = item.imageUrls
  previewImageUrls.value = urls && urls.length > 0 ? urls : [item.imageUrl || '']
  previewImageIndex.value = 0
  showImagePreview.value = true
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

.category-filter-bar {
  display: flex;
  gap: 2px;
  justify-content: center;
  padding: 4px;
  position: relative;
  background: color-mix(in srgb, var(--color-surface-elevated) 60%, transparent);
  backdrop-filter: blur(12px);
  -webkit-backdrop-filter: blur(12px);
  border: 1px solid var(--color-border);
  border-radius: var(--radius-lg);
  box-shadow: 0 2px 12px color-mix(in srgb, var(--color-brand) 4%, transparent);
}

@media (min-width: 768px) {
  .category-filter-bar {
    display: inline-flex;
    gap: 8px;
    align-self: center;
  }
}

.category-slider {
  position: absolute;
  top: 4px;
  left: 4px;
  background: var(--color-brand);
  border-radius: var(--radius-md);
  box-shadow: 0 2px 8px color-mix(in srgb, var(--color-brand) 15%, transparent);
  transition: all 0.4s var(--ease-spring);
  pointer-events: none;
  z-index: 1;
}

.category-btn {
  display: flex;
  align-items: center;
  justify-content: center;
  gap: 2px;
  flex: 1;
  min-width: 0;
  padding: 10px 6px;
  border: none;
  background: transparent;
  border-radius: var(--radius-md);
  font-size: 14px;
  font-weight: 500;
  color: var(--color-text-tertiary);
  cursor: pointer;
  transition: color 0.3s var(--ease-out-quart);
  white-space: nowrap;
  position: relative;
  z-index: 2;
}

@media (min-width: 768px) {
  .category-btn {
    flex: none;
    min-width: 100px;
    padding: 10px 20px;
    gap: 6px;
  }
}

.category-btn:hover {
  color: var(--color-text-secondary);
}

.category-btn.active {
  color: var(--color-surface-elevated);
}

.category-icon {
  display: flex;
  align-items: center;
  justify-content: center;
  width: 16px;
  height: 16px;
  flex-shrink: 0;
}

.category-icon :deep(svg) {
  width: 16px;
  height: 16px;
}

.category-label {
  font-size: 12px;
}

@media (min-width: 768px) {
  .category-label {
    font-size: 14px;
  }
}

.subject-selector {
  display: flex;
  flex-direction: column;
  gap: 8px;
  padding: 10px 12px;
  background: var(--color-surface-elevated);
  border-radius: var(--radius-lg);
  border: 1px solid var(--color-border-subtle);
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
  transition: all 0.2s var(--ease-out-quart);
}

.subject-tag-btn:hover {
  background: var(--color-surface-subtle);
  border-color: var(--color-border-hover);
}

.subject-tag-btn.active {
  background: var(--color-brand);
  color: var(--color-surface-elevated);
  border-color: var(--color-brand);
}

.list-stats {
  display: flex;
  align-items: center;
  gap: 8px;
  font-size: 13px;
  color: var(--color-text-muted);
  padding: 8px 4px;
  border-bottom: 1px solid var(--color-border-subtle);
  margin-bottom: 4px;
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
  max-height: none;
  overflow-y: visible;
  -webkit-overflow-scrolling: touch;
  padding-right: 4px;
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
  gap: 8px;
  padding: 8px 0;
}

.page-btn {
  width: 40px;
  height: 40px;
  border: 1px solid var(--color-border);
  background: var(--color-surface-elevated);
  border-radius: var(--radius-md);
  cursor: pointer;
  display: flex;
  align-items: center;
  justify-content: center;
  color: var(--color-text-secondary);
  transition: all 0.2s var(--ease-out-quart);
}

.page-btn:hover:not(:disabled) {
  border-color: var(--color-border-hover);
  background: var(--color-surface-subtle);
}

.page-btn:disabled {
  opacity: 0.4;
  cursor: not-allowed;
}

.page-numbers {
  display: flex;
  gap: 6px;
}

.page-number {
  min-width: 40px;
  height: 40px;
  border: 1px solid var(--color-border);
  background: var(--color-surface-elevated);
  border-radius: var(--radius-md);
  cursor: pointer;
  font-size: 13px;
  color: var(--color-text-secondary);
  transition: all 0.2s var(--ease-out-quart);
  padding: 0 10px;
}

.page-number:hover {
  border-color: var(--color-border-hover);
  background: var(--color-surface-subtle);
}

.page-number.active {
  background: var(--color-brand);
  color: var(--color-surface-elevated);
  border-color: var(--color-brand);
}

.list-items-wrapper {
  display: flex;
  flex-direction: column;
  gap: 12px;
}

.list-enter-active,
.list-leave-active {
  transition: all 0.35s var(--ease-out-quart);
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
  transition: transform 0.4s var(--ease-out-quart);
}

.list-enter-active .record-card {
  animation: cardStaggerIn 0.4s var(--ease-out-quart) both;
  animation-delay: calc(min(var(--stagger-index, 0), 8) * 40ms);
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
  transition: all 0.35s var(--ease-out-quart);
}

.content-fade-enter-from {
  opacity: 0;
  transform: translateY(10px);
}

.content-fade-leave-to {
  opacity: 0;
  transform: translateY(-6px);
}

.login-prompt-zone {
  display: flex;
  justify-content: center;
  width: 100%;
  padding: 20px 0;
}

.login-prompt-card {
  position: relative;
  width: min(320px, 85vw);
  height: min(420px, 60vh);
  border: 1.5px dashed var(--color-border-hover);
  border-radius: var(--radius-xl);
  background:
    radial-gradient(circle at 20% 80%, color-mix(in srgb, var(--color-border) 40%, transparent) 0%, transparent 50%),
    radial-gradient(circle at 80% 20%, color-mix(in srgb, var(--color-surface-subtle) 60%, transparent) 0%, transparent 50%),
    linear-gradient(145deg, var(--color-surface-elevated) 0%, var(--color-surface) 60%, var(--color-surface-subtle) 100%);
  cursor: pointer;
  display: flex;
  flex-direction: column;
  align-items: center;
  justify-content: center;
  gap: 24px;
  padding: 32px;
  transition: all 0.4s var(--ease-out-quart);
  -webkit-touch-callout: none;
  user-select: none;
}

.login-prompt-card:hover {
  border-color: var(--color-border-hover);
  transform: translateY(-4px);
  box-shadow: var(--shadow-hover);
}

.login-prompt-card:active {
  transform: scale(0.98);
}

.login-prompt-icon {
  width: 56px;
  height: 56px;
  stroke: var(--color-text-muted);
  stroke-linecap: round;
  stroke-linejoin: round;
  transition: all 0.4s var(--ease-out-quart);
}

@media (min-width: 768px) {
  .login-prompt-icon {
    width: 64px;
    height: 64px;
  }
}

.login-prompt-card:hover .login-prompt-icon {
  stroke: var(--color-text-tertiary);
  transform: translateY(-4px);
}

.login-prompt-text {
  text-align: center;
  color: var(--color-text-tertiary);
  font-size: 14px;
  line-height: 1.8;
  font-weight: 400;
  transition: color 0.3s var(--ease-out-quart);
}

.login-prompt-card:hover .login-prompt-text {
  color: var(--color-text-secondary);
}

.login-prompt-hint {
  display: block;
  font-size: 12px;
  color: var(--color-text-muted);
  margin-top: 6px;
}

.upload-tab-section {
  display: flex;
  flex-direction: column;
  align-items: center;
  gap: 16px;
  width: 100%;
}

.target-student-bar {
  display: flex;
  align-items: center;
  gap: 10px;
  width: min(360px, 90vw);
  padding: 0 4px;
}

.target-student-label {
  font-size: 13px;
  font-weight: 500;
  color: var(--color-text-secondary);
  white-space: nowrap;
  flex-shrink: 0;
}

.target-student-input {
  flex: 1;
  height: 40px;
  border: 1px solid var(--color-border);
  border-radius: var(--radius-md);
  padding: 0 12px;
  font-size: 14px;
  color: var(--color-text-primary);
  background: var(--color-surface);
  transition: all 0.3s var(--ease-out-quart);
  outline: none;
}

.target-student-input:focus {
  border-color: var(--color-border-hover);
  background: var(--color-surface-elevated);
  box-shadow: 0 0 0 3px color-mix(in srgb, var(--color-text-muted) 8%, transparent);
}

.target-student-input::placeholder {
  color: var(--color-text-muted);
}
</style>
