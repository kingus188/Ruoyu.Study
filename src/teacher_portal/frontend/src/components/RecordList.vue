<template>
  <div class="record-list-wrapper" :class="{ embedded: props.embedded, 'vocabulary-mode': props.viewMode === 'vocabulary' }">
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

    <!-- Review queue summary: the whole queue across subjects and students. -->
    <div v-if="isLoggedIn && isPendingQueue" class="queue-summary">
      <div class="queue-summary-count">
        <b>{{ queueTotal ?? '—' }}</b>
        <span>道待审核</span>
      </div>
      <div class="queue-summary-text">
        <b>逐条确认，不批量处理</b>
        <p>核对科目、年级与错因后入库；退回会通知学生补拍。</p>
      </div>
    </div>

    <!-- Subject filter tags (teacher-specific) -->
    <div v-if="props.viewMode !== 'vocabulary' && !isHomeworkBoard && teacherSubjects.length > 1" class="subject-selector">
      <div class="subject-tags">
        <button
          class="subject-tag-btn"
          :class="{ active: selectedSubject === null }"
          @click="setSelectedSubject(null)"
        >
          全部
          <span v-if="subjectCounts" class="subject-tag-count">{{ subjectCounts.all }}</span>
        </button>
        <button
          v-for="(option, index) in filteredSubjectOptions"
          :key="index"
          class="subject-tag-btn"
          :class="{ active: selectedSubject === option.value }"
          @click="setSelectedSubject(option.value)"
        >
          {{ option.displayName }}
          <span v-if="subjectCounts?.bySubject[option.value] != null" class="subject-tag-count">{{ subjectCounts.bySubject[option.value] }}</span>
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
    <button v-if="!props.embedded && props.viewMode !== 'vocabulary' && activeCategory === 'homework'" type="button" class="vocabulary-toggle" :aria-expanded="showVocabularyOverview" @click="showVocabularyOverview = !showVocabularyOverview">
      <span><strong>背单词概览</strong><small>{{ selectedStudent?.name || '请选择学生' }} · 学习进度、当前计划与易错词</small></span><span aria-hidden="true">{{ showVocabularyOverview ? '收起 ↑' : '查看 →' }}</span>
    </button>
    <VocabularyOverview ref="overviewPanel" v-if="(props.viewMode === 'vocabulary' || showVocabularyOverview) && activeCategory === 'homework'" @close="showVocabularyOverview = false" @adjust-plan="openVocabPlanAdjust" @create-task="openCreateTask('vocabulary')" />
    <!-- Homework status filter: groups are read from the loaded page. -->
    <div v-if="isHomeworkBoard" class="subject-tags status-filter">
      <button
        v-for="filter in homeworkFilters"
        :key="filter.value"
        type="button"
        class="subject-tag-btn"
        :class="{ active: homeworkFilter === filter.value }"
        @click="homeworkFilter = filter.value"
      >
        {{ filter.label }}
        <span class="subject-tag-count">{{ filter.count }}</span>
      </button>
    </div>

    <div v-if="isMistakeBook" class="section-head">
      <h2 class="section-title">{{ sectionSubjectName }}</h2>
      <span class="section-count">共 {{ totalCount }} 道<template v-if="selectedStudent"> · {{ selectedStudent.name }}</template></span>
    </div>

    <p v-if="listError" role="alert">{{ listError }} <button type="button" @click="loadRecords">重试列表</button></p>
    <div v-if="props.viewMode !== 'vocabulary'" class="record-list-container">
      <Transition name="content-fade" mode="out-in">
        <div v-if="isLoading" key="loading">
          <SkeletonCard :count="3" />
        </div>
        <EmptyState
          v-else-if="recordList.length === 0 && isHomeworkBoard"
          key="empty-homework"
          icon="inbox"
          title="当前学生暂无作业"
          description="可以新建通用作业、打卡任务或背单词计划。"
        />
        <EmptyState
          v-else-if="recordList.length === 0"
          key="empty"
          :icon="emptyStateIcon"
          :title="emptyStateTitle"
          :description="emptyStateDesc"
        />
        <div v-else-if="isHomeworkBoard" key="homework" class="homework-groups">
          <section v-for="group in homeworkGroups" :key="group.value" class="homework-group">
            <h3 class="group-header">
              <span>{{ group.label }}</span>
              <span class="group-count">{{ group.items.length }}</span>
            </h3>
            <div class="group-items">
              <HomeworkCard
                v-for="item in group.items"
                :key="item.id"
                :item="item"
                :detail="homeworkDetails[item.id]"
                :progress="homeworkProgress[item.id]"
                :student-name="selectedStudent?.name"
                @click="handleCardClick"
                @retry-statistics="loadRecords"
              />
            </div>
          </section>
          <p v-if="homeworkGroups.length === 0" class="homework-filter-empty">当前筛选下没有任务</p>
        </div>
        <TransitionGroup
          v-else
          key="list"
          name="list"
          tag="div"
          class="list-items-wrapper"
        >
          <template v-if="isPendingQueue">
            <ReviewQueueCard
              v-for="(item, index) in recordList"
              :key="item.id"
              :record="item"
              :style="{ '--stagger-index': index }"
              @view-detail="handleCardClick"
              @view-images="openImageViewer"
            />
          </template>
          <template v-else>
            <RecordCard
              v-for="(item, index) in recordList"
              :key="item.id"
              :record="item"
              :style="{ '--stagger-index': index }"
              @retry-statistics="loadRecords"
              @view-detail="handleCardClick"
              @view-images="openImageViewer"
            />
          </template>
        </TransitionGroup>
      </Transition>
    </div>

    <div v-if="props.viewMode !== 'vocabulary' && totalPages > 1" class="pagination">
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

    <p v-if="isHomeworkBoard && !isLoading && recordList.length > 0" class="list-note">
      <svg width="14" height="14" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.8" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true"><circle cx="12" cy="12" r="9"/><path d="M12 11v5M12 8h.01"/></svg>
      <span>普通作业可直接批阅并在线批注；打卡任务查看逐人日历与照片；背单词作业查看计划、调整参数或结束指派。</span>
    </p>

    <p v-if="isMistakeBook && !isLoading" class="list-note">
      <svg width="14" height="14" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.8" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true"><circle cx="12" cy="12" r="9"/><path d="M12 11v5M12 8h.01"/></svg>
      <span>错题本为已确认错题，教师不能在这里删除。若 AI 根因需要调整，可在详情中使用“AI 重新分析根因”，不会改变审核状态。</span>
    </p>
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

    <CreateTaskModal
      :visible="showCreateTask"
      :initial-task-type="createTaskInitialType"
      @close="showCreateTask = false"
      @created="refreshVocabularyRecords"
    />

    <TaskProgressModal
      :visible="showTaskProgress"
      :homework-id="progressHomeworkId"
      :student-id="selectedStudent?.id ?? null"
      :task-title="progressTaskTitle"
      @close="showTaskProgress = false"
    />
    <NormalHomeworkReviewModal
      :visible="showNormalHomework"
      :homework-id="normalHomeworkId"
      :student-name="selectedStudent?.name ?? null"
      @close="showNormalHomework = false"
      @reviewed="handleHomeworkReviewed"
    />
    <VocabPlanDetailModal
      :visible="showVocabPlanDetail"
      :plan-id="vocabPlanId"
      :student-id="selectedStudent?.id ?? null"
      :homework-id="vocabHomeworkId"
      :student-name="selectedStudent?.name ?? null"
      :task-title="vocabPlanTitle"
      :start-editing="vocabPlanStartEditing"
      @close="showVocabPlanDetail = false"
      @changed="refreshVocabularyRecords"
    />
  </div>
