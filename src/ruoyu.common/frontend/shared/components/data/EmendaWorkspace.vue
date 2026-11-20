<template>
  <div v-if="discoveryError" class="emenda-discovery" role="status">
    {{ discoveryError }} <button type="button" @click="discover">重新检查识题功能</button>
  </div>
  <div v-else-if="!reviewer && options && !options.enabled" class="emenda-discovery" role="status">
    拆题服务暂不可用。<button type="button" @click="discover">重新检查</button>
  </div>
  <slot v-if="visible && options?.canUpload && !reviewer" name="upload" :files="files" :busy="uploading" :percent="uploadPercent" :admission="admission" :error="uploadError" :change="chooseFiles" :submit="upload" />
  <slot v-if="!reviewer" name="records" :jobs="jobs" :open-job="showLearnerDetail" :listing="listing" :list-error="listError" :refresh="loadJobs" :has-more="hasMore && page < 100" :load-more="() => loadJobs(page + 1)" />
  <component :is="reviewer ? 'section' : 'dialog'" v-if="visible" ref="container"
    :class="reviewer ? 'emenda-workspace' : 'extraction-dialog'" :aria-label="reviewer ? '试卷拆题' : '上传记录详情'" @close="close">
    <template v-if="reviewer">
    <header class="workspace-head">
      <h2>拆题审核</h2>
      <button type="button" :disabled="listing" @click="loadJobs()">{{ listing ? '读取中…' : '刷新任务' }}</button>
    </header>
    <p class="muted">按负责的学科逐题核对；可以调整识别结果，也可以直接确认错题。</p>
    <p v-if="error" class="feedback error" role="alert">{{ error }}</p>
    <p v-if="notice" class="feedback" role="status">{{ notice }}</p>
    <div class="jobs" :aria-busy="listing">
      <p v-if="!jobs.length && !listing" class="muted">当前学生暂无新识题任务。</p>
      <button v-for="job in jobs" :key="job.id" type="button" class="job-row" :class="{ chosen: selected?.id === job.id }" @click="openJob(job.id)">
        <span><strong>{{ statusLabel(job.status) }}</strong><small>{{ formatTime(job.createdAt) }} · {{ job.sources.length }} 张原图</small></span><span>版本 {{ job.version }} · 查看 ›</span>
      </button>
    </div>
    <nav class="pagination" aria-label="识题任务分页">
      <button type="button" :disabled="listing || page <= 1" @click="loadJobs(page - 1)">上一页</button><span>第 {{ page }} 页</span><button type="button" :disabled="listing || !hasMore || page >= 100" @click="loadJobs(page + 1)">下一页</button>
    </nav>
    </template>
    <template v-else>
      <header class="workspace-head"><h2>上传记录详情</h2><button type="button" autofocus @click="dismiss">关闭详情</button></header>
      <p v-if="error" class="feedback error" role="alert">{{ error }}</p>
      <p v-if="notice" class="feedback" role="status">{{ notice }}</p>
      <p v-if="detailLoading && !selected" role="status">正在读取上传记录…</p>
    </template>
    <article v-if="selected" tabindex="-1" class="job-detail" aria-label="识题任务详情" :aria-busy="detailLoading">
      <header class="workspace-head"><h3>{{ statusLabel(selected.status) }} · 尝试 {{ selected.attempt }} 次</h3><button v-if="reviewer" type="button" @click="close">关闭详情</button></header>
      <p v-if="active(selected)" class="muted">任务已受理，正在等待或识别。此页面只自动读取状态，不自动重试提交。</p>
      <p v-if="selected.status === 'Failed'" class="feedback error">识别失败，不代表已保存错题。{{ selected.errorCode ? `错误代码：${selected.errorCode}` : '' }} <button v-if="!reviewer && options?.canUpload" type="button" :disabled="writing" @click="retry">重新识别</button> <button v-if="!reviewer && options?.canUpload" type="button" @click="reupload('failed')">重新选图</button></p>
      <button v-if="!detailLoading" type="button" @click="openJob(selected.id)">重新读取详情</button>
      <label v-if="selected.version > 0" class="version-picker">识题历史 <select :value="version" :disabled="detailLoading || writing" @change="onVersion"><option v-for="entry in versionOptions" :key="entry" :value="entry">版本 {{ entry }}{{ entry === selected.version ? '（当前）' : '（只读）' }}</option></select></label>
      <p v-if="!currentVersion" class="muted">正在查看历史识别快照，图片按此版本读取；审核与订正仅在当前版本进行。</p>
      <details v-if="!reviewer && selected.sources.length" class="originals"><summary>按需查看原图</summary><div v-for="(source, index) in selected.sources" :key="source.id" class="original"><button type="button" :disabled="images[`source:${source.id}`]?.loading" @click="loadSource(source.id)">读取原图 {{ index + 1 }}</button><p v-if="images[`source:${source.id}`]?.error" class="error">{{ images[`source:${source.id}`]?.error }}</p><img v-if="images[`source:${source.id}`]?.url" :src="images[`source:${source.id}`]?.url" :alt="`原图 ${index + 1}`" /></div></details>
      <p v-if="detailLoading" role="status">正在读取识题结果…</p>
      <template v-if="currentVersion && version > 0 && selected.status === 'Succeeded' && options && !detailLoading">
        <p v-if="!reviewer && !questions.some(view => view.itemId && !view.itemDeleted && view.question.outcome === 'incorrect')" class="muted">本次未提取到错题。如果有漏题，可指出原图位置重新提取。</p>
        <EmendaAdjustments :key="selected.id + ':' + version"  :version="version" :error="error" :questions="questions" :sources="selected.sources" :images="images" :options="options" :reviewer="reviewer" :busy="writing" :adjust="adjust" @load="loadSource" />
      </template>
      <label v-if="subjectIds.length > 1" class="version-picker">按学科查看
        <select v-model.number="subjectFilter"><option :value="0">全部可见学科</option><option v-for="subject in subjectIds" :key="subject" :value="subject">{{ subjects[subject] || '待核对学科' }}</option></select>
      </label>
      <section v-for="view in visibleQuestions" :key="view.question.id" class="question" :aria-label="`题号 ${view.question.questionNumber || '未知'}`">
        <header class="question-head"><h3>题号 <span class="question-number">{{ view.question.questionNumber || '未知' }}</span></h3><span>{{ subjects[view.question.subject] || '未知学科' }} · {{ outcomeLabel(view.question.outcome) }}</span></header>
        <EmendaAdjustments v-if="currentVersion && version > 0 && selected.status === 'Succeeded' && options && !detailLoading && !view.itemDeleted"
          :key="selected.id + ':' + version + ':' + view.question.id" :view="view" :item="items[view.question.id]" :version="version" :error="error" :subject="subjects[view.question.subject]" :questions="questions" :sources="selected.sources" :images="images" :options="options" :reviewer="reviewer" :busy="writing" :adjust="adjust" @load="loadSource" />
        <div class="crop-parts"><figure v-for="(_, index) in view.images" :key="`${version}:${view.question.id}:${index}`"><figcaption>部分 {{ index + 1 }} / {{ view.images.length }}</figcaption><img v-if="images[cropKey(view.question.id, index)]?.url" :src="images[cropKey(view.question.id, index)]?.url" :alt="`题号 ${view.question.questionNumber || '未知'}，部分 ${index + 1}`" /><p v-else-if="images[cropKey(view.question.id, index)]?.loading">图片读取中…</p><div v-else><p class="error">{{ images[cropKey(view.question.id, index)]?.error || '图片尚未读取' }}</p><button type="button" @click="loadCrop(view.question.id, index)">重试此部分</button></div></figure></div>
        <dl class="question-text"><dt>题目</dt><dd>{{ view.question.statement || '暂无题干' }}</dd><dt>原作答</dt><dd>{{ view.question.studentAnswer || '未识别到实际作答' }}</dd><dt>参考答案</dt><dd>{{ view.question.referenceAnswer || '暂无参考答案' }}</dd><dt>解析</dt><dd>{{ view.question.explanation || '暂无解析' }}</dd><dt>判定依据</dt><dd>{{ view.question.evidence || '暂无依据' }}</dd></dl>
        <p v-if="view.itemDeleted" class="muted">此题关联的错题已移除。</p>
        <p v-else-if="view.question.outcome !== 'incorrect' || !view.itemId" class="muted">{{ view.question.outcome === 'correct' ? '识别为正确，仅保留识题结果，未创建错题。' : '未确认错题，仅保留识题结果，不代表订正成功。' }}</p>
        <template v-else>
          <p v-if="itemErrors[view.question.id]" class="error">{{ itemErrors[view.question.id] }} <button type="button" @click="loadItem(view)">重新读取审核与练习</button></p>
          <template v-if="items[view.question.id]">
            <p class="item-state">审核状态：{{ reviewLabel(items[view.question.id]!.reviewStatus) }}</p><p class="root-cause">错因：{{ items[view.question.id]!.rootCause || '暂无错因' }}</p>
            <p v-if="currentVersion && items[view.question.id]!.supplementReason" class="feedback">此题待补图：{{ items[view.question.id]!.supplementReason }}</p>
            <form v-if="currentVersion && version > 0 && items[view.question.id]!.reviewStatus === 1" class="action-form" @submit.prevent="review(view)">
              <label v-if="options?.canReview">核对错因（可选）<textarea v-model="roots[view.question.id]" maxlength="8000" :disabled="writing" /></label>
              <button class="primary" type="submit" :disabled="writing || !options?.canReview">确认错题</button>
              <p v-if="!options?.canReview" class="muted">当前门户尚未开放确认操作。</p>
            </form>
            <form v-if="!reviewer && currentVersion && items[view.question.id]!.reviewStatus === 2" class="action-form" @submit.prevent="addPractice(view)"><label>本次文字订正<textarea v-model="answers[view.question.id]" maxlength="8000" required :disabled="writing" /></label><label>本次自评<select v-model="correctness[view.question.id]" required :disabled="writing"><option value="">请明确选择</option><option value="true">我认为已订正正确</option><option value="false">我认为仍未订正正确</option></select></label><label>备注（可选）<textarea v-model="comments[view.question.id]" maxlength="2000" :disabled="writing" /></label><p class="muted">结果由你自行报告，不是 AI 判分或老师判定。</p><button class="primary" type="submit" :disabled="writing">保存本次订正</button></form>
          </template>
          <section class="practices" aria-label="订正练习记录"><h4>订正记录</h4><p v-if="!practices[view.question.id]?.length" class="muted">暂无已读取的订正记录。</p><article v-for="practice in practices[view.question.id]" :key="practice.id"><p><strong>{{ practice.isCorrect ? '自评已订正正确' : '自评仍未订正正确' }}</strong> · {{ formatTime(practice.practiceDate) }}</p><p>{{ practice.studentAnswer }}</p><p v-if="practice.comments" class="muted">{{ practice.comments }}</p></article></section>
        </template>
      </section>
    </article>
  </component>
