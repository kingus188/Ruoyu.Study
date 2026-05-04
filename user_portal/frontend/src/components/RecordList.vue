<template>
  <div class="record-list-wrapper">
    <!-- 头部工具栏 -->
    <div class="list-toolbar">
      <!-- 分类筛选栏 -->
      <div class="category-filter-bar">
        <button
          v-for="cat in categoryFilters"
          :key="cat.value"
          class="category-btn"
          :class="{ active: activeCategory === cat.value }"
          @click="setCategory(cat.value)"
        >
          <span class="category-icon">{{ cat.icon }}</span>
          <span class="category-label">{{ cat.label }}</span>
        </button>
      </div>

      <!-- 搜索框：仅在错题本和作业本时显示 -->
      <div v-if="activeCategory !== 'pending'" class="search-box">
        <svg class="search-icon" width="16" height="16" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2">
          <circle cx="11" cy="11" r="8"/>
          <line x1="21" y1="21" x2="16.65" y2="16.65"/>
        </svg>
        <input
          v-model="searchKeyword"
          type="text"
          class="search-input"
          placeholder="搜索学科、知识点、备注..."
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

    <!-- 统计信息 -->
    <div class="list-stats">
      <span class="stats-total">共 <strong>{{ totalCount }}</strong> 条记录</span>
      <span v-if="selectedStudent" class="stats-student">· {{ selectedStudent.name }}</span>
    </div>

    <!-- 记录列表 -->
    <div class="record-list-container">
      <TransitionGroup name="list">
        <RecordCard
          v-for="item in recordList"
          :key="item.id"
          :record="item"
          :show-delete="activeCategory === 'pending'"
          @view-detail="openDetail"
          @reupload="handleReupload"
          @delete="confirmDelete"
        />
      </TransitionGroup>

      <!-- 空状态 -->
      <div v-if="recordList.length === 0 && !isLoading" class="empty-state">
        <div class="empty-icon-wrapper">
          <svg class="empty-icon" viewBox="0 0 24 24" fill="none" stroke-width="1.5">
            <path d="M21 15v4a2 2 0 0 1-2 2H5a2 2 0 0 1-2-2v-4"/>
            <polyline points="17 8 12 3 7 8"/>
            <line x1="12" y1="3" x2="12" y2="15"/>
          </svg>
        </div>
        <p class="empty-title">{{ emptyStateTitle }}</p>
        <p class="empty-desc">{{ emptyStateDesc }}</p>
      </div>

      <!-- 加载状态 -->
      <div v-if="isLoading" class="loading-state">
        <div class="spinner"></div>
        <span>加载中...</span>
      </div>
    </div>

    <!-- 分页 -->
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

    <!-- 删除确认对话框 -->
    <Teleport to="body">
      <Transition name="modal">
        <div v-if="showDeleteConfirm" class="confirm-overlay" @click="cancelDelete">
          <div class="confirm-dialog" @click.stop>
            <div class="confirm-icon warning">
              <svg width="24" height="24" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2">
                <circle cx="12" cy="12" r="10"/>
                <line x1="12" y1="8" x2="12" y2="12"/>
                <line x1="12" y1="16" x2="12.01" y2="16"/>
              </svg>
            </div>
            <h3 class="confirm-title">确认删除</h3>
            <p class="confirm-desc">删除后将无法恢复，是否继续？</p>
            <div class="confirm-actions">
              <button class="btn-cancel" @click="cancelDelete">取消</button>
              <button class="btn-confirm" :disabled="isDeleting" @click="executeDelete">
                {{ isDeleting ? '删除中...' : '删除' }}
              </button>
            </div>
          </div>
        </div>
      </Transition>
    </Teleport>

    <!-- 重新上传弹窗 -->
    <Teleport to="body">
      <Transition name="modal">
        <div v-if="showReuploadDialog" class="confirm-overlay" @click="cancelReupload">
          <div class="confirm-dialog reupload-dialog" @click.stop>
            <div class="confirm-icon info">
              <svg width="24" height="24" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2">
                <path d="M21 15v4a2 2 0 0 1-2 2H5a2 2 0 0 1-2-2v-4"/>
                <polyline points="17 8 12 3 7 8"/>
                <line x1="12" y1="3" x2="12" y2="15"/>
              </svg>
            </div>
            <h3 class="confirm-title">重新上传</h3>
            <p class="confirm-desc">选择新图片替换当前记录，状态将重置为「处理中」</p>
            <input
              ref="reuploadInputRef"
              type="file"
              accept="image/*"
              class="file-input"
              @change="handleReuploadFileChange"
            />
            <div class="confirm-actions">
              <button class="btn-cancel" @click="cancelReupload">取消</button>
              <button class="btn-primary" @click="triggerReuploadFileSelect">
                <svg width="16" height="16" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round">
                  <path d="M21 15v4a2 2 0 0 1-2 2H5a2 2 0 0 1-2-2v-4"/>
                  <polyline points="17 8 12 3 7 8"/>
                  <line x1="12" y1="3" x2="12" y2="15"/>
                </svg>
                选择图片
              </button>
            </div>
          </div>
        </div>
      </Transition>
    </Teleport>

    <!-- 详情弹窗 -->
    <Teleport to="body">
      <Transition name="modal">
        <div v-if="showDetail" class="detail-overlay" @click="closeDetail">
          <div class="detail-drawer" @click.stop>
            <button class="detail-close" @click="closeDetail">
              <svg width="16" height="16" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2">
                <line x1="18" y1="6" x2="6" y2="18"/>
                <line x1="6" y1="6" x2="18" y2="18"/>
              </svg>
            </button>

            <div v-if="detailLoading" class="detail-loading">
              <div class="spinner"></div>
              <span>加载中...</span>
            </div>

            <div v-else-if="detailData || selectedRecord" class="detail-content">
              <div class="detail-main">
                <!-- Task 类型：PDF 预览 -->
                <div v-if="isDetailTask" class="detail-task-section">
                  <div class="task-detail-header">
                    <div class="task-icon-large">
                      <span>{{ detailTaskEmoji }}</span>
                    </div>
                    <div class="task-meta">
                      <h3 class="detail-knowledge">{{ displayData.title || '任务详情' }}</h3>
                      <p class="detail-desc">{{ displayData.description || '' }}</p>
                    </div>
                  </div>

                  <div v-if="displayData.pdfUrl" class="pdf-preview-section">
                    <iframe
                      :src="displayData.pdfUrl"
                      class="pdf-iframe"
                      frameborder="0"
                    ></iframe>
                  </div>

                  <div class="task-actions">
                    <button v-if="displayData.pdfUrl" class="task-action-btn print" @click="printPdf">
                      <svg width="16" height="16" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round">
                        <polyline points="6 9 6 2 18 2 18 9"/>
                        <path d="M6 18H4a2 2 0 0 1-2-2v-5a2 2 0 0 1 2-2h16a2 2 0 0 1 2 2v5a2 2 0 0 1-2 2h-2"/>
                        <rect x="6" y="14" width="12" height="8"/>
                      </svg>
                      打印
                    </button>
                    <button v-if="displayData.pdfUrl" class="task-action-btn open" @click="openPdfNewTab">
                      <svg width="16" height="16" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round">
                        <path d="M18 13v6a2 2 0 0 1-2 2H5a2 2 0 0 1-2-2V8a2 2 0 0 1 2-2h6"/>
                        <polyline points="15 3 21 3 21 9"/>
                        <line x1="10" y1="14" x2="21" y2="3"/>
                      </svg>
                      新窗口打开
                    </button>
                    <button v-if="displayData.status === 'pending'" class="task-action-btn complete" @click="markTaskComplete">
                      <svg width="16" height="16" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round">
                        <polyline points="20 6 9 17 4 12"/>
                      </svg>
                      标记完成
                    </button>
                  </div>

                  <div class="detail-tags" style="margin-top: 16px;">
                    <span v-if="displayData.subject" class="tag">{{ displayData.subject }}</span>
                    <span v-if="displayData.gradeName" class="tag">{{ displayData.gradeName }}</span>
                    <span v-if="displayData.taskType" class="tag">{{ displayData.taskType === 'vocabulary' ? '背单词' : displayData.taskType === 'homework' ? '作业任务' : '任务' }}</span>
                  </div>
                </div>

                <!-- Upload 类型：图片预览 -->
                <div class="detail-image-section" v-if="!isDetailTask && displayImageUrls.length > 0">
                  <div class="detail-image-wrapper">
                    <img :src="displayImageUrls[currentImageIndex]" alt="记录图片" loading="lazy" @click="openImagePreview" />
                    <div v-if="activeCategory === 'pending'" class="image-delete-btn" @click.stop="deleteSingleImage(currentImageIndex)">
                      <svg width="14" height="14" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round">
                        <polyline points="3 6 5 6 21 6"/>
                        <path d="M19 6v14a2 2 0 0 1-2 2H7a2 2 0 0 1-2-2V6m3 0V4a2 2 0 0 1 2-2h4a2 2 0 0 1 2 2v2"/>
                      </svg>
                    </div>
                    <div class="image-zoom-btn" @click.stop="openImagePreview">
                      <svg width="16" height="16" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round">
                        <circle cx="11" cy="11" r="8"/>
                        <line x1="21" y1="21" x2="16.65" y2="16.65"/>
                        <line x1="11" y1="8" x2="11" y2="14"/>
                        <line x1="8" y1="11" x2="14" y2="11"/>
                      </svg>
                    </div>
                    <div v-if="displayImageUrls.length > 1" class="image-nav-overlay" @click.stop>
                      <button class="nav-btn prev" @click="prevImage">
                        <svg width="20" height="20" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2">
                          <polyline points="15 18 9 12 15 6"/>
                        </svg>
                      </button>
                      <span class="image-counter">{{ currentImageIndex + 1 }} / {{ displayImageUrls.length }}</span>
                      <button class="nav-btn next" @click="nextImage">
                        <svg width="20" height="20" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2">
                          <polyline points="9 18 15 12 9 6"/>
                        </svg>
                      </button>
                    </div>
                  </div>

                  <div v-if="displayThumbnailUrls.length > 1" ref="thumbnailStrip" class="thumbnail-strip">
                    <div
                      v-for="(thumb, idx) in displayThumbnailUrls"
                      :key="idx"
                      ref="thumbnailItems"
                      class="thumbnail-item"
                      :class="{ active: idx === currentImageIndex }"
                      @click="currentImageIndex = idx"
                    >
                      <img :src="thumb" alt="缩略图" loading="lazy" />
                      <button
                        v-if="activeCategory === 'pending'"
                        class="thumbnail-delete-btn"
                        @click.stop="deleteSingleImage(idx)"
                      >
                        <svg width="10" height="10" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="3" stroke-linecap="round" stroke-linejoin="round">
                          <line x1="18" y1="6" x2="6" y2="18"/>
                          <line x1="6" y1="6" x2="18" y2="18"/>
                        </svg>
                      </button>
                    </div>
                  </div>
                </div>

                <div v-if="!isDetailTask" class="detail-info">
                  <div class="detail-header">
                    <div class="detail-tags-row">
                      <span class="detail-status-tag" :class="getDetailStatusClass()">
                        {{ getDetailStatusLabel() }}
                      </span>
                    </div>
                    <span class="detail-time">{{ formatTime(displayData.createdAt) }}</span>
                  </div>

                  <div class="detail-meta-list">
                    <div v-if="displayData.subject" class="detail-meta-item">
                      <span class="detail-meta-label">学科</span>
                      <span class="detail-meta-value">{{ displayData.subject }}</span>
                    </div>
                    <div v-if="displayData.grade || displayData.gradeName" class="detail-meta-item">
                      <span class="detail-meta-label">年级</span>
                      <span class="detail-meta-value">{{ displayData.grade || displayData.gradeName }}</span>
                    </div>
                    <div v-if="displayData.knowledgePoint" class="detail-meta-item">
                      <span class="detail-meta-label">知识点</span>
                      <span class="detail-meta-value">{{ displayData.knowledgePoint }}</span>
                    </div>
                    <div v-if="displayData.errorType" class="detail-meta-item">
                      <span class="detail-meta-label">错误类型</span>
                      <span class="detail-meta-value">{{ displayData.errorType }}</span>
                    </div>
                  </div>

                  <!-- 作业详情：分数和评语 -->
                  <div v-if="displayData.homeworkInfo" class="homework-detail">
                    <div class="homework-score-section">
                      <div class="score-ring">
                        <svg width="72" height="72" viewBox="0 0 72 72">
                          <circle class="score-ring-bg" cx="36" cy="36" r="30"/>
                          <circle
                            class="score-ring-fill"
                            cx="36"
                            cy="36"
                            r="30"
                            :stroke-dasharray="2 * Math.PI * 30"
                            :stroke-dashoffset="getScoreRingOffset(displayData.homeworkInfo.score)"
                          />
                        </svg>
                        <div class="score-value-absolute">
                          <span class="score-value">{{ displayData.homeworkInfo.score }}</span>
                          <span class="score-label">分</span>
                        </div>
                      </div>
                      <div class="score-info">
                        <span class="score-status" :class="getScoreStatusClass(displayData.homeworkInfo.score)">
                          {{ getScoreStatusText(displayData.homeworkInfo.score) }}
                        </span>
                        <span v-if="displayData.homeworkInfo.correctedAt" class="corrected-time">
                          批改于 {{ formatDateTime(displayData.homeworkInfo.correctedAt) }}
                        </span>
                      </div>
                    </div>
                    <div v-if="displayData.homeworkInfo.teacherComment" class="teacher-comment">
                      <div class="comment-label">
                        <svg width="14" height="14" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round">
                          <path d="M21 15a2 2 0 0 1-2 2H7l-4 4V5a2 2 0 0 1 2-2h14a2 2 0 0 1 2 2z"/>
                        </svg>
                        老师评语
                      </div>
                      <p class="comment-text">{{ displayData.homeworkInfo.teacherComment }}</p>
                    </div>
                  </div>

                  <p v-if="displayData.comments" class="detail-comments">{{ displayData.comments }}</p>

                  <div class="detail-tags">
                    <span v-if="displayData.subject" class="tag">{{ displayData.subject }}</span>
                    <span v-if="displayData.grade || displayData.gradeName" class="tag">{{ displayData.grade || displayData.gradeName }}</span>
                    <span v-if="displayData.knowledgePoint" class="tag">{{ displayData.knowledgePoint }}</span>
                  </div>

                  <div v-if="activeCategory === 'pending'" class="detail-actions">
                    <button class="detail-delete-btn" @click="handleDetailDelete">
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
          </div>
        </div>
      </Transition>
    </Teleport>

    <!-- 删除图片确认对话框 -->
    <Teleport to="body">
      <Transition name="modal">
        <div v-if="showImageDeleteConfirm" class="confirm-overlay" style="z-index: 60" @click="cancelImageDelete">
          <div class="confirm-dialog" @click.stop>
            <div class="confirm-icon warning">
              <svg width="24" height="24" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2">
                <circle cx="12" cy="12" r="10"/>
                <line x1="12" y1="8" x2="12" y2="12"/>
                <line x1="12" y1="16" x2="12.01" y2="16"/>
              </svg>
            </div>
            <h3 class="confirm-title">确认删除</h3>
            <p class="confirm-desc">{{ deleteImageMessage }}</p>
            <div class="confirm-actions">
              <button class="btn-cancel" @click="cancelImageDelete">取消</button>
              <button class="btn-confirm" :disabled="isDeletingImage" @click="executeImageDelete">
                {{ isDeletingImage ? '删除中...' : '删除' }}
              </button>
            </div>
          </div>
        </div>
      </Transition>
    </Teleport>

    <!-- 图片全屏预览 -->
    <ImagePreview
      v-model:visible="showImagePreview"
      v-model:index="currentImageIndex"
      :image-urls="previewImageUrls"
    />

    <!-- Toast 提示 -->
    <Transition name="toast">
      <div v-if="toastVisible" class="toast-message" :class="toastType">
        <svg v-if="toastType === 'warning'" width="18" height="18" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2">
          <circle cx="12" cy="12" r="10"/>
          <line x1="12" y1="8" x2="12" y2="12"/>
          <line x1="12" y1="16" x2="12.01" y2="16"/>
        </svg>
        <svg v-else-if="toastType === 'success'" width="18" height="18" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2">
          <polyline points="20 6 9 17 4 12"/>
        </svg>
        <span>{{ toastMessage }}</span>
      </div>
    </Transition>
  </div>