</template>

<script setup lang="ts">
import { ref, computed, watch, onMounted, onUnmounted, nextTick } from 'vue'
import { useAuth } from '@/composables/useAuth'
import { useEnumOptions } from '@/composables/useEnumOptions'
import { useHomework, type HomeworkListItem, type StudentProgress, type TaskType } from '@/composables/useHomework'
import { fetchVocabularyPlanStats, VocabularyPlanStatsError } from '@/composables/useVocabularyPlanStats'
import { useVocabulary, type VocabPlan } from '@/composables/useVocabulary'
import { useReanalyzePolling } from '@/composables/useReanalyzePolling'
import { useToast } from '@shared/composables/useToast'
import type { RecordItem } from '@/types'
import RecordCard from './RecordCard.vue'
import ReviewQueueCard from './ReviewQueueCard.vue'
import HomeworkCard from './HomeworkCard.vue'
import CreateTaskModal from './CreateTaskModal.vue'
import TaskProgressModal from './TaskProgressModal.vue'
import NormalHomeworkReviewModal from './NormalHomeworkReviewModal.vue'
import VocabPlanDetailModal from './VocabPlanDetailModal.vue'
import VocabularyOverview from './VocabularyOverview.vue'
import ImagePreview from '@shared/components/data/ImagePreview.vue'
import RecordDetail from '@shared/components/data/RecordDetail.vue'
import ReviewDetail from '@shared/components/data/ReviewDetail.vue'
import EmptyState from '@shared/components/data/EmptyState.vue'
import SkeletonCard from '@shared/components/common/SkeletonCard.vue'
import { resolveImageUrl } from '@shared/utils/url'

