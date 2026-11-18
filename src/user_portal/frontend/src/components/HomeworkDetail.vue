<template>
  <BaseDrawer :visible="visible" max-width="680px" drawer-class="homework-detail-drawer" @close="handleClose">
    <template #header>
      <div class="detail-heading">
        <h2 class="detail-title">{{ loading || !homework ? '作业详情' : homework.title || '未命名作业' }}</h2>
        <div v-if="homework && !loading" class="detail-meta">
          <span v-if="subjectName" class="subject-pill" :class="getSubjectClass(subjectName)">{{ subjectName }}</span>
          <span class="status-tag" :class="`tag-${statusKey}`">{{ statusLabel }}</span>
          <span v-if="homework.homeworkType === 'PeriodicCheckIn'" class="type-badge">打卡任务</span>
          <span v-else class="grading-badge" :aria-label="`批阅方式：${gradingDescription}`">{{ gradingDescription }}</span>
        </div>
      </div>
      <CloseButton aria-label="关闭作业详情" @click="handleClose" />
    </template>

    <!-- Loading -->
    <div v-if="loading" class="detail-loading">
      <div class="global-spinner"></div>
      <span>加载中...</span>
    </div>

    <div v-else-if="homework" class="detail-content">
      <!-- Basic info -->
      <div v-if="homework.deadline" class="detail-deadline">
        <svg aria-hidden="true" width="14" height="14" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round">
          <circle cx="12" cy="12" r="10"/>
          <polyline points="12 6 12 12 16 14"/>
        </svg>
        {{ formatDeadline }} 截止
      </div>

      <div v-if="assignmentInstructions" class="detail-section">
        <h3 class="section-heading">作业要求</h3>
        <p class="requirements-text">{{ assignmentInstructions }}</p>
      </div>

      <HomeworkAttachments :attachments="homework.attachments" />

      <!-- Submitted content -->
      <div v-if="homework.detail && (submittedTime || homework.detail.imagePaths?.length || homework.detail.submissionComments || homework.detail.comments)" class="detail-section">
        <h3 class="section-heading">我的提交<span v-if="homework.detail.imagePaths?.length" class="section-count">{{ normalImageCount }} 张</span></h3>
        <p v-if="submittedTime" class="submission-time">
          提交时间 <time :datetime="homework.detail.submittedAt">{{ submittedTime }}</time>
        </p>
        <div v-if="homework.detail.imagePaths?.length" class="image-grid">
          <HomeworkAnnotationThumbnail
            v-for="(path, idx) in homework.detail.imagePaths"
            :key="idx"
            class="image-thumb"
            :image-url="resolveImageUrl(path)"
            :document-json="annotationFor(path)?.documentJson"
            :alt="annotationFor(path) ? `查看第 ${idx + 1} 张（含教师批注）` : `查看第 ${idx + 1} 张`"
            @click="openImagePreview(idx)"
          />
        </div>
        <p v-if="homework.detail.submissionComments || homework.detail.comments" class="submitted-comments">
          {{ homework.detail.submissionComments || homework.detail.comments }}
        </p>
      </div>

      <div v-if="homework.status === 3 && homework.detail && (reviewResultText || homework.detail.reviewComments)" class="detail-section review-section">
        <h3 class="section-heading">教师批阅</h3>
        <p v-if="reviewResultText" class="review-result">{{ reviewResultText }}</p>
        <p v-if="homework.detail.reviewComments" class="review-comments">{{ homework.detail.reviewComments }}</p>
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
      <!-- Normal homework always allows appending until the 30-image total is reached. -->
      <div class="detail-actions">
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
        <template v-else>
          <button
            v-if="normalImageCount < MAX_TOTAL_IMAGE_COUNT"
            class="action-btn primary"
            @click="showSubmitModal = true"
          >
            <svg width="16" height="16" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round">
              <polyline points="20 6 9 17 4 12"/>
            </svg>
            {{ homework.status === 1 ? '提交作业' : '继续上传' }}
          </button>
          <p v-else class="image-limit-tip">已达到单个作业 {{ MAX_TOTAL_IMAGE_COUNT }} 张图片上限</p>
        </template>
      </div>
    </template>

    <!-- Submit Modal -->
    <SubmitModal
      :visible="showSubmitModal"
      :homework="homework"
      @close="showSubmitModal = false"
      @submitted="handleSubmitSuccess"
    />

    <!-- Daily Submit Modal -->
    <DailySubmitModal
      :visible="showDailyModal"
      :homework-id="homework?.id || ''"
      :date="dailyDate"
      @close="showDailyModal = false"
      @submitted="handleDailySubmitSuccess"
    />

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
  </BaseDrawer>
</template>

<script setup lang="ts">
import HomeworkAttachments from '@shared/components/data/HomeworkAttachments.vue'
import { ref, computed, watch } from 'vue'
import { useHomework, type HomeworkView, type CalendarDay, type CalendarViewModel } from '@/composables/useHomework'
import { useToast } from '@shared/composables/useToast'
import { getSubjectClass } from '@/utils/record'
import BaseDrawer from '@shared/components/data/BaseDrawer.vue'
import CloseButton from '@shared/components/common/CloseButton.vue'
import CalendarGrid from './CalendarGrid.vue'
import SubmitModal from './SubmitModal.vue'
import DailySubmitModal from './DailySubmitModal.vue'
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
const showSubmitModal = ref(false)
const showDailyModal = ref(false)
const dailyDate = ref('')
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
const reviewResultText = computed(() => {
  if (gradingType.value === 'CommentOnly') return ''
  const value = homework.value?.detail?.gradeValue ?? homework.value?.detail?.score
  if (value === undefined || value === null) return ''
  return gradingType.value === 'Percentage'
    ? `正确率：${value}%`
    : `得分：${value} / ${maxScore.value} 分`
})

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

