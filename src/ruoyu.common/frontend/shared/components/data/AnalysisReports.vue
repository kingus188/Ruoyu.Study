<template>
  <section ref="root" class="ip-page analysis-archive" aria-label="学情分析" :aria-busy="busy">
    <template v-if="!detail">
      <div class="toolbar">
        <div v-if="options.length > 1" class="subjects" role="group" aria-label="按学科筛选">
          <button v-for="n in options" :key="n" type="button" :aria-pressed="subject === n" @click="chooseSubject(n)">
            {{ subjectName(n) }}
          </button>
        </div>
        <h2 v-else class="toolbar-title">{{ subjectName(options[0] ?? 0) }}学情分析</h2>
        <form class="term" role="search" @submit.prevent="applyTerm">
          <svg class="term-icon" width="16" height="16" viewBox="0 0 24 24" fill="none" stroke="currentColor"
            stroke-width="1.9" stroke-linecap="round" aria-hidden="true"><circle cx="11" cy="11" r="6.5"/><path d="m16 16 4 4"/></svg>
          <input v-model.trim="term" type="search" aria-label="学期" placeholder="按学期筛选，如 八年级上学期"
            maxlength="64" enterkeyhint="search" :list="termList" autocomplete="off" />
          <button v-if="term" type="button" class="term-clear" aria-label="清除学期" @click="clearTerm">
            <svg width="14" height="14" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2.2"
              stroke-linecap="round" aria-hidden="true"><path d="m7 7 10 10M17 7 7 17"/></svg>
          </button>
          <button type="submit" class="term-apply">筛选</button>
          <datalist :id="termList">
            <option v-for="name in knownTerms" :key="name" :value="name" />
          </datalist>
        </form>
      </div>
      <p v-if="activeTerm" class="active-filter">
        <span>学期</span><strong>{{ activeTerm }}</strong>
        <button type="button" aria-label="取消学期筛选" @click="clearTerm">
          <svg width="12" height="12" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2.4"
            stroke-linecap="round" aria-hidden="true"><path d="m7 7 10 10M17 7 7 17"/></svg>
        </button>
      </p>

      <p v-if="error" class="ip-alert" role="alert">{{ error }} <button type="button" @click="retry">重新加载</button></p>
      <SkeletonCard v-if="busy && !rows.length" variant="homework-rows" :count="3" />
      <div v-else-if="!rows.length && !error" class="empty">
        <span class="empty-mark" aria-hidden="true">
          <svg width="26" height="26" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.6"
            stroke-linecap="round" stroke-linejoin="round"><path d="M4 20V10m6 10V4m6 16v-7m4 7H2"/></svg>
        </span>
        <strong>{{ filtered ? '没有符合条件的学情分析' : '还没有学情分析' }}</strong>
        <p>{{ filtered ? '换个学科或学期试试。' : '分析完成后，报告会按学期出现在这里。' }}</p>
        <button v-if="filtered" type="button" class="empty-reset" @click="resetFilters">查看全部</button>
      </div>

      <section v-for="(group, i) in groups" :key="group.term + i" class="term-group">
        <h3><span>{{ group.term || '未注明学期' }}</span><small>{{ group.items.length }} 份</small></h3>
        <ul class="ip-panel">
          <li v-for="row in group.items" :key="row.id">
            <button type="button" class="report" :data-report="row.id" :aria-busy="opening === row.id" @click="choose(row)">
              <span class="seal" aria-hidden="true">{{ subjectName(row.subject).slice(0, 1) }}</span>
              <span class="report-body">
                <span class="meta">
                  <span class="subject-tag">{{ subjectName(row.subject) }}</span>
                  <time :datetime="row.analysisDate">{{ dateText(row.analysisDate) }}</time>
                  <span v-if="row.revision > 1" class="revision-tag">第 {{ row.revision }} 版</span>
                </span>
                <strong>{{ row.title }}</strong>
                <span class="excerpt">{{ row.summary }}</span>
              </span>
              <span class="go" aria-hidden="true">
                <span v-if="opening === row.id" class="spinner"></span>
                <svg v-else width="16" height="16" viewBox="0 0 24 24" fill="none" stroke="currentColor"
                  stroke-width="1.9" stroke-linecap="round" stroke-linejoin="round"><path d="m9 6 6 6-6 6"/></svg>
              </span>
            </button>
          </li>
        </ul>
      </section>
      <p v-if="busy && rows.length && !opening" class="loading" role="status"><span class="spinner" aria-hidden="true"></span>正在读取档案…</p>
      <button v-if="more && !busy" type="button" class="more" @click="list(page + 1)">查看更多分析</button>
    </template>

    <template v-else>
      <div class="topline" :class="{ 'is-stuck': stuck }" :style="{ '--stick-gap': stickGap + 'px' }">
        <button type="button" class="back" @click="back">
          <svg width="18" height="18" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2.2"
            stroke-linecap="round" stroke-linejoin="round" aria-hidden="true"><path d="M20 12H4m7-7-7 7 7 7"/></svg>
          返回列表
        </button>
        <span v-if="busy && !downloading" class="loading" role="status"><span class="spinner" aria-hidden="true"></span>正在读取档案…</span>
        <div class="version">
          <select aria-label="分析版本" :value="detail.revision" :disabled="busy"
            @change="open(detail.id, Number(($event.target as HTMLSelectElement).value))">
            <option v-for="v in detail.versions" :key="v.revision" :value="v.revision">
              第 {{ v.revision }} 版{{ v === detail.versions[0] ? ' · 最新' : '' }}
            </option>
          </select>
          <svg width="14" height="14" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2"
            stroke-linecap="round" stroke-linejoin="round" aria-hidden="true"><path d="m6 9 6 6 6-6"/></svg>
        </div>
      </div>
      <p v-if="error" class="ip-alert" role="alert">{{ error }} <button type="button" @click="retry">重新加载</button></p>

      <article :key="detail.id + ':' + detail.revision" class="report-detail" :class="{ 'is-stale': busy && !downloading }">
        <header class="heading">
          <p class="meta">
            <span class="subject-tag">{{ subjectName(detail.subject) }}</span>
            <span>{{ detail.term }}</span>
            <time :datetime="detail.analysisDate">{{ dateText(detail.analysisDate) }} {{ weekday(detail.analysisDate) }}</time>
          </p>
          <h2>{{ detail.body.title }}</h2>
          <p v-if="detail.versions.length > 1" class="revision">
            <svg width="15" height="15" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.8"
              stroke-linecap="round" stroke-linejoin="round" aria-hidden="true"><path d="M20 11a8 8 0 1 0-2.3 5.7M20 4v7h-7"/></svg>
            <b>第 {{ detail.revision }} 版</b><span>{{ reason }}</span>
          </p>
        </header>

        <section class="overview" aria-label="分析概要">
          <p class="lead">{{ detail.body.summary }}</p>
          <p v-if="detail.body.scope" class="scope">
            <svg width="15" height="15" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.8"
              stroke-linecap="round" stroke-linejoin="round" aria-hidden="true"><rect x="4" y="3" width="16" height="18" rx="2"/><path d="M8 8h8M8 12h8M8 16h5"/></svg>
            <span class="label">分析范围</span><span>{{ detail.body.scope }}</span>
          </p>
        </section>

        <section v-if="detail.body.findings.length" class="findings">
          <h3 class="section-title"><span>主要发现</span><small>{{ detail.body.findings.length }} 项</small></h3>
          <ol>
            <li v-for="(item, i) in detail.body.findings" :key="i" class="finding">
              <span class="index" aria-hidden="true">{{ String(i + 1).padStart(2, '0') }}</span>
              <div class="finding-body">
                <h4>{{ item.title }}</h4>
                <p class="assessment">{{ item.assessment }}</p>
                <dl v-if="item.direction || item.nextQuestion" class="advice">
                  <div v-if="item.direction" class="tip">
                    <dt>
                      <svg width="14" height="14" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2"
                        stroke-linecap="round" stroke-linejoin="round" aria-hidden="true"><path d="M5 12h14m-6-6 6 6-6 6"/></svg>
                      改进方向
                    </dt>
                    <dd>{{ item.direction }}</dd>
                  </div>
                  <div v-if="item.nextQuestion" class="tip tip--question">
                    <dt>
                      <svg width="14" height="14" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2"
                        stroke-linecap="round" stroke-linejoin="round" aria-hidden="true"><circle cx="12" cy="12" r="9"/><path d="M9.5 9.2a2.6 2.6 0 0 1 5 .9c0 1.7-2.5 2.2-2.5 3.9M12 17h.01"/></svg>
                      下次留意
                    </dt>
                    <dd>{{ item.nextQuestion }}</dd>
                  </div>
                </dl>
                <details v-if="item.facts || item.changeIf || item.material" class="evidence">
                  <summary>
                    查看依据与判断条件
                    <svg width="14" height="14" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2"
                      stroke-linecap="round" stroke-linejoin="round" aria-hidden="true"><path d="m6 9 6 6 6-6"/></svg>
                  </summary>
                  <dl>
                    <div v-if="item.facts"><dt>依据</dt><dd>{{ item.facts }}</dd></div>
                    <div v-if="item.changeIf"><dt>何时调整</dt><dd>{{ item.changeIf }}</dd></div>
                    <div v-if="item.material"><dt>对应材料</dt><dd>{{ item.material }}</dd></div>
                  </dl>
                </details>
              </div>
            </li>
          </ol>
        </section>

        <section v-if="detail.files.length" class="materials">
          <h3 class="section-title"><span>本版资料</span><small>{{ detail.files.length }} 份</small></h3>
          <ul>
            <li v-for="f in detail.files" :key="f.id" class="file">
              <div class="file-row">
                <span class="file-icon" :class="'is-' + f.purpose" aria-hidden="true">PDF</span>
                <span class="file-name">
                  <strong>{{ f.name }}</strong>
                  <small>{{ purposes[f.purpose] || '资料' }}<template v-if="f.audience === 'teacher'"> · 仅教师可见</template></small>
                </span>
                <button type="button" class="download" :disabled="busy" @click="download(f)">
                  <span v-if="downloading === f.id" class="spinner" aria-hidden="true"></span>
                  <svg v-else width="15" height="15" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2"
                    stroke-linecap="round" stroke-linejoin="round" aria-hidden="true"><path d="M12 4v11m-5-5 5 5 5-5M5 20h14"/></svg>
                  下载
                </button>
              </div>
              <div v-if="f.purpose === 'exercise' && f.audience === 'student' && $slots.exercise" class="file-extra">
                <slot name="exercise" :file="f" :report="detail" :busy="busy" />
              </div>
            </li>
          </ul>
        </section>

        <button v-if="detail.previousReport && detail.previousRevision" type="button" class="previous"
          :disabled="busy" @click="open(detail.previousReport, detail.previousRevision)">
          <span class="previous-mark" aria-hidden="true">
            <svg width="17" height="17" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.8"
              stroke-linecap="round" stroke-linejoin="round"><path d="M3 11a9 9 0 1 1 3 7M3 4v7h7M12 7v5l3 2"/></svg>
          </span>
          <strong>查看上一轮分析</strong>
          <svg width="18" height="18" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2"
            stroke-linecap="round" stroke-linejoin="round" aria-hidden="true"><path d="M4 12h16m-7-7 7 7-7 7"/></svg>
        </button>
      </article>
    </template>
  </section>
