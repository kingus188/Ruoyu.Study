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

    <!-- Subject filter tags (teacher-specific) -->
    <div v-if="(isHomeworkBoard || isMistakeBook) && teacherSubjects.length > 1" class="subject-selector">
      <div class="subject-tags">
        <button
          v-for="(option, index) in filteredSubjectOptions"
          :key="index"
          class="subject-tag-btn"
          :class="{ active: selectedSubject === option.value }"
          @click="setSelectedSubject(option.value)"
        >
          {{ option.displayName }}
          <span v-if="subjectCounts?.[option.value] != null" class="subject-tag-count">{{ subjectCounts[option.value] }}</span>
        </button>
      </div>
    </div>

    <!-- Login prompt -->
    <div v-if="!isLoggedIn" class="login-prompt-zone">
      <div class="login-prompt-card" @click="showLogin()">
        <svg class="login-prompt-icon" viewBox="0 0 24 24" fill="none" stroke-width="1.5">
          <rect x="3" y="11" width="18" height="11" rx="2" ry="2"/>
          <path d="M7 11V7a5 5 0 0 1 10 0v4"/>
        </svg>
        <div class="login-prompt-text">
          点击查看
          <span class="login-prompt-hint">登录后查看记录</span>
        </div>
      </div>
    </div>

    <template v-else>
    <!-- Homework heading, a one-line to-do summary and the status filter; all read from the loaded page. -->
    <div v-if="isHomeworkBoard" class="board-head">
      <div class="board-title">
        <h2 class="section-title">{{ selectedStudent ? `${selectedStudent.name}的作业` : '作业' }}</h2>
        <p v-if="homeworkSummary" class="board-summary" :class="{ 'has-waiting': homeworkFilters[1].count > 0 }">{{ homeworkSummary }}</p>
      </div>
      <div class="status-filter" role="group" aria-label="按状态筛选">
        <button
          v-for="filter in homeworkFilters"
          :key="filter.value"
          type="button"
          class="status-filter-btn"
          :class="[`filter-${filter.value}`, { active: homeworkFilter === filter.value, 'has-count': filter.count > 0 }]"
          :aria-pressed="homeworkFilter === filter.value"
          @click="homeworkFilter = filter.value"
        >
          {{ filter.label }}
          <span class="status-filter-count">{{ countsPending ? '' : filter.count }}</span>
        </button>
      </div>
    </div>

    <div v-if="isMistakeBook" class="section-head">
      <h2 class="section-title">{{ sectionSubjectName }}</h2>
      <span v-if="archiveGrade" class="section-count">共 {{ countsPending ? '—' : totalCount }} 道<template v-if="selectedStudent"> · {{ selectedStudent.name }}</template></span>
      <ArchiveGradePicker v-if="selectedStudent" :key="selectedStudent.id" v-model="archiveGrade" :labels="archiveGradeLabels" />
    </div>
    <MistakeWorksheetPrint
      v-if="isMistakeBook && recordList.length"
      :key="`${selectedStudent?.id}:${selectedSubject}`"
      ref="worksheetPrinter"
      :fetcher="apiFetch"
      :student-id="selectedStudent?.id || ''"
      :records="recordList"
      :student-name="selectedStudent?.name"
      :subject-name="sectionSubjectName"
      :load-all="loadAllMistakeRecordsForPrint"
    />

    <p v-if="listError" class="ip-alert" role="alert">{{ listError }} <button type="button" @click="loadRecords">重试列表</button></p>
    <div class="record-list-container">
      <Transition name="content-fade" mode="out-in">
        <div v-if="isLoading" key="loading">
          <SkeletonCard :variant="isHomeworkBoard ? 'homework-rows' : 'record'" :count="isHomeworkBoard ? 5 : 3" />
        </div>
        <EmptyState
          v-else-if="isMistakeBook && selectedStudent && !archiveGrade"
          key="choose-grade"
          icon="inbox"
          title="请选择年级"
          description="选择年级后即可查看该学生的错题。"
        />
        <EmptyState
          v-else-if="recordList.length === 0 && isHomeworkBoard && !listError"
          key="empty-homework"
          icon="inbox"
          title="当前学生暂无作业"
          description="可以新建通用作业或打卡任务。"
        />
        <EmptyState
          v-else-if="recordList.length === 0 && !listError"
          key="empty"
          :icon="emptyStateIcon"
          :title="emptyStateTitle"
          :description="emptyStateDesc"
        />
        <div v-else-if="isHomeworkBoard" key="homework" class="homework-groups">
          <section v-for="group in homeworkGroups" :key="group.value" class="homework-group">
            <h3 class="group-header" :class="`group-${group.value}`">
              <i class="group-dot" aria-hidden="true"></i>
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
                :nudge="homeworkNudgeRequest(item)"
                :hide-subject="selectedSubject != null || teacherSubjects.length <= 1"
                @click="handleCardClick"
              />
            </div>
          </section>
          <p v-if="homeworkGroups.length === 0 && (recordList.length > 0 || !listError)" class="homework-filter-empty">当前筛选下没有任务</p>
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

    <p v-if="isMistakeBook && !isLoading" class="list-note">
      <svg width="14" height="14" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.8" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true"><circle cx="12" cy="12" r="9"/><path d="M12 11v5M12 8h.01"/></svg>
      <span>错题本为已确认错题，教师不能在这里删除。</span>
    </p>
    </template>

    <ImagePreview
      v-model:visible="showImagePreview"
      :gallery-gestures="showDetail"
      :image-urls="previewImageUrls"
      :original-urls="previewOriginalUrls"
      :initial-index="previewImageIndex"
    />

    <RecordDetail
      :visible="showDetail"
      :record="selectedRecord"
      :detail-data="detailData"
      :loading="detailLoading" :error="detailError" @retry="selectedRecord && openDetail(selectedRecord)"
      @close="showImagePreview ? showImagePreview = false : closeDetail()"
      @open-preview="openDetailPreview"
    />

    <CreateTaskModal
      :visible="showCreateTask"
      :initial-task-type="createTaskInitialType"
      @close="showCreateTask = false"
      @created="loadRecords"
    />

    <TaskProgressModal
      :visible="showTaskProgress"
      :homework-id="progressHomeworkId"
      :student-id="selectedStudent?.id ?? null"
      :task-title="progressTaskTitle"
      @changed="loadRecords"
      @close="showTaskProgress = false"
    />
    <NormalHomeworkReviewModal
      :visible="showNormalHomework"
      :homework-id="normalHomeworkId"
      :student-id="selectedStudent?.id ?? null"
      :student-name="selectedStudent?.name ?? null"
      @close="showNormalHomework = false"
      @reviewed="handleHomeworkReviewed"
    />
  </div>
