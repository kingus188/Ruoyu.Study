<template>
  <div class="mistake-list-wrapper">
    <!-- 头部工具栏 -->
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

      <div class="filter-bar">
        <div class="filter-group">
          <select v-model="filterSubject" class="filter-select" @change="handleFilterChange">
            <option value="">全部学科</option>
            <option v-for="sub in subjectOptions" :key="sub" :value="sub">{{ sub }}</option>
          </select>
        </div>
        <div class="filter-group">
          <select v-model="filterGrade" class="filter-select" @change="handleFilterChange">
            <option value="">全部年级</option>
            <option v-for="g in gradeOptions" :key="g" :value="g">{{ g }}</option>
          </select>
        </div>
        <div class="filter-group">
          <select v-model="sortBy" class="filter-select" @change="handleFilterChange">
            <option value="newest">最新上传</option>
            <option value="oldest">最早上传</option>
          </select>
        </div>
      </div>
    </div>

    <!-- 统计信息 -->
    <div class="list-stats">
      <span class="stats-total">共 <strong>{{ totalCount }}</strong> 道错题</span>
      <span v-if="selectedStudent" class="stats-student">· {{ selectedStudent.name }}</span>
    </div>

    <!-- 错题列表 -->
    <div class="mistake-list-container">
      <TransitionGroup name="list">
        <div
          v-for="item in mistakeList"
          :key="item.id"
          class="mistake-card"
          @click="openDetail(item)"
        >
          <div class="card-image">
            <img :src="item.thumbnailUrl" alt="错题图片" loading="lazy" />
            <div class="image-count" v-if="item.imageCount > 1">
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
              <div class="subject-tag" :class="getSubjectClass(item.subject)">{{ item.subject }}</div>
              <span class="upload-time">{{ formatTime(item.createdAt) }}</span>
            </div>
            <div class="info-body">
              <h4 class="knowledge-point">{{ item.knowledgePoint || '未识别知识点' }}</h4>
              <p class="mistake-desc">{{ item.description || '暂无描述' }}</p>
            </div>
            <div class="info-footer">
              <div class="tags">
                <span v-if="item.grade" class="tag">{{ item.grade }}</span>
                <span v-if="item.errorType" class="tag">{{ item.errorType }}</span>
              </div>
              <button
                class="delete-btn"
                @click.stop="confirmDelete(item)"
                title="删除"
              >
                <svg width="14" height="14" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2">
                  <polyline points="3 6 5 6 21 6"/>
                  <path d="M19 6v14a2 2 0 0 1-2 2H7a2 2 0 0 1-2-2V6m3 0V4a2 2 0 0 1 2-2h4a2 2 0 0 1 2 2v2"/>
                </svg>
              </button>
            </div>
          </div>
        </div>
      </TransitionGroup>

      <!-- 空状态 -->
      <div v-if="mistakeList.length === 0 && !isLoading" class="empty-state">
        <svg class="empty-icon" viewBox="0 0 24 24" fill="none" stroke-width="1.5">
          <path d="M21 15v4a2 2 0 0 1-2 2H5a2 2 0 0 1-2-2v-4"/>
          <polyline points="17 8 12 3 7 8"/>
          <line x1="12" y1="3" x2="12" y2="15"/>
        </svg>
        <p class="empty-title">暂无错题记录</p>
        <p class="empty-desc">上传错题后，它们将显示在这里</p>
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

            <div v-else-if="detailData" class="detail-content">
              <div class="detail-main">
                <div class="detail-image-section" v-if="detailData.imageUrls && detailData.imageUrls.length > 0">
                  <div class="detail-image-wrapper" @click="openImagePreview">
                    <img :src="detailData.imageUrls[currentImageIndex]" alt="错题图片" loading="lazy" />
                    <div class="image-zoom-hint">
                      <svg width="14" height="14" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2">
                        <circle cx="11" cy="11" r="8"/>
                        <line x1="21" y1="21" x2="16.65" y2="16.65"/>
                        <line x1="11" y1="8" x2="11" y2="14"/>
                        <line x1="8" y1="11" x2="14" y2="11"/>
                      </svg>
                      <span>查看原图</span>
                    </div>
                    <div v-if="detailData.imageUrls.length > 1" class="image-nav-overlay" @click.stop>
                      <button class="nav-btn prev" @click="prevImage">
                        <svg width="20" height="20" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2">
                          <polyline points="15 18 9 12 15 6"/>
                        </svg>
                      </button>
                      <span class="image-counter">{{ currentImageIndex + 1 }} / {{ detailData.imageUrls.length }}</span>
                      <button class="nav-btn next" @click="nextImage">
                        <svg width="20" height="20" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2">
                          <polyline points="9 18 15 12 9 6"/>
                        </svg>
                      </button>
                    </div>
                  </div>

                  <div v-if="detailData.thumbnailUrls && detailData.thumbnailUrls.length > 1" class="thumbnail-strip">
                    <div
                      v-for="(thumb, idx) in detailData.thumbnailUrls"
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
                    <span class="detail-subject" :class="getSubjectClass(detailData.subject)">
                      {{ detailData.subject }}
                    </span>
                    <span class="detail-time">{{ formatTime(detailData.createdAt) }}</span>
                  </div>
                  <h3 class="detail-knowledge">{{ detailData.knowledgePoint || '未识别知识点' }}</h3>
                  <p class="detail-desc">{{ detailData.description || '暂无描述' }}</p>
                  <div class="detail-tags">
                    <span v-if="detailData.grade" class="tag">{{ detailData.grade }}</span>
                    <span v-if="detailData.errorType" class="tag">{{ detailData.errorType }}</span>
                    <span v-if="detailData.statusName" class="tag">{{ detailData.statusName }}</span>
                  </div>
                </div>
              </div>
            </div>

            <div v-else class="detail-fallback">
              <div class="detail-main">
                <div class="detail-image-section" v-if="selectedMistake?.imageUrl">
                  <div class="detail-image-wrapper" @click="openImagePreview">
                    <img :src="selectedMistake.imageUrl" alt="错题大图" />
                    <div class="image-zoom-hint">
                      <svg width="14" height="14" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2">
                        <circle cx="11" cy="11" r="8"/>
                        <line x1="21" y1="21" x2="16.65" y2="16.65"/>
                        <line x1="11" y1="8" x2="11" y2="14"/>
                        <line x1="8" y1="11" x2="14" y2="11"/>
                      </svg>
                      <span>查看原图</span>
                    </div>
                  </div>
                </div>
                <div class="detail-info">
                  <div class="detail-header">
                    <span class="detail-subject" :class="getSubjectClass(selectedMistake?.subject)">
                      {{ selectedMistake?.subject }}
                    </span>
                    <span class="detail-time">{{ formatTime(selectedMistake?.createdAt) }}</span>
                  </div>
                  <h3 class="detail-knowledge">{{ selectedMistake?.knowledgePoint || '未识别知识点' }}</h3>
                  <p class="detail-desc">{{ selectedMistake?.description || '暂无描述' }}</p>
                  <div class="detail-tags">
                    <span v-if="selectedMistake?.grade" class="tag">{{ selectedMistake.grade }}</span>
                    <span v-if="selectedMistake?.errorType" class="tag">{{ selectedMistake.errorType }}</span>
                  </div>
                </div>
              </div>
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
  </div>
