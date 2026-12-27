<template>
  <section ref="root" class="ip-page exams" aria-label="考试档案">
    <div v-show="!selected" class="paper-list">
      <slot name="upload" />
      <div class="toolbar ip-section-head">
        <h2 class="ip-section-title">已存试卷</h2>
        <div v-if="filters.length" class="ip-chips" role="group" aria-label="按学科筛选">
          <button v-for="id in filters" :key="id" type="button" class="ip-chip" :aria-pressed="subject === id" @click="filterBy(id)">
            {{ subjectName(id) }}
          </button>
        </div>
      </div>
      <SkeletonCard v-if="!rows.length && loading" variant="homework-rows" :count="3" />
      <EmptyState v-else-if="!rows.length && !error" icon="paper" :title="`暂无${subject ? subjectName(subject) : ''}考试档案`"
        :description="subject && filters.length > 1 ? '换个学科看看。' : '试卷归档后，会按考试月份出现在这里。'" />
      <section v-for="(group, i) in groups" :key="group.month + i" class="month">
        <h3 class="ip-group-title">{{ group.label }}</h3>
        <ul class="ip-panel">
          <li v-for="exam in group.items" :key="exam.id">
            <button type="button" class="record" :disabled="busy || opening" @click="choose(exam)">
              <ExamCover :path="base + '/' + exam.id" :fetcher="fetcher" @unavailable="coverUnavailable(exam, $event)" />
              <span class="summary">
                <strong>{{ exam.title || '未命名试卷' }}</strong>
                <span class="meta ip-facts">
                  <span v-if="exam.subject" class="ip-subject" :data-subject="getSubjectClass(subjectName(exam.subject))">{{ subjectName(exam.subject) }}</span>
                  <span v-if="exam.examDate">{{ dayLabel(exam.examDate + 'T00:00:00') }}</span>
                  <span>{{ exam.pageCount }} 页</span>
                  <span v-if="!teacherSubjects && exam.resultIncorrect != null">判错 {{ exam.resultIncorrect }} 题</span>
                  <span v-if="sectionText(exam)">{{ sectionText(exam) }}</span>
                </span>
              </span>
              <span v-if="exam.score != null" class="score" :aria-label="scoreText(exam)">
                <b>{{ exam.score }}</b> {{ scoreParts(exam).rest }}
              </span>
              <svg width="16" height="16" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.8" aria-hidden="true"><path d="m9 6 6 6-6 6"/></svg>
            </button>
          </li>
        </ul>
      </section>
      <p v-if="error" class="ip-alert" role="alert">{{ error }} <button type="button" @click="refresh">重试</button></p>
      <p v-if="loading && rows.length" class="hint ip-loading" role="status">正在读取考试档案…</p>
      <button v-if="more && !loading" type="button" class="more" @click="list(page + 1)">查看更多考试</button>
    </div>
    <template v-if="selected">
      <div class="topline">
        <button class="back ip-back" type="button" :disabled="busy || reportPane?.writing" @click="requestBack">返回试卷列表</button>
        <slot name="actions" />
      </div>
      <header class="heading">
        <div class="summary">
          <h2>{{ selected.title || '未命名试卷' }}</h2>
          <div class="meta ip-facts">
            <span v-if="selected.subject" class="ip-subject" :data-subject="getSubjectClass(subjectName(selected.subject))">{{ subjectName(selected.subject) }}</span>
            <span v-if="selected.examDate">{{ dayLabel(selected.examDate + 'T00:00:00') }} {{ weekday(selected.examDate) }}</span>
            <span>{{ selected.pageCount }} 页原卷</span>
            <slot name="status" />
            <span v-if="sectionText(selected)" class="section-scores">{{ sectionText(selected) }}</span>
          </div>
        </div>
        <strong v-if="selected.score != null || selected.maxScore != null" class="score-figure">
          <span v-if="section">当前成绩</span>
          <template v-if="selected.score != null"><b>{{ selected.score }}</b> {{ selected.maxScore != null ? '/ ' + selected.maxScore + ' 分' : '分' }}</template>
          <template v-else>{{ scoreText(selected) }}</template>
        </strong>
      </header>
      <div v-if="selected.subject" class="paper-tabs" role="tablist" aria-label="试卷详情">
        <button v-for="(label, i) in sections" :key="label" type="button" role="tab" :id="'paper-tab-' + i"
          :aria-selected="section === i" :tabindex="section === i ? 0 : -1" aria-controls="paper-panel"
          @click="switchSection(i)" @keydown="moveTab($event, i)">{{ label }}</button>
      </div>
      <div id="paper-panel" :role="selected.subject ? 'tabpanel' : undefined" :aria-labelledby="selected.subject ? 'paper-tab-' + section : undefined">
      <div v-show="section === 0" class="detail-body" :class="{ split: !!$slots.side }">
        <ExamGallery ref="gallery" v-model:index="paperIndex" :exam="selected" :key="selected.id + ':' + selected.subject"
          :teacher="!!teacherSubjects" :blocked="busy || scoreEditor?.editing || reportPane?.dirty || reportPane?.writing"
          :path="base + '/' + selected.id" :count="selected.pageCount" :fetcher="fetchPaper" annotations>
          <template v-if="teacherSubjects && selected.scoreToken" #actions>
            <TeacherExamScore ref="scoreEditor" :key="selected.id" :exam="selected"
              :path="base + '/' + selected.id" :fetcher="fetchPaper" @saved="applyScores" />
          </template>
          <template v-if="$slots.editor" #editor="editor"><slot name="editor" v-bind="editor" /></template>
        </ExamGallery>
        <aside v-if="$slots.side" class="detail-side"><slot name="side" /></aside>
      </div>
      <div v-show="section === 0"><slot name="below" /></div>
      <ExamReport v-if="visited && selected.subject" ref="reportPane" v-show="section !== 0" :key="selected.id + ':' + selected.subject"
        :path="base + '/' + selected.id" :fetcher="fetcher" :teacher="!!teacherSubjects" :section="section"
        :page-count="selected.pageCount" @page="showPage" @denied="clearTeacherArchive" />
      </div>
      <ConfirmDialog :visible="discard" title="放弃未保存的修改？" description="返回列表后，当前修改将丢失。已保存的版本会保留。"
        confirm-text="放弃并返回" cancel-text="继续编辑" @confirm="back" @cancel="discard = false" />
    </template>
  </section>
