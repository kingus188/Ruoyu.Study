<template>
  <div v-if="discoveryError" class="emenda-discovery" role="status">
    {{ discoveryError }} <button type="button" @click="discover">重新加载</button>
  </div>
  <div v-else-if="!reviewer && options && !options.enabled" class="emenda-discovery" role="status">
    错题资料暂不可用。<button type="button" @click="discover">重新检查</button>
  </div>
  <slot v-if="visible && options?.canUpload && !reviewer" name="upload" :duplicates="draft.matches" :confirm-reuse="() => draft.confirm()" :files="files" :busy="uploading" :percent="uploadPercent" :upload-status="uploadStatus" :admission="admission" :error="uploadError" :change="chooseFiles" :submit="upload" />
  <slot name="records" :archive-refresh="archiveRefresh" :options="options" :page="page" :previous-page="() => loadJobs(page - 1)" :jobs="jobs" :open-job="showDetail" :open-worksheet="showDetail" :listing="listing" :list-error="listError" :start-job="start" :starting-ids="startingIds" :start-error="startError" :refresh="loadJobs" :has-more="hasMore && page < 100" :load-more="() => loadJobs(page + 1)" />
  <dialog v-if="visible" ref="container" :class="worksheet ? 'ip-panel sheet-detail' : 'extraction-dialog'" aria-label="上传记录详情" closedby="closerequest" @close="onDialogClose">
    <header v-if="worksheet" class="sheet-head">
      <button class="back" type="button" autofocus @click="dismiss">← 返回上传记录</button>
      <span><time :datetime="worksheet.createdAt">{{ uploadDate.format(new Date(worksheet.createdAt)) }}</time> · {{ worksheet.pageCount }} 张</span>
      <div class="sheet-status" tabindex="-1">
        <h3 class="dialog-title" aria-live="polite" :class="{ pending: pendingCount || pendingCount === null }">{{ reviewStatus }}</h3>
        <button v-if="hasConfirmed" type="button" :aria-expanded="showConfirmed"
          @click="showConfirmed = !showConfirmed">{{ showConfirmed ? '隐藏已确认' : '显示已确认' }}</button>
        <button v-if="displayedQuestions.length" type="button" class="jump-pages" @click="focusPages">查看原卷</button>
      </div>
    </header>
    <header v-else class="detail-head">
      <button class="back-button" type="button" aria-label="关闭详情" title="返回上传记录" autofocus @click="dismiss">
        <svg width="20" height="20" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.7" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true"><path d="m11 5-7 7 7 7M4 12h16"/></svg>
      </button>
      <h2 class="dialog-title">上传记录详情</h2>
      <small v-if="selected" class="detail-meta">
        <time :datetime="selected.createdAt" :title="exactLabel(selected.createdAt)">{{ momentLabel(selected.createdAt) || '时间未知' }}</time> ·
        <button v-if="showOriginals" type="button" class="original-link" @click="originals?.focusGallery()">{{ selected.sources.length }} 张原图</button>
        <span v-else>{{ selected.sources.length }} 张原图</span>
      </small>
    </header>
    <div class="detail-body">
      <p v-if="error" class="feedback error" role="alert">{{ error }}</p>
      <p v-if="notice" class="feedback" role="status">{{ notice }}</p>
      <p v-if="detailLoading && !selected" role="status">正在读取上传记录…</p>
      <article v-if="worksheet || selected" tabindex="-1" class="job-detail" :class="{ worksheet: worksheetReview }" aria-label="识题任务详情" :aria-busy="detailLoading">
        <section v-if="!worksheet && selected?.status === 'Succeeded' && version > 0" class="recognition-summary" aria-label="识别结果概览" tabindex="-1">
          <template v-if="worksheetReview">
            <h3 aria-live="polite">{{ reviewStatus }}</h3>
            <button v-if="hasConfirmed" type="button" class="task-hint" :aria-expanded="showConfirmed"
              @click="showConfirmed = !showConfirmed">{{ showConfirmed ? '隐藏已确认' : '显示已确认' }}</button>
          </template>
          <div v-else-if="selected?.summary">
            <h3>{{ reviewer ? '任教学科识别' : '识别' }} <b>{{ selected.summary.total }}</b> 题 · 收录 <b>{{ selected.summary.collected ?? reviewQuestions.length }}</b> 题</h3>
            <p v-if="reviewQuestions.length || reviewer" class="summary-counts">
              <span>判错 {{ outcomes.incorrect }}</span><span v-if="outcomes.unknown">待核实 {{ outcomes.unknown }}</span><span v-if="outcomes.correct">主动收录 {{ outcomes.correct }}</span>
              <span v-if="reviewer && pendingCount !== null">任教学科待确认 {{ pendingCount }}</span>
            </p>
          </div>
          <h3 v-else>题目统计暂时无法读取</h3>
          <button v-if="selected?.sources.length && !options?.worksheetArchives" class="task-hint" type="button" data-trigger="task" :disabled="writing || active(selected)"
            :aria-expanded="panel === 'task'" @click="togglePanel('task')">重新分析</button>
        </section>
        <EmendaHintEditor v-if="panel === 'task'" v-model="drafts.task" class="task-editor"
          allow-empty label="本次整卷分析的补充说明（选填）"
          placeholder="例如：第二页是续答，请一起核对。&#10;或者：第15题也是错题，请补进来。"
          action="开始分析" :busy="writing" :submit="options?.canReanalyze ? reanalyze : undefined" @close="cancelPanel" />
        <div class="record-layout" :class="{ 'with-originals': showOriginals }">
          <div v-if="selected" class="record-results">
            <p v-if="selected?.reanalysisStatus === 'Failed'" class="feedback error" role="status">{{ selected.reanalysisScope === 'question' ? '单题修改失败，已保留上次识别结果。' : '重新分析失败，已保留上次识别结果。' }}</p>
            <section v-if="!options?.worksheetArchives && selected?.status === 'Failed'" class="failed-task" aria-label="处理失败">
              <h3>处理失败</h3>
              <p v-if="selected.errorCode === 'analysis_provider_unavailable'">处理服务暂时不可用。<template v-if="!reviewer && options?.canUpload && !retryExhausted">请稍后用原图重试，无需重新上传。</template></p>
              <p v-else>这次上传未能生成识别结果。<template v-if="!reviewer && options?.canUpload && !retryExhausted">可以用原图再试一次，也可以更换照片后重新上传。</template></p>
              <p v-if="!reviewer && options?.canUpload && retryExhausted" role="status">自助分析次数已用完（5/5），请联系管理员用原图重试。</p>
              <div v-if="!reviewer && options?.canUpload" class="recovery-actions">
                <button class="primary" type="button" :disabled="writing || detailLoading || retryExhausted" @click="retry">{{ writing ? '正在重试…' : '用原图重试' }}</button>
                <button type="button" :disabled="writing || detailLoading" @click="reupload('failed')">更换照片</button>
              </div>
              <details v-if="selected.errorCode" class="failure-code">
                <summary>错误信息</summary><code>{{ selected.errorCode }}</code>
              </details>
            </section>
            <p v-if="detailLoading && !reviewQuestions.length && !worksheetReview" role="status">正在读取识题结果…</p>
            <section v-for="view in displayedQuestions" :key="view.question.id" class="question" :data-question-id="view.question.id"
              :data-subject="subjects[view.question.subject] ? view.question.subject : undefined" tabindex="-1" :aria-label="questionLabel(view)">
              <div class="question-head">
                <div class="question-title">
                  <h3>
                    <span class="subject-chip">{{ subjects[view.question.subject] || '未知学科' }}</span>{{ ' ' }}
                    <span class="grade">{{ grades[view.question.grade ?? 0] || '年级未识别' }}</span>{{ ' ' }}
                    <span class="question-number">{{ view.question.questionNumber ? `第 ${view.question.questionNumber} 题` : '题号未知' }}</span>
                  </h3>
                  <small v-if="view.question.outcome === 'unknown' && items[view.question.id]?.reviewStatus === 1">作答结果待核实</small>
                  <small v-else-if="isRequestedCorrect(view)">主动收录 · 作答正确</small>
                </div>
                <div class="question-tools">
                  <button v-if="view.question.statement" type="button" class="statement-toggle"
                    :aria-expanded="expandedStatements.has(view.question.id)" :aria-controls="'statement-' + view.question.id"
                    @click="toggleStatement(view.question.id)">
                    {{ expandedStatements.has(view.question.id) ? '收起题干' : '查看题干' }}
                    <span class="disclosure-arrow" aria-hidden="true"></span>
                  </button>
                  <button v-if="items[view.question.id]?.reviewStatus === 2" type="button" class="confirmed-toggle"
                    :aria-expanded="expandedConfirmed.has(view.question.id)" :aria-controls="expandedConfirmed.has(view.question.id) ? 'question-body-' + view.question.id : undefined"
                    @click="toggleConfirmed(view.question.id)">
                    <span>已确认</span>{{ expandedConfirmed.has(view.question.id) ? '收起' : '展开' }}
                    <span class="disclosure-arrow" aria-hidden="true"></span>
                  </button>
                  <button v-else-if="isJudgedMistake(view) && items[view.question.id]?.reviewStatus === 1 && !itemErrors[view.question.id]" type="button"
                    class="adjust-trigger" :disabled="writing || detailLoading" :data-trigger="'adjust-' + view.question.id"
                    :aria-expanded="panel === 'adjust-' + view.question.id" @click="togglePanel('adjust-' + view.question.id)">修改</button>
                </div>
              </div>
              <p v-if="view.question.statement" v-show="expandedStatements.has(view.question.id)"
                :id="'statement-' + view.question.id" class="question-statement">{{ view.question.statement }}</p>
              <div v-if="items[view.question.id]?.reviewStatus === 2 && itemErrors[view.question.id]" class="readback-warning">
                <span role="status">已收录到错题本，题目详情暂未刷新。</span>
                <button type="button" @click="loadItem(view)">重新读取</button>
              </div>
              <p v-if="questionFeedback[view.question.id]" class="readback-warning" role="status">{{ questionFeedback[view.question.id] }}</p>
              <EmendaHintEditor v-if="panel === 'adjust-' + view.question.id && items[view.question.id]?.reviewStatus === 1"
                v-model="drafts[view.question.id]" class="question-editor" :label="'希望怎样调整' + questionName(view) + '？'"
                placeholder="例如：请补上第二页最后一行验算。&#10;或者：我写的是 6，请重新核对。"
                action="调整题目" :busy="writing" :submit="options?.canAdjustQuestion ? text => adjustQuestion(view, text) : undefined" @close="cancelPanel" />
              <p v-if="removalError?.id === view.question.id" class="feedback error" role="alert">{{ removalError.text }}</p>
              <div v-if="showQuestionBody(view)" :id="'question-body-' + view.question.id" class="question-body">
                <div class="question-evidence">
                  <EmendaQuestionCrops v-if="view.images.length" :key="selected.id + ':' + version + ':' + view.question.id"
                    :view="view" :images="images" :crop-key="cropKey" :load-crop="loadCrop" />
                  <p v-else class="muted">暂无题图</p>
                </div>
                <div class="question-analysis">
                  <p v-if="!view.itemId" class="muted">此题尚未关联错题记录。</p>
                  <p v-if="items[view.question.id]?.reviewStatus === 1 && items[view.question.id]?.supplementReason" class="feedback">此题待补图：{{ items[view.question.id]!.supplementReason }}</p>
                  <MistakeAnswerAnalysis v-if="view.question.evidence" :outcome="view.question.outcome" :evidence="view.question.evidence" />
                  <p v-if="items[view.question.id]?.reviewStatus !== 2 && itemErrors[view.question.id]" class="error">{{ itemErrors[view.question.id] }} <button type="button" @click="loadItem(view)">重新读取审核结果</button></p>
                  <p v-if="items[view.question.id]?.rootCause?.trim()" class="root-cause">错因：{{ items[view.question.id]?.rootCause }}</p>
                  <details v-if="view.question.studentAnswer || view.question.referenceAnswer || view.question.explanation" class="analysis-details">
                    <summary v-if="view.question.studentAnswer || view.question.referenceAnswer">{{ view.question.explanation ? '查看答案与解题过程' : '查看答案' }}</summary>
                    <summary v-else>查看解题过程</summary>
                    <MistakeAnswerAnalysis :answer-label="reviewer ? '学生作答' : '我的作答'" :student-answer="view.question.studentAnswer"
                      :reference-answer="view.question.referenceAnswer" :explanation="view.question.explanation" />
                  </details>
                  <p v-if="version > 0 && items[view.question.id]?.reviewStatus === 1 && !options?.canReview" class="muted">当前门户尚未开放确认操作。</p>
                </div>
                <div v-if="items[view.question.id]?.reviewStatus === 1 && (panel === 'remove-' + view.question.id || panel === 'confirm-' + view.question.id)"
                  class="decision-check" :class="{ removing: panel === 'remove-' + view.question.id }" role="group" :aria-label="questionName(view) + '操作确认'"
                  @keydown.esc.stop.prevent="cancelPanel">
                  <template v-if="panel === 'remove-' + view.question.id">
                    <strong>从本次清单移除{{ questionName(view) }}？</strong>
                    <p>{{ isRequestedCorrect(view) ? '这道题会从错题清单移除，原题和作答会保留。' : '这道题将从本次错题清单移除。' }}</p>
                  </template>
                  <template v-else>
                    <strong>将{{ questionName(view) }}收录到错题本？</strong>
                    <p>收录后，无法再从本次上传中移除这道题。</p>
                    <p v-if="pendingCount === 1 && !worksheetReview">处理完最后一道错题后，本次上传将从列表移除。已收录的题图仍可在错题本查看。</p>
                  </template>
                  <div class="check-actions">
                    <button type="button" data-panel-focus @click="cancelPanel">取消</button>
                    <button class="commit" type="button" :disabled="writing || detailLoading" @click="commitDecision(view)">
                      {{ panel === 'remove-' + view.question.id ? '确定移除' : '确定收录' }}
                    </button>
                  </div>
                </div>
                <div v-else-if="items[view.question.id] && items[view.question.id]!.reviewStatus !== 2" class="decision">
                  <button v-if="canRemoveMistake(view)" class="remove-mistake" type="button" :disabled="writing || detailLoading"
                    :data-trigger="'remove-' + view.question.id" @click="togglePanel('remove-' + view.question.id)">
                    <span aria-hidden="true" class="remove-icon"></span>{{ removingId === view.question.id ? '正在移除…' : '移除' }}
                  </button>
                  <strong v-else-if="items[view.question.id]!.reviewStatus !== 1">{{ reviewLabel(items[view.question.id]!.reviewStatus) }}</strong>
                  <button v-if="version > 0 && items[view.question.id]!.reviewStatus === 1" class="primary" type="button"
                    :data-trigger="'confirm-' + view.question.id" :disabled="writing || detailLoading || !options?.canReview" @click="togglePanel('confirm-' + view.question.id)">
                    确认
                  </button>
                </div>
              </div>
            </section>
          </div>
          <div v-if="worksheet" ref="sheetPages" class="sheet-pages" tabindex="-1">
            <ExamGallery :key="worksheet.id" :path="worksheetPath" :count="worksheet.pageCount" :fetcher="fetcher" />
          </div>
          <EmendaOriginalGallery v-else-if="selected && showOriginals" ref="originals" :key="selected.id + ':' + version"
            :sources="selected.sources" :images="images" :load-source="loadSource" />
        </div>
      </article>
    </div>
  </dialog>
