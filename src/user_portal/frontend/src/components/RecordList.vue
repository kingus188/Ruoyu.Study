<template>
  <div class="record-list-wrapper" :class="{ embedded: props.embedded }">
    <div v-if="!props.embedded" class="list-toolbar">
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

    <!-- Subject filter (mistake category only; hidden when student has only 1 subject) -->
    <div v-if="activeCategory === 'mistake' && openSubjects.length > 1" class="subject-selector">
      <div class="subject-tags">
        <button
          v-for="opt in openSubjects"
          :key="opt.value"
          class="subject-tag-btn"
          :class="{ active: selectedSubject === opt.value }"
          @click="selectedSubject = opt.value"
        >{{ opt.displayName }}</button>
      </div>
    </div>

    <!-- Homework tab: self-contained list with internal detail drawer -->
    <HomeworkList
      v-if="activeCategory === 'homework'"
      ref="homeworkListRef"
    />

    <!-- List content (when pending/mistake tab is active) -->
    <template v-else>
    <div v-if="activeCategory !== 'pending'" class="list-stats">
      <span class="stats-total">共 <strong>{{ countsPending ? '—' : totalCount }}</strong> 条记录</span>
      <span v-if="selectedStudent" class="stats-student">{{ selectedStudent.name }}</span>
      <!-- The print tool closes the count row; its settings panel wraps onto a full-width line below. -->
      <MistakeWorksheetPrint
        v-if="activeCategory === 'mistake' && recordList.length"
        :key="`${selectedStudent?.id}:${selectedSubject}`"
        ref="worksheetPrinter"
        :fetcher="apiFetch"
        :student-id="selectedStudent?.id || ''"
        :records="recordList"
        :student-name="selectedStudent?.name"
        :load-all="loadAllMistakeRecordsForPrint"
      />
    </div>

    <p v-if="listError" class="ip-alert" role="alert">{{ listError }} <button type="button" @click="refreshPage">重试</button></p>
    <div class="record-list-container">
      <Transition name="content-fade" mode="out-in">
        <p v-if="props.compactEmpty && displayRecords.length === 0" key="compact-empty" class="compact-empty" :class="{ 'is-loading': compactLoading }" aria-live="polite">
          <span class="compact-empty-icon" aria-hidden="true">
            <svg v-if="compactLoading" width="15" height="15" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round"><path d="M21 12a9 9 0 1 1-6.2-8.56"/></svg>
            <svg v-else-if="activeCategory === 'mistake'" width="15" height="15" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.8" stroke-linecap="round" stroke-linejoin="round"><path d="M4 19.5A2.5 2.5 0 0 1 6.5 17H20V3H6.5A2.5 2.5 0 0 0 4 5.5z"/><path d="M4 19.5A2.5 2.5 0 0 0 6.5 22H20v-5"/><path d="m9 9.5 2 2 4-4"/></svg>
            <svg v-else width="15" height="15" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.8" stroke-linecap="round" stroke-linejoin="round"><path d="M22 12h-6l-2 3h-4l-2-3H2"/><path d="M5.45 5.11 2 12v6a2 2 0 0 0 2 2h16a2 2 0 0 0 2-2v-6l-3.45-6.89A2 2 0 0 0 16.76 4H7.24a2 2 0 0 0-1.79 1.11z"/></svg>
          </span>
          <span>{{ compactEmptyText }}</span>
        </p>
        <div v-else-if="isLoading && !recordList.length && !props.compactEmpty" key="loading">
          <SkeletonCard :count="3" />
        </div>
        <EmptyState
          v-else-if="displayRecords.length === 0"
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
          <component
            :is="activeCategory === 'pending' ? UploadRecordCard : RecordCard"
            v-for="(item, index) in displayRecords"
            :key="`${item.type}:${item.id}`"
            :record="item"
            v-bind="activeCategory === 'pending' ? { canUpload: props.canUpload, canStart: props.canStart, starting: item.type === 'extraction' && !!props.startingExtractions?.includes(item.id) } : {}"
            :style="{ '--stagger-index': index }"
            @view-detail="openDetail"
            @view-images="openImageViewer"
            @reupload="handleReupload"
            @start="(item: { id: string }) => emit('start-extraction', item.id)"
            @delete="confirmDelete"
          />
        </TransitionGroup>
      </Transition>
    </div>

    <div v-if="props.extractionJobs && (currentPage < totalPages || props.moreExtractions)" class="pagination">
      <button type="button" class="page-number" :disabled="isLoading || props.extractionLoading" @click="loadMoreUploads">查看更多上传</button>
    </div>
    <div v-else-if="!props.extractionJobs && totalPages > 1" class="pagination">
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

    <RecordDetail
      :visible="showDetail"
      :record="selectedRecord"
      :detail-data="detailData"
      :loading="detailLoading"
      :show-delete="activeCategory === 'pending'"
      :error="archiveError"
      @retry="selectedRecord && openDetail(selectedRecord)"
      @close="showImagePreview ? showImagePreview = false : closeDetail()"
      @delete-image="deleteSingleImage"
      @delete-record="handleDetailDelete"
      @mark-complete="markTaskComplete"
      @open-preview="handleOpenPreview"
    />

    <UploadRecordDetail
      :visible="showUploadDetail"
      :can-upload="props.canUpload"
      :record="selectedRecord"
      :detail-data="detailData"
      :loading="detailLoading"
      :show-delete="activeCategory === 'pending'"
      @close="closeUploadDetail"
      @delete-image="deleteSingleImage"
      @delete-record="handleDetailDelete"
      @open-preview="handleOpenPreview"
      @reupload="handleReupload"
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

    <ImagePreview
      v-model:visible="showImagePreview"
      v-model:index="previewImageIndex"
      :gallery-gestures="showDetail"
      :image-urls="previewImageUrls"
      :original-urls="previewOriginalUrls"
      :thumbnail-urls="previewThumbnailUrls"
      :initial-index="previewImageIndex"
    />
  </div>