</template>

<script setup lang="ts">
import EmptyState from './EmptyState.vue'
import { computed, defineAsyncComponent, nextTick, onBeforeMount, onBeforeUnmount, ref, watch } from 'vue'
import SkeletonCard from '../common/SkeletonCard.vue'
import ConfirmDialog from '../common/ConfirmDialog.vue'
import ExamCover from './ExamCover.vue'
import TeacherExamScore from './TeacherExamScore.vue'
import ExamGallery from './ExamGallery.vue'
import { dayLabel } from '../../utils/dateTime'
import { getSubjectClass } from '../../utils/record'
import { groupByMonth, sectionText, scoreParts, scoreText, subjectName, weekday, type Exam, type ExamScore } from '../../utils/examArchive'
import type { EmendaFetcher } from '../../types/emenda'

const props = defineProps<{
  studentId: string
  fetcher: EmendaFetcher
  busy?: boolean
  teacherSubjects?: number[]
  initialSubject?: number | null
}>()
const selected = defineModel<Exam | null>({ default: null })
const ExamReport = defineAsyncComponent(() => import('./ExamReport.vue'))
const reportPane = ref<InstanceType<typeof ExamReport>>()
const scoreEditor = ref<InstanceType<typeof TeacherExamScore>>()
const discard = ref(false)
const gallery = ref<InstanceType<typeof ExamGallery>>()
const paperIndex = ref(0)
const sections = ['原卷与批注', '试卷分析', '关联错题']
const section = ref(0)
const visited = ref(false)
watch(() => [selected.value?.id, selected.value?.subject] as const, (now, old) => {
  if (now[0] === old[0] && now[1] === old[1]) return
  if (now[0] !== old[0]) paperIndex.value = 0
  discard.value = false
  section.value = 0
  visited.value = false
})
function switchSection(i: number) {
  section.value = i
  if (i) visited.value = true
}
function moveTab(event: KeyboardEvent, i: number) {
  const next = ({ ArrowRight: (i + 1) % 3, ArrowLeft: (i + 2) % 3, Home: 0, End: 2 } as Record<string, number>)[event.key]
  if (next == null) return
  event.preventDefault()
  switchSection(next)
  root.value?.querySelector<HTMLButtonElement>('#paper-tab-' + next)?.focus()
}
function showPage(position: number) {
  switchSection(0)
  gallery.value?.showPage(position)
  void nextTick(() => root.value?.querySelector<HTMLButtonElement>('#paper-tab-0')?.focus())
}
const emit = defineEmits<{ subject: [id: number] }>()
const root = ref<HTMLElement>()
const base = '/api/students/' + encodeURIComponent(props.studentId) + '/exams'
const life = new AbortController()
const filters = ref<number[]>(props.teacherSubjects ?? [])
const subject = ref(props.initialSubject || props.teacherSubjects?.[0] || 0)
const rows = ref<Exam[]>([])
const groups = computed(() => groupByMonth(rows.value))
const page = ref(1)
const more = ref(false)
const error = ref('')
const loading = ref(false)
const opening = ref(false)
let generation = 0
let scroll = 0
let dirty = false
let lastRecord: HTMLElement | null = null

