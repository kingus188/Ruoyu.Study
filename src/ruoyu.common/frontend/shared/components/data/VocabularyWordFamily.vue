<template>
  <Teleport to="body">
    <dialog ref="dialog" class="word-family" aria-labelledby="family-title" @cancel.prevent="close">
      <header class="window-head">
        <h2 class="dialog-title" id="family-title">词形与派生词</h2>
        <CloseButton variant="quiet" aria-label="关闭词形与派生词" :disabled="saving" @click="close" />
      </header>
      <div class="workspace" :class="{ 'has-source': activeSource }">
        <section class="sources" aria-label="已学原词">
          <header class="source-head">
            <h3>选择原词 <small v-if="sources">{{ sources.total }}</small></h3>
            <p>{{ teacher ? '从学生已学过的单词中选择。' : '从「熟悉」或「掌握」的单词中选择。' }}</p>
            <form role="search" @submit.prevent="loadSources(1, query.trim())">
              <input v-model="query" type="search" maxlength="50" placeholder="搜索已学单词" aria-label="搜索已学单词"/>
              <button class="icon-button" type="submit" aria-label="搜索原词" :disabled="saving"><svg viewBox="0 0 24 24"><circle cx="10" cy="10" r="6"/><path d="m15 15 5 5"/></svg></button>
            </form>
          </header>
          <div ref="sourceScroll" class="source-scroll">
            <p v-if="sourceError" role="alert">{{ sourceError }} <button @click="retrySources">重试</button></p>
            <p v-else-if="loadingSources" class="ip-loading" role="status">正在读取已学词…</p>
            <p v-else-if="sources && !sources.items.length">{{ appliedQuery ? '没有匹配的原词，请试试其他拼写。' : '暂无可拓展的单词' }}</p>
            <ul v-else class="source-list">
              <li v-for="source in sources?.items" :key="source.wordKey">
                <button type="button" class="family-source" :aria-current="activeSource?.wordKey === source.wordKey ? 'true' : undefined" :disabled="saving" @click="selectSource(source)">
                  <b lang="en">{{ source.word }}</b><span>{{ source.addableCount }} 个可加</span><i class="chevron" aria-hidden="true"/>
                </button>
              </li>
            </ul>
          </div>
          <nav v-if="sources && sources.total > sources.size" class="pages" aria-label="原词分页">
            <button :disabled="saving || loadingSources || sources.page === 1" aria-label="上一页" @click="loadSources(sources.page - 1)"><i class="chevron reverse"/></button>
            <span>{{ sources.page }} / {{ Math.ceil(sources.total / sources.size) }} 页</span>
            <button :disabled="saving || loadingSources || sources.page * sources.size >= sources.total" aria-label="下一页" @click="loadSources(sources.page + 1)"><i class="chevron"/></button>
          </nav>
        </section>
        <section class="detail" aria-label="相关词义">
          <template v-if="activeSource">
            <header class="detail-head">
              <button class="back" type="button" :disabled="saving" @click="back()"><i class="chevron reverse"/>返回已学词</button>
              <span class="source-label">当前原词</span>
              <h3 ref="wordHeading" tabindex="-1" lang="en">{{ activeSource.word }}</h3>
              <div v-if="groups.length" class="filters" role="group" aria-label="筛选词形关系">
                <button v-for="item in filters" :key="item.label" type="button" :aria-pressed="filter === item.label" @click="setFilter(item.label)">{{ item.label }} <span>{{ item.count }}</span></button>
              </div>
            </header>
            <div ref="detailScroll" class="detail-scroll">
              <p v-if="busy" class="ip-loading" role="status">{{ saving ? '正在保存…' : '正在读取相关词义…' }}</p>
              <p v-if="!busy && !error && !rows.length">词库暂时没有这个词的同族词</p>
              <section v-for="group in visibleGroups" :key="group.label" class="meaning-group">
                <h4>{{ group.label }}</h4>
                <ul class="cards">
                  <li v-for="row in group.rows" :key="row.relationId" class="card">
                    <div class="card-head"><b lang="en">{{ row.word }}</b><span>{{ familyRelationLabel(row.type, row.direction) }}</span></div>
                    <p v-if="row.usageNote" class="usage">{{ row.usageNote }}</p>
                    <component :is="meaning.canSelect && !meaning.inNotebook ? 'label' : 'div'" v-for="meaning in row.meanings" :key="meaning.meaningId"
                      class="meaning" :class="{ selected: meaning.checked }">
                      <input v-if="meaning.canSelect && !meaning.inNotebook" v-model="meaning.checked" type="checkbox" :disabled="busy || (!meaning.checked && selections.length >= 20)"
                        :aria-label="[row.word, familyRelationLabel(row.type, row.direction), meaning.meaning].join(' · ')" />
                      <div class="definition"><span class="pos">{{ meaning.partOfSpeech }}</span> {{ meaning.meaning }}
                        <small v-if="meaning.inNotebook">已在生词本</small>
                        <small v-else-if="!meaning.canSelect">{{ statusLabels[row.status] || '不可选' }}</small>
                        <small v-else-if="row.meanings.length > 1">{{ meaning.bookName }}{{ row.matchesLearnedMeaning && row.preselectedMeaningId === meaning.meaningId ? ' · 对应已学词义' : '' }}</small>
                      </div>
                      <button v-if="meaning.inNotebook && meaning.canSelect" type="button" class="link-relation" :disabled="busy || loadingSources" @click="submit([{ relationId: row.relationId, meaningId: meaning.meaningId }], selections)">补充关系</button>
                    </component>
                    <p v-if="!row.meanings.length" class="usage">暂无可用释义</p>
                  </li>
                </ul>
              </section>
            </div>
            <footer class="detail-foot">
              <p v-if="error" role="alert">{{ error }} <button v-if="retry" :disabled="busy" @click="retry">重试</button></p>
              <p v-if="summary" class="result" role="status">{{ summary }}</p>
              <div class="actions">
                <span aria-live="polite">已选 <strong>{{ selections.length }}</strong> 项 <small>/ 20</small></span>
                <button type="button" class="confirm-family" :disabled="busy || loadingSources || !selections.length" @click="submit(selections)">加入生词本</button>
              </div>
            </footer>
          </template>
          <p v-else class="pick-hint">选择一个原词，查看可以加入生词本的词义。</p>
        </section>
      </div>
    </dialog>
  </Teleport>
