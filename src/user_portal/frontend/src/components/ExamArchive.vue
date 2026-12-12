<template>
  <ExamBrowser v-show="!editing" ref="browser" v-model="selected" :student-id="studentId" :fetcher="fetcher" :busy="busy">
    <template #upload>
      <WorksheetPhotoUpload ref="uploader" exam v-model:draft="photos" :files="photos" :busy="busy" :percent="upload.percent" :page-progress="upload"
        :upload-status="uploadStatus || transferText" :receipt="null" :error="error" @change="changePhotos" @submit="save" />
    </template>
    <template #status>
      <span v-if="saved" class="saved" role="status">
        <svg width="15" height="15" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true">
          <circle cx="12" cy="12" r="9"/><path d="m8 12 3 3 5-6"/>
        </svg>
        已保存
      </span>
    </template>
    <template #actions>
      <div class="detail-actions">
        <button type="button" aria-label="编辑考试资料" :disabled="busy" @click="editDetails">
          <svg width="16" height="16" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.8" stroke-linejoin="round" aria-hidden="true">
            <path d="M15 5l4 4M4 16 17 3a2.8 2.8 0 0 1 4 4L8 20l-5 1z"/>
          </svg>
          <span>编辑<span class="qualifier">考试</span>资料</span>
        </button>
        <button v-if="saved" type="button" class="next-upload" :disabled="busy" @click="uploadNext">
          <svg width="16" height="16" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" aria-hidden="true">
            <path d="M12 4v16M4 12h16"/>
          </svg>
          继续上传
        </button>
      </div>
    </template>
    <template v-if="selected" #side>
      <div v-if="!selected.subject" class="assign">
        <label>学科
          <select aria-label="设置试卷学科" :disabled="busy" value="" @change="assignSubject">
            <option value="" disabled>选择学科</option>
            <option v-for="(name, i) in subjects.slice(1)" :key="name" :value="i + 1">{{ name }}</option>
          </select>
        </label>
        <span>设置后，关联的任课教师可查看原卷。</span>
      </div>
      <p v-if="error" class="ip-alert" role="alert">{{ error }}</p>
      <section class="analysis" :class="'analysis--' + (analysisState || (selected.analysisJob ? 'loading' : 'none'))" aria-labelledby="analysis-heading">
        <div class="analysis-head">
          <h3 id="analysis-heading">错题分析</h3>
          <span v-if="analysisChip" class="analysis-chip">{{ analysisChip }}</span>
        </div>
        <dl v-if="analysisCounts" class="analysis-counts" aria-hidden="true">
          <div><dt>识别</dt><dd>{{ analysisCounts.total }}</dd></div>
          <div class="is-wrong"><dt>判错</dt><dd>{{ analysisCounts.incorrect }}</dd></div>
          <div class="is-unsure"><dt>待核实</dt><dd>{{ analysisCounts.uncertain }}</dd></div>
        </dl>
        <!-- The full sentence stays the live status; with counts on screen only the plain note shows. -->
        <p role="status" :class="analysisCounts ? 'visually-hidden' : 'analysis-copy'">{{ analysisText || '建立任务后，到「上传记录」点击「分析」开始。' }}</p>
        <p v-if="analysisCounts && analysisLine" class="analysis-copy" aria-hidden="true">{{ analysisLine }}</p>
        <button
          v-if="!selected.analysisJob"
          type="button"
          class="primary"
          :disabled="busy"
          @click="analyze"
        >
          建立错题分析任务
        </button>
        <button v-else-if="analysisState === 'waiting'" type="button" class="primary" @click="emit('uploads')">前往上传记录</button>
        <button
          v-else-if="analysisState === 'ready' || analysisState === 'failed'"
          type="button"
          class="primary"
          @click="emit('review', selected.analysisJob)"
        >
          查看上传记录详情
        </button>
        <button v-else-if="analysisState !== 'closed'" type="button" class="secondary" :disabled="busy" @click="readAnalysis">刷新分析状态</button>
        <button v-if="selected.analysisJob" type="button" class="secondary" :aria-expanded="showMistakes" @click="showMistakes = !showMistakes">
          {{ showMistakes ? '收起本卷错题' : '查看本卷错题' }}
        </button>
      </section>
    </template>
    <template v-if="selected" #below>
      <section v-if="showMistakes" class="exam-mistakes" aria-labelledby="exam-mistakes-heading">
        <h3 id="exam-mistakes-heading">本卷错题</h3>
        <RecordList :key="selected.id" :exam-id="selected.id" category="mistake" embedded compact-empty @open-exam="openById" />
      </section>
    </template>
  </ExamBrowser>
  <section v-if="editing" class="ip-page edit">
    <button type="button" class="back" :disabled="busy" @click="finishEdit">
      <svg width="18" height="18" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true">
        <path d="M20 12H4m7-7-7 7 7 7"/>
      </svg>
      取消编辑
    </button>
    <header class="form-head">
      <h2>编辑考试资料</h2>
      <p class="hint">各项均可留空。设置学科后，关联的任课教师可查看原卷。</p>
    </header>
    <form class="sheet ip-panel" @submit.prevent="saveDetails">
      <fieldset :disabled="busy">
        <div class="fields">
          <label>考试名称<input v-model.trim="title" maxlength="100" placeholder="例如：十二月月考" /></label>
          <div class="pair">
            <label>学科<select v-model="examSubject" aria-label="学科">
              <option :value="null">未填写</option>
              <option v-for="(name, i) in subjects.slice(1)" :key="name" :value="i + 1">{{ name }}</option>
            </select></label>
            <label>考试日期<input v-model="date" type="date" :data-empty="!date || undefined" /></label>
          </div>
          <div class="pair">
            <label>实得分<input v-model="score" type="number" step="any" min="0" placeholder="选填" /></label>
            <label>满分<input v-model="maxScore" type="number" step="any" min="0" placeholder="选填" /></label>
          </div>
        </div>
        <p v-if="error" class="ip-alert" role="alert">{{ error }}</p>
        <button class="primary">{{ busy ? '正在保存…' : '保存资料' }}</button>
      </fieldset>
    </form>
  </section>
  <ConfirmDialog
    :visible="!!pendingSource"
    title="离开当前编辑并查看来源试卷？"
    description="未保存的内容将丢失。"
    confirm-text="离开"
    managed-focus
    @confirm="confirmLeave"
    @cancel="pendingSource = null"
  />
