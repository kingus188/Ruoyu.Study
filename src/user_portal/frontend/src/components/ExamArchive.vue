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
              <span class="day" :class="{ 'day--unknown': !exam.examDate }" aria-hidden="true"><b>{{ exam.examDate?.slice(-2) || '—' }}</b><small>{{ exam.examDate ? weekday(exam.examDate) : '待补' }}</small></span>
              <span class="record-main">
                <strong><span v-if="exam.subject" class="subject-tag">{{ subjectName(exam.subject) }}</span>{{ exam.title || '未命名试卷' }}</strong>
                <small>{{ exam.pageCount }} 页原卷<i aria-hidden="true">·</i><span class="analysis-mark" :class="exam.analysisJob ? 'is-done' : 'is-todo'">{{ exam.analysisJob ? '已建任务' : '待分析' }}</span></small>
              </span>
              <span class="record-score" :class="{ 'is-pending': exam.score == null }" :aria-label="'卷面成绩 ' + scoreText(exam)">
                <span class="record-score-figure"><b v-if="exam.score != null">{{ exam.score }}</b><small>{{ scoreParts(exam).rest }}</small></span>
                <span v-if="scoreParts(exam).share != null" class="score-meter" aria-hidden="true"><i :style="{ width: percent(scoreParts(exam).share!) }"></i></span>
              </span>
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
      <header class="form-head">
        <h2>{{ editing ? '编辑考试资料' : '存入试卷' }}</h2>
        <p class="hint">{{ editing ? '改动只更新考试资料，原卷照片保持不变。' : '先按页序添加整份试卷的照片，考试资料可以现在填，也可以稍后补。' }}</p>
      </header>
      <form class="sheet ip-panel" @submit.prevent="editing ? saveDetails() : save()" @input="onFormInput">
        <fieldset :disabled="busy">
          <section v-if="!editing" class="step">
            <h3><span class="step-no" aria-hidden="true">1</span>试卷照片<small v-if="photos.length">已添加 {{ photos.length }} 页</small></h3>
            <label class="picker" :class="{ 'picker--compact': photos.length, 'is-dragging': dragging }"
              @dragover.prevent="dragging = true" @dragleave="dragging = false" @drop.prevent="drop">
              <span class="picker-icon" aria-hidden="true"><svg width="22" height="22" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.8" stroke-linecap="round" stroke-linejoin="round"><path d="M21 15v4a2 2 0 0 1-2 2H5a2 2 0 0 1-2-2v-4M7 8l5-5 5 5M12 3v12"/></svg></span>
              <span class="picker-copy"><strong>{{ photos.length ? '继续添加照片' : '点击添加或拖入试卷照片' }}</strong><small>按页序添加，最多 60 张 · JPG / PNG</small></span>
              <input class="visually-hidden" type="file" accept="image/jpeg,image/png" multiple @change="pick" />
            </label>
            <ol v-if="photos.length" class="photos" aria-label="照片页序">
              <li v-for="(photo, i) in photos" :key="photo.url">
                <button type="button" class="photo-view" :aria-label="'放大查看第 ' + (i + 1) + ' 页'" @click="previewPhoto(i)">
                  <img :src="photo.url" :alt="'第 ' + (i + 1) + ' 页'" />
                  <!-- While saving, every page shows where its own photo is: stored, being sent or waiting. -->
                  <span v-if="uploading && i === upload.page" class="photo-sending" aria-hidden="true">
                    <b>{{ upload.pagePercent }}%</b>
                    <span class="photo-meter"><i :style="{ width: upload.pagePercent + '%' }"></i></span>
                  </span>
                  <span v-else-if="uploading && i < upload.page" class="photo-sent" aria-hidden="true">
                    <svg width="12" height="12" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="3" stroke-linecap="round" stroke-linejoin="round"><path d="M20 6 9 17l-5-5"/></svg>
                  </span>
                </button>
                <span class="photo-page" aria-hidden="true">{{ i + 1 }}</span>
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
            <ImagePreview v-model:visible="photoPreview" :initial-index="photoIndex" :image-urls="photos.map(photo => photo.url)" />
          </section>
          <details class="optional-fields step" :open="editing">
            <summary>
              <span v-if="!editing" class="step-no" aria-hidden="true">2</span>
              <span class="summary-copy"><b>考试资料</b><small>{{ editing ? '名称、学科、日期和分数' : '选填 · 名称、学科、日期和分数，可稍后补' }}</small></span>
              <svg class="summary-chevron" width="16" height="16" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true"><path d="m6 9 6 6 6-6"/></svg>
            </summary>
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
          <div class="form-actions">
            <!-- The progress sits with the save button, where the learner is looking when the save starts. -->
            <div v-if="uploading" class="transfer" role="status">
              <span>{{ uploadStatus || transferText }}</span>
              <progress :value="upload.percent" max="100" aria-label="照片传输进度"></progress>
            </div>
            <p v-if="!editing && !uploading" class="hint" aria-hidden="true">{{ photos.length ? `将按 1–${photos.length} 页的顺序保存` : '至少添加 1 页照片后才能保存' }}</p>
            <button class="primary" :disabled="!editing && !photos.length">
              {{ busy ? '正在保存…' : editing ? '保存资料' : '保存到考试档案' }}
            </button>
          </div>
        </fieldset>
      </form>
    </template>
    <template v-else-if="selected">
      <button type="button" class="back" aria-label="返回考试档案" :disabled="busy" @click="back">
        <svg width="16" height="16" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true"><path d="m15 6-6 6 6 6"/></svg>
        考试档案
      </button>
      <header class="detail-head">
        <span v-if="selected.subject" class="subject-tag">{{ subjectName(selected.subject) }}</span>
        <h2>{{ selected.title || '未命名试卷' }}</h2>
        <p class="detail-meta">
          <span>{{ selected.examDate ? selected.examDate + ' ' + weekday(selected.examDate) : '考试日期待补' }}</span><i aria-hidden="true">·</i><span>{{ selected.pageCount }} 页原卷</span>
        </p>
      </header>
      <div class="detail-body">
        <div class="viewer" @pointerdown="swipeStart" @pointerup="swipeEnd" @pointercancel="swipeCancel" @click.capture="swallowSwipeClick">
          <button v-if="imageUrl" type="button" class="original" aria-label="放大原卷" @click="openZoom">
            <img v-image-state :src="imageUrl" :alt="'原卷第 ' + position + ' 页'" />
            <span class="original-zoom" aria-hidden="true"><svg width="14" height="14" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" aria-hidden="true"><circle cx="11" cy="11" r="7"/><path d="m20 20-4-4M11 8v6M8 11h6"/></svg>点击放大</span>
          </button>
          <button v-else-if="imageError" type="button" class="original original--state" @click="loadImage">本页读取失败，点击重新加载</button>
          <p v-else class="original original--state hint">正在读取原卷…</p>
          <div class="pager">
            <button type="button" :disabled="position === 1" @click="turn(-1)">
              <svg width="14" height="14" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2.2" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true"><path d="m15 6-6 6 6 6"/></svg>上一页
            </button>
            <span>{{ position }} / {{ selected.pageCount }}</span>
            <button type="button" :disabled="position === selected.pageCount" @click="turn(1)">
              下一页<svg width="14" height="14" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2.2" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true"><path d="m9 6 6 6-6 6"/></svg>
            </button>
          </div>
        </div>
        <ImagePreview v-model:visible="zoom" v-model:index="zoomIndex" gallery-gestures :image-urls="pageUrls" :original-urls="originalUrls"
          :load-original="loadOriginalPage" :initial-index="zoomIndex" />
        <aside class="detail-side">
          <section class="score-slip" :class="{ 'is-pending': selected.score == null }" aria-label="卷面成绩">
            <div class="score-slip-head">
              <small>卷面成绩</small>
              <button type="button" :disabled="busy" @click="editDetails">编辑考试资料</button>
            </div>
            <strong class="score-figure" :class="{ 'score-pending': selected.score == null }"><b v-if="selected.score != null">{{ selected.score }}</b>{{ selected.score != null ? ' ' + (selected.maxScore == null ? '分' : '/ ' + selected.maxScore + ' 分') : '成绩待补' }}</strong>
            <div v-if="selectedScore?.share != null" class="score-meter score-meter--wide" aria-hidden="true"><i :style="{ width: percent(selectedScore.share) }"></i></div>
            <p v-if="selectedScore?.share != null" class="score-note">得分率 {{ percent(selectedScore.share) }}</p>
            <p v-else-if="selected.score == null" class="score-note">{{ selected.maxScore == null ? '' : `满分 ${selected.maxScore} 分。` }}拿到分数后，点「编辑考试资料」补上。</p>
          </section>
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
            <p role="status" :class="analysisCounts ? 'visually-hidden' : 'analysis-copy'">{{ analysisText || '分析这份试卷后，判错的题会进入上传记录，核对后收录到错题本。' }}</p>
            <p v-if="analysisCounts && analysisLine" class="analysis-copy" aria-hidden="true">{{ analysisLine }}</p>
            <!-- Creating the analysis only builds the task; the learner starts it from 上传记录. -->
            <button
              v-if="!selected.analysisJob"
              type="button"
              class="primary"
              :disabled="busy"
              @click="analyze"
            >
              建立错题分析任务
            </button>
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
        </aside>
      </div>
      <section v-if="showMistakes" class="exam-mistakes" aria-labelledby="exam-mistakes-heading">
        <h3 id="exam-mistakes-heading">本卷错题</h3>
        <RecordList :key="selected.id" :exam-id="selected.id" category="mistake" embedded compact-empty @open-exam="openById" />
      </section>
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
import { computed, nextTick, onBeforeMount, onBeforeUnmount, ref, watch } from 'vue'
import { worksheetPageUploader } from '@shared/composables/worksheetPages'
import RecordList from './RecordList.vue'
import ImagePreview from '@shared/components/data/ImagePreview.vue'
import SkeletonCard from '@shared/components/common/SkeletonCard.vue'
import ConfirmDialog from '@shared/components/common/ConfirmDialog.vue'
import { vImageState } from '@shared/utils/imageState'
import { analysisLabel, analysisNote, groupByMonth, scoreParts, scoreText, weekday, type AnalysisCounts, type AnalysisState } from '@/utils/examArchive'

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
// Saving reports the share of all selected bytes sent, the pages already stored and the page being sent.
const upload = ref({ percent: 0, page: 0, pagePercent: 0 })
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
const uploading = computed(() => busy.value && screen.value === 'create')
const transferText = computed(() => upload.value.page >= photos.value.length
  ? '照片已传完，正在保存…'
  : `正在上传第 ${upload.value.page + 1} / ${photos.value.length} 张 · ${upload.value.percent}%`)
