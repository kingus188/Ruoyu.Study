<template>
  <section class="word-family" aria-label="从已学的词拓展">
    <template v-if="!activeSource">
      <p class="family-help">{{ teacher ? '选择学生已学的词，查看它的词形和派生词。' : '从达到「熟悉」或「掌握」的词开始拓展。' }}</p>
      <form class="family-actions" role="search" @submit.prevent="loadSources(1)">
        <input v-model="query" maxlength="50" type="search" placeholder="搜索已学单词" aria-label="搜索已学单词" />
        <button type="submit" :disabled="busy">搜索</button>
      </form>
      <p v-if="sources && !sources.items.length && !busy">暂无可拓展的单词</p>
      <ul v-if="sources?.items.length" class="family-list">
        <li v-for="source in sources.items" :key="source.wordKey">
          <button type="button" class="family-source" :disabled="busy" @click="loadCandidates(source)">
            <b lang="en">{{ source.word }}</b><span>{{ source.addableCount }} 个可加</span>
          </button>
        </li>
      </ul>
      <div v-if="sources && sources.total > sources.size" class="family-actions">
        <button type="button" :disabled="busy || sources.page === 1" @click="loadSources(sources.page - 1)">上一页</button>
        <span>第 {{ sources.page }} 页</span>
        <button type="button" :disabled="busy || sources.page * sources.size >= sources.total" @click="loadSources(sources.page + 1)">下一页</button>
      </div>
    </template>
    <template v-else>
      <div class="family-actions">
        <button type="button" :disabled="saving" @click="back">返回已学词</button>
        <h3 lang="en">{{ activeSource.word }}</h3>
      </div>
      <template v-if="candidates">
        <div v-for="group in groups" :key="group.label">
          <h4>{{ group.label }}</h4>
          <ul class="family-list">
            <li v-for="row in group.rows" :key="row.relationId" class="family-candidate">
              <div class="candidate-title"><b lang="en">{{ row.word }}</b><span>{{ familyRelationLabel(row.type, row.direction) }}</span></div>
              <p v-if="row.usageNote">{{ row.usageNote }}</p>
              <component :is="meaning.canSelect && !meaning.inNotebook ? 'label' : 'div'" v-for="meaning in row.meanings" :key="meaning.meaningId" class="meaning-option"
                :class="{ selected: meaning.checked, inactive: meaning.inNotebook || !meaning.canSelect }">
                <input v-if="meaning.canSelect && !meaning.inNotebook" v-model="meaning.checked" type="checkbox"
                  :disabled="busy || (!meaning.checked && selections.length >= 20)"
                  :aria-label="[row.word, familyRelationLabel(row.type, row.direction), meaning.meaning].join(' · ')" />
                <span>{{ meaning.partOfSpeech }} {{ meaning.meaning }}</span>
                <small v-if="meaning.inNotebook">已在生词本</small>
                <small v-else-if="!meaning.canSelect">{{ statusLabels[row.status] || '不可选' }}</small>
                <small v-else-if="row.meanings.length > 1">{{ meaning.bookName }}{{ row.matchesLearnedMeaning && row.preselectedMeaningId === meaning.meaningId ? ' · 对应已学词义' : '' }}</small>
                <button v-if="meaning.inNotebook && meaning.canSelect" type="button" class="link-relation" :disabled="busy"
                  @click="submit([{ relationId: row.relationId, meaningId: meaning.meaningId }], selections)">补充关系</button>
              </component>
              <p v-if="!row.meanings.length">暂无可用释义</p>
            </li>
          </ul>
        </div>
        <p v-if="!rows.length">词库暂时没有这个词的同族词</p>
        <div v-if="rows.some(row => row.meanings.some(meaning => meaning.canSelect && !meaning.inNotebook))" class="family-actions">
          <button type="button" :disabled="busy || !selections.length" class="confirm-family" @click="submit(selections)">
            {{ selections.length ? `确认 ${selections.length} 项` : '请选择词义' }}
          </button>
          <span v-if="selections.length === 20">每次最多确认 20 项</span>
        </div>
      </template>
    </template>
    <p v-if="busy" role="status">{{ saving ? '正在保存…' : '正在读取…' }}</p>
    <p v-if="summary" role="status">{{ summary }}</p>
    <div v-if="error" class="family-actions" role="alert">
      <span>{{ error }}</span><button type="button" :disabled="busy" @click="retry">重试</button>
    </div>
  </section>
</template>

<script setup lang="ts">
import { computed, onUnmounted, ref, watch } from 'vue'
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
const emit = defineEmits<{ changed: [] }>()
const query = ref('')
const sources = ref<Sources>(), activeSource = ref<Source>(), candidates = ref<Candidates>(), rows = ref<Row[]>([])
const busy = ref(false), saving = ref(false), error = ref(''), summary = ref('')
const groups = computed(() => [
  { label: '词形变化', rows: rows.value.filter(row => !row.type.startsWith('derived_')) },
  { label: '派生词', rows: rows.value.filter(row => row.type.startsWith('derived_')) },
].filter(group => group.rows.length))
const selections = computed(() => rows.value.flatMap(row => row.meanings
  .filter(meaning => meaning.canSelect && !meaning.inNotebook && meaning.checked)
  .map(meaning => ({ relationId: row.relationId, meaningId: meaning.meaningId }))))
const statusLabels: Record<string, string> = { learned: '已学', 'in-notebook': '已在生词本', unavailable: '暂无可用释义' }
let request: AbortController | undefined
let retry: () => void = () => {}