// A link or subject can change while a paper is open. Drop cached rows and object URLs
// on denial, including the 404 returned for a paper outside the current teacher scope.
const fetchPaper: EmendaFetcher = async (url, options) => {
  const token = generation
  const response = await props.fetcher(url, options)
  if (props.teacherSubjects && token === generation && !options?.signal?.aborted &&
      (response.status === 403 || response.status === 404)) {
    clearTeacherArchive()
  }
  return response
}
function coverUnavailable(exam: Exam, status: number) {
  if (!props.teacherSubjects || !rows.value.includes(exam)) return
  if (status === 403 || (status === 404 && selected.value?.id === exam.id)) return clearTeacherArchive()
  // One missing cover must not make unrelated papers inaccessible.
  if (status === 404) rows.value = rows.value.filter(item => item.id !== exam.id)
}
function clearTeacherArchive() {
  generation++
  selected.value = null
  lastRecord = null
  rows.value = []
  more.value = false
  loading.value = false
  error.value = '试卷已不可用，请重新加载列表。'
  void nextTick(() => view()?.scrollTo(0, 0))
}
async function read<T>(path: string): Promise<T> {
  const response = await fetchPaper(base + path, { signal: life.signal })
  if (!response.ok) throw new Error('Exam unavailable')
  return (await response.json()).data
}
async function list(next = 1) {
  const token = ++generation
  loading.value = true
  error.value = ''
  try {
    const data = await read<{ items: Exam[]; subjects: number[]; hasMore: boolean }>(
      '?page=' + next + (subject.value ? '&subject=' + subject.value : ''),
    )
    if (token !== generation) return
    if (!props.teacherSubjects && subject.value && !data.subjects.includes(subject.value)) {
      filterBy(0)
      return
    }
    filters.value = props.teacherSubjects ? data.subjects : data.subjects.length ? [0, ...data.subjects] : []
    rows.value = next === 1 ? data.items : [...rows.value, ...data.items]
    page.value = next
    more.value = data.hasMore
  } catch {
    if (token === generation) error.value = rows.value.length ? '试卷列表未能刷新。' : '暂时无法读取考试档案。'
  } finally {
    if (token === generation) loading.value = false
  }
}
function filterBy(id: number) {
  subject.value = id
  if (props.teacherSubjects) emit('subject', id)
  rows.value = []
  more.value = false
  void list()
}
function view() { return root.value?.closest('.portal-view') }
function open(exam: Exam, changed = false) {
  if (!selected.value) scroll = view()?.scrollTop ?? 0
  dirty ||= changed
  selected.value = exam
  void nextTick(() => {
    root.value?.querySelector<HTMLButtonElement>('.back')?.focus({ preventScroll: true })
    view()?.scrollTo(0, 0)
  })
}
async function choose(exam: Exam) {
  lastRecord = document.activeElement instanceof HTMLElement ? document.activeElement : null
  const token = generation
  opening.value = true
  error.value = ''
  try {
    const detail = await read<Exam>('/' + exam.id)
    if (token !== generation) return
    if (props.teacherSubjects && detail.subject !== subject.value) return clearTeacherArchive()
    open(detail)
  } catch {
    if (token === generation) error.value = '无法打开试卷，请刷新列表。'
  } finally { opening.value = false }
}
function applyScores(id: string, values: ExamScore) {
  if (selected.value?.id !== id) return
  Object.assign(selected.value, values)
  const row = rows.value.find(item => item.id === id)
  if (row) Object.assign(row, values)
}
function requestBack() {
  if (reportPane.value?.dirty) discard.value = true
  else back()
}
function back() {
  selected.value = null
  if (dirty) {
    lastRecord = null
    dirty = false
    scroll = 0
    void list()
  }
  void nextTick(() => {
    lastRecord?.focus({ preventScroll: true })
    lastRecord = null
    view()?.scrollTo(0, scroll)
  })
}
async function refresh() {
  if (!selected.value) await list()
  else if (props.teacherSubjects) {
    selected.value = null
    await list()
  }
}
onBeforeMount(() => void list())
onBeforeUnmount(() => { generation++; life.abort() })
defineExpose({ open, back, refresh, markChanged: () => { dirty = true } })
</script>

