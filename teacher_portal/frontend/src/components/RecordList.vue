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

    <div class="list-stats">
      <span class="stats-total">共 <strong>{{ totalCount }}</strong> 条错题</span>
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
          <p class="empty-title">暂无错题记录</p>
        </div>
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
            @view-detail="openDetail"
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

    <RecordDetail
      :visible="showDetail"
      :record="selectedRecord"
      :detail-data="detailData"
      :loading="detailLoading"
      @close="closeDetail"
      @refresh="handleRefresh"
    />
  </div>
</template>

<script setup lang="ts">
import { ref, computed, watch, onMounted } from 'vue'
import { useAuth } from '@/composables/useAuth'
import type { RecordItem } from '@/types'
import RecordCard from './RecordCard.vue'
import RecordDetail from './RecordDetail.vue'

const { selectedStudent, apiFetch } = useAuth()

const recordList = ref<RecordItem[]>([])
const isLoading = ref(false)
const totalCount = ref(0)
const currentPage = ref(1)
const pageSize = ref(10)
const totalPages = ref(0)

const searchKeyword = ref('')

const showDetail = ref(false)
const selectedRecord = ref<RecordItem | null>(null)
const detailLoading = ref(false)
const detailData = ref<RecordItem | null>(null)

onMounted(() => {
  loadRecords()
})

let searchTimer: ReturnType<typeof setTimeout> | null = null

watch(selectedStudent, () => {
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

  const response = await apiFetch(`/api/mistake/list?${params}`)
  const result = await response.json()

  if (result.success) {
    recordList.value = (result.data || []).map((item: RecordItem) => ({
      ...item,
      thumbnailUrl: item.thumbnailUrl || item.imageUrl,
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

const openDetail = async (item: RecordItem) => {
  selectedRecord.value = item
  showDetail.value = true
  detailLoading.value = true
  detailData.value = null

  try {
    const params = new URLSearchParams()
    if (selectedStudent.value?.id) params.append('studentId', selectedStudent.value.id)

    const response = await apiFetch(`/api/mistake/${item.id}?${params}`)
    const result = await response.json()
    if (result.success && result.data) {
      detailData.value = {
        ...result.data,
        subject: result.data.subjectName || result.data.subject,
        gradeName: result.data.gradeName || result.data.grade,
        errorTypeName: result.data.errorTypeName || null,
        type: 'mistake',
        status: String(result.data.status),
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
}

const handleRefresh = () => {
  loadRecords()
  if (selectedRecord.value) {
    openDetail(selectedRecord.value)
  }
}

watch(showDetail, (newVal) => {
  if (!newVal) {
    selectedRecord.value = null
    detailData.value = null
  }
})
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
  font-size: 16px;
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
  width: 28px;
  height: 28px;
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

.record-list-container {
  display: flex;
  flex-direction: column;
  gap: 12px;
  max-height: none;
  overflow-y: visible;
  -webkit-overflow-scrolling: touch;
  padding-right: 4px;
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
  border: 1px solid #e7e5e4;
  background: #ffffff;
  border-radius: 12px;
  cursor: pointer;
  color: #57534e;
  font-size: 14px;
  font-weight: 500;
  transition: all 0.2s ease;
  -webkit-tap-highlight-color: transparent;
}

.page-btn:hover:not(:disabled) {
  border-color: #d6d3d1;
  background: #f5f5f4;
}

.page-btn:active:not(:disabled) {
  transform: scale(0.97);
  transition-duration: 0.1s;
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
  color: #a8a29e;
  min-width: 56px;
  justify-content: center;
}

.page-current {
  color: #44403c;
  font-weight: 600;
}

.page-separator {
  margin: 0 2px;
}

.page-total {
  color: #78716c;
}

.list-items-wrapper {
  display: flex;
  flex-direction: column;
  gap: 12px;
}

.list-enter-active,
.list-leave-active {
  transition: all 0.35s cubic-bezier(0.4, 0, 0.2, 1);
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
  transition: transform 0.4s cubic-bezier(0.4, 0, 0.2, 1);
}

.list-enter-active .record-card {
  animation: cardStaggerIn 0.4s cubic-bezier(0.4, 0, 0.2, 1) both;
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
  transition: all 0.35s cubic-bezier(0.4, 0, 0.2, 1);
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