</template>
<script setup lang="ts">
import CloseButton from '../common/CloseButton.vue'
import { computed, nextTick, onMounted, onUnmounted, ref, watch } from 'vue'
import { familyRelationLabel } from './vocabularyFamily'

interface Source { wordKey: string; word: string; addableCount: number }
interface Sources { page: number; size: number; total: number; items: Source[] }
interface Meaning { meaningId: string; partOfSpeech?: string; meaning: string; bookName: string; inNotebook: boolean; canSelect: boolean }
interface Candidate {
  relationId: string; wordKey: string; word: string; type: string; direction: string; status: string
  usageNote?: string; preselectedMeaningId?: string; matchesLearnedMeaning: boolean; meanings: Meaning[]
}
interface Selection { relationId: string; meaningId: string }
interface Candidates { derivedWords: Candidate[]; wordForms: Candidate[] }
type Row = Omit<Candidate, 'meanings'> & { meanings: Array<Meaning & { checked: boolean }> }
interface AddResult { items: Array<{ status: string }> }

const props = defineProps<{ studentId: string; fetcher: (url: string, options?: RequestInit) => Promise<Response>; teacher?: boolean }>()
const emit = defineEmits<{ changed: []; close: [] }>()
const dialog = ref<HTMLDialogElement>()
const wordHeading = ref<HTMLHeadingElement>()
const detailScroll = ref<HTMLElement>(), sourceScroll = ref<HTMLElement>()
const query = ref(''), appliedQuery = ref('')
const loadingSources = ref(false), sourceError = ref('')
const drafts = new Map<string, Selection[]>()
const filter = ref('全部')
const sources = ref<Sources>(), activeSource = ref<Source>(), rows = ref<Row[]>([])
const busy = ref(false), saving = ref(false), error = ref(''), summary = ref('')
const groups = computed(() => [
  { label: '词形变化', rows: rows.value.filter(row => !row.type.startsWith('derived_')) },
  { label: '派生词', rows: rows.value.filter(row => row.type.startsWith('derived_')) },
].filter(group => group.rows.length))
const filters = computed(() => [
  { label: '全部', count: rows.value.length },
  ...groups.value.map(group => ({ label: group.label, count: group.rows.length })),
])
const visibleGroups = computed(() => groups.value.filter(group => filter.value === '全部' || group.label === filter.value))
const selections = computed(() => rows.value.flatMap(row => row.meanings
  .filter(meaning => meaning.canSelect && !meaning.inNotebook && meaning.checked)
  .map(meaning => ({ relationId: row.relationId, meaningId: meaning.meaningId }))))
