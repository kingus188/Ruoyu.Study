<template>
  <section class="notebook-page" aria-labelledby="notebook-title">
    <button type="button" class="back" @click="adding ? closeCatalog() : $emit('back')">
      <span aria-hidden="true">‹</span> {{ adding ? '生词本' : '学习计划' }}
    </button>
    <header>
      <h2 id="notebook-title">{{ adding ? '从词库加词' : '生词本' }}</h2>
      <button v-if="studentId && !adding" type="button" class="add" @click="openCatalog('')">＋ 加词</button>
    </header>
    <p v-if="!studentId">请先选择学生。</p>
    <VocabularyNotebook v-else-if="adding" mode="catalog" :initial-keyword="catalogKeyword" :student-id="studentId" :fetcher="fetcher" :refresh-page="refreshAfterWrite" />
    <template v-else>
      <p v-if="actionNotice" role="status">{{ actionNotice }}</p>
      <p v-if="summaryError" role="alert">{{ summaryError }} <button type="button" class="link" @click="refresh">重试</button></p>
      <div v-if="!hasCriteria && summary" class="counts" aria-label="收录统计">
        <span><strong>{{ summary.words.toLocaleString('zh-CN') }}</strong> 个词</span>
        <span><strong>{{ summary.meanings.toLocaleString('zh-CN') }}</strong> 条释义</span>
      </div>
      <p v-else-if="!hasCriteria && !summaryError" role="status">正在读取生词本…</p>
      <form role="search" @submit.prevent="readPage(1)">
        <label for="notebook-keyword">{{ hasCriteria ? '在本中查询' : '查本中词' }}</label>
        <div class="search-field">
          <svg aria-hidden="true" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.8"><circle cx="10" cy="10" r="6.5"/><path d="m15 15 5 5"/></svg>
          <input id="notebook-keyword" v-model="keyword" type="search" maxlength="100" placeholder="输入英文拼写或中文释义" autocomplete="off" />
        </div>
      </form>
      <template v-if="!hasCriteria && summary">
        <p v-if="!summary.meanings">生词本还是空的，点「＋ 加词」记下第一个词。</p>
        <template v-else>
          <h3>按条件查看</h3>
          <div class="shortcuts">
            <button v-for="filter in filters" :key="filter.key" type="button" @click="toggle(filter.key)">
              <b>{{ filter.label }}</b><span>{{ summary[filter.key].toLocaleString('zh-CN') }} 条释义</span><i aria-hidden="true">›</i>
            </button>
          </div>
        </template>
      </template>
      <template v-if="hasCriteria">
        <div class="chips" aria-label="组合筛选">
          <button v-for="filter in filters" :key="filter.key" type="button" :aria-pressed="selected[filter.key]" @click="toggle(filter.key)">
            {{ filter.label }}<span v-if="selected[filter.key]" aria-hidden="true"> ×</span>
          </button>
          <button class="link" type="button" @click="clear">清空</button>
        </div>
        <p v-if="queryError" role="alert">{{ queryError }} <button type="button" class="link" @click="readPage(page)">重试</button></p>
        <p v-else-if="busy" role="status">正在查询…</p>
        <template v-else-if="result">
          <p ref="resultHeading" tabindex="-1" class="result-count" role="status">{{ result.total ? '找到 ' + result.total.toLocaleString('zh-CN') + ' 条释义' : '没有符合条件的释义' }}</p>
          <button v-if="!result.total && keyword.trim()" type="button" class="link" @click="openCatalog(keyword.trim())">去词库查并加入 ›</button>
          <VocabularyNotebook v-if="result.items.length" mode="results" :page-items="result.items" :teacher-filtered="selected.teacher" :student-id="studentId" :fetcher="fetcher" :refresh-page="refreshAfterWrite" />
          <nav v-if="pages > 1" class="pager" aria-label="查询结果分页">
            <button type="button" :disabled="page <= 1" @click="turnPage(page - 1)">上一页</button>
            <span>{{ page }} / {{ pages }}</span>
            <button type="button" :disabled="page >= pages" @click="turnPage(page + 1)">下一页</button>
          </nav>
        </template>
      </template>
    </template>
  </section>
