<template>
  <BaseDrawer
    :visible="visible"
    max-width="680px"
    drawer-class="homework-detail-drawer"
    :dismissal-locked="!!composer && activeDraft.isSubmitting"
    @close="handleClose"
  >
    <template #header>
      <div class="detail-heading">
        <h2 class="dialog-title">{{ loading || !homework ? '作业详情' : homework.title || '未命名作业' }}</h2>
        <div v-if="homework && !loading" class="detail-meta">
          <span v-if="subjectName" class="ip-subject" :data-subject="getSubjectClass(subjectName)">{{ subjectName }}</span>
          <span class="status-tag ip-tag" :data-tone="{ pending: 'yellow', submitted: 'blue', reviewed: 'green' }[statusKey]">{{ statusLabel }}</span>
          <span v-if="homework.homeworkType === 'PeriodicCheckIn'" class="type-badge ip-tag" data-tone="brand">打卡任务</span>
          <span v-else class="grading-badge ip-tag" :aria-label="`批阅方式：${gradingDescription}`">{{ gradingDescription }}</span>
        </div>
      </div>
      <CloseButton variant="quiet" aria-label="关闭作业详情" @click="handleClose" />
    </template>

    <SkeletonCard v-if="loading" variant="detail" :count="3" />

    <div v-else-if="homework" class="detail-content">
      <!-- What just went in, confirmed at the top until the next action. -->
      <div v-if="receipt" ref="receiptRef" class="submit-receipt" role="status">
        <svg class="receipt-mark" width="40" height="40" viewBox="0 0 40 40" fill="none" stroke="currentColor" stroke-width="2.6" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true">
          <circle cx="20" cy="20" r="18" stroke-width="2"/><path d="m12.5 20.5 5.2 5.2L28 15.4"/>
        </svg>
        <div class="receipt-copy">
          <strong>{{ receipt.title }}</strong>
          <p>{{ receipt.text }}</p>
        </div>
      </div>

      <!-- Key dates read as one row: when it was set, when it is due, and when it was handed in. -->
      <dl class="detail-facts">
        <div v-if="assignedDay" class="fact">
          <dt>布置</dt>
          <dd><time :datetime="homework.assignedAt || homework.createdAt" :title="exactLabel(homework.assignedAt || homework.createdAt)">{{ assignedDay }}</time></dd>
        </div>
        <div class="fact detail-deadline" :class="deadlineHint && `is-${deadlineHint.tone}`">
          <dt>截止</dt>
          <dd>
            <time v-if="homework.deadline" :datetime="homework.deadline" :title="exactLabel(homework.deadline)">{{ formatDeadline }}</time>
            <span v-else>不限</span>
            <span v-if="deadlineHint" class="deadline-hint">{{ deadlineHint.text }}</span>
          </dd>
        </div>
        <div v-if="submittedTime" class="fact">
          <dt>提交</dt>
          <dd class="submission-time"><time :datetime="homework.detail?.submittedAt" :title="exactLabel(homework.detail?.submittedAt)">{{ submittedTime }}</time></dd>
        </div>
      </dl>

      <!-- Submitting expands here, with the requirements right below, instead of opening a second drawer. -->
      <Transition name="composer">
        <HomeworkSubmitPanel v-if="composer === 'normal'" ref="composerRef" :draft="normalDraft" />
        <CheckInSubmitPanel v-else-if="composer === 'checkin'" ref="composerRef" :draft="checkInDraft" :date="checkInDate" />
      </Transition>

      <!-- The outcome leads once the teacher has reviewed, so phones see it without scrolling. -->
      <div v-if="showReview" class="detail-section review-section">
        <h3 class="ip-group-title section-heading">
          <svg aria-hidden="true" width="15" height="15" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2.2" stroke-linecap="round" stroke-linejoin="round"><polyline points="20 6 9 17 4 12"/></svg>
          教师批阅
        </h3>
        <p v-if="reviewResult" class="review-result"><span class="review-result-label">{{ reviewResult.label }}</span><strong class="review-result-value">{{ reviewResult.value }}</strong><span class="review-result-unit">{{ reviewResult.unit }}</span></p>
        <p v-if="homework.detail?.reviewComments" class="review-comments">{{ homework.detail.reviewComments }}</p>
      </div>

      <!-- A check-in task is mostly its calendar, so it comes before the requirements. -->
      <div v-if="homework.homeworkType === 'PeriodicCheckIn'" class="detail-section">
        <h3 class="ip-group-title section-heading">打卡日历</h3>
        <CalendarGrid
          ref="calendarRef"
          :homework-id="homework.id"
          @day-click="onDayClick"
          @loaded="calendarView = $event"
        />
      </div>

      <div v-if="assignmentInstructions" class="detail-section">
        <h3 class="ip-group-title section-heading">作业要求</h3>
        <p class="requirements-text ip-note">{{ assignmentInstructions }}</p>
      </div>

      <HomeworkAttachments :fetcher="apiFetch" :student-id="homework.studentId" :attachments="homework.attachments" />

      <!-- Submitted content -->
      <div v-if="homework.detail && (homework.detail.imagePaths?.length || homework.detail.submissionComments || homework.detail.comments)" class="detail-section">
        <h3 class="ip-group-title section-heading">我的提交<span v-if="homework.detail.imagePaths?.length" class="ip-group-count">{{ normalImageCount }} 张</span></h3>
        <div v-if="homework.detail.imagePaths?.length" ref="photoGridRef" class="image-grid">
          <div v-for="(path, idx) in homework.detail.imagePaths" :key="idx" class="image-item">
            <HomeworkAnnotationThumbnail
              class="image-thumb"
              :image-url="resolveImageUrl(path)"
              :document-json="annotationFor(path)?.documentJson"
              :alt="annotationFor(path) ? `查看第 ${idx + 1} 张（含教师批注）` : `查看第 ${idx + 1} 张`"
              @click="openImagePreview(idx)"
            >
              <span class="image-index" aria-hidden="true">{{ idx + 1 }}</span>
              <span v-if="annotationFor(path)" class="image-mark" aria-hidden="true">批注</span>
            </HomeworkAnnotationThumbnail>
          </div>
        </div>
        <div v-if="homework.detail.submissionComments || homework.detail.comments" class="submitted-note ip-note">
          <span class="submitted-note-label">我的留言</span>
          <p class="submitted-comments">{{ homework.detail.submissionComments || homework.detail.comments }}</p>
        </div>
      </div>

    </div>

    <template v-if="homework && !loading && (homework.homeworkType === 'Normal' || homework.status !== 3)" #footer>
      <!-- While a panel is open the footer sends it; the summary says what is missing or what failed. -->
      <div v-if="composer" class="detail-actions is-composing">
        <span v-if="activeDraft.progress !== null" class="composer-progress" role="progressbar" aria-label="图片上传进度" aria-valuemin="0" aria-valuemax="100" :aria-valuenow="activeDraft.progress">
          <i :style="{ width: `${activeDraft.progress}%` }"></i>
        </span>
        <p class="composer-summary" :class="{ 'is-error': activeDraft.isError }" aria-live="polite">{{ activeDraft.submitSummary }}</p>
        <div class="composer-buttons">
          <button type="button" class="action-btn secondary composer-cancel" :disabled="activeDraft.isSubmitting" @click="cancelComposer">取消</button>
          <button
            type="button"
            class="action-btn primary composer-submit"
            :disabled="!activeDraft.canSubmitNow"
            @click="activeDraft.submit()"
          >
            <span v-if="activeDraft.isSubmitting" class="btn-spinner" aria-hidden="true"></span>
            {{ activeDraft.submitLabel }}
          </button>
        </div>
      </div>
      <!-- Normal homework always allows appending until the 30-image total is reached. -->
      <div v-else class="detail-actions">
        <template v-if="homework.homeworkType === 'PeriodicCheckIn'">
          <!-- 今天已打卡：只允许回看照片，不再提供提交入口 -->
          <button
            v-if="isTodayCheckedIn"
            class="action-btn secondary"
            @click="openDailyPreview(todayEntry!)"
          >
            <svg width="16" height="16" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round">
              <path d="M1 12s4-8 11-8 11 8 11 8-4 8-11 8-11-8-11-8z"/>
              <circle cx="12" cy="12" r="3"/>
            </svg>
            查看今日打卡
          </button>
          <button
            v-else
            class="action-btn primary"
            :disabled="!canCheckInToday"
            @click="openDailySubmit(todayDateStr)"
          >
            <svg width="16" height="16" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round">
              <path d="M21 15v4a2 2 0 0 1-2 2H5a2 2 0 0 1-2-2v-4"/>
              <polyline points="17 8 12 3 7 8"/>
              <line x1="12" y1="3" x2="12" y2="15"/>
            </svg>
            {{ checkInLabel }}
          </button>
        </template>
        <template v-else-if="normalImageCount < MAX_TOTAL_IMAGE_COUNT">
          <!-- Appending is secondary to the existing result, so it is outlined and shows the remaining quota. -->
          <p v-if="homework.status !== 1" class="upload-quota">已上传 <b>{{ normalImageCount }}</b> / {{ MAX_TOTAL_IMAGE_COUNT }} 张</p>
          <button
            class="action-btn"
            :class="homework.status === 1 ? 'primary' : 'outline'"
            @click="openComposer('normal')"
          >
            <svg aria-hidden="true" width="16" height="16" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round">
              <path d="M21 15v4a2 2 0 0 1-2 2H5a2 2 0 0 1-2-2v-4"/>
              <polyline points="17 8 12 3 7 8"/>
              <line x1="12" y1="3" x2="12" y2="15"/>
            </svg>
            {{ homework.status === 1 ? '提交作业' : '继续上传' }}
          </button>
        </template>
        <p v-else class="image-limit-tip">已达到单个作业 {{ MAX_TOTAL_IMAGE_COUNT }} 张图片上限</p>
      </div>
    </template>

    <!-- Image Preview -->
    <ImagePreview
      v-model:visible="showImagePreview"
      v-model:index="previewIndex"
      :image-urls="previewUrls"
      :thumbnail-urls="previewThumbUrls"
      :initial-index="previewIndex"
      :return-to="returnToPhoto"
    >
      <template #tools>
        <HomeworkPageNotes :key="previewIndex" :document-json="annotationFor(previewPaths[previewIndex])?.documentJson" />
      </template>
      <template #overlay="{ index, scale }">
        <HomeworkAnnotationOverlay
          v-if="annotationFor(previewPaths[index])"
          :document-json="annotationFor(previewPaths[index])?.documentJson"
          :scale="scale"
        />
      </template>
    </ImagePreview>

    <ConfirmDialog
      :visible="!!pendingDiscard"
      :title="composer === 'checkin' ? '放弃已选的签到照片？' : '放弃已选的图片和留言？'"
      :description="composer === 'checkin' ? '照片还没有提交，放弃后需要重新选择。' : '还没有提交，放弃后需要重新选择和填写。'"
      confirm-text="放弃"
      managed-focus
      @confirm="confirmDiscard"
      @cancel="pendingDiscard = null"
    />
  </BaseDrawer>