const statusLabels: Record<string, string> = { learned: '已学', 'in-notebook': '已在生词本', unavailable: '暂无可用释义' }
let request: AbortController | undefined
let sourceRequest: AbortController | undefined
let retrySources = () => {}
const retry = ref<() => void>()

function url(path: string, parameters: Record<string, string> = {}) {
  const student = encodeURIComponent(props.studentId)
  const base = props.teacher ? `api/admin/vocabulary/students/${student}/notebook/word-family` : '/api/vocabulary/notebook/word-family'
  const query = new URLSearchParams(props.teacher ? parameters : { studentId: props.studentId, ...parameters }).toString()
  return `${base}/${path}${query ? '?' + query : ''}`
}

async function fetchData<T>(path: string, signal: AbortSignal, init?: RequestInit): Promise<T> {
  const response = await props.fetcher(path, { cache: 'no-store', ...init, signal })
  const body = await response.json()
  if (!response.ok || !body.success || !body.data) throw new Error(body.message || '词族暂时不可用')
  return body.data as T
}

async function run<T>(action: (() => void) | undefined, path: string, apply: (data: T) => void, init?: RequestInit) {
  request?.abort()
  const current = request = new AbortController()
  retry.value = action
  busy.value = true
  saving.value = init?.method === 'POST'
  error.value = ''
  try {
    const data = await fetchData<T>(path, current.signal, init)
    if (!current.signal.aborted) apply(data)
  } catch (failure) {
    if (!current.signal.aborted)
      error.value = failure instanceof Error && failure.name === 'Error' ? failure.message : '词族暂时不可用'
  } finally {
    if (!current.signal.aborted) {
      busy.value = false
      saving.value = false
    }
  }
}

async function loadSources(page = 1, keyword = appliedQuery.value, refresh = false) {
  if (!props.studentId || saving.value) return
  sourceRequest?.abort()
  const current = sourceRequest = new AbortController()
  retrySources = () => loadSources(page, keyword, refresh)
  loadingSources.value = true
  sourceError.value = ''
  try {
    const data = await fetchData<Sources>(url('sources', { q: keyword, page: String(page) }), current.signal)
    if (current.signal.aborted) return
    const lastPage = Math.max(1, Math.ceil(data.total / data.size))
    if (data.page > lastPage) {
      void loadSources(lastPage, keyword, refresh)
      return
    }
    sources.value = data
    appliedQuery.value = keyword
    if (!refresh) {
      if (sourceScroll.value) sourceScroll.value.scrollTop = 0
      if (window.matchMedia('(min-width: 761px)').matches && !data.items.some(item => item.wordKey === activeSource.value?.wordKey)) {
        if (data.items[0]) selectSource(data.items[0], false)
        else back(false)
      }
    }
  } catch (failure) {
    if (!current.signal.aborted) sourceError.value = failure instanceof Error && failure.name === 'Error' ? failure.message : '已学词暂时不可用'
  } finally {
    if (!current.signal.aborted) loadingSources.value = false
  }
}

