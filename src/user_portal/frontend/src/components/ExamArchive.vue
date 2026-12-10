<template>
  <section class="ip-page exams" aria-label="考试档案" :aria-busy="busy">
    <template v-if="screen === 'list'">
      <button class="primary" @click="begin">＋　存入试卷</button>
      <div v-if="filterSubjects.length" class="filters" aria-label="按学科筛选">
        <button v-for="s in subjects.filter(s => !s.id || filterSubjects.includes(s.id))" :key="s.id" :aria-pressed="subject === s.id" @click="filterBy(s.id)">
          {{ s.name }}
        </button>
      </div>
      <p v-if="!rows.length && !busy && !error" class="hint">
        暂无{{ subject ? subjectName(subject) : '' }}考试档案。
      </p>
      <div v-for="(exam, i) in rows" :key="exam.id">
        <h3 v-if="exam.examDate.slice(0, 7) !== rows[i - 1]?.examDate.slice(0, 7)">
          {{ exam.examDate.slice(0, 7).replace('-', ' 年 ') }} 月
        </h3>
        <button class="record" @click="open(exam)">
          <span class="day">{{ exam.examDate.slice(-2) }}</span>
          <span
            ><strong>{{ subjectName(exam.subject) }} · {{ exam.title }}</strong>
            <small>{{ exam.pageCount }} 页原卷 · {{ scoreText(exam) }}</small>
            <small>{{ exam.analysisJob ? '已关联错题分析' : '待分析' }}</small></span
          ><span>›</span>
        </button>
      </div>
      <button v-if="more" :disabled="busy" @click="list(page + 1)">查看更多考试</button>
    </template>
    <template v-else-if="screen === 'create'">
      <button class="back" :disabled="busy" @click="back">‹　考试档案</button>
      <h2>存入试卷</h2>
      <form @submit.prevent="save" @input="admissionId = newId()">
        <fieldset :disabled="busy">
          <label
            >考试名称<input v-model.trim="title" required maxlength="100" placeholder="例如：十二月月考"
          /></label>
          <div class="pair">
            <label
              >学科<select v-model.number="examSubject">
                <option v-for="s in subjects.slice(1)" :key="s.id" :value="s.id">{{ s.name }}</option>
              </select></label
            >
            <label>考试日期<input v-model="date" type="date" required /></label>
          </div>
          <h3>试卷照片</h3>
          <label class="picker"
            >＋ 添加照片<input type="file" accept="image/jpeg,image/png" multiple @change="pick"
          /></label>
          <p class="hint">按页序添加，最多 60 张，每张不超过 15 MiB。</p>
          <ol v-if="photos.length" class="photos">
            <li v-for="(photo, i) in photos" :key="photo.url">
              <img :src="photo.url" :alt="'第 ' + (i + 1) + ' 页'" />
              <small>第 {{ i + 1 }} 页</small>
              <div>
                <button
                  type="button"
                  :aria-label="'第 ' + (i + 1) + ' 页前移'"
                  :disabled="!i"
                  @click="move(i, -1)"
                >
                  ‹
                </button>
                <button
                  type="button"
                  :aria-label="'第 ' + (i + 1) + ' 页后移'"
                  :disabled="i === photos.length - 1"
                  @click="move(i, 1)"
                >
                  ›
                </button>
                <button type="button" :aria-label="'移除第 ' + (i + 1) + ' 页'" @click="remove(i)">×</button>
              </div>
            </li>
          </ol>
          <h3>卷面成绩 <small>（可后补）</small></h3>
          <div class="pair">
            <label>实得分<input v-model="score" type="number" step="any" min="0" placeholder="选填" /></label>
            <label>满分<input v-model="maxScore" type="number" step="any" min="0" placeholder="选填" /></label>
          </div>
          <button class="primary" :disabled="!photos.length">{{ busy ? '正在保存…' : '保存到考试档案' }}</button>
        </fieldset>
      </form>
    </template>
    <template v-else-if="selected">
      <button class="back" :disabled="busy" @click="back">‹　考试档案</button>
      <h2>{{ subjectName(selected.subject) }} · {{ selected.title }}</h2>
      <p class="hint">{{ selected.examDate }} · {{ selected.pageCount }} 页原卷</p>
      <div class="score">
        <span
          >卷面成绩　<strong>{{ scoreText(selected) }}</strong></span
        >
        <button :disabled="busy" @click="toggleScore">{{ editing ? '取消' : '编辑成绩' }}</button>
      </div>
      <form v-if="editing" @submit.prevent="saveScore">
        <fieldset :disabled="busy">
          <div class="pair">
            <label>实得分<input v-model="score" type="number" step="any" min="0" /></label>
            <label>满分<input v-model="maxScore" type="number" step="any" min="0" /></label>
          </div>
          <button>保存成绩</button>
        </fieldset>
      </form>
      <h3>原卷</h3>
      <button v-if="imageUrl" class="original" aria-label="放大原卷" @click="zoom = true">
        <img :src="imageUrl" :alt="'原卷第 ' + position + ' 页'" />
      </button>
      <button v-else-if="imageError" @click="loadImage">重新加载本页</button>
      <p v-else class="hint">正在读取原卷…</p>
      <div class="pager">
        <button :disabled="position === 1" @click="turn(-1)">上一页</button
        ><span>{{ position }} / {{ selected.pageCount }}</span>
        <button :disabled="position === selected.pageCount" @click="turn(1)">下一页</button>
      </div>
      <ImagePreview v-if="imageUrl" v-model:visible="zoom" :image-urls="[imageUrl]" :initial-index="0" />
      <div class="analysis">
        <p v-if="analysisText" role="status">{{ analysisText }}</p>
        <button
          v-if="!selected.analysisJob || analysisState === 'waiting'"
          class="primary"
          :disabled="busy"
          @click="analyze"
        >
          开始分析错题
        </button>
        <button
          v-else-if="analysisState === 'ready' || analysisState === 'failed'"
          class="primary"
          @click="emit('review', selected.analysisJob)"
        >
          查看上传记录详情
        </button>
        <button v-else-if="analysisState !== 'closed'" :disabled="busy" @click="readAnalysis">刷新分析状态</button>
      </div>
    </template>
    <p v-if="error" class="error" role="alert">
      {{ error }} <button v-if="screen === 'list'" @click="refresh">重试</button>
    </p>
    <p v-if="busy && screen === 'list'" class="hint" role="status">正在读取考试档案…</p>
  </section>
