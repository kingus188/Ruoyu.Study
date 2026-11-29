<template>
  <div v-if="discoveryError" class="emenda-discovery" role="status">
    {{ discoveryError }} <button type="button" @click="discover">重新检查识题功能</button>
  </div>
  <div v-else-if="!reviewer && options && !options.enabled" class="emenda-discovery" role="status">
    错题分析服务暂不可用。<button type="button" @click="discover">重新检查</button>
  </div>
  <slot v-if="visible && options?.canUpload && !reviewer" name="upload" :files="files" :busy="uploading" :percent="uploadPercent" :admission="admission" :error="uploadError" :change="chooseFiles" :submit="upload" />
  <slot name="records" :options="options" :page="page" :previous-page="() => loadJobs(page - 1)" :jobs="jobs" :open-job="showDetail" :listing="listing" :list-error="listError" :refresh="loadJobs" :has-more="hasMore && page < 100" :load-more="() => loadJobs(page + 1)" />
  <dialog v-if="visible" ref="container" class="extraction-dialog" aria-label="上传记录详情" @close="onDialogClose">
    <header class="detail-head">
      <div><h2 class="dialog-title">上传记录详情</h2><small v-if="selected">{{ formatTime(selected.createdAt) }} · {{ selected.sources.length }} 张原图</small></div>
      <CloseButton variant="quiet" aria-label="关闭详情" autofocus @click="dismiss" />
    </header>
    <div class="detail-body">
      <p v-if="error" class="feedback error" role="alert">{{ error }}</p>
      <p v-if="notice" class="feedback" role="status">{{ notice }}</p>
      <p v-if="detailLoading && !selected" role="status">正在读取上传记录…</p>
      <article v-if="selected" tabindex="-1" class="job-detail" aria-label="识题任务详情" :aria-busy="detailLoading">
        <section v-if="selected.status === 'Succeeded' && version > 0" class="recognition-summary" aria-label="识别结果概览" tabindex="-1">
          <div v-if="selected.summary">
            <h3>识别 <b>{{ selected.summary.total }}</b> 题 · 收录 <b>{{ selected.summary.collected ?? reviewQuestions.length }}</b> 题</h3>
            <p v-if="reviewQuestions.length" class="summary-counts">
              <span>判错 {{ outcomes.incorrect }}</span><span v-if="outcomes.unknown">待核实 {{ outcomes.unknown }}</span><span v-if="outcomes.correct">主动收录 {{ outcomes.correct }}</span>
              <span v-if="reviewer && pendingCount !== null">任教学科待确认 {{ pendingCount }}</span>
            </p>
          </div>
          <h3 v-else>题目统计暂时无法读取</h3>
          <button v-if="selected.sources.length" class="task-hint" type="button" data-trigger="task" :disabled="writing"
            :aria-expanded="panel === 'task'" @click="togglePanel('task')">重新分析</button>
        </section>
        <EmendaHintEditor v-if="panel === 'task'" v-model="drafts.task" class="task-editor"
          label="希望 AI 结合哪些信息重新分析这次上传？"
          placeholder="例如：第二页是续答，请一起核对。&#10;或者：第15题也是错题，请补进来。"
          action="开始分析" :busy="writing" :submit="options?.canReanalyze ? reanalyze : undefined" @close="cancelPanel" />
        <div class="record-layout" :class="{ 'with-originals': showOriginals, 'without-mistakes': selected.summary && !reviewQuestions.length }">
          <div class="record-results">
            <p v-if="active(selected)" class="muted" role="status">{{ selected.status === 'Running' ? '正在识别' : '等待识别' }}</p>
            <p v-if="selected.status === 'Failed'" class="feedback error">识别失败。{{ selected.errorCode ? `错误代码：${selected.errorCode}` : '' }} <button v-if="!reviewer && options?.canUpload" type="button" :disabled="writing" @click="retry">重新识别</button> <button v-if="!reviewer && options?.canUpload" type="button" @click="reupload('failed')">重新选图</button></p>
            <p v-if="detailLoading" role="status">正在读取识题结果…</p>
            <section v-for="view in reviewQuestions" :key="view.question.id" class="question" :data-question-id="view.question.id" tabindex="-1" :aria-label="`题号 ${view.question.questionNumber || '未知'}`">
              <div class="question-head">
                <div class="question-title">
                  <span class="subject">{{ subjects[view.question.subject] || '未知学科' }} · {{ grades[view.question.grade ?? 0] || '年级未识别' }}</span>
                  <small v-if="view.question.outcome === 'unknown'">待核实 · AI 未能判定</small>
                  <small v-else-if="isRequestedCorrect(view)">主动收录 · 作答正确</small>
                  <h3>题号 <span class="question-number">{{ view.question.questionNumber || '未知' }}</span></h3>
                </div>
                <div class="question-tools">
                  <small v-if="outsideReviewSubjects(view)">仅查看</small>
                  <button v-else-if="items[view.question.id]?.reviewStatus === 2" type="button" class="confirmed-toggle"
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
              <p v-if="items[view.question.id]?.reviewStatus === 2 && !showQuestionBody(view) && view.question.statement" class="collapsed-statement">{{ view.question.statement }}</p>
              <div v-if="items[view.question.id]?.reviewStatus === 2 && itemErrors[view.question.id]" class="readback-warning">
                <span role="status">已收录到错题本，题目详情暂未刷新。</span>
                <button type="button" @click="loadItem(view)">重新读取</button>
              </div>
              <p v-if="questionFeedback[view.question.id]" class="readback-warning" role="status">{{ questionFeedback[view.question.id] }}</p>
              <EmendaHintEditor v-if="panel === 'adjust-' + view.question.id && items[view.question.id]?.reviewStatus === 1"
                v-model="drafts[view.question.id]" class="question-editor" :label="'希望 AI 怎样调整' + questionName(view) + '？'"
                placeholder="例如：请补上第二页最后一行验算。&#10;或者：我写的是 6，请重新核对。"
                action="调整题目" :busy="writing" :submit="options?.canAdjustQuestion ? text => adjustQuestion(view, text) : undefined" @close="cancelPanel" />
              <p v-if="removalError?.id === view.question.id" class="feedback error" role="alert">{{ removalError.text }}</p>
              <div v-if="showQuestionBody(view)" :id="'question-body-' + view.question.id">
                <div class="question-evidence">
                  <p class="question-statement">{{ view.question.statement || '暂无题干' }}</p>
                  <EmendaQuestionCrops v-if="view.images.length" :key="selected.id + ':' + version + ':' + view.question.id"
                    :view="view" :images="images" :crop-key="cropKey" :load-crop="loadCrop" />
                  <div v-if="!view.images.length && showOriginals" class="source-pages">
                    <button v-for="page in questionPages(view)" :key="page" type="button" @click="originals?.showPage(page)">查看第 {{ page }} 张原图</button>
                  </div>
                </div>
                <p v-if="!view.itemId" class="muted">此题尚未关联错题记录。</p>
                <p v-if="items[view.question.id]?.reviewStatus === 1 && items[view.question.id]?.supplementReason" class="feedback">此题待补图：{{ items[view.question.id]!.supplementReason }}</p>
                <MistakeAnswerAnalysis class="judgment" :outcome="view.question.outcome" :answer-label="reviewer ? '学生作答' : '我的作答'"
                  :student-answer="view.question.studentAnswer" :reference-answer="view.question.referenceAnswer"
                  :evidence="view.question.evidence" :explanation="items[view.question.id]?.reviewStatus === 2 ? view.question.explanation : undefined" />
                <p v-if="items[view.question.id]?.reviewStatus !== 2 && itemErrors[view.question.id]" class="error">{{ itemErrors[view.question.id] }} <button type="button" @click="loadItem(view)">重新读取审核结果</button></p>
                <details v-if="items[view.question.id]?.reviewStatus !== 2 && (view.question.explanation || hasCausePanel(view))" class="analysis-details">
                  <summary>{{ isJudgedMistake(view) && !outsideReviewSubjects(view) ? '解题过程与错因' : '查看解题过程' }}</summary>
                  <MistakeAnswerAnalysis v-if="view.question.explanation" :explanation="view.question.explanation" />
                  <template v-if="!outsideReviewSubjects(view) && items[view.question.id]">
                    <p v-if="isJudgedMistake(view) && items[view.question.id]!.rootCause && (items[view.question.id]!.reviewStatus !== 1 || !options?.canReview)" class="root-cause">错因记录：{{ items[view.question.id]!.rootCause }}</p>
                    <div v-if="version > 0 && items[view.question.id]!.reviewStatus === 1" class="action-form">
                      <label v-if="options?.canReview && isJudgedMistake(view)">核对错因（可选）<textarea v-model="roots[view.question.id]" maxlength="8000" :disabled="writing" /></label>
                      <p v-if="!options?.canReview" class="muted">当前门户尚未开放确认操作。</p>
                    </div>
                  </template>
                </details>
                <p v-if="items[view.question.id]?.reviewStatus === 2 && items[view.question.id]?.rootCause" class="root-cause">核对后的错因：{{ items[view.question.id]?.rootCause }}</p>
                <div v-if="!outsideReviewSubjects(view) && items[view.question.id]?.reviewStatus === 1 && (panel === 'remove-' + view.question.id || panel === 'confirm-' + view.question.id)"
                  class="decision-check" :class="{ removing: panel === 'remove-' + view.question.id }" role="group" :aria-label="questionName(view) + '操作确认'"
                  @keydown.esc.stop.prevent="cancelPanel">
                  <template v-if="panel === 'remove-' + view.question.id">
                    <strong>{{ isRequestedCorrect(view) ? '取消收录' : '移除' }}{{ questionName(view) }}？</strong>
                    <p>{{ isRequestedCorrect(view) ? '这道题会从错题清单移除，原题和作答会保留。' : '这道题及其裁图将从本次上传中移除，上传原图会保留。' }}</p>
                  </template>
                  <template v-else>
                    <strong>将{{ questionName(view) }}收录到错题本？</strong>
                    <p>确认后将进入已确认错题，无法再从本次上传中移除。</p>
                  </template>
                  <div class="check-actions">
                    <button type="button" data-panel-focus @click="cancelPanel">{{ withdrawing(view) ? '保留收录' : '取消' }}</button>
                    <button class="commit" type="button" :disabled="writing || detailLoading" @click="commitDecision(view)">
                      {{ withdrawing(view) ? '确定取消收录' : panel === 'remove-' + view.question.id ? '确定移除' : '确定收录' }}
                    </button>
                  </div>
                </div>
                <div v-else-if="!outsideReviewSubjects(view) && items[view.question.id] && items[view.question.id]!.reviewStatus !== 2" class="decision">
                  <button v-if="canRemoveMistake(view)" class="remove-mistake" type="button" :disabled="writing || detailLoading"
                    :data-trigger="'remove-' + view.question.id" @click="togglePanel('remove-' + view.question.id)">
                    <span aria-hidden="true" class="remove-icon"></span>{{ removalLabel(view) }}
                  </button>
                  <strong v-else-if="items[view.question.id]!.reviewStatus !== 1">{{ reviewLabel(items[view.question.id]!.reviewStatus) }}</strong>
                  <button v-if="version > 0 && items[view.question.id]!.reviewStatus === 1" class="primary" type="button"
                    :data-trigger="'confirm-' + view.question.id" :disabled="writing || detailLoading || !options?.canReview" @click="togglePanel('confirm-' + view.question.id)">
                    {{ isJudgedMistake(view) ? '确认错题' : '确认收录' }}
                  </button>
                </div>
              </div>
            </section>
          </div>
          <EmendaOriginalGallery v-if="showOriginals" ref="originals" :key="selected.id + ':' + version"
            :sources="selected.sources" :images="images" :load-source="loadSource" />
        </div>
      </article>
    </div>
  </dialog>