</template>

<script setup lang="ts">
import { useAuth } from '@/composables/useAuth'
const { apiFetch } = useAuth()
import HomeworkAttachments from '@shared/components/data/HomeworkAttachments.vue'
import { ref, computed, watch, reactive, nextTick, toRef } from 'vue'
import { useHomework, type HomeworkView, type CalendarDay, type CalendarViewModel } from '@/composables/useHomework'
import { useToast } from '@shared/composables/useToast'
import { useBackClose } from '@shared/composables/useBackClose'
import { getSubjectClass } from '@/utils/record'
import { dayLabel, exactLabel, momentLabel, weekdayLabel } from '@shared/utils/dateTime'
import BaseDrawer from '@shared/components/data/BaseDrawer.vue'
import CloseButton from '@shared/components/common/CloseButton.vue'
import ConfirmDialog from '@shared/components/common/ConfirmDialog.vue'
import SkeletonCard from '@shared/components/common/SkeletonCard.vue'
import CalendarGrid from './CalendarGrid.vue'
import HomeworkSubmitPanel from './HomeworkSubmitPanel.vue'
import CheckInSubmitPanel from './CheckInSubmitPanel.vue'
import { useNormalSubmission, useCheckInSubmission, type SubmissionReceipt } from '@/composables/useHomeworkSubmission'
import { hasAnnotationMarks } from '@shared/utils/homeworkAnnotation'
import HomeworkPageNotes from '@shared/components/data/HomeworkPageNotes.vue'
import ImagePreview from '@shared/components/data/ImagePreview.vue'
import HomeworkAnnotationThumbnail from '@shared/components/data/HomeworkAnnotationThumbnail.vue'
import HomeworkAnnotationOverlay from '@shared/components/data/HomeworkAnnotationOverlay.vue'