</template>

<script setup lang="ts">
import { computed, nextTick, onMounted, onUnmounted, reactive, ref, watch } from 'vue'
import VocabularyNotebook, { type NotebookItem } from '@shared/components/data/VocabularyNotebook.vue'

const props = defineProps<{ studentId: string; fetcher: (url: string, options?: RequestInit) => Promise<Response> }>()
defineEmits<{ back: [] }>()
const filters = [
  { key: 'teacher', label: '老师加入' },
  { key: 'recent', label: '近 7 天加入' },
  { key: 'rejected', label: '审核未通过' },
] as const
type Filter = typeof filters[number]['key']
interface Summary extends Record<Filter, number> { words: number; meanings: number }
interface Page { total: number; page: number; pageSize: number; items: NotebookItem[] }

const selected = reactive<Record<Filter, boolean>>({ teacher: false, recent: false, rejected: false })
const summary = ref<Summary | null>(null), result = ref<Page | null>(null)
const actionNotice = ref('')
const summaryError = ref(''), queryError = ref(''), busy = ref(false)
const keyword = ref(''), page = ref(1), adding = ref(false), catalogKeyword = ref('')
const criteria = computed(() => {
  const params = new URLSearchParams()
  if (keyword.value.trim()) params.set('keyword', keyword.value.trim())
  for (const { key } of filters) if (selected[key]) params.set(key, 'true')
  return params.toString()
})
const hasCriteria = computed(() => !!criteria.value)
const pages = computed(() => result.value ? Math.ceil(result.value.total / result.value.pageSize) : 0)
let summaryRequest: AbortController | undefined, queryRequest: AbortController | undefined
let timer: ReturnType<typeof setTimeout> | undefined
const toggle = (filter: Filter) => { selected[filter] = !selected[filter] }
function clear() {
  keyword.value = ''
  for (const { key } of filters) selected[key] = false
}
async function read<T>(path: string, query: string, signal: AbortSignal): Promise<T> {
  const url = '/api/vocabulary/notebook/' + path + '?studentId=' + encodeURIComponent(props.studentId)
  const response = await props.fetcher(url + (query ? '&' + query : ''), { signal, cache: 'no-store' })
  const body = await response.json()
  if (!response.ok || body.success !== true) throw new Error(body.message || '生词本暂时不可用')
  return body.data
}
let active = true
function refreshAfterWrite(message?: string) {
  if (!active) return
  actionNotice.value = message ?? ''
  void refresh()
  if (hasCriteria.value && !adding.value) void readPage(page.value)
}
async function refresh() {
  summaryRequest?.abort()
  if (!props.studentId) return
  const controller = summaryRequest = new AbortController()
  summaryError.value = ''
  try {
    const data = await read<Summary>('summary', '', controller.signal)
    if (!controller.signal.aborted) summary.value = data
  } catch (error) {
    if (!controller.signal.aborted) summaryError.value = error instanceof Error ? error.message : '读取统计失败'
  }
}
function cancelQuery() {
  clearTimeout(timer)
  queryRequest?.abort()
}
async function readPage(next: number) {
  cancelQuery()
  if (!hasCriteria.value || adding.value) return
  const controller = queryRequest = new AbortController()
  busy.value = true
  queryError.value = ''
  page.value = next
  try {
    const data = await read<Page>('query', criteria.value + '&page=' + next, controller.signal)
    if (!controller.signal.aborted) {
      result.value = data
      page.value = data.page
    }
  } catch (error) {
    if (!controller.signal.aborted) queryError.value = error instanceof Error ? error.message : '查询失败'
  } finally {
    if (!controller.signal.aborted) busy.value = false
  }
}
const resultHeading = ref<HTMLElement | null>(null)
async function turnPage(next: number) {
  await readPage(next)
  await nextTick()
  resultHeading.value?.focus({ preventScroll: true })
  resultHeading.value?.scrollIntoView({ block: 'start' })
}
function openCatalog(text: string) {
  actionNotice.value = ''
  catalogKeyword.value = text
  adding.value = true
  cancelQuery()
}
function closeCatalog() {
  adding.value = false
  if (hasCriteria.value) void readPage(page.value)
}
watch(criteria, () => {
  actionNotice.value = ''
  cancelQuery()
  result.value = null
  queryError.value = ''
  busy.value = hasCriteria.value
  page.value = 1
  if (hasCriteria.value) timer = setTimeout(() => void readPage(1), 220)
})
onMounted(refresh)
onUnmounted(() => { active = false; summaryRequest?.abort(); cancelQuery() })
</script>