</template>

<script setup>
import { ref, computed, watch, onMounted } from 'vue'
import { useAuth } from '@/composables/useAuth'
import ImagePreview from './ImagePreview.vue'
import RecordCard from './RecordCard.vue'

const { selectedStudent, apiFetch } = useAuth()

const recordList = ref([])
const isLoading = ref(false)
const isDeleting = ref(false)
const totalCount = ref(0)
const currentPage = ref(1)
const pageSize = ref(10)
const totalPages = ref(0)

const searchKeyword = ref('')
const activeCategory = ref('pending')

const showDeleteConfirm = ref(false)
const deleteTarget = ref(null)
const showImageDeleteConfirm = ref(false)
const deleteImageIndex = ref(-1)
const isDeletingImage = ref(false)
const deleteImageMessage = ref('')
const showDetail = ref(false)
const selectedRecord = ref(null)
const detailLoading = ref(false)
const detailData = ref(null)
const currentImageIndex = ref(0)
const showImagePreview = ref(false)
const previewImageUrls = ref([])

const showReuploadDialog = ref(false)
const reuploadTarget = ref(null)
const reuploadInputRef = ref(null)
const thumbnailStrip = ref(null)
const thumbnailItems = ref([])

// Toast 状态
const toastVisible = ref(false)
const toastMessage = ref('')
const toastType = ref('info')
let toastTimer = null