interface CategoryFilter {
  value: string
  label: string
  icon: string
}

const props = withDefaults(defineProps<{
  category?: string
  embedded?: boolean
  viewMode?: 'list' | 'vocabulary'
}>(), {
  category: 'pending',
  embedded: false,
  viewMode: 'list',
})

// Tells the page a mistake or homework review finished, so navigation counts can refresh.
const emit = defineEmits<{ reviewed: [] }>()

const { isLoggedIn, students, selectedStudent, apiFetch, teacherSubjects, selectedSubject, setSelectedSubject, showLogin } = useAuth()
const { enumOptions, loadEnumOptions, getSubjectName } = useEnumOptions()
const { fetchTeacherTasks, fetchHomeworkDetail, getStudentsProgress } = useHomework()
const { fetchPlansByIds } = useVocabulary()
const { showToast } = useToast()

const showVocabularyOverview = ref(props.viewMode === 'vocabulary')
const overviewPanel = ref<{ refresh: () => Promise<void> } | null>(null)
const refreshVocabularyRecords = async () => { await Promise.all([loadRecords(), overviewPanel.value?.refresh()]) }
const recordList = ref<RecordItem[]>([])
const isLoading = ref(false)
const listError = ref('')
let listGeneration = 0
let listController: AbortController | null = null
let disposed = false
interface ListRequest { signal: AbortSignal; current: () => boolean; student: string | null; subject: number | null; page: number }
const invalidateList = () => { listGeneration++; listController?.abort(); listController = null; isLoading.value = false }
const clearStudentData = () => {
  recordList.value = []; totalCount.value = 0; totalPages.value = 0; listError.value = ''; subjectCounts.value = null
  homeworkDetails.value = {}; homeworkProgress.value = {}; homeworkFilter.value = 'all'
  showVocabPlanDetail.value = false; vocabPlanId.value = null; vocabHomeworkId.value = null
}

const totalCount = ref(0)
const currentPage = ref(1)
const pageSize = ref(20)
const totalPages = ref(0)

const activeCategory = ref(props.category)
const isPendingQueue = computed(() => props.viewMode !== 'vocabulary' && activeCategory.value === 'pending')

const isMistakeBook = computed(() => props.viewMode !== 'vocabulary' && activeCategory.value === 'mistake')
const isHomeworkBoard = computed(() => props.viewMode !== 'vocabulary' && activeCategory.value === 'homework')

// 作业 groups: 待批阅 (submitted), 进行中 (waiting for the student, check-ins, active plans), 已批阅 (reviewed, finished plans).
type HomeworkGroup = 'submitted' | 'ongoing' | 'reviewed'
const HOMEWORK_GROUP_LABELS: Record<HomeworkGroup, string> = { submitted: '待批阅', ongoing: '进行中', reviewed: '已批阅' }
const homeworkFilter = ref<'all' | HomeworkGroup>('all')
const homeworkGroupOf = (item: RecordItem): HomeworkGroup => {
  if (item.taskType === 'PeriodicCheckIn') return 'ongoing'
  if (item.taskType === 'VocabularyPlan') {
    const stats = item.vocabStats
    const status = stats && !stats.missing ? stats.status : (item.vocabPlan as VocabPlan | null | undefined)?.status
    return status && status !== 'Active' ? 'reviewed' : 'ongoing'
  }
  return item.status === '2' ? 'submitted' : item.status === '3' ? 'reviewed' : 'ongoing'
}
const homeworkFilters = computed(() => {
  const counts = { submitted: 0, ongoing: 0, reviewed: 0 }
  recordList.value.forEach(item => { counts[homeworkGroupOf(item)]++ })
  return [
    { value: 'all' as const, label: '全部', count: recordList.value.length },
    ...(Object.keys(HOMEWORK_GROUP_LABELS) as HomeworkGroup[]).map(value => ({ value, label: HOMEWORK_GROUP_LABELS[value], count: counts[value] })),
  ]
})
const homeworkGroups = computed(() => (Object.keys(HOMEWORK_GROUP_LABELS) as HomeworkGroup[])
  .filter(value => homeworkFilter.value === 'all' || homeworkFilter.value === value)
  .map(value => ({ value, label: HOMEWORK_GROUP_LABELS[value], items: recordList.value.filter(item => homeworkGroupOf(item) === value) }))
  .filter(group => group.items.length > 0))