<style scoped>
.notebook-page { width: 100%; max-width: 740px; display: grid; align-content: start; gap: 16px; margin: 0 auto; color: var(--ink); }
header, .counts, .search-field, .shortcuts button, .pager { display: flex; align-items: center; }
header, .pager { justify-content: space-between; }
h2 { font: 600 28px/1.3 var(--font-display); }
h3, label { font-size: 15px; font-weight: 600; }
p { font-size: 14px; color: var(--color-text-secondary); }
button { font: inherit; color: inherit; cursor: pointer; }
.back, .link { width: fit-content; padding: 4px 0; border: 0; background: transparent; color: var(--color-brand); font-weight: 600; }
.back { display: flex; align-items: center; gap: 7px; font-size: 14px; }
.back span, .shortcuts i { font: 24px/1 var(--font-sans); }
.add, .pager button { padding: 9px 14px; border-radius: 9px; border: 1px solid var(--color-accent-green-border); color: var(--color-brand); background: var(--role-accent-soft); font-size: 14px; font-weight: 600; }
.counts { flex-wrap: wrap; gap: 8px 16px; background: var(--role-accent-soft); border-radius: 13px; padding: 16px; color: var(--color-brand); }
.counts span { display: inline-flex; align-items: baseline; gap: 4px; font-size: 13px; }
.counts span + span { padding-left: 16px; border-left: 1px solid var(--color-accent-green-border); }
.counts strong { font: 500 clamp(22px, 6vw, 32px)/1.15 var(--font-sans); font-variant-numeric: tabular-nums; letter-spacing: -.04em; }
form { display: grid; gap: 7px; }
.search-field { gap: 9px; padding: 0 13px; background: var(--color-surface-elevated); border: 1px solid var(--color-brand-lighter); border-radius: 10px; }
.search-field:focus-within { outline: 2px solid var(--color-brand); }
.search-field svg { width: 18px; height: 18px; flex: none; color: var(--color-brand); }
input { width: 100%; min-width: 0; border: 0; outline: 0; padding: 12px 0; color: var(--ink); background: transparent; font: inherit; font-size: 16px; }
.shortcuts { overflow: hidden; margin-top: -8px; border: 1px solid var(--line); border-radius: 13px; background: var(--color-surface-elevated); }
.shortcuts button { width: 100%; text-align: left; padding: 14px 16px; gap: 12px; border: 0; background: transparent; }
.shortcuts button + button { border-top: 1px solid var(--line); }
.shortcuts b { font-size: 15px; }
.shortcuts span, .shortcuts i { color: var(--color-text-secondary); }
.shortcuts span { margin-left: auto; font-size: 13px; }
.chips, .pager { display: flex; flex-wrap: wrap; align-items: center; gap: 6px; font-size: 13px; }
.chips button:not(.link) { padding: 6px 9px; border-radius: 8px; border: 1px solid var(--line); background: var(--color-surface-elevated); }
.chips button[aria-pressed=true] { color: var(--color-brand); background: var(--role-accent-soft); border-color: var(--color-brand-lighter); }
.chips .link { margin-left: auto; }
.pager button:disabled { opacity: .5; cursor: default; }
.result-count { margin-bottom: -6px; scroll-margin-top: 80px; }
</style>