const props = defineProps<{
  visible: boolean
  homeworkId: string | null
}>()

const emit = defineEmits<{
  close: []
  refresh: []
}>()

const { fetchHomeworkDetail } = useHomework()
const { showToast } = useToast()

const homework = ref<HomeworkView | null>(null)
const loading = ref(false)
/** Which submission panel is expanded inside the drawer. */
const composer = ref<'normal' | 'checkin' | null>(null)
const checkInDate = ref('')
const composerRef = ref<{ $el?: unknown } | null>(null)
const normalDraft = reactive(useNormalSubmission(homework, sent => handleSubmitSuccess(sent)))
const checkInDraft = reactive(useCheckInSubmission(computed(() => homework.value?.id ?? ''), checkInDate, sent => handleDailySubmitSuccess(sent)))
const activeDraft = computed(() => composer.value === 'checkin' ? checkInDraft : normalDraft)
const receipt = ref<{ title: string, text: string } | null>(null)
const receiptRef = ref<HTMLElement | null>(null)
const calendarRef = ref<InstanceType<typeof CalendarGrid> | null>(null)
/** 由 CalendarGrid 加载完成后回传，用于判断今天是否已打卡（避免重复请求日历接口） */
const calendarView = ref<CalendarViewModel | null>(null)

const showImagePreview = ref(false)
const previewIndex = ref(0)
const previewUrls = ref<string[]>([])
const previewThumbUrls = ref<string[]>([])
/** 预览中各张图的原始路径，用于匹配教师批注 */
const previewPaths = ref<string[]>([])

const SUBJECT_NAMES: Record<number, string> = {
  1: '语文', 2: '数学', 3: '英语', 4: '物理', 5: '化学',
  6: '生物', 7: '历史', 8: '地理', 9: '政治',
}

