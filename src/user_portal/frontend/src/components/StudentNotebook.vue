<template>
  <section class="notebook-page" aria-labelledby="notebook-title">
    <header>
      <h2 id="notebook-title">生词本</h2>
      <p v-if="summary" class="counts" aria-label="收录统计">
        <span><strong>{{ summary.words.toLocaleString('zh-CN') }}</strong> 个词</span>
        <span><strong>{{ summary.meanings.toLocaleString('zh-CN') }}</strong> 条释义</span>
      </p>
    </header>
    <BookScreening :key="studentId" :student-id="studentId" :fetcher="fetcher" @changed="refreshAfterWrite" @session="value => emit('session', value)" />
    <div class="notebook-tools">
      <section class="add-words" aria-labelledby="add-words-title">
        <h3 id="add-words-title">添加生词</h3>
        <VocabularyNotebook ref="catalog" mode="catalog" :student-id="studentId" :fetcher="fetcher" :refresh-page="refreshAfterWrite" />
      </section>
      <section class="lookup" aria-labelledby="lookup-title">
        <h3 id="lookup-title"><label for="notebook-keyword">查询已收录的词</label></h3>
        <form role="search" aria-labelledby="lookup-title" @submit.prevent="readPage(1)">
          <div class="search-field">
            <svg aria-hidden="true" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.8"><circle cx="10" cy="10" r="6.5"/><path d="m15 15 5 5"/></svg>
            <input id="notebook-keyword" v-model="keyword" type="search" maxlength="100" placeholder="输入英文拼写或中文释义" autocomplete="off" />
          </div>
        </form>
        <p v-if="summaryError" class="ip-alert" role="alert">{{ summaryError }} <button type="button" class="link" @click="refresh">重试</button></p>
        <p v-else-if="!summary" role="status">正在读取生词本…</p>
        <p v-else-if="!summary.meanings && !hasCriteria">生词本还是空的，可以从词库或照片加入第一个词。</p>
        <div v-if="hasCriteria || summary?.meanings" class="chips" role="group" aria-label="组合筛选">
          <button v-for="filter in filters" :key="filter.key" type="button" class="chip" :aria-pressed="selected[filter.key]" @click="toggle(filter.key)">
            {{ filter.label }} <span v-if="summary && !hasCriteria" class="chip-count">{{ summary[filter.key].toLocaleString('zh-CN') }}</span>
          </button>
          <button v-if="hasCriteria" class="link" type="button" @click="clear">清空</button>
        </div>
        <p v-if="summary?.meanings && !hasCriteria" class="lookup-hint">按拼写、释义搜索，或选一个条件筛选。</p>
      </section>
    </div>
    <!-- Matches span the full card width below both tool columns, so a long list does not leave the add column empty. -->
    <section v-if="hasCriteria || actionNotice" class="notebook-results" aria-label="查询结果" :aria-busy="busy">
      <p v-if="actionNotice" class="action-notice" role="status">{{ actionNotice }}</p>
      <template v-if="hasCriteria">
        <p v-if="queryError" class="ip-alert" role="alert">{{ queryError }} <button type="button" class="link" @click="readPage(page)">重试</button></p>
        <p v-else-if="busy" class="result-count" role="status"><span class="spinner" aria-hidden="true"></span>正在查询…</p>
        <template v-else-if="result">
          <p ref="resultHeading" tabindex="-1" class="result-count" role="status">
            <template v-if="result.total">找到 <strong>{{ result.total.toLocaleString('zh-CN') }}</strong> 条释义</template>
            <template v-else>没有符合条件的释义</template>
          </p>
          <button v-if="!result.total && keyword.trim()" type="button" class="link" @click="catalog?.searchFor(keyword.trim())">去词库查并加入 ›</button>
          <VocabularyNotebook v-if="result.items.length" mode="results" :page-items="result.items" :teacher-filtered="selected.teacher" :student-id="studentId" :fetcher="fetcher" :refresh-page="refreshAfterResultWrite" />
          <nav v-if="pages > 1" class="pager" aria-label="查询结果分页">
            <button type="button" :disabled="page <= 1" @click="turnPage(page - 1)"><span aria-hidden="true">‹</span> 上一页</button>
            <span>{{ page }} / {{ pages }}</span>
            <button type="button" :disabled="page >= pages" @click="turnPage(page + 1)">下一页 <span aria-hidden="true">›</span></button>
          </nav>
        </template>
      </template>
    </section>
  </section>
</template>

<script setup lang="ts">
import { computed, nextTick, onMounted, onUnmounted, reactive, ref, watch } from 'vue'
import VocabularyNotebook, { type NotebookItem } from '@shared/components/data/VocabularyNotebook.vue'
import BookScreening from './BookScreening.vue'
const emit = defineEmits<{ session: [boolean] }>()