// Card extras the homework list does not carry, read in the background per card.
const homeworkDetails = ref<Record<string, HomeworkListItem['detail']>>({})
const homeworkProgress = ref<Record<string, StudentProgress>>({})

// Pending queue or 错题本 size per authorized subject, read as page totals; null until known.
const subjectCounts = ref<{ all: number; bySubject: Record<number, number> } | null>(null)
const queueTotal = computed(() => subjectCounts.value?.all ?? (selectedSubject.value == null ? totalCount.value : null))
const sectionSubjectName = computed(() => selectedSubject.value == null
  ? '全部学科'
  : enumOptions.value.subjects.find(option => option.value === selectedSubject.value)?.displayName ?? '错题')

const showImagePreview = ref(false)
const previewImageUrls = ref<string[]>([])
const previewImageIndex = ref(0)

const showDetail = ref(false)
const selectedRecord = ref<RecordItem | null>(null)
const detailLoading = ref(false)
const detailData = ref<RecordItem | null>(null)

const showReviewDetail = ref(false)
const reviewDetailItemId = ref<string | null>(null)

const showCreateTask = ref(false)
const createTaskInitialType = ref<TaskType | undefined>(undefined)
const showTaskProgress = ref(false)
const progressHomeworkId = ref<string | null>(null)
const progressTaskTitle = ref('')
const showNormalHomework = ref(false)
const normalHomeworkId = ref<string | null>(null)

const showVocabPlanDetail = ref(false)
const vocabPlanId = ref<string | null>(null)
const vocabHomeworkId = ref<string | null>(null)
const vocabPlanTitle = ref('')
const vocabPlanStartEditing = ref(false)

// 背单词概览“调整计划”：打开同一个计划详情并直接进入编辑（不经过作业卡片）。
const openVocabPlanAdjust = (planId: string) => {
  vocabPlanId.value = planId
  vocabHomeworkId.value = null
  vocabPlanTitle.value = ''
  vocabPlanStartEditing.value = true
  showVocabPlanDetail.value = true
}

// 新建任务；概览没有计划时的“去新建任务”直接切到背单词类型。
const openCreateTask = (type?: TaskType) => {
  createTaskInitialType.value = type
  showCreateTask.value = true
}

const categoryBtnRefs = ref<HTMLButtonElement[]>([])
const sliderStyle = ref<Record<string, string>>({})

const categoryFilters: CategoryFilter[] = [
  { value: 'pending', label: '待审核', icon: '<svg width="16" height="16" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round"><circle cx="12" cy="12" r="10"/><polyline points="12 6 12 12 16 14"/></svg>' },
  { value: 'mistake', label: '错题本', icon: '<svg width="16" height="16" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round"><path d="M22 11.08V12a10 10 0 1 1-5.93-9.14"/><polyline points="22 4 12 14.01 9 11.01"/></svg>' },
  { value: 'homework', label: '作业本', icon: '<svg width="16" height="16" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round"><path d="M14 2H6a2 2 0 0 0-2 2v16a2 2 0 0 0 2 2h12a2 2 0 0 0 2-2V8z"/><polyline points="14 2 14 8 20 8"/><line x1="16" y1="13" x2="8" y2="13"/><line x1="16" y1="17" x2="8" y2="17"/><polyline points="10 9 9 9 8 9"/></svg>' },
]

const filteredSubjectOptions = computed(() => {
  return enumOptions.value.subjects.filter(opt => teacherSubjects.value.includes(opt.value))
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
  disposed = true
  invalidateList()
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
    mistake: 'search',
    homework: 'inbox',
  }
  return map[activeCategory.value] || 'inbox'
})