</template>

<script setup>
import { ref, computed, watch, onMounted } from 'vue'
import { useAuth } from '@/composables/useAuth'
import ImagePreview from './ImagePreview.vue'

const { selectedStudent, apiFetch } = useAuth()

const mistakeList = ref([])
const isLoading = ref(false)
const isDeleting = ref(false)
const totalCount = ref(0)
const currentPage = ref(1)
const pageSize = ref(10)
const totalPages = ref(0)

const searchKeyword = ref('')
const filterSubject = ref('')
const filterGrade = ref('')
const sortBy = ref('newest')

const showDeleteConfirm = ref(false)
const deleteTarget = ref(null)
const showDetail = ref(false)
const selectedMistake = ref(null)
const detailLoading = ref(false)
const detailData = ref(null)
const currentImageIndex = ref(0)
const showImagePreview = ref(false)
const previewImageUrls = ref([])
const previewInitialIndex = ref(0)

const subjectOptions = ['数学', '语文', '英语', '物理', '化学', '生物', '历史', '地理', '政治']
const gradeOptions = ['一年级', '二年级', '三年级', '四年级', '五年级', '六年级', '初一', '初二', '初三', '高一', '高二', '高三']

let searchTimer = null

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

watch(selectedStudent, () => {
  currentPage.value = 1
  loadMistakes()
})

onMounted(() => {
  loadMistakes()
})

const handleSearchInput = () => {
  if (searchTimer) clearTimeout(searchTimer)
  searchTimer = setTimeout(() => {
    currentPage.value = 1
    loadMistakes()
  }, 400)
}