const handleClose = () => {
  emit('close')
}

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
  dailyDate.value = date
  showDailyModal.value = true
}

const handleSubmitSuccess = () => {
  showSubmitModal.value = false
  loadDetail()
  emit('refresh')
}

const handleDailySubmitSuccess = () => {
  showDailyModal.value = false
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
  if (val && props.homeworkId) {
    loadDetail()
  }
})

watch(() => props.homeworkId, (val) => {
  if (val && props.visible) {
    loadDetail()
  }
})
</script>

<style scoped>
.detail-loading {
  display: flex;
  align-items: center;
  justify-content: center;
  gap: 8px;
  padding: 64px 20px;
  color: var(--color-text-muted);
  font-size: 14px;
}

.global-spinner {
  width: 24px;
  height: 24px;
  border: 2.5px solid var(--color-border);
  border-top-color: var(--color-brand-lighter);
  border-radius: 50%;
  animation: spin 0.7s linear infinite;
}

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

.detail-content :deep(.assignment-attachments) { margin: 0; }

.detail-section {
  display: flex;
  flex-direction: column;
  gap: 8px;
}

.detail-title {
  font-family: var(--font-display);
  font-size: 22px;
  font-weight: 600;
  color: var(--color-text-primary);
  margin: 0;
  line-height: 1.5;
  overflow-wrap: anywhere;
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

.status-tag.tag-pending { background: var(--color-accent-yellow-bg); color: var(--color-accent-yellow); border-color: var(--color-accent-yellow-border); }
.status-tag.tag-submitted { background: var(--color-accent-blue-bg); color: var(--color-accent-blue); border-color: var(--color-accent-blue-border); }
.status-tag.tag-reviewed { background: var(--color-accent-green-bg); color: var(--color-accent-green); border-color: var(--color-accent-green-border); }

.type-badge, .grading-badge {
  background: var(--color-surface-subtle);
  border-color: var(--color-border);
  color: var(--color-text-secondary);
}

.detail-deadline {
  display: flex;
  align-items: center;
  gap: 7px;
  font-size: 12px;
  color: var(--color-text-muted);
}

.section-heading {
  display: flex;
  align-items: center;
  gap: 8px;
  font-size: 14px;
  font-weight: 600;
  color: var(--color-text-primary);
  margin: 0 0 4px;
}

.section-count {
  font-size: 12px;
  font-weight: 400;
  color: var(--color-text-muted);
}

.submission-time {
  display: flex;
  flex-wrap: wrap;
  gap: 4px 8px;
  margin: 0;
  font-size: 13px;
  line-height: 1.6;
  color: var(--color-text-secondary);
}

.submission-time time {
  font-variant-numeric: tabular-nums;
}

.image-grid {
  display: grid;
  grid-template-columns: repeat(auto-fill, minmax(100px, 1fr));
  gap: 8px;
}

.image-grid .image-thumb {
  border: 1px solid var(--color-border);
}

.submitted-comments {
  font-size: 14px;
  color: var(--color-text-secondary);
  line-height: 1.6;
  padding: 12px;
  background: var(--color-surface-subtle);
  border-radius: var(--radius-sm);
  margin: 0;
  white-space: pre-wrap;
  overflow-wrap: anywhere;
}

.detail-actions {
  display: flex;
  width: 100%;
  gap: 10px;
}

.requirements-text {
  margin: 0;
  font-size: 14px;
  line-height: 1.85;
  color: var(--color-text-secondary);
  white-space: pre-wrap;
  overflow-wrap: anywhere;
}

.review-section {
  padding: 16px;
  border: 1px solid var(--color-accent-green-border);
  background: var(--color-accent-green-bg);
  border-radius: 12px;
}
.review-result { margin: 0; font-size: 18px; font-weight: 600; color: var(--color-brand); }
.review-comments { margin: 0; font-size: 14px; line-height: 1.8; white-space: pre-wrap; overflow-wrap: anywhere; color: var(--color-text-secondary); }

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

.action-btn.secondary:hover {
  border-color: var(--color-border-hover);
  color: var(--color-text-primary);
}

.action-btn:focus-visible { outline: 2px solid var(--color-brand); outline-offset: 3px; }

.action-btn:disabled {
  opacity: 0.5;
  cursor: not-allowed;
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
.homework-detail-drawer > .drawer-header {
  display: flex;
  align-items: flex-start;
  gap: 16px;
  padding: 24px 28px 20px;
  border-bottom: 1px solid var(--color-border-subtle);
}
.homework-detail-drawer > .drawer-header .close-btn {
  position: static;
  flex: 0 0 40px;
  height: 40px;
}
.homework-detail-drawer > .drawer-header .close-btn:focus-visible { outline: 2px solid var(--color-brand); outline-offset: 3px; }
.homework-detail-drawer > .drawer-body { padding: 22px 28px 28px; }
.homework-detail-drawer > .drawer-footer { padding: 14px 28px max(14px, env(safe-area-inset-bottom)); }
@media (max-width: 767px) {
  .drawer-overlay > .homework-detail-drawer { width: 100%; }
  .homework-detail-drawer > .drawer-handle { order: -1; margin: 10px auto 0; }
  .homework-detail-drawer > .drawer-header { padding: 16px 20px; gap: 12px; }
  .homework-detail-drawer > .drawer-body { padding: 20px 20px 24px; }
  .homework-detail-drawer > .drawer-footer { padding: 12px 20px max(12px, env(safe-area-inset-bottom)); border-radius: 0; }
}
</style>