const MAX_TOTAL_IMAGE_COUNT = 30
const subjectName = computed(() => homework.value ? SUBJECT_NAMES[homework.value.subject] || '' : '')
const normalImageCount = computed(() => new Set(homework.value?.detail?.imagePaths ?? []).size)
const submittedTime = computed(() => {
  const value = homework.value?.detail?.submittedAt
  if (!value || homework.value?.status === 1) return ''
  return momentLabel(value)
})
const assignmentInstructions = computed(() =>
  homework.value?.assignmentInstructions || homework.value?.detail?.assignmentInstructions || ''
)
const gradingType = computed(() => homework.value?.gradingType ?? 'Points')
const maxScore = computed(() => homework.value?.maxScore ?? 100)
const gradingDescription = computed(() => {
  if (gradingType.value === 'Percentage') return '正确率'
  if (gradingType.value === 'CommentOnly') return '不计分'
  return `${maxScore.value} 分制`
})
/** The result is split so the number can lead visually; its text still reads as one phrase. */
const reviewResult = computed(() => {
  if (gradingType.value === 'CommentOnly') return null
  const value = homework.value?.detail?.gradeValue ?? homework.value?.detail?.score
  if (value === undefined || value === null) return null
  return gradingType.value === 'Percentage'
    ? { label: '正确率：', value: String(value), unit: '%' }
    : { label: '得分：', value: String(value), unit: ` / ${maxScore.value} 分` }
})
const reviewResultText = computed(() =>
  reviewResult.value ? `${reviewResult.value.label}${reviewResult.value.value}${reviewResult.value.unit}` : ''
)
const showReview = computed(() =>
  homework.value?.status === 3 && !!homework.value.detail && !!(reviewResult.value || homework.value.detail.reviewComments)
)

const statusKey = computed(() => {
  if (!homework.value) return 'pending'
  const map: Record<number, string> = { 1: 'pending', 2: 'submitted', 3: 'reviewed' }
  return map[homework.value.status] || 'pending'
})

const statusLabel = computed(() => {
  if (!homework.value) return ''
  const map: Record<number, string> = { 1: '待提交', 2: '已提交', 3: '已批阅' }
  return map[homework.value.status] || ''
})

const formatDeadline = computed(() => momentLabel(homework.value?.deadline))

/** The day the teacher set the work (legacy rows only have createdAt): 今天, or “12月10日 周三” further back. */
const assignedDay = computed(() => {
  const value = homework.value?.assignedAt || homework.value?.createdAt
  const day = dayLabel(value)
  return !day || ['今天', '明天', '昨天'].includes(day) ? day : `${day} ${weekdayLabel(value)}`
})

const DAY_MS = 86_400_000
/** Same overdue rule as the list card; pending work also counts down in calendar days. */
const deadlineHint = computed<{ text: string, tone: 'overdue' | 'soon' | 'later' } | null>(() => {
  const value = homework.value?.deadline
  const status = homework.value?.status
  if (!value || status === 3) return null
  const deadline = new Date(value)
  if (!Number.isFinite(deadline.getTime())) return null
  const now = new Date()
  if (deadline.getTime() < now.getTime()) return { text: '已过截止', tone: 'overdue' }
  if (status !== 1) return null
  const startOfDay = (d: Date) => new Date(d.getFullYear(), d.getMonth(), d.getDate()).getTime()
  const days = Math.round((startOfDay(deadline) - startOfDay(now)) / DAY_MS)
  if (days === 0) return { text: '今天截止', tone: 'soon' }
  if (days === 1) return { text: '明天截止', tone: 'soon' }
  return { text: `还剩 ${days} 天`, tone: 'later' }
})

const localDateStr = (d: Date): string => {
  const y = d.getFullYear()
  const m = String(d.getMonth() + 1).padStart(2, '0')
  const day = String(d.getDate()).padStart(2, '0')
  return `${y}-${m}-${day}`
}

// 组件常驻不卸载，用 computed 会把"今天"永久缓存住，跨零点后按钮判断会错；每次打开详情时重算。
const todayDateStr = ref(localDateStr(new Date()))

/** 今天在打卡周期内对应的日历格；今天不在周期内时为 null */
const todayEntry = computed<CalendarDay | null>(() => {
  return calendarView.value?.submissions.find(d => d.date === todayDateStr.value) ?? null
})

const isTodayCheckedIn = computed(() => todayEntry.value?.status === 'submitted')

/** 日历未加载完、或今天不在打卡周期内时，不允许调出打卡界面 */
const canCheckInToday = computed(() => calendarView.value !== null && todayEntry.value !== null)

const checkInLabel = computed(() => {
  if (calendarView.value === null) return '今日签到'
  return todayEntry.value === null ? '不在打卡周期内' : '今日签到'
})

/** 教师批注按原图路径对应；没有批注或非作业原图（如打卡照片）时显示原图 */
const annotationsByPath = computed(() =>
  new Map((homework.value?.detail?.annotations ?? []).filter(item => hasAnnotationMarks(item.documentJson)).map(item => [item.sourceImagePath, item]))
)
const annotationFor = (path: string | undefined) => (path ? annotationsByPath.value.get(path) : undefined) ?? null