</template>

<script setup lang="ts">
import { ref, computed, watch, onBeforeMount, onMounted, onUnmounted, nextTick } from 'vue'
import { useAuth } from '@/composables/useAuth'
import { useToast } from '@shared/composables/useToast'
import type { RecordItem } from '@/types'
import type { UploadStatuses } from '@/composables/useMistakeBadge'
import type { EmendaJob } from '@shared/types/emenda'
import ImagePreview from '@shared/components/data/ImagePreview.vue'
import RecordCard from './RecordCard.vue'
import { extractionCard } from '@shared/utils/extractionCard'
import UploadRecordCard from '@shared/components/data/UploadRecordCard.vue'
import RecordDetail from './RecordDetail.vue'
import UploadRecordDetail from '@shared/components/data/UploadRecordDetail.vue'
import ConfirmDialog from '@shared/components/common/ConfirmDialog.vue'
import EmptyState from '@shared/components/data/EmptyState.vue'
import MistakeWorksheetPrint from '@shared/components/data/MistakeWorksheetPrint.vue'
import SkeletonCard from '@shared/components/common/SkeletonCard.vue'
import HomeworkList from './HomeworkList.vue'

const openSubjects = ref<{ value: number; displayName: string }[]>([])
const selectedSubject = ref<number | null>(null)

const emit = defineEmits<{
  (e: 'need-select-student'): void
  (e: 'reupload', status: string): void
  (e: 'open-extraction', id: string): void
  (e: 'start-extraction', id: string): void
  (e: 'upload-statuses', snapshot: UploadStatuses): void
  (e: 'more-extractions'): void
}>()

const props = withDefaults(defineProps<{
  extractionJobs?: EmendaJob[]
  canUpload?: boolean
  canStart?: boolean
  startingExtractions?: string[]
  extractionPage?: number
  extractionLoading?: boolean
  moreExtractions?: boolean
  category?: string
  embedded?: boolean
  // Collapse the empty state to one quiet line so a section above other content stays small.
  compactEmpty?: boolean
}>(), {
  category: 'pending',
  embedded: false,
  compactEmpty: false,
})