</template>

<script setup lang="ts">
import { computed, nextTick, onBeforeUnmount, ref, watch } from 'vue'
import { worksheetPageUploader } from '@shared/composables/worksheetPages'
import ExamBrowser from '@shared/components/data/ExamBrowser.vue'
import ConfirmDialog from '@shared/components/common/ConfirmDialog.vue'
import { analysisLabel, analysisNote, subjects, type Exam, type AnalysisCounts, type AnalysisState } from '@shared/utils/examArchive'
import RecordList from './RecordList.vue'
import WorksheetPhotoUpload from './WorksheetPhotoUpload.vue'

interface Result {
  reviewed?: boolean | null
  status: string
  summary?: { total: number; incorrect: number; uncertain: number }
}
const props = defineProps<{
  studentId: string
  fetcher: (url: string, options?: RequestInit) => Promise<Response>
}>()
const emit = defineEmits<{ review: [id: string]; uploads: []; draft: [active: boolean] }>()
const base = '/api/students/' + encodeURIComponent(props.studentId) + '/exams'
const life = new AbortController()
const browser = ref<InstanceType<typeof ExamBrowser>>()
const selected = ref<Exam | null>(null)
const uploader = ref<InstanceType<typeof WorksheetPhotoUpload>>()
const saved = ref(false)
function uploadNext() {
  browser.value?.back()
  uploader.value?.choosePhotos()
}
const photos = ref<File[]>([])
const upload = ref({ percent: 0, page: 0, pagePercent: 0 })
const transferText = computed(() => upload.value.page >= photos.value.length
  ? '照片已传完，正在保存…'
  : `正在上传第 ${upload.value.page + 1} / ${photos.value.length} 张 · ${upload.value.percent}%`)
const admissionId = ref('')
const editing = ref(false)
const busy = ref(false)
const error = ref('')
const showMistakes = ref(false)
let generation = 0
const title = ref(''),
  examSubject = ref<number | null>(null),
  date = ref(''),
  score = ref<number | string>(''),
  maxScore = ref<number | string>('')