</template>

<script setup lang="ts">
import { onBeforeUnmount, onMounted, ref } from 'vue'
import { worksheetPageUploader } from '@shared/composables/worksheetPages'
import ImagePreview from '@shared/components/data/ImagePreview.vue'

interface Exam {
  id: string
  title: string
  subject: number
  examDate: string
  score: number | null
  maxScore: number | null
  pageCount: number
  analysisJob: string | null
  resultTotal?: number | null
  resultIncorrect?: number | null
  resultUncertain?: number | null
}
interface Result {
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
const screen = ref<'list' | 'create' | 'detail'>('list'),
  rows = ref<Exam[]>([]),
  selected = ref<Exam | null>(null)
const page = ref(1),
  more = ref(false),
  subject = ref(0),
  busy = ref(false),
  error = ref('')
const title = ref(''),
  examSubject = ref(2),
  date = ref(''),
  score = ref<number | string>(''),
  maxScore = ref<number | string>('')
const uploadPages = worksheetPageUploader()
const photos = ref<{ file: File; url: string }[]>([]),
  admissionId = ref(''),
  editing = ref(false)
const imageUrl = ref(''),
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
const scoreText = (e: Exam) => (e.score == null ? '成绩待补' : e.score + ' / ' + e.maxScore + ' 分')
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
  imageUrl.value = ''
  zoom.value = false
}
function begin() {
  generation++
  busy.value = false
  releasePhotos()
  screen.value = 'create'
  title.value = ''
  examSubject.value = subject.value || 2
  const local = new Date()
  local.setMinutes(local.getMinutes() - local.getTimezoneOffset())
  date.value = local.toISOString().slice(0, 10)
  score.value = ''
  maxScore.value = ''
  admissionId.value = newId()
  error.value = ''
  emit('draft', true)
}
function pick(event: Event) {
  const input = event.target as HTMLInputElement,
    files = Array.from(input.files || [])
  input.value = ''
  if (
    files.length + photos.value.length > 60 ||
    files.some((f) => !['image/jpeg', 'image/png'].includes(f.type) || !f.size || f.size > 15 * 1024 * 1024)
  ) {
    error.value = '请选择最多 60 张 JPG 或 PNG，每张不超过 15 MiB。'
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
function scoresValid() {
  return (
    (score.value === '' && maxScore.value === '') ||
    (score.value !== '' &&
      maxScore.value !== '' &&
      +maxScore.value > 0 &&
      +score.value >= 0 &&
      +score.value <= +maxScore.value)
  )
}
async function save() {
  if (busy.value) return
  if (!scoresValid()) {
    error.value = '请同时填写实得分和满分，或都留空。实得分不能超过满分。'
    return
  }
  busy.value = true
  error.value = ''
  try {
    const path = base + '/' + admissionId.value
    const pages = await uploadPages(props.studentId, photos.value.map(photo => photo.file),
      (url, options) => json<{ imageId: string }>(url, options))
    await json(path, { method: 'PUT', headers: { 'Content-Type': 'application/json' },
      body: JSON.stringify({ title: title.value, subject: examSubject.value, examDate: date.value,
        score: score.value === '' ? null : Number(score.value), maxScore: maxScore.value === '' ? null : Number(maxScore.value), pages }) })
    const exam = await json<Exam>(path)
    releasePhotos()
    emit('draft', false)
    open(exam)
  } catch (e) {
    error.value = failed(e)
  } finally {
    busy.value = false
  }
}
function back() {
  clearTimeout(analysisTimer)
  releasePhotos()
  clearImage()
  emit('draft', false)
  selected.value = null
  screen.value = 'list'
  void list()
}
function open(exam: Exam) {
  generation++
  busy.value = false
  selected.value = exam
  screen.value = 'detail'
  editing.value = false
  position.value = 1
  error.value = ''
  analysisState.value = ''
  analysisText.value = ''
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
    const res = await request(base + '/' + exam.id + '/pages/' + position.value)
    if (!res.ok) throw new Error()
    const blob = await res.blob()
    if (token === imageGeneration) imageUrl.value = URL.createObjectURL(blob)
  } catch {
    if (token === imageGeneration) imageError.value = true
  }
}
function turn(delta: number) {
  position.value += delta
  void loadImage()
}
function toggleScore() {
  editing.value = !editing.value
  score.value = selected.value?.score ?? ''
  maxScore.value = selected.value?.maxScore ?? ''
}
async function saveScore() {
  const exam = selected.value
  if (!exam || busy.value) return
  if (!scoresValid()) {
    error.value = '请检查实得分和满分，或都留空。'
    return
  }
  busy.value = true
  error.value = ''
  const body = {
    score: score.value === '' ? null : +score.value,
    maxScore: maxScore.value === '' ? null : +maxScore.value,
  }
  try {
    await json(base + '/' + exam.id + '/score', { method: 'PUT', body: JSON.stringify(body) })
    Object.assign(exam, body)
    editing.value = false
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
      analysisText.value = saved + '上传记录已结束或已移除。已确认的题可在错题本查看。'
      return
    }
    if (result.status === 'AwaitingStart') {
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
onMounted(() => void list())
onBeforeUnmount(() => {
  clearTimeout(analysisTimer)
  life.abort()
  generation++
  clearImage()
  releasePhotos()
})
defineExpose({ refresh })
</script>

<style scoped>
.exams {
  display: grid;
  gap: 12px;
  color: var(--color-text-primary);
}
.exams button,
.picker {
  cursor: pointer;
  border: 1px solid var(--color-border);
  border-radius: 8px;
  background: var(--paper-high);
  color: var(--color-text-primary);
  padding: 8px 12px;
  font: inherit;
}
.exams button:disabled {
  opacity: 0.55;
  cursor: default;
}
.exams .primary {
  background: var(--color-brand);
  color: white;
  font-weight: 600;
  width: 100%;
  padding: 12px;
}
.exams h2,
.exams h3 {
  margin: 0;
  font-family: var(--font-display);
}
.exams small,
.hint {
  color: var(--color-text-muted);
  font-size: 13px;
}
.filters,
.pager,
.score {
  display: flex;
  gap: 8px;
  flex-wrap: wrap;
  align-items: center;
}
.filters button {
  border-radius: 18px;
  font-size: 13px;
  padding: 5px 12px;
}
.filters [aria-pressed='true'] {
  color: var(--color-brand);
  background: var(--role-accent-soft);
  border-color: var(--color-brand);
}
.exams .record {
  width: 100%;
  display: grid;
  grid-template-columns: 42px 1fr auto;
  align-items: center;
  gap: 12px;
  text-align: left;
  background: transparent;
  border: 0;
  border-bottom: 1px solid var(--color-border);
  border-radius: 0;
  padding: 12px 0;
}
.record small,
.photos small {
  display: block;
}
.day {
  border: 1px solid var(--color-border);
  border-top: 3px solid var(--color-brand);
  border-radius: 5px;
  text-align: center;
  font:
    24px/1.5 Georgia,
    serif;
}
.back {
  justify-self: start;
}
.pair {
  display: grid;
  grid-template-columns: repeat(2, minmax(0, 1fr));
  gap: 12px;
}
fieldset {
  display: grid;
  border: 0;
  padding: 0;
  margin: 0;
  gap: 14px;
  min-width: 0;
}
fieldset label {
  display: grid;
  gap: 4px;
  font-size: 14px;
}
fieldset input,
fieldset select {
  min-width: 0;
  width: 100%;
  padding: 10px;
  border: 1px solid var(--color-border);
  border-radius: 8px;
  background: var(--paper-high);
  font: inherit;
}
.picker input {
  border: 0;
}
.photos {
  display: grid;
  grid-template-columns: repeat(auto-fill, minmax(88px, 1fr));
  list-style: none;
  padding: 0;
  gap: 8px;
}
.photos img {
  width: 100%;
  height: 85px;
  object-fit: contain;
  background: var(--role-accent-soft);
}
.photos button {
  padding: 3px 7px;
}
.score,
.pager {
  justify-content: space-between;
}
.score {
  background: var(--role-accent-soft);
  padding: 10px;
  border-radius: 8px;
}
.exams .original {
  background: var(--role-accent-soft);
  padding: 12px;
}
.original img {
  max-height: 50vh;
  width: 100%;
  object-fit: contain;
}
.error {
  color: var(--color-danger, #9e432f);
}
.analysis p {
  margin: 0 0 8px;
}
</style>