const emptyStateTitle = computed(() => {
  const map: Record<string, string> = {
    pending: '暂无待审核记录',
    mistake: '暂无错题记录',
    homework: '暂无作业记录',
  }
  return map[activeCategory.value] || '暂无记录'
})

const emptyStateDesc = computed(() => {
  const map: Record<string, string> = {
    pending: '学生上传的错题将通过审核后进入错题本',
    mistake: '审核通过的错题将显示在这里',
    homework: '作业记录将显示在这里',
  }
  return map[activeCategory.value] || ''
})

watch(() => [isLoggedIn.value, selectedStudent.value?.id, selectedSubject.value] as const, (next, previous) => {
  invalidateList()
  if (!next[0] || next[1] !== previous?.[1]) clearStudentData()
  currentPage.value = 1
  if (next[0]) {
    const generation = listGeneration
    // Login sets the token and student after isLoggedIn in the same synchronous turn.
    void nextTick(() => {
      if (!disposed && isLoggedIn.value && generation === listGeneration) void loadRecords()
    })
  }
}, { flush: 'sync' })

watch(isLoggedIn, loggedIn => {
  if (loggedIn && !disposed) void loadEnumOptions()
}, { flush: 'post' })

const setCategory = (category: string) => {
 if (!isLoggedIn.value) {
    activeCategory.value = category
    showLogin()
    return
  }
  if (activeCategory.value !== category) clearStudentData()
  activeCategory.value = category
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
  invalidateList()
  if (!isLoggedIn.value || disposed || props.viewMode === 'vocabulary') { clearStudentData(); return }
  const controller = new AbortController()
  listController = controller
  const generation = listGeneration
  const student = selectedStudent.value?.id ?? null
  const subject = selectedSubject.value
  const page = currentPage.value
  const category = activeCategory.value
  const context: ListRequest = { signal: controller.signal, student, subject, page,
    current: () => !disposed && !controller.signal.aborted && isLoggedIn.value && generation === listGeneration &&
      student === (selectedStudent.value?.id ?? null) && subject === selectedSubject.value && page === currentPage.value && category === activeCategory.value }
  const startTime = Date.now()
  isLoading.value = true
  listError.value = ''
  try {
    if (category === 'pending') await Promise.all([loadPendingItems(context), loadSubjectCounts(context, 'pending')])
    else if (category === 'mistake') await Promise.all([loadMistakeRecords(context), loadSubjectCounts(context, 'mistake')])
    else if (category === 'homework') await loadHomeworkRecords(context)
    if (!context.current()) return
    const elapsed = Date.now() - startTime
    if (elapsed < MIN_LOADING_TIME) await new Promise(resolve => setTimeout(resolve, MIN_LOADING_TIME - elapsed))
  } catch (error) {
    if (context.current() && !(error instanceof DOMException && error.name === 'AbortError')) listError.value = '列表暂不可用，请重试'
  } finally { if (context.current()) isLoading.value = false }
}

defineExpose({ refresh: loadRecords, openCreateTask })

const loadPendingItems = async (context: ListRequest) => {
  const params = new URLSearchParams({
    page: context.page.toString(),
    pageSize: pageSize.value.toString(),
  })
  if (context.subject != null) {
    params.append('subjects', context.subject.toString())
  }

  const response = await apiFetch(`/api/mistake/pending-items?${params}`, { signal: context.signal })
  const result = await response.json()
  if (!context.current()) return

  if (result.success) {
    recordList.value = (result.data || []).map((item: RecordItem) => ({
      ...item,
      thumbnailUrl: resolveImageUrl(item.thumbnailUrl || item.imageUrl),
      imageUrl: resolveImageUrl(item.imageUrl),
      imageUrls: item.imageUrls ? item.imageUrls.map((u: string) => resolveImageUrl(u)).filter(Boolean) as string[] : [],
      imageCount: item.imageCount || 1,
      subject: item.subjectName || item.subject,
      studentName: item.studentName || students.value.find(student => student.id === item.studentId)?.name || '学生',
      type: 'pending',
      status: 'pending',
    }))
    totalCount.value = result.total || 0
    totalPages.value = result.totalPages || 0
  } else { throw new Error('List unavailable.') }
}

