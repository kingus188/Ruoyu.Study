<template>
  <section class="draft" aria-label="编辑分析草稿">
    <p v-if="!ready && !error" role="status">正在读取最新草稿…</p>
    <template v-if="ready">
      <div class="tools">
        <span role="status">{{ base.number ? '草稿第 ' + base.number + ' 版' : '新建草稿' }} · {{ dirty ? '有未保存的修改' : '仅教师可见' }}</span>
        <label>插入引用
          <select class="ip-select" :disabled="busy" value="" @change="insert">
            <option value="" disabled>选择内容</option>
            <option value="::exam-info">试卷信息</option>
            <option value="::exam-score">卷面成绩</option>
            <option value="::score-breakdown">分卷成绩</option>
            <option value="::mistake-list">本卷已确认错题</option>
            <option v-for="i in pageCount" :key="i" :value="'::exam-page{page=' + i + '}'">第 {{ i }} 页原卷</option>
            <option v-for="i in pageCount" :key="'a' + i" :value="'::annotated-page{page=' + i + '}'">第 {{ i }} 页批注</option>
            <option v-for="(item, i) in items" :key="item.id" :value="'::mistake{id=&quot;' + item.id + '&quot;}'">
              错题 {{ i + 1 }} · {{ item.statement?.slice(0, 24) || '见原卷' }}
            </option>
          </select>
        </label>
        <button v-if="more" type="button" :disabled="busy" @click="loadItems">载入更多错题</button>
      </div>
      <label for="exam-markdown">分析正文 · Markdown</label>
      <textarea id="exam-markdown" ref="area" v-model="text" :readonly="busy" rows="12" spellcheck="false"
        placeholder="用 # 写标题，用 ## 分节。可插入成绩、原卷页和已确认的错题。" @keydown.ctrl.enter.prevent="save" />
      <label>修订说明 <input v-model="reason" maxlength="512" :disabled="busy" placeholder="说明本次修改" /></label>
      <section v-if="remote" class="compare">
        <strong>其他教师已保存第 {{ remote.number }} 版。上方仍是你的修改。</strong>
        <pre>{{ remote.body }}</pre>
        <div class="tools">
          <button type="button" @click="accept(false)">保留我的内容，以新版为基础</button>
          <button type="button" @click="accept(true)">放弃本地修改，采用新版</button>
        </div>
      </section>
      <div class="tools">
        <button type="button" :disabled="!canSave" @click="save">保存草稿</button>
        <button type="button" :disabled="busy || dirty || !base.number || !!remote" @click="inspect">预览已保存草稿</button>
        <span v-if="dirty">保存后可预览，学生看不到草稿。</span>
        <span v-if="busy" role="status">处理中…</span>
      </div>
    </template>
    <p v-if="error" role="alert" class="ip-alert">{{ error }} <button v-if="!ready" type="button" :disabled="busy" @click="recheck">重试</button></p>
    <p v-if="message" role="status">{{ message }}</p>
    <section v-if="preview && !dirty" class="preview">
      <h3>学生视图预览 · 第 {{ preview.revision }} 版</h3>
      <ul v-if="preview.issues?.length" aria-label="发布检查">
        <li v-for="(issue, i) in preview.issues" :key="i">
          {{ issue.location?.page ? '原卷第 ' + issue.location.page + ' 页 · ' : '' }}
          {{ checks[issue.code] || '请核对报告中的成绩、引用与原卷。' }}
        </li>
      </ul>
      <ExamReportReader :report="preview" @page="emit('page', $event)" />
      <div class="tools">
        <span v-if="preview.published === preview.revision">此版本已发布。修改后请保存新版本。</span>
        <template v-else>
          <span>{{ preview.ready === false ? '发布检查尚未通过，请处理后重新预览。' : '发布后，学生将看到此版本及本次批注。' }}</span>
          <button class="primary" type="button" :disabled="busy || preview.ready === false" @click="publish">发布给学生</button>
        </template>
      </div>
    </section>
  </section>
</template>

<script setup lang="ts">
import { computed, nextTick, onBeforeUnmount, onMounted, ref, shallowRef, watch } from 'vue'
import { ReportFailure, reportMessage, type ReportApi } from '../../utils/examReport'
import type { CorrectionPage, ExamCorrection, ExamDraft, ReportPreview } from '../../types/examReport'
import ExamReportReader from './ExamReportReader.vue'

const props = defineProps<{ request: ReportApi; pageCount: number; examId: string }>()
const emit = defineEmits<{ published: []; page: [position: number] }>()
const base = ref<ExamDraft>({ number: 0, body: '' })
const remote = ref<ExamDraft>()
const text = ref('')
const reason = ref('更新试卷分析')
const area = ref<HTMLTextAreaElement>()
const ready = ref(false)
const busy = ref(false)
const dirty = computed(() => text.value !== base.value.body)
const canSave = computed(() => dirty.value && !busy.value && !remote.value && !!text.value.trim() && !!reason.value.trim())
const preview = shallowRef<ReportPreview>()
const checks: Record<string, string> = {
  report_review_incomplete: '请完成错题审核后再发布。',
  pending_decision: '有待审核的题目，请检查作答和题图。',
  ambiguous_answer: '最终作答不明确，请核对原卷。',
  verified_total_conflict: '总分与分卷成绩不一致，请核对。',
  score_out_of_bounds: '得分超出范围，请核实满分和得分。',
  score_incomplete: '成绩缺失，请保留未知分数。',
  partial_section_score: '部分分卷成绩缺失，请勿按零分处理。',
}
const error = ref('')
const message = ref('')
const items = ref<ExamCorrection[]>([])
const more = ref(false)
const controller = new AbortController()
const { signal } = controller
let itemPage = 0
let saveKey = ''
let publishKey = ''