const clearSearch = () => {
  searchKeyword.value = ''
  currentPage.value = 1
  loadMistakes()
}

const handleFilterChange = () => {
  currentPage.value = 1
  loadMistakes()
}

const goToPage = (page) => {
  if (page < 1 || page > totalPages.value) return
  currentPage.value = page
  loadMistakes()
}

const loadMistakes = async () => {
  isLoading.value = true
  try {
    const params = new URLSearchParams({
      page: currentPage.value.toString(),
      pageSize: pageSize.value.toString(),
    })
    if (searchKeyword.value) params.append('keyword', searchKeyword.value)
    if (filterSubject.value) params.append('subject', filterSubject.value)
    if (filterGrade.value) params.append('grade', filterGrade.value)
    if (sortBy.value) params.append('sort', sortBy.value)
    if (selectedStudent.value?.id) params.append('studentId', selectedStudent.value.id)

    const response = await apiFetch(`/api/mistake/list?${params}`)
    const result = await response.json()

    if (result.success) {
      mistakeList.value = (result.data || []).map(item => ({
        ...item,
        thumbnailUrl: item.thumbnailUrl || item.imageUrl,
        imageCount: item.imageCount || 0,
        subject: item.subjectName || item.subject,
        knowledgePoint: item.knowledgePoint || null,
        description: item.description || null,
        grade: item.gradeName || item.grade,
        errorType: item.errorTypeName || null,
      }))
      totalCount.value = result.total || 0
      totalPages.value = result.totalPages || 0
    } else {
      mistakeList.value = []
      totalCount.value = 0
      totalPages.value = 0
    }
  } catch (error) {
    mistakeList.value = []
    totalCount.value = 0
    totalPages.value = 0
  } finally {
    isLoading.value = false
  }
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
    const response = await apiFetch(`/api/mistake/${deleteTarget.value.id}?studentId=${selectedStudent.value?.id || ''}`, {
      method: 'DELETE',
    })
    const result = await response.json()
    if (result.success) {
      mistakeList.value = mistakeList.value.filter(m => m.id !== deleteTarget.value.id)
      totalCount.value = Math.max(0, totalCount.value - 1)
      showDeleteConfirm.value = false
      deleteTarget.value = null
    }
  } catch (error) {
    console.error('Delete failed:', error)
  } finally {
    isDeleting.value = false
  }
}

const openDetail = async (item) => {
  selectedMistake.value = item
  showDetail.value = true
  detailLoading.value = true
  detailData.value = null
  currentImageIndex.value = 0
  document.body.style.overflow = 'hidden'

  try {
    const params = new URLSearchParams()
    if (selectedStudent.value?.id) params.append('studentId', selectedStudent.value.id)
    const response = await apiFetch(`/api/mistake/${item.id}?${params}`)
    const result = await response.json()
    if (result.success && result.data) {
      detailData.value = {
        ...result.data,
        subject: result.data.subjectName || result.data.subject,
        grade: result.data.gradeName || result.data.grade,
        errorType: result.data.errorTypeName || null,
      }
    }
  } catch (error) {
    console.error('Failed to load detail:', error)
  } finally {
    detailLoading.value = false
  }
}

const closeDetail = () => {
  showDetail.value = false
  selectedMistake.value = null
  detailData.value = null
  currentImageIndex.value = 0
  document.body.style.overflow = ''
}

const prevImage = () => {
  if (!detailData.value?.imageUrls) return
  currentImageIndex.value = (currentImageIndex.value - 1 + detailData.value.imageUrls.length) % detailData.value.imageUrls.length
}

const nextImage = () => {
  if (!detailData.value?.imageUrls) return
  currentImageIndex.value = (currentImageIndex.value + 1) % detailData.value.imageUrls.length
}