function setFilter(label: string) {
  filter.value = label
  if (detailScroll.value) detailScroll.value.scrollTop = 0
}

function rememberSelection() {
  if (!activeSource.value || busy.value || !rows.value.length) return
  if (selections.value.length) drafts.set(activeSource.value.wordKey, selections.value)
  else drafts.delete(activeSource.value.wordKey)
}

function selectSource(source: Source, focus = true) {
  if (source.wordKey === activeSource.value?.wordKey) return
  rememberSelection()
  activeSource.value = source
  summary.value = ''
  setFilter('全部')
  loadCandidates(source, drafts.get(source.wordKey))
  if (focus) void nextTick(() => wordHeading.value?.focus({ preventScroll: true }))
}

function loadCandidates(source: Source, keep: Selection[] = []) {
  rows.value = []
  void run<Candidates>(() => loadCandidates(source, keep), url('candidates', { wordKey: source.wordKey }), data => {
    rows.value = [...data.wordForms, ...data.derivedWords].map(candidate => ({
      ...candidate,
      meanings: candidate.meanings.map(meaning => ({ ...meaning, checked: meaning.canSelect && !meaning.inNotebook && keep.some(item => item.relationId === candidate.relationId && item.meaningId === meaning.meaningId) })),
    }))
    if (!filters.value.some(item => item.label === filter.value)) setFilter('全部')
  })
}

function back(focus = true) {
  const key = activeSource.value?.wordKey
  rememberSelection()
  request?.abort()
  busy.value = false
  activeSource.value = undefined
  rows.value = []
  summary.value = ''
  error.value = ''
  if (focus) void nextTick(() => {
    const buttons = sourceScroll.value?.querySelectorAll<HTMLButtonElement>('.family-source')
    const index = sources.value?.items.findIndex(item => item.wordKey === key) ?? -1
    const target = buttons?.[index] ?? dialog.value?.querySelector<HTMLInputElement>('input[type=search]')
    target?.focus()
  })
}

function close() {
  if (saving.value) return
  dialog.value?.close()
  emit('close')
}

function submit(items: Selection[], keep: Selection[] = []) {
  const source = activeSource.value
  if (!source || !items.length || items.length > 20 || busy.value || loadingSources.value) return
  summary.value = ''
  void run<AddResult>(undefined, url('items'), data => {
    const added = data.items.filter(result => result.status === 'added').length
    const linked = data.items.filter(result => result.status === 'linked').length
    const skipped = data.items.length - added - linked
    summary.value = [added ? `已加入 ${added} 个词义` : '', linked ? `已补充 ${linked} 条词形关系` : '', skipped ? `${skipped} 个未加入` : '']
      .filter(Boolean).join('，')
    drafts.set(source.wordKey, keep)
    if (added || linked) emit('changed')
    loadCandidates(source, keep)
    void loadSources(sources.value?.page, appliedQuery.value, true)
  }, {
    method: 'POST', headers: { 'Content-Type': 'application/json' },
    body: JSON.stringify({ sourceWordKey: source.wordKey, items }),
  })
}

watch(() => props.studentId, () => {
  request?.abort()
  sources.value = undefined
  activeSource.value = undefined
  drafts.clear()
  appliedQuery.value = ''
  sourceRequest?.abort()
  rows.value = []
  query.value = ''
  summary.value = ''
  error.value = ''
  busy.value = false
  saving.value = false
  loadSources()
}, { immediate: true })
onMounted(() => dialog.value?.showModal())
onUnmounted(() => {
  sourceRequest?.abort()
  request?.abort()
})
</script>