const uploadPages = worksheetPageUploader()
const uploadStatus = ref('')
const analysisState = ref<AnalysisState>(''),
  analysisText = ref(''),
  analysisCounts = ref<AnalysisCounts | null>(null)
let analysisTimer: ReturnType<typeof setTimeout> | undefined
let analysisRequest = 0
const analysisChip = computed(() => analysisLabel(analysisState.value, !!selected.value?.analysisJob))
const analysisReviewed = ref<boolean | null>(null)
const analysisLine = computed(() => analysisNote(analysisState.value, analysisReviewed.value))

watch([photos, editing], () => emit('draft', editing.value || photos.value.length > 0))
watch(selected, exam => {
  generation++
  if (!exam) saved.value = false
  clearTimeout(analysisTimer)
  analysisState.value = ''
  analysisText.value = ''
  analysisCounts.value = null
  analysisReviewed.value = null
  showMistakes.value = false
  error.value = ''
  if (exam?.analysisJob) void readAnalysis()
})
function changePhotos(files: File[]) {
  photos.value = files
  admissionId.value = newId()
  error.value = ''
}
function newId() {
  const bytes = crypto.getRandomValues(new Uint8Array(16))
  bytes[6] = (bytes[6]! & 15) | 64
  bytes[8] = (bytes[8]! & 63) | 128
  const hex = Array.from(bytes, (n) => n.toString(16).padStart(2, '0')).join('')
  return [hex.slice(0, 8), hex.slice(8, 12), hex.slice(12, 16), hex.slice(16, 20), hex.slice(20)].join('-')
}
function request(url: string, options: RequestInit = {}) {
  return props.fetcher(url, { ...options, signal: life.signal })
}
async function json<T>(url: string, options?: RequestInit): Promise<T> {
  const response = await request(url, options)
  if (!response.ok)
    throw new Error(
      response.status === 403
        ? '无权访问该学生的档案。'
        : response.status === 413
          ? '试卷照片过大，请减少页数或文件大小。'
          : '请求失败，请稍后重试。',
    )
  return (await response.json()).data
}
function failed(e: unknown) {
  return e instanceof Error ? e.message : '操作失败，请重试。'
}
function formDetails() {
  return {
    title: title.value.trim() || null,
    subject: examSubject.value,
    examDate: date.value || null,
    score: score.value === '' ? null : Number(score.value),
    maxScore: maxScore.value === '' ? null : Number(maxScore.value),
  }
}
function scoresValid() {
  const { score, maxScore } = formDetails()
  if ((score != null && score < 0) || (maxScore != null && maxScore <= 0) ||
      (score != null && maxScore != null && score > maxScore)) {
    error.value = '实得分不能为负，满分须大于零。两项都填写时，实得分不能超过满分。'
    return false
  }
  return true
}
async function save() {
  if (busy.value || !photos.value.length) return
  busy.value = true
  error.value = ''
  upload.value = { percent: 0, page: 0, pagePercent: 0 }
  try {
    const path = base + '/' + admissionId.value
    const pages = await uploadPages(props.studentId, photos.value, request,
      value => { upload.value.percent = value }, message => { uploadStatus.value = message },
      (index, percent, stored) => {
        upload.value.page = stored ? index + 1 : index
        upload.value.pagePercent = percent
      })
    await json(path, { method: 'PUT', headers: { 'Content-Type': 'application/json' },
      body: JSON.stringify({ title: null, subject: null, examDate: null, score: null, maxScore: null, pages }) })
    const exam = await json<Exam>(path)
    photos.value = []
    saved.value = true
    browser.value?.open(exam, true)
  } catch (e) {
    error.value = failed(e)
  } finally {
    uploadStatus.value = ''
    upload.value = { percent: 0, page: 0, pagePercent: 0 }
    busy.value = false
  }
}
// Leaving an unsaved form for a source paper asks in the portal's own dialog first.
const pendingSource = ref<string | null>(null)
function openById(id: string): Promise<void> {
  if (busy.value) return Promise.resolve()
  const leavingForm = editing.value
  if (!leavingForm) return openSource(id, false)
  if (!busy.value) pendingSource.value = id
  return Promise.resolve()
}
function confirmLeave() {
  const id = pendingSource.value
  pendingSource.value = null
  if (id && !busy.value) void openSource(id, true)
}
async function openSource(id: string, leavingForm: boolean) {
  const token = ++generation
  busy.value = true
  try {
    const exam = await json<Exam>(base + '/' + encodeURIComponent(id))
    if (token !== generation) return
    if (leavingForm) finishEdit()
    saved.value = false
    browser.value?.open(exam)
  } catch (e) {
    if (token === generation) error.value = failed(e)
  } finally {
    if (token === generation) busy.value = false
  }
}
function showTop() {
  void nextTick(() => browser.value?.$el.closest('.portal-view')?.scrollTo(0, 0))
}
function editDetails() {
  const exam = selected.value
  if (!exam) return
  title.value = exam.title ?? ''
  examSubject.value = exam.subject
  date.value = exam.examDate ?? ''
  score.value = exam.score ?? ''
  maxScore.value = exam.maxScore ?? ''
  editing.value = true
  error.value = ''
  showTop()
}
function finishEdit() {
  editing.value = false
  error.value = ''
  showTop()
}
function assignSubject(event: Event) {
  const input = event.target as HTMLSelectElement
  const exam = selected.value
  if (!exam || !input.value) return
  const { title, examDate, score, maxScore } = exam
  void updateDetails({ title, examDate, score, maxScore, subject: Number(input.value) })
  input.value = ''
}
async function saveDetails() {
  if (scoresValid()) await updateDetails(formDetails())
}
async function updateDetails(details: ReturnType<typeof formDetails>) {
  const exam = selected.value
  if (!exam || busy.value) return
  busy.value = true
  error.value = ''
  try {
    await json(base + '/' + exam.id + '/details', {
      method: 'PUT', headers: { 'Content-Type': 'application/json' }, body: JSON.stringify(details),
    })
    Object.assign(exam, details)
    browser.value?.markChanged()
    if (editing.value) finishEdit()
  } catch (e) {
    error.value = failed(e)
  } finally {
    busy.value = false
  }
}
async function analyze() {
  const exam = selected.value
  if (!exam || busy.value) return
  busy.value = true
  error.value = ''
  try {
    const job = await json<{ id: string }>(base + '/' + exam.id + '/analysis', { method: 'POST' })
    exam.analysisJob = job.id
    browser.value?.markChanged()
    await readAnalysis()
  } catch (e) {
    error.value = failed(e)
  } finally {
    busy.value = false
  }
}
async function readAnalysis() {
  const exam = selected.value
  if (!exam?.analysisJob) return
  clearTimeout(analysisTimer)
  const requestId = ++analysisRequest
  const token = generation
  try {
    const result = await json<Result>(base + '/' + exam.id + '/analysis')
    if (token !== generation || requestId !== analysisRequest) return
    if (result.summary) {
      exam.resultTotal = result.summary.total
      exam.resultIncorrect = result.summary.incorrect
      exam.resultUncertain = result.summary.uncertain
    }
    analysisCounts.value = result.summary ?? null
    if (result.status === 'Closed') {
      analysisState.value = 'closed'
      analysisCounts.value = exam.resultTotal == null ? null :
        { total: exam.resultTotal, incorrect: exam.resultIncorrect ?? 0, uncertain: exam.resultUncertain ?? 0 }
      const saved = exam.resultTotal == null ? '' :
        `上次分析：识别 ${exam.resultTotal} 题 · 判错 ${exam.resultIncorrect} 题 · 待核实 ${exam.resultUncertain} 题。`
      analysisReviewed.value = result.reviewed ?? null
      analysisText.value = saved + (result.reviewed === true ? '本卷已核对。' :
        result.reviewed === false ? '任务在核对完成前已移除。' : '上传记录已结束或已移除。')
      return
    }
    if (result.status === 'Staging') {
      analysisState.value = 'waiting'
      analysisText.value = '错题分析任务正在建立，请稍后到「上传记录」点击「分析」开始。'
      return
    }
    if (result.status === 'AwaitingStart') {
      analysisState.value = 'waiting'
      analysisText.value = '错题分析任务已建立，尚未开始。请到「上传记录」点击「分析」开始。'
      return
    }
    analysisState.value =
      result.status === 'Failed' ? 'failed' : result.status === 'Succeeded' ? 'ready' : 'processing'
    if (result.summary) {
      const { total, incorrect, uncertain } = result.summary
      analysisText.value = `识别 ${total} 题 · 判错 ${incorrect} 题 · 待核实 ${uncertain} 题`
    } else if (analysisState.value === 'processing') {
      analysisText.value = '分析中，可以稍后回来查看。'
      analysisTimer = setTimeout(() => void readAnalysis(), 5000)
    } else {
      analysisText.value = analysisState.value === 'failed' ? '分析失败，可在上传记录详情重试。' : '识别完成。'
    }
  } catch (e) {
    if (token === generation && requestId === analysisRequest) analysisText.value = failed(e)
  }
}
async function refresh() {
  if (editing.value || busy.value) return
  if (selected.value) await readAnalysis()
  else await browser.value?.refresh()
}
onBeforeUnmount(() => {
  clearTimeout(analysisTimer)
  life.abort()
  generation++
})
defineExpose({ refresh, openById })
</script>