<style scoped>
.section-scores { flex-basis: 100%; font-variant-numeric: tabular-nums; color: var(--ink-soft); }
.exams { overflow-anchor: none; container-type: inline-size; gap: 12px; }
#paper-panel { min-width: 0; }
.paper-tabs { display: flex; gap: 18px; border-bottom: 1px solid var(--line); }
.paper-tabs button { padding: 0 2px; min-height: 44px; background: transparent; border: 0; border-bottom: 3px solid transparent; font: inherit; font-size: 14px; cursor: pointer; color: var(--ink-soft); }
.paper-tabs button[aria-selected="true"] { border-color: var(--color-brand); color: var(--color-brand); font-weight: 650; }
.paper-tabs button:hover { color: var(--color-brand); }
.paper-list { display: grid; gap: 16px; min-width: 0; }
.toolbar, .topline, .heading, .record { display: flex; align-items: center; gap: 10px; }
.toolbar, .topline, .heading { justify-content: space-between; flex-wrap: wrap; }
.heading h2 { margin: 0; font: 600 19px/1.4 var(--font-display); overflow-wrap: anywhere; }
.record .meta > * { white-space: nowrap; }
.more { border-radius: var(--radius-full); padding: 7px 14px; background: var(--paper-high); border: 1px solid var(--line); color: var(--ink-soft); font-size: 13px; cursor: pointer; }
.month { display: grid; gap: 10px; min-width: 0; }
ul { padding: 0; margin: 0; list-style: none; overflow: hidden; }
li + li { border-top: 1px solid var(--line); }
.record { width: 100%; padding: 12px 14px; border: 0; background: transparent; color: var(--ink); text-align: left; cursor: pointer; font: inherit; }
.record:hover { background: color-mix(in srgb, var(--color-brand) 5%, transparent); }
.record svg { color: var(--ink-muted); flex: none; }
.topline {
  position: sticky;
  top: 0;
  z-index: 4;
  gap: 6px;
  padding-block: 7px;
  border-bottom: 1px solid var(--line);
  background: var(--paper);
}
.heading { padding-block: 4px; }
.heading h2 { text-wrap: balance; font-size: clamp(21px, 3cqi, 28px); letter-spacing: .025em; }
.heading .summary { flex-basis: min(55%, 240px); }
.summary { min-width: 0; flex: 1; display: grid; gap: 6px; }
.summary strong { overflow: hidden; text-overflow: ellipsis; white-space: nowrap; font: 600 16px/1.4 var(--font-display); }
.meta, .hint { font-size: 13px; color: var(--ink-muted); }
.score-figure { color: var(--ink-muted); font: 500 14px/1.4 var(--font-sans); font-variant-numeric: tabular-nums; }
.score-figure b { color: var(--color-brand); font: 600 clamp(30px, 4cqi, 40px)/1 var(--font-display); }
.score { color: var(--color-brand); font: 13px var(--font-sans); }
.score b { font: 600 20px var(--font-display); }
.detail-body, .detail-side { display: grid; gap: 14px; min-width: 0; align-items: start; }
@container (min-width: 660px) {
  .heading { padding-block: 10px; }
  .detail-body.split { grid-template-columns: minmax(0, 1.7fr) minmax(275px, 1fr); gap: 22px; }
  .detail-side { position: sticky; top: 68px; }
}
@container (max-width: 330px) {
  .heading h2 { font-size: 19px; }
  .score-figure { font-size: 12px; }
  .score-figure b { font-size: 26px; }
}
@container (max-width: 420px) {
  .record { padding: 10px; gap: 8px; }
  .meta { --facts-gap: 12px; font-size: 12px; }
  .summary strong { display: -webkit-box; -webkit-box-orient: vertical; -webkit-line-clamp: 2; font-size: 15px; white-space: normal; text-wrap: balance; }
}
</style>