<style scoped>
.word-family {
  --tint: color-mix(in srgb, var(--color-brand) 8%, var(--paper-high));
  width: min(1080px, calc(100% - 64px)); height: min(780px, calc(100dvh - 80px));
  max-width: 100%; max-height: 100dvh; margin: auto; padding: 0; overflow: hidden;
  color: var(--ink); background: var(--paper-high); border: 1px solid var(--line);
  border-radius: 18px; box-shadow: 0 24px 90px #16251d38;
}
.word-family[open] { display: flex; flex-direction: column; }
.word-family::backdrop { background: rgba(27, 37, 31, .46); }
button, input { font: inherit; color: inherit; }
button { background: transparent; border: 0; cursor: pointer; }
button:disabled { cursor: default; opacity: .5; }
button:focus-visible, input:focus-visible { outline: 2px solid var(--color-brand); outline-offset: -3px; }
svg { width: 20px; height: 20px; fill: none; stroke: currentColor; stroke-width: 1.7; stroke-linecap: round; stroke-linejoin: round; }
.window-head, .actions, .pages, .card-head { display: flex; align-items: center; }
.window-head { flex: none; justify-content: space-between; gap: 12px; padding: 6px 20px; border-bottom: 1px solid var(--line); }
.icon-button, .pages button { display: grid; place-items: center; }
.icon-button, .pages button { width: 44px; height: 44px; border-radius: 8px; flex: none; }
.icon-button:hover, .pages button:enabled:hover { background: var(--tint); }
.workspace { flex: 1; min-height: 0; display: grid; grid-template-columns: minmax(220px, 27%) minmax(0, 1fr); }
.sources, .detail { display: flex; flex-direction: column; min-height: 0; min-width: 0; }
.sources { background: var(--paper); border-right: 1px solid var(--line); }
.source-head { padding: 22px 18px 12px; }
.source-head h3 { display: flex; align-items: baseline; gap: 8px; font-size: 17px; }
.source-head h3 small { color: var(--color-text-secondary); font-weight: 500; font-size: 13px; }
.source-head p, .source-label, .usage, .pages, .pick-hint { color: var(--color-text-secondary); }
.source-head p { margin: 3px 0 13px; font-size: 13px; }
.source-head form { display: flex; border: 1px solid var(--line); border-radius: 9px; background: var(--paper-high); }
.source-head input { flex: 1; min-width: 0; width: 100%; padding: 0 0 0 12px; border: none; border-radius: 8px; background: transparent; font-size: 16px; }
.source-scroll, .detail-scroll { flex: 1; min-height: 0; overflow: auto; overscroll-behavior: contain; }
.source-scroll { padding: 0 10px 12px; }
.source-scroll > p, .detail-scroll > p { padding: 12px; font-size: 14px; }
.source-list, .cards { list-style: none; margin: 0; padding: 0; }
.family-source { display: flex; align-items: center; gap: 10px; width: 100%; min-height: 48px; padding: 8px 12px; border-radius: 8px; text-align: left; }
.family-source:hover { background: var(--color-surface-subtle); }
.family-source[aria-current=true] { color: var(--color-brand); background: var(--tint); box-shadow: inset 3px 0 var(--color-brand); }
.family-source b { flex: 1; min-width: 0; font-size: 16px; overflow-wrap: anywhere; }
.family-source span, .card-head span, .definition small { font-size: 12px; color: var(--color-text-secondary); }
.chevron { display: inline-block; flex: none; width: 7px; height: 7px; border: solid currentColor; border-width: 1.5px 1.5px 0 0; transform: rotate(45deg); }
.reverse { transform: rotate(-135deg); }
.pages { flex: none; justify-content: space-between; padding: 3px 12px; border-top: 1px solid var(--line); font-size: 13px; }
.detail-head { padding: 18px 28px 0; border-bottom: 1px solid var(--line); }
.source-label { font-size: 12px; }
.detail-head h3 { margin: 0 0 12px; font: 600 clamp(34px, 4vw, 50px)/1.15 Georgia, var(--font-display); letter-spacing: -.035em; overflow-wrap: anywhere; outline: none; }
.filters { display: flex; gap: 18px; }
.filters button { min-height: 44px; padding: 0 2px; border-bottom: 3px solid transparent; color: var(--color-text-secondary); font-size: 14px; }
.filters button[aria-pressed=true] { border-color: var(--color-brand); color: var(--color-brand); font-weight: 700; }
.filters span { font: 12px var(--font-sans); font-variant-numeric: tabular-nums; }
.detail-scroll { padding: 18px 28px 24px; }
.meaning-group + .meaning-group { margin-top: 22px; }
.meaning-group h4 { display: flex; align-items: center; gap: 12px; margin: 0 0 10px; font-size: 15px; }
.meaning-group h4::after { content: ''; flex: 1; border-top: 1px solid var(--line); }
.cards { display: grid; grid-template-columns: repeat(2, minmax(0, 1fr)); align-items: start; gap: 10px; }
.card { min-width: 0; overflow-wrap: anywhere; border: 1px solid var(--line); border-radius: 10px; background: #fffdf8; }
.card:has(.selected) { border-color: color-mix(in srgb, var(--color-brand) 57%, var(--paper-high)); }
.card-head { gap: 6px 10px; flex-wrap: wrap; justify-content: space-between; padding: 10px 12px 6px; }
.card-head b { font: 600 22px/1.22 Georgia, var(--font-display); }
.card-head span { font-weight: 500; }
.usage { padding: 0 12px 5px; font-size: 13px; }
.meaning { display: flex; align-items: center; gap: 9px; min-height: 44px; padding: 6px 12px; border-top: 1px solid var(--color-border-subtle); font-size: 14px; }
.meaning:last-child { border-radius: 0 0 9px 9px; }
label.meaning { cursor: pointer; }
label.meaning:hover, .meaning.selected { background: var(--tint); }
.meaning input { width: 18px; height: 18px; margin: 0; flex: none; accent-color: var(--color-brand); }
.definition { min-width: 0; }
.definition small { display: block; }
.pos { color: var(--color-text-secondary); font: italic 15px Georgia, serif; }
.link-relation, [role=alert] button { margin-left: auto; color: var(--color-brand); font-size: 13px; font-weight: 600; min-height: 44px; flex: none; }
.detail-foot { padding: 12px 28px; border-top: 1px solid var(--line); background: var(--paper-high); }
.actions { justify-content: space-between; gap: 12px; }
.actions > span { font-size: 14px; }
.actions strong { color: var(--color-brand); font: 600 22px Georgia, serif; }
.actions small { color: var(--color-text-secondary); }
.confirm-family { min-height: 44px; padding: 0 22px; background: var(--color-brand); border-radius: 9px; color: #fff; font-weight: 600; }
.result { margin: 0 0 6px; color: var(--color-brand); font-size: 14px; }
[role=alert] { color: var(--color-accent-red); }
.pick-hint { margin: auto; padding: 20px; }
.back { display: none; }
@media (max-width: 760px) {
  .word-family { width: 100%; height: 100dvh; margin: 0; border: 0; border-radius: 0; }
  .window-head { padding: max(4px, env(safe-area-inset-top)) 12px 4px 16px; }
  .workspace { display: flex; }
  .sources, .detail { width: 100%; border: 0; }
  .sources { padding-bottom: env(safe-area-inset-bottom); }
  .workspace:not(.has-source) .detail, .has-source .sources { display: none; }
  .family-source { min-height: 54px; padding-inline: 14px; border-bottom: 1px solid var(--line); border-radius: 0; }
  .detail-head { padding: 0 18px; }
  .back { display: inline-flex; align-items: center; gap: 7px; min-height: 44px; color: var(--color-brand); font-size: 13px; }
  .source-label { display: none; }
  .detail-head h3 { margin-bottom: 3px; }
  .detail-scroll { padding: 12px 16px 18px; }
  .cards { grid-template-columns: 1fr; gap: 8px; }
  .card-head { padding-block: 7px 5px; }
  .card-head b { font-size: 20px; }
  .detail-foot { padding: 10px 16px max(10px, env(safe-area-inset-bottom)); }
}
@media (max-height: 520px) {
  .word-family { height: 100dvh; }
  .detail-head h3 { display: inline-block; margin: 0 10px; font-size: 26px; }
  .detail-head { padding-top: 0; }
}
</style>