const categoryFilters = [
  { value: 'pending', label: '待处理', icon: '⚠️' },
  { value: 'mistake', label: '错题本', icon: '✅' },
  { value: 'homework', label: '作业本', icon: '📝' },
]

const isDetailTask = computed(() => {
  const record = displayData.value
  return record && (record.recordType === 'task' || record.type === 'task')
})

const detailTaskEmoji = computed(() => {
  const record = displayData.value
  if (!record) return '📌'
  const map = { vocabulary: '📖', homework: '📋' }
  return map[record.taskType] || '📌'
})

const pendingCount = computed(() => {
  return recordList.value.filter(r =>
    r.status === 'processing' || r.status === 'failed'
  ).length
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

const displayData = computed(() => {
  return detailData.value || selectedRecord.value || {}
})

const displayImageUrls = computed(() => {
  if (detailData.value?.imageUrls) return detailData.value.imageUrls
  if (selectedRecord.value?.imageUrl) return [selectedRecord.value.imageUrl]
  return []
})

const displayThumbnailUrls = computed(() => {
  if (detailData.value?.thumbnailUrls) return detailData.value.thumbnailUrls
  if (detailData.value?.imageUrls) return detailData.value.imageUrls
  if (selectedRecord.value?.thumbnailUrl) return [selectedRecord.value.thumbnailUrl]
  if (selectedRecord.value?.imageUrl) return [selectedRecord.value.imageUrl]
  return []
})

const emptyStateTitle = computed(() => {
  const map = {
    pending: '暂无待处理项目',
    mistake: '暂无错题记录',
    homework: '暂无作业记录',
  }
  return map[activeCategory.value] || '暂无记录'
})

const emptyStateDesc = computed(() => {
  const map = {
    pending: '上传图片后，处理中的项目将显示在这里',
    mistake: '',
    homework: '',
  }
  return map[activeCategory.value] || ''
})

let searchTimer = null

watch(selectedStudent, () => {
  currentPage.value = 1
  loadRecords()
})

onMounted(() => {
  loadRecords()
})

const showToast = (message, type = 'info', duration = 3000) => {
  toastMessage.value = message
  toastType.value = type
  toastVisible.value = true
  if (toastTimer) clearTimeout(toastTimer)
  toastTimer = setTimeout(() => {
    toastVisible.value = false
  }, duration)
}

const setCategory = (category) => {
  activeCategory.value = category
  currentPage.value = 1
  loadRecords()
}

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

const goToPage = (page) => {
  if (page < 1 || page > totalPages.value) return
  currentPage.value = page
  loadRecords()
}

const loadRecords = async () => {
  isLoading.value = true
  try {
    if (activeCategory.value === 'pending') {
      await loadPendingRecords()
    } else if (activeCategory.value === 'mistake') {
      await loadMistakeRecords()
    } else if (activeCategory.value === 'homework') {
      await loadHomeworkRecords()
    }
  } finally {
    isLoading.value = false
  }
}

defineExpose({ refresh: loadRecords })

const loadPendingRecords = async () => {
  const params = new URLSearchParams({
    page: currentPage.value.toString(),
    pageSize: pageSize.value.toString(),
  })
  if (selectedStudent.value?.id) params.append('studentId', selectedStudent.value.id)

  const response = await apiFetch(`/api/pending/list?${params}`)
  const result = await response.json()

  if (result.success) {
    recordList.value = (result.data || []).map(item => ({
      ...item,
      type: item.recordType || 'upload',
      thumbnailUrl: item.thumbnailUrl || item.imageUrl,
      imageCount: item.imageCount || 1,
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
  const params = new URLSearchParams({
    page: currentPage.value.toString(),
    pageSize: pageSize.value.toString(),
  })
  if (searchKeyword.value) params.append('keyword', searchKeyword.value)
  if (selectedStudent.value?.id) params.append('studentId', selectedStudent.value.id)

  const response = await apiFetch(`/api/mistake/list?${params}`)
  const result = await response.json()

  if (result.success) {
    recordList.value = (result.data || []).map(item => ({
      ...item,
      thumbnailUrl: item.thumbnailUrl || item.imageUrl,
      imageCount: item.imageCount || 1,
      subject: item.subjectName || item.subject,
      knowledgePoint: item.knowledgePoint || null,
      description: item.description || null,
      grade: item.gradeName || item.grade,
      errorType: item.errorTypeName || null,
      type: 'mistake',
      status: item.status === 1 ? 'completed' : 'completed',
      failReason: null,
      homeworkInfo: null,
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

// 模拟数据用于演示新界面
const getMockRecords = () => {
  return [
    {
      id: '1',
      type: 'mistake',
      status: 'completed',
      subject: '数学',
      knowledgePoint: '一元二次方程',
      description: '判别式计算错误',
      thumbnailUrl: '',
      imageCount: 2,
      createdAt: new Date(Date.now() - 3600000).toISOString(),
      grade: '初三',
    },
    {
      id: '2',
      type: 'homework',
      status: 'completed',
      subject: '语文',
      knowledgePoint: '古诗词默写',
      description: '《静夜思》默写练习',
      thumbnailUrl: '',
      imageCount: 1,
      createdAt: new Date(Date.now() - 86400000).toISOString(),
      grade: '初二',
      homeworkInfo: {
        score: 85,
        teacherComment: '字迹工整，但有一处错别字需要注意',
        correctedAt: new Date(Date.now() - 3600000).toISOString(),
      },
    },
    {
      id: '3',
      type: 'mistake',
      status: 'processing',
      subject: '英语',
      knowledgePoint: '',
      description: '',
      thumbnailUrl: '',
      imageCount: 1,
      createdAt: new Date(Date.now() - 1800000).toISOString(),
      grade: '高一',
    },
    {
      id: '4',
      type: 'homework',
      status: 'failed',
      subject: '物理',
      knowledgePoint: '',
      description: '',
      thumbnailUrl: '',
      imageCount: 1,
      createdAt: new Date(Date.now() - 172800000).toISOString(),
      grade: '高二',
      failReason: '图片模糊，请重新拍摄',
    },
    {
      id: '5',
      type: 'mistake',
      status: 'completed',
      subject: '化学',
      knowledgePoint: '氧化还原反应',
      description: '电子转移方向判断错误',
      thumbnailUrl: '',
      imageCount: 1,
      createdAt: new Date(Date.now() - 259200000).toISOString(),
      grade: '高一',
    },
    {
      id: '6',
      type: 'homework',
      status: 'completed',
      subject: '数学',
      knowledgePoint: '函数与导数',
      description: '课后习题第3章',
      thumbnailUrl: '',
      imageCount: 3,
      createdAt: new Date(Date.now() - 432000000).toISOString(),
      grade: '高三',
      homeworkInfo: {
        score: 92,
        teacherComment: '解题思路清晰，步骤完整',
        correctedAt: new Date(Date.now() - 86400000).toISOString(),
      },
    },
  ]
}

const confirmDelete = (item) => {
  deleteTarget.value = item
  showDeleteConfirm.value = true
}

const cancelDelete = () => {
  showDeleteConfirm.value = false
  deleteTarget.value = null
}

const executeDelete = async () => {
  if (!deleteTarget.value) return
  isDeleting.value = true
  try {
    const apiBase = activeCategory.value === 'pending' ? '/api/upload-record' : '/api/mistake'
    const response = await apiFetch(`${apiBase}/${deleteTarget.value.id}?studentId=${selectedStudent.value?.id || ''}`, {
      method: 'DELETE',
    })
    const result = await response.json()
    if (result.success) {
      recordList.value = recordList.value.filter(m => m.id !== deleteTarget.value.id)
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

const handleReupload = (item) => {
  reuploadTarget.value = item
  showReuploadDialog.value = true
}

const cancelReupload = () => {
  showReuploadDialog.value = false
  reuploadTarget.value = null
}

const triggerReuploadFileSelect = () => {
  reuploadInputRef.value?.click()
}

const handleReuploadFileChange = async (e) => {
  const file = e.target.files?.[0]
  if (!file || !reuploadTarget.value) return

  try {
    const formData = new FormData()
    formData.append('image', file)

    const response = await apiFetch(`/api/image/upload-part`, {
      method: 'POST',
      body: formData,
    })

    const partResult = await response.json()
    if (!partResult.partId) {
      showToast('图片上传失败', 'warning', 3000)
      return
    }

    const commitResponse = await apiFetch('/api/image/upload', {
      method: 'POST',
      body: JSON.stringify({
        studentId: selectedStudent.value?.id || '',
        partIds: [partResult.partId],
      }),
    })

    const result = await commitResponse.json()
    if (result.success) {
      const idx = recordList.value.findIndex(r => r.id === reuploadTarget.value.id)
      if (idx !== -1) {
        recordList.value[idx] = {
          ...recordList.value[idx],
          status: 'processing',
          failReason: null,
        }
      }
      showToast('重新上传成功，正在处理中', 'success', 3000)
    } else {
      showToast(result.message || '重新上传失败', 'warning', 3000)
    }
  } catch (error) {
    showToast('重新上传失败，请稍后重试', 'warning', 3000)
  }

  showReuploadDialog.value = false
  reuploadTarget.value = null
  e.target.value = ''
}

const openDetail = async (item) => {
  selectedRecord.value = item
  showDetail.value = true
  detailLoading.value = true
  detailData.value = null
  currentImageIndex.value = 0
  document.body.style.overflow = 'hidden'

  try {
    const params = new URLSearchParams()
    if (selectedStudent.value?.id) params.append('studentId', selectedStudent.value.id)

    let apiBase = '/api/mistake'
    if (item.type === 'upload') {
      apiBase = '/api/upload-record'
    }

    const response = await apiFetch(`${apiBase}/${item.id}?${params}`)
    const result = await response.json()
    if (result.success && result.data) {
      detailData.value = {
        ...result.data,
        subject: result.data.subjectName || result.data.subject,
        grade: result.data.gradeName || result.data.grade,
        errorType: result.data.errorTypeName || null,
        type: result.data.type || item.type || 'mistake',
        status: result.data.status || 'completed',
        homeworkInfo: result.data.homeworkInfo || null,
        imageUrls: result.data.imageUrls || (result.data.imageUrl ? [result.data.imageUrl] : []),
        thumbnailUrls: result.data.thumbnailUrls || (result.data.thumbnailUrl ? [result.data.thumbnailUrl] : []),
      }
    }
  } catch (error) {
  } finally {
    detailLoading.value = false
  }
}

const closeDetail = () => {
  showDetail.value = false
  selectedRecord.value = null
  detailData.value = null
  currentImageIndex.value = 0
  document.body.style.overflow = ''
}

const scrollThumbnailIntoView = (index) => {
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
  if (!displayImageUrls.value.length) return
  currentImageIndex.value = (currentImageIndex.value - 1 + displayImageUrls.value.length) % displayImageUrls.value.length
  scrollThumbnailIntoView(currentImageIndex.value)
}

const nextImage = () => {
  if (!displayImageUrls.value.length) return
  currentImageIndex.value = (currentImageIndex.value + 1) % displayImageUrls.value.length
  scrollThumbnailIntoView(currentImageIndex.value)
}

const openImagePreview = () => {
  const mediumUrls = displayImageUrls.value
  if (!mediumUrls.length) return
  previewImageUrls.value = mediumUrls
  showImagePreview.value = true

  const fullUrls = mediumUrls.map(url => url.replace(/size=medium/, 'size=full'))
  Promise.all(fullUrls.map(url => new Promise(resolve => {
    const img = new Image()
    img.onload = resolve
    img.onerror = resolve
    img.src = url
  }))).then(() => {
    previewImageUrls.value = fullUrls
  })
}

const getDetailStatusClass = () => {
  const record = displayData.value
  if (!record) return 'default'
  if (record.status === 'processing') return 'processing'
  if (record.status === 'failed') return 'failed'
  if (record.type === 'mistake') return 'mistake'
  if (record.type === 'homework') return 'homework'
  return 'default'
}

const getDetailStatusLabel = () => {
  const record = displayData.value
  if (!record) return ''
  const map = {
    processing: '待系统处理',
    completed: record.type === 'mistake' ? '错题' : record.type === 'upload' ? '已完成' : '作业',
    failed: '处理失败',
  }
  return map[record.status] || record.status
}

const getSubjectClass = (subject) => {
  const map = {
    '数学': 'math',
    '语文': 'chinese',
    '英语': 'english',
    '物理': 'physics',
    '化学': 'chemistry',
    '生物': 'biology',
    '历史': 'history',
    '地理': 'geography',
    '政治': 'politics',
  }
  return map[subject] || 'default'
}

const getScoreStatusClass = (score) => {
  if (score >= 90) return 'excellent'
  if (score >= 80) return 'good'
  if (score >= 60) return 'pass'
  return 'fail'
}

const getScoreStatusText = (score) => {
  if (score >= 90) return '优秀'
  if (score >= 80) return '良好'
  if (score >= 60) return '及格'
  return '不及格'
}

const getScoreRingOffset = (score) => {
  const circumference = 2 * Math.PI * 30
  const offset = circumference * (1 - score / 100)
  return offset
}

const formatTime = (dateStr) => {
  if (!dateStr) return ''
  const date = new Date(dateStr)
  const now = new Date()
  const diff = now - date
  const day = 24 * 60 * 60 * 1000
  if (diff < day) return '今天'
  if (diff < 2 * day) return '昨天'
  if (diff < 7 * day) return `${Math.floor(diff / day)}天前`
  return date.toLocaleDateString('zh-CN', { month: 'short', day: 'numeric' })
}

const formatDateTime = (dateStr) => {
  if (!dateStr) return ''
  const date = new Date(dateStr)
  return date.toLocaleDateString('zh-CN', {
    month: 'short',
    day: 'numeric',
    hour: '2-digit',
    minute: '2-digit',
  })
}

const getDetailTitle = () => {
  const record = displayData.value
  if (!record) return ''
  if (record.status === 'processing') return '图片处理中'
  if (record.status === 'failed') return record.failReason || '处理失败'
  if (record.type === 'upload') return '上传记录'
  return record.knowledgePoint || '未识别知识点'
}

const getDetailDesc = () => {
  const record = displayData.value
  if (!record) return ''
  if (record.status === 'processing') return '图片正在处理，请稍后查看结果'
  if (record.status === 'failed') return '图片质量不佳或无法识别，建议重新上传'
  return record.description || '暂无描述'
}

const deleteSingleImage = (imageIndex) => {
  const record = detailData.value || selectedRecord.value
  if (!record) return

  const totalImages = displayImageUrls.value.length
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

  isDeletingImage.value = true

  try {
    const params = new URLSearchParams()
    if (selectedStudent.value?.id) params.append('studentId', selectedStudent.value.id)

    const response = await apiFetch(
      `/api/upload-record/${record.id}/image/${imageIndex}?${params}`,
      { method: 'DELETE' }
    )
    const result = await response.json()

    if (result.success) {
      showImageDeleteConfirm.value = false
      deleteImageIndex.value = -1
      deleteImageMessage.value = ''

      if (result.recordDeleted) {
        closeDetail()
        recordList.value = recordList.value.filter(r => r.id !== record.id)
        totalCount.value = Math.max(0, totalCount.value - 1)
        showToast('已删除', 'success', 2000)
      } else {
        if (detailData.value) {
          const newImageUrls = [...detailData.value.imageUrls]
          const newThumbnailUrls = [...detailData.value.thumbnailUrls]
          newImageUrls.splice(imageIndex, 1)
          newThumbnailUrls.splice(imageIndex, 1)
          detailData.value = {
            ...detailData.value,
            imageUrls: newImageUrls,
            thumbnailUrls: newThumbnailUrls,
            imageCount: newImageUrls.length,
          }
        }
        if (currentImageIndex.value >= displayImageUrls.value.length) {
          currentImageIndex.value = Math.max(0, displayImageUrls.value.length - 1)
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

const printPdf = () => {
  const record = detailData.value || selectedRecord.value
  if (!record?.pdfUrl) return
  const printWindow = window.open(record.pdfUrl, '_blank')
  if (printWindow) {
    printWindow.addEventListener('load', () => {
      printWindow.print()
    })
  }
}

const openPdfNewTab = () => {
  const record = detailData.value || selectedRecord.value
  if (!record?.pdfUrl) return
  window.open(record.pdfUrl, '_blank')
}

const markTaskComplete = () => {
  const record = detailData.value || selectedRecord.value
  if (!record) return
  const listIdx = recordList.value.findIndex(r => r.id === record.id)
  if (listIdx !== -1) {
    recordList.value[listIdx] = {
      ...recordList.value[listIdx],
      status: 'completed',
      completedAt: new Date().toISOString(),
    }
  }
  if (detailData.value) {
    detailData.value = { ...detailData.value, status: 'completed', completedAt: new Date().toISOString() }
  }
  showToast('已标记完成', 'success', 2000)
}

const handleDetailDelete = () => {
  const record = detailData.value || selectedRecord.value
  if (!record) return
  closeDetail()
  confirmDelete(record)
}
</script>

<style scoped>
.record-list-wrapper {
  width: min(720px, 92vw);
  display: flex;
  flex-direction: column;
  gap: 16px;
}

/* 工具栏 */
.list-toolbar {
  display: flex;
  flex-direction: column;
  gap: 12px;
}

.search-box {
  position: relative;
  display: flex;
  align-items: center;
}

.search-icon {
  position: absolute;
  left: 14px;
  color: #a8a29e;
  pointer-events: none;
  transition: all 0.3s ease;
}

.search-box:focus-within .search-icon {
  color: #78716c;
  transform: scale(1.1);
}

.search-input {
  width: 100%;
  height: 44px;
  padding: 0 40px;
  border: 1px solid #e7e5e4;
  border-radius: 12px;
  font-size: 14px;
  color: #44403c;
  background: #ffffff;
  transition: all 0.3s cubic-bezier(0.4, 0, 0.2, 1);
  outline: none;
}

.search-input:focus {
  border-color: #d6d3d1;
  box-shadow: 0 0 0 3px rgba(168, 162, 158, 0.08);
}

.search-input::placeholder {
  color: #a8a29e;
}

.search-clear {
  position: absolute;
  right: 10px;
  width: 24px;
  height: 24px;
  border: none;
  background: #f5f5f4;
  border-radius: 50%;
  cursor: pointer;
  display: flex;
  align-items: center;
  justify-content: center;
  color: #78716c;
  transition: all 0.2s ease;
}

.search-clear:hover {
  background: #e7e5e4;
  color: #57534e;
}

/* 分类筛选栏 */
.category-filter-bar {
  display: flex;
  gap: 8px;
  justify-content: center;
  padding: 2px;
}

.category-btn {
  display: flex;
  align-items: center;
  justify-content: center;
  gap: 6px;
  flex: none;
  min-width: 100px;
  padding: 10px 20px;
  border: 1.5px solid #e7e5e4;
  background: #ffffff;
  border-radius: 14px;
  font-size: 14px;
  font-weight: 500;
  color: #78716c;
  cursor: pointer;
  transition: all 0.3s cubic-bezier(0.4, 0, 0.2, 1);
  white-space: nowrap;
}

.category-btn:hover {
  border-color: #d6d3d1;
  background: #fafaf9;
  color: #57534e;
}

.category-btn.active {
  background: #44403c;
  color: #ffffff;
  border-color: #44403c;
  box-shadow: 0 2px 8px rgba(68, 64, 60, 0.15);
}

.category-icon {
  font-size: 15px;
  line-height: 1;
}

.category-label {
  font-size: 14px;
}

/* 统计 */
.list-stats {
  display: flex;
  align-items: center;
  gap: 8px;
  font-size: 13px;
  color: #a8a29e;
  padding: 8px 4px;
  border-bottom: 1px solid #f0f0ee;
  margin-bottom: 4px;
}

.list-stats strong {
  color: #44403c;
  font-weight: 600;
}

.stats-student {
  color: #78716c;
}

/* 列表容器 */
.record-list-container {
  display: flex;
  flex-direction: column;
  gap: 12px;
  max-height: none;
  overflow-y: visible;
  -webkit-overflow-scrolling: touch;
  padding-right: 4px;
}

/* 空状态 */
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
  background: #f5f5f4;
  display: flex;
  align-items: center;
  justify-content: center;
}

.empty-icon {
  width: 40px;
  height: 40px;
  stroke: #d6d3d1;
  stroke-linecap: round;
  stroke-linejoin: round;
}

.empty-title {
  font-size: 15px;
  color: #78716c;
  font-weight: 500;
}

.empty-desc {
  font-size: 13px;
  color: #a8a29e;
}

/* 加载状态 */
.loading-state {
  display: flex;
  flex-direction: column;
  align-items: center;
  justify-content: center;
  padding: 48px 20px;
  gap: 12px;
  color: #a8a29e;
  font-size: 13px;
}

.spinner {
  width: 24px;
  height: 24px;
  border: 2px solid #e7e5e4;
  border-top-color: #a8a29e;
  border-radius: 50%;
  animation: spin 0.8s linear infinite;
}

@keyframes spin {
  to { transform: rotate(360deg); }
}

/* 分页 */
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
  border: 1px solid #e7e5e4;
  background: #ffffff;
  border-radius: 12px;
  cursor: pointer;
  display: flex;
  align-items: center;
  justify-content: center;
  color: #57534e;
  transition: all 0.2s ease;
}

.page-btn:hover:not(:disabled) {
  border-color: #d6d3d1;
  background: #f5f5f4;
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
  border: 1px solid #e7e5e4;
  background: #ffffff;
  border-radius: 12px;
  cursor: pointer;
  font-size: 13px;
  color: #57534e;
  transition: all 0.2s ease;
  padding: 0 10px;
}

.page-number:hover {
  border-color: #d6d3d1;
  background: #f5f5f4;
}

.page-number.active {
  background: #44403c;
  color: #ffffff;
  border-color: #44403c;
}

/* 确认对话框 */
.confirm-overlay {
  position: fixed;
  inset: 0;
  background: rgba(68, 64, 60, 0.35);
  backdrop-filter: blur(12px);
  z-index: 50;
  display: flex;
  align-items: center;
  justify-content: center;
  padding: 20px;
}

.confirm-dialog {
  width: 100%;
  max-width: 320px;
  background: #ffffff;
  border-radius: 20px;
  padding: 28px;
  text-align: center;
  box-shadow: 0 20px 48px -10px rgba(68, 64, 60, 0.1);
}

.confirm-dialog.reupload-dialog {
  max-width: 340px;
}

.confirm-icon {
  width: 48px;
  height: 48px;
  border-radius: 50%;
  display: flex;
  align-items: center;
  justify-content: center;
  margin: 0 auto 16px;
}

.confirm-icon.warning {
  background: #fffbeb;
  color: #92400e;
}

.confirm-icon.info {
  background: #eff6ff;
  color: #1d4ed8;
}

.confirm-title {
  font-size: 17px;
  font-weight: 600;
  color: #44403c;
  margin-bottom: 8px;
}

.confirm-desc {
  font-size: 13px;
  color: #78716c;
  margin-bottom: 24px;
  line-height: 1.5;
}

.confirm-actions {
  display: flex;
  gap: 10px;
}

.btn-cancel,
.btn-confirm,
.btn-primary {
  flex: 1;
  height: 44px;
  border-radius: 12px;
  font-size: 14px;
  font-weight: 500;
  cursor: pointer;
  transition: all 0.3s cubic-bezier(0.4, 0, 0.2, 1);
  border: none;
  display: flex;
  align-items: center;
  justify-content: center;
  gap: 6px;
}

.btn-cancel {
  background: #f5f5f4;
  color: #57534e;
}

.btn-cancel:hover {
  background: #e7e5e4;
}

.btn-confirm {
  background: #fef2f2;
  color: #dc2626;
}

.btn-confirm:hover:not(:disabled) {
  background: #fee2e2;
}

.btn-confirm:disabled {
  opacity: 0.6;
  cursor: not-allowed;
}

.btn-primary {
  background: #44403c;
  color: #ffffff;
}

.btn-primary:hover {
  background: #57534e;
  transform: translateY(-1px);
  box-shadow: 0 8px 20px -5px rgba(68, 64, 60, 0.2);
}

.file-input {
  display: none;
}

/* 详情弹窗 */
.detail-overlay {
  position: fixed;
  inset: 0;
  background: rgba(68, 64, 60, 0.35);
  backdrop-filter: blur(12px);
  z-index: 50;
  display: flex;
  align-items: flex-end;
  justify-content: center;
}

@media (min-width: 768px) {
  .detail-overlay {
    align-items: center;
    padding: 24px;
  }
}

.detail-drawer {
  width: 100%;
  max-width: 520px;
  max-height: 85vh;
  background: #ffffff;
  border-radius: 24px 24px 0 0;
  padding: 20px;
  position: relative;
  overflow-y: auto;
  -webkit-overflow-scrolling: touch;
  padding-bottom: max(20px, env(safe-area-inset-bottom));
}

.detail-drawer::before {
  content: '';
  display: block;
  width: 40px;
  height: 4px;
  background: #e7e5e4;
  border-radius: 100px;
  margin: 0 auto 16px;
}

@media (min-width: 768px) {
  .detail-drawer {
    border-radius: 20px;
    max-height: 90vh;
  }
  .detail-drawer::before {
    display: none;
  }
}

@media (min-width: 1024px) {
  .detail-drawer {
    max-width: 1100px;
    padding: 0;
    overflow: hidden;
  }
}

.detail-close {
  position: absolute;
  top: 20px;
  right: 20px;
  width: 36px;
  height: 36px;
  border: none;
  background: rgba(255, 255, 255, 0.9);
  backdrop-filter: blur(12px);
  border-radius: 50%;
  cursor: pointer;
  display: flex;
  align-items: center;
  justify-content: center;
  color: #78716c;
  transition: all 0.2s ease;
  z-index: 10;
  box-shadow: 0 2px 8px rgba(0, 0, 0, 0.08);
}

.detail-close:hover {
  background: #ffffff;
  transform: scale(1.05);
}

@media (max-width: 767px) {
  .detail-close {
    top: 12px;
    right: 12px;
    width: 32px;
    height: 32px;
  }
}

@media (min-width: 1024px) {
  .detail-close {
    top: 20px;
    right: 20px;
    width: 36px;
    height: 36px;
    background: rgba(255, 255, 255, 0.9);
    box-shadow: 0 2px 8px rgba(0, 0, 0, 0.1);
  }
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
  background: linear-gradient(180deg, #fafaf9 0%, #f5f5f4 100%);
  border-radius: 16px;
  padding: 16px;
  margin-bottom: 16px;
}

@media (min-width: 1024px) {
  .detail-image-section {
    flex: 1.4;
    background: #fafaf9;
    justify-content: center;
    padding: 32px;
    min-height: 0;
    margin-bottom: 0;
    border-radius: 0;
  }
}

.detail-image-wrapper {
  width: 100%;
  border-radius: 16px;
  overflow: hidden;
  background: #f5f5f4;
  margin-bottom: 16px;
  position: relative;
}

@media (min-width: 1024px) {
  .detail-image-wrapper {
    border-radius: 20px;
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
  transition: transform 0.3s ease;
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
  right: 12px;
  width: 32px;
  height: 32px;
  border-radius: 50%;
  background: rgba(220, 38, 38, 0.85);
  backdrop-filter: blur(6px);
  border: 1.5px solid rgba(255, 255, 255, 0.3);
  color: #ffffff;
  cursor: pointer;
  display: flex;
  align-items: center;
  justify-content: center;
  opacity: 0;
  transition: all 0.2s ease;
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
  background: rgba(185, 28, 28, 0.95);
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
  background: rgba(68, 64, 60, 0.7);
  backdrop-filter: blur(8px);
  border-radius: 100px;
}

.nav-btn {
  width: 32px;
  height: 32px;
  border: none;
  background: rgba(255, 255, 255, 0.2);
  border-radius: 50%;
  cursor: pointer;
  display: flex;
  align-items: center;
  justify-content: center;
  color: #ffffff;
  transition: all 0.2s ease;
}

.nav-btn:hover {
  background: rgba(255, 255, 255, 0.35);
}

.image-counter {
  font-size: 13px;
  color: #ffffff;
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
  background: rgba(68, 64, 60, 0.75);
  backdrop-filter: blur(6px);
  border: 1.5px solid rgba(255, 255, 255, 0.3);
  color: #ffffff;
  cursor: pointer;
  display: flex;
  align-items: center;
  justify-content: center;
  opacity: 0;
  transition: all 0.2s ease;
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
  background: rgba(87, 83, 78, 0.9);
  transform: scale(1.1);
}

/* 移动端：删除按钮移到左上角 */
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
  border-radius: 12px;
  flex-shrink: 0;
  cursor: pointer;
  border: 2px solid transparent;
  transition: all 0.2s ease;
  opacity: 0.6;
}

.thumbnail-item:hover {
  opacity: 0.85;
}

.thumbnail-item.active {
  border-color: #44403c;
  opacity: 1;
  box-shadow: 0 0 0 3px rgba(68, 64, 60, 0.1);
}

.thumbnail-item img {
  width: 100%;
  height: 100%;
  object-fit: cover;
  border-radius: inherit;
}

.thumbnail-delete-btn {
  position: absolute;
  top: -5px;
  right: -5px;
  width: 18px;
  height: 18px;
  border-radius: 50%;
  background: #dc2626;
  border: 1.5px solid #ffffff;
  color: #ffffff;
  cursor: pointer;
  display: flex;
  align-items: center;
  justify-content: center;
  opacity: 0;
  transition: all 0.2s ease;
  z-index: 2;
  box-shadow: 0 1px 4px rgba(0, 0, 0, 0.2);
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
  background: #b91c1c;
  transform: scale(1.15);
}

.detail-loading {
  display: flex;
  flex-direction: column;
  align-items: center;
  justify-content: center;
  padding: 48px 20px;
  gap: 12px;
  color: #a8a29e;
  font-size: 13px;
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
  background: #fafaf9;
  border-radius: 10px;
}

@media (min-width: 1024px) {
  .detail-meta-item {
    padding: 12px 14px;
    border-radius: 12px;
  }
}

.detail-meta-label {
  font-size: 11px;
  color: #a8a29e;
  font-weight: 500;
}

.detail-meta-value {
  font-size: 13px;
  color: #44403c;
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

.detail-status-tag.processing {
  background: #f3f4f6;
  color: #6b7280;
}

.detail-status-tag.mistake {
  background: #f0fdf4;
  color: #15803d;
}

.detail-status-tag.homework {
  background: #eff6ff;
  color: #1d4ed8;
}

.detail-status-tag.failed {
  background: #fef2f2;
  color: #dc2626;
}

.detail-status-tag.default {
  background: #f5f5f4;
  color: #57534e;
}

.detail-subject {
  display: inline-block;
  padding: 4px 12px;
  border-radius: 10px;
  font-size: 13px;
  font-weight: 500;
}

.detail-subject.math { background: #eff6ff; color: #1d4ed8; }
.detail-subject.chinese { background: #fefce8; color: #a16207; }
.detail-subject.english { background: #f0fdf4; color: #15803d; }
.detail-subject.physics { background: #fff7ed; color: #c2410c; }
.detail-subject.chemistry { background: #fdf4ff; color: #a21caf; }
.detail-subject.biology { background: #ecfdf5; color: #047857; }
.detail-subject.history { background: #fff1f2; color: #be123c; }
.detail-subject.geography { background: #f0f9ff; color: #0369a1; }
.detail-subject.politics { background: #faf5ff; color: #7c3aed; }
.detail-subject.default { background: #f5f5f4; color: #57534e; }

.detail-time {
  font-size: 13px;
  color: #a8a29e;
}

@media (min-width: 1024px) {
  .detail-time {
    font-size: 14px;
  }
}

.detail-comments {
  font-size: 14px;
  color: #57534e;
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

/* 作业详情 */
.homework-detail {
  display: flex;
  flex-direction: column;
  gap: 16px;
  margin-bottom: 16px;
  padding: 16px;
  background: #fafaf9;
  border-radius: 16px;
  border: 1px solid #e7e5e4;
}

@media (min-width: 1024px) {
  .homework-detail {
    margin-bottom: 24px;
    padding: 20px;
  }
}

.homework-score-section {
  display: flex;
  align-items: center;
  gap: 16px;
}

.score-ring {
  width: 72px;
  height: 72px;
  position: relative;
  flex-shrink: 0;
}

.score-ring svg {
  transform: rotate(-90deg);
}

.score-ring-bg {
  fill: none;
  stroke: #e7e5e4;
  stroke-width: 5;
}

.score-ring-fill {
  fill: none;
  stroke: #22c55e;
  stroke-width: 5;
  stroke-linecap: round;
  transition: stroke-dashoffset 0.8s ease;
}

.score-value-absolute {
  position: absolute;
  inset: 0;
  display: flex;
  flex-direction: column;
  align-items: center;
  justify-content: center;
}

.score-value {
  font-size: 20px;
  font-weight: 700;
  color: #15803d;
  line-height: 1;
}

.score-label {
  font-size: 10px;
  color: #22c55e;
  font-weight: 500;
  margin-top: 2px;
}

.score-info {
  display: flex;
  flex-direction: column;
  gap: 4px;
}

.score-status {
  font-size: 14px;
  font-weight: 600;
}

.score-status.excellent { color: #15803d; }
.score-status.good { color: #1d4ed8; }
.score-status.pass { color: #a16207; }
.score-status.fail { color: #dc2626; }

.corrected-time {
  font-size: 12px;
  color: #a8a29e;
}

.teacher-comment {
  display: flex;
  flex-direction: column;
  gap: 8px;
}

.comment-label {
  display: flex;
  align-items: center;
  gap: 6px;
  font-size: 13px;
  font-weight: 600;
  color: #44403c;
}

.comment-label svg {
  color: #a8a29e;
}

.comment-text {
  font-size: 14px;
  color: #57534e;
  line-height: 1.6;
  padding: 12px;
  background: #ffffff;
  border-radius: 12px;
  border: 1px solid #e7e5e4;
}

.detail-tags {
  display: flex;
  gap: 8px;
  flex-wrap: wrap;
}

.detail-tags .tag {
  padding: 4px 12px;
  background: #f5f5f4;
  border-radius: 8px;
  font-size: 12px;
  color: #78716c;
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
  border-top: 1px solid #f5f5f4;
}

.detail-delete-btn {
  display: inline-flex;
  align-items: center;
  gap: 6px;
  padding: 8px 16px;
  background: #fef2f2;
  color: #dc2626;
  border: 1px solid #fecaca;
  border-radius: 10px;
  font-size: 13px;
  font-weight: 500;
  cursor: pointer;
  transition: all 0.2s ease;
}

.detail-delete-btn:hover {
  background: #fee2e2;
  border-color: #fca5a5;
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
  background: linear-gradient(135deg, #eff6ff 0%, #dbeafe 100%);
  border: 1px solid #bfdbfe;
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
  border: 1px solid #e7e5e4;
  background: #f5f5f4;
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
  border-radius: 12px;
  font-size: 14px;
  font-weight: 500;
  cursor: pointer;
  transition: all 0.2s ease;
  border: none;
}

.task-action-btn.print {
  background: #44403c;
  color: #ffffff;
}

.task-action-btn.print:hover {
  background: #57534e;
  transform: translateY(-1px);
  box-shadow: 0 4px 12px rgba(68, 64, 60, 0.2);
}

.task-action-btn.open {
  background: #f5f5f4;
  color: #57534e;
  border: 1px solid #e7e5e4;
}

.task-action-btn.open:hover {
  background: #e7e5e4;
}

.task-action-btn.complete {
  background: #f0fdf4;
  color: #15803d;
  border: 1px solid #bbf7d0;
}

.task-action-btn.complete:hover {
  background: #dcfce7;
  border-color: #86efac;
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

/* 列表动画 */
.list-enter-active,
.list-leave-active {
  transition: all 0.3s cubic-bezier(0.4, 0, 0.2, 1);
}

.list-enter-from {
  opacity: 0;
  transform: translateY(12px);
}

.list-leave-to {
  opacity: 0;
  transform: translateX(-20px);
}

/* 弹窗动画 */
.modal-enter-active .confirm-overlay,
.modal-enter-active .detail-overlay {
  animation: overlayFadeIn 0.4s cubic-bezier(0.4, 0, 0.2, 1) forwards;
}

.modal-leave-active .confirm-overlay,
.modal-leave-active .detail-overlay {
  animation: overlayFadeOut 0.4s cubic-bezier(0.4, 0, 0.2, 1) forwards;
}

.modal-enter-active .confirm-dialog {
  animation: dialogScaleIn 0.4s cubic-bezier(0.4, 0, 0.2, 1) forwards;
}

.modal-leave-active .confirm-dialog {
  animation: dialogScaleOut 0.3s cubic-bezier(0.4, 0, 0.2, 1) forwards;
}

.modal-enter-active .detail-drawer {
  animation: drawerSlideIn 0.5s cubic-bezier(0.4, 0, 0.2, 1) forwards;
}

.modal-leave-active .detail-drawer {
  animation: drawerSlideOut 0.4s cubic-bezier(0.4, 0, 0.2, 1) forwards;
}

@media (min-width: 768px) {
  .modal-enter-active .detail-drawer {
    animation: drawerScaleIn 0.5s cubic-bezier(0.4, 0, 0.2, 1) forwards;
  }
  .modal-leave-active .detail-drawer {
    animation: drawerScaleOut 0.4s cubic-bezier(0.4, 0, 0.2, 1) forwards;
  }
}

@keyframes overlayFadeIn {
  from { opacity: 0; }
  to { opacity: 1; }
}

@keyframes overlayFadeOut {
  from { opacity: 1; }
  to { opacity: 0; }
}

@keyframes dialogScaleIn {
  from { transform: scale(0.9); opacity: 0; }
  to { transform: scale(1); opacity: 1; }
}

@keyframes dialogScaleOut {
  from { transform: scale(1); opacity: 1; }
  to { transform: scale(0.9); opacity: 0; }
}

@keyframes drawerSlideIn {
  from { transform: translateY(100%); }
  to { transform: translateY(0); }
}

@keyframes drawerSlideOut {
  from { transform: translateY(0); }
  to { transform: translateY(100%); }
}

@keyframes drawerScaleIn {
  from { transform: scale(0.9) translateY(20px); opacity: 0; }
  to { transform: scale(1) translateY(0); opacity: 1; }
}

@keyframes drawerScaleOut {
  from { transform: scale(1) translateY(0); opacity: 1; }
  to { transform: scale(0.9) translateY(20px); opacity: 0; }
}

/* Toast */
.toast-message {
  position: fixed;
  top: 20px;
  left: 50%;
  transform: translateX(-50%);
  display: flex;
  align-items: center;
  gap: 10px;
  padding: 12px 20px;
  border-radius: 12px;
  font-size: 13px;
  font-weight: 500;
  z-index: 1000;
  box-shadow: 0 8px 24px -6px rgba(0, 0, 0, 0.12);
  max-width: 90vw;
  white-space: nowrap;
}

.toast-message.warning {
  background: #fffbeb;
  color: #92400e;
  border: 1px solid #fde68a;
}

.toast-message.success {
  background: #f0fdf4;
  color: #166534;
  border: 1px solid #86efac;
}

.toast-message.info {
  background: #f5f5f4;
  color: #44403c;
  border: 1px solid #e7e5e4;
}

.toast-enter-active {
  animation: toastIn 0.4s cubic-bezier(0.4, 0, 0.2, 1) forwards;
}

.toast-leave-active {
  animation: toastOut 0.3s cubic-bezier(0.4, 0, 0.2, 1) forwards;
}

@keyframes toastIn {
  from {
    opacity: 0;
    transform: translateX(-50%) translateY(-20px);
  }
  to {
    opacity: 1;
    transform: translateX(-50%) translateY(0);
  }
}

@keyframes toastOut {
  from {
    opacity: 1;
    transform: translateX(-50%) translateY(0);
  }
  to {
    opacity: 0;
    transform: translateX(-50%) translateY(-20px);
  }
}
</style>