</template>

<script setup lang="ts">
import { computed, nextTick, ref, watch } from 'vue'
import ExamGallery from './ExamGallery.vue'
import MistakeAnswerAnalysis from './MistakeAnswerAnalysis.vue'
import EmendaOriginalGallery from './EmendaOriginalGallery.vue'
import EmendaQuestionCrops from './EmendaQuestionCrops.vue'
import EmendaHintEditor from './EmendaHintEditor.vue'
import { exactLabel, momentLabel } from '../../utils/dateTime'
import { isJudgedMistake, isRequestedCorrect, useEmendaWorkspace } from '../../composables/useEmendaWorkspace'
import type { EmendaFetcher, EmendaQuestionView, WorksheetUpload } from '../../types/emenda'
const emit = defineEmits<{ reupload: [status: string]; saved: [] }>()
const props = defineProps<{ studentId: string; fetcher: EmendaFetcher; sessionKey: string; reviewer?: boolean }>()
const { draft, worksheet, openWorksheet, archiveRefresh, options, visible, discoveryError, error, listError, notice, jobs, startingIds, startError, start, page, hasMore, listing, selected, reviewQuestions, version, detailLoading, files, admission, uploadError, uploadPercent, uploadStatus, uploading, writing, items, itemErrors, images, active, discover, loadJobs, refreshUploads, openJob, close, chooseFiles, upload, retry, retryExhausted, cropKey, loadCrop, loadSource, loadItem, review, reanalyze, adjustQuestion, questionFeedback, canRemoveMistake, removeMistake, removingId, removalError } = useEmendaWorkspace(props, (id, uploadClosed) => {
  emit('saved')
  if (uploadClosed) dismiss()
  else void focusSavedQuestion(id)
}, () => {
  if (container.value?.open) dismiss()
  else void loadJobs()
})
const uploadDate = new Intl.DateTimeFormat('zh-CN', { year: 'numeric', month: 'long', day: 'numeric', hour: '2-digit', minute: '2-digit' })
const worksheetPath = computed(() => '/api/students/' + encodeURIComponent(props.studentId) + '/worksheets/' + encodeURIComponent(worksheet.value?.id ?? ''))
const showOriginals = computed(() => !worksheet.value && !!selected.value?.sources.length && (!props.reviewer || options.value?.canReadOriginals))
const outcomes = computed(() => {
  const summary = selected.value?.summary
  if (summary?.uncertain !== undefined && summary.requested !== undefined) {
    return { correct: summary.requested, incorrect: summary.incorrect, unknown: summary.uncertain }
  }
  // Older portal responses include only the combined count; their current questions retain each outcome.
  const counts = { correct: 0, incorrect: 0, unknown: 0 }
  for (const { question } of reviewQuestions.value) {
    if (question.outcome === 'correct' || question.outcome === 'incorrect' || question.outcome === 'unknown') counts[question.outcome]++
  }
  return counts
})
const worksheetReview = computed(() => !props.reviewer && options.value?.worksheetArchives)
const showConfirmed = ref(false)
function isConfirmed(view: EmendaQuestionView) {
  const id = view.question.id
  return items.value[id]?.reviewStatus === 2 && !itemErrors.value[id]
}
const hasConfirmed = computed(() => reviewQuestions.value.some(isConfirmed))
const displayedQuestions = computed(() => {
  if (!worksheetReview.value || showConfirmed.value) return reviewQuestions.value
  return reviewQuestions.value.filter(view => {
    const id = view.question.id
    if (detailLoading.value && !items.value[id] && !itemErrors.value[id]) return false
    return !isConfirmed(view)
  })
})
const pendingCount = computed(() => {
  if (worksheet.value?.reviewJob && !selected.value) return null
  let count = 0
  for (const view of reviewQuestions.value) {
    if (!view.itemId && !worksheetReview.value) continue
    const id = view.question.id
    const status = items.value[id]?.reviewStatus
    if (status === 2) continue
    if (itemErrors.value[id] || (status !== 1 && status !== 3)) return null
    if (status === 1) count++
  }
  return count
})
const reviewStatus = computed(() => {
  if (worksheet.value?.status === 'saved') return '已保存'
  if (pendingCount.value === null) return detailLoading.value ? '正在读取审核状态…' : '审核状态暂未完整加载'
  return pendingCount.value ? '待审核 ' + pendingCount.value + ' 题' : '已完成'
})
const sheetPages = ref<HTMLElement>()
function focusPages() {
  sheetPages.value?.focus({ preventScroll: true })
  sheetPages.value?.scrollIntoView({ block: 'start' })
}
const originals = ref<InstanceType<typeof EmendaOriginalGallery>>()
const expandedConfirmed = ref(new Set<string>())
const expandedStatements = ref(new Set<string>())
function toggleStatement(id: string) {
  if (expandedStatements.value.has(id)) expandedStatements.value.delete(id)
  else expandedStatements.value.add(id)
}
const panel = ref('')
const drafts = ref<Record<string, string>>({ task: '' })
function questionName(view: EmendaQuestionView) { return view.question.questionNumber ? '第 ' + view.question.questionNumber + ' 题' : '这道题' }
async function cancelPanel() {
  const key = panel.value
  panel.value = ''
  await nextTick()
  container.value?.querySelector<HTMLButtonElement>(`[data-trigger="${CSS.escape(key)}"]`)?.focus({ preventScroll:true })
}
async function togglePanel(key: string) {
  if (key === panel.value) return cancelPanel()
  panel.value = key
  if (key.startsWith('adjust-')) drafts.value[key.slice(7)] ??= ''
  await nextTick()
  container.value?.querySelector<HTMLElement>('[data-panel-focus]')?.focus({ preventScroll:true })
}
let decisionIndex = 0
async function commitDecision(view: EmendaQuestionView) {
  const key = panel.value
  if (writing.value || items.value[view.question.id]?.reviewStatus !== 1) return
  decisionIndex = displayedQuestions.value.indexOf(view)
  if (key === 'remove-' + view.question.id) await removeMistake(view.question.id)
  if (key === 'confirm-' + view.question.id && !itemErrors.value[view.question.id]) await review(view)
  if (panel.value === key) await cancelPanel()
}
function toggleConfirmed(id: string) {
  if (expandedConfirmed.value.has(id)) expandedConfirmed.value.delete(id)
  else expandedConfirmed.value.add(id)
}
function showQuestionBody(view: EmendaQuestionView) {
  const id = view.question.id
  if (items.value[id]?.reviewStatus === 2) return expandedConfirmed.value.has(id)
  return !!selected.value && (!view.itemId || !!items.value[id] || !!itemErrors.value[id])
}
watch([() => selected.value?.id, version], () => {
  panel.value = ''; drafts.value = { task: '' }
})
watch(() => selected.value?.id, () => {
  showConfirmed.value = false
  expandedConfirmed.value.clear()
  expandedStatements.value.clear()
})
const container = ref<HTMLDialogElement>()
async function focusSavedQuestion(id: string) {
  await nextTick()
  if (!container.value?.open) return
  // A confirmed card leaves the pending list. Continue at its position, or the last remaining card.
  const cards = container.value.querySelectorAll<HTMLElement>('[data-question-id]')
  const question = container.value.querySelector<HTMLElement>(`[data-question-id="${CSS.escape(id)}"]`)
    ?? cards[Math.min(decisionIndex, cards.length - 1)]
    ?? container.value.querySelector<HTMLElement>('.sheet-status, .recognition-summary')
  const body = question?.closest<HTMLElement>(worksheet.value ? '.portal-view' : '.detail-body')
  if (!question || !body) return
  question.focus({ preventScroll: true })
  const card = question.getBoundingClientRect(), viewport = body.getBoundingClientRect()
  if (card.bottom <= viewport.top || card.top >= viewport.bottom) {
    question.scrollIntoView({ block: 'nearest' })
  }
}
let listScrollTop = 0
let listOpener: HTMLElement | undefined
function showDetail(record: string | WorksheetUpload, opener?: HTMLElement) {
  const job = typeof record === 'string' && jobs.value.find(row => row.id === record)
  if (job && active(job)) return
  const detail = container.value
  listOpener = opener
  listScrollTop = detail?.closest('.portal-view')?.scrollTop ?? 0
  function reveal() {
    void nextTick(() => {
      if (!detail?.isConnected) return
      detail.show()
      if (worksheet.value) detail.scrollIntoView({ block: 'start' })
      else detail.querySelector('.detail-body')?.scrollTo(0, 0)
    })
  }
  if (typeof record === 'string') void openJob(record, false, reveal)
  else openWorksheet(record, reveal)
}
function dismiss() { container.value?.close() }
function onDialogClose() {
  // A new read clears the previous selection before showing the dialog.
  // A delayed close from the previous dialog must not abort that read.
  if (container.value?.open || (detailLoading.value && !selected.value)) return
  container.value?.closest('.portal-view')?.scrollTo(0, listScrollTop)
  // Non-modal worksheet details hide the list, so the browser can lose its return target.
  if (listOpener?.isConnected && (document.activeElement === document.body || container.value?.contains(document.activeElement))) {
    listOpener.focus({ preventScroll: true })
  }
  listOpener = undefined
  close()
  void loadJobs()
}
function reupload(status: string) {
  dismiss()
  emit('reupload', status)
}
const subjects: Record<number, string> = { 1: '语文', 2: '数学', 3: '英语', 4: '物理', 5: '化学', 6: '生物', 7: '历史', 8: '地理', 9: '政治' }
const grades: Record<number, string> = {
  1: '一年级', 2: '二年级', 3: '三年级', 4: '四年级', 5: '五年级', 6: '六年级',
  7: '初一', 8: '初二', 9: '初三', 10: '高一', 11: '高二', 12: '高三',
}
function questionLabel({ question }: EmendaQuestionView) {
  const number = question.questionNumber ? `第 ${question.questionNumber} 题` : '题号未知'
  return `${subjects[question.subject] || '未知学科'} ${grades[question.grade ?? 0] || '年级未识别'} ${number}`
}
function reviewLabel(status: number) { return ({ 1: '待确认', 2: '已确认', 3: '已退回（历史记录）' } as Record<number, string>)[status] || '状态待核对' }
defineExpose({ refreshUploads, openUpload: showDetail })
</script>

