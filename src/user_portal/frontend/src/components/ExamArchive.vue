<template>
  <section ref="root" class="ip-page exams" aria-label="考试档案" :aria-busy="busy">
    <template v-if="screen === 'list'">
      <div class="exams-toolbar">
        <div v-if="filterSubjects.length" class="filters" role="group" aria-label="按学科筛选">
          <button v-for="s in subjects.filter(s => !s.id || filterSubjects.includes(s.id))" :key="s.id" type="button" :aria-pressed="subject === s.id" @click="filterBy(s.id)">
            {{ s.name }}
          </button>
        </div>
        <button type="button" class="primary add" @click="begin">
          <svg width="16" height="16" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2.2" stroke-linecap="round" aria-hidden="true"><path d="M12 5v14M5 12h14"/></svg>
          存入试卷
        </button>
      </div>
      <div v-if="!rows.length && !busy && !error" class="empty">
        <span class="empty-icon" aria-hidden="true"><svg width="22" height="22" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.7" stroke-linecap="round" stroke-linejoin="round"><path d="M7 3h7l4 4v14H7z"/><path d="M14 3v4h4M10 12h5M10 16h3"/></svg></span>
        <p class="hint">暂无{{ subject ? subjectName(subject) : '' }}考试档案。</p>
      </div>
      <!-- The first page loads into placeholders shaped like the month rows, so nothing shifts when it arrives. -->
      <SkeletonCard v-if="!rows.length && busy" variant="homework-rows" :count="3" />
      <section v-for="(group, index) in groups" :key="`${group.month}:${index}`" class="month" :aria-label="group.label">
        <h3 class="month-label">{{ group.label }}<span>{{ group.items.length }} 场</span></h3>
        <ul class="month-list">
          <li v-for="exam in group.items" :key="exam.id">
            <button type="button" class="record" @click="open(exam)">
              <span class="day" aria-hidden="true"><b>{{ exam.examDate?.slice(-2) || '—' }}</b><small>{{ exam.examDate ? weekday(exam.examDate) : '待补' }}</small></span>
              <span class="record-main">
                <strong><span v-if="exam.subject" class="record-subject">{{ subjectName(exam.subject) }}</span>{{ exam.title || '未命名试卷' }}</strong>
                <small>{{ exam.pageCount }} 页原卷<i aria-hidden="true">·</i><span :class="{ 'score-pending': exam.score == null }">{{ scoreText(exam) }}</span></small>
              </span>
              <span class="status" :class="exam.analysisJob ? 'status--done' : 'status--todo'">{{ exam.analysisJob ? '已发起分析' : '待分析' }}</span>
              <svg class="chevron" width="16" height="16" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.8" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true"><path d="m9 6 6 6-6 6"/></svg>
            </button>
          </li>
        </ul>
      </section>
      <button v-if="more" type="button" class="more" :disabled="busy" @click="list(page + 1)">查看更多考试</button>
    </template>
    <template v-else-if="screen === 'create' || screen === 'edit'">
      <button type="button" class="back" :aria-label="editing ? '取消编辑' : '返回考试档案'" :disabled="busy" @click="back">
        <svg width="16" height="16" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true"><path d="m15 6-6 6 6 6"/></svg>
        {{ editing ? '取消编辑' : '考试档案' }}
      </button>
      <h2>{{ editing ? '编辑考试资料' : '存入试卷' }}</h2>
      <form class="sheet" @submit.prevent="editing ? saveDetails() : save()" @input="onFormInput">
        <fieldset :disabled="busy">
          <div v-if="!editing" class="photo-fields">
            <h3>试卷照片<small v-if="photos.length">已添加 {{ photos.length }} 页</small></h3>
            <label class="picker">
              <span class="picker-icon" aria-hidden="true"><svg width="20" height="20" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.9" stroke-linecap="round" stroke-linejoin="round"><path d="M12 16V4M7 9l5-5 5 5"/><path d="M4 16v3a1 1 0 0 0 1 1h14a1 1 0 0 0 1-1v-3"/></svg></span>
              <span class="picker-copy"><strong>{{ photos.length ? '继续添加照片' : '添加试卷照片' }}</strong><small>按页序添加，最多 60 张</small></span>
              <input class="visually-hidden" type="file" accept="image/jpeg,image/png" multiple @change="pick" />
            </label>
            <ol v-if="photos.length" class="photos">
              <li v-for="(photo, i) in photos" :key="photo.url">
                <img :src="photo.url" :alt="'第 ' + (i + 1) + ' 页'" />
                <span class="photo-page">{{ i + 1 }}</span>
                <div class="photo-tools">
                  <button type="button" :aria-label="'第 ' + (i + 1) + ' 页前移'" :disabled="!i" @click="move(i, -1)">
                    <svg width="14" height="14" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2.2" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true"><path d="m15 6-6 6 6 6"/></svg>
                  </button>
                  <button type="button" :aria-label="'第 ' + (i + 1) + ' 页后移'" :disabled="i === photos.length - 1" @click="move(i, 1)">
                    <svg width="14" height="14" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2.2" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true"><path d="m9 6 6 6-6 6"/></svg>
                  </button>
                  <button type="button" class="photo-remove" :aria-label="'移除第 ' + (i + 1) + ' 页'" @click="remove(i)">
                    <svg width="14" height="14" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2.2" stroke-linecap="round" aria-hidden="true"><path d="M6 6l12 12M18 6 6 18"/></svg>
                  </button>
                </div>
              </li>
            </ol>
          </div>
          <details class="optional-fields" :open="editing">
            <summary>{{ editing ? '考试资料' : '补充考试资料（选填）' }}</summary>
            <div class="fields">
              <label>考试名称<input v-model.trim="title" maxlength="100" placeholder="例如：十二月月考" /></label>
              <div class="pair">
                <label>学科<select v-model="examSubject" aria-label="学科">
                  <option :value="null">未填写</option>
                  <option v-for="s in subjects.slice(1)" :key="s.id" :value="s.id">{{ s.name }}</option>
                </select></label>
                <label>考试日期<input v-model="date" type="date" :data-empty="!date || undefined" /></label>
              </div>
              <div class="pair">
                <label>实得分<input v-model="score" type="number" step="any" min="0" placeholder="选填" /></label>
                <label>满分<input v-model="maxScore" type="number" step="any" min="0" placeholder="选填" /></label>
              </div>
            </div>
          </details>
          <button class="primary" :disabled="!editing && !photos.length">
            {{ busy ? uploadStatus || '正在保存…' : editing ? '保存资料' : '保存到考试档案' }}
          </button>
        </fieldset>
      </form>
    </template>
    <template v-else-if="selected">
      <button type="button" class="back" aria-label="返回考试档案" :disabled="busy" @click="back">
        <svg width="16" height="16" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true"><path d="m15 6-6 6 6 6"/></svg>
        考试档案
      </button>
      <header class="detail-head">
        <h2><span v-if="selected.subject" class="record-subject">{{ subjectName(selected.subject) }}</span>{{ selected.title || '未命名试卷' }}</h2>
        <p class="hint">{{ selected.examDate || '考试日期待补' }} · {{ selected.pageCount }} 页原卷</p>
      </header>
      <div class="score">
        <span class="score-copy"
          ><small>卷面成绩</small><strong :class="{ 'score-pending': selected.score == null }">{{ scoreText(selected) }}</strong></span
        >
        <button type="button" :disabled="busy" @click="editDetails">编辑考试资料</button>
      </div>
      <div class="viewer">
        <h3>原卷</h3>
        <button v-if="imageUrl" type="button" class="original" aria-label="放大原卷" @click="openOriginal">
          <img :src="imageUrl" :alt="'原卷第 ' + position + ' 页'" />
        </button>
        <button v-else-if="imageError" type="button" class="original original--state" @click="loadImage">本页读取失败，点击重新加载</button>
        <p v-else class="original original--state hint">正在读取原卷…</p>
        <div class="pager">
          <button type="button" :disabled="position === 1" @click="turn(-1)">上一页</button
          ><span>{{ position }} / {{ selected.pageCount }}</span>
          <button type="button" :disabled="position === selected.pageCount" @click="turn(1)">下一页</button>
        </div>
      </div>
      <ImagePreview v-if="originalUrl" v-model:visible="zoom" :image-urls="[originalUrl]" :initial-index="0" />
      <div class="analysis">
        <div class="analysis-copy">
          <h3>错题分析</h3>
          <p role="status">{{ analysisText || '分析这份试卷后，判错的题会进入上传记录，核对后收录到错题本。' }}</p>
        </div>
        <button
          v-if="!selected.analysisJob || analysisState === 'waiting'"
          type="button"
          class="primary"
          :disabled="busy"
          @click="analyze"
        >
          开始分析错题
        </button>
        <button
          v-else-if="analysisState === 'ready' || analysisState === 'failed'"
          type="button"
          class="primary"
          @click="emit('review', selected.analysisJob)"
        >
          查看上传记录详情
        </button>
        <button v-else-if="analysisState !== 'closed'" type="button" :disabled="busy" @click="readAnalysis">刷新分析状态</button>
      </div>
      <button v-if="selected.analysisJob" type="button" :aria-expanded="showMistakes" @click="showMistakes = !showMistakes">
        {{ showMistakes ? '收起本卷错题' : '查看本卷错题' }}
      </button>
      <RecordList v-if="showMistakes" :key="selected.id" :exam-id="selected.id" category="mistake"
        embedded compact-empty @open-exam="openById" />
    </template>
    <p v-if="error" class="ip-alert" role="alert">{{ error }} <button v-if="screen === 'list'" type="button" @click="refresh">重试</button></p>
    <p v-if="busy && screen === 'list' && rows.length" class="hint loading" role="status">正在读取考试档案…</p>
    <ConfirmDialog
      :visible="!!pendingSource"
      title="离开当前编辑并查看来源试卷？"
      description="未保存的内容将丢失。"
      confirm-text="离开"
      managed-focus
      @confirm="confirmLeave"
      @cancel="pendingSource = null"
    />
  </section>