const resolveImageUrl = (path: string, size: 'medium' | 'full' = 'medium'): string => {
  return `/api/image?path=${encodeURIComponent(path)}&size=${size}`
}

/** `quiet` re-reads the homework already on screen, without swapping it for the skeleton. */
const loadDetail = async (quiet = false) => {
  const id = props.homeworkId
  if (!id) return
  todayDateStr.value = localDateStr(new Date())
  if (!quiet) {
    loading.value = true
    // 切换作业时先清空，避免用上一个作业的日历判断今天是否已打卡
    calendarView.value = null
  }
  // A picture left open from an earlier visit never reappears over the reopened detail.
  showImagePreview.value = false
  try {
    const result = await fetchHomeworkDetail(id)
    // A slower answer for the homework shown before never replaces this one.
    if (id !== props.homeworkId) return
    if (result.success && result.data) {
      homework.value = result.data
    } else {
      showToast(result.message || '获取详情失败', 'warning')
    }
  } catch {
    if (id === props.homeworkId) showToast('获取详情失败，请稍后重试', 'warning')
  } finally {
    if (id === props.homeworkId) loading.value = false
  }
}

// Leaving an open draft asks in the portal's own dialog; `next` runs once the student agrees.
const pendingDiscard = ref<(() => void) | null>(null)
const afterDiscard = (next: () => void) => {
  if (!composer.value) { next(); return }
  if (activeDraft.value.isSubmitting) return
  if (!activeDraft.value.hasDraft) { next(); return }
  pendingDiscard.value = next
}
const confirmDiscard = () => {
  const next = pendingDiscard.value
  pendingDiscard.value = null
  next?.()
}

const closeComposer = () => {
  pendingDiscard.value = null
  normalDraft.reset()
  checkInDraft.reset()
  composer.value = null
}

const scrollIntoView = (target: () => unknown) => nextTick(() => {
  const el = target()
  if (!el || !(el instanceof HTMLElement)) return
  const reduce = window.matchMedia?.('(prefers-reduced-motion: reduce)').matches
  el.scrollIntoView({ block: 'nearest', behavior: reduce ? 'auto' : 'smooth' })
})
const scrollComposerIntoView = () => scrollIntoView(() => composerRef.value?.$el)

const showReceipt = (title: string, text: string) => {
  receipt.value = { title, text }
  scrollIntoView(() => receiptRef.value)
}

const openComposer = (kind: 'normal' | 'checkin', date = '') => {
  if (composer.value === kind && (kind === 'normal' || checkInDate.value === date)) {
    scrollComposerIntoView()
    return
  }
  afterDiscard(() => {
    closeComposer()
    receipt.value = null
    checkInDate.value = date
    composer.value = kind
    scrollComposerIntoView()
  })
}

const cancelComposer = () => {
  if (activeDraft.value.isSubmitting) return
  afterDiscard(closeComposer)
}

const handleClose = () => afterDiscard(() => {
  if (composer.value) closeComposer()
  emit('close')
})

// Back leaves one layer at a time, and asks before a draft goes, as the close button does.
useBackClose(toRef(props, 'visible'), () => handleClose())

const onDayClick = (day: CalendarDay) => {
  // Note: CalendarGrid only emits clickable days — an already-submitted day, or today.
  if (day.status === 'submitted') {
    openDailyPreview(day)
    return
  }
  openDailySubmit(day.date)
}

const openDailyPreview = (day: CalendarDay) => {
  if (day.imagePaths.length === 0) {
    showToast('当天没有可查看的打卡照片', 'warning')
    return
  }
  openPreview(day.imagePaths, 0)
}

const openDailySubmit = (date: string) => {
  openComposer('checkin', date)
}

const handleSubmitSuccess = ({ images, hasNote }: SubmissionReceipt) => {
  const appended = homework.value?.status !== 1
  closeComposer()
  const sent = [images ? `${images} 张图片` : '', hasNote ? '留言' : ''].filter(Boolean).join('和')
  showReceipt(appended ? '补充内容已交给老师' : '作业已交给老师', `本次提交了${images ? ' ' : ''}${sent}，可以在「我的提交」里核对。`)
  loadDetail(true)
  emit('refresh')
}

const handleDailySubmitSuccess = ({ images }: SubmissionReceipt) => {
  closeComposer()
  showReceipt('今日签到完成', `已提交 ${images} 张照片，点日历上的今天可以查看。`)
  // Until the calendar is read again, nothing says today is still open: no second check-in from here.
  calendarView.value = null
  calendarRef.value?.refresh()
  loadDetail(true)
  emit('refresh')
}

const openImagePreview = (idx: number) => {
  const paths = homework.value?.detail?.imagePaths
  if (!paths?.length) return
  openPreview(paths, idx)
}