<style scoped>
.decision { display:flex; align-items:center; justify-content:space-between; gap:12px; color:var(--color-brand); }
.decision .primary { min-height:44px; }
.extraction-dialog {
  position: static;
  width: 100%;
  height: 100%;
  max-width: none;
  max-height: none;
  min-width: 0;
  min-height: 0;
  margin: 0;
  padding: 0;
  overflow: hidden;
  overflow-wrap: anywhere;
  color: var(--ink);
  background: transparent;
  border: 0;
}
.extraction-dialog[open] { display: flex; flex-direction: column; }
.detail-head, .question-head {
  display: flex;
  justify-content: space-between;
  align-items: center;
  gap: 12px;
}
.detail-head { justify-content: start; flex: none; gap: 8px; min-height: 54px; }
.detail-head h2 { font: 600 clamp(1.125rem, 1.6vw, 1.375rem)/1.35 var(--font-display); }
.detail-meta { margin-inline-start: auto; }
.detail-meta .original-link { padding: 0 2px; border: 0; background: transparent; color: var(--color-brand); font-size: inherit; text-decoration: underline; text-underline-offset: 3px; }
.detail-head .back-button { display: grid; place-items: center; width: 44px; padding: 0; border: 0; background: transparent; }
.detail-body { flex: 1; overflow: auto; overscroll-behavior: contain; padding: 3px 3px 20px; scrollbar-width: thin; }
h3 { font: 600 1rem/1.45 var(--font-sans); }
h4 { font-size: 15px; }
.muted, small, figcaption { font-size: 13px; color: var(--ink-muted); }
.muted { margin-block: 6px; }
button { font: inherit; color: inherit; max-width: 100%; }
button {
  min-height: 44px;
  border: 1px solid var(--line);
  border-radius: var(--radius-sm);
  padding: 8px 12px;
  background: var(--paper-high);
  cursor: pointer;
}
button { font-size: 14px; }
button:disabled { opacity: .54; cursor: not-allowed; }
@media (hover: hover) {
  button:not(.close-btn):not(:disabled):hover { border-color: var(--color-brand); }
}
:focus-visible { outline: 2px solid var(--color-brand); outline-offset: 2px; }
.record-layout { margin-top: 10px; }
.with-originals { display: grid; gap: 12px; }
.record-results { min-width: 0; }
.record-results:empty { display: none; }
.worksheet .recognition-summary { min-height: 58px; }
.with-originals .record-results > :first-child { margin-top: 0; }
@media (min-width: 960px) {
  .with-originals { grid-template-columns: minmax(0, 1fr) clamp(218px, 18vw, 300px); align-items: start; }
  .with-originals > .original-gallery { grid-column: 2; position: sticky; top: 0; }
  .with-originals:has(> .record-results:empty) { grid-template-columns: minmax(0, 720px); justify-content: center; }
  .with-originals:has(> .record-results:empty) > .original-gallery { grid-column: 1; }
}
/* Disclosures carry the same down/up arrow as 查看题干, not the browser's triangle. */
summary { display: flex; align-items: center; gap: 6px; padding-block: 10px; cursor: pointer; list-style: none; }
summary::-webkit-details-marker { display: none; }
summary::after { content: ''; flex: none; width: 7px; height: 7px; border: solid currentColor; border-width: 0 1.5px 1.5px 0; transform: translateY(-2px) rotate(45deg); }
details[open] > summary::after { transform: translateY(2px) rotate(225deg); }
summary:focus-visible { outline: 2px solid var(--color-brand); outline-offset: 2px; border-radius: var(--radius-sm); }
.feedback { padding: 12px; margin-block: 10px; border-left: 3px solid var(--color-brand); background: var(--paper-high); }
.error { color: var(--seal); }
.feedback.error { border-color: var(--seal); }
.failed-task { padding: 18px; border: 1px solid var(--line); border-radius: var(--radius-md); background: var(--paper-high); }
.failed-task h3 { color: var(--seal); }
.failed-task p { margin: 6px 0 0; color: var(--ink-soft); font-size: 14px; line-height: 1.65; }
.recovery-actions { display: flex; flex-wrap: wrap; gap: 8px; margin-top: 16px; }
.failure-code { margin-top: 14px; border-top: 1px solid var(--line); color: var(--ink-muted); font-size: 13px; }
.failure-code summary { width: fit-content; }
.failure-code code { overflow-wrap: anywhere; }
/* Each subject keeps one hue, so a change between neighbouring cards is visible before its name is read. */
.question { --subject: #646d66; container-type: inline-size; margin-top: 10px; padding: 10px 16px 10px 20px; background: white; border: 1px solid var(--line); border-radius: var(--radius-md); box-shadow: inset 4px 0 0 var(--subject); }
.question[data-subject="1"] { --subject: #b14a33; }
.question[data-subject="2"] { --subject: #2f5f9e; }
.question[data-subject="3"] { --subject: #93600f; }
.question[data-subject="4"] { --subject: #17727c; }
.question[data-subject="5"] { --subject: #6c4b9e; }
.question[data-subject="6"] { --subject: #4a7a28; }
.question[data-subject="7"] { --subject: #86553a; }
.question[data-subject="8"] { --subject: #25729a; }
.question[data-subject="9"] { --subject: #a13d69; }
.subject-chip { padding: 1px 9px; border-radius: 6px; background: var(--subject); color: white; font-weight: 600; letter-spacing: .06em; }
.question-title .grade { color: var(--ink); font-weight: 600; }
.question-title .question-number { color: var(--ink-muted); font-size: .8125rem; font-weight: 400; }
.question-head { margin-bottom: 6px; }
.readback-warning { display: flex; align-items: center; justify-content: space-between; flex-wrap: wrap; gap: 4px 12px; margin-top: 8px; padding: 6px 12px; background: var(--paper); border-radius: var(--radius-sm); font-size: 14px; }
.readback-warning button { color: var(--color-brand); }
.question:has(.confirmed-toggle[aria-expanded=false]) .question-head { margin-bottom: 0; }
.confirmed-toggle { display: inline-flex; align-items: center; gap: 8px; padding: 4px 6px; border: 0; background: transparent; color: var(--color-brand); }
.confirmed-toggle > span:first-child { padding: 2px 8px; border-radius: 4px; background: var(--paper); color: var(--ink-muted); font-size: 13px; }
.disclosure-arrow { width: 7px; height: 7px; border: solid currentColor; border-width: 0 1.5px 1.5px 0; transform: translateY(-2px) rotate(45deg); }
[aria-expanded=true] > .disclosure-arrow { transform: translateY(2px) rotate(225deg); }
.question-tools { display: flex; flex: none; align-items: center; gap: 6px; margin-inline-start: auto; }
.statement-toggle { display: inline-flex; align-items: center; gap: 6px; padding: 4px 6px; border: 0; background: transparent; color: var(--color-brand); font-size: .875rem; }
.remove-mistake { display: inline-flex; align-items: center; justify-content: center; gap: 7px; color: #844133; border-color: #dbc8c0; background: var(--paper-high); }
.remove-icon { display: inline-grid; place-items: center; width: 15px; height: 15px; border: 1.5px solid currentColor; border-radius: 50%; }
.remove-icon::before { content: ''; width: 7px; height: 1.5px; background: currentColor; }
.question-title { min-width: 0; display: flex; align-items: baseline; flex-wrap: wrap; gap: 4px 10px; }
.question-head h3 { display: flex; align-items: baseline; flex-wrap: wrap; gap: 2px 10px; font: 600 1rem/1.6 var(--font-sans); font-variant-numeric: tabular-nums; }
.question-number, .question-statement, .root-cause { white-space: pre-wrap; overflow-wrap: anywhere; }
.recognition-summary { position: relative; display: grid; grid-template-columns: 1fr auto; align-items: center; overflow: hidden; padding: 7px 14px; margin-bottom: 5px; gap: 10px; border-radius: 14px; color: #fffdf5; background-color: #294d40; background-image: repeating-linear-gradient(0deg, transparent 0 19px, #ffffff0c 19px 20px), repeating-linear-gradient(90deg, transparent 0 19px, #ffffff0c 19px 20px); }
.recognition-summary h3 { margin-top: 2px; font: 400 1.0625rem/1.5 var(--font-sans); }
.recognition-summary h3 b { font-size: 1.25rem; font-weight: 600; }
.task-hint { grid-area: 1 / 2; color: #254c3c; background: #f3f5eb; }
.summary-counts { display: flex; flex-wrap: wrap; gap: 4px 16px; margin: 4px 0 0; font-size: .8125rem; color: #e5eee4; }
.question-analysis { min-width: 0; }
.analysis-details :deep(.answers > div) { padding: 6px 10px; }
.task-editor, .question-editor { margin: 8px 0 12px; }
.adjust-trigger { font-weight: 600; color: var(--color-brand); }
.decision-check { margin-top: 12px; padding: 12px 14px; border-radius: 8px; background: var(--paper); border: 1px solid var(--line); }
.decision-check strong { font-size: 15px; }
.decision-check p { margin: 4px 0 8px; color: var(--ink-soft); font-size: 14px; }
.check-actions { display:flex; justify-content: space-between; gap: 12px; }
.decision-check:not(.removing) .check-actions { flex-direction: row-reverse; }
.commit { background: var(--color-brand); border-color: transparent; color: white; font-weight: 600; }
.removing .commit { background: #864134; }
.decision strong { font: 400 .875rem/1.5 var(--font-sans); }
.decision { border-top: 1px solid var(--line); padding-top: 6px; }
.decision .primary { margin-inline-start: auto; min-width: 112px; }
.question-body { display: grid; align-items: start; gap: 8px 18px; }
.question-evidence { display: grid; gap: 6px; min-width: 0; }
.question-body > .decision, .question-body > .decision-check { grid-column: 1 / -1; }
@container (min-width: 540px) {
  .question-body:has(.crop-parts) { grid-template-columns: minmax(0, .85fr) minmax(0, 1.15fr); }
}
.question-statement { max-width: 78ch; margin: 0 0 12px; padding: 8px 12px; border-inline-start: 2px solid var(--line); font: 400 1rem/1.75 var(--font-sans); }
.analysis-details { margin-top: 4px; }
.analysis-details summary { width: fit-content; min-height: 44px; color: var(--color-brand); font-size: 14px; }
.analysis-details > .analysis { padding-block: 6px 14px; }
img { display: block; max-width: 100%; height: auto; margin: auto; }

.root-cause { margin: 6px 0 0; font-size: 14px; }
.primary { justify-self: start; background: var(--color-brand); border-color: var(--color-brand); color: white; font-weight: 600; }
/* Discovery failed or the service is off: a quiet notice with its retry at the end of the line. */
.emenda-discovery { display: flex; flex-wrap: wrap; align-items: center; justify-content: space-between; gap: 8px 16px; margin-block: 16px; padding: 12px 12px 12px 16px; border: 1px solid var(--color-border); border-radius: var(--radius-md); background: var(--color-surface); font-size: 13.5px; line-height: 1.5; color: var(--color-text-secondary); }
.emenda-discovery button { flex: none; height: 32px; padding: 0 14px; border: 1px solid var(--color-border); border-radius: var(--radius-full); background: var(--color-surface-elevated); font: inherit; font-size: 13px; font-weight: 600; color: var(--color-brand); cursor: pointer; transition: border-color .2s var(--ease-out-quart), background .2s var(--ease-out-quart); }
.emenda-discovery button:hover { border-color: var(--color-accent-green-border); background: var(--color-accent-green-bg); }
.emenda-discovery button:focus-visible { outline: 2px solid var(--color-brand); outline-offset: 2px; }
@media (min-width: 651px) {
  .recognition-summary > div { display: flex; align-items: baseline; flex-wrap: wrap; gap: 4px 18px; }
}
@media (max-width: 650px) {
  .detail-head { min-height: 48px; gap: 3px; flex-wrap: wrap; }
  .detail-head small { font-size: .75rem; }
  .question-head { gap: 6px; }
  .question { padding: 7px 10px 10px 14px; }
  .recognition-summary { grid-template-columns: minmax(0, 1fr) auto; gap: 6px; padding: 7px 12px; }
  .task-hint { grid-area: 1 / 2; justify-self: end; color: var(--color-brand); }
}
.sheet-detail {
  position: static;
  width: 100%;
  max-width: none;
  min-width: 0;
  margin: 0;
  padding: 14px;
  color: var(--ink);
  overflow-wrap: anywhere;
  scroll-margin-top: 16px;
}
.sheet-head { display: flex; align-items: center; justify-content: space-between; flex-wrap: wrap; gap: 14px; margin-bottom: 12px; font-size: 14px; color: var(--ink-muted); }
.sheet-head button { padding: 8px 0; border: 0; background: transparent; color: var(--color-brand); font-weight: 600; }
.sheet-status { display: flex; align-items: center; flex-wrap: wrap; gap: 4px 14px; }
.sheet-status h3 { font: inherit; font-weight: 600; padding: 5px 10px; border-radius: 8px; color: var(--color-accent-green); background: var(--color-accent-green-bg); }
.sheet-status .pending { color: var(--seal); background: color-mix(in srgb, var(--seal) 9%, transparent); }
.sheet-detail .detail-body { padding: 0; overflow: visible; }
.sheet-detail .record-layout { margin: 0; display: grid; grid-template-columns: minmax(0, 1fr); gap: 14px; }
.sheet-detail .question { padding: 8px 12px 12px; background: var(--paper-high); box-shadow: none; border-radius: var(--radius-lg); }
.sheet-detail .question:first-child { margin-top: 0; }
.sheet-detail .question-head { gap: 6px; }
.sheet-detail .question-head h3 { font-size: 14px; gap: 6px; }
.sheet-detail .subject-chip { padding: 0; background: transparent; color: var(--ink); letter-spacing: normal; }
.sheet-detail .grade { color: var(--ink-muted); font-weight: 400; }
.sheet-detail .question-number { color: var(--ink); font-size: inherit; font-weight: 600; }
.sheet-detail .adjust-trigger { padding: 4px; background: transparent; border: 0; }
@media (max-width: 650px) {
  .sheet-detail .question-evidence :deep(.detail-image-wrapper:only-child) { flex-basis: 100%; height: auto; min-height: 76px; }
}
@container (max-width: 260px) {
  .sheet-detail .question-head { flex-wrap: wrap; }
}
.sheet-pages { min-width: 0; scroll-margin-top: 12px; }
@media (min-width: 960px) {
  .jump-pages { display: none; }
  .sheet-detail .record-layout:has(.record-results:not(:empty)) { grid-template-columns: minmax(0, 1fr) minmax(0, 1fr); align-items: start; }
  .sheet-pages { grid-column: 1; grid-row: 1; position: sticky; top: 12px; }
}
</style>