</template>


<script setup lang="ts">
import { computed, nextTick, onBeforeMount, onBeforeUnmount, ref } from 'vue'
import { worksheetPageUploader } from '@shared/composables/worksheetPages'
import RecordList from './RecordList.vue'
import ImagePreview from '@shared/components/data/ImagePreview.vue'
import SkeletonCard from '@shared/components/common/SkeletonCard.vue'
import ConfirmDialog from '@shared/components/common/ConfirmDialog.vue'

interface Exam {
  id: string
  title: string | null
  subject: number | null
  examDate: string | null
  score: number | null
  maxScore: number | null
  pageCount: number
  analysisJob: string | null
  resultTotal?: number | null
  resultIncorrect?: number | null
  resultUncertain?: number | null
}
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
const subjects = ['全部', '语文', '数学', '英语', '物理', '化学', '生物', '历史', '地理', '政治'].map(
  (name, id) => ({ name, id }),
)
const base = '/api/students/' + encodeURIComponent(props.studentId) + '/exams'
const life = new AbortController()
const filterSubjects = ref<number[]>([])
const screen = ref<'list' | 'create' | 'edit' | 'detail'>('list'),
  rows = ref<Exam[]>([]),
  selected = ref<Exam | null>(null)
const page = ref(1),
  more = ref(false),
  subject = ref(0),
  busy = ref(false),
  error = ref('')
