<template>
  <ExamBrowser v-show="!editing" ref="browser" v-model="selected" :student-id="studentId" :fetcher="fetcher" :busy="busy">
    <template #upload>
      <WorksheetPhotoUpload ref="uploader" exam v-model:draft="photos" :files="photos" :busy="busy" :percent="upload.percent" :page-progress="upload"
        :duplicates="draft.matches" @confirm-reuse="draft.confirm()" @open-existing="openById"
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
    <template v-if="selected && (!selected.subject || error || analysisCounts || hasMistakes)" #side>
      <div v-if="!selected.subject" class="assign">
        <label>学科
          <select class="ip-select" aria-label="设置试卷学科" :disabled="busy" value="" @change="assignSubject">
            <option value="" disabled>选择学科</option>
            <option v-for="(name, i) in subjects.slice(1)" :key="name" :value="i + 1">{{ name }}</option>
          </select>
        </label>
        <span>设置后，关联的任课教师可查看原卷。</span>
      </div>
      <p v-if="error" class="ip-alert" role="alert">{{ error }}</p>
      <section v-if="analysisCounts" class="analysis" aria-labelledby="analysis-heading">
        <h3 id="analysis-heading">识别结果</h3>
        <dl class="analysis-counts">
          <div><dt>识别</dt><dd>{{ analysisCounts.total }}</dd></div>
          <div class="is-wrong"><dt>判错</dt><dd>{{ analysisCounts.incorrect }}</dd></div>
          <div class="is-unsure"><dt>待核实</dt><dd>{{ analysisCounts.uncertain }}</dd></div>
        </dl>
        <button v-if="canReview && selected.analysisJob" type="button" class="primary" @click="emit('review', selected.analysisJob)">查看识别结果</button>
      </section>
      <button v-if="hasMistakes" type="button" class="secondary" :aria-expanded="showMistakes" @click="showMistakes = !showMistakes">
        {{ showMistakes ? '收起本卷错题' : '查看本卷错题' }}
      </button>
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
            <label>学科<select v-model="examSubject" class="ip-select" aria-label="学科">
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
import { ArchiveDraft, worksheetPageUploader } from '@shared/composables/worksheetPages'
import ExamBrowser from '@shared/components/data/ExamBrowser.vue'
import ConfirmDialog from '@shared/components/common/ConfirmDialog.vue'
import { subjects, type Exam, type AnalysisCounts } from '@shared/utils/examArchive'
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
const emit = defineEmits<{ review: [id: string]; draft: [active: boolean] }>()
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
const draft = ref(new ArchiveDraft())
const uploadStatus = ref('')
const canReview = ref(false)
const hasMistakes = ref(false)
const analysisCounts = ref<AnalysisCounts | null>(null)
let analysisRequest = 0
watch([photos, editing], () => emit('draft', editing.value || photos.value.length > 0))
watch(selected, exam => {
  generation++
  if (!exam) saved.value = false
  canReview.value = false
  hasMistakes.value = false
  analysisCounts.value = null
  showMistakes.value = false
  error.value = ''
  if (exam?.analysisJob) void readAnalysis()
})
function changePhotos(files: File[]) {
  draft.value.cancelled = true
  draft.value = new ArchiveDraft()
  photos.value = files
  draft.value.prepare(files)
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
  if (response.status === 409 && options?.method === 'PUT' && url === base + '/' + admissionId.value)
    draft.value.conflict(await response.json().catch(() => null))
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
    uploadStatus.value = '正在检查重复照片…'
    if (!await draft.value.check(props.studentId, photos.value, 'exam', request) || life.signal.aborted) return
    uploadStatus.value = ''
    const pages = await uploadPages(props.studentId, photos.value, request,
      value => { upload.value.percent = value }, message => { uploadStatus.value = message },
      (index, percent, stored) => {
        upload.value.page = stored ? index + 1 : index
        upload.value.pagePercent = percent
      }, draft.value)
    await json(path, { method: 'PUT', headers: { 'Content-Type': 'application/json' },
      body: JSON.stringify({ title: null, subject: null, examDate: null, score: null, maxScore: null, ...draft.value.manifest(pages) }) })
    const exam = await json<Exam>(path)
    photos.value = []
    draft.value = new ArchiveDraft()
    saved.value = true
    browser.value?.open(exam, true)
  } catch (e) {
    error.value = draft.value.matches.length ? '' : failed(e)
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
async function readAnalysis() {
  const exam = selected.value
  if (!exam?.analysisJob) return
  const requestId = ++analysisRequest
  const current = () => selected.value === exam && requestId === analysisRequest && !life.signal.aborted
  if (exam.resultTotal != null) analysisCounts.value = {
    total: exam.resultTotal, incorrect: exam.resultIncorrect ?? 0, uncertain: exam.resultUncertain ?? 0,
  }
  try {
    const result = await json<Result>(base + '/' + exam.id + '/analysis')
    if (!current()) return
    canReview.value = result.status === 'Succeeded'
    if (result.summary) analysisCounts.value = result.summary
  } catch { /* Saved pages and the last known counts remain readable. */ }
  if (!current()) return
  try {
    const query = new URLSearchParams({ studentId: props.studentId, examId: exam.id, page: '1', pageSize: '1' })
    const response = await request('/api/mistake/list?' + query)
    if (!response.ok) return
    const result = await response.json()
    if (current()) hasMistakes.value = result.success && result.data?.length > 0
  } catch { /* A failed mistake lookup must not hide the original. */ }
}
async function refresh() {
  if (editing.value || busy.value) return
  if (selected.value) await readAnalysis()
  else await browser.value?.refresh()
}
onBeforeUnmount(() => {
  draft.value.cancelled = true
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