</template>

<script setup lang="ts">
import { ref, computed, watch, onBeforeMount, onMounted, onUnmounted, nextTick } from 'vue'
import { useAuth } from '@/composables/useAuth'
import { useEnumOptions } from '@/composables/useEnumOptions'
import { useHomework, type HomeworkListItem, type StudentProgress, type TaskType } from '@/composables/useHomework'
import { useNavBadges } from '@/composables/useNavBadges'
import { useToast } from '@shared/composables/useToast'
import type { RecordItem } from '@/types'
import RecordCard from './RecordCard.vue'
import ArchiveGradePicker from './ArchiveGradePicker.vue'
import HomeworkCard from './HomeworkCard.vue'
import { studentLink, type NudgeRequest } from '@/composables/useNudge'
import { homeworkNudge, nudgeKey } from '@/utils/nudge'
import CreateTaskModal from './CreateTaskModal.vue'
import TaskProgressModal from './TaskProgressModal.vue'
import NormalHomeworkReviewModal from './NormalHomeworkReviewModal.vue'
import ImagePreview from '@shared/components/data/ImagePreview.vue'
import RecordDetail from '@shared/components/data/RecordDetail.vue'
import MistakeWorksheetPrint from '@shared/components/data/MistakeWorksheetPrint.vue'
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
}>(), {
  category: 'mistake',
  embedded: false,
})