const title = ref(''),
  examSubject = ref<number | null>(null),
  date = ref(''),
  score = ref<number | string>(''),
  maxScore = ref<number | string>('')
const uploadPages = worksheetPageUploader()
const uploadStatus = ref('')
const root = ref<HTMLElement | null>(null)
// List, form and detail share one scroll area; each screen opens from its top.
function showTop() {
  void nextTick(() => {
    const view = root.value?.closest('.portal-view')
    if (!view || !root.value) return
    const top = root.value.getBoundingClientRect().top - view.getBoundingClientRect().top + view.scrollTop
    view.scrollTop = Math.max(0, Math.min(view.scrollTop, top - 24))
  })
}
const photos = ref<{ file: File; url: string }[]>([]),
  admissionId = ref('')
const editing = computed(() => screen.value === 'edit')
const imageUrl = ref(''),
  originalUrl = ref(''),
  loadingOriginal = ref(false),
  imageError = ref(false),
  position = ref(1),
  zoom = ref(false)
const analysisState = ref(''),
  analysisText = ref('')
let generation = 0,
  imageGeneration = 0
let analysisTimer: ReturnType<typeof setTimeout> | undefined
let analysisRequest = 0
const subjectName = (id: number) => subjects[id]?.name || '未知学科'
const weekdays = ['周日', '周一', '周二', '周三', '周四', '周五', '周六']
// Date-only strings parse as UTC, so read the parts to keep the learner's calendar day.
const weekday = (date: string) => {
  const [y, m, d] = date.split('-').map(Number)
  return y && m && d ? weekdays[new Date(y, m - 1, d).getDay()] : ''
}
// Consecutive exams of one month share a card; the server order decides the sequence.
const groups = computed(() => {
  const months: { month: string; label: string; items: Exam[] }[] = []
  for (const exam of rows.value) {
    const month = exam.examDate?.slice(0, 7) || ''
    let group = months[months.length - 1]
    if (group?.month !== month) {
      group = { month, label: month ? `${month.slice(0, 4)} 年 ${Number(month.slice(5, 7))} 月` : '考试日期待补', items: [] }
      months.push(group)
    }
    group.items.push(exam)
  }
  return months
})
function scoreText(e: Exam) {
  if (e.score == null) return e.maxScore == null ? '成绩待补' : '满分 ' + e.maxScore + ' 分'
  return e.maxScore == null ? e.score + ' 分' : e.score + ' / ' + e.maxScore + ' 分'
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
async function list(next = 1) {
  const token = ++generation
  busy.value = true
  error.value = ''
  try {
    const data = await json<{ items: Exam[]; subjects: number[]; hasMore: boolean }>(
      base + '?page=' + next + (subject.value ? '&subject=' + subject.value : ''),
    )
    if (token !== generation) return
    if (subject.value && !data.subjects.includes(subject.value)) {
      filterBy(0)
      return
    }
    filterSubjects.value = data.subjects
    rows.value = next === 1 ? data.items : [...rows.value, ...data.items]
    page.value = next
    more.value = data.hasMore
  } catch (e) {
    if (token === generation) error.value = failed(e)
  } finally {
    if (token === generation) busy.value = false
  }
}
function filterBy(id: number) {
  subject.value = id
  rows.value = []
  more.value = false
  void list()
}
function releasePhotos() {
  for (const p of photos.value) URL.revokeObjectURL(p.url)
  photos.value = []
}
function clearImage() {
  imageGeneration++
  if (imageUrl.value) URL.revokeObjectURL(imageUrl.value)
  if (originalUrl.value) URL.revokeObjectURL(originalUrl.value)
  originalUrl.value = ''
  loadingOriginal.value = false
  imageUrl.value = ''
  zoom.value = false
}
function begin() {
  generation++
  busy.value = false
  releasePhotos()
  screen.value = 'create'
  title.value = ''
  examSubject.value = null
  date.value = ''
  score.value = ''
  maxScore.value = ''
  admissionId.value = newId()
  error.value = ''
  emit('draft', true)
  showTop()
}
function pick(event: Event) {
  const input = event.target as HTMLInputElement,
    files = Array.from(input.files || [])
  input.value = ''
  if (
    files.length + photos.value.length > 60 ||
    files.some((f) => !['image/jpeg', 'image/png'].includes(f.type) || !f.size)
  ) {
    error.value = '请选择最多 60 张 JPG 或 PNG。'
    return
  }
  for (const file of files) photos.value.push({ file, url: URL.createObjectURL(file) })
  admissionId.value = newId()
  error.value = ''
}
function move(i: number, delta: number) {
  const [photo] = photos.value.splice(i, 1)
  if (photo) photos.value.splice(i + delta, 0, photo)
  admissionId.value = newId()
}
function remove(i: number) {
  const [p] = photos.value.splice(i, 1)
  if (p) URL.revokeObjectURL(p.url)
  admissionId.value = newId()
}
function onFormInput() {
  if (!editing.value) admissionId.value = newId()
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
  if (busy.value || !photos.value.length || !scoresValid()) return
  busy.value = true
  error.value = ''
  try {
    const path = base + '/' + admissionId.value
    const pages = await uploadPages(props.studentId, photos.value.map(photo => photo.file),
      request, undefined, message => { uploadStatus.value = message })
    await json(path, { method: 'PUT', headers: { 'Content-Type': 'application/json' },
      body: JSON.stringify({ ...formDetails(), pages }) })
    const exam = await json<Exam>(path)
    releasePhotos()
    open(exam)
  } catch (e) {
    error.value = failed(e)
  } finally {
    uploadStatus.value = ''
    busy.value = false
  }
}
function back() {
  if (editing.value && selected.value) {
    finishEdit()
    return
  }
  clearTimeout(analysisTimer)
  releasePhotos()
  clearImage()
  emit('draft', false)
  selected.value = null
  screen.value = 'list'
  showTop()
  void list()
}
const showMistakes = ref(false)
// Leaving an unsaved form for a source paper asks in the portal's own dialog first.
const pendingSource = ref<string | null>(null)
function openById(id: string): Promise<void> {
  const leavingForm = screen.value === 'create' || editing.value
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
  try {
    const exam = await json<Exam>(base + '/' + encodeURIComponent(id))
    if (token !== generation) return
    if (leavingForm) releasePhotos()
    open(exam)
  } catch (e) {
    if (token === generation) error.value = failed(e)
  } finally {
    if (token === generation) busy.value = false
  }
}
function open(exam: Exam) {
  showMistakes.value = false
  emit('draft', false)
  generation++
  busy.value = false
  selected.value = exam
  screen.value = 'detail'
  position.value = 1
  error.value = ''
  analysisState.value = ''
  analysisText.value = ''
  showTop()
  void loadImage()
  if (exam.analysisJob) void readAnalysis()
}
async function loadImage() {
  const exam = selected.value
  if (!exam) return
  clearImage()
  imageError.value = false
  const token = imageGeneration
  try {
    const res = await request(base + '/' + exam.id + '/pages/' + position.value + '?size=medium')
    if (!res.ok) throw new Error()
    const blob = await res.blob()
    if (token === imageGeneration) imageUrl.value = URL.createObjectURL(blob)
  } catch {
    if (token === imageGeneration) imageError.value = true
  }
}
async function openOriginal() {
  const exam = selected.value
  if (!exam || loadingOriginal.value) return
  const token = imageGeneration
  loadingOriginal.value = true
  try {
    if (!originalUrl.value) {
      const response = await request(base + '/' + exam.id + '/pages/' + position.value)
      if (!response.ok) throw new Error()
      const blob = await response.blob()
      if (token !== imageGeneration) return
      originalUrl.value = URL.createObjectURL(blob)
    }
    zoom.value = true
  } catch {
    if (token === imageGeneration) error.value = '原卷加载失败，请重试。'
  } finally {
    if (token === imageGeneration) loadingOriginal.value = false
  }
}
function turn(delta: number) {
  position.value += delta
  void loadImage()
}
function editDetails() {
  const exam = selected.value
  if (!exam) return
  title.value = exam.title ?? ''
  examSubject.value = exam.subject
  date.value = exam.examDate ?? ''
  score.value = exam.score ?? ''
  maxScore.value = exam.maxScore ?? ''
  emit('draft', true)
  screen.value = 'edit'
  error.value = ''
  showTop()
}
function finishEdit() {
  emit('draft', false)
  screen.value = 'detail'
  error.value = ''
  showTop()
}
async function saveDetails() {
  const exam = selected.value
  if (!exam || busy.value || !scoresValid()) return
  busy.value = true
  error.value = ''
  const details = formDetails()
  try {
    await json(base + '/' + exam.id + '/details', {
      method: 'PUT', headers: { 'Content-Type': 'application/json' }, body: JSON.stringify(details),
    })
    Object.assign(exam, details)
    finishEdit()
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
    if (result.status === 'Closed') {
      analysisState.value = 'closed'
      const saved = exam.resultTotal == null ? '' :
        `上次分析：识别 ${exam.resultTotal} 题 · 判错 ${exam.resultIncorrect} 题 · 待核实 ${exam.resultUncertain} 题。`
      analysisText.value = saved + (result.reviewed === true ? '本卷已核对。' :
        result.reviewed === false ? '任务在核对完成前已移除。' : '上传记录已结束或已移除。')
      return
    }
    if (result.status === 'AwaitingStart' || result.status === 'Staging') {
      analysisState.value = 'waiting'
      analysisText.value = '等待开始分析'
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
  if (screen.value === 'list') await list()
  else if (screen.value === 'detail') await readAnalysis()
}
onBeforeMount(() => void list())
onBeforeUnmount(() => {
  clearTimeout(analysisTimer)
  life.abort()
  generation++
  clearImage()
  releasePhotos()
})
defineExpose({ refresh, openById })
</script>

<style scoped>
/* The archive follows the portal's card language: grouped month lists, chip filters,
   a paper picker for photos and quiet secondary buttons around one primary action. */
.exams {
  gap: 16px;
  color: var(--color-text-primary);
}
.exams button {
  font: inherit;
  cursor: pointer;
}
.exams button:disabled {
  opacity: 0.5;
  cursor: default;
}
.exams button:focus-visible,
.picker:focus-within {
  outline: 2px solid var(--color-brand);
  outline-offset: 2px;
}
.exams h2 {
  margin: 0;
  font: 600 22px/1.3 var(--font-display);
  letter-spacing: 0.02em;
}
.exams h3 {
  margin: 0;
  display: flex;
  align-items: baseline;
  gap: 8px;
  font: 600 15px/1.4 var(--font-display);
}
.exams h3 small {
  font: 400 12px/1.4 var(--font-sans);
  color: var(--color-text-muted);
}
.hint {
  margin: 0;
  color: var(--color-text-tertiary);
  font-size: 13px;
}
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

/* Buttons */
.exams .primary,
.more,
.pager button,
.score > button,
.analysis > button,
.original--state {
  min-height: 40px;
  padding: 0 16px;
  border: 1px solid var(--color-border);
  border-radius: var(--radius-full);
  background: var(--color-surface-elevated);
  color: var(--color-text-secondary);
  font-size: 14px;
  transition: background-color 0.2s var(--ease-out-quart), border-color 0.2s var(--ease-out-quart);
}
.more:hover:not(:disabled),
.pager button:hover:not(:disabled),
.score > button:hover:not(:disabled),
.analysis > button:hover:not(:disabled) {
  border-color: var(--color-border-hover);
  color: var(--color-text-primary);
}
.exams .primary {
  display: inline-flex;
  align-items: center;
  justify-content: center;
  gap: 6px;
  min-height: 44px;
  border-color: var(--color-brand);
  background: var(--color-brand);
  color: var(--paper-high);
  font-weight: 600;
  letter-spacing: 0.04em;
  box-shadow: 0 8px 18px -12px color-mix(in srgb, var(--color-brand) 80%, transparent);
}
.exams .primary:hover:not(:disabled) {
  background: var(--color-brand-light);
  border-color: var(--color-brand-light);
}
.back {
  justify-self: start;
  align-self: flex-start;
  display: inline-flex;
  align-items: center;
  gap: 2px;
  min-height: 36px;
  margin: -4px 0 -6px -6px;
  padding: 0 10px 0 4px;
  border: 0;
  border-radius: var(--radius-full);
  background: transparent;
  color: var(--color-text-tertiary);
  font-size: 14px;
}
.back:hover:not(:disabled) {
  background: var(--color-surface-subtle);
  color: var(--color-text-primary);
}

/* List */
.exams-toolbar {
  display: flex;
  flex-wrap: wrap;
  align-items: center;
  justify-content: space-between;
  gap: 12px;
}
.exams-toolbar .add {
  /* Stays at the end of the row before the subject filters load, instead of jumping across when they do. */
  margin-left: auto;
  padding: 0 20px;
}
.filters {
  display: flex;
  flex-wrap: wrap;
  gap: 8px;
}
.filters button {
  min-height: 34px;
  padding: 0 14px;
  border: 1px solid var(--color-border);
  border-radius: var(--radius-full);
  background: var(--color-surface-elevated);
  color: var(--color-text-secondary);
  font-size: 13px;
}
.filters [aria-pressed='true'] {
  border-color: var(--color-brand);
  background: var(--color-brand);
  color: var(--paper-high);
  font-weight: 600;
}
.month {
  display: grid;
  gap: 8px;
}
.month-label {
  padding: 0 4px;
  font: 600 13px/1.4 var(--font-sans) !important;
  letter-spacing: 0.06em;
  color: var(--color-text-secondary);
}
.month-label span {
  font-weight: 400;
  color: var(--color-text-muted);
  letter-spacing: 0;
}
.month-list {
  margin: 0;
  padding: 0;
  list-style: none;
  overflow: hidden;
  border: 1px solid var(--color-border);
  border-radius: var(--radius-lg);
  background: var(--color-surface-elevated);
  box-shadow: var(--shadow-rest);
}
.month-list li + li {
  border-top: 1px solid var(--color-border-subtle);
}
.exams .record {
  width: 100%;
  display: grid;
  grid-template-columns: 46px minmax(0, 1fr) auto 16px;
  align-items: center;
  gap: 14px;
  padding: 14px 16px;
  border: 0;
  background: transparent;
  color: inherit;
  text-align: left;
  transition: background-color 0.2s var(--ease-out-quart);
}
.exams .record:hover {
  background: color-mix(in srgb, var(--color-surface-subtle) 60%, transparent);
}
.day {
  display: grid;
  justify-items: center;
  padding: 6px 0 5px;
  border: 1px solid var(--color-border);
  border-top: 3px solid var(--color-brand);
  border-radius: 8px;
  background: var(--paper-high);
  line-height: 1;
}
.day b {
  font: 600 20px/1 var(--font-display);
  font-variant-numeric: lining-nums tabular-nums;
}
.day small {
  margin-top: 4px;
  font-size: 10px;
  color: var(--color-text-muted);
}
.record-main {
  display: grid;
  gap: 4px;
  min-width: 0;
}
.record-main strong {
  overflow: hidden;
  text-overflow: ellipsis;
  white-space: nowrap;
  font: 600 15px/1.4 var(--font-display);
}
.record-subject {
  margin-right: 8px;
  color: var(--color-brand);
}
.record-main small {
  color: var(--color-text-tertiary);
  font-size: 12.5px;
}
.record-main i {
  margin: 0 6px;
  font-style: normal;
  color: var(--color-text-muted);
}
.score-pending {
  color: var(--color-accent-yellow);
}
.status {
  padding: 3px 9px;
  border-radius: var(--radius-full);
  font-size: 12px;
  font-weight: 500;
  white-space: nowrap;
}
.status--done {
  background: var(--color-accent-green-bg);
  color: var(--color-accent-green);
}
.status--todo {
  background: var(--color-surface-subtle);
  color: var(--color-text-tertiary);
}
.chevron {
  color: var(--color-text-muted);
}
.more {
  justify-self: center;
  align-self: center;
}
.empty {
  display: grid;
  justify-items: center;
  gap: 10px;
  padding: 36px 16px;
  border: 1px dashed var(--color-border);
  border-radius: var(--radius-lg);
  background: color-mix(in srgb, var(--color-surface-elevated) 60%, transparent);
}
.empty-icon {
  display: grid;
  place-items: center;
  width: 44px;
  height: 44px;
  border-radius: 50%;
  background: var(--color-surface-subtle);
  color: var(--color-text-tertiary);
}
.loading {
  text-align: center;
}

/* Create */
.sheet {
  padding: 20px;
  border: 1px solid var(--color-border);
  border-radius: var(--radius-lg);
  background: var(--color-surface-elevated);
  box-shadow: var(--shadow-rest);
}
fieldset {
  display: grid;
  gap: 18px;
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
}
fieldset input:focus,
fieldset select:focus {
  outline: none;
  border-color: var(--color-brand);
  box-shadow: 0 0 0 3px color-mix(in srgb, var(--color-brand) 16%, transparent);
}
.pair {
  display: grid;
  grid-template-columns: repeat(2, minmax(0, 1fr));
  gap: 12px;
}
.photo-fields,
.fields {
  display: grid;
  gap: 12px;
}
.optional-fields summary {
  cursor: pointer;
  color: var(--color-text-secondary);
}
.optional-fields[open] summary {
  margin-bottom: 12px;
}
.optional-fields {
  padding-top: 16px;
  border-top: 1px solid var(--color-border-subtle);
}
.picker {
  position: relative;
  display: flex !important;
  align-items: center;
  gap: 14px !important;
  padding: 16px;
  border: 1.5px dashed color-mix(in srgb, var(--color-brand) 40%, var(--color-border));
  border-radius: var(--radius-md);
  background: color-mix(in srgb, var(--role-accent-soft) 55%, transparent);
  cursor: pointer;
  transition: border-color 0.2s var(--ease-out-quart), background-color 0.2s var(--ease-out-quart);
}
.picker:hover {
  border-color: var(--color-brand);
  background: var(--role-accent-soft);
}
.picker-icon {
  display: grid;
  place-items: center;
  flex: none;
  width: 42px;
  height: 42px;
  border-radius: 12px;
  background: var(--color-brand);
  color: var(--paper-high);
}
.picker-copy {
  display: grid;
  gap: 3px;
}
.picker-copy strong {
  font-size: 15px;
  color: var(--color-brand);
}
.picker-copy small {
  font-size: 12.5px;
  font-weight: 400;
  color: var(--color-text-tertiary);
}
.photos {
  display: grid;
  grid-template-columns: repeat(auto-fill, minmax(96px, 1fr));
  gap: 10px;
  margin: 0;
  padding: 0;
  list-style: none;
}
.photos li {
  position: relative;
  display: grid;
  gap: 6px;
  padding: 6px;
  border: 1px solid var(--color-border);
  border-radius: var(--radius-md);
  background: var(--paper-high);
}
.photos img {
  width: 100%;
  aspect-ratio: 3 / 4;
  object-fit: contain;
  border-radius: 6px;
  background: var(--color-surface-subtle);
}
.photo-page {
  position: absolute;
  top: 10px;
  left: 10px;
  min-width: 22px;
  height: 22px;
  padding: 0 6px;
  border-radius: var(--radius-full);
  background: color-mix(in srgb, var(--ink) 78%, transparent);
  color: var(--paper-high);
  font: 600 11px/22px var(--font-sans);
  text-align: center;
}
.photo-tools {
  display: flex;
  justify-content: space-between;
}
.photo-tools button {
  display: grid;
  place-items: center;
  width: 28px;
  height: 28px;
  padding: 0;
  border: 0;
  border-radius: 50%;
  background: transparent;
  color: var(--color-text-tertiary);
}
.photo-tools button:hover:not(:disabled) {
  background: var(--color-surface-subtle);
  color: var(--color-text-primary);
}
.photo-tools .photo-remove:hover:not(:disabled) {
  background: var(--color-accent-red-bg);
  color: var(--color-accent-red);
}

/* Detail */
.detail-head {
  display: grid;
  gap: 4px;
}
.detail-head .record-subject {
  margin-right: 10px;
}
.score {
  display: flex;
  flex-wrap: wrap;
  align-items: center;
  justify-content: space-between;
  gap: 12px;
  padding: 16px 18px;
  border: 1px solid var(--color-border);
  border-radius: var(--radius-lg);
  background: var(--color-surface-elevated);
  box-shadow: var(--shadow-rest);
}
.score-copy {
  display: grid;
  gap: 2px;
}
.score-copy small {
  font-size: 12px;
  color: var(--color-text-tertiary);
}
.score-copy strong {
  font: 600 22px/1.3 var(--font-display);
  font-variant-numeric: lining-nums tabular-nums;
}
.viewer {
  display: grid;
  gap: 10px;
}
.exams .original {
  display: grid;
  place-items: center;
  padding: 14px;
  border: 1px solid var(--color-border);
  border-radius: var(--radius-lg);
  background: var(--color-surface-subtle);
  cursor: zoom-in;
}
.original img {
  display: block;
  width: 100%;
  max-height: 60vh;
  object-fit: contain;
  border-radius: 4px;
  box-shadow: 0 10px 24px -18px rgba(24, 34, 28, 0.5);
}
.exams .original--state {
  min-height: 160px;
  border-radius: var(--radius-lg);
  cursor: default;
}
button.original--state {
  cursor: pointer;
}
.pager {
  display: grid;
  grid-template-columns: 1fr auto 1fr;
  align-items: center;
  gap: 12px;
}
.pager button:first-child {
  justify-self: start;
}
.pager button:last-child {
  justify-self: end;
}
.pager span {
  font-size: 13px;
  font-variant-numeric: tabular-nums;
  color: var(--color-text-tertiary);
}
.analysis {
  display: grid;
  gap: 14px;
  padding: 18px;
  border: 1px solid var(--color-border);
  border-radius: var(--radius-lg);
  background: var(--color-surface-elevated);
  box-shadow: var(--shadow-rest);
}
.analysis-copy {
  display: grid;
  gap: 4px;
}
.analysis-copy p {
  margin: 0;
  font-size: 14px;
  color: var(--color-text-secondary);
}

@media (min-width: 760px) {
  .analysis {
    grid-template-columns: minmax(0, 1fr) auto;
    align-items: center;
  }
  .sheet {
    padding: 24px 28px;
  }
}
@media (max-width: 600px) {
  .exams-toolbar .add {
    order: -1;
    width: 100%;
  }
  .exams .record {
    grid-template-columns: 44px minmax(0, 1fr) auto;
    gap: 12px;
    padding: 13px 14px;
  }
  .chevron {
    display: none;
  }
  .sheet {
    padding: 16px;
  }
}
@media (prefers-reduced-motion: reduce) {
  .exams button,
  .exams .record,
  .picker {
    transition: none;
  }
}
</style>