</template>

<script setup lang="ts">
import { computed, nextTick, onBeforeUnmount, onMounted, ref, useId, watch } from 'vue'
import SkeletonCard from '../common/SkeletonCard.vue'
import type { EmendaFetcher } from '../../types/emenda'
import { dayLabel, weekdayLabel } from '../../utils/dateTime'
import { subjectName, subjects } from '../../utils/examArchive'

interface Report {
  id: string
  term: string
  subject: number
  analysisDate: string
  revision: number
}
interface Row extends Report { title: string; summary: string }
interface Material {
  id: string
  name: string
  purpose: string
  audience: string
  homeworkId?: string | null
  publicationPending?: boolean
}
interface Finding {
  title: string
  assessment: string
  facts?: string
  direction?: string
  changeIf?: string
  nextQuestion?: string
  material?: string
}
interface Detail extends Report {
  versions: { revision: number; reason: string }[]
  previousReport?: string
  previousRevision?: number
  files: Material[]
  body: { title: string; summary: string; scope: string; findings: Finding[] }
}

const props = defineProps<{
  studentId: string
  fetcher: EmendaFetcher
  teacherSubjects?: number[]
  initialSubject?: number | null
}>()
const emit = defineEmits<{ subject: [id: number] }>()
const options = props.teacherSubjects ?? subjects.map((_, index) => index)
const subject = ref(props.initialSubject && options.includes(props.initialSubject) ? props.initialSubject : options[0] ?? 0)
const term = ref('')
const activeTerm = ref('')
// The first read starts on mount; open on the loading state rather than an empty archive.
const busy = ref(true)
const error = ref('')
const rows = ref<Row[]>([])
const detail = ref<Detail | null>(null)
const page = ref(1)
const more = ref(false)
const opening = ref('')
const downloading = ref('')
const root = ref<HTMLElement>()
const termList = useId()
// Terms seen in this archive, offered as suggestions because the filter matches a term exactly.
const knownTerms = ref<string[]>([])
const filtered = computed(() => !!activeTerm.value || (!props.teacherSubjects && subject.value !== 0))
// The server lists newest first, so consecutive rows of one term share a group.
const groups = computed(() => {
  const result: { term: string; items: Row[] }[] = []
  for (const row of rows.value) {
    const last = result[result.length - 1]
    if (last?.term === row.term) last.items.push(row)
    else result.push({ term: row.term, items: [row] })
  }
  return result
})
const reason = computed(() => detail.value?.versions.find(v => v.revision === detail.value?.revision)?.reason)
const purposes: Record<string, string> = { report: '报告', exercise: '练习', answer: '答案', notes: '参考' }
const dateText = (date: string) => dayLabel(date + 'T00:00:00')
const weekday = (date: string) => weekdayLabel(date + 'T00:00:00')
const base = '/api/students/' + encodeURIComponent(props.studentId) + '/analysis-reports'
let current: AbortController | undefined
let retryRead: (() => Promise<void>) | undefined
let listScroll = 0
let lastRow = ''
function view() { return root.value?.closest('.portal-view') }
// The portal view pads its top, so a bar stuck at top: 0 would leave that band open above it.
// The bar sticks that much higher, flush with the view's edge, and casts a soft edge while stuck.
const stuck = ref(false)
const stickGap = ref(0)
let scroller: Element | null | undefined
function trackStick() {
  const bar = root.value?.querySelector<HTMLElement>('.topline')
  if (!bar || !scroller) { stuck.value = false; return }
  stickGap.value = parseFloat(getComputedStyle(scroller).paddingTop) || 0
  stuck.value = scroller.scrollTop > 0 && bar.getBoundingClientRect().top - scroller.getBoundingClientRect().top <= 0.5
}
let stickFrame = 0
function scheduleStick() {
  cancelAnimationFrame(stickFrame)
  stickFrame = requestAnimationFrame(trackStick)
}
watch(detail, () => nextTick(scheduleStick))
function retry() {
  return retryRead ? retryRead() : refresh()
}
function clear() {
  rows.value = []
  detail.value = null
  more.value = false
}
async function read(path: string, query: URLSearchParams, apply: (response: Response) => Promise<() => void>) {
  current?.abort()
  current = new AbortController()
  const { signal } = current
  retryRead = undefined
  const repeat = () => read(path, query, apply)
  error.value = ''
  busy.value = true
  if (subject.value) query.set('subject', String(subject.value))
  try {
    const response = await props.fetcher(base + path + '?' + query, { signal, cache: 'no-store' })
    if (signal.aborted) return
    if (!response.ok) {
      if ([401, 403, 404].includes(response.status)) clear()
      else retryRead = repeat
      error.value = response.status === 503 ? '学情分析服务暂不可用。' : '无法读取这份档案。'
      return
    }
    const update = await apply(response)
    if (!signal.aborted) update()
  } catch {
    if (!signal.aborted) {
      retryRead = repeat
      error.value = '读取失败，请检查网络。'
    }
  } finally {
    if (!signal.aborted) busy.value = false
  }
}
function list(n: number) {
  const query = new URLSearchParams({ page: String(n) })
  if (activeTerm.value) query.set('term', activeTerm.value)
  return read('', query, async response => {
    const data: { items: Row[]; hasMore: boolean } = await response.json()
    return () => {
      rows.value = n === 1 ? data.items : [...rows.value, ...data.items]
      more.value = data.hasMore
      page.value = n
      for (const row of data.items) if (row.term && !knownTerms.value.includes(row.term)) knownTerms.value.push(row.term)
    }
  })
}
function changeSubject() {
  if (props.teacherSubjects) emit('subject', subject.value)
  void refresh()
}
function chooseSubject(n: number) {
  if (n === subject.value && !error.value) return
  subject.value = n
  changeSubject()
}
function applyTerm() {
  void refresh()
}
function clearTerm() {
  term.value = ''
  if (activeTerm.value) void refresh()
}
function resetFilters() {
  term.value = ''
  if (!props.teacherSubjects) subject.value = 0
  changeSubject()
}
function open(id: string, n: number) {
  const from = detail.value?.id
  return read('/' + id + '/revisions/' + n, new URLSearchParams(), async response => {
    const result: Detail = await response.json()
    return () => {
      detail.value = result
      // A different report starts at its top; another version of the same one keeps the reader's place.
      if (from !== result.id) void nextTick(() => view()?.scrollTo(0, 0))
    }
  })
}
async function choose(row: Row) {
  listScroll = view()?.scrollTop ?? 0
  lastRow = row.id
  opening.value = row.id
  await open(row.id, row.revision)
  if (opening.value === row.id) opening.value = ''
  if (detail.value) void nextTick(() => root.value?.querySelector<HTMLButtonElement>('.back')?.focus({ preventScroll: true }))
}
async function download(file: Material) {
  const item = detail.value
  if (!item) return
  downloading.value = file.id
  await read('/' + item.id + '/revisions/' + item.revision + '/files/' + file.id, new URLSearchParams(), async response => {
    const bytes = await response.blob()
    return () => {
      const link = document.createElement('a')
      link.href = URL.createObjectURL(bytes)
      link.download = file.name
      link.click()
      setTimeout(() => URL.revokeObjectURL(link.href), 30000)
    }
  })
  if (downloading.value === file.id) downloading.value = ''
}
function back() {
  current?.abort()
  retryRead = undefined
  error.value = ''
  busy.value = false
  opening.value = ''
  downloading.value = ''
  detail.value = null
  void nextTick(() => {
    // The list renders afresh, so find the opened row again by its report.
    if (lastRow) root.value?.querySelector<HTMLElement>(`.report[data-report="${CSS.escape(lastRow)}"]`)?.focus({ preventScroll: true })
    lastRow = ''
    view()?.scrollTo(0, listScroll)
  })
}
function refresh() {
  if (detail.value) return open(detail.value.id, detail.value.revision)
  clear()
  activeTerm.value = term.value
  return list(1)
}
onMounted(() => {
  scroller = view()
  scroller?.addEventListener('scroll', scheduleStick, { passive: true })
  void refresh()
})
onBeforeUnmount(() => {
  current?.abort()
  cancelAnimationFrame(stickFrame)
  scroller?.removeEventListener('scroll', scheduleStick)
})
defineExpose({ refresh })
</script>

