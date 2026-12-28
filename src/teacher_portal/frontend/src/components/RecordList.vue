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

    <!-- Subject filter tags (teacher-specific). On the homework board the to-do summary and the type switch share their line. -->
    <div v-if="showSubjects || (isHomeworkBoard && isLoggedIn)" class="list-controls">
      <div v-if="showSubjects" class="ip-chips" role="group" aria-label="按学科筛选">
        <button
          v-for="(option, index) in filteredSubjectOptions"
          :key="index"
          type="button"
          class="ip-chip subject-tag-btn"
          :aria-pressed="selectedSubject === option.value"
          @click="setSelectedSubject(option.value)"
        >
          {{ option.displayName }}
          <span v-if="subjectCounts?.[option.value] != null" class="subject-tag-count">{{ subjectCounts[option.value] }}</span>
        </button>
      </div>
      <template v-if="isHomeworkBoard && isLoggedIn">
        <p class="board-summary" :class="{ 'has-waiting': homeworkFilters[1].count > 0, 'is-blank': !homeworkSummary }">{{ homeworkSummary || '&nbsp;' }}</p>
        <PracticeTypeSwitch v-model="practiceType" class="board-type" />
      </template>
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
    <PracticeBook v-if="activeCategory === 'mistake' && selectedStudent && isLoggedIn"
      :key="selectedStudent.id" ref="practiceBook" teacher
      :student-id="selectedStudent.id" :fetcher="apiFetch" @ready="practiceReady=$event" @probing="practiceProbing=$event" @original="openOriginal"/>
    <template v-if="showArchive">
    <!-- The top bar and the page heading already name the student and the page; the board's own title is for screen readers. -->
    <template v-if="isHomeworkBoard">
      <h2 ref="boardNameRef" class="section-title board-name" tabindex="-1">{{ selectedStudent ? `${selectedStudent.name}的作业` : '作业' }}</h2>
      <div v-glide="'line'" class="ip-tabs" role="group" aria-label="按状态筛选">
        <button
          v-for="filter in homeworkFilters"
          :key="filter.value"
          type="button"
          class="status-filter-btn"
          :data-tone="filter.value === 'submitted' ? 'blue' : undefined"
          :aria-pressed="homeworkFilter === filter.value"
          @click="homeworkFilter = filter.value"
        >
          {{ filter.label }}
          <span class="ip-tab-count" :class="{ 'is-zero': !filter.count, 'is-unknown': tabsUnknown }">{{ !tabsUnknown ? filter.count : listError || practiceOnly ? '–' : '' }}</span>
        </button>
      </div>
    </template>

    <div v-if="isMistakeBook" class="section-head ip-section-head">
      <h2 class="section-title ip-section-title">{{ sectionSubjectName }}</h2>
      <span v-if="archiveGrade" class="section-count">共 {{ countsUnknown ? '–' : totalCount }} 道<template v-if="selectedStudent"> · {{ selectedStudent.name }}</template></span>
      <ArchiveGradePicker v-if="selectedStudent" :key="selectedStudent.id" v-model="archiveGrade" :labels="archiveGradeLabels" />
    </div>

    <p v-if="listError && !practiceOnly" class="ip-alert" role="alert">{{ listError }} <button type="button" aria-label="重试列表" @click="retryList">重试</button></p>
    <p v-if="practiceOnly && practiceState === 'failed'" class="ip-alert" role="alert">暂时读不到错题重练 <button type="button" @click="changed">重试</button></p>
    <div ref="listTopRef" class="record-list-container">
      <Transition name="content-fade" mode="out-in">
        <div v-if="practiceOnly ? practiceState === 'loading' : isLoading" key="loading">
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
          v-else-if="homeworkFilters[0]!.count === 0 && isHomeworkBoard && !listError && !practiceUnread"
          key="empty-homework"
          icon="inbox"
          :title="practiceOnly ? '暂无错题重练' : practiceType === 'ordinary' && practiceRows.length ? '暂无普通作业' : '当前学生暂无作业'"
          :description="practiceOnly ? '布置给这位学生的错题重练会出现在这里。' : '可以新建通用作业或打卡任务。'"
        />
        <EmptyState
          v-else-if="isMistakeBook && recordList.length === 0 && !listError"
          key="empty"
          :icon="emptyStateIcon"
          :title="emptyStateTitle"
          :description="emptyStateDesc"
        />
        <div v-else-if="isHomeworkBoard" key="homework" class="homework-groups">
          <section v-for="group in homeworkGroups" :key="group.value" class="homework-group">
            <h3 class="ip-group-title" :data-tone="{ submitted: 'blue', ongoing: 'yellow', reviewed: 'green' }[group.value]">
              {{ group.label }}
              <span class="ip-group-count">{{ groupCountText(group) }}</span>
            </h3>
            <div class="group-items">
              <PracticeCard v-for="task in group.practice" :key="task.id" class="homework-card-shell" :task="task" teacher
                :hide-subject="selectedSubject != null || teacherSubjects.length <= 1"
                @open="practiceId = task.id" />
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
          <EmptyState v-if="homeworkGroups.length === 0 && !practiceUnread && (!listError || (recordList.length > 0 && !multiPage))" :icon="allReviewed ? 'check' : 'search'" :title="allReviewed ? '都批完了' : '当前筛选下没有任务'"
            :description="allReviewed ? '学生提交新的作业后会出现在这里。' : homeworkFilter === 'ongoing' && !practiceOnly && multiPage ? '进行中的任务在其他页，可以翻页查看。' : undefined" />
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

    <ListPagination
      v-if="totalPages > 1 && (isMistakeBook || !practiceOnly) && !(isHomeworkBoard && listError && !homeworkGroups.length)"
      :current-page="currentPage"
      :total-pages="totalPages"
      :label="isHomeworkBoard ? '作业分页' : '错题分页'"
      @change="goToPage"
    />

    </template>
    </template>

    <ImagePreview
      v-model:visible="showImagePreview"
      v-model:index="previewImageIndex"
      :gallery-gestures="showDetail"
      :image-urls="previewImageUrls"
      :thumbnail-urls="previewThumbnailUrls"
      :original-urls="previewOriginalUrls"
      :initial-index="previewImageIndex"
      :return-to="() => showDetail ? recordDetail?.resume() : null"
    />

    <RecordDetail
      ref="recordDetail"
      :visible="showDetail"
      :record="selectedRecord"
      :detail-data="detailData"
      :preview-index="previewImageIndex"
      :loading="detailLoading" :error="detailError" @retry="selectedRecord && openDetail(selectedRecord)"
      @close="showImagePreview ? showImagePreview = false : closeDetail()"
      @open-preview="openDetailPreview"
    >
      <template #practice>
        <PracticeActions v-if="practiceBook && practiceRow" detail :row="practiceRow"
          :busy="practiceBook.busy" :error="practiceBook.error"
          @toggle="practiceBook?.toggle($event)" @history="practiceBook?.history($event)" />
      </template>
    </RecordDetail>

    <PracticeTask v-if="practiceId && selectedStudent" :id="practiceId" teacher
      :student-id="selectedStudent.id" :fetcher="apiFetch" @close="closePractice" />

    <CreateTaskModal
      :visible="showCreateTask"
      :initial-task-type="createTaskInitialType"
      @close="showCreateTask = false"
      @created="handleTaskCreated"
    />

    <TaskProgressModal
      :visible="showTaskProgress"
      :homework-id="progressHomeworkId"
      :student-id="selectedStudent?.id ?? null"
      :task-title="progressTaskTitle"
      @changed="loadRecords()"
      @close="showTaskProgress = false"
    />
    <NormalHomeworkReviewModal
      :visible="showNormalHomework"
      :homework-id="normalHomeworkId"
      :student-id="selectedStudent?.id ?? null"
      :student-name="selectedStudent?.name ?? null"
      :title="normalHomeworkTitle"
      :next="nextReview"
      :next-loading="findingNext"
      @close="closeReview"
      @reviewed="handleHomeworkReviewed"
      @next="openNextReview"
    />
  </div>