const editing = computed(() => screen.value === 'edit')
// One page cache serves the viewer and the zoom: display-size pages load on demand, originals only on request.
const pageUrls = ref<string[]>([]),
  originalUrls = ref<string[]>([]),
  zoomIndex = ref(0),
  imageError = ref(false),
  position = ref(1),
  zoom = ref(false)
const analysisState = ref<AnalysisState>(''),
  analysisText = ref(''),
  analysisCounts = ref<AnalysisCounts | null>(null)
const photoPreview = ref(false),
  photoIndex = ref(0),
  dragging = ref(false)
let generation = 0,
  imageGeneration = 0
let analysisTimer: ReturnType<typeof setTimeout> | undefined
let analysisRequest = 0
const imageUrl = computed(() => pageUrls.value[position.value - 1] || '')
let pageRequests = new Set<number>()
const subjectName = (id: number) => subjects[id]?.name || '未知学科'
const groups = computed(() => groupByMonth(rows.value))
const selectedScore = computed(() => (selected.value ? scoreParts(selected.value) : null))
const analysisChip = computed(() => analysisLabel(analysisState.value, !!selected.value?.analysisJob))
const analysisReviewed = ref<boolean | null>(null)
const analysisLine = computed(() => analysisNote(analysisState.value, analysisReviewed.value))
const percent = (share: number) => Math.round(share * 100) + '%'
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
  photoPreview.value = false
  upload.value = { percent: 0, page: 0, pagePercent: 0 }
}
function clearImage(pageCount = 0) {
  imageGeneration++
  for (const url of [...pageUrls.value, ...originalUrls.value]) if (url) URL.revokeObjectURL(url)
  pageUrls.value = Array(pageCount).fill('')
  originalUrls.value = Array(pageCount).fill('')
  pageRequests = new Set()
  imageError.value = false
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
  const input = event.target as HTMLInputElement
  addPhotos(Array.from(input.files || []))
  input.value = ''
}
function drop(event: DragEvent) {
  dragging.value = false
  if (!busy.value) addPhotos(Array.from(event.dataTransfer?.files || []))
}
function previewPhoto(index: number) {
  photoIndex.value = index
  photoPreview.value = true
}
function addPhotos(files: File[]) {
  if (!files.length) return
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
  upload.value = { percent: 0, page: 0, pagePercent: 0 }
  try {
    const path = base + '/' + admissionId.value
    const pages = await uploadPages(props.studentId, photos.value.map(photo => photo.file), request,
      percent => { upload.value.percent = percent },
      message => { uploadStatus.value = message },
      (index, percent, stored) => {
        upload.value.page = stored ? index + 1 : index
        upload.value.pagePercent = percent
      })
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
  analysisCounts.value = null
  analysisReviewed.value = null
  showTop()
  clearImage(exam.pageCount)
  void loadImage()
  if (exam.analysisJob) void readAnalysis()
}
async function readPage(page: number, size = '') {
  const exam = selected.value
  if (!exam) throw new Error()
  const response = await request(base + '/' + exam.id + '/pages/' + page + size)
  if (!response.ok) throw new Error()
  return response.blob()
}
async function loadPage(page: number) {
  if (!selected.value || page < 1 || page > pageUrls.value.length || pageUrls.value[page - 1] || pageRequests.has(page)) return
  const token = imageGeneration, pending = pageRequests
  pending.add(page)
  try {
    const blob = await readPage(page, '?size=medium')
    if (token === imageGeneration) pageUrls.value[page - 1] = URL.createObjectURL(blob)
  } catch {
    if (token === imageGeneration && page === position.value) imageError.value = true
  } finally {
    pending.delete(page)
  }
}
function loadImage() {
  imageError.value = false
  void loadPage(position.value)
}
// The zoom opens at once on the page in view, like the other galleries; 查看原图 fetches the full photo.
function openZoom() {
  zoomIndex.value = position.value - 1
  zoom.value = true
}
async function loadOriginalPage(index: number) {
  if (originalUrls.value[index]) return
  const token = imageGeneration
  const blob = await readPage(index + 1)
  if (token === imageGeneration) originalUrls.value[index] = URL.createObjectURL(blob)
}
function turn(delta: number) {
  position.value += delta
  loadImage()
}
// The viewer turns pages on a horizontal touch swipe, as the zoom does; vertical drags keep scrolling the page.
const swipeDistance = 48
// A click that follows a swipe never acts on the viewer; the guard only covers the gesture that produced it.
const swipeGuardMs = 300
const swiped = ref(false)
let swipe: { id: number; x: number; y: number } | null = null
let swipeGuard: ReturnType<typeof setTimeout> | undefined
function swipeStart(e: PointerEvent) {
  swiped.value = false
  if (!e.isPrimary || e.pointerType === 'mouse') return
  swipe = { id: e.pointerId, x: e.clientX, y: e.clientY }
}
function swipeEnd(e: PointerEvent) {
  if (!swipe || e.pointerId !== swipe.id) return
  const dx = e.clientX - swipe.x
  const dy = e.clientY - swipe.y
  swipe = null
  if (Math.abs(dx) < swipeDistance || Math.abs(dx) <= Math.abs(dy)) return
  swiped.value = true
  clearTimeout(swipeGuard)
  swipeGuard = setTimeout(() => { swiped.value = false }, swipeGuardMs)
  // One swipe turns one page, and stops at either end like the pager.
  const delta = -Math.sign(dx)
  if (position.value + delta < 1 || position.value + delta > (selected.value?.pageCount ?? 0)) return
  turn(delta)
}
function swipeCancel() {
  swipe = null
}
function swallowSwipeClick(e: MouseEvent) {
  if (!swiped.value) return
  swiped.value = false
  clearTimeout(swipeGuard)
  e.stopPropagation()
}
// Paging inside the zoom moves the viewer with it and readies the neighbouring pages.
watch(zoomIndex, index => {
  if (!zoom.value || index + 1 === position.value) return
  position.value = index + 1
  loadImage()
  void loadPage(index + 2)
  void loadPage(index)
})
watch(zoom, open => { if (open) { void loadPage(position.value + 1); void loadPage(position.value - 1) } })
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
  if (screen.value === 'list') await list()
  else if (screen.value === 'detail') await readAnalysis()
}
onBeforeMount(() => void list())
onBeforeUnmount(() => {
  clearTimeout(analysisTimer)
  clearTimeout(swipeGuard)
  life.abort()
  generation++
  clearImage()
  releasePhotos()
})
defineExpose({ refresh, openById })
</script>