<style scoped>
.edit { max-width: 680px; padding-top: 7px; }
.saved { display: inline-flex; align-items: center; gap: 4px; color: var(--color-brand); font-weight: 600; }
.detail-actions { display: flex; align-items: center; gap: 12px; }
.detail-actions button {
  display: inline-flex;
  align-items: center;
  gap: 5px;
  padding: 0 4px;
  min-height: 44px;
  border: 0;
  color: var(--ink-soft);
  background: transparent;
  font: 500 14px/1.4 var(--font-sans);
}
.detail-actions .next-upload { color: var(--color-brand); font-weight: 600; }
.detail-actions .next-upload::before {
  content: "";
  height: 16px;
  width: 1px;
  background: var(--line);
  margin-right: 11px;
}
.detail-actions button:hover { color: var(--color-brand); text-decoration: underline; text-underline-offset: 4px; }
@container (max-width: 420px) {
  .detail-actions .qualifier { display: none; }
  .detail-actions { gap: 6px; }
  .detail-actions button { font-size: 13px; }
  .detail-actions .next-upload::before { margin-right: 5px; }
}
@container (max-width: 325px) {
  .detail-actions button { padding: 0; }
  .detail-actions button:first-child svg { display: none; }
}
.edit h2, .analysis h3 { margin: 0; font: 600 18px/1.4 var(--font-display); }
.hint, .assign { color: var(--color-text-tertiary); font-size: 13px; line-height: 1.6; }
.assign, .assign label { display: flex; align-items: center; gap: 8px; }
.assign { flex-wrap: wrap; }
.assign label { font-weight: 600; color: var(--ink); }
.assign select { min-height: 38px; border-radius: var(--radius-sm); padding: 0 8px; background: var(--paper-high); border: 1px solid var(--line); color: var(--color-brand); }
.analysis { display: grid; padding: 14px; gap: 10px; background: var(--paper-high); border: 1px solid var(--line); border-radius: var(--radius-lg); }
button { cursor: pointer; }
button:disabled { opacity: .55; cursor: default; }
.visually-hidden {
  position: absolute;
  width: 1px;
  height: 1px;
  margin: -1px;
  overflow: hidden;
  clip-path: inset(50%);
  white-space: nowrap;
  border: 0;
}
.secondary {
  min-height: 40px;
  padding: 0 16px;
  border: 1px solid var(--color-border);
  border-radius: var(--radius-full);
  background: var(--color-surface-elevated);
  color: var(--color-text-secondary);
  font-size: 14px;
  transition: background-color 0.2s var(--ease-out-quart), border-color 0.2s var(--ease-out-quart), color 0.2s var(--ease-out-quart);
}
.primary {
  display: inline-flex;
  align-items: center;
  justify-content: center;
  gap: 6px;
  min-height: 44px;
  padding: 0 20px;
  border: 1px solid var(--color-brand);
  border-radius: var(--radius-full);
  background: var(--color-brand);
  color: var(--paper-high);
  font-size: 14px;
  font-weight: 600;
  letter-spacing: 0.04em;
  box-shadow: 0 8px 18px -12px color-mix(in srgb, var(--color-brand) 80%, transparent);
  transition: background-color 0.2s var(--ease-out-quart), transform 0.2s var(--ease-out-quart);
}
.primary:hover:not(:disabled) {
  background: var(--color-brand-light);
  border-color: var(--color-brand-light);
  transform: translateY(-1px);
}
.primary:disabled {
  box-shadow: none;
}
.back {
  justify-self: start;
  display: inline-flex;
  align-items: center;
  gap: 8px;
  min-height: 44px;
  padding: 0;
  border: 0;
  background: transparent;
  color: var(--color-brand);
  font: 600 15px/1.4 var(--font-sans);
}
.back:hover:not(:disabled) { text-decoration: underline; text-underline-offset: 4px; }
.edit h2 { font-size: 22px; }
.form-head {
  display: grid;
  gap: 4px;
}
.sheet {
  padding: clamp(16px, 2.6vw, 28px);
}
fieldset {
  display: grid;
  gap: 20px;
  min-width: 0;
  margin: 0;
  padding: 0;
  border: 0;
}
fieldset label {
  display: grid;
  gap: 6px;
  font-size: 13px;
  font-weight: 500;
  color: var(--color-text-secondary);
}
fieldset input,
fieldset select {
  width: 100%;
  min-width: 0;
  min-height: 44px;
  padding: 0 12px;
  border: 1px solid var(--color-border);
  border-radius: var(--radius-md);
  background: var(--paper-high);
  color: var(--color-text-primary);
  font: 400 16px/1.4 var(--font-sans);
  transition: border-color 0.2s var(--ease-out-quart), box-shadow 0.2s var(--ease-out-quart);
}
fieldset input:hover,
fieldset select:hover {
  border-color: var(--color-border-hover);
}
fieldset input:focus,
fieldset select:focus {
  outline: none;
  border-color: var(--color-brand);
  box-shadow: 0 0 0 3px color-mix(in srgb, var(--color-brand) 16%, transparent);
}
.fields {
  display: grid;
  gap: 14px;
  margin-top: 16px;
}
.pair {
  display: grid;
  grid-template-columns: repeat(2, minmax(0, 1fr));
  gap: 12px;
}
.analysis-head {
  display: flex;
  align-items: center;
  justify-content: space-between;
  gap: 10px;
}
.analysis-chip {
  padding: 3px 10px;
  border-radius: var(--radius-full);
  background: var(--color-surface-subtle);
  color: var(--color-text-tertiary);
  font-size: 12px;
  font-weight: 500;
  white-space: nowrap;
}
.analysis--ready .analysis-chip,
.analysis--closed .analysis-chip {
  background: var(--color-accent-green-bg);
  color: var(--color-accent-green);
}
.analysis--processing .analysis-chip {
  background: var(--color-accent-blue-bg);
  color: var(--color-accent-blue);
}
.analysis--failed .analysis-chip {
  background: var(--color-accent-red-bg);
  color: var(--color-accent-red);
}
.analysis-counts {
  display: grid;
  grid-template-columns: repeat(3, minmax(0, 1fr));
  margin: 2px 0 0;
  border: 1px solid var(--color-border-subtle);
  border-radius: var(--radius-md);
  background: var(--paper-high);
}
.analysis-counts div {
  display: grid;
  justify-items: center;
  gap: 4px;
  padding: 10px 4px;
}
.analysis-counts div + div {
  border-left: 1px solid var(--color-border-subtle);
}
.analysis-counts dt {
  font-size: 12px;
  color: var(--color-text-tertiary);
}
.analysis-counts dd {
  margin: 0;
  font: 600 24px/1 var(--font-display);
  font-variant-numeric: lining-nums tabular-nums;
}
.analysis-counts .is-wrong dd {
  color: var(--color-accent-red);
}
.analysis-counts .is-unsure dd {
  color: var(--color-accent-yellow);
}
.analysis-copy {
  margin: 0;
  font-size: 13.5px;
  line-height: 1.65;
  color: var(--color-text-secondary);
}
.analysis > button {
  width: 100%;
  margin-top: 4px;
}
.analysis > button + button {
  margin-top: 0;
}
.exam-mistakes {
  display: grid;
  gap: 10px;
  min-width: 0;
}
</style>