const openImagePreview = () => {
  const urls = detailData.value?.imageUrls
    || (selectedMistake.value?.imageUrl ? [selectedMistake.value.imageUrl] : [])
  if (!urls.length) return
  previewImageUrls.value = urls
  previewInitialIndex.value = currentImageIndex.value
  showImagePreview.value = true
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
</script>

<style scoped>
.mistake-list-wrapper {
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

.filter-bar {
  display: flex;
  gap: 10px;
  flex-wrap: wrap;
}

.filter-group {
  flex: 1;
  min-width: 100px;
}

.filter-select {
  width: 100%;
  height: 38px;
  padding: 0 12px;
  border: 1px solid #e7e5e4;
  border-radius: 10px;
  font-size: 13px;
  color: #57534e;
  background: #ffffff;
  cursor: pointer;
  outline: none;
  transition: all 0.3s ease;
  appearance: none;
  background-image: url("data:image/svg+xml,%3Csvg width='12' height='12' viewBox='0 0 24 24' fill='none' stroke='%23a8a29e' stroke-width='2'%3E%3Cpolyline points='6 9 12 15 18 9'/%3E%3C/svg%3E");
  background-repeat: no-repeat;
  background-position: right 10px center;
  padding-right: 30px;
}

.filter-select:focus {
  border-color: #d6d3d1;
  box-shadow: 0 0 0 3px rgba(168, 162, 158, 0.08);
}

/* 统计 */
.list-stats {
  display: flex;
  align-items: center;
  gap: 8px;
  font-size: 13px;
  color: #a8a29e;
  padding: 0 4px;
}

.list-stats strong {
  color: #44403c;
  font-weight: 600;
}

.stats-student {
  color: #78716c;
}

/* 列表容器 */
.mistake-list-container {
  display: flex;
  flex-direction: column;
  gap: 12px;
  max-height: none;
  overflow-y: visible;
  -webkit-overflow-scrolling: touch;
  padding-right: 4px;
}

/* 错题卡片 */
.mistake-card {
  display: flex;
  gap: 14px;
  padding: 14px;
  background: #ffffff;
  border: 1px solid #e7e5e4;
  border-radius: 16px;
  cursor: pointer;
  transition: all 0.3s cubic-bezier(0.4, 0, 0.2, 1);
}

.mistake-card:hover {
  border-color: #d6d3d1;
  transform: translateY(-2px);
  box-shadow: 0 8px 24px -6px rgba(68, 64, 60, 0.08);
}

.card-image {
  position: relative;
  width: 88px;
  height: 88px;
  border-radius: 12px;
  overflow: hidden;
  flex-shrink: 0;
  background: #f5f5f4;
}

.card-image img {
  width: 100%;
  height: 100%;
  object-fit: cover;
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
  justify-content: space-between;
}

.info-header {
  display: flex;
  align-items: center;
  justify-content: space-between;
  margin-bottom: 6px;
}

.subject-tag {
  display: inline-block;
  padding: 3px 10px;
  border-radius: 8px;
  font-size: 12px;
  font-weight: 500;
}

.subject-tag.math { background: #eff6ff; color: #1d4ed8; }
.subject-tag.chinese { background: #fefce8; color: #a16207; }
.subject-tag.english { background: #f0fdf4; color: #15803d; }
.subject-tag.physics { background: #fff7ed; color: #c2410c; }
.subject-tag.chemistry { background: #fdf4ff; color: #a21caf; }
.subject-tag.biology { background: #ecfdf5; color: #047857; }
.subject-tag.history { background: #fff1f2; color: #be123c; }
.subject-tag.geography { background: #f0f9ff; color: #0369a1; }
.subject-tag.politics { background: #faf5ff; color: #7c3aed; }
.subject-tag.default { background: #f5f5f4; color: #57534e; }

.upload-time {
  font-size: 12px;
  color: #a8a29e;
  flex-shrink: 0;
}

.info-body {
  flex: 1;
  min-width: 0;
}

.knowledge-point {
  font-size: 14px;
  font-weight: 600;
  color: #44403c;
  margin-bottom: 4px;
  white-space: nowrap;
  overflow: hidden;
  text-overflow: ellipsis;
}

.mistake-desc {
  font-size: 12px;
  color: #78716c;
  line-height: 1.5;
  display: -webkit-box;
  -webkit-line-clamp: 2;
  -webkit-box-orient: vertical;
  overflow: hidden;
}

.info-footer {
  display: flex;
  align-items: center;
  justify-content: space-between;
  margin-top: 8px;
}

.tags {
  display: flex;
  gap: 6px;
  flex-wrap: wrap;
}

.tag {
  padding: 2px 8px;
  background: #f5f5f4;
  border-radius: 6px;
  font-size: 11px;
  color: #78716c;
}

.delete-btn {
  width: 28px;
  height: 28px;
  border: none;
  background: transparent;
  border-radius: 50%;
  cursor: pointer;
  display: flex;
  align-items: center;
  justify-content: center;
  color: #a8a29e;
  transition: all 0.2s ease;
  opacity: 1;
}

.delete-btn:hover {
  background: #fef2f2;
  color: #dc2626;
}

/* PC端：hover时显示删除按钮，保持界面整洁 */
@media (hover: hover) {
  .delete-btn {
    opacity: 0;
  }

  .mistake-card:hover .delete-btn {
    opacity: 1;
  }
}

/* 空状态 */
.empty-state {
  display: flex;
  flex-direction: column;
  align-items: center;
  justify-content: center;
  padding: 48px 20px;
  gap: 16px;
}

.empty-icon {
  width: 48px;
  height: 48px;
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
  width: 36px;
  height: 36px;
  border: 1px solid #e7e5e4;
  background: #ffffff;
  border-radius: 10px;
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
  min-width: 36px;
  height: 36px;
  border: 1px solid #e7e5e4;
  background: #ffffff;
  border-radius: 10px;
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
.btn-confirm {
  flex: 1;
  height: 44px;
  border-radius: 12px;
  font-size: 14px;
  font-weight: 500;
  cursor: pointer;
  transition: all 0.3s cubic-bezier(0.4, 0, 0.2, 1);
  border: none;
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
}

@media (min-width: 768px) {
  .detail-drawer {
    border-radius: 20px;
    max-height: 90vh;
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
  top: 16px;
  right: 16px;
  width: 32px;
  height: 32px;
  border: none;
  background: #f5f5f4;
  border-radius: 50%;
  cursor: pointer;
  display: flex;
  align-items: center;
  justify-content: center;
  color: #78716c;
  transition: all 0.3s ease;
  z-index: 10;
}

.detail-close:hover {
  background: #e7e5e4;
  transform: rotate(90deg) scale(1.1);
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
}

@media (min-width: 1024px) {
  .detail-image-section {
    flex: 1.4;
    background: #fafaf9;
    justify-content: center;
    padding: 32px;
    min-height: 0;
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

.image-zoom-hint {
  position: absolute;
  bottom: 12px;
  right: 12px;
  display: flex;
  align-items: center;
  gap: 4px;
  padding: 5px 10px;
  background: rgba(68, 64, 60, 0.65);
  backdrop-filter: blur(8px);
  border-radius: 8px;
  color: #ffffff;
  font-size: 11px;
  font-weight: 500;
  opacity: 0;
  transition: opacity 0.3s ease;
  pointer-events: none;
}

.detail-image-wrapper:hover .image-zoom-hint {
  opacity: 1;
}

@media (hover: none) {
  .image-zoom-hint {
    opacity: 1;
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
  width: 56px;
  height: 56px;
  border-radius: 10px;
  overflow: hidden;
  flex-shrink: 0;
  cursor: pointer;
  border: 2px solid transparent;
  transition: all 0.2s ease;
  opacity: 0.6;
}

@media (min-width: 1024px) {
  .thumbnail-item {
    width: 64px;
    height: 64px;
    border-radius: 12px;
  }
}

.thumbnail-item:hover {
  opacity: 0.85;
}

.thumbnail-item.active {
  border-color: #44403c;
  opacity: 1;
}

.thumbnail-item img {
  width: 100%;
  height: 100%;
  object-fit: cover;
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

.detail-fallback .detail-image-wrapper,
.detail-fallback .detail-info {
  /* same styles as detail-content */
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
}

@media (min-width: 1024px) {
  .detail-header {
    margin-bottom: 20px;
  }
}

.detail-subject {
  display: inline-block;
  padding: 4px 12px;
  border-radius: 10px;
  font-size: 13px;
  font-weight: 500;
}

@media (min-width: 1024px) {
  .detail-subject {
    padding: 6px 16px;
    font-size: 14px;
    border-radius: 12px;
  }
}

.detail-time {
  font-size: 13px;
  color: #a8a29e;
}

@media (min-width: 1024px) {
  .detail-time {
    font-size: 14px;
  }
}

.detail-knowledge {
  font-size: 16px;
  font-weight: 600;
  color: #44403c;
  margin-bottom: 8px;
  line-height: 1.4;
}

@media (min-width: 1024px) {
  .detail-knowledge {
    font-size: 22px;
    margin-bottom: 16px;
    line-height: 1.35;
  }
}

.detail-desc {
  font-size: 14px;
  color: #78716c;
  line-height: 1.6;
  margin-bottom: 16px;
}

@media (min-width: 1024px) {
  .detail-desc {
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
</style>
