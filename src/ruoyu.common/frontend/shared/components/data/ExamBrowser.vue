<template>
  <section ref="root" class="ip-page exams" aria-label="考试档案">
    <div v-show="!selected" class="paper-list">
      <slot name="upload" />
      <div class="toolbar ip-section-head">
        <h2 class="ip-section-title">已存试卷</h2>
        <div v-if="filters.length" class="filters" role="group" aria-label="按学科筛选">
          <button v-for="id in filters" :key="id" type="button" :aria-pressed="subject === id" @click="filterBy(id)">
            {{ subjectName(id) }}
          </button>
        </div>
      </div>
      <SkeletonCard v-if="!rows.length && loading" variant="homework-rows" :count="3" />
      <p v-else-if="!rows.length && !error" class="hint">暂无{{ subject ? subjectName(subject) : '' }}考试档案。</p>
      <section v-for="(group, i) in groups" :key="group.month + i" class="month">
        <h3>{{ group.label }}</h3>
        <ul class="ip-panel">
          <li v-for="exam in group.items" :key="exam.id">
            <button type="button" class="record" :disabled="busy || opening" @click="choose(exam)">
              <ExamCover :path="base + '/' + exam.id" :fetcher="fetcher" @unavailable="coverUnavailable(exam, $event)" />
              <span class="summary">
                <strong>{{ exam.title || '未命名试卷' }}</strong>
                <span class="meta">
                  <span v-if="exam.subject" class="subject-tag">{{ subjectName(exam.subject) }}</span>
                  <span v-if="exam.examDate">{{ dayLabel(exam.examDate + 'T00:00:00') }}</span>
                  <span>{{ exam.pageCount }} 页</span>
                  <span v-if="sectionText(exam)" class="section-scores">{{ sectionText(exam) }}</span>
                  <span v-if="!teacherSubjects && exam.resultIncorrect != null">判错 {{ exam.resultIncorrect }} 题</span>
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
      <p v-if="loading && rows.length" class="hint" role="status">正在读取考试档案…</p>
      <button v-if="more && !loading" type="button" class="more" @click="list(page + 1)">查看更多考试</button>
    </div>
    <template v-if="selected">
      <div class="topline">
        <button class="back" type="button" :disabled="busy" @click="back">
          <svg width="18" height="18" viewBox="0 0 24 24" fill="none" stroke="currentColor"
            stroke-width="2.2" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true">
            <path d="M20 12H4m7-7-7 7 7 7"/>
          </svg>
          返回试卷列表
        </button>
        <slot name="actions" />
      </div>
      <header class="heading">
        <div class="summary">
          <h2>{{ selected.title || '未命名试卷' }}</h2>
          <div class="meta">
            <span v-if="selected.subject" class="subject-tag">{{ subjectName(selected.subject) }}</span>
            <span v-if="selected.examDate">{{ dayLabel(selected.examDate + 'T00:00:00') }} {{ weekday(selected.examDate) }}</span>
            <span class="page-total">{{ selected.pageCount }} 页原卷</span>
            <slot name="status" />
            <span v-if="sectionText(selected)" class="section-scores">{{ sectionText(selected) }}</span>
          </div>
        </div>
        <strong v-if="selected.score != null || selected.maxScore != null" class="score-figure">
          <template v-if="selected.score != null"><b>{{ selected.score }}</b> {{ selected.maxScore != null ? '/ ' + selected.maxScore + ' 分' : '分' }}</template>
          <template v-else>{{ scoreText(selected) }}</template>
        </strong>
      </header>
      <TeacherExamScore v-if="teacherSubjects && selected.scoreToken" :key="selected.id" :exam="selected"
        :path="base + '/' + selected.id" :fetcher="fetchPaper" @saved="applyScores" />
      <div class="detail-body" :class="{ split: !!$slots.side }">
        <ExamGallery :exam="selected" :key="selected.id" :path="base + '/' + selected.id" :count="selected.pageCount" :fetcher="fetchPaper" annotations>
          <template v-if="$slots.editor" #editor="editor"><slot name="editor" v-bind="editor" /></template>
        </ExamGallery>
        <aside v-if="$slots.side" class="detail-side"><slot name="side" /></aside>
      </div>
      <slot name="below" />
    </template>
  </section>
</template>

<script setup lang="ts">
import { computed, nextTick, onBeforeMount, onBeforeUnmount, ref } from 'vue'
import SkeletonCard from '../common/SkeletonCard.vue'
import ExamCover from './ExamCover.vue'
import TeacherExamScore from './TeacherExamScore.vue'
import ExamGallery from './ExamGallery.vue'
import { dayLabel } from '../../utils/dateTime'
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
.paper-list { display: grid; gap: 16px; min-width: 0; }
.toolbar, .topline, .heading, .record, .meta, .filters, .back { display: flex; align-items: center; gap: 10px; }
.toolbar, .topline, .heading { justify-content: space-between; flex-wrap: wrap; }
.heading h2 { margin: 0; font: 600 19px/1.4 var(--font-display); overflow-wrap: anywhere; }
h3 { margin: 0 0 7px 2px; font: 500 13px/1.5 var(--font-sans); color: var(--color-text-tertiary); }
.filters, .meta { flex-wrap: wrap; gap: 6px 10px; }
.filters button, .more { border-radius: var(--radius-full); padding: 7px 14px; background: var(--paper-high); border: 1px solid var(--line); color: var(--ink-soft); font-size: 13px; cursor: pointer; }
.filters button[aria-pressed=true] { color: var(--paper-high); background: var(--color-brand); border-color: var(--color-brand); }
.month { min-width: 0; }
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
.back {
  min-height: 44px;
  gap: 9px;
  padding: 0;
  border: 0;
  border-radius: var(--radius-sm);
  color: var(--color-brand);
  background: transparent;
  font: 600 15px/1.4 var(--font-sans);
  cursor: pointer;
}
.back svg {
  box-sizing: border-box;
  width: 32px;
  height: 32px;
  padding: 7px;
  border-radius: var(--radius-full);
  color: var(--paper-high);
  background: var(--color-brand);
  box-shadow: var(--shadow-active);
}
.back:hover:not(:disabled) svg { background: var(--color-brand-light); }
.back:focus-visible { outline: 2px solid var(--color-brand); outline-offset: 3px; }
.back:disabled { opacity: .55; cursor: default; }
.heading { padding-block: 4px; }
.heading h2 { text-wrap: balance; font-size: clamp(21px, 3cqi, 28px); letter-spacing: .025em; }
.heading .summary { flex-basis: min(55%, 240px); }
.heading .page-total:not(:first-child)::before {
  content: "";
  display: inline-block;
  vertical-align: middle;
  width: 3px;
  height: 3px;
  margin-right: 8px;
  border-radius: 50%;
  background: currentColor;
}
.summary { min-width: 0; flex: 1; display: grid; gap: 6px; }
.summary strong { overflow: hidden; text-overflow: ellipsis; white-space: nowrap; font: 600 16px/1.4 var(--font-display); }
.meta, .hint { font-size: 13px; color: var(--ink-muted); }
.subject-tag { color: var(--color-brand); font-size: 12px; font-weight: 600; padding: 2px 7px; border-radius: 5px; background: color-mix(in srgb, var(--color-brand) 9%, var(--paper-high)); }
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
  .meta { gap: 4px 7px; font-size: 12px; }
  .summary strong { font-size: 15px; }
}
</style>