const { isLoggedIn, selectedStudent, apiFetch, teacherSubjects, selectedSubject, setSelectedSubject, showLogin } = useAuth()
const { enumOptions, loadEnumOptions, getSubjectName } = useEnumOptions()
const { fetchTeacherTasks, fetchHomeworkDetail, getStudentsProgress } = useHomework()
const { publishHomeworkSubmittedCount } = useNavBadges()
const { showToast } = useToast()

const recordList = ref<RecordItem[]>([])
const isLoading = ref(false)
/** Until the first page of a student arrives, totals are unknown rather than zero. */
const countsPending = computed(() => isLoading.value && recordList.value.length === 0)
const listError = ref('')
let listGeneration = 0
let listController: AbortController | null = null
let disposed = false
interface ListRequest { signal: AbortSignal; current: () => boolean; student: string | null; subject: number | null; grade: number; page: number }
const invalidateList = () => { listGeneration++; listController?.abort(); listController = null; isLoading.value = false }
const clearStudentData = () => {
  closeDetail()
  recordList.value = []; totalCount.value = 0; totalPages.value = 0; listError.value = ''; subjectCounts.value = null
  homeworkDetails.value = {}; homeworkProgress.value = {}; homeworkFilter.value = 'all'
}

const totalCount = ref(0)
const currentPage = ref(1)
const pageSize = ref(20)
const totalPages = ref(0)

const activeCategory = ref(props.category)

const isMistakeBook = computed(() => activeCategory.value === 'mistake')
const isHomeworkBoard = computed(() => activeCategory.value === 'homework')
const archiveGradeLabels = ['小一', '小二', '小三', '小四', '小五', '小六', '初一', '初二', '初三', '高一', '高二', '高三']
const studentGrade = computed(() => {
  const grade = Number(selectedStudent.value?.grade)
  return Number.isInteger(grade) && grade >= 1 && grade <= archiveGradeLabels.length ? grade : 0
})
const gradeOverride = ref<number | null>(null)
const archiveGrade = computed({
  get: () => isMistakeBook.value ? gradeOverride.value ?? studentGrade.value : 0,
  set: (grade: number) => { gradeOverride.value = grade },
})
watch(() => selectedStudent.value?.id, () => { gradeOverride.value = null }, { flush: 'sync' })