const props = defineProps<{ studentId: string; fetcher: (url: string, options?: RequestInit) => Promise<Response> }>()
const catalog = ref<InstanceType<typeof VocabularyNotebook> | null>(null)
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
const keyword = ref(''), page = ref(1)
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
function refreshAfterWrite() {
  if (!active) return
  actionNotice.value = ''
  void refresh()
  if (hasCriteria.value) void readPage(page.value)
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
  if (!hasCriteria.value) return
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
function refreshAfterResultWrite(message?: string) {
  if (!active) return
  refreshAfterWrite()
  actionNotice.value = message ?? ''
  void catalog.value?.refreshCatalog()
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
.notebook-page { container-type: inline-size; min-width: 0; border: 1px solid var(--color-border); border-radius: var(--radius-lg); background: var(--color-surface-elevated); color: var(--color-text-primary); }
header { display: flex; align-items: baseline; flex-wrap: wrap; justify-content: space-between; gap: 8px 16px; padding: 16px clamp(16px, 3vw, 24px); border-bottom: 1px solid var(--color-border-subtle); }
h2, h3, p { margin: 0; }
h2 { font-family: var(--font-display); font-size: 20px; font-weight: 600; letter-spacing: 0.02em; }
h3 { font-size: 15px; }
p { font-size: 14px; color: var(--color-text-secondary); }
.counts { display: flex; flex-wrap: wrap; gap: 12px; font-size: 13px; }
.counts strong { color: var(--color-brand); font-variant-numeric: tabular-nums; }
.notebook-tools { display: grid; padding: 16px clamp(16px, 3vw, 24px); gap: 18px; }
.add-words, .lookup { display: grid; align-content: start; min-width: 0; gap: 10px; }
.lookup { border-top: 1px solid var(--color-border-subtle); padding-top: 16px; }
@container (min-width: 700px) {
  .notebook-tools { grid-template-columns: repeat(2, minmax(0, 1fr)); gap: 24px; }
  .lookup { border-top: 0; border-left: 1px solid var(--color-border-subtle); padding: 0 0 0 24px; }
}
.search-field { display: flex; align-items: center; gap: 8px; padding: 0 12px; border: 1px solid var(--color-border); border-radius: var(--radius-sm); background: var(--color-surface); transition: border-color 0.2s var(--ease-out-quart), box-shadow 0.2s var(--ease-out-quart); }
.search-field:focus-within { border-color: var(--color-brand); box-shadow: 0 0 0 3px color-mix(in srgb, var(--color-brand) 14%, transparent); }
.search-field svg { width: 17px; height: 17px; flex: none; color: var(--color-text-secondary); }
input { width: 100%; min-width: 0; min-height: 42px; padding: 6px 0; border: 0; outline: 0; color: inherit; background: transparent; font: inherit; font-size: 16px; }
.chips, .pager { display: flex; flex-wrap: wrap; align-items: center; gap: 6px; }
button { min-height: 44px; padding: 6px 10px; border: 1px solid var(--color-border); border-radius: var(--radius-md); background: var(--color-surface-elevated); color: inherit; font: inherit; font-size: 13px; cursor: pointer; }
/* Filters read as toggles: a pill that fills and shows a check while pressed. */
.chip { display: inline-flex; align-items: center; gap: 5px; min-height: 40px; padding: 6px 10px; border-radius: var(--radius-full); transition: background 0.2s var(--ease-out-quart), border-color 0.2s var(--ease-out-quart), color 0.2s var(--ease-out-quart); }
.chip:hover { border-color: var(--color-border-hover); }
.chip[aria-pressed=true] { color: var(--color-brand); background: var(--role-accent-soft, color-mix(in srgb, var(--color-brand) 10%, var(--color-surface-elevated))); border-color: var(--color-brand-lighter); font-weight: 600; }
.chip-count { min-width: 20px; padding: 0 6px; border-radius: var(--radius-full); background: var(--color-surface-subtle); color: var(--color-text-secondary); font-size: 12px; line-height: 20px; text-align: center; font-variant-numeric: tabular-nums; }
.link { justify-self: start; padding-inline: 4px; border: 0; background: transparent; color: var(--color-brand); font-weight: 600; }
.lookup-hint { font-size: 13px; color: var(--color-text-tertiary); }
.notebook-results { display: grid; gap: 4px; margin: 0 clamp(16px, 3vw, 24px); padding: 14px 0 18px; border-top: 1px solid var(--color-border-subtle); }
.result-count { display: inline-flex; align-items: center; gap: 8px; scroll-margin-top: 80px; font-size: 13px; color: var(--color-text-secondary); }
.result-count:focus { outline: none; }
.result-count strong { color: var(--color-text-primary); font-size: 15px; font-variant-numeric: tabular-nums; }
.action-notice { padding: 8px 12px; border-radius: var(--radius-md); background: color-mix(in srgb, var(--color-brand) 8%, var(--color-surface-elevated)); color: var(--color-brand); font-size: 13px; }
.spinner { width: 14px; height: 14px; border: 2px solid var(--color-border); border-top-color: var(--color-brand); border-radius: 50%; animation: notebook-spin 0.7s linear infinite; }
.pager { justify-content: space-between; margin-top: 8px; font-size: 13px; color: var(--color-text-secondary); font-variant-numeric: tabular-nums; }
.pager button { min-width: 96px; }
.pager button:not(:disabled):hover { border-color: var(--color-brand); color: var(--color-brand); }
.pager button:disabled { opacity: .5; cursor: default; }
@keyframes notebook-spin { to { transform: rotate(360deg); } }
@media (prefers-reduced-motion: reduce) { .spinner { animation-duration: 1.6s; } }
</style>