const photoGridRef = ref<HTMLElement | null>(null)
/** The viewer also shows check-in photos, which have no picture in this grid. */
const returnToPhoto = (index: number) => previewPaths.value[index] === homework.value?.detail?.imagePaths?.[index]
  ? photoGridRef.value?.querySelectorAll<HTMLElement>('.homework-thumbnail')[index] : null

/** 大图看全尺寸，缩略图先占位，复用 ImagePreview 的渐进加载 */
const openPreview = (paths: string[], idx: number) => {
  previewPaths.value = [...paths]
  previewUrls.value = paths.map(p => resolveImageUrl(p, 'full'))
  previewThumbUrls.value = paths.map(p => resolveImageUrl(p, 'medium'))
  previewIndex.value = idx
  showImagePreview.value = true
}

watch(() => props.visible, (val) => {
  receipt.value = null
  if (!val) closeComposer()
  if (val && props.homeworkId) {
    loadDetail()
  }
})

watch(() => props.homeworkId, (val) => {
  receipt.value = null
  closeComposer()
  if (val && props.visible) {
    loadDetail()
  }
})
</script>

<style scoped>
@keyframes spin {
  to { transform: rotate(360deg); }
}

.detail-content {
  display: flex;
  flex-direction: column;
  gap: 24px;
}

.detail-heading {
  flex: 1;
  min-width: 0;
}

.detail-heading .dialog-title { margin: 0; text-wrap: balance; }

.detail-content :deep(.assignment-attachments) { margin: 0; }

.detail-section {
  display: flex;
  flex-direction: column;
  gap: 8px;
}


.detail-meta {
  display: flex;
  align-items: center;
  gap: 6px;
  flex-wrap: wrap;
  margin-top: 8px;
}

/* Key dates: equal cells divided by hairlines, so set / due / handed-in scan as one line. */
.detail-facts {
  display: grid;
  grid-template-columns: repeat(auto-fit, minmax(128px, 1fr));
  margin: 0;
  border: 1px solid var(--color-border-subtle);
  border-radius: 12px;
  background: color-mix(in srgb, var(--paper-deep) 55%, var(--paper-high));
  overflow: hidden;
}

.fact {
  display: flex;
  flex-direction: column;
  gap: 4px;
  min-width: 0;
  padding: 11px 16px 12px;
  box-shadow: -1px 0 0 var(--color-border-subtle), 0 -1px 0 var(--color-border-subtle);
}

.fact dt {
  font-size: 11px;
  font-weight: 600;
  letter-spacing: .12em;
  color: var(--color-text-muted);
}

.fact dd {
  display: flex;
  flex-wrap: wrap;
  align-items: center;
  gap: 4px 8px;
  margin: 0;
  font-size: 14px;
  font-weight: 500;
  line-height: 1.5;
  color: var(--color-text-primary);
  font-variant-numeric: tabular-nums;
}

/* Phones read the dates as label-value rows instead of squeezed columns. */
@media (max-width: 560px) {
  .detail-facts { grid-template-columns: minmax(0, 1fr); }
  .fact {
    flex-direction: row;
    align-items: center;
    justify-content: space-between;
    gap: 12px;
    padding: 10px 16px;
  }
  .fact dd { justify-content: flex-end; text-align: right; }
}

.deadline-hint {
  display: inline-flex;
  align-items: center;
  min-height: 20px;
  padding: 0 8px;
  border-radius: 999px;
  font-size: 11px;
  font-weight: 600;
  background: var(--color-surface-subtle);
  color: var(--color-text-secondary);
}

.detail-deadline.is-soon .deadline-hint {
  background: var(--color-accent-yellow-bg);
  color: var(--color-accent-yellow);
}

.detail-deadline.is-overdue dd { color: var(--color-accent-red); }
.detail-deadline.is-overdue .deadline-hint {
  background: var(--color-accent-red-bg);
  color: var(--color-accent-red);
}

/* Section titles take the shared group heading (ink-paper.css), flush with the text below them. */
.section-heading { margin: 0 0 4px; padding: 0; }

.submission-time time {
  font-variant-numeric: tabular-nums;
}

.image-grid {
  display: grid;
  grid-template-columns: repeat(auto-fill, minmax(100px, 1fr));
  gap: 8px;
}

.image-item {
  position: relative;
  min-width: 0;
}

.image-grid .image-thumb {
  width: 100%;
  border: 1px solid var(--color-border);
  transition: border-color 0.2s var(--ease-out-quart), transform 0.2s var(--ease-out-quart);
}

.image-grid .image-thumb:hover {
  border-color: var(--color-border-hover);
  transform: translateY(-1px);
}

.image-index, .image-mark {
  display: inline-flex;
  align-items: center;
  justify-content: center;
  min-width: 20px;
  height: 20px;
  padding: 0 6px;
  box-sizing: border-box;
  border-radius: 999px;
  font-size: 11px;
  font-weight: 600;
  line-height: 1;
  pointer-events: none;
}

.image-index {
  background: color-mix(in srgb, var(--color-text-primary) 72%, transparent);
  color: var(--color-surface-elevated);
  font-variant-numeric: tabular-nums;
}