</template>

<script setup lang="ts">
import PracticeTask from '@shared/components/practice/PracticeTask.vue'
import PracticeCard from '@shared/components/practice/PracticeCard.vue'
import PracticeTypeSwitch from '@shared/components/practice/PracticeTypeSwitch.vue'
import { usePractice } from '@shared/components/practice/feed'
import { changed } from '@shared/components/practice/practice'

import { ref, computed, watch, onBeforeMount, onMounted, onUnmounted, nextTick } from 'vue'
import { useAuth } from '@/composables/useAuth'
import { useEnumOptions } from '@/composables/useEnumOptions'
import { useHomework, type HomeworkCardDetail, type HomeworkCardProgress, type HomeworkListItem, type TaskType } from '@/composables/useHomework'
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
import PracticeBook from '@shared/components/practice/PracticeBook.vue'
import PracticeActions from '@shared/components/practice/PracticeActions.vue'
import EmptyState from '@shared/components/data/EmptyState.vue'
import SkeletonCard from '@shared/components/common/SkeletonCard.vue'
import ListPagination from '@shared/components/common/ListPagination.vue'
import { resolveImageUrl } from '@shared/utils/url'
import { vGlide } from '@shared/utils/glide'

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
const listError = ref('')
/** Until a first page of a student arrives, totals are unknown rather than zero, whether the read is on its way or has failed. */
const countsUnknown = computed(() => recordList.value.length === 0 && (isLoading.value || !!listError.value))
let listGeneration = 0
let listController: AbortController | null = null
let disposed = false
interface ListRequest { signal: AbortSignal; current: () => boolean; student: string | null; subject: number | null; grade: number; page: number }
const invalidateList = () => { listGeneration++; listController?.abort(); listController = null; isLoading.value = false }
const clearStudentData = () => {
  closeDetail()
  recordList.value = []; totalCount.value = 0; totalPages.value = 0; listError.value = ''; subjectCounts.value = null
  homeworkDetails.value = {}; homeworkProgress.value = {}; homeworkFilter.value = 'all'
  boardTotal.value = 0; statusTotals.value = null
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
const { type: practiceType, only: practiceOnly, active: practiceFeed, practiceId, closePractice, state: practiceState } = usePractice(
  () => isHomeworkBoard.value && isLoggedIn.value ? selectedStudent.value?.id : undefined,
)
/** 错题重练 alone counts its own feed, which is read apart from the homework list. */
const practiceUnread = computed(() => practiceOnly.value && practiceState.value !== 'ready')
const tabsUnknown = computed(() => practiceOnly.value ? practiceUnread.value : countsUnknown.value)
const regularRows = computed(() => practiceOnly.value ? [] : recordList.value)
const practiceRows = computed(() => practiceFeed.value.filter(r => selectedSubject.value == null || r.subject === Number(selectedSubject.value)))
const practiceGroup = (state:string): HomeworkGroup => state === 'pending' ? 'ongoing' :
  ['completed','canceled'].includes(state) ? 'reviewed' : 'submitted'
/**
 * A board longer than one page. Its tabs then count every page from the server's totals, and 待批阅 and 已批阅
 * ask the server for their own pages; check-ins carry no status, so 进行中 still sorts the loaded page.
 */
const boardTotal = ref(0)
const statusTotals = ref<Record<number, number> | null>(null)
const multiPage = computed(() => isHomeworkBoard.value && boardTotal.value > pageSize.value && !!statusTotals.value)
const serverStatus = computed(() => multiPage.value && !practiceOnly.value
  ? ({ submitted: 2, reviewed: 3 } as Record<string, number>)[homeworkFilter.value] : undefined)
const serverCount = (group: HomeworkGroup) => {
  const submitted = Number(statusTotals.value?.[2]) || 0, reviewed = Number(statusTotals.value?.[3]) || 0
  return group === 'submitted' ? submitted : group === 'reviewed' ? reviewed : Math.max(0, boardTotal.value - submitted - reviewed)
}
const homeworkFilters = computed(() => {
  const counts = { submitted: 0, ongoing: 0, reviewed: 0 }
  practiceRows.value.forEach(item => { counts[practiceGroup(item.state)]++ })
  if (multiPage.value && !practiceOnly.value) (Object.keys(counts) as HomeworkGroup[]).forEach(group => { counts[group] += serverCount(group) })
  else regularRows.value.forEach(item => { counts[homeworkGroupOf(item)]++ })
  return [
    { value: 'all' as const, label: '全部', count: counts.submitted + counts.ongoing + counts.reviewed },
    ...(Object.keys(HOMEWORK_GROUP_LABELS) as HomeworkGroup[]).map(value => ({ value, label: HOMEWORK_GROUP_LABELS[value], count: counts[value] })),
  ]
})
const showSubjects = computed(() => (isHomeworkBoard.value || (isMistakeBook.value && showArchive.value)) && teacherSubjects.value.length > 1)
/** Waiting submissions first, then overdue work the student has not handed in. */
const homeworkSummary = computed(() => {
  if (isLoading.value || homeworkFilters.value[0]!.count === 0) return ''
  const waiting = homeworkFilters.value[1]!.count
  const now = Date.now()
  // Overdue work is found row by row, so it is left out while the rows are only part of the board.
  const overdue = multiPage.value ? 0 : regularRows.value.filter(item => item.taskType !== 'PeriodicCheckIn' && item.status === '1'
    && typeof item.deadline === 'string' && !!item.deadline && new Date(item.deadline).getTime() < now).length
  const parts = [waiting ? `${waiting} 份待批阅` : '没有待批阅的作业']
  if (overdue) parts.push(`${overdue} 份已过截止未提交`)
  return parts.join(' · ')
})
/** 待批阅 is empty because every submission has been reviewed. */
const allReviewed = computed(() => homeworkFilter.value === 'submitted' && !practiceOnly.value && homeworkFilters.value[1]!.count === 0 && homeworkFilters.value[3]!.count > 0)
const homeworkGroups = computed(() => (Object.keys(HOMEWORK_GROUP_LABELS) as HomeworkGroup[])
  .filter(value => homeworkFilter.value === 'all' || homeworkFilter.value === value)
  .map(value => ({ value, label: HOMEWORK_GROUP_LABELS[value], practice: practiceRows.value.filter(r => (practiceOnly.value || currentPage.value === 1) && practiceGroup(r.state) === value), items: regularRows.value.filter(item => homeworkGroupOf(item) === value) }))
  .filter(group => group.items.length + group.practice.length > 0))

/** A group that goes on over other pages says how much of it this page holds. */
const groupCountText = (group: { value: HomeworkGroup; items: RecordItem[]; practice: unknown[] }) => {
  const shown = group.items.length + group.practice.length
  const total = homeworkFilters.value.find(filter => filter.value === group.value)?.count ?? shown
  return total > shown ? `本页 ${shown}，共 ${total}` : String(shown)
}

// Card extras the homework list does not carry, read in the background per card.
const homeworkDetails = ref<Record<string, HomeworkCardDetail>>({})
const homeworkProgress = ref<Record<string, HomeworkCardProgress>>({})

// Mistake archive size per authorized subject, read as page totals; null until known.
const subjectCounts = ref<Record<number, number> | null>(null)
const sectionSubjectName = computed(() => selectedSubject.value == null
  ? '全部学科'
  : enumOptions.value.subjects.find(option => option.value === selectedSubject.value)?.displayName ?? '错题')

const recordDetail = ref<InstanceType<typeof RecordDetail> | null>(null)
const showImagePreview = ref(false)
const previewImageUrls = ref<string[]>([])
const previewOriginalUrls = ref<string[]>([])
const previewThumbnailUrls = ref<string[]>([])
const previewImageIndex = ref(0)
const practiceReady = ref(false)
const practiceProbing = ref(false)
/** The plain archive stands in only once the re-practice book is known to be missing. */
const showArchive = computed(() => activeCategory.value !== 'mistake' || !(practiceReady.value || practiceProbing.value))
const practiceBook = ref<InstanceType<typeof PracticeBook> | null>(null)
const practiceRow = computed(() => selectedRecord.value?.type === 'mistake' ? practiceBook.value?.find(selectedRecord.value.id) : undefined)
const openOriginal = (id: string) => openDetail({id, type: 'mistake', status: '', imageCount: 0} as RecordItem)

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
const normalHomeworkTitle = ref('')
/** Waiting rows in the order to review them, set when one opens: the rows after it, then those above. Reloading the list must not reshuffle it. */
const reviewQueue = ref<string[]>([])
/** The open homework is one of the waiting, also when it came from a page that is not loaded. */
const openWaiting = ref(false)
/** The submissions still waiting besides the open one. */
const nextReview = computed(() => {
  const rows = recordList.value.filter(item => item.taskType === 'Normal')
  const place = (item: RecordItem) => { const index = reviewQueue.value.indexOf(item.id); return index < 0 ? Infinity : index }
  const waiting = rows.filter(item => item.status === '2' && item.id !== normalHomeworkId.value).sort((a, b) => place(a) - place(b) || 0)
  const total = Number(statusTotals.value?.[2]) || 0
  const remaining = Math.max(waiting.length, multiPage.value ? total - (openWaiting.value ? 1 : 0) : 0)
  return remaining > 0 ? { id: waiting[0]?.id, title: waiting[0]?.title ?? '', remaining } : null
})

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
  // The totals belong to the subject that was on screen.
  boardTotal.value = 0; statusTotals.value = null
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

// On a board of several pages these tabs are server pages of their own.
watch([homeworkFilter, serverStatus], ([, next], [, previous]) => {
  if (!boardTotal.value || !multiPage.value || disposed || (next === previous && currentPage.value === 1)) return
  currentPage.value = 1
  void loadRecords()
})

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

/** A page that could not be read: the pager names the one on screen, and 重试 asks for this one again. */
let wantedPage = 0
const goToPage = async (page: number) => {
  if (page < 1 || page > totalPages.value) return
  const shown = currentPage.value
  currentPage.value = page
  const read = loadRecords()
  // The pager is at the foot of the list; the new page starts at its head.
  listTopRef.value?.scrollIntoView?.({ block: 'start' })
  await read
  if (listError.value && currentPage.value === page && recordList.value.length) { currentPage.value = shown; wantedPage = page }
}
const retryList = () => wantedPage ? goToPage(wantedPage) : loadRecords()
const listTopRef = ref<HTMLElement | null>(null)

/** `quiet` keeps the rows on screen while they are read again, so the list does not flash or lose its place. */
const loadRecords = async ({ quiet = false } = {}) => {
  if (isMistakeBook.value && practiceReady.value && practiceBook.value) return practiceBook.value.reload()
  invalidateList()
  wantedPage = 0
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
  isLoading.value = !quiet || recordList.value.length === 0
  listError.value = ''
  try {
    if (category === 'mistake') {
      await loadMistakeRecords(context)
      if (context.current()) void loadSubjectCounts(context)
      return
    }
    if (category === 'homework') await loadHomeworkRecords(context)
  } catch (error) {
    if (context.current() && !(error instanceof DOMException && error.name === 'AbortError')) listError.value = recordList.value.length ? '列表没有刷新，请重试' : '列表暂不可用，请重试'
  } finally { if (context.current()) isLoading.value = false }
}

defineExpose({ refresh: () => loadRecords(), openCreateTask })

/** Read the total for each assigned subject; a failure only hides the numbers. */
const loadSubjectCounts = async (context: ListRequest) => {
  const studentId = context.student
  if (!studentId) return
  const pageTotal = async (subject: number) => {
    if (subject === context.subject) return totalCount.value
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


const loadHomeworkRecords = async (context: ListRequest) => {
  if (!context.student) {
    recordList.value = []
    totalCount.value = 0
    totalPages.value = 0
    return
  }

  await loadEnumOptions()
  if (!context.current()) return

  const status = serverStatus.value
  // 作业列表以当前学生为主体；BFF 校验当前教师确实管辖该学生。
  const result = await fetchTeacherTasks({
    studentId: context.student,
    subject: context.subject ?? undefined,
    status,
    page: context.page,
    size: pageSize.value,
  }, context.signal)
  if (!context.current()) return

  if (result.success && result.items) {
    // Reviewing the last submission of the last page leaves that page behind: step back to one that exists.
    const lastPage = result.totalPages ?? 0
    if (!result.items.length && context.page > lastPage && lastPage > 0) { currentPage.value = lastPage; void loadRecords(); return }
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

    if (status === undefined) boardTotal.value = totalCount.value
    statusTotals.value = result.statusCounts ?? null

    // Cards that are read again keep what they show until the fresh answer replaces it.
    const kept = <T,>(extras: Record<string, T>) => Object.fromEntries(recordList.value.filter(item => extras[item.id]).map(item => [item.id, extras[item.id]!]))
    homeworkDetails.value = kept(homeworkDetails.value); homeworkProgress.value = kept(homeworkProgress.value)
    void loadHomeworkExtras(context, result.items)
  } else { throw new Error('Homework list unavailable.') }
}

/** Older services omit card summaries. Limit concurrent fallback reads and stop dequeuing on navigation. */
const loadHomeworkExtras = async (context: ListRequest, items: HomeworkListItem[]) => {
  const student = context.student
  if (!student) return
  const missing: HomeworkListItem[] = []
  for (const item of items) {
    if (item.homeworkType === 'PeriodicCheckIn') {
      if (item.submittedDays == null) missing.push(item)
      else homeworkProgress.value[item.id] = { actualDays: item.submittedDays, requiredDays: item.periodDays ?? 0 }
    } else if (item.status === 2 || item.status === 3) {
      const summary = item.submissionSummary
      if (summary) homeworkDetails.value[item.id] = summary
      // Pending picture cards also show whether marking has started.
      if (!summary || (item.status === 2 && summary.imageCount && !summary.annotations)) missing.push(item)
    }
  }

  let next = 0
  const worker = async () => {
    while (context.current() && next < missing.length) {
      const item = missing[next++]!
      try {
        if (item.homeworkType === 'PeriodicCheckIn') {
          const result = await getStudentsProgress(item.id, student, context.signal)
          const row = result.data?.find(progress => progress.studentId === student)
          if (context.current() && result.success && row) homeworkProgress.value[item.id] = row
        } else {
          const result = await fetchHomeworkDetail(item.id, context.signal)
          if (context.current() && result.success && result.data?.detail) {
            homeworkDetails.value[item.id] = item.submissionSummary
              ? { ...item.submissionSummary, annotations: result.data.detail.annotations }
              : result.data.detail
          }
        }
      } catch { /* One unavailable card must not block subsequent reads. */ }
    }
  }
  await Promise.all(Array.from({ length: Math.min(4, missing.length) }, worker))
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
      openReview(item.id, item.title)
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
  previewThumbnailUrls.value = (details?.thumbnailUrls || []).map(url => resolveImageUrl(url) || '')
  previewOriginalUrls.value = (details?.originalUrls || []).map(url => resolveImageUrl(url) || '')
  previewImageIndex.value = index
  showImagePreview.value = true
}

const boardNameRef = ref<HTMLElement | null>(null)
/** Closing a review hands the keyboard back to its row, also after the row has moved to another group. */
const focusRow = async (id: string | null) => {
  await nextTick()
  const active = globalThis.document?.activeElement
  // The pressed button is still there while the panel fades out.
  if (!active || showNormalHomework.value || (active !== document.body && !active.closest('.homework-detail-drawer'))) return
  const row = Array.from(listTopRef.value?.querySelectorAll?.<HTMLElement>('[data-homework-id]') ?? []).find(el => el.dataset.homeworkId === id)
  ;(row ?? boardNameRef.value)?.focus({ preventScroll: true })
}
const closeReview = () => {
  showNormalHomework.value = false
  findTicket++
  findingNext.value = false
  void focusRow(normalHomeworkId.value)
}
/** Looking up the next submission on another page; leaving or opening something else calls it off. */
const findingNext = ref(false)
let findTicket = 0
const openReview = (id: string, title = '', isWaiting = recordList.value.some(item => item.id === id && item.status === '2')) => {
  findTicket++
  findingNext.value = false
  const waiting = recordList.value.filter(item => item.taskType === 'Normal' && (item.status === '2' || item.id === id)).map(item => item.id)
  const at = waiting.indexOf(id)
  reviewQueue.value = [...waiting.slice(at + 1), ...waiting.slice(0, Math.max(at, 0))]
  normalHomeworkId.value = id
  openWaiting.value = isWaiting
  normalHomeworkTitle.value = title
  showNormalHomework.value = true
}
/** The next submission is usually on this page; one on another page is looked up first. */
const openNextReview = async () => {
  const next = nextReview.value, student = selectedStudent.value?.id
  if (!next || !student) { closeReview(); return }
  if (next.id) { openReview(next.id, next.title); return }
  if (findingNext.value) return
  findingNext.value = true
  const ticket = ++findTicket
  const found = await fetchTeacherTasks({ studentId: student, subject: selectedSubject.value ?? undefined, status: 2, page: 1, size: 1 }).catch(() => null)
  if (disposed || ticket !== findTicket || student !== selectedStudent.value?.id) return
  const item = found?.items?.[0]
  if (item) { openReview(item.id, item.title ?? '', true); return }
  closeReview()
  showToast(found?.success ? '没有待批阅的作业了' : '暂时读不到下一份，请从列表打开', found?.success ? 'success' : 'warning')
}
const handleHomeworkReviewed = async (id?: string, waiting = false) => {
  // The homework is known to be reviewed, or to wait again; the list says so also when it fails to load once more.
  if (id && id === normalHomeworkId.value && openWaiting.value !== waiting) {
    openWaiting.value = waiting
    const to = waiting ? 2 : 3, from = Number(recordList.value.find(item => item.id === id)?.status ?? 5 - to)
    recordList.value = recordList.value.map(item => item.id === id ? { ...item, status: String(to) } : item)
    const totals = statusTotals.value
    if (totals && from !== to) {
      statusTotals.value = { ...totals, [from]: Math.max(0, (Number(totals[from]) || 0) - 1), [to]: (Number(totals[to]) || 0) + 1 }
      publishHomeworkSubmittedCount(Number(statusTotals.value[2]) || 0)
    }
  }
  // The reloaded task list publishes the fresh submitted-homework badge (useNavBadges).
  await loadRecords({ quiet: true })
  if (!showNormalHomework.value) void focusRow(normalHomeworkId.value)
}
const handleTaskCreated = () => {
  // New work waits for the student, so it would not show under a 待批阅 or 已批阅 page.
  if (serverStatus.value !== undefined) homeworkFilter.value = 'all'
  void loadRecords()
}

const handleViewProgress = (homeworkId: string, taskTitle = '') => {
  progressHomeworkId.value = homeworkId
  progressTaskTitle.value = taskTitle
  showTaskProgress.value = true
}

const openImageViewer = (item: RecordItem) => {
  const urls = (item.fullscreenUrls || item.imageUrls)?.map(url => resolveImageUrl(url) || '')
  previewThumbnailUrls.value = item.thumbnailUrl ? [resolveImageUrl(item.thumbnailUrl) || ''] : []
  previewOriginalUrls.value = (item.originalUrls || []).map(url => resolveImageUrl(url) || '')
  previewImageUrls.value = urls && urls.length > 0 ? urls : [item.imageUrl || '']
  previewImageIndex.value = 0
  showImagePreview.value = true
}
</script>

<style scoped>
/* Positioned, so the screen-reader heading scrolls with the board. */
.record-list-wrapper {
  position: relative;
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

.list-controls { display: flex; flex-wrap: wrap; align-items: center; gap: 12px 18px; }
.board-type { margin-left: auto; }

.subject-tag-count {
  font-variant-numeric: tabular-nums;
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

.board-name { position: absolute; width: 1px; height: 1px; overflow: hidden; clip: rect(0 0 0 0); white-space: nowrap; }
/* The homework board: what waits on the teacher, beside the subjects. */
.board-summary {
  display: flex;
  align-items: center;
  gap: 9px;
  margin: 0;
  font-size: 13px;
  color: var(--color-text-tertiary);
}
.board-summary::before {
  content: "";
  flex: none;
  width: 7px;
  height: 7px;
  margin-left: 3px;
  border-radius: 50%;
  background: var(--color-accent-green);
}
@media (min-width: 768px) { .board-summary.is-blank { display: none; } }
.board-summary.has-waiting { color: var(--color-text-secondary); }
.board-summary.has-waiting::before { background: var(--color-accent-blue); box-shadow: 0 0 0 3px var(--color-accent-blue-bg); }

@media (max-width: 767px) {
  .list-controls { gap: 12px 14px; }
  .board-type { width: 100%; }
  /* A line of its own, also while it has nothing to say, so the switches below never move under a finger. */
  .board-summary { width: 100%; }
  .board-summary.is-blank { visibility: hidden; }
}

.homework-groups {
  display: flex;
  flex-direction: column;
  gap: 26px;
  padding-top: 8px;
}

.homework-group {
  display: flex;
  flex-direction: column;
  gap: 11px;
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
.record-list-container :deep(.skeleton-homework) { gap: 11px; padding-top: 8px; }


.record-list-container { scroll-margin-top: 16px;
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