function url(path: string, parameters: Record<string, string> = {}) {
  const student = encodeURIComponent(props.studentId)
  const base = props.teacher ? `api/admin/vocabulary/students/${student}/notebook/word-family` : '/api/vocabulary/notebook/word-family'
  const query = new URLSearchParams(props.teacher ? parameters : { studentId: props.studentId, ...parameters }).toString()
  return `${base}/${path}${query ? '?' + query : ''}`
}

async function run<T>(action: () => void, path: string, apply: (data: T) => void, init?: RequestInit) {
  request?.abort()
  const current = request = new AbortController()
  retry = action
  busy.value = true
  saving.value = init?.method === 'POST'
  error.value = ''
  try {
    const response = await props.fetcher(path, { cache: 'no-store', ...init, signal: current.signal })
    const body = await response.json()
    if (current.signal.aborted) return
    if (!response.ok || !body.success || !body.data) throw new Error(body.message || '词族暂时不可用')
    apply(body.data as T)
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

function loadSources(page = 1, keyword = query.value.trim()) {
  if (!props.studentId) return
  void run<Sources>(() => loadSources(page, keyword), url('sources', { q: keyword, page: String(page) }), data => {
    const lastPage = Math.ceil(data.total / data.size)
    if (lastPage > 0 && data.page > lastPage) {
      loadSources(lastPage, keyword)
      return
    }
    sources.value = data
  })
}

function loadCandidates(source: Source, keep: Selection[] = []) {
  activeSource.value = source
  candidates.value = undefined
  rows.value = []
  void run<Candidates>(() => loadCandidates(source, keep), url('candidates', { wordKey: source.wordKey }), data => {
    candidates.value = data
    rows.value = [...data.wordForms, ...data.derivedWords].map(candidate => ({
      ...candidate,
      meanings: candidate.meanings.map(meaning => ({ ...meaning, checked: meaning.canSelect && !meaning.inNotebook && keep.some(item => item.relationId === candidate.relationId && item.meaningId === meaning.meaningId) })),
    }))
  })
}

function back() {
  summary.value = ''
  activeSource.value = undefined
  loadSources(sources.value?.page)
}

function submit(items: Selection[], keep: Selection[] = []) {
  const source = activeSource.value
  if (!source || !items.length || items.length > 20 || busy.value) return
  void run<AddResult>(() => submit(items, keep), url('items'), data => {
    const added = data.items.filter(result => result.status === 'added').length
    const linked = data.items.filter(result => result.status === 'linked').length
    const skipped = data.items.length - added - linked
    summary.value = [added ? `已加入 ${added} 个词义` : '', linked ? `已补充 ${linked} 条词形关系` : '', skipped ? `${skipped} 个未加入` : '']
      .filter(Boolean).join('，')
    if (added || linked) emit('changed')
    loadCandidates(source, keep)
  }, {
    method: 'POST', headers: { 'Content-Type': 'application/json' },
    body: JSON.stringify({ sourceWordKey: source.wordKey, items }),
  })
}

watch(() => props.studentId, () => {
  request?.abort()
  sources.value = undefined
  activeSource.value = undefined
  candidates.value = undefined
  rows.value = []
  query.value = ''
  summary.value = ''
  error.value = ''
  busy.value = false
  saving.value = false
  loadSources()
}, { immediate: true })
onUnmounted(() => request?.abort())
</script>

<style scoped>
.word-family { display: grid; gap: 12px; padding: 12px; border: 1px solid var(--color-border); border-radius: var(--radius-md); }
.family-actions { display: flex; align-items: center; gap: 8px; flex-wrap: wrap; }
.family-actions input { flex: 1; min-width: 10ch; }
h3, h4, p { margin: 0; }
h4 { margin-bottom: 4px; }
button, input, select { font: inherit; color: var(--color-text-primary); }
button, input:not([type=checkbox]), select { border: 1px solid var(--color-border); background: var(--color-surface); border-radius: var(--radius-sm); padding: 7px 10px; min-height: 40px; }
button { cursor: pointer; }
button:disabled { opacity: .65; cursor: default; }
input[type=checkbox] { width: 18px; height: 18px; accent-color: var(--color-primary); }
.family-list, .family-meanings { list-style: none; padding: 0; margin: 0; }
.family-list { display: grid; gap: 4px; }
.family-source { display: flex; justify-content: space-between; align-items: center; width: 100%; gap: 12px; text-align: left; }
.family-source b, .candidate-title b { overflow-wrap: anywhere; }
.family-help, .family-source span, .family-candidate p, .candidate-title span { color: var(--color-text-secondary); font-size: 13px; }
.family-candidate { padding: 8px; border: 1px solid var(--color-border-subtle); border-radius: var(--radius-md); }
.candidate-title { display: flex; flex-wrap: wrap; align-items: baseline; gap: 8px; margin: 0 4px 4px; }
.meaning-option { display: grid; grid-template-columns: auto 1fr; align-items: center; gap: 2px 8px; min-height: 44px; padding: 6px 8px; border-radius: var(--radius-sm); cursor: pointer; font-size: 14px; overflow-wrap: anywhere; }
.meaning-option small { grid-column: 2; color: var(--color-text-secondary); }
.meaning-option input { margin: 0; accent-color: var(--color-brand); }
.meaning-option.selected { background: var(--color-surface-subtle); }
.meaning-option.inactive { display: flex; flex-wrap: wrap; cursor: default; }
.link-relation { margin-left: auto; color: var(--color-brand); font-size: 13px; }
.confirm-family { font-weight: 600; }
.confirm-family:enabled { background: var(--color-brand); color: var(--color-surface-elevated); }
[role=alert] { color: var(--color-danger-text, var(--color-text-primary)); }
</style>