<style scoped>
.analysis-archive { container-type: inline-size; gap: 14px; color: var(--color-text-primary); overflow-wrap: anywhere; }
.analysis-archive :is(h2, h3, h4, p, dl, dd, ol, ul) { margin: 0; }
.analysis-archive button { font: inherit; cursor: pointer; }
.analysis-archive button:disabled { cursor: default; }
.analysis-archive :focus-visible { outline: 2px solid var(--color-brand); outline-offset: 2px; }

/* List toolbar: subject pills and the term search */
.toolbar { display: grid; gap: 10px; min-width: 0; }
.subjects {
  display: flex; gap: 6px; min-width: 0; overflow-x: auto; scrollbar-width: none;
  margin-inline: -2px; padding: 2px;
  -webkit-mask-image: linear-gradient(to right, #000 calc(100% - 28px), transparent);
  mask-image: linear-gradient(to right, #000 calc(100% - 28px), transparent);
}
.subjects::-webkit-scrollbar { display: none; }
.toolbar-title { font: 600 19px/1.4 var(--font-display); letter-spacing: .03em; }
.subjects button {
  flex: none; min-height: 34px; padding: 0 14px; border: 1px solid var(--line); border-radius: var(--radius-full);
  background: var(--paper-high); color: var(--ink-soft); font-size: 13px; white-space: nowrap;
  transition: background-color .18s ease, border-color .18s ease, color .18s ease;
}
.subjects button:hover:not([aria-pressed=true]) { border-color: var(--color-border-hover); color: var(--ink); }
.subjects button[aria-pressed=true] { border-color: var(--color-brand); background: var(--color-brand); color: var(--paper-high); font-weight: 600; }
.term {
  position: relative; display: flex; align-items: center; gap: 2px; min-width: 0; height: 42px; padding: 0 4px 0 12px;
  border: 1px solid var(--line); border-radius: var(--radius-full); background: var(--paper-high);
  transition: border-color .18s ease, box-shadow .18s ease;
}
.term:focus-within { border-color: var(--color-brand-lighter); box-shadow: 0 0 0 3px color-mix(in srgb, var(--color-brand) 13%, transparent); }
.term-icon { flex: none; color: var(--ink-muted); }
.term input {
  flex: 1; min-width: 0; height: 100%; padding: 0 8px; border: 0; background: transparent; color: var(--ink);
  font: inherit; font-size: 16px; outline: none; appearance: none;
}
.term input::placeholder { color: var(--color-text-muted); font-size: 14px; }
.term input::-webkit-search-cancel-button { display: none; }
.term-clear {
  display: grid; place-items: center; flex: none; width: 30px; height: 30px; padding: 0; border: 0; border-radius: 50%;
  background: transparent; color: var(--ink-muted);
}
.term-clear:hover { background: var(--color-surface-subtle); color: var(--ink); }
.term-apply {
  flex: none; height: 32px; padding: 0 14px; border: 0; border-radius: var(--radius-full);
  background: var(--color-brand); color: var(--paper-high); font-size: 13px; font-weight: 600;
  transition: background-color .18s ease;
}
.term-apply:hover { background: var(--color-brand-light); }
.active-filter {
  display: inline-flex; align-items: center; gap: 6px; width: fit-content; max-width: 100%; min-height: 30px;
  padding: 0 4px 0 12px; border-radius: var(--radius-full);
  background: color-mix(in srgb, var(--color-brand) 9%, var(--paper-high)); color: var(--color-brand); font-size: 13px;
}
.active-filter span { color: var(--ink-muted); }
.active-filter strong { min-width: 0; font-weight: 600; }
.active-filter button {
  display: grid; place-items: center; width: 24px; height: 24px; padding: 0; border: 0; border-radius: 50%;
  background: transparent; color: inherit;
}
.active-filter button:hover { background: color-mix(in srgb, var(--color-brand) 14%, transparent); }

/* Report rows, grouped by term */
.term-group { display: grid; gap: 8px; min-width: 0; animation: reports-in .32s var(--ease-out-quart) both; }
.term-group h3 { display: flex; align-items: baseline; gap: 8px; padding-inline: 2px; font: 600 14px/1.5 var(--font-display); color: var(--ink-soft); letter-spacing: .04em; }
.term-group h3 small, .section-title small { color: var(--ink-muted); font: 500 12px var(--font-sans); letter-spacing: 0; }
.term-group ul { padding: 0; list-style: none; overflow: hidden; }
.term-group li + li { border-top: 1px solid var(--line); }
.report {
  display: flex; align-items: flex-start; gap: 14px; width: 100%; padding: 16px 16px 16px 18px; border: 0;
  background: transparent; color: var(--ink); text-align: left; transition: background-color .18s ease;
}
.report:hover { background: color-mix(in srgb, var(--color-brand) 5%, transparent); }
.report:active { background: color-mix(in srgb, var(--color-brand) 8%, transparent); }
.report:focus-visible { outline-offset: -3px; }
.seal {
  display: grid; place-items: center; flex: none; width: 40px; height: 40px; margin-top: 2px; border-radius: 12px;
  background: color-mix(in srgb, var(--color-brand) 10%, var(--paper-high)); color: var(--color-brand);
  box-shadow: inset 0 0 0 1px color-mix(in srgb, var(--color-brand) 16%, transparent);
  font: 600 17px/1 var(--font-display);
}
.report-body { display: grid; gap: 5px; flex: 1; min-width: 0; }
.report-body strong { font: 600 16px/1.45 var(--font-display); letter-spacing: .02em; }
.excerpt {
  display: -webkit-box; -webkit-box-orient: vertical; -webkit-line-clamp: 2; overflow: hidden;
  color: var(--color-text-secondary); font-size: 13.5px; line-height: 1.7;
}
.meta { display: flex; flex-wrap: wrap; align-items: center; gap: 4px 10px; color: var(--ink-muted); font-size: 12.5px; font-variant-numeric: tabular-nums; }
.subject-tag { padding: 1px 7px; border-radius: 5px; background: color-mix(in srgb, var(--color-brand) 9%, var(--paper-high)); color: var(--color-brand); font-size: 12px; font-weight: 600; }
.revision-tag { padding: 0 7px; border: 1px solid var(--line); border-radius: var(--radius-full); color: var(--ink-soft); font-size: 11.5px; }
.go { display: grid; place-items: center; flex: none; width: 28px; height: 28px; align-self: center; border-radius: 50%; color: var(--ink-muted); transition: transform .2s var(--ease-out-quart), color .18s ease, background-color .18s ease; }
.report:hover .go { transform: translateX(2px); color: var(--color-brand); background: color-mix(in srgb, var(--color-brand) 9%, transparent); }
.more {
  align-self: center; min-height: 40px; padding: 0 22px; border: 1px solid var(--line); border-radius: var(--radius-full);
  background: var(--paper-high); color: var(--ink-soft); font-size: 13px; transition: border-color .18s ease, color .18s ease;
}
.more:hover { border-color: var(--color-brand-lighter); color: var(--color-brand); }
.loading { display: inline-flex; align-items: center; gap: 8px; color: var(--ink-muted); font-size: 13px; }
.analysis-archive > .loading { justify-self: center; align-self: center; padding: 6px 0; }
.empty {
  display: grid; justify-items: center; gap: 8px; padding: 44px 20px 40px; border: 1px dashed var(--line);
  border-radius: var(--radius-lg); background: color-mix(in srgb, var(--paper-high) 60%, transparent); text-align: center;
  animation: reports-in .32s var(--ease-out-quart) both;
}
.empty-mark {
  display: grid; place-items: center; width: 56px; height: 56px; margin-bottom: 6px; border-radius: 18px;
  background: color-mix(in srgb, var(--color-brand) 9%, var(--paper-high)); color: var(--color-brand);
}
.empty strong { font: 600 16px/1.5 var(--font-display); }
.empty p { color: var(--ink-muted); font-size: 13px; }
.empty-reset {
  margin-top: 8px; min-height: 36px; padding: 0 18px; border: 1px solid var(--color-brand-lighter); border-radius: var(--radius-full);
  background: var(--paper-high); color: var(--color-brand); font-size: 13px; font-weight: 600;
}
.empty-reset:hover { background: color-mix(in srgb, var(--color-brand) 7%, var(--paper-high)); }
.spinner {
  display: inline-block; width: 14px; height: 14px; border: 2px solid color-mix(in srgb, var(--color-brand) 22%, transparent);
  border-top-color: var(--color-brand); border-radius: 50%; animation: reports-spin .8s linear infinite;
}

/* Detail: sticky back bar and version picker */
.topline {
  position: sticky; top: calc(-1 * var(--stick-gap, 0px)); z-index: 4; display: flex; align-items: center; gap: 10px; padding-block: 7px;
  border-bottom: 1px solid var(--line); background: var(--paper);
}
.topline.is-stuck {
  border-bottom-color: transparent;
  box-shadow: 0 12px 18px -16px rgba(32, 43, 38, .4);
}
.back {
  display: inline-flex; align-items: center; gap: 9px; min-height: 44px; margin-right: auto; padding: 0; border: 0;
  background: transparent; color: var(--color-brand); font: 600 15px/1.4 var(--font-sans);
}
.back svg {
  box-sizing: border-box; width: 32px; height: 32px; padding: 7px; border-radius: 50%;
  background: var(--color-brand); color: var(--paper-high); box-shadow: var(--shadow-active); transition: background-color .18s ease, transform .2s var(--ease-out-quart);
}
.back:hover svg { background: var(--color-brand-light); transform: translateX(-2px); }
.version { position: relative; display: flex; align-items: center; }
.version select {
  height: 36px; padding: 0 32px 0 14px; border: 1px solid var(--line); border-radius: var(--radius-full);
  background: var(--paper-high); color: var(--ink); font: 500 13px var(--font-sans); appearance: none; cursor: pointer;
  transition: border-color .18s ease;
}
.version select:hover:not(:disabled) { border-color: var(--color-border-hover); }
.version select:disabled { opacity: .6; cursor: default; }
.version svg { position: absolute; right: 12px; color: var(--ink-muted); pointer-events: none; }

/* Detail body */
.report-detail {
  display: grid; gap: 26px; min-width: 0; padding: clamp(18px, 4cqi, 36px); border: 1px solid var(--color-border);
  border-radius: var(--radius-xl); background: var(--paper-high); box-shadow: var(--shadow-rest);
  animation: reports-in .32s var(--ease-out-quart) both; transition: opacity .2s ease;
}
.report-detail.is-stale { opacity: .55; pointer-events: none; }
.heading { display: grid; gap: 10px; }
.heading h2 { font: 600 clamp(22px, 3.4cqi, 30px)/1.35 var(--font-display); letter-spacing: .03em; text-wrap: pretty; }
.revision {
  display: flex; flex-wrap: wrap; align-items: center; gap: 4px 8px; width: fit-content; max-width: 100%;
  padding: 6px 12px; border-radius: var(--radius-md); background: var(--color-accent-yellow-bg);
  color: var(--color-accent-yellow); font-size: 13px; line-height: 1.5;
}
.revision svg { flex: none; }
.revision span { color: var(--ink-soft); }
.overview { display: grid; gap: 12px; }
.lead {
  padding: 16px 18px; border-left: 3px solid var(--color-brand); border-radius: 4px var(--radius-md) var(--radius-md) 4px;
  background: color-mix(in srgb, var(--color-brand) 5%, var(--paper-high)); font-size: 16px; line-height: 1.85; white-space: pre-line;
}
.scope { display: flex; align-items: baseline; gap: 6px 8px; flex-wrap: wrap; color: var(--color-text-secondary); font-size: 13.5px; line-height: 1.7; }
.scope svg { flex: none; align-self: center; color: var(--ink-muted); }
.scope .label { color: var(--ink-muted); }
.section-title { display: flex; align-items: baseline; gap: 8px; margin-bottom: 4px; font: 600 17px/1.5 var(--font-display); letter-spacing: .04em; }
.findings, .materials { display: grid; gap: 12px; }
.findings ol, .materials ul { display: grid; gap: 12px; padding: 0; list-style: none; }
.finding {
  display: grid; grid-template-columns: auto minmax(0, 1fr); gap: 14px; padding: 18px 18px 18px 14px;
  border: 1px solid var(--line); border-radius: var(--radius-lg); background: var(--paper);
}
.index { min-width: 34px; color: var(--color-brand); font: 600 22px/1.3 var(--font-display); font-variant-numeric: tabular-nums; text-align: center; opacity: .85; }
.finding-body { display: grid; gap: 10px; min-width: 0; }
.finding h4 { font: 600 16px/1.5 var(--font-sans); }
.assessment { color: var(--color-text-secondary); font-size: 14.5px; line-height: 1.8; white-space: pre-line; }
.advice { display: grid; gap: 8px; }
.tip { display: grid; gap: 4px; padding: 10px 14px; border-radius: var(--radius-md); background: var(--color-accent-green-bg); }
.tip dt { display: inline-flex; align-items: center; gap: 6px; color: var(--color-brand); font-size: 12.5px; font-weight: 600; }
.tip dd { font-size: 14px; line-height: 1.75; white-space: pre-line; }
.tip--question { background: var(--color-accent-blue-bg); }
.tip--question dt { color: var(--color-accent-blue); }
.evidence { border-radius: var(--radius-md); }
.evidence summary {
  display: inline-flex; align-items: center; gap: 6px; width: fit-content; min-height: 32px; padding: 0 12px;
  border: 1px solid var(--line); border-radius: var(--radius-full); background: var(--paper-high); color: var(--ink-soft);
  font-size: 13px; list-style: none; cursor: pointer; transition: border-color .18s ease, color .18s ease;
}
.evidence summary::-webkit-details-marker { display: none; }
.evidence summary:hover { border-color: var(--color-border-hover); color: var(--ink); }
.evidence summary svg { color: var(--ink-muted); transition: transform .22s var(--ease-out-quart); }
.evidence[open] summary svg { transform: rotate(180deg); }
.evidence dl { display: grid; gap: 10px; margin-top: 10px; padding: 12px 14px; border-left: 2px solid var(--line); animation: reports-in .22s var(--ease-out-quart); }
.evidence dl div { display: grid; gap: 2px; }
.evidence dt { color: var(--ink-muted); font-size: 12px; font-weight: 600; letter-spacing: .04em; }
.evidence dd { color: var(--color-text-secondary); font-size: 13.5px; line-height: 1.75; white-space: pre-line; }

/* Materials */
.file { border: 1px solid var(--line); border-radius: var(--radius-lg); background: var(--paper); overflow: hidden; }
.file-row { display: flex; align-items: center; gap: 12px; padding: 12px 12px 12px 14px; }
.file-icon {
  display: grid; place-items: center; flex: none; width: 38px; height: 44px; border-radius: 6px 12px 6px 6px;
  background: var(--color-accent-red-bg); color: var(--color-accent-red); box-shadow: inset 0 0 0 1px var(--color-accent-red-border);
  font: 700 10px/1 var(--font-sans); letter-spacing: .04em;
}
.file-icon.is-exercise { background: var(--color-accent-green-bg); color: var(--color-brand); box-shadow: inset 0 0 0 1px var(--color-accent-green-border); }
.file-icon.is-answer, .file-icon.is-notes { background: var(--color-accent-blue-bg); color: var(--color-accent-blue); box-shadow: inset 0 0 0 1px var(--color-accent-blue-border); }
.file-name { display: grid; gap: 2px; flex: 1; min-width: 0; }
.file-name strong { overflow: hidden; font-size: 14.5px; font-weight: 600; text-overflow: ellipsis; white-space: nowrap; }
.file-name small { color: var(--ink-muted); font-size: 12px; }
.download {
  display: inline-flex; align-items: center; gap: 6px; flex: none; min-height: 36px; padding: 0 14px;
  border: 1px solid var(--line); border-radius: var(--radius-full); background: var(--paper-high); color: var(--color-brand);
  font-size: 13px; font-weight: 600; transition: border-color .18s ease, background-color .18s ease;
}
.download:hover:not(:disabled) { border-color: var(--color-brand-lighter); background: color-mix(in srgb, var(--color-brand) 7%, var(--paper-high)); }
.download:disabled { opacity: .6; }
.file-extra { padding: 12px 14px 4px; border-top: 1px dashed var(--line); background: color-mix(in srgb, var(--paper-high) 55%, transparent); }
.previous {
  display: flex; align-items: center; gap: 12px; width: 100%; padding: 12px 18px 12px 12px;
  border: 1px solid var(--line); border-radius: var(--radius-lg); background: var(--paper); color: var(--ink); text-align: left;
  transition: border-color .18s ease, background-color .18s ease;
}
.previous-mark { display: grid; place-items: center; flex: none; width: 34px; height: 34px; border-radius: 50%; background: color-mix(in srgb, var(--color-brand) 9%, var(--paper-high)); color: var(--color-brand); }
.previous strong { flex: 1; min-width: 0; font: 600 15px/1.5 var(--font-display); }
.previous svg { flex: none; color: var(--color-brand); transition: transform .2s var(--ease-out-quart); }
.previous:hover:not(:disabled) { border-color: var(--color-brand-lighter); background: color-mix(in srgb, var(--color-brand) 5%, var(--paper)); }
.previous:hover:not(:disabled) svg { transform: translateX(3px); }

@container (min-width: 720px) {
  .toolbar { grid-template-columns: minmax(0, 1fr) minmax(260px, 320px); align-items: center; gap: 16px; }
  .advice { grid-template-columns: repeat(auto-fit, minmax(220px, 1fr)); }
  .finding { padding: 20px 22px 20px 16px; gap: 18px; }
}
@container (max-width: 420px) {
  .report { gap: 12px; padding: 14px 12px; }
  .seal { width: 34px; height: 34px; border-radius: 10px; font-size: 15px; }
  .report-detail { border-radius: var(--radius-lg); }
  .finding { gap: 8px; padding: 14px 14px 14px 10px; }
  .index { min-width: 22px; font-size: 16px; line-height: 1.5; }
  .file-row { gap: 10px; padding: 10px; }
  .file-icon { width: 32px; height: 38px; }
  .download { padding: 0 12px; }
}
@keyframes reports-in { from { opacity: 0; transform: translateY(6px); } to { opacity: 1; transform: none; } }
@keyframes reports-spin { to { transform: rotate(360deg); } }
@media (prefers-reduced-motion: reduce) {
  .term-group, .empty, .report-detail, .evidence dl { animation: none; }
  .spinner { animation-duration: 2.4s; }
  .go, .back svg, .previous svg { transition: none; }
}
</style>
