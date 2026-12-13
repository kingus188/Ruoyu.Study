<template>
  <section class="ip-page analysis-archive" aria-label="学情分析" :aria-busy="busy">
    <form v-if="!detail" class="filters" @submit.prevent="refresh">
      <select v-model.number="subject" aria-label="学科" @change="changeSubject">
        <option v-for="n in options" :key="n" :value="n">{{ subjectName(n) }}</option>
      </select>
      <input v-model.trim="term" type="search" aria-label="学期" placeholder="学期全称" maxlength="64" />
      <button type="submit">查询</button>
    </form>
    <div v-else class="topline">
      <button type="button" @click="back">‹ 返回列表</button>
      <select aria-label="分析版本" :value="detail.revision" :disabled="busy"
        @change="open(detail.id, Number(($event.target as HTMLSelectElement).value))">
        <option v-for="v in detail.versions" :key="v.revision" :value="v.revision">
          第 {{ v.revision }} 版{{ v === detail.versions[0] ? ' · 最新' : '' }}
        </option>
      </select>
    </div>
    <p v-if="error" role="alert">{{ error }} <button type="button" @click="retry">重新加载</button></p>
    <p v-if="busy" class="muted" role="status">正在读取档案…</p>
    <article v-if="detail">
      <p class="meta">{{ subjectName(detail.subject) }} · {{ detail.term }}　{{ detail.analysisDate }}</p>
      <h2>{{ detail.body.title }}</h2>
      <p v-if="detail.versions.length > 1" class="reason">{{ reason }}</p>
      <p class="lead">{{ detail.body.summary }}</p>
      <p class="muted">分析范围　{{ detail.body.scope }}</p>
      <section v-for="(item, i) in detail.body.findings" :key="i" class="finding">
        <h3><span>{{ String(i + 1).padStart(2, '0') }}</span>{{ item.title }}</h3>
        <p>{{ item.assessment }}</p>
        <p v-if="item.direction"><b>改进方向</b>{{ item.direction }}</p>
        <p v-if="item.nextQuestion"><b>下次留意</b>{{ item.nextQuestion }}</p>
        <details v-if="item.facts || item.changeIf || item.material">
          <summary>查看依据与判断条件</summary>
          <p v-if="item.facts">{{ item.facts }}</p>
          <p v-if="item.changeIf"><b>何时调整</b>{{ item.changeIf }}</p>
          <p v-if="item.material"><b>对应材料</b>{{ item.material }}</p>
        </details>
      </section>
      <section v-if="detail.files.length" class="materials">
        <h3>本版资料</h3>
        <template v-for="f in detail.files" :key="f.id">
          <button type="button" :disabled="busy" @click="download(f)">
            <span>{{ purposes[f.purpose] }} · {{ f.name }}</span><span>下载 ↓</span>
          </button>
          <slot v-if="f.purpose === 'exercise' && f.audience === 'student'" name="exercise"
            :file="f" :report="detail" :busy="busy" />
        </template>
      </section>
      <button v-if="detail.previousReport && detail.previousRevision" type="button"
        @click="open(detail.previousReport, detail.previousRevision)">查看上一轮分析</button>
    </article>
    <template v-else>
      <p v-if="!busy && !error && !rows.length" class="muted">暂无符合条件的学情分析。</p>
      <button v-for="row in rows" :key="row.id" type="button" class="report" @click="open(row.id, row.revision)">
        <span class="meta">{{ subjectName(row.subject) }} · {{ row.term }}　{{ row.analysisDate }}　第 {{ row.revision }} 版</span>
        <strong>{{ row.title }} <span aria-hidden="true">›</span></strong>
        <span class="excerpt">{{ row.summary }}</span>
      </button>
      <button v-if="more && !busy" type="button" @click="list(page + 1)">加载更多</button>
    </template>
  </section>
</template>

<script setup lang="ts">
import { computed, onBeforeUnmount, onMounted, ref } from 'vue'
import type { EmendaFetcher } from '../../types/emenda'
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
const busy = ref(false)
const error = ref('')
const rows = ref<Row[]>([])
const detail = ref<Detail | null>(null)
const page = ref(1)
const more = ref(false)
const reason = computed(() => detail.value?.versions.find(v => v.revision === detail.value?.revision)?.reason)
const purposes: Record<string, string> = { report: '报告', exercise: '练习', answer: '答案', notes: '参考' }
const base = '/api/students/' + encodeURIComponent(props.studentId) + '/analysis-reports'
let current: AbortController | undefined
let retryRead: (() => Promise<void>) | undefined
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
    }
  })
}
function changeSubject() {
  if (props.teacherSubjects) emit('subject', subject.value)
  void refresh()
}
function open(id: string, n: number) {
  return read('/' + id + '/revisions/' + n, new URLSearchParams(), async response => {
    const result: Detail = await response.json()
    return () => { detail.value = result }
  })
}
function download(file: Material) {
  const item = detail.value
  if (!item) return
  return read('/' + item.id + '/revisions/' + item.revision + '/files/' + file.id, new URLSearchParams(), async response => {
    const bytes = await response.blob()
    return () => {
      const link = document.createElement('a')
      link.href = URL.createObjectURL(bytes)
      link.download = file.name
      link.click()
      setTimeout(() => URL.revokeObjectURL(link.href), 30000)
    }
  })
}
function back() {
  current?.abort()
  retryRead = undefined
  error.value = ''
  busy.value = false
  detail.value = null
}
function refresh() {
  if (detail.value) return open(detail.value.id, detail.value.revision)
  clear()
  activeTerm.value = term.value
  return list(1)
}
onMounted(refresh)
onBeforeUnmount(() => current?.abort())
defineExpose({ refresh })
</script>

<style scoped>
.analysis-archive { gap: 16px; color: var(--color-text-primary); line-height: 1.7; overflow-wrap: anywhere; }
.filters, .topline, .materials button, .report strong { display: flex; align-items: center; justify-content: space-between; gap: 10px; }
button, input, select { font: inherit; color: inherit; min-height: 40px; border: 1px solid var(--color-border-subtle); border-radius: 10px; background: var(--color-surface-elevated); padding: 6px 12px; }
input { flex: 1; min-width: 0; }
button, select, summary { cursor: pointer; }
button:hover, button:focus-visible { border-color: var(--color-brand); }
button:disabled { opacity: .6; }
.filters button { background: var(--color-brand); color: #fff; }
.report, article { display: grid; width: 100%; box-sizing: border-box; text-align: left; gap: 10px; padding: clamp(16px, 3vw, 28px); }
.report { margin-bottom: 12px; }
.report strong, h3 { font-size: 17px; }
.meta, summary, h3 span, .materials button span:last-child { color: var(--color-brand); }
.meta, .muted, summary, .reason { font-size: 14px; }
.excerpt, .muted, .reason { color: var(--color-text-secondary); }
.excerpt { display: -webkit-box; -webkit-box-orient: vertical; -webkit-line-clamp: 3; overflow: hidden; }
article { background: var(--color-surface-elevated); border-radius: 16px; border: 1px solid var(--color-border-subtle); }
h2, h3, p { margin: 0; white-space: pre-line; }
h2 { font-size: 22px; }
h3 span, b { margin-right: 10px; }
.lead { font-size: 16px; }
.finding, .materials { display: grid; gap: 10px; border-top: 1px solid var(--color-border-subtle); padding-top: 18px; margin-top: 10px; }
details { padding: 10px 14px; background: var(--color-surface-subtle); border-radius: 10px; }
details p { margin-top: 8px; }
.materials button { text-align: left; }
.materials button span:last-child { flex-shrink: 0; }
</style>
