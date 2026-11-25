<template>
  <div v-if="discoveryError" class="emenda-discovery" role="status">
    {{ discoveryError }} <button type="button" @click="discover">重新检查识题功能</button>
  </div>
  <div v-else-if="!reviewer && options && !options.enabled" class="emenda-discovery" role="status">
    错题分析服务暂不可用。<button type="button" @click="discover">重新检查</button>
  </div>
  <slot v-if="visible && options?.canUpload && !reviewer" name="upload" :files="files" :busy="uploading" :percent="uploadPercent" :admission="admission" :error="uploadError" :change="chooseFiles" :submit="upload" />
  <slot v-if="!reviewer" name="records" :jobs="jobs" :open-job="showDetail" :listing="listing" :list-error="listError" :refresh="loadJobs" :has-more="hasMore && page < 100" :load-more="() => loadJobs(page + 1)" />
  <section v-if="visible && reviewer" class="emenda-workspace" aria-label="试卷拆题">
    <header class="workspace-head">
      <div><h2>拆题审核</h2><p class="muted">选择上传记录，核对负责学科的题目。</p></div>
      <button type="button" :disabled="listing" @click="loadJobs()">{{ listing ? '读取中…' : '刷新任务' }}</button>
    </header>
    <p v-if="listError" class="feedback error" role="alert">{{ listError }}</p>
    <div class="jobs" :aria-busy="listing">
      <p v-if="!jobs.length && !listing && !listError" class="muted">当前学生暂无新识题任务。</p>
      <button v-for="job in jobs" :key="job.id" type="button" class="job-row" @click="showDetail(job.id)">
        <span class="sheet-icon" aria-hidden="true"></span>
        <span class="job-info"><strong>{{ statusLabel(job.status) }}</strong><small>{{ formatTime(job.createdAt) }}</small></span>
        <span class="job-meta">{{ job.sources.length }} 张原图 · 版本 {{ job.version }}</span>
        <span aria-hidden="true" class="chevron">›</span>
      </button>
    </div>
    <nav v-if="page > 1 || hasMore" class="pagination" aria-label="识题任务分页">
      <button type="button" :disabled="listing || page <= 1" @click="loadJobs(page - 1)">上一页</button>
      <span>第 {{ page }} 页</span>
      <button type="button" :disabled="listing || !hasMore || page >= 100" @click="loadJobs(page + 1)">下一页</button>
    </nav>
  </section>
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
        <section v-if="currentVersion && selected.status === 'Succeeded' && version > 0" class="recognition-summary" aria-label="识别结果概览" tabindex="-1">
          <div>
            <small>{{ subjectFilter ? subjects[subjectFilter] : reviewer ? '可见学科' : '本次识别' }}</small>
            <h3>共识别 <b>{{ visibleQuestions.length }}</b> 道题</h3>
          </div>
          <ul aria-label="识别结果分布">
            <li class="mistake-count">错题 <b>{{ mistakes.length }}</b></li>
            <li>正确 <b>{{ correctCount }}</b></li>
            <li>待判定 <b>{{ unknownCount }}</b></li>
            <li v-if="removedCount">已移除 <b>{{ removedCount }}</b></li>
          </ul>
          <button v-if="mistakes.length" class="jump-to-mistakes" type="button" @click="focusSavedQuestion(mistakes[0]!.question.id)">查看错题 ↓</button>
        </section>
        <details class="record-options">
          <summary>
            <strong :data-status="selected.status">{{ statusLabel(selected.status) }}</strong>
            <span>{{ version > 0 ? '版本 ' + version + ' · ' : '' }}记录选项</span>
          </summary>
          <div class="record-filters">
            <label v-if="selected.version > 0" class="version-picker">识题历史 <select :value="version" :disabled="detailLoading || writing" @change="onVersion"><option v-for="entry in versionOptions" :key="entry" :value="entry">版本 {{ entry }}{{ entry === selected.version ? '（当前）' : '（只读）' }}</option></select></label>
            <label v-if="subjectIds.length > 1" class="version-picker">按学科查看
              <select v-model.number="subjectFilter"><option :value="0">全部可见学科</option><option v-for="subject in subjectIds" :key="subject" :value="subject">{{ subjects[subject] || '待核对学科' }}</option></select>
            </label>
            <small>尝试 {{ selected.attempt }} 次</small>
            <button v-if="!detailLoading" type="button" @click="openJob(selected.id)">重新读取详情</button>
          </div>
        </details>
        <div class="record-layout" :class="{ 'with-originals': !reviewer && selected.sources.length }">
          <EmendaOriginalGallery v-if="!reviewer && selected.sources.length" :key="selected.id + ':' + version"
            :sources="selected.sources" :images="images" :load-source="loadSource" />
          <div class="record-results">
            <p v-if="active(selected)" class="muted">任务已受理，正在等待或识别。此页面只自动读取状态，不自动重试提交。</p>
            <p v-if="selected.status === 'Failed'" class="feedback error">识别失败，不代表已保存错题。{{ selected.errorCode ? `错误代码：${selected.errorCode}` : '' }} <button v-if="!reviewer && options?.canUpload" type="button" :disabled="writing" @click="retry">重新识别</button> <button v-if="!reviewer && options?.canUpload" type="button" @click="reupload('failed')">重新选图</button></p>
            <section v-if="!currentVersion && historyEntry" aria-label="版本变更记录">
              <h3>版本 {{ historyEntry.version }} · 变更记录</h3>
              <dl>
                <dt>时间</dt><dd>{{ formatTime(historyEntry.createdAt) }}</dd>
                <dt>操作者</dt><dd>{{ historyEntry.actor }}</dd>
                <dt>变更原因</dt><dd>{{ historyEntry.reason || '—' }}</dd>
                <dt>模型</dt><dd>{{ historyEntry.model || '—' }}</dd>
                <dt>请求编号</dt><dd>{{ historyEntry.requestKey || '—' }}</dd>
              </dl>
              <button type="button" @click="selectVersion(selected.version)">返回当前版本</button>
            </section>
            <p v-if="detailLoading" role="status">正在读取识题结果…</p>
            <template v-if="currentVersion && version > 0 && selected.status === 'Succeeded' && options && !detailLoading">
              <p v-if="!mistakes.length" class="muted">{{ subjectFilter ? '该学科暂无识别出的错题。' : '本次没有可展示的错题。' }}</p>
              <EmendaAdjustments :key="selected.id + ':' + version"  :version="version" :error="error" :questions="questions" :sources="selected.sources" :images="images" :options="options" :reviewer="reviewer" :busy="writing" :adjust="adjust" :analyze-region="analyzeRegion" @load="loadSource" />
            </template>
            <section v-for="view in mistakes" :key="view.question.id" class="question" :data-question-id="view.question.id" tabindex="-1" :aria-label="`题号 ${view.question.questionNumber || '未知'}`">
              <div class="question-head">
                <div class="question-title">
                  <span class="subject">{{ subjects[view.question.subject] || '未知学科' }}</span>
                  <h3>题号 <span class="question-number">{{ view.question.questionNumber || '未知' }}</span></h3>
                </div>
                <button v-if="items[view.question.id]?.reviewStatus === 2" type="button" class="confirmed-toggle"
                  :aria-expanded="expandedConfirmed.has(view.question.id)" :aria-controls="expandedConfirmed.has(view.question.id) ? 'question-body-' + view.question.id : undefined"
                  @click="toggleConfirmed(view.question.id)">
                  <span>已确认</span>{{ expandedConfirmed.has(view.question.id) ? '收起' : '展开' }}
                  <span class="disclosure-arrow" aria-hidden="true"></span>
                </button>
                <EmendaAdjustments v-else-if="options && canAdjustQuestion(view)"
                  :key="selected.id + ':' + version + ':' + view.question.id" :view="view" :item="items[view.question.id]"
                  :version="version" :error="error" :subject="subjects[view.question.subject]" :questions="questions"
                  :sources="selected.sources" :images="images" :options="options" :reviewer="reviewer" :busy="writing"
                  :adjust="adjust" :analyze-region="analyzeRegion" @load="loadSource" />
              </div>
              <div v-if="showQuestionBody(view)" :id="'question-body-' + view.question.id">
                <div class="question-evidence">
                  <p class="question-statement">{{ view.question.statement || '暂无题干' }}</p>
                  <EmendaQuestionCrops :key="selected.id + ':' + version + ':' + view.question.id"
                    :view="view" :sources="selected.sources" :images="images" :crop-key="cropKey" :load-crop="loadCrop"
                    :editable="canAdjustQuestion(view) && !!view.itemId && !!options?.canReviseQuestion && (!reviewer || !!options.canReadOriginals) && selected.sources.length > 0"
                    :busy="writing" :error="error" :adjust="adjust" @load="loadSource" @retry="loadCrop(view.question.id, $event)" />
                </div>
                <p v-if="!view.itemId" class="muted">此题尚未关联错题记录。</p>
                <p v-if="currentVersion && items[view.question.id]?.reviewStatus === 1 && items[view.question.id]?.supplementReason" class="feedback">此题待补图：{{ items[view.question.id]!.supplementReason }}</p>
                <div v-if="view.question.evidence" class="evidence-note"><strong>判错依据</strong><p>{{ view.question.evidence }}</p></div>
                <details class="analysis-details">
                  <summary>{{ items[view.question.id]?.reviewStatus === 1 ? '作答、解析与错因' : '作答与解析' }}{{ !reviewer && items[view.question.id]?.reviewStatus === 2 ? ' · 写订正' : '' }}</summary>
                  <MistakeAnswerAnalysis :student-answer="view.question.studentAnswer" :reference-answer="view.question.referenceAnswer"
                    :explanation="view.question.explanation" />
                  <p v-if="itemErrors[view.question.id]" class="error">{{ itemErrors[view.question.id] }} <button type="button" @click="loadItem(view)">重新读取审核与练习</button></p>
                  <template v-if="items[view.question.id]">
                    <p v-if="items[view.question.id]!.rootCause && (items[view.question.id]!.reviewStatus !== 1 || !options?.canReview)" class="root-cause">错因记录：{{ items[view.question.id]!.rootCause }}</p>
                    <form v-if="currentVersion && version > 0 && items[view.question.id]!.reviewStatus === 1" :id="'emenda-review-' + view.question.id" class="action-form" @submit.prevent="review(view)">
                      <label v-if="options?.canReview">核对错因（可选）<textarea v-model="roots[view.question.id]" maxlength="8000" :disabled="writing" /></label>
                      <p v-if="!options?.canReview" class="muted">当前门户尚未开放确认操作。</p>
                    </form>
                    <form v-if="!reviewer && currentVersion && items[view.question.id]!.reviewStatus === 2" class="action-form" @submit.prevent="addPractice(view)"><label>本次文字订正<textarea v-model="answers[view.question.id]" maxlength="8000" required :disabled="writing" /></label><label>本次自评<select v-model="correctness[view.question.id]" required :disabled="writing"><option value="">请明确选择</option><option value="true">我认为已订正正确</option><option value="false">我认为仍未订正正确</option></select></label><label>备注（可选）<textarea v-model="comments[view.question.id]" maxlength="2000" :disabled="writing" /></label><p class="muted">结果由你自行报告，不是 AI 判分或老师判定。</p><button class="primary" type="submit" :disabled="writing">保存本次订正</button></form>
                  </template>
                  <section v-if="items[view.question.id]?.reviewStatus === 2 || practices[view.question.id]?.length" class="practices" aria-label="订正练习记录"><h4>订正记录</h4><p v-if="!practices[view.question.id]?.length" class="muted">暂无已读取的订正记录。</p><article v-for="practice in practices[view.question.id]" :key="practice.id"><p><strong>{{ practice.isCorrect ? '自评已订正正确' : '自评仍未订正正确' }}</strong> · {{ formatTime(practice.practiceDate) }}</p><p>{{ practice.studentAnswer }}</p><p v-if="practice.comments" class="muted">{{ practice.comments }}</p></article></section>
                </details>
                <div v-if="currentVersion && items[view.question.id] && items[view.question.id]!.reviewStatus !== 2" class="decision">
                  <strong>{{ reviewLabel(items[view.question.id]!.reviewStatus) }}</strong>
                  <button v-if="version > 0 && items[view.question.id]!.reviewStatus === 1" class="primary" type="submit"
                    :form="'emenda-review-' + view.question.id" :disabled="writing || !options?.canReview">确认错题</button>
                </div>
              </div>
            </section>
          </div>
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
import EmendaAdjustments from './EmendaAdjustments.vue'
import { isRecognizedMistake, useEmendaWorkspace } from '../../composables/useEmendaWorkspace'
import type { EmendaFetcher, EmendaQuestionView } from '../../types/emenda'
const emit = defineEmits<{ reupload: [status: string] }>()
const props = defineProps<{ studentId: string; fetcher: EmendaFetcher; sessionKey: string; reviewer?: boolean }>()
const { options, visible, discoveryError, error, listError, notice, jobs, page, hasMore, listing, selected, questions, version, detailLoading, currentVersion, files, admission, uploadError, uploadPercent, uploading, writing, items, itemErrors, practices, images, roots, answers, correctness, comments, active, discover, loadJobs, openJob, selectVersion, close, chooseFiles, upload, retry, cropKey, loadCrop, loadSource, loadItem, review, adjust, analyzeRegion, addPractice } = useEmendaWorkspace(props, focusSavedQuestion)
const subjectFilter = ref(0)
const subjectIds = computed(() => [...new Set(questions.value.map(view => view.question.subject))])
const visibleQuestions = computed(() => !subjectIds.value.includes(subjectFilter.value) ? questions.value : questions.value.filter(view => view.question.subject === subjectFilter.value))
const mistakes = computed(() => visibleQuestions.value.filter(isRecognizedMistake))
const correctCount = computed(() => visibleQuestions.value.filter(view => view.question.outcome === 'correct').length)
const removedCount = computed(() => visibleQuestions.value.filter(view => view.itemDeleted && view.question.outcome === 'incorrect').length)
const unknownCount = computed(() => visibleQuestions.value.length - mistakes.value.length - correctCount.value - removedCount.value)
const expandedConfirmed = ref(new Set<string>())
function toggleConfirmed(id: string) {
  if (expandedConfirmed.value.has(id)) expandedConfirmed.value.delete(id)
  else expandedConfirmed.value.add(id)
}
function canAdjustQuestion(view: EmendaQuestionView) {
  const item = items.value[view.question.id]
  return currentVersion.value && version.value > 0 && selected.value?.status === 'Succeeded' && !detailLoading.value &&
    !view.itemDeleted && (!view.itemId || (!!item && item.reviewStatus !== 2))
}
function showQuestionBody(view: EmendaQuestionView) {
  const id = view.question.id
  if (items.value[id]?.reviewStatus === 2) return expandedConfirmed.value.has(id)
  return !view.itemId || !!items.value[id] || !!itemErrors.value[id]
}
watch([() => selected.value?.id, version], () => {
  subjectFilter.value = 0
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
  if (!container.value?.open) close()
}
function reupload(status: string) {
  dismiss()
  emit('reupload', status)
}
const subjects: Record<number, string> = { 1: '语文', 2: '数学', 3: '英语', 4: '物理', 5: '化学', 6: '生物', 7: '历史', 8: '地理', 9: '政治' }
const versionOptions = computed(() => Array.from(new Set([selected.value?.version || 0, ...(selected.value?.versions.map(entry => entry.version) || [])])).filter(entry => entry > 0).sort((a, b) => b - a))
const historyEntry = computed(() => selected.value?.versions.find(entry => entry.version === version.value))
function onVersion(event: Event) { void selectVersion(Number((event.target as HTMLSelectElement).value)) }
function statusLabel(status: string) { return ({ Staging: '图片入队中', Queued: '等待识别', Running: '正在识别', Succeeded: '识别已完成', Failed: '识别失败' } as Record<string, string>)[status] || '状态待核对' }
function reviewLabel(status: number) { return ({ 1: '待确认', 2: '已确认', 3: '已退回（历史记录）' } as Record<number, string>)[status] || '状态待核对' }
function formatTime(value: string) { const date = new Date(value); return Number.isNaN(date.getTime()) ? '时间未知' : date.toLocaleString('zh-CN', { hour12: false }) }
</script>

<style scoped>
.decision { margin-inline-start: auto; display:flex; align-items:center; justify-content:space-between; gap:12px; padding:8px 0; color:var(--color-brand); }
.decision .primary { min-height:44px; }
.emenda-workspace, .extraction-dialog {
  min-width: 0;
  overflow-wrap: anywhere;
  color: var(--ink);
  background: var(--paper-high);
  border: 1px solid var(--line);
  border-radius: var(--radius-lg);
}
.emenda-workspace { margin-block: 24px; padding: clamp(16px, 3vw, 32px); }
.extraction-dialog { margin: auto; width: min(900px, calc(100% - 48px)); max-height: 90dvh; padding: 0; box-shadow: var(--shadow-elevated); overflow: hidden; }
.extraction-dialog[open] { display: flex; flex-direction: column; }
.extraction-dialog::backdrop { background: rgb(24 34 28 / 54%); }
:global(html:has(.extraction-dialog[open])) { overflow: hidden; }
.workspace-head, .detail-head, .question-head, .pagination {
  display: flex;
  justify-content: space-between;
  align-items: center;
  gap: 12px;
}
.detail-head { padding: 8px clamp(16px, 4vw, 32px); border-bottom: 1px solid var(--line); flex: none; }
.detail-body { overflow: auto; overscroll-behavior: contain; padding: 20px clamp(14px, 4vw, 32px); background: var(--paper); }
.workspace-head h2, h3 { font: 600 1rem/1.45 var(--font-sans); }
h4 { font-size: 15px; }
.muted, small, figcaption, .job-meta, .subject, dt { font-size: 13px; color: var(--ink-muted); }
.muted { margin-block: 6px; }
button, select, textarea { font: inherit; color: inherit; max-width: 100%; }
button, select {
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
.jobs { display: grid; gap: 8px; margin-top: 18px; }
.job-row { display: grid; grid-template-columns: auto minmax(0, 1fr) auto auto; align-items: center; gap: 14px; width: 100%; padding: 14px 16px; text-align: start; background: white; }
.job-info small, .record-options small { display: block; margin-top: 3px; font: 13px/1.5 var(--font-sans); }
.sheet-icon { position: relative; width: 34px; height: 42px; border: 1px solid var(--line); border-radius: 3px 8px 3px 3px; background: var(--paper-high); }
.sheet-icon::after { content: ''; position: absolute; inset: 12px 7px auto; height: 6px; border-block: 2px solid var(--color-brand-lighter); }
.chevron { font-size: 16px; color: var(--color-brand); }
.pagination { justify-content: center; margin-top: 16px; font-size: 13px; }
.record-options { border-block-end: 1px solid var(--line); }
.record-options summary { display: flex; align-items: center; gap: 6px; min-height: 44px; color: var(--ink-soft); font-size: 13px; }
.record-options summary strong { margin-inline-end: auto; font: 400 .875rem/1.5 var(--font-sans); }
.record-options summary strong::before { content: ''; display: inline-block; width: 8px; height: 8px; margin-right: 8px; border-radius: 50%; background: var(--gold); }
.record-options [data-status=Succeeded]::before { background: var(--color-accent-green); }
.record-options [data-status=Failed]::before { background: var(--seal); }
.record-options summary::after { content: '⌄'; }
.record-options[open] summary::after { transform: rotate(180deg); }
.record-filters { display: flex; align-items: center; padding-bottom: 12px; gap: 12px; flex-wrap: wrap; margin-top: 12px; }
.version-picker { display: flex; align-items: center; gap: 8px; font-size: 13px; color: var(--ink-soft); }
.with-originals { display: grid; gap: 16px; margin-top: 14px; }
.record-results { min-width: 0; }
.with-originals .record-results > :first-child { margin-top: 0; }
@media (min-width: 960px) {
  .extraction-dialog:has(.with-originals) { width: min(1180px, calc(100% - 48px)); }
  .with-originals { grid-template-columns: minmax(280px, .76fr) minmax(0, 1.24fr); align-items: start; }
  .with-originals > .original-gallery { position: sticky; top: 0; }
}
summary { cursor: pointer; padding-block: 10px; }
.feedback { padding: 12px; margin-block: 10px; border-left: 3px solid var(--color-brand); background: var(--paper-high); }
.error { color: var(--seal); }
.feedback.error { border-color: var(--seal); }
.question { margin-top: 18px; padding: clamp(16px, 3vw, 26px); background: white; border: 1px solid var(--line); border-radius: var(--radius-md); }
.question-head { margin-bottom: 12px; flex-wrap: wrap; }
.question:has(.confirmed-toggle[aria-expanded=false]) .question-head { margin-bottom: 0; }
.confirmed-toggle { display: inline-flex; align-items: center; gap: 8px; padding: 4px 6px; border: 0; background: transparent; color: var(--color-brand); }
.confirmed-toggle > span:first-child { padding: 2px 8px; border-radius: 4px; background: var(--paper); color: var(--ink-muted); font-size: 13px; }
.disclosure-arrow { width: 7px; height: 7px; border: solid currentColor; border-width: 0 1.5px 1.5px 0; transform: translateY(-2px) rotate(45deg); }
.confirmed-toggle[aria-expanded=true] .disclosure-arrow { transform: translateY(2px) rotate(225deg); }
.question-head > .adjustments { margin: 0; }
.question-title { min-width: 0; display: flex; align-items: baseline; flex-wrap: wrap; gap: 4px 10px; }
.question-title .subject { color: var(--color-text-secondary); }
.question-head h3 { padding-inline-start: 10px; border-inline-start: 1px solid var(--line); font: 600 1rem/1.45 var(--font-sans); }
.question-number, .question-statement, dd, .root-cause, .practices article p { white-space: pre-wrap; overflow-wrap: anywhere; }
.recognition-summary { position: relative; display: grid; grid-template-columns: 1fr auto; align-items: center; overflow: hidden; padding: 14px 18px; margin-bottom: 5px; gap: 10px; border-radius: 14px; color: #fffdf5; background-color: #294d40; background-image: repeating-linear-gradient(0deg, transparent 0 19px, #ffffff0c 19px 20px), repeating-linear-gradient(90deg, transparent 0 19px, #ffffff0c 19px 20px); }
.recognition-summary small { color: #d5e3d8; }
.recognition-summary h3 { margin-top: 2px; font: 400 1.0625rem/1.5 var(--font-sans); }
.recognition-summary h3 b { font-size: 1.25rem; font-weight: 600; }
.recognition-summary ul { display: flex; grid-column: 1 / -1; flex-wrap: wrap; list-style: none; gap: 8px 20px; border-top: 1px solid #ffffff36; padding-top: 11px; font-size: 14px; }
.recognition-summary li { white-space: nowrap; color: #e1ebe3; }
.recognition-summary li b { margin-inline-start: 3px; color: white; }
.recognition-summary .mistake-count { color: #ffd6b9; }
.jump-to-mistakes { grid-area: 1 / 2; color: #254c3c; background: #f3f5eb; }
.evidence-note { margin-block: 14px 6px; padding: 10px 13px; background: #fbf1ea; border-radius: 8px; color: #83412d; font-size: 13px; }
.evidence-note p { margin-top: 3px; font-size: 15px; color: var(--ink); line-height: 1.6; white-space: pre-wrap; overflow-wrap: anywhere; }
.decision strong { font: 400 .875rem/1.5 var(--font-sans); }
.decision { border-top: 1px solid var(--line); margin-top: 12px; padding: 12px 0 0; }
.decision .primary { min-width: 112px; }
.question-evidence { display: grid; gap: 10px; }
.question-statement { font: 400 1.0625rem/1.65 var(--font-display); white-space: pre-wrap; }
.analysis-details { margin-top: 8px; border-block-start: 1px solid var(--line); }
.analysis-details summary { min-height: 44px; color: var(--color-brand); font-size: 14px; }
.analysis-details > .analysis { padding-block: 6px 14px; }
img { display: block; max-width: 100%; height: auto; margin: auto; }

.root-cause, .practices article { margin: 6px 0 12px; font-size: 14px; }
.action-form { display: grid; gap: 12px; padding: 16px; background: var(--paper-high); border-radius: var(--radius-sm); }
.action-form label { display: grid; gap: 6px; font-size: 14px; }
.action-form textarea { width: 100%; min-height: 72px; resize: vertical; border: 1px solid var(--line); border-radius: 6px; padding: 10px; }
.primary { justify-self: start; background: var(--color-brand); border-color: var(--color-brand); color: white; font-weight: 600; }
.practices { margin-top: 16px; }
.emenda-discovery { margin-block: 16px; font-size: 14px; }
@media (min-width: 960px) {
  .question { padding: 20px 22px; }
  .recognition-summary { grid-template-columns: auto 1fr auto; gap: 24px; }
  .recognition-summary ul { grid-column: 2; border: 0; border-inline-start: 1px solid #ffffff36; padding: 4px 0 4px 24px; }
  .jump-to-mistakes { grid-column: 3; }
}
@media (max-width: 650px) {
  .extraction-dialog { width: 100%; max-width: 100%; height: 100dvh; max-height: 100dvh; border: 0; border-radius: 0; }
  .detail-head { padding: max(6px, env(safe-area-inset-top)) 12px 6px 16px; }
  .detail-body { flex: 1; padding: 14px 12px max(18px, env(safe-area-inset-bottom)); }
  .recognition-summary { display: grid; grid-template-columns: 1fr auto; gap: 8px; }
  .recognition-summary ul { grid-row: 2; grid-column: 1 / -1; }
  .jump-to-mistakes { display: block; grid-area: 1 / 2; color: var(--color-brand); }
  .workspace-head { flex-wrap: wrap; }
  .job-row { grid-template-columns: auto minmax(0, 1fr) auto; gap: 2px 12px; }
  .job-meta { grid-column: 2; }
  .sheet-icon, .chevron { grid-row: 1 / 3; }
  .chevron { grid-column: 3; }
  .action-form { padding: 12px; }
  .action-form > button { width: 100%; }
}
</style>