.image-mark {
  background: var(--color-accent-red);
  color: var(--color-surface-elevated);
}

.submitted-note {
  display: flex;
  flex-direction: column;
  gap: 4px;
}

.submitted-note-label {
  font-size: 12px;
  color: var(--color-text-muted);
}

.submitted-comments {
  font-size: 14px;
  color: var(--color-text-secondary);
  line-height: 1.7;
  margin: 0;
  white-space: pre-wrap;
  overflow-wrap: anywhere;
}

.detail-actions {
  display: flex;
  align-items: center;
  width: 100%;
  gap: 12px;
}

.upload-quota {
  flex: 1;
  min-width: 0;
  margin: 0;
  font-size: 13px;
  color: var(--color-text-muted);
  font-variant-numeric: tabular-nums;
}

.upload-quota b {
  font-weight: 600;
  color: var(--color-text-primary);
}

.upload-quota + .action-btn {
  width: auto;
  flex: 0 0 auto;
  min-width: 148px;
}

.requirements-text {
  font-size: 14px;
  line-height: 1.85;
  color: var(--color-text-secondary);
  white-space: pre-wrap;
  overflow-wrap: anywhere;
}

/* A grade slip: the result on the left, the comment beside it, and a faint 阅 seal in the corner. */
.review-section {
  position: relative;
  display: grid;
  grid-template-columns: auto minmax(0, 1fr);
  align-items: center;
  gap: 12px 22px;
  padding: 16px 20px 18px;
  overflow: hidden;
  isolation: isolate;
  border: 1px solid var(--color-accent-green-border);
  background: var(--color-accent-green-bg);
  border-radius: 14px;
}
.review-section::after {
  content: '阅';
  position: absolute;
  top: -12px;
  right: -8px;
  z-index: -1;
  display: grid;
  place-items: center;
  width: 76px;
  height: 76px;
  border: 2px solid currentColor;
  border-radius: 50%;
  font-family: var(--font-display);
  font-size: 34px;
  font-weight: 700;
  color: var(--color-accent-green);
  opacity: .1;
  transform: rotate(-14deg);
  pointer-events: none;
}
.review-section > .section-heading {
  grid-column: 1 / -1;
  align-items: center;
  margin: 0;
  font-family: var(--font-sans);
  font-size: 13px;
  gap: 6px;
  color: var(--color-accent-green);
}
.review-section > .section-heading::after { content: none; }
/* Inline spans (not flex) keep the result readable as one phrase, e.g. “正确率：0%”. */
.review-result {
  margin: 0;
  line-height: 1.1;
  white-space: nowrap;
  color: var(--color-text-secondary);
  font-variant-numeric: tabular-nums;
}
.review-result-label { font-size: 13px; margin-right: 2px; }
.review-result-value {
  font-family: var(--font-display);
  font-size: 42px;
  line-height: 1;
  font-weight: 600;
  letter-spacing: -.01em;
  color: var(--color-brand);
}
.review-result-unit { font-size: 14px; margin-left: 3px; }
.review-comments {
  grid-column: 1 / -1;
  margin: 0;
  font-size: 14px;
  line-height: 1.8;
  white-space: pre-wrap;
  overflow-wrap: anywhere;
  color: var(--color-text-primary);
}
.review-result + .review-comments {
  grid-column: 2;
  padding: 2px 0 2px 22px;
  border-left: 1px solid var(--color-accent-green-border);
}
@media (max-width: 520px) {
  .review-section { grid-template-columns: minmax(0, 1fr); }
  .review-result + .review-comments {
    grid-column: 1;
    padding: 12px 0 0;
    border-left: 0;
    border-top: 1px solid var(--color-accent-green-border);
  }
}

.image-limit-tip {
  margin: 0;
  font-size: 13px;
  color: var(--color-text-muted);
}

.action-btn {
  display: inline-flex;
  align-items: center;
  justify-content: center;
  width: 100%;
  min-height: 44px;
  gap: 6px;
  padding: 10px 20px;
  border: none;
  border-radius: var(--radius-md);
  font-size: 14px;
  font-weight: 600;
  cursor: pointer;
  transition: background-color 0.2s var(--ease-out-quart);
}

.action-btn.primary {
  background: var(--color-brand);
  color: var(--color-surface-elevated);
}

.action-btn.primary:hover:not(:disabled) {
  background: var(--color-brand-light);
}

.action-btn.secondary {
  background: var(--color-surface-subtle);
  color: var(--color-text-secondary);
  border: 1px solid var(--color-border);
}

.action-btn.outline {
  background: var(--color-surface-elevated);
  color: var(--color-brand);
  border: 1px solid color-mix(in srgb, var(--color-brand) 45%, var(--color-border));
}

.action-btn.outline:hover {
  background: color-mix(in srgb, var(--color-brand) 8%, var(--color-surface-elevated));
  border-color: var(--color-brand);
}