const homeworkListRef = ref<InstanceType<typeof HomeworkList> | null>(null)

interface CategoryFilter {
  value: string
  label: string
  icon: string
}

const { isLoggedIn, selectedStudent, apiFetch, showLogin } = useAuth()
const { showToast } = useToast()

const recordList = ref<RecordItem[]>([])
const listError = ref('')
let listVersion = 0
const isLoading = ref(false)
/** Until the first page arrives, the total is unknown rather than zero. */
const countsPending = computed(() => isLoading.value && recordList.value.length === 0)
const isDeleting = ref(false)
const totalCount = ref(0)
const currentPage = ref(1)
const pageSize = ref(20)
const totalPages = ref(0)

const activeCategory = ref(props.category)

const displayRecords = computed<RecordItem[]>(() => {
  if (!props.extractionJobs?.length || activeCategory.value !== 'pending') return recordList.value
  const studentId = selectedStudent.value?.id
  const extractions = props.extractionJobs.map(job => extractionCard(job, studentId))

  return [...extractions, ...recordList.value].sort((a, b) => Date.parse(b.createdAt) - Date.parse(a.createdAt))
})
watch(() => {
  if (activeCategory.value !== 'pending' || !props.extractionJobs) return
  return {
    extraction: props.extractionJobs.map(({ id, status }) => ({ id, status })),
    legacy: recordList.value.map(({ id, status }) => ({ id, status })),
    nextExtraction: props.moreExtractions ? (props.extractionPage ?? 1) + 1 : 0,
    nextLegacy: currentPage.value < totalPages.value ? currentPage.value + 1 : 0,
  }
}, snapshot => {
  if (snapshot) emit('upload-statuses', snapshot)
}, { immediate: true })

const showDeleteConfirm = ref(false)
const deleteTarget = ref<RecordItem | null>(null)
const showImageDeleteConfirm = ref(false)
const deleteImageIndex = ref(-1)
const isDeletingImage = ref(false)
const deleteImageMessage = ref('')
const showDetail = ref(false)
const showUploadDetail = ref(false)
const selectedRecord = ref<RecordItem | null>(null)
const detailLoading = ref(false)
const detailData = ref<RecordItem | null>(null)
const archiveError = ref('')
let detailRequest = 0
const showImagePreview = ref(false)
const previewImageUrls = ref<string[]>([])
const previewOriginalUrls = ref<string[]>([])
const previewThumbnailUrls = ref<string[]>([])
const previewImageIndex = ref(0)
const worksheetPrinter = ref<InstanceType<typeof MistakeWorksheetPrint> | null>(null)

const categoryBtnRefs = ref<HTMLButtonElement[]>([])

const sliderStyle = ref<Record<string, string>>({})

const categoryFilters: CategoryFilter[] = [
  { value: 'pending', label: '待处理', icon: '<svg width="16" height="16" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round"><circle cx="12" cy="12" r="10"/><polyline points="12 6 12 12 16 14"/></svg>' },
  { value: 'mistake', label: '错题本', icon: '<svg width="16" height="16" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round"><path d="M22 11.08V12a10 10 0 1 1-5.93-9.14"/><polyline points="22 4 12 14.01 9 11.01"/></svg>' },
  { value: 'homework', label: '作业本', icon: '<svg width="16" height="16" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round"><path d="M14 2H6a2 2 0 0 0-2 2v16a2 2 0 0 0 2 2h12a2 2 0 0 0 2-2V8z"/><polyline points="14 2 14 8 20 8"/><line x1="16" y1="13" x2="8" y2="13"/><line x1="16" y1="17" x2="8" y2="17"/><polyline points="10 9 9 9 8 9"/></svg>' },
]

