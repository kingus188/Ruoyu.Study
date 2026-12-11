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
        <h2 class="dialog-title" :class="{ 'is-named': homework && !loading }">{{ loading || !homework ? '作业详情' : homework.title || '未命名作业' }}</h2>
        <div v-if="homework && !loading" class="detail-meta">
          <span v-if="subjectName" class="subject-pill" :class="getSubjectClass(subjectName)">{{ subjectName }}</span>
          <span class="status-tag" :class="`tag-${statusKey}`">{{ statusLabel }}</span>
          <span v-if="homework.homeworkType === 'PeriodicCheckIn'" class="type-badge">打卡任务</span>
          <span v-else class="grading-badge" :aria-label="`批阅方式：${gradingDescription}`">{{ gradingDescription }}</span>
        </div>
      </div>
      <CloseButton variant="quiet" aria-label="关闭作业详情" @click="handleClose" />
    </template>

    <SkeletonCard v-if="loading" variant="detail" :count="3" />

    <div v-else-if="homework" class="detail-content">
      <!-- Key dates read as one row: when it was set, when it is due, and when it was handed in. -->
      <dl class="detail-facts">
        <div v-if="assignedDay" class="fact">
          <dt>布置</dt>
          <dd>{{ assignedDay }}</dd>
        </div>
        <div class="fact detail-deadline" :class="deadlineHint && `is-${deadlineHint.tone}`">
          <dt>截止</dt>
          <dd>
            <span>{{ homework.deadline ? formatDeadline : '不限' }}</span>
            <span v-if="deadlineHint" class="deadline-hint">{{ deadlineHint.text }}</span>
          </dd>
        </div>
        <div v-if="submittedTime" class="fact">
          <dt>提交</dt>
          <dd class="submission-time"><time :datetime="homework.detail?.submittedAt">{{ submittedTime }}</time></dd>
        </div>
      </dl>

      <!-- Submitting expands here, with the requirements right below, instead of opening a second drawer. -->
      <Transition name="composer">
        <HomeworkSubmitPanel v-if="composer === 'normal'" ref="composerRef" :draft="normalDraft" />
        <CheckInSubmitPanel v-else-if="composer === 'checkin'" ref="composerRef" :draft="checkInDraft" :date="checkInDate" />
      </Transition>

      <!-- The outcome leads once the teacher has reviewed, so phones see it without scrolling. -->
      <div v-if="showReview" class="detail-section review-section">
        <h3 class="section-heading">
          <svg aria-hidden="true" width="15" height="15" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2.2" stroke-linecap="round" stroke-linejoin="round"><polyline points="20 6 9 17 4 12"/></svg>
          教师批阅
        </h3>
        <p v-if="reviewResult" class="review-result"><span class="review-result-label">{{ reviewResult.label }}</span><strong class="review-result-value">{{ reviewResult.value }}</strong><span class="review-result-unit">{{ reviewResult.unit }}</span></p>
        <p v-if="homework.detail?.reviewComments" class="review-comments">{{ homework.detail.reviewComments }}</p>
      </div>

      <div v-if="assignmentInstructions" class="detail-section">
        <h3 class="section-heading">作业要求</h3>
        <p class="requirements-text">{{ assignmentInstructions }}</p>
      </div>

      <HomeworkAttachments :fetcher="apiFetch" :student-id="homework.studentId" :attachments="homework.attachments" />

      <!-- Submitted content -->
      <div v-if="homework.detail && (homework.detail.imagePaths?.length || homework.detail.submissionComments || homework.detail.comments)" class="detail-section">
        <h3 class="section-heading">我的提交<span v-if="homework.detail.imagePaths?.length" class="section-count">{{ normalImageCount }} 张</span></h3>
        <div v-if="homework.detail.imagePaths?.length" class="image-grid">
          <div v-for="(path, idx) in homework.detail.imagePaths" :key="idx" class="image-item">
            <HomeworkAnnotationThumbnail
              class="image-thumb"
              :image-url="resolveImageUrl(path)"
              :document-json="annotationFor(path)?.documentJson"
              :alt="annotationFor(path) ? `查看第 ${idx + 1} 张（含教师批注）` : `查看第 ${idx + 1} 张`"
              @click="openImagePreview(idx)"
            />
            <span class="image-index" aria-hidden="true">{{ idx + 1 }}</span>
            <span v-if="annotationFor(path)" class="image-mark" aria-hidden="true">批注</span>
          </div>
        </div>
        <div v-if="homework.detail.submissionComments || homework.detail.comments" class="submitted-note">
          <span class="submitted-note-label">我的留言</span>
          <p class="submitted-comments">{{ homework.detail.submissionComments || homework.detail.comments }}</p>
        </div>
      </div>

      <!-- Calendar (PeriodicCheckIn only) -->
      <div v-if="homework.homeworkType === 'PeriodicCheckIn'" class="detail-section">
        <h3 class="section-heading">打卡日历</h3>
        <CalendarGrid
          ref="calendarRef"
          :homework-id="homework.id"
          @day-click="onDayClick"
          @loaded="calendarView = $event"
        />
        <p class="calendar-tip">点击已打卡的日期可查看当天提交的照片</p>
      </div>

    </div>

    <template v-if="homework && !loading && (homework.homeworkType === 'Normal' || homework.status !== 3)" #footer>
      <!-- While a panel is open the footer sends it; the summary says what is missing or what failed. -->
      <div v-if="composer" class="detail-actions is-composing">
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
    >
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
      :title="composer === 'checkin' ? '放弃已选的签到照片？' : '放弃已选的图片和备注？'"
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
import { ref, computed, watch, reactive, nextTick } from 'vue'
import { useHomework, type HomeworkView, type CalendarDay, type CalendarViewModel } from '@/composables/useHomework'
import { useToast } from '@shared/composables/useToast'
import { getSubjectClass } from '@/utils/record'
import BaseDrawer from '@shared/components/data/BaseDrawer.vue'
import CloseButton from '@shared/components/common/CloseButton.vue'
import ConfirmDialog from '@shared/components/common/ConfirmDialog.vue'
import SkeletonCard from '@shared/components/common/SkeletonCard.vue'
import CalendarGrid from './CalendarGrid.vue'
import HomeworkSubmitPanel from './HomeworkSubmitPanel.vue'
import CheckInSubmitPanel from './CheckInSubmitPanel.vue'
import { useNormalSubmission, useCheckInSubmission } from '@/composables/useHomeworkSubmission'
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
const normalDraft = reactive(useNormalSubmission(homework, () => handleSubmitSuccess()))
const checkInDraft = reactive(useCheckInSubmission(computed(() => homework.value?.id ?? ''), checkInDate, () => handleDailySubmitSuccess()))
const activeDraft = computed(() => composer.value === 'checkin' ? checkInDraft : normalDraft)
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
  const date = new Date(value)
  if (!Number.isFinite(date.getTime())) return ''
  return date.toLocaleString('zh-CN', {
    year: 'numeric', month: 'long', day: 'numeric', hour: '2-digit', minute: '2-digit', hour12: false,
  })
})
const assignmentInstructions = computed(() =>
  homework.value?.assignmentInstructions || homework.value?.detail?.assignmentInstructions || ''
)
const gradingType = computed(() => homework.value?.gradingType ?? 'Points')
const maxScore = computed(() => homework.value?.maxScore ?? 100)
const gradingDescription = computed(() => {
  if (gradingType.value === 'Percentage') return '正确率'
  if (gradingType.value === 'CommentOnly') return '仅评语'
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

const formatDeadline = computed(() => {
  if (!homework.value?.deadline) return ''
  const date = new Date(homework.value.deadline)
  return date.toLocaleDateString('zh-CN', { month: 'short', day: 'numeric', hour: '2-digit', minute: '2-digit' })
})

/** The day the teacher set the work (legacy rows only have createdAt), e.g. “12月10日 周三”. */
const assignedDay = computed(() => {
  const value = homework.value?.assignedAt || homework.value?.createdAt
  if (!value) return ''
  const date = new Date(value)
  if (!Number.isFinite(date.getTime())) return ''
  return `${date.getMonth() + 1}月${date.getDate()}日 周${'日一二三四五六'[date.getDay()]}`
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
  new Map((homework.value?.detail?.annotations ?? []).map(item => [item.sourceImagePath, item]))
)
const annotationFor = (path: string | undefined) => (path ? annotationsByPath.value.get(path) : undefined) ?? null

const resolveImageUrl = (path: string, size: 'medium' | 'full' = 'medium'): string => {
  return `/api/image?path=${encodeURIComponent(path)}&size=${size}`
}

const loadDetail = async () => {
  if (!props.homeworkId) return
  loading.value = true
  todayDateStr.value = localDateStr(new Date())
  // 切换作业时先清空，避免用上一个作业的日历判断今天是否已打卡
  calendarView.value = null
  try {
    const result = await fetchHomeworkDetail(props.homeworkId)
    if (result.success && result.data) {
      homework.value = result.data
    } else {
      showToast(result.message || '获取详情失败', 'warning')
    }
  } catch {
    showToast('获取详情失败，请稍后重试', 'warning')
  } finally {
    loading.value = false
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

const scrollComposerIntoView = () => nextTick(() => {
  const el = composerRef.value?.$el
  if (!el || !(el instanceof HTMLElement)) return
  const reduce = window.matchMedia?.('(prefers-reduced-motion: reduce)').matches
  el.scrollIntoView({ block: 'nearest', behavior: reduce ? 'auto' : 'smooth' })
})

const openComposer = (kind: 'normal' | 'checkin', date = '') => {
  if (composer.value === kind && (kind === 'normal' || checkInDate.value === date)) {
    scrollComposerIntoView()
    return
  }
  afterDiscard(() => {
    closeComposer()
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

const handleSubmitSuccess = () => {
  closeComposer()
  loadDetail()
  emit('refresh')
}

const handleDailySubmitSuccess = () => {
  closeComposer()
  calendarRef.value?.refresh()
  loadDetail()
  emit('refresh')
}

const openImagePreview = (idx: number) => {
  const paths = homework.value?.detail?.imagePaths
  if (!paths?.length) return
  openPreview(paths, idx)
}

/** 大图看全尺寸，缩略图先占位，复用 ImagePreview 的渐进加载 */
const openPreview = (paths: string[], idx: number) => {
  previewPaths.value = [...paths]
  previewUrls.value = paths.map(p => resolveImageUrl(p, 'full'))
  previewThumbUrls.value = paths.map(p => resolveImageUrl(p, 'medium'))
  previewIndex.value = idx
  showImagePreview.value = true
}

watch(() => props.visible, (val) => {
  if (!val) closeComposer()
  if (val && props.homeworkId) {
    loadDetail()
  }
})

watch(() => props.homeworkId, (val) => {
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

/* A named assignment is the subject of the sheet, so it reads as a display title, not a dialog label. */
.detail-heading .dialog-title.is-named {
  margin: 0;
  font-family: var(--font-display);
  font-size: 21px;
  font-weight: 600;
  line-height: 1.35;
  letter-spacing: .01em;
  color: var(--color-text-primary);
  text-wrap: balance;
}
@media (max-width: 767px) {
  .detail-heading .dialog-title.is-named { font-size: 19px; }
}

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
  margin-top: 10px;
}

.subject-pill, .status-tag, .type-badge, .grading-badge {
  display: inline-flex;
  align-items: center;
  min-height: 24px;
  box-sizing: border-box;
  padding: 2px 8px;
  border: 1px solid transparent;
  border-radius: 6px;
  font-size: 11px;
  line-height: 1.5;
  font-weight: 500;
}

.subject-pill.math { background: var(--color-accent-blue-bg); color: var(--color-accent-blue); }
.subject-pill.chinese { background: var(--color-accent-red-bg); color: var(--color-accent-red); }
.subject-pill.english { background: var(--color-accent-blue-bg); color: var(--color-accent-blue); }
.subject-pill.physics { background: var(--color-accent-orange-bg); color: var(--color-accent-orange); }
.subject-pill.chemistry { background: var(--color-accent-green-bg); color: var(--color-accent-green); }
.subject-pill.biology { background: var(--color-accent-green-bg); color: var(--color-accent-green); }
.subject-pill.history { background: var(--color-accent-yellow-bg); color: var(--color-accent-yellow); }
.subject-pill.geography { background: var(--color-accent-blue-bg); color: var(--color-accent-blue); }
.subject-pill.politics { background: var(--color-accent-red-bg); color: var(--color-accent-red); }
.subject-pill.default { background: var(--color-surface-subtle); color: var(--color-text-secondary); }

.status-tag { gap: 6px; font-weight: 600; }
.status-tag::before {
  content: '';
  width: 6px;
  height: 6px;
  border-radius: 50%;
  background: currentColor;
}
.status-tag.tag-pending { background: var(--color-accent-yellow-bg); color: var(--color-accent-yellow); border-color: var(--color-accent-yellow-border); }
.status-tag.tag-submitted { background: var(--color-accent-blue-bg); color: var(--color-accent-blue); border-color: var(--color-accent-blue-border); }
.status-tag.tag-reviewed { background: var(--color-accent-green-bg); color: var(--color-accent-green); border-color: var(--color-accent-green-border); }

.type-badge, .grading-badge {
  background: var(--color-surface-subtle);
  border-color: var(--color-border);
  color: var(--color-text-secondary);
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

/* Section titles share the app's serif voice and trail a hairline, like the page sections. */
.section-heading {
  display: flex;
  align-items: baseline;
  gap: 8px;
  margin: 0 0 4px;
  font-family: var(--font-display);
  font-size: 16px;
  font-weight: 600;
  color: var(--color-text-primary);
}

.section-heading::after {
  content: '';
  flex: 1;
  align-self: center;
  height: 1px;
  margin-left: 4px;
  background: var(--color-border-subtle);
}

.section-count {
  font-family: var(--font-sans);
  font-size: 12px;
  font-weight: 400;
  color: var(--color-text-muted);
}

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
  position: absolute;
  top: 6px;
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
  left: 6px;
  background: color-mix(in srgb, var(--color-text-primary) 72%, transparent);
  color: var(--color-surface-elevated);
  font-variant-numeric: tabular-nums;
}

.image-mark {
  right: 6px;
  background: var(--color-accent-red);
  color: var(--color-surface-elevated);
}

.submitted-note {
  display: flex;
  flex-direction: column;
  gap: 4px;
  padding: 2px 0 2px 12px;
  border-left: 3px solid var(--color-border);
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

/* The teacher's brief reads like a note pinned to the sheet. */
.requirements-text {
  margin: 0;
  padding: 12px 16px 13px 18px;
  font-size: 14px;
  line-height: 1.85;
  color: var(--color-text-secondary);
  white-space: pre-wrap;
  overflow-wrap: anywhere;
  border: 1px solid var(--color-border-subtle);
  border-radius: 12px;
  background: var(--paper-high);
  box-shadow: inset 3px 0 0 color-mix(in srgb, var(--color-brand) 38%, transparent);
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
  .composer-enter-active,
  .composer-leave-active {
    transition: opacity 0.15s linear;
  }

  .composer-enter-from,
  .composer-leave-to {
    transform: none;
  }
}

.calendar-tip {
  margin: 4px 0 0 0;
  font-size: 12px;
  color: var(--color-text-muted);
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
.homework-detail-drawer > .drawer-footer { padding: 14px var(--drawer-inset) max(14px, env(safe-area-inset-bottom)); }
@media (max-width: 767px) {
  .drawer-overlay > .homework-detail-drawer { width: 100%; }
  .homework-detail-drawer > .drawer-handle { order: -1; margin: 10px auto 0; }
  .homework-detail-drawer.drawer-container { --drawer-inset: 20px; }
  .homework-detail-drawer > .drawer-header { padding: 10px calc(var(--drawer-inset) - 14px) 14px var(--drawer-inset); gap: 12px; }
  .homework-detail-drawer > .drawer-body { padding: 20px var(--drawer-inset) 24px; }
  .homework-detail-drawer > .drawer-footer { padding: 12px var(--drawer-inset) max(12px, env(safe-area-inset-bottom)); border-radius: 0; }
}
</style>