.action-btn.secondary:hover {
  border-color: var(--color-border-hover);
  color: var(--color-text-primary);
}

.action-btn:focus-visible { outline: 2px solid var(--color-brand); outline-offset: 3px; }

.action-btn:disabled {
  opacity: 0.5;
  cursor: not-allowed;
}

.detail-actions.is-composing {
  flex-direction: column;
  align-items: stretch;
  gap: 8px;
}

.composer-summary {
  margin: 0;
  font-size: 13px;
  line-height: 1.5;
  color: var(--color-text-muted);
}

.composer-summary.is-error {
  color: var(--color-accent-red);
}

/* Sits on the footer's top edge, so the whole send can be read at a glance. */
.composer-progress {
  position: absolute;
  inset: -1px 0 auto;
  height: 3px;
  overflow: hidden;
  background: color-mix(in srgb, var(--color-brand) 14%, transparent);
}

.composer-progress i {
  display: block;
  height: 100%;
  background: var(--color-brand);
  transition: width 0.3s var(--ease-out-quart);
}

.submit-receipt {
  display: flex;
  align-items: center;
  gap: 14px;
  padding: 14px 18px;
  border: 1px solid var(--color-accent-green-border);
  border-radius: 14px;
  background: var(--color-accent-green-bg);
  scroll-margin-top: 12px;
  animation: receipt-in 0.32s var(--ease-out-quart);
}

.receipt-mark { flex: none; color: var(--color-accent-green); }
.receipt-mark path {
  stroke-dasharray: 24;
  animation: receipt-check 0.36s 0.18s var(--ease-out-quart) backwards;
}

.receipt-copy { min-width: 0; }
.receipt-copy strong {
  font-family: var(--font-display);
  font-size: 17px;
  font-weight: 600;
  color: var(--color-text-primary);
}
.receipt-copy p {
  margin: 2px 0 0;
  font-size: 13px;
  line-height: 1.6;
  color: var(--color-text-secondary);
}

@keyframes receipt-in { from { opacity: 0; transform: translateY(-6px); } }
@keyframes receipt-check { from { stroke-dashoffset: 24; } }

.composer-buttons {
  display: flex;
  gap: 10px;
}

.composer-cancel {
  width: auto;
  flex: 0 0 auto;
  min-width: 88px;
}

.composer-submit {
  flex: 1;
  font-variant-numeric: tabular-nums;
}

.btn-spinner {
  width: 16px;
  height: 16px;
  border: 2px solid color-mix(in srgb, var(--color-surface-elevated) 30%, transparent);
  border-top-color: var(--color-surface-elevated);
  border-radius: 50%;
  animation: spin 0.6s linear infinite;
}

/* The panel unfolds in place; reduced motion only fades. */
.composer-enter-active,
.composer-leave-active {
  transition: opacity 0.22s var(--ease-out-quart), transform 0.22s var(--ease-out-quart);
}

.composer-enter-from,
.composer-leave-to {
  opacity: 0;
  transform: translateY(-8px);
}

@media (prefers-reduced-motion: reduce) {
  .submit-receipt, .receipt-mark path { animation: none; }
  .composer-progress i { transition: none; }

  .composer-enter-active,
  .composer-leave-active {
    transition: opacity 0.15s linear;
  }

  .composer-enter-from,
  .composer-leave-to {
    transform: none;
  }
}

</style>

<style>
.drawer-overlay > .homework-detail-drawer {
  width: min(680px, calc(100vw - 48px));
  max-height: 92vh;
  max-height: 92dvh;
  overflow: hidden;
}
.homework-detail-drawer.drawer-container { --drawer-inset: 28px; }
/* The close target centres on the heading block, as in the Teacher Portal's task drawers: a lone loading
   title and a title with its tag row both sit level with the close glyph. */
.homework-detail-drawer > .drawer-header {
  display: flex;
  align-items: center;
  gap: 16px;
  padding: 18px calc(var(--drawer-inset) - 14px) 16px var(--drawer-inset);
  border-bottom: 1px solid var(--color-border-subtle);
}
.homework-detail-drawer > .drawer-body { padding: 22px var(--drawer-inset) 28px; }
.homework-detail-drawer > .drawer-footer { position: relative; padding: 14px var(--drawer-inset) max(14px, env(safe-area-inset-bottom)); }
.homework-detail-drawer > .drawer-handle { order: -1; margin: 10px auto 0; }
@media (max-width: 767px) {
  .drawer-overlay > .homework-detail-drawer { width: 100%; }
  .homework-detail-drawer.drawer-container { --drawer-inset: 20px; }
  .homework-detail-drawer > .drawer-header { padding: 10px calc(var(--drawer-inset) - 14px) 14px var(--drawer-inset); gap: 12px; }
  .homework-detail-drawer > .drawer-body { padding: 20px var(--drawer-inset) 24px; }
  .homework-detail-drawer > .drawer-footer { padding: 12px var(--drawer-inset) max(12px, env(safe-area-inset-bottom)); border-radius: 0; }
}
</style>