</template>

<script setup lang="ts">
import { computed, ref, watch } from 'vue'
import EmendaAdjustments from './EmendaAdjustments.vue'
import { useEmendaWorkspace } from '../../composables/useEmendaWorkspace'
import type { EmendaFetcher } from '../../types/emenda'
const emit = defineEmits<{ reupload: [status: string] }>()
const props = defineProps<{ studentId: string; fetcher: EmendaFetcher; sessionKey: string; reviewer?: boolean }>()
const { options, visible, discoveryError, error, listError, notice, jobs, page, hasMore, listing, selected, questions, version, detailLoading, currentVersion, files, admission, uploadError, uploadPercent, uploading, writing, items, itemErrors, practices, images, roots, answers, correctness, comments, active, discover, loadJobs, openJob, selectVersion, close, chooseFiles, upload, retry, cropKey, loadCrop, loadSource, loadItem, review, adjust, addPractice } = useEmendaWorkspace(props)
const subjectFilter = ref(0)
const subjectIds = computed(() => [...new Set(questions.value.map(view => view.question.subject))])
const visibleQuestions = computed(() => !subjectIds.value.includes(subjectFilter.value) ? questions.value : questions.value.filter(view => view.question.subject === subjectFilter.value))
watch([() => selected.value?.id, version], () => { subjectFilter.value = 0 })
const container = ref<HTMLDialogElement>()
function showLearnerDetail(id: string) {
  container.value?.showModal()
  void openJob(id)
}
function dismiss() { container.value?.close() }
function reupload(status: string) {
  dismiss()
  emit('reupload', status)
}
const subjects: Record<number, string> = { 1: '语文', 2: '数学', 3: '英语', 4: '物理', 5: '化学', 6: '生物', 7: '历史', 8: '地理', 9: '政治' }
const versionOptions = computed(() => Array.from(new Set([selected.value?.version || 0, ...(selected.value?.versions.map(entry => entry.version) || [])])).filter(entry => entry > 0).sort((a, b) => b - a))
function onVersion(event: Event) { void selectVersion(Number((event.target as HTMLSelectElement).value)) }
function statusLabel(status: string) { return ({ Staging: '图片入队中', Queued: '等待识别', Running: '正在识别', Succeeded: '识别已完成', Failed: '识别失败' } as Record<string, string>)[status] || '状态待核对' }
function outcomeLabel(outcome: string) { return ({ incorrect: '识别为错题', correct: '识别为正确', unknown: '结果待确认' } as Record<string, string>)[outcome] || '结果待确认' }
function reviewLabel(status: number) { return ({ 1: '待审核', 2: '已确认', 3: '已退回（历史记录）' } as Record<number, string>)[status] || '状态待核对' }
function formatTime(value: string) { const date = new Date(value); return Number.isNaN(date.getTime()) ? '时间未知' : date.toLocaleString('zh-CN', { hour12: false }) }
</script>