watch([text, reason], () => {
  preview.value = undefined
  saveKey = ''
  message.value = ''
}, { flush: 'sync' })
async function run(work: () => Promise<void>) {
  if (busy.value) return
  busy.value = true
  error.value = message.value = ''
  try { await work() }
  catch (e) { if (!signal.aborted) error.value = reportMessage(e) }
  finally { busy.value = false }
}
async function latest(): Promise<ExamDraft> {
  try { return await props.request<ExamDraft>('report/draft', signal) }
  catch (e) {
    if (e instanceof ReportFailure && e.status === 404 && e.detail.errorCode === 'report_not_found')
      return { number: 0, body: '' }
    throw e
  }
}
function recheck() {
  return run(async () => {
    const draft = await latest()
    if (draft.number !== base.value.number) {
      preview.value = undefined
      if (dirty.value) remote.value = draft
      else { base.value = draft; text.value = draft.body }
    }
    ready.value = true
  })
}
function accept(replace: boolean) {
  if (!remote.value) return
  base.value = remote.value
  if (replace) text.value = base.value.body
  remote.value = undefined
  saveKey = ''
  preview.value = undefined
  error.value = ''
}
function loadItems() {
  return run(async () => {
    const result = await props.request<CorrectionPage>('corrections?page=' + (itemPage + 1), signal)
    if (result.examId !== props.examId) throw new Error('Wrong exam')
    items.value.push(...result.items)
    more.value = result.hasMore
    itemPage++
  })
}
function insert(event: Event) {
  const select = event.target as HTMLSelectElement
  const input = area.value
  if (!input || !select.value) return
  const position = input.selectionStart
  const directive = (position ? '\n\n' : '') + select.value + '\n\n'
  text.value = text.value.slice(0, position) + directive + text.value.slice(input.selectionEnd)
  select.value = ''
  void nextTick(() => {
    input.focus()
    input.setSelectionRange(position + directive.length, position + directive.length)
  })
}
function save() {
  if (!canSave.value) return
  return run(async () => {
    saveKey ||= crypto.randomUUID()
    try {
      base.value = await props.request<ExamDraft>('report/draft', signal, 'PUT', { requestKey: saveKey,
        expectedRevision: base.value.number, formatVersion: 1, body: text.value, reason: reason.value.trim() })
      saveKey = ''
      message.value = '草稿已保存，尚未发布。'
    } catch (e) {
      if (!(e instanceof ReportFailure) || e.status !== 409) throw e
      remote.value = await latest()
    }
  })
}
function inspect() {
  return run(async () => {
    preview.value = undefined
    const result = await props.request<ReportPreview>('report/preview', signal)
    if (result.revision !== base.value.number) { remote.value = await latest(); return }
    publishKey = crypto.randomUUID()
    preview.value = result
  })
}
function publish() {
  const saved = preview.value
  if (!saved || saved.ready === false || dirty.value || remote.value || saved.revision === saved.published) return
  return run(async () => {
    try {
      await props.request('report/publish', signal, 'POST', { expectedRevision: saved.revision,
        expectedPublished: saved.published ?? null, fingerprint: saved.fingerprint, requestKey: publishKey })
      if (!signal.aborted) emit('published')
    } catch (e) {
      if (e instanceof ReportFailure && e.status === 409) preview.value = undefined
      throw e
    }
  })
}
function leaving(event: BeforeUnloadEvent) {
  if (dirty.value) { event.preventDefault(); event.returnValue = '' }
}
onMounted(async () => {
  window.addEventListener('beforeunload', leaving)
  await recheck()
  if (ready.value && !signal.aborted) await loadItems()
})
onBeforeUnmount(() => { controller.abort(); window.removeEventListener('beforeunload', leaving) })
defineExpose({ recheck, dirty, busy })
</script>

<style scoped>
.draft { display: grid; gap: 12px; min-width: 0; }
.draft > * { min-width: 0; }
.tools { display: flex; align-items: center; flex-wrap: wrap; gap: 10px; color: var(--ink-soft); font-size: 14px; }
.tools label { margin-left: auto; }
.tools select { max-width: min(230px, 60vw); }
.draft label { font-size: 14px; color: var(--ink-soft); }
.draft input, textarea { padding: 12px; border: 1px solid var(--line); color: var(--ink); background: var(--paper); border-radius: var(--radius-md); box-sizing: border-box; }
.draft input { width: min(100%, 360px); }
textarea { width: 100%; resize: vertical; font: 15px/1.7 ui-monospace, monospace; }
.preview, .compare { border-top: 1px solid var(--line); padding: 18px 0; }
.compare pre { max-height: 280px; padding: 14px; overflow: auto; white-space: pre-wrap; background: var(--paper); }
.preview .tools { justify-content: end; border-top: 1px solid var(--line); padding-top: 14px; margin-top: 14px; }
</style>