/** Read the total for all subjects and each authorized subject; a failure only hides the numbers. */
const loadSubjectCounts = async (context: ListRequest, category: 'pending' | 'mistake') => {
  if (category === 'mistake' && !context.student) return
  const pageTotal = async (subject?: number) => {
    const params = new URLSearchParams({ page: '1', pageSize: '1' })
    if (category === 'mistake') params.append('studentId', context.student as string)
    if (subject != null) params.append(category === 'pending' ? 'subjects' : 'subject', subject.toString())
    const path = category === 'pending' ? '/api/mistake/pending-items' : '/api/mistake/list'
    const response = await apiFetch(`${path}?${params}`, { signal: context.signal })
    const result = await response.json()
    if (!result.success) throw new Error('Count unavailable.')
    return Number(result.total) || 0
  }
  const subjects = teacherSubjects.value.length > 1 ? [...teacherSubjects.value] : []
  try {
    const [all, ...perSubject] = await Promise.all([pageTotal(), ...subjects.map(subject => pageTotal(subject))])
    if (!context.current()) return
    subjectCounts.value = { all, bySubject: Object.fromEntries(subjects.map((subject, i) => [subject, perSubject[i]])) }
  } catch {
    if (context.current()) subjectCounts.value = null
  }
}

const loadMistakeRecords = async (context: ListRequest) => {
  const params = new URLSearchParams({
    page: context.page.toString(),
    pageSize: pageSize.value.toString(),
  })
  if (context.student) params.append('studentId', context.student)
  if (context.subject != null) {
    params.append('subject', context.subject.toString())
  }

  const response = await apiFetch(`/api/mistake/list?${params}`, { signal: context.signal })
  const result = await response.json()
  if (!context.current()) return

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
  } else { throw new Error('List unavailable.') }
}

const loadHomeworkRecords = async (context: ListRequest) => {
  if (!context.student) {
    recordList.value = []
    totalCount.value = 0
    totalPages.value = 0
    return
  }

  await loadEnumOptions()
  if (!context.current()) return

  // 作业列表以当前学生为主体；BFF 校验当前教师确实管辖该学生。
  const result = await fetchTeacherTasks({
    studentId: context.student,
    // 作业页按状态而不是学科筛选；审核/错题页选中的学科不能遮蔽该生的任务。
    subject: undefined,
    page: context.page,
    size: pageSize.value,
  }, context.signal)
  if (!context.current()) return

  if (result.success && result.items) {
    const previousStats = new Map(recordList.value.map(item => [item.planId, item.vocabStats]))
    recordList.value = result.items.map((item): RecordItem => ({
      id: item.id,
      title: item.title ?? '',
      subject: item.subject,
      subjectName: getSubjectName(item.subject),
      // PeriodicCheckIn 批次无稳定批次状态，不展示伪造的"0"状态。
      status: item.status ? String(item.status) : null,
      thumbnailUrl: item.thumbnailImagePath
        ? resolveImageUrl(`/api/image?path=${encodeURIComponent(item.thumbnailImagePath)}&size=medium`)
        : undefined,
      // 列表只展示首张已上传图片，不在卡片上展示数量角标。
      imageCount: 0,
      imageUrls: [],
      comments: undefined,
      createdAt: item.createdAt,
      deadline: item.deadline,
      startDate: item.startDate,
      periodDays: item.periodDays,
      studentCount: item.studentCount,
      type: 'homework',
      taskType: item.homeworkType,
      gradingType: item.gradingType ?? undefined,
      maxScore: item.maxScore ?? undefined,
      planId: item.planId ?? undefined,
      vocabStats: previousStats.get(item.planId ?? undefined),
    }))
    totalCount.value = result.totalCount ?? 0
    totalPages.value = result.totalPages ?? 0

    homeworkDetails.value = {}; homeworkProgress.value = {}
    if (props.viewMode !== 'vocabulary') void loadHomeworkExtras(context)
    await enrichVocabularyPlans(context)
  } else { throw new Error('Homework list unavailable.') }
}