<style scoped>
.extraction-dialog { width: min(640px, calc(100% - 24px)); max-height: 85dvh; margin: auto; padding: 20px; border: 1px solid var(--line); border-radius: var(--radius-md); background: var(--paper-high); color: var(--ink); overflow-wrap: anywhere; }
.extraction-dialog::backdrop { background: rgb(0 0 0 / 36%); }
.extraction-dialog .job-detail { margin-top: 12px; }
.emenda-workspace { margin-block: 28px; padding: 24px; border: 1px solid var(--line); border-top: 3px solid var(--color-brand); border-radius: var(--radius-md); background: var(--paper-high); color: var(--ink); min-width: 0; overflow-wrap: anywhere; }
.workspace-head, .question-head, .actions, .pagination { display: flex; align-items: center; justify-content: space-between; gap: 12px; flex-wrap: wrap; }
.eyebrow { font-size: 11px; letter-spacing: .1em; color: var(--color-brand); }
h2, h3 { font-family: var(--font-display); } h2 { font-size: 22px; margin-block: 4px 8px; } h3 { font-size: 17px; } h4 { font-size: 14px; }
.muted, small, figcaption { color: var(--ink-muted); font-size: 13px; } .muted { margin-block: 8px; }
button, select, input, textarea { font: inherit; color: inherit; max-width: 100%; } button, select { border: 1px solid var(--line); border-radius: var(--radius-sm); padding: 8px 12px; background: var(--paper-high); cursor: pointer; }
button:disabled, input:disabled { opacity: .55; cursor: not-allowed; } button:not(:disabled):hover { border-color: var(--color-brand); } :focus-visible { outline: 2px solid var(--color-brand); outline-offset: 3px; }
.primary { background: var(--color-brand); color: var(--paper-high); border-color: var(--color-brand); }
label { display: grid; gap: 6px; font-size: 14px; }
.feedback { padding: 12px; border-left: 3px solid var(--color-brand); background: var(--paper); margin-block: 12px; font-size: 14px; } .error { color: var(--seal); } .feedback.error { border-left-color: var(--seal); }
.jobs { margin-top: 16px; } .job-row { display: flex; justify-content: space-between; align-items: center; gap: 12px; width: 100%; text-align: left; border-radius: 0; border-width: 0 0 1px; padding: 14px 0; background: transparent; font-size: 13px; } .job-row strong { font-size: 14px; } .job-row small { display: block; margin-top: 4px; } .job-row.chosen { color: var(--color-brand); }
.pagination { justify-content: center; margin-block: 18px; font-size: 13px; } .job-detail { padding-top: 18px; border-top: 1px solid var(--line); } .version-picker { margin-block: 16px; max-width: 240px; } .question { border-top: 1px solid var(--line); margin-top: 24px; padding-top: 20px; } .question-head > span { font-size: 13px; color: var(--ink-muted); } .question-number { white-space: pre-wrap; }
.crop-parts { display: grid; grid-template-columns: minmax(0, 1fr); gap: 12px; margin-block: 16px; } figure { min-width: 0; padding: 10px; border: 1px solid var(--line); background: white; } figcaption { margin-bottom: 8px; } img { display: block; width: auto; max-width: 100%; height: auto; margin-inline: auto; }
.question-text { display: grid; grid-template-columns: 70px minmax(0, 1fr); gap: 10px 12px; font-size: 14px; } dt { color: var(--ink-muted); } dd, .root-cause, .practices article > p { white-space: pre-wrap; } .item-state { margin-top: 16px; color: var(--color-brand); font-size: 14px; } .root-cause { font-size: 14px; margin-block: 8px 16px; }
.action-form { display: grid; gap: 12px; padding: 16px; background: var(--paper); border-radius: var(--radius-sm); } textarea { resize: vertical; min-height: 76px; width: 100%; padding: 10px; border: 1px solid var(--line); border-radius: var(--radius-sm); background: var(--paper-high); } .actions { justify-content: flex-end; } .action-form > button { justify-self: start; }
.practices { margin-top: 20px; } .practices article { padding-block: 12px; border-bottom: 1px solid var(--line); font-size: 14px; } .originals { margin-block: 16px; } summary { cursor: pointer; font-size: 14px; } .original { margin-top: 12px; } .original img { margin-top: 10px; } .emenda-discovery { font-size: 13px; color: var(--ink-muted); margin-block: 16px; }
@media (max-width: 600px) { .emenda-workspace { padding: 16px; } .job-row { align-items: flex-start; flex-direction: column; gap: 6px; } .question-text { grid-template-columns: minmax(0, 1fr); gap: 4px; } dd { margin-bottom: 10px; } .action-form { padding: 12px; } }
</style>