<style scoped>
/* The archive speaks the same language as the 错题本 section beside it: month cards with paper date tabs,
   a brand dropzone for photos, and slips for the score and the analysis. */
.exams {
  container-type: inline-size;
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
.picker:focus-within,
.optional-fields summary:focus-visible {
  outline: 2px solid var(--color-brand);
  outline-offset: 2px;
}
.exams h2 {
  margin: 0;
  font: 600 clamp(19px, 2.4vw, 24px)/1.35 var(--font-display);
  letter-spacing: 0.02em;
  word-break: keep-all;
  overflow-wrap: break-word;
  text-wrap: balance;
}
.exams h3 {
  margin: 0;
  display: flex;
  align-items: center;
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
  line-height: 1.6;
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
.subject-tag {
  display: inline-flex;
  align-items: center;
  height: 22px;
  margin-right: 8px;
  padding: 0 8px;
  border: 1px solid color-mix(in srgb, var(--color-brand) 22%, transparent);
  border-radius: 6px;
  background: color-mix(in srgb, var(--color-brand) 8%, var(--paper-high));
  color: var(--color-brand);
  font: 600 12px/1 var(--font-sans);
  letter-spacing: 0.04em;
  vertical-align: 2px;
}

/* Buttons: one brand primary per screen, quiet pills around it. */
.more,
.pager button,
.score-slip-head button,
.analysis .secondary,
.original--state {
  min-height: 40px;
  padding: 0 16px;
  border: 1px solid var(--color-border);
  border-radius: var(--radius-full);
  background: var(--color-surface-elevated);
  color: var(--color-text-secondary);
  font-size: 14px;
  transition: background-color 0.2s var(--ease-out-quart), border-color 0.2s var(--ease-out-quart), color 0.2s var(--ease-out-quart);
}
.more:hover:not(:disabled),
.pager button:hover:not(:disabled),
.score-slip-head button:hover:not(:disabled),
.analysis .secondary:hover:not(:disabled) {
  border-color: var(--color-border-hover);
  color: var(--color-text-primary);
}
.exams .primary {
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
.exams .primary:hover:not(:disabled) {
  background: var(--color-brand-light);
  border-color: var(--color-brand-light);
  transform: translateY(-1px);
}
.exams .primary:disabled {
  box-shadow: none;
}
.back {
  align-self: flex-start;
  display: inline-flex;
  align-items: center;
  gap: 2px;
  min-height: 36px;
  margin: -4px 0 -8px -6px;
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
  transition: border-color 0.2s var(--ease-out-quart), color 0.2s var(--ease-out-quart);
}
.filters button:hover:not([aria-pressed='true']) {
  border-color: var(--color-border-hover);
  color: var(--color-text-primary);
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
.exams .month-label {
  padding: 0 4px;
  font: 600 13px/1.4 var(--font-sans);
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
  background: color-mix(in srgb, var(--color-brand) 4%, transparent);
}
.exams .record:hover .chevron {
  color: var(--color-brand);
  transform: translateX(2px);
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
.day--unknown {
  border-top-color: var(--color-border-hover);
  border-style: dashed;
  border-top-style: solid;
  color: var(--color-text-muted);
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
  gap: 5px;
  min-width: 0;
}
.record-main strong {
  overflow: hidden;
  text-overflow: ellipsis;
  white-space: nowrap;
  font: 600 15px/1.4 var(--font-display);
}
.record-main small {
  display: flex;
  align-items: center;
  color: var(--color-text-tertiary);
  font-size: 12.5px;
}
.record-main i {
  margin: 0 7px;
  font-style: normal;
  color: var(--color-text-muted);
}
.analysis-mark {
  display: inline-flex;
  align-items: center;
  gap: 5px;
}
.analysis-mark::before {
  content: "";
  width: 6px;
  height: 6px;
  border-radius: 50%;
  background: currentColor;
}
.analysis-mark.is-done {
  color: var(--color-accent-green);
}
.analysis-mark.is-todo {
  color: var(--color-text-muted);
}
.analysis-mark.is-todo::before {
  background: transparent;
  box-shadow: inset 0 0 0 1.5px currentColor;
}
.record-score {
  display: grid;
  justify-items: end;
  gap: 6px;
  min-width: 64px;
}
.record-score-figure {
  display: inline-flex;
  align-items: baseline;
  gap: 3px;
  white-space: nowrap;
  font-variant-numeric: lining-nums tabular-nums;
}
.record-score-figure b {
  font: 600 20px/1 var(--font-display);
  color: var(--color-text-primary);
}
.record-score-figure small {
  font-size: 12px;
  color: var(--color-text-muted);
}
.record-score.is-pending small {
  padding: 3px 8px;
  border: 1px dashed var(--color-accent-yellow-border);
  border-radius: var(--radius-full);
  background: var(--color-accent-yellow-bg);
  color: var(--color-accent-yellow);
}
.score-meter {
  display: block;
  width: 64px;
  height: 4px;
  overflow: hidden;
  border-radius: var(--radius-full);
  background: color-mix(in srgb, var(--color-brand) 12%, transparent);
}
.score-meter i {
  display: block;
  height: 100%;
  border-radius: inherit;
  background: var(--color-brand);
}
.chevron {
  color: var(--color-text-muted);
  transition: transform 0.2s var(--ease-out-quart), color 0.2s var(--ease-out-quart);
}
.more {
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

/* Create and edit */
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
.step {
  display: grid;
  gap: 12px;
  min-width: 0;
}
.step-no {
  display: grid;
  place-items: center;
  flex: none;
  width: 22px;
  height: 22px;
  border: 1px solid color-mix(in srgb, var(--color-brand) 45%, transparent);
  border-radius: 50%;
  color: var(--color-brand);
  font: 600 11px/1 var(--font-mono);
}
.picker {
  position: relative;
  display: grid !important;
  grid-template-columns: auto minmax(0, 1fr);
  align-items: center;
  gap: 12px 14px !important;
  min-height: 112px;
  padding: 16px 18px;
  border: 1.5px dashed color-mix(in srgb, var(--color-brand) 45%, transparent);
  border-radius: var(--radius-lg);
  background: color-mix(in srgb, var(--color-brand) 5%, var(--paper-high));
  cursor: pointer;
  transition: border-color 0.2s var(--ease-out-quart), background-color 0.2s var(--ease-out-quart), transform 0.2s var(--ease-out-quart), box-shadow 0.2s var(--ease-out-quart);
}
.picker:hover,
.picker.is-dragging {
  border-style: solid;
  border-color: var(--color-brand);
  background: color-mix(in srgb, var(--color-brand) 9%, var(--paper-high));
  transform: translateY(-1px);
  box-shadow: var(--shadow-hover);
}
.picker--compact {
  min-height: 0;
  padding: 12px 16px;
}
.picker-icon {
  display: grid;
  place-items: center;
  width: 48px;
  height: 48px;
  border-radius: 14px;
  background: var(--color-brand);
  color: var(--paper-high);
  box-shadow: 0 8px 18px -10px color-mix(in srgb, var(--color-brand) 70%, transparent);
}
.picker--compact .picker-icon {
  width: 38px;
  height: 38px;
  border-radius: 11px;
}
.picker-copy {
  display: grid;
  gap: 4px;
}
.picker-copy strong {
  font-size: 15px;
  font-weight: 600;
  color: var(--color-brand);
}
.picker-copy small {
  font-size: 12px;
  font-weight: 400;
  line-height: 1.55;
  color: var(--color-text-secondary);
}
.photos {
  display: grid;
  grid-template-columns: repeat(auto-fill, minmax(104px, 1fr));
  gap: 10px;
  margin: 0;
  padding: 0;
  list-style: none;
}
.photos li {
  position: relative;
  display: grid;
  min-width: 0;
  overflow: hidden;
  border: 1px solid var(--color-border);
  border-radius: var(--radius-md);
  background: var(--paper-high);
  box-shadow: var(--shadow-rest);
  transition: border-color 0.2s var(--ease-out-quart), box-shadow 0.2s var(--ease-out-quart);
}
.photos li:hover {
  border-color: var(--color-border-hover);
  box-shadow: var(--shadow-hover);
}
.photo-view {
  position: relative;
  display: block;
  padding: 6px 6px 0;
  border: 0;
  background: transparent;
  cursor: zoom-in !important;
}
/* Saving locks the form; the page cards stay clear so their own progress reads. */
.exams .photo-view:disabled {
  opacity: 1;
}
.photos img {
  display: block;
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
  background: color-mix(in srgb, var(--ink) 80%, transparent);
  color: var(--paper-high);
  font: 600 11px/22px var(--font-mono);
  text-align: center;
  pointer-events: none;
}
.photo-tools {
  display: flex;
  justify-content: space-between;
  padding: 2px 4px;
}
.photo-tools button {
  display: grid;
  place-items: center;
  width: 30px;
  height: 30px;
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
/* The page being sent covers its photo; stored pages keep a check. */
.photo-sending {
  position: absolute;
  inset: 6px 6px 0;
  display: grid;
  align-content: end;
  justify-items: center;
  gap: 6px;
  padding-bottom: 10px;
  border-radius: 6px;
  background: color-mix(in srgb, var(--ink) 42%, transparent);
  color: var(--paper-high);
  font: 600 12px/1 var(--font-mono);
  font-variant-numeric: tabular-nums;
}
.photo-meter {
  width: 72%;
  height: 4px;
  overflow: hidden;
  border-radius: var(--radius-full);
  background: color-mix(in srgb, var(--paper-high) 35%, transparent);
}
.photo-meter i {
  display: block;
  height: 100%;
  border-radius: inherit;
  background: var(--paper-high);
  transition: width 0.2s var(--ease-out-quart);
}
.photo-sent {
  position: absolute;
  top: 12px;
  right: 12px;
  display: grid;
  place-items: center;
  width: 22px;
  height: 22px;
  border-radius: var(--radius-full);
  background: var(--color-accent-green);
  color: var(--paper-high);
}
.transfer {
  display: grid;
  gap: 6px;
  font-size: 13px;
  line-height: 1.5;
  color: var(--color-text-secondary);
}
.transfer progress {
  width: 100%;
  height: 6px;
  accent-color: var(--color-brand);
}
/* Beside the save button the progress spans the row; the button keeps its place below it. */
.form-actions .transfer {
  grid-column: 1 / -1;
}
.optional-fields {
  padding-top: 18px;
  border-top: 1px solid var(--color-border-subtle);
}
.optional-fields:first-child {
  padding-top: 0;
  border-top: 0;
}
.optional-fields summary {
  display: flex;
  align-items: center;
  gap: 8px;
  margin: -6px -8px;
  padding: 6px 8px;
  border-radius: var(--radius-md);
  list-style: none;
  cursor: pointer;
  transition: background-color 0.2s var(--ease-out-quart);
}
.optional-fields summary::-webkit-details-marker {
  display: none;
}
.optional-fields summary:hover {
  background: var(--color-surface-subtle);
}
.summary-copy {
  display: flex;
  flex-wrap: wrap;
  align-items: baseline;
  gap: 2px 10px;
  flex: 1;
  min-width: 0;
}
.summary-copy b {
  font: 600 15px/1.4 var(--font-display);
  color: var(--color-text-primary);
}
.summary-copy small {
  font-size: 12px;
  color: var(--color-text-muted);
}
.summary-chevron {
  flex: none;
  color: var(--color-text-tertiary);
  transition: transform 0.2s var(--ease-out-quart);
}
.optional-fields[open] .summary-chevron {
  transform: rotate(180deg);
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
.form-actions {
  display: grid;
  gap: 10px;
  padding-top: 18px;
  border-top: 1px solid var(--color-border-subtle);
}
.form-actions .hint {
  font-size: 12.5px;
  text-align: center;
}

/* Detail */
.detail-head {
  display: grid;
  justify-items: start;
  gap: 6px;
}
.detail-head .subject-tag {
  margin: 0;
}
.detail-meta {
  margin: 0;
  font-size: 13px;
  color: var(--color-text-tertiary);
  font-variant-numeric: tabular-nums;
}
.detail-meta i {
  margin: 0 7px;
  font-style: normal;
  color: var(--color-text-muted);
}
.detail-body {
  display: grid;
  gap: 16px;
  align-items: start;
}
.detail-side {
  display: grid;
  gap: 16px;
  min-width: 0;
}
/* Phones read the score and the analysis first; the pages follow. */
.detail-side {
  order: -1;
}
.score-slip,
.analysis {
  position: relative;
  display: grid;
  gap: 10px;
  padding: 16px 18px 18px;
  overflow: hidden;
  border: 1px solid var(--color-border);
  border-radius: var(--radius-lg);
  background: var(--color-surface-elevated);
  box-shadow: var(--shadow-rest);
}
.score-slip {
  border-color: var(--color-accent-green-border);
  background: var(--color-accent-green-bg);
  isolation: isolate;
}
.score-slip::after {
  content: "分";
  position: absolute;
  right: -10px;
  bottom: -18px;
  z-index: -1;
  display: grid;
  place-items: center;
  width: 76px;
  height: 76px;
  border: 2px solid currentColor;
  border-radius: 50%;
  font: 700 34px/1 var(--font-display);
  color: var(--color-accent-green);
  opacity: 0.1;
  transform: rotate(-14deg);
  pointer-events: none;
}
.score-slip.is-pending {
  border-color: var(--color-accent-yellow-border);
  background: var(--color-accent-yellow-bg);
}
.score-slip.is-pending::after {
  content: none;
}
.score-slip-head {
  display: flex;
  align-items: center;
  justify-content: space-between;
  gap: 10px;
}
.score-slip-head small {
  font-size: 13px;
  color: var(--color-accent-green);
  font-weight: 600;
}
.score-slip.is-pending .score-slip-head small {
  color: var(--color-accent-yellow);
}
.score-slip-head button {
  min-height: 34px;
  padding: 0 14px;
  background: var(--paper-high);
  font-size: 13px;
}
.score-figure {
  font: 500 15px/1.1 var(--font-sans);
  color: var(--color-text-secondary);
  font-variant-numeric: lining-nums tabular-nums;
}
.score-figure b {
  font: 600 42px/1 var(--font-display);
  letter-spacing: -0.01em;
  color: var(--color-brand);
}
.score-figure.score-pending {
  font: 600 22px/1.3 var(--font-display);
  color: var(--color-accent-yellow);
}
.score-meter--wide {
  width: 100%;
  height: 6px;
  background: color-mix(in srgb, var(--color-accent-green) 14%, transparent);
}
.score-note {
  margin: 0;
  font-size: 12.5px;
  color: var(--color-text-tertiary);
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
.viewer {
  display: grid;
  gap: 10px;
  min-width: 0;
  /* A horizontal touch swipe turns the page here; the browser keeps vertical scrolling and pinch zoom. */
  touch-action: pan-y pinch-zoom;
}
.exams .original {
  position: relative;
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
  max-height: 70vh;
  object-fit: contain;
  border-radius: 4px;
  box-shadow: 0 10px 24px -18px rgba(24, 34, 28, 0.5);
}
.original-zoom {
  position: absolute;
  right: 12px;
  bottom: 12px;
  display: inline-flex;
  align-items: center;
  gap: 5px;
  height: 28px;
  padding: 0 10px;
  border-radius: var(--radius-full);
  background: color-mix(in srgb, var(--ink) 72%, transparent);
  color: var(--paper-high);
  font-size: 12px;
  opacity: 0.85;
  transition: opacity 0.2s var(--ease-out-quart);
}
.original:hover .original-zoom {
  opacity: 1;
}
.exams .original--state {
  min-height: 200px;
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
.pager button {
  display: inline-flex;
  align-items: center;
  gap: 4px;
  min-height: 36px;
  padding: 0 12px;
  font-size: 13px;
}
.pager button:first-child {
  justify-self: start;
}
.pager button:last-child {
  justify-self: end;
}
.pager span {
  padding: 4px 12px;
  border-radius: var(--radius-full);
  background: var(--color-surface-subtle);
  font: 600 12px/1.4 var(--font-mono);
  font-variant-numeric: tabular-nums;
  color: var(--color-text-secondary);
}

@container (min-width: 640px) {
  .form-actions {
    grid-template-columns: minmax(0, 1fr) auto;
    align-items: center;
  }
  .form-actions .hint {
    text-align: left;
  }
  .form-actions .primary {
    grid-column: 2;
    padding: 0 28px;
  }
}
/* Wide screens keep the score and the analysis beside the pages, in view while paging. */
@container (min-width: 660px) {
  .detail-body {
    grid-template-columns: minmax(0, 1fr) minmax(250px, 320px);
  }
  .detail-side {
    order: 0;
    position: sticky;
    top: 16px;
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
  .record-score {
    min-width: 0;
  }
  .record-score-figure b {
    font-size: 18px;
  }
  .record-score .score-meter {
    width: 52px;
  }
  .picker {
    min-height: 96px;
    padding: 14px;
  }
  .photos {
    grid-template-columns: repeat(3, minmax(0, 1fr));
    gap: 8px;
  }
  .photo-tools button {
    width: 28px;
    height: 28px;
  }
}
@media (prefers-reduced-motion: reduce) {
  .exams button,
  .exams .record,
  .chevron,
  .picker,
  .photos li,
  .photo-meter i,
  .summary-chevron {
    transition: none;
  }
}
</style>