// Homework groups: submitted, ongoing (pending work and check-ins), and reviewed.
type HomeworkGroup = 'submitted' | 'ongoing' | 'reviewed'
const HOMEWORK_GROUP_LABELS: Record<HomeworkGroup, string> = { submitted: '待批阅', ongoing: '进行中', reviewed: '已批阅' }
const homeworkFilter = ref<'all' | HomeworkGroup>('all')
const homeworkGroupOf = (item: RecordItem): HomeworkGroup => {
  if (item.taskType === 'PeriodicCheckIn') return 'ongoing'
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
/** Waiting submissions first, then overdue work the student has not handed in. */
const homeworkSummary = computed(() => {
  if (isLoading.value || recordList.value.length === 0) return ''
  const waiting = recordList.value.filter(item => homeworkGroupOf(item) === 'submitted').length
  const now = Date.now()
  const overdue = recordList.value.filter(item => item.taskType !== 'PeriodicCheckIn' && item.status === '1'
    && typeof item.deadline === 'string' && !!item.deadline && new Date(item.deadline).getTime() < now).length
  const parts = [waiting ? `${waiting} 份待批阅` : '没有待批阅的作业']
  if (overdue) parts.push(`${overdue} 份已过截止未提交`)
  return parts.join(' · ')
})
const homeworkGroups = computed(() => (Object.keys(HOMEWORK_GROUP_LABELS) as HomeworkGroup[])
  .filter(value => homeworkFilter.value === 'all' || homeworkFilter.value === value)
  .map(value => ({ value, label: HOMEWORK_GROUP_LABELS[value], items: recordList.value.filter(item => homeworkGroupOf(item) === value) }))
  .filter(group => group.items.length > 0))

// Card extras the homework list does not carry, read in the background per card.
const homeworkDetails = ref<Record<string, HomeworkListItem['detail']>>({})
const homeworkProgress = ref<Record<string, StudentProgress>>({})

// Mistake archive size per authorized subject, read as page totals; null until known.
const subjectCounts = ref<Record<number, number> | null>(null)
const sectionSubjectName = computed(() => selectedSubject.value == null
  ? '全部学科'
  : enumOptions.value.subjects.find(option => option.value === selectedSubject.value)?.displayName ?? '错题')

const showImagePreview = ref(false)
const previewImageUrls = ref<string[]>([])
const previewOriginalUrls = ref<string[]>([])
const previewImageIndex = ref(0)
const worksheetPrinter = ref<InstanceType<typeof MistakeWorksheetPrint> | null>(null)

const showDetail = ref(false)
const selectedRecord = ref<RecordItem | null>(null)
const detailLoading = ref(false)
const detailError = ref('')
let detailRequest: AbortController | null = null
const detailData = ref<RecordItem | null>(null)


const showCreateTask = ref(false)
const createTaskInitialType = ref<TaskType | undefined>(undefined)
const showTaskProgress = ref(false)
const progressHomeworkId = ref<string | null>(null)
const progressTaskTitle = ref('')
const showNormalHomework = ref(false)
const normalHomeworkId = ref<string | null>(null)

// 新建任务。
const openCreateTask = (type?: TaskType) => {
  createTaskInitialType.value = type
  showCreateTask.value = true
}

const categoryBtnRefs = ref<HTMLButtonElement[]>([])
const sliderStyle = ref<Record<string, string>>({})

const categoryFilters: CategoryFilter[] = [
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

// Start the first read before the first render, so the list opens on its skeleton instead of fading out an empty state.
onBeforeMount(() => {
  if (isLoggedIn.value) void loadRecords()
})
onMounted(() => window.addEventListener('resize', handleResize))

onUnmounted(() => {
  disposed = true
  detailRequest?.abort()
  invalidateList()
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

const emptyStateIcon = computed(() => {
  const map: Record<string, 'inbox' | 'search'> = {
    mistake: 'search',
    homework: 'inbox',
  }
  return map[activeCategory.value] || 'inbox'
})

const emptyStateTitle = computed(() => {
  const map: Record<string, string> = {
    mistake: '暂无错题记录',
    homework: '暂无作业记录',
  }
  return map[activeCategory.value] || '暂无记录'
})

const emptyStateDesc = computed(() => {
  const map: Record<string, string> = {
    mistake: '审核通过的错题将显示在这里',
    homework: '作业记录将显示在这里',
  }
  return map[activeCategory.value] || ''
})

watch(() => [isLoggedIn.value, selectedStudent.value?.id, selectedSubject.value, archiveGrade.value] as const, (next, previous) => {
  invalidateList()
  if (!next[0] || next[1] !== previous?.[1] || next[3] !== previous?.[3]) clearStudentData()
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
  if (!isLoggedIn.value || !selectedStudent.value || disposed) { clearStudentData(); return }
  if (isMistakeBook.value && !archiveGrade.value) return
  const controller = new AbortController()
  listController = controller
  const generation = listGeneration
  const student = selectedStudent.value?.id ?? null
  const subject = selectedSubject.value
  const grade = archiveGrade.value
  const page = currentPage.value
  const category = activeCategory.value
  const context: ListRequest = { signal: controller.signal, student, subject, grade, page,
    current: () => !disposed && !controller.signal.aborted && isLoggedIn.value && generation === listGeneration &&
      student === (selectedStudent.value?.id ?? null) && subject === selectedSubject.value && page === currentPage.value && category === activeCategory.value }
  const startTime = Date.now()
  isLoading.value = true
  listError.value = ''
  try {
    if (category === 'mistake') {
      await loadMistakeRecords(context)
      if (context.current()) void loadSubjectCounts(context)
      return
    }
    if (category === 'homework') await loadHomeworkRecords(context)
    if (!context.current()) return
    const elapsed = Date.now() - startTime
    if (elapsed < MIN_LOADING_TIME) await new Promise(resolve => setTimeout(resolve, MIN_LOADING_TIME - elapsed))
  } catch (error) {
    if (context.current() && !(error instanceof DOMException && error.name === 'AbortError')) listError.value = '列表暂不可用，请重试'
  } finally { if (context.current()) isLoading.value = false }
}

defineExpose({ refresh: loadRecords, openCreateTask })

/** Read the total for each assigned subject; a failure only hides the numbers. */
const loadSubjectCounts = async (context: ListRequest) => {
  const studentId = context.student
  if (!studentId) return
  const pageTotal = async (subject: number) => {
    const params = new URLSearchParams({ page: '1', pageSize: '1' })
    params.set('grade', String(context.grade))
    params.append('studentId', studentId)
    params.append('subject', subject.toString())
    const response = await apiFetch(`/api/mistake/list?${params}`, { signal: context.signal })
    const result = await response.json()
    if (!result.success) throw new Error('Count unavailable.')
    return Number(result.total) || 0
  }
  const subjects = teacherSubjects.value.length > 1 ? [...teacherSubjects.value] : []
  try {
    const perSubject = await Promise.all(subjects.map(subject => pageTotal(subject)))
    if (!context.current()) return
    subjectCounts.value = Object.fromEntries(subjects.map((subject, i) => [subject, perSubject[i]]))
  } catch {
    if (context.current()) subjectCounts.value = null
  }
}

const mapMistakeRecord = (item: RecordItem): RecordItem => ({
  ...item,
  thumbnailUrl: resolveImageUrl(item.thumbnailUrl || item.imageUrl),
  imageUrl: resolveImageUrl(item.imageUrl),
  imageUrls: (item.imageUrls || []).map((url: string) => resolveImageUrl(url)).filter(Boolean) as string[],
  imageCount: item.imageCount || 1,
  subject: typeof item.subjectName === 'string' ? item.subjectName : item.subject,
  type: 'mistake',
  status: String(item.status),
})

const loadMistakeRecords = async (context: ListRequest) => {
  const params = new URLSearchParams({
    page: context.page.toString(),
    pageSize: pageSize.value.toString(),
  })
  if (context.student) params.append('studentId', context.student)
  params.set('grade', String(context.grade))
  if (context.subject != null) {
    params.append('subject', context.subject.toString())
  }

  const response = await apiFetch(`/api/mistake/list?${params}`, { signal: context.signal })
  const result = await response.json()
  if (!context.current()) return

  if (result.success) {
    recordList.value = (result.data || []).map(mapMistakeRecord)
    totalCount.value = result.total || 0
    totalPages.value = result.totalPages || 0
  } else { throw new Error('List unavailable.') }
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
    subject: context.subject ?? undefined,
    page: context.page,
    size: pageSize.value,
  }, context.signal)
  if (!context.current()) return

  if (result.success && result.items) {
    if (result.items.some(item => !['Normal', 'PeriodicCheckIn'].includes(item.homeworkType))) throw new Error('Unsupported homework type.')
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
      assignedAt: item.assignedAt,
      deadline: item.deadline,
      startDate: item.startDate,
      periodDays: item.periodDays,
      studentCount: item.studentCount,
      type: 'homework',
      taskType: item.homeworkType,
      gradingType: item.gradingType ?? undefined,
      maxScore: item.maxScore ?? undefined,
    }))
    totalCount.value = result.totalCount ?? 0
    totalPages.value = result.totalPages ?? 0
    // The task list response carries status counts, so the submitted-homework badge rides along
    // instead of a separate status=2&page=1&size=1 round trip.
    publishHomeworkSubmittedCount(result.statusCounts ? Number(result.statusCounts[2]) || 0 : null)

    homeworkDetails.value = {}; homeworkProgress.value = {}
    void loadHomeworkExtras(context)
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

/** 催一下 on a normal homework the current student has not submitted; check-ins remind from their detail. */
const homeworkNudgeRequest = (item: RecordItem): NudgeRequest | null => {
  const student = selectedStudent.value
  if (!student?.name || item.taskType !== 'Normal') return null
  const text = homeworkNudge({ title: item.title, status: Number(item.status), deadline: item.deadline }, student.name,
    studentLink({ go: 'homework', student: student.id, id: item.id }), new Date())
  return text ? { key: nudgeKey('homework', student.id, item.id), studentName: student.name, text } : null
}

const handleCardClick = (item: RecordItem) => {
  if (activeCategory.value === 'mistake') {
    openDetail(item)
  } else if (activeCategory.value === 'homework') {
    // 点击打卡任务卡片应打开学生进度查看面板。
    if (item.taskType === 'PeriodicCheckIn' || item.homeworkType === 'PeriodicCheckIn') {
      handleViewProgress(item.id, item.title ?? '')
    } else {
      normalHomeworkId.value = item.id
      showNormalHomework.value = true
    }
  }
}

function closeDetail() {
  detailRequest?.abort()
  detailRequest = null
  showDetail.value = false
  detailData.value = null
  selectedRecord.value = null
}

const openDetail = async (item: RecordItem) => {
  detailRequest?.abort()
  const request = new AbortController()
  detailRequest = request
  detailError.value = ''
  selectedRecord.value = item
  showDetail.value = true
  detailLoading.value = true
  detailData.value = null

  try {
    const response = await apiFetch(`/api/mistake/${item.id}`, { signal: request.signal })
    const result = await response.json()
    if (request.signal.aborted) return
    if (!response.ok || !result.success || !result.data) throw new Error('Mistake detail unavailable')
    detailData.value = {
      ...result.data,
      subjectName: result.data.subjectName || result.data.subject,
      gradeName: result.data.gradeName || result.data.grade,
      type: 'mistake',
      imageUrls: result.data.imageUrls || (result.data.imageUrl ? [result.data.imageUrl] : []),
      thumbnailUrls: result.data.thumbnailUrls || (result.data.thumbnailUrl ? [result.data.thumbnailUrl] : []),
    }
  } catch {
    if (!request.signal.aborted) detailError.value = '暂时无法读取这道错题。'
  } finally {
    if (!request.signal.aborted) detailLoading.value = false
  }
}

const openDetailPreview = (urls: string[], index: number) => {
  const details = detailData.value
  previewImageUrls.value = (details?.fullscreenUrls || urls).map(url => resolveImageUrl(url) || '')
  previewOriginalUrls.value = (details?.originalUrls || []).map(url => resolveImageUrl(url) || '')
  previewImageIndex.value = index
  showImagePreview.value = true
}

const handleHomeworkReviewed = () => {
  // The reloaded task list publishes the fresh submitted-homework badge (useNavBadges).
  loadRecords()
}

const handleViewProgress = (homeworkId: string, taskTitle = '') => {
  progressHomeworkId.value = homeworkId
  progressTaskTitle.value = taskTitle
  showTaskProgress.value = true
}

const openImageViewer = (item: RecordItem) => {
  const urls = (item.fullscreenUrls || item.imageUrls)?.map(url => resolveImageUrl(url) || '')
  previewOriginalUrls.value = (item.originalUrls || []).map(url => resolveImageUrl(url) || '')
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
  flex-wrap: wrap;
  align-items: center;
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

/* Homework board: heading and summary on the left, the status filter as one segmented control. */
.board-head {
  display: flex;
  flex-wrap: wrap;
  align-items: flex-end;
  justify-content: space-between;
  gap: 12px 20px;
  margin-top: 2px;
}
.board-title { min-width: 0; }
.board-summary {
  display: flex;
  align-items: center;
  gap: 7px;
  margin: 5px 0 0;
  font-size: 13px;
  color: var(--color-text-tertiary);
}
.board-summary::before {
  content: "";
  width: 7px;
  height: 7px;
  border-radius: 50%;
  background: var(--color-accent-green);
}
.board-summary.has-waiting { color: var(--color-text-secondary); }
.board-summary.has-waiting::before { background: var(--color-accent-blue); box-shadow: 0 0 0 3px var(--color-accent-blue-bg); }

.status-filter {
  display: flex;
  gap: 2px;
  padding: 3px;
  border: 1px solid var(--color-border);
  border-radius: var(--radius-full);
  background: var(--color-surface-subtle);
}
.status-filter-btn {
  display: inline-flex;
  align-items: center;
  justify-content: center;
  gap: 6px;
  min-height: 32px;
  padding: 0 14px;
  border: 0;
  border-radius: var(--radius-full);
  background: transparent;
  color: var(--color-text-secondary);
  font: inherit;
  font-size: 13px;
  font-weight: 500;
  white-space: nowrap;
  cursor: pointer;
  transition: background-color 0.2s var(--ease-out-quart), color 0.2s var(--ease-out-quart), box-shadow 0.2s var(--ease-out-quart);
}
.status-filter-btn:hover { color: var(--color-text-primary); }
.status-filter-btn.active {
  background: var(--color-surface-elevated);
  color: var(--color-text-primary);
  font-weight: 600;
  box-shadow: 0 1px 2px rgb(0 0 0 / 0.08), 0 0 0 1px var(--color-border);
}
.status-filter-btn:focus-visible { outline: 2px solid var(--color-brand); outline-offset: 1px; }
.status-filter-count {
  min-width: 18px;
  height: 18px;
  padding: 0 5px;
  border-radius: var(--radius-full);
  background: color-mix(in srgb, var(--color-text-primary) 7%, transparent);
  font-size: 11px;
  font-weight: 600;
  line-height: 18px;
  text-align: center;
  font-variant-numeric: tabular-nums;
}
/* Waiting submissions keep their count visible from any filter. */
.filter-submitted.has-count .status-filter-count { background: var(--color-accent-blue); color: var(--color-surface-elevated); }
@media (prefers-reduced-motion: reduce) { .status-filter-btn { transition: none; } }

@media (max-width: 767px) {
  .board-head { align-items: stretch; flex-direction: column; }
  .status-filter-btn { flex: 1; padding: 0 6px; }
}

.homework-groups {
  display: flex;
  flex-direction: column;
  gap: 28px;
  padding-top: 12px;
}

.homework-group {
  display: flex;
  flex-direction: column;
  gap: 12px;
}

.group-header {
  display: flex;
  align-items: center;
  gap: 8px;
  margin: 0;
  font-family: var(--font-display);
  font-size: 15px;
  font-weight: 600;
  letter-spacing: 0.04em;
  color: var(--color-text-primary);
}

.group-dot {
  width: 8px;
  height: 8px;
  border-radius: 50%;
  background: var(--color-text-muted);
}
.group-submitted .group-dot { background: var(--color-accent-blue); }
.group-ongoing .group-dot { background: var(--color-accent-yellow); }
.group-reviewed .group-dot { background: var(--color-accent-green); }

.group-header::after {
  content: "";
  flex: 1;
  height: 1px;
  margin-left: 6px;
  background: var(--color-border);
}

.group-count {
  min-width: 20px;
  height: 20px;
  padding: 0 6px;
  border-radius: var(--radius-full);
  background: var(--color-surface-subtle);
  font-family: var(--font-sans);
  font-size: 11.5px;
  font-weight: 600;
  line-height: 20px;
  text-align: center;
  color: var(--color-text-secondary);
  font-variant-numeric: tabular-nums;
}

/* One surface per group; rows are separated by inset hairlines. */
.group-items {
  display: flex;
  flex-direction: column;
  border: 1px solid var(--color-border);
  border-radius: 16px;
  background: var(--color-surface-elevated);
  box-shadow: var(--shadow-rest);
}
.group-items > :deep(.homework-card-shell + .homework-card-shell) { box-shadow: inset 0 1px 0 var(--color-border-subtle); }
.group-items > :deep(.homework-card-shell:first-child) { border-radius: 15px 15px 0 0; }
.group-items > :deep(.homework-card-shell:last-child) { border-radius: 0 0 15px 15px; }
.group-items > :deep(.homework-card-shell:only-child) { border-radius: 15px; }

/* The loading placeholder follows the board's own spacing. */
.record-list-container :deep(.skeleton-homework) { gap: 12px; padding-top: 12px; }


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

.record-list-container {
  display: flex;
  flex-direction: column;
  gap: 12px;
}

/* The empty slip starts where the first card would, below the same gap the skeleton keeps. */
.record-list-container > .empty-state { margin-top: 12px; }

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