/** Best effort: a failed detail or progress read only leaves that card without its extras. */
const loadHomeworkExtras = async (context: ListRequest) => {
  const student = context.student
  if (!student) return
  await Promise.allSettled(recordList.value.map(async item => {
    if (item.taskType === 'PeriodicCheckIn') {
      const result = await getStudentsProgress(item.id, student, context.signal)
      const row = result.data?.find(progress => progress.studentId === student)
      if (context.current() && result.success && row) homeworkProgress.value = { ...homeworkProgress.value, [item.id]: row }
    } else if (item.taskType === 'Normal' && (item.status === '2' || item.status === '3')) {
      const result = await fetchHomeworkDetail(item.id, context.signal)
      if (context.current() && result.success && result.data?.detail) homeworkDetails.value = { ...homeworkDetails.value, [item.id]: result.data.detail }
    }
  }))
}

/** Fetch each page once, preserving only same-plan successful statistics on a retry failure. */
const enrichVocabularyPlans = async (context: ListRequest) => {
  const planIds = Array.from(new Set(recordList.value
    .filter(item => item.type === 'homework' && item.taskType === 'VocabularyPlan' && typeof item.planId === 'string')
    .map(item => item.planId as string)))
  if (!planIds.length || !context.student || !context.current()) return
  try {
    const result = await fetchPlansByIds(planIds, context.signal)
    if (!context.current()) return
    if (result.success && result.data) {
      const byId = new Map<string, VocabPlan>(result.data.map(plan => [plan.id.toLowerCase(), plan]))
      recordList.value = recordList.value.map(item => item.taskType === 'VocabularyPlan'
        ? { ...item, vocabPlan: byId.get(String(item.planId).toLowerCase()) ?? null } : item)
    }
    const stats = await fetchVocabularyPlanStats(context.student, planIds, context.signal)
    if (!context.current()) return
    const byId = new Map(stats.map(row => [row.planId.toLowerCase(), row]))
    recordList.value = recordList.value.map(item => item.taskType === 'VocabularyPlan'
      ? { ...item, vocabStats: byId.get(String(item.planId).toLowerCase()) ?? null, vocabStatsError: '' } : item)
  } catch (failure) {
    const status = failure instanceof VocabularyPlanStatsError ? failure.status : 503
    if (context.current()) recordList.value = recordList.value.map(item => item.taskType === 'VocabularyPlan'
      ? { ...item, vocabStats: [403, 404].includes(status) ? null : item.vocabStats, vocabStatsError: status === 404 ? '计划不存在' : status === 403 ? '无权查看该计划统计' : '统计暂不可用，请重试' } : item)
  }
}