async function loadOpenSubjects() {
  if (!selectedStudent.value) return
  const studentId = selectedStudent.value.id
  const resp = await apiFetch(`/api/student/open-subjects?studentId=${encodeURIComponent(studentId)}`)
  if (resp.ok) {
    const json = await resp.json()
    if (selectedStudent.value?.id !== studentId) return
    openSubjects.value = (json.data || []).map((s: any) => ({
      value: s.subject,
      displayName: s.subjectName
    }))
    // Auto-select first subject if none selected
    if (openSubjects.value.length > 0 && !selectedSubject.value) {
      selectedSubject.value = openSubjects.value[0].value
    }
  }
}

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

// Start the first read before the first render, so the list opens on its loading line instead of an empty one.
onBeforeMount(() => {
  // HomeworkList self-manages its data loading on mount; skip parent loadRecords
  if (activeCategory.value === 'homework') return
  if (activeCategory.value === 'mistake') void loadArchive()
  else void loadRecords()
})
onMounted(() => window.addEventListener('resize', handleResize))

onUnmounted(() => {
  listVersion++
  window.removeEventListener('resize', handleResize)
  if (resizeTimer) clearTimeout(resizeTimer)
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

const compactLoading = computed(() => isLoading.value || !!props.extractionLoading)
const compactEmptyText = computed(() => {
  if (compactLoading.value) {
    return activeCategory.value === 'mistake' ? '正在读取错题…' : '正在读取处理进度…'
  }
  if (activeCategory.value === 'mistake') return '还没有收录错题，核对上传结果后，确认收录的题目会出现在这里。'
  return '暂无上传记录。'
})

const emptyStateIcon = computed(() => {
  const map: Record<string, 'inbox' | 'upload' | 'search'> = {
    pending: 'inbox',
    mistake: 'search',
    homework: 'inbox',
  }
  return map[activeCategory.value] || 'inbox'
})

const emptyStateTitle = computed(() => {
  const map: Record<string, string> = {
    pending: '暂无待处理项目',
    mistake: '暂无错题记录',
    homework: '暂无作业记录',
  }
  return map[activeCategory.value] || '暂无记录'
})

const emptyStateDesc = computed(() => {
  const map: Record<string, string> = {
    pending: '上传图片后，处理中的项目将显示在这里',
    mistake: '错题记录将通过上传图片自动生成',
    homework: '作业记录将通过上传图片自动生成',
  }
  return map[activeCategory.value] || ''
})

watch(selectedStudent, () => {
  recordList.value = []; totalCount.value = 0; totalPages.value = 0
  closeDetail()
  showImagePreview.value = false
  currentPage.value = 1
  selectedSubject.value = null
  openSubjects.value = []
  if (activeCategory.value === 'mistake') {
    loadOpenSubjects()
  }
  // When homework tab is active, delegate refresh to HomeworkList (studentId is read from useAuth)
  if (activeCategory.value === 'homework') {
    homeworkListRef.value?.refresh?.()
    return
  }
  loadRecords()
})

watch(selectedSubject, () => {
  recordList.value = []; totalCount.value = 0; totalPages.value = 0
  currentPage.value = 1
  loadRecords()
})

const setCategory = (category: string) => {
  if (!isLoggedIn.value) {
    activeCategory.value = category
    showLogin('view-list')
    return
  }
  activeCategory.value = category
  currentPage.value = 1
  selectedSubject.value = null
  openSubjects.value = []
  // HomeworkList self-manages its data loading on mount; no need to call loadRecords
  if (category === 'homework') return
  if (category === 'mistake') {
    void loadArchive()
    return
  }
  loadRecords()
}

const goToPage = (page: number) => {
  if (page < 1 || page > totalPages.value) return
  if (page !== currentPage.value) recordList.value = []
  currentPage.value = page
  loadRecords()
}

function loadMoreUploads() {
  if (props.moreExtractions) emit('more-extractions')
  if (currentPage.value < totalPages.value) void loadRecords(true)
}

const MIN_LOADING_TIME = 250

const loadRecords = async (append = false, keepRows = false) => {
  // Homework tab delegates to HomeworkList which self-manages data loading
  if (activeCategory.value === 'homework') {
    return homeworkListRef.value?.refresh()
  }
  const version = ++listVersion
  const current = () => version === listVersion
  listError.value = ''
  const startTime = Date.now()
  isLoading.value = true
  try {
    if (activeCategory.value === 'pending') {
      await loadPendingRecords(append, keepRows, current)
    } else if (activeCategory.value === 'mistake') {
      await loadMistakeRecords(current)
    }
    const elapsed = Date.now() - startTime
    if (elapsed < MIN_LOADING_TIME) {
      await new Promise(resolve => setTimeout(resolve, MIN_LOADING_TIME - elapsed))
    }
  } catch {
    if (current()) listError.value = '列表暂不可用，请重试'
  } finally {
    if (current()) isLoading.value = false
  }
}

/** The archive reads the open subjects first; it already counts as loading, so it never reads as empty meanwhile. */
async function loadArchive() {
  const version = listVersion
  isLoading.value = true
  try {
    await loadOpenSubjects()
  } catch {
    if (version === listVersion) { isLoading.value = false; listError.value = '列表暂不可用，请重试' }
    return
  }
  await loadRecords()
}

async function refreshPage() {
  if (activeCategory.value === 'homework') await homeworkListRef.value?.refreshPage()
  else await loadRecords(false, true)
}

defineExpose({
  refreshPage,
  refresh: loadRecords,
  totalCount,
})

const loadPendingRecords = async (append = false, keepRows = false, current = () => true) => {
  if (!selectedStudent.value?.id) {
    showToast('请先选择学生', 'warning', 3000)
    recordList.value = []
    totalCount.value = 0
    totalPages.value = 0
    return
  }
  const studentId = selectedStudent.value.id
  const target = append ? currentPage.value + 1 : currentPage.value
  const rows: RecordItem[] = []
  let lastPage = target, total = 0, pages = 0
  // "查看更多上传" accumulates pages. Refresh the displayed range before replacing it.
  for (let page = keepRows && props.extractionJobs ? 1 : target; page <= lastPage; page++) {
    const params = new URLSearchParams({ page: String(page), pageSize: String(pageSize.value), studentId })
    const result = await (await apiFetch(`/api/pending/list?${params}`)).json()
    if (!current() || selectedStudent.value?.id !== studentId) return
    if (!result.success) throw new Error('Upload records unavailable')
    rows.push(...(result.data || []))
    total = result.total || 0
    pages = result.totalPages || 0
    lastPage = Math.min(target, Math.max(1, pages))
  }
  const records = rows.map(item => ({
    ...item,
    type: item.recordType || 'upload',
    thumbnailUrl: item.thumbnailUrl || item.imageUrl,
    imageCount: item.imageCount || 1,
  }))
  currentPage.value = lastPage
  const byId = new Map((append ? recordList.value : []).map(record => [record.id, record]))
  for (const record of records) byId.set(record.id, record)
  recordList.value = Array.from(byId.values())
  totalCount.value = total
  totalPages.value = pages
  await checkPendingStatuses(records, current)
}

/**
 * 批量检查待处理列表现状。对于非退回的记录，调用 batch-status 确认
 * 是否仍存在。只移除已不存在的记录（老师处理完后记录会被删除），避免用户看到僵尸条目；
 * completed 表示 AI 已识别、等待老师确认，必须保留。
 */
const checkPendingStatuses = async (records = recordList.value, current = () => true) => {
  const pendingItems = records.filter(
    r => r.status !== 'returned'
  )
  if (pendingItems.length === 0) return

  try {
    const params = new URLSearchParams()
    if (selectedStudent.value?.id) params.append('studentId', selectedStudent.value.id)
    const response = await apiFetch(`/api/pending/batch-status?${params}`, {
      method: 'POST',
      headers: { 'Content-Type': 'application/json' },
      body: JSON.stringify({ ids: pendingItems.map(r => r.id) })
    })
    const result = await response.json()
    if (!current() || !result.success || !result.data) return

    const statusById = new Map<string, { exists: boolean; status: string | null }>(
      (result.data as any[]).map((s: any) => [s.id, s])
    )

    // 只清理本次检查过的记录；退回记录未参与检查，必须保留。
    const checkedIds = new Set(pendingItems.map(r => r.id))
    let removed = 0
    recordList.value = recordList.value.filter(r => {
      if (!checkedIds.has(r.id)) return true
      const s = statusById.get(r.id)
      if (!s || !s.exists) {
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

const mapMistakeRecord = (item: RecordItem): RecordItem => ({
  ...item,
  thumbnailUrl: item.thumbnailUrl || item.imageUrl,
  imageCount: item.thumbnailUrls?.length ?? (item.imageUrl ? 1 : 0),
  subject: typeof item.subjectName === 'string' ? item.subjectName : typeof item.subject === 'string' ? item.subject : undefined,
  description: typeof item.description === 'string' ? item.description : undefined,
  grade: typeof item.gradeName === 'string' ? item.gradeName : typeof item.grade === 'string' ? item.grade : undefined,
  type: 'mistake',
  failReason: undefined,
})

const loadMistakeRecords = async (current: () => boolean) => {
  if (!selectedStudent.value?.id) {
    showToast('请先选择学生', 'warning', 3000)
    recordList.value = []
    totalCount.value = 0
    totalPages.value = 0
    return
  }
  const params = new URLSearchParams({
    page: currentPage.value.toString(),
    pageSize: pageSize.value.toString(),
  })
  if (selectedSubject.value != null) {
    params.append('subject', selectedSubject.value.toString())
  }
  params.append('studentId', selectedStudent.value.id)

  const response = await apiFetch(`/api/mistake/list?${params}`)
  const result = await response.json()

  if (!current()) return
  if (result.success) {
    recordList.value = (result.data || []).map(mapMistakeRecord)
    totalCount.value = result.total || 0
    totalPages.value = result.totalPages || 0
  } else throw new Error('Mistake records unavailable')
}

const loadAllMistakeRecordsForPrint = async (): Promise<RecordItem[]> => {
  const studentId = selectedStudent.value?.id
  if (!studentId) return []

  const records: RecordItem[] = []
  let page = 1
  let totalPagesForPrint = 1
  do {
    const params = new URLSearchParams({ page: String(page), pageSize: '50', studentId })
    if (selectedSubject.value != null) params.append('subject', String(selectedSubject.value))
    const response = await apiFetch(`/api/mistake/list?${params}`)
    if (!response.ok) throw new Error('Mistake list request failed.')
    const result = await response.json()
    if (!result.success) throw new Error('Mistake list request failed.')
    records.push(...(result.data || []).map(mapMistakeRecord))
    totalPagesForPrint = Number(result.totalPages) || 1
    page++
  } while (page <= totalPagesForPrint)

  if (selectedStudent.value?.id !== studentId) throw new Error('Student changed while loading mistakes.')
  return records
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
  if (!selectedStudent.value?.id) {
    showToast('请先选择学生', 'warning', 3000)
    return
  }
  isDeleting.value = true
  try {
    const apiBase = activeCategory.value === 'pending' ? '/api/upload-record' : '/api/mistake'
    const response = await apiFetch(`${apiBase}/${deleteTarget.value.id}?studentId=${selectedStudent.value.id}`, {
      method: 'DELETE',
    })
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

const handleReupload = (record: RecordItem) => {
  if (record.status !== 'failed' && record.status !== 'returned') return
  showUploadDetail.value = false
  emit('reupload', record.status)
}

const openImageViewer = async (item: RecordItem) => {
  if (item.type === 'extraction') return emit('open-extraction', item.id)
  previewOriginalUrls.value = []
  previewThumbnailUrls.value = []
  if (item.fullscreenUrls?.length) {
    previewImageUrls.value = item.fullscreenUrls
    previewOriginalUrls.value = item.originalUrls || []
    previewImageIndex.value = 0
    showImagePreview.value = true
    return
  }
  try {
    const params = new URLSearchParams()
    if (selectedStudent.value?.id) params.append('studentId', selectedStudent.value.id)
    const apiBase = item.type === 'upload' ? '/api/upload-record' : '/api/mistake'
    const response = await apiFetch(`${apiBase}/${item.id}?${params}`)
    const result = await response.json()
    if (result.success && result.data) {
      const mediumUrls: string[] = result.data.imageUrls || (result.data.imageUrl ? [result.data.imageUrl] : [])
      const fullUrls = result.data.fullscreenUrls || (item.type === 'upload' ? mediumUrls.map(url => url.replace(/size=medium/, 'size=full')) : mediumUrls)
      previewOriginalUrls.value = result.data.originalUrls || []
      previewImageUrls.value = fullUrls.length > 0 ? fullUrls : [item.imageUrl || '']
    } else {
      previewImageUrls.value = item.imageUrl ? [item.imageUrl] : ['']
    }
  } catch {
    previewImageUrls.value = item.imageUrl ? [item.imageUrl] : ['']
  }
  previewImageIndex.value = 0
  showImagePreview.value = true
}

const openDetail = async (item: RecordItem) => {
  if (item.type === 'extraction') return emit('open-extraction', item.id)
  if (item.type === 'upload') {
    openUploadDetail(item)
    return
  }
  const request = ++detailRequest
  archiveError.value = ''
  selectedRecord.value = item
  showDetail.value = true
  detailLoading.value = true
  detailData.value = null

  try {
    const params = new URLSearchParams()
    if (selectedStudent.value?.id) params.append('studentId', selectedStudent.value.id)

    const apiBase = '/api/mistake'

    const response = await apiFetch(`${apiBase}/${item.id}?${params}`)
    if (!response.ok) throw new Error('Detail request failed')
    const result = await response.json()
    if (request !== detailRequest) return
    if (result.success && result.data) {
      detailData.value = {
        ...result.data,
        subject: result.data.subjectName || result.data.subject,
        grade: result.data.gradeName || result.data.grade,
        type: result.data.type || item.type || 'mistake',
        imageUrls: result.data.imageUrls || (result.data.imageUrl ? [result.data.imageUrl] : []),
        thumbnailUrls: result.data.thumbnailUrls || (result.data.thumbnailUrl ? [result.data.thumbnailUrl] : []),
      }
    } else {
      showToast('该记录已被处理完成', 'success', 2000)
      recordList.value = recordList.value.filter(r => r.id !== item.id)
      totalCount.value = Math.max(0, totalCount.value - 1)
      showDetail.value = false
      detailLoading.value = false
      return
    }
  } catch {
    if (request === detailRequest) archiveError.value = '暂时无法读取这道错题。'
  } finally {
    if (request === detailRequest) detailLoading.value = false
  }
}

const openUploadDetail = async (item: RecordItem) => {
  selectedRecord.value = item
  showUploadDetail.value = true
  detailLoading.value = true
  detailData.value = null

  try {
    const params = new URLSearchParams()
    if (selectedStudent.value?.id) params.append('studentId', selectedStudent.value.id)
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
  } finally {
    detailLoading.value = false
  }
}

const closeDetail = () => {
  detailRequest++
  showDetail.value = false
}

const closeUploadDetail = () => {
  showUploadDetail.value = false
}

watch([showDetail, showUploadDetail], ([newDetail, newUploadDetail]) => {
  if (!newDetail && !newUploadDetail) {
    selectedRecord.value = null
    detailData.value = null
  }
})

const handleOpenPreview = (urls: string[], index: number) => {
  if (!urls.length) return
  const details = detailData.value
  if (selectedRecord.value?.type === 'mistake' && showDetail.value) {
    previewImageUrls.value = details?.fullscreenUrls || urls
    previewOriginalUrls.value = details?.originalUrls || []
    previewThumbnailUrls.value = details?.thumbnailUrls || []
    previewImageIndex.value = index
    showImagePreview.value = true
    return
  }
  previewOriginalUrls.value = []
  const mediumUrls = urls

  const fullUrls = mediumUrls.map(url => url.replace(/size=medium/, 'size=full'))
  const thumbUrls = mediumUrls.map(url => url.replace(/size=medium/, 'size=thumbnail'))

  previewThumbnailUrls.value = thumbUrls
  previewImageUrls.value = fullUrls
  previewImageIndex.value = index
  showImagePreview.value = true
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
  if (!selectedStudent.value?.id) {
    showToast('请先选择学生', 'warning', 3000)
    return
  }

  isDeletingImage.value = true

  try {
    const params = new URLSearchParams()
    params.append('studentId', selectedStudent.value.id)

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
        showDetail.value = false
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

const markTaskComplete = (record: RecordItem) => {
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

const handleDetailDelete = (record: RecordItem) => {
  showDetail.value = false
  showUploadDetail.value = false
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

.list-toolbar {
  display: flex;
  flex-direction: column;
  gap: 12px;
}

.subject-selector {
  display: flex;
  flex-direction: column;
  gap: 8px;
  padding: 0;
  background: transparent;
  border-radius: 0;
  border: 0;
}

.subject-tags {
  display: flex;
  flex-wrap: wrap;
  gap: 8px;
}

.subject-tag-btn {
  padding: 6px 14px;
  border-radius: var(--radius-full);
  font-size: 13px;
  font-weight: 500;
  background: var(--color-surface);
  color: var(--color-text-tertiary);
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
  box-shadow: var(--shadow-rest);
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

.list-stats {
  display: flex;
  flex-wrap: wrap;
  align-items: center;
  gap: 8px;
  font-size: 13px;
  color: var(--color-text-muted);
  padding: 8px 4px;
  border-bottom: 1px solid var(--color-border-subtle);
  margin-bottom: 4px;
}

.list-stats :deep(.worksheet-open) {
  margin-left: auto;
}

.list-stats :deep(.worksheet-builder) {
  margin-top: 6px;
  color: var(--color-text-primary);
  font-size: 14px;
}

.list-stats strong {
  color: var(--color-text-primary);
  font-weight: 600;
}

.stats-student {
  color: var(--color-text-tertiary);
}

/* The name follows a centred dot with equal space on both sides. */
.stats-student::before {
  content: "·";
  margin-right: 8px;
  color: var(--color-text-muted);
}

.record-list-container {
  display: flex;
  flex-direction: column;
  gap: 12px;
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

/* An empty or loading list on the Mistakes page: one quiet slot where the cards will appear. */
.compact-empty {
  display: flex;
  align-items: center;
  gap: 12px;
  margin: 0;
  padding: 14px 16px;
  border: 1px dashed var(--color-border);
  border-radius: var(--radius-md);
  background: color-mix(in srgb, var(--color-surface-elevated) 55%, transparent);
  font-size: 12.5px;
  line-height: 1.6;
  color: var(--color-text-tertiary);
}

.compact-empty-icon {
  flex: none;
  display: grid;
  place-items: center;
  width: 30px;
  height: 30px;
  border-radius: 50%;
  background: var(--color-surface-subtle);
  color: var(--color-text-muted);
}

.compact-empty.is-loading .compact-empty-icon svg {
  animation: compact-empty-spin 0.9s linear infinite;
}

@keyframes compact-empty-spin {
  to { transform: rotate(360deg); }
}

@media (prefers-reduced-motion: reduce) {
  .compact-empty.is-loading .compact-empty-icon svg { animation: none; }
}

/* Embedded lists sit under a section heading and are followed by cards or the empty slot: no extra rule. */
.record-list-wrapper.embedded .list-stats {
  padding: 0 2px;
  border-bottom: 0;
  margin-bottom: 0;
}

.record-list-wrapper.embedded {
  width: 100%;
  max-width: none;
  gap: 12px;
}

@media (min-width: 1024px) {
  .record-list-wrapper.embedded .list-items-wrapper {
    display: grid;
    grid-template-columns: repeat(2, minmax(0, 1fr));
    gap: 12px;
    align-items: start;
  }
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
</style>