</template>

<script setup lang="ts">
import { computed, nextTick, ref, watch } from 'vue'
import MistakeAnswerAnalysis from './MistakeAnswerAnalysis.vue'
import CloseButton from '../common/CloseButton.vue'
import EmendaOriginalGallery from './EmendaOriginalGallery.vue'
import EmendaQuestionCrops from './EmendaQuestionCrops.vue'
import EmendaHintEditor from './EmendaHintEditor.vue'
import { isJudgedMistake, isRecognizedMistake, isRequestedCorrect, useEmendaWorkspace } from '../../composables/useEmendaWorkspace'
import type { EmendaFetcher, EmendaQuestionView } from '../../types/emenda'
const emit = defineEmits<{ reupload: [status: string]; saved: [] }>()
const props = defineProps<{ studentId: string; fetcher: EmendaFetcher; sessionKey: string; reviewer?: boolean }>()
const { options, visible, discoveryError, error, listError, notice, jobs, page, hasMore, listing, selected, questions, version, detailLoading, files, admission, uploadError, uploadPercent, uploading, writing, items, itemErrors, images, roots, active, discover, loadJobs, openJob, close, chooseFiles, upload, retry, cropKey, loadCrop, loadSource, loadItem, outsideReviewSubjects, review, reanalyze, adjustQuestion, questionFeedback, canRemoveMistake, removeMistake, removingId, removalError } = useEmendaWorkspace(props, id => {
  emit('saved')
  void focusSavedQuestion(id)
})
const showOriginals = computed(() => !!selected.value?.sources.length && (!props.reviewer || options.value?.canReadOriginals))
const sourcePages = computed(() => new Map(selected.value?.sources.map((source, index) => [source.id, index + 1])))
function firstPage(view: EmendaQuestionView) {
  return sourcePages.value.get(view.question.regions[0]?.sourceId ?? '') ?? Infinity
}
const reviewQuestions = computed(() => questions.value.filter(isRecognizedMistake).sort((a, b) => firstPage(a) - firstPage(b)))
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
const pendingCount = computed(() => {
  const scoped = reviewQuestions.value.filter(view => view.itemId && !outsideReviewSubjects(view))
  if (scoped.some(view => !items.value[view.question.id] || itemErrors.value[view.question.id])) return null
  return scoped.filter(view => items.value[view.question.id]?.reviewStatus === 1).length
})
const originals = ref<InstanceType<typeof EmendaOriginalGallery>>()
function hasCausePanel(view: EmendaQuestionView) {
  const item = items.value[view.question.id]
  return !outsideReviewSubjects(view) && isJudgedMistake(view) && !!item && (item.reviewStatus === 1 || !!item.rootCause)
}
function questionPages(view: EmendaQuestionView) {
  return [...new Set(view.question.regions.map(region => sourcePages.value.get(region.sourceId)))].filter(page => page !== undefined)
}
const expandedConfirmed = ref(new Set<string>())
const panel = ref('')
const drafts = ref<Record<string, string>>({ task: '' })
function questionName(view: EmendaQuestionView) { return view.question.questionNumber ? '第 ' + view.question.questionNumber + ' 题' : '这道题' }
function withdrawing(view: EmendaQuestionView) { return panel.value === 'remove-' + view.question.id && isRequestedCorrect(view) }
function removalLabel(view: EmendaQuestionView) {
  const busy = removingId.value === view.question.id
  if (isRequestedCorrect(view)) return busy ? '正在取消…' : '取消收录'
  return busy ? '正在移除…' : '不是错题'
}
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
async function commitDecision(view: EmendaQuestionView) {
  const key = panel.value
  if (writing.value || items.value[view.question.id]?.reviewStatus !== 1) return
  panel.value = ''
  if (key === 'remove-' + view.question.id) await removeMistake(view.question.id)
  if (key === 'confirm-' + view.question.id && !itemErrors.value[view.question.id]) await review(view)
}
function toggleConfirmed(id: string) {
  if (expandedConfirmed.value.has(id)) expandedConfirmed.value.delete(id)
  else expandedConfirmed.value.add(id)
}
function showQuestionBody(view: EmendaQuestionView) {
  if (outsideReviewSubjects(view)) return true
  const id = view.question.id
  if (items.value[id]?.reviewStatus === 2) return expandedConfirmed.value.has(id)
  return !view.itemId || !!items.value[id] || !!itemErrors.value[id]
}
watch([() => selected.value?.id, version], () => {
  panel.value = ''; drafts.value = { task: '' }
  expandedConfirmed.value.clear()
})
const container = ref<HTMLDialogElement>()
async function focusSavedQuestion(id: string) {
  await nextTick()
  if (!container.value?.open) return
  const question = container.value.querySelector<HTMLElement>(`[data-question-id="${CSS.escape(id)}"]`)
    ?? container.value.querySelector<HTMLElement>('.recognition-summary')
  question?.focus({ preventScroll: true })
  question?.scrollIntoView({ block: 'start' })
}
function showDetail(id: string) {
  container.value?.showModal()
  void openJob(id)
}
function dismiss() { container.value?.close() }
function onDialogClose() {
  // A queued native close event may arrive after the next record has opened.
  if (!container.value?.open) {
    close()
    void loadJobs()
  }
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
function reviewLabel(status: number) { return ({ 1: '待确认', 2: '已确认', 3: '已退回（历史记录）' } as Record<number, string>)[status] || '状态待核对' }
function formatTime(value: string) { const date = new Date(value); return Number.isNaN(date.getTime()) ? '时间未知' : date.toLocaleString('zh-CN', { hour12: false }) }
</script>

<style scoped>
.decision { margin-inline-start: auto; display:flex; align-items:center; justify-content:space-between; gap:12px; padding:8px 0; color:var(--color-brand); }
.decision .primary { min-height:44px; }
.extraction-dialog {
  min-width: 0;
  overflow-wrap: anywhere;
  color: var(--ink);
  background: var(--paper-high);
  border: 1px solid var(--line);
  border-radius: var(--radius-lg);
}
.extraction-dialog { margin: auto; width: min(900px, calc(100% - 48px)); max-height: 90dvh; padding: 0; box-shadow: var(--shadow-elevated); overflow: hidden; }
.extraction-dialog[open] { display: flex; flex-direction: column; }
.extraction-dialog::backdrop { background: rgb(24 34 28 / 54%); }
:global(html:has(.extraction-dialog[open])) { overflow: hidden; }
.detail-head, .question-head {
  display: flex;
  justify-content: space-between;
  align-items: center;
  gap: 12px;
}
.detail-head { padding: 8px clamp(16px, 4vw, 32px); border-bottom: 1px solid var(--line); flex: none; }
.detail-body { overflow: auto; overscroll-behavior: contain; padding: 20px clamp(14px, 4vw, 32px); background: var(--paper); }
h3 { font: 600 1rem/1.45 var(--font-sans); }
h4 { font-size: 15px; }
.muted, small, figcaption, .subject { font-size: 13px; color: var(--ink-muted); }
.muted { margin-block: 6px; }
button, textarea { font: inherit; color: inherit; max-width: 100%; }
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
.with-originals { display: grid; gap: 16px; margin-top: 14px; }
.record-results { min-width: 0; }
.record-results:empty { display: none; }
.with-originals .record-results > :first-child { margin-top: 0; }
@media (min-width: 960px) {
  .extraction-dialog:has(.with-originals) { width: min(1180px, calc(100% - 48px)); }
  .with-originals { grid-template-columns: minmax(280px, .76fr) minmax(0, 1.24fr); align-items: start; }
  .with-originals > .record-results { grid-area: 1 / 2; }
  .with-originals > .original-gallery { grid-area: 1 / 1; position: sticky; top: 0; }
  .extraction-dialog:has(.with-originals.without-mistakes) { width: min(660px, calc(100% - 48px)); }
  .with-originals.without-mistakes { grid-template-columns: 1fr; }
}
summary { cursor: pointer; padding-block: 10px; }
.feedback { padding: 12px; margin-block: 10px; border-left: 3px solid var(--color-brand); background: var(--paper-high); }
.error { color: var(--seal); }
.feedback.error { border-color: var(--seal); }
.question { margin-top: 18px; padding: clamp(16px, 3vw, 26px); background: white; border: 1px solid var(--line); border-radius: var(--radius-md); }
.question-head { margin-bottom: 12px; }
.readback-warning { display: flex; align-items: center; justify-content: space-between; flex-wrap: wrap; gap: 4px 12px; margin-top: 8px; padding: 6px 12px; background: var(--paper); border-radius: var(--radius-sm); font-size: 14px; }
.readback-warning button { color: var(--color-brand); }
.question:has(.confirmed-toggle[aria-expanded=false]) .question-head { margin-bottom: 0; }
.confirmed-toggle { display: inline-flex; align-items: center; gap: 8px; padding: 4px 6px; border: 0; background: transparent; color: var(--color-brand); }
.confirmed-toggle > span:first-child { padding: 2px 8px; border-radius: 4px; background: var(--paper); color: var(--ink-muted); font-size: 13px; }
.disclosure-arrow { width: 7px; height: 7px; border: solid currentColor; border-width: 0 1.5px 1.5px 0; transform: translateY(-2px) rotate(45deg); }
.confirmed-toggle[aria-expanded=true] .disclosure-arrow { transform: translateY(2px) rotate(225deg); }
.question-tools { display: flex; flex: none; align-items: center; margin-inline-start: auto; }
.remove-mistake { display: inline-flex; align-items: center; justify-content: center; gap: 7px; color: #844133; border-color: #dbc8c0; background: var(--paper-high); }
.remove-icon { display: inline-grid; place-items: center; width: 15px; height: 15px; border: 1.5px solid currentColor; border-radius: 50%; }
.remove-icon::before { content: ''; width: 7px; height: 1.5px; background: currentColor; }
.question-title { min-width: 0; display: flex; align-items: baseline; flex-wrap: wrap; gap: 4px 10px; }
.question-title .subject { color: var(--color-text-secondary); }
.question-head h3 { padding-inline-start: 10px; border-inline-start: 1px solid var(--line); font: 600 1rem/1.45 var(--font-sans); }
.question-number, .question-statement, .root-cause { white-space: pre-wrap; overflow-wrap: anywhere; }
.recognition-summary { position: relative; display: grid; grid-template-columns: 1fr auto; align-items: center; overflow: hidden; padding: 14px 18px; margin-bottom: 5px; gap: 10px; border-radius: 14px; color: #fffdf5; background-color: #294d40; background-image: repeating-linear-gradient(0deg, transparent 0 19px, #ffffff0c 19px 20px), repeating-linear-gradient(90deg, transparent 0 19px, #ffffff0c 19px 20px); }
.recognition-summary h3 { margin-top: 2px; font: 400 1.0625rem/1.5 var(--font-sans); }
.recognition-summary h3 b { font-size: 1.25rem; font-weight: 600; }
.task-hint { grid-area: 1 / 2; color: #254c3c; background: #f3f5eb; }
.summary-counts { display: flex; flex-wrap: wrap; gap: 4px 16px; margin: 4px 0 0; font-size: .8125rem; color: #e5eee4; }
.collapsed-statement { margin: 7px 0 0; overflow: hidden; text-overflow: ellipsis; white-space: nowrap; color: var(--ink-soft); font-size: .9375rem; }
.judgment:not(:empty) { margin-top: 14px; }
.task-editor, .question-editor { margin: 8px 0 12px; }
.adjust-trigger { font-weight: 600; color: var(--color-brand); }
.source-pages { display: flex; flex-wrap: wrap; gap: 4px 12px; }
.source-pages button { color: var(--color-brand); padding-inline: 0; background: none; border: none; text-decoration: underline; text-underline-offset: 3px; }
.decision-check { margin-top: 12px; padding: 12px 14px; border-radius: 8px; background: var(--paper); border: 1px solid var(--line); }
.decision-check strong { font-size: 15px; }
.decision-check p { margin: 4px 0 8px; color: var(--ink-soft); font-size: 14px; }
.check-actions { display:flex; justify-content: space-between; gap: 12px; }
.decision-check:not(.removing) .check-actions { flex-direction: row-reverse; }
.commit { background: var(--color-brand); border-color: transparent; color: white; font-weight: 600; }
.removing .commit { background: #864134; }
.decision strong { font: 400 .875rem/1.5 var(--font-sans); }
.decision { border-top: 1px solid var(--line); margin-top: 12px; padding: 12px 0 0; }
.decision .primary { margin-inline-start: auto; min-width: 112px; }
.question-evidence { display: grid; gap: 10px; }
.question-statement { font: 400 1.0625rem/1.65 var(--font-display); white-space: pre-wrap; }
.analysis-details { margin-top: 8px; border-block-start: 1px solid var(--line); }
.analysis-details summary { min-height: 44px; color: var(--color-brand); font-size: 14px; }
.analysis-details > .analysis { padding-block: 6px 14px; }
img { display: block; max-width: 100%; height: auto; margin: auto; }

.root-cause { margin: 6px 0 12px; font-size: 14px; }
.action-form { display: grid; gap: 12px; padding: 16px; background: var(--paper-high); border-radius: var(--radius-sm); }
.action-form label { display: grid; gap: 6px; font-size: 14px; }
.action-form textarea { width: 100%; min-height: 72px; resize: vertical; border: 1px solid var(--line); border-radius: 6px; padding: 10px; }
.primary { justify-self: start; background: var(--color-brand); border-color: var(--color-brand); color: white; font-weight: 600; }
.emenda-discovery { margin-block: 16px; font-size: 14px; }
@media (min-width: 960px) {
  .question { padding: 20px 22px; }
  .recognition-summary { gap: 24px; }
  .task-hint { grid-column: 2; }
}
@media (max-width: 650px) {
  .extraction-dialog { width: 100%; max-width: 100%; height: 100dvh; max-height: 100dvh; border: 0; border-radius: 0; }
  .detail-head { padding: max(6px, env(safe-area-inset-top)) 12px 6px 16px; }
  .detail-body { flex: 1; padding: 14px 12px max(18px, env(safe-area-inset-bottom)); }
  .recognition-summary { grid-template-columns: minmax(0, 1fr) auto; gap: 8px; padding: 12px; }
  .task-hint { grid-area: 1 / 2; justify-self: end; color: var(--color-brand); }
  .action-form { padding: 12px; }
  .action-form > button { width: 100%; }
}
</style>