const handleCardClick = (item: RecordItem) => {
  if (activeCategory.value === 'pending') {
    reviewDetailItemId.value = item.id
    showReviewDetail.value = true
  } else if (activeCategory.value === 'mistake') {
    openDetail(item)
  } else if (activeCategory.value === 'homework') {
    // 点击打卡任务卡片应打开学生进度查看面板。
    if (item.taskType === 'PeriodicCheckIn' || item.homeworkType === 'PeriodicCheckIn') {
      handleViewProgress(item.id, item.title ?? '')
    } else if (item.taskType === 'VocabularyPlan' || item.homeworkType === 'VocabularyPlan') {
      // 背单词作业卡片：打开计划详情（修改参数 / 结束 / 撤销指派入口）。
      vocabPlanId.value = typeof item.planId === 'string' ? item.planId : null
      vocabHomeworkId.value = item.id
      vocabPlanTitle.value = item.title ?? ''
      vocabPlanStartEditing.value = false
      showVocabPlanDetail.value = true
    } else {
      normalHomeworkId.value = item.id
      showNormalHomework.value = true
    }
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

const handleReviewed = () => {
  showReviewDetail.value = false
  reviewDetailItemId.value = null
  loadRecords()
  emit('reviewed')
}

const handleHomeworkReviewed = () => {
  loadRecords()
  emit('reviewed')
}

const handleViewProgress = (homeworkId: string, taskTitle = '') => {
  progressHomeworkId.value = homeworkId
  progressTaskTitle.value = taskTitle
  showTaskProgress.value = true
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
.vocabulary-toggle { width: 100%; display: flex; justify-content: space-between; align-items: center; gap: 12px; text-align: left; margin: 12px 0; padding: 18px; border: 1px solid var(--color-border); border-radius: var(--radius-sm); background: var(--color-surface-elevated); color: var(--color-text-secondary); cursor: pointer; }
.vocabulary-toggle strong { display: block; color: var(--color-text-primary); font-size: 15px; margin-bottom: 5px; }
.vocabulary-toggle small { display: block; font-size: 12px; color: var(--color-text-tertiary); }
.vocabulary-toggle > span { min-width: 0; overflow-wrap: anywhere; }
.vocabulary-toggle:hover { background: var(--color-surface-subtle); }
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

.subject-tag-count {
  margin-left: 4px;
  font-family: var(--font-mono);
  font-size: 11px;
  opacity: 0.66;
}

.section-head {
  display: flex;
  align-items: baseline;
  gap: 10px;
  margin-top: 2px;
}

.section-title {
  margin: 0;
  font-family: var(--font-display);
  font-size: 20px;
  font-weight: 600;
  letter-spacing: 0.03em;
  color: var(--color-text-primary);
}

.section-count {
  font-size: 12px;
  color: var(--color-text-muted);
}

.homework-groups {
  display: flex;
  flex-direction: column;
  gap: 20px;
}

.homework-group {
  display: flex;
  flex-direction: column;
  gap: 8px;
}

.group-header {
  display: flex;
  align-items: center;
  gap: 7px;
  margin: 0;
  font-size: 12px;
  font-weight: 500;
  letter-spacing: 0.04em;
  color: var(--color-text-tertiary);
}

.group-header::after {
  content: "";
  flex: 1;
  height: 1px;
  background: var(--color-border);
}

.group-count {
  font-family: var(--font-mono);
  font-size: 10px;
  color: var(--color-text-muted);
}

.group-items {
  display: grid;
  grid-template-columns: minmax(0, 1fr);
  gap: 10px;
  align-items: start;
}

@media (min-width: 1024px) {
  .group-items {
    grid-template-columns: repeat(2, minmax(0, 1fr));
    gap: 12px;
  }
}

.homework-filter-empty {
  margin: 0;
  padding: 24px 0;
  text-align: center;
  font-size: 13px;
  color: var(--color-text-muted);
}

.list-note {
  display: flex;
  gap: 8px;
  margin: 4px 0 0;
  padding: 11px 13px;
  border: 1px solid var(--color-border);
  border-radius: var(--radius-sm);
  background: color-mix(in srgb, var(--color-surface-subtle) 60%, transparent);
  font-size: 12.5px;
  line-height: 1.6;
  color: var(--color-text-tertiary);
}

.list-note svg {
  flex: none;
  margin-top: 3px;
}

.queue-summary {
  position: relative;
  overflow: hidden;
  display: flex;
  align-items: center;
  gap: 16px;
  padding: 16px 18px;
  border-radius: var(--radius-lg);
  background:
    radial-gradient(100% 140% at 100% 0%, rgba(218, 189, 137, 0.11), transparent 45%),
    var(--ink);
  color: var(--paper-high);
}

.queue-summary::after {
  content: "审";
  position: absolute;
  right: 14px;
  bottom: -16px;
  font-family: var(--font-display);
  font-size: 74px;
  line-height: 1;
  color: rgba(243, 239, 230, 0.05);
  pointer-events: none;
}

.queue-summary-count {
  flex: none;
  display: flex;
  flex-direction: column;
  gap: 4px;
}

.queue-summary-count b {
  font-family: var(--font-display);
  font-size: 36px;
  font-weight: 500;
  line-height: 1;
}

.queue-summary-count span {
  font-size: 11px;
  letter-spacing: 0.04em;
  color: rgba(243, 239, 230, 0.55);
  white-space: nowrap;
}

.queue-summary-text {
  position: relative;
  z-index: 1;
  min-width: 0;
}

.queue-summary-text b {
  display: block;
  font-size: 13px;
  font-weight: 500;
  color: rgba(243, 239, 230, 0.86);
}

.queue-summary-text p {
  margin: 3px 0 0;
  font-size: 12px;
  line-height: 1.55;
  color: rgba(243, 239, 230, 0.5);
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

/* The 单词 page head already names the student, so the overview header is not shown there. */
.record-list-wrapper.vocabulary-mode :deep(.vocabulary-overview > .overview-header) {
  display: none;
}

.record-list-wrapper.vocabulary-mode .list-toolbar {
  display: none;
}

.record-list-wrapper.embedded {
  width: 100%;
  max-width: none;
  gap: 12px;
}

.record-list-wrapper.embedded .vocabulary-toggle {
  margin: 0;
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
</style>
