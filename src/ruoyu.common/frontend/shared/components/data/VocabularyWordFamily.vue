<template>
  <section class="word-family" aria-label="从已学的词拓展">
    <template v-if="!activeSource">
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
              <input v-if="row.meanings.some(meaning => meaning.canSelect)" v-model="row.checked" type="checkbox"
                :disabled="busy || (!row.checked && (selectedCount === 20 || selectedWords.has(row.wordKey)))"
                :aria-label="`选择 ${row.word} ${familyRelationLabel(row.type, row.direction)}`" />
              <div>
                <b lang="en">{{ row.word }}</b>
                <span class="family-label">{{ familyRelationLabel(row.type, row.direction) }}</span>
                <span v-if="row.status !== 'addable'" class="family-label">{{ statusLabels[row.status] }}</span>
                <p v-if="row.usageNote">{{ row.usageNote }}</p>
                <p v-if="row.matchesLearnedMeaning">关联已学词义</p>
                <select v-if="row.meanings.some(meaning => meaning.canSelect) &&
                    (row.meanings.length > 1 || !row.preselectedMeaningId)"
                  v-model="row.choice" :disabled="busy" :aria-label="`${row.word} 的释义`">
                  <option value="" disabled>请选择释义</option>
                  <option v-for="meaning in row.meanings" :key="meaning.meaningId" :value="meaning.meaningId" :disabled="!meaning.canSelect">
                    {{ [meaning.partOfSpeech, meaning.meaning].filter(Boolean).join(' ') }}（{{ meaning.bookName }}{{ meaning.inNotebook ? ' · 已在生词本' : '' }}）
                  </option>
                </select>
                <ul v-else-if="row.meanings.length" class="family-meanings">
                  <li v-for="meaning in row.meanings" :key="meaning.meaningId">{{ [meaning.partOfSpeech, meaning.meaning].filter(Boolean).join(' ') }}</li>
                </ul>
              </div>
            </li>
          </ul>
        </div>
        <p v-if="!rows.length">词库暂时没有这个词的同族词</p>
        <div v-if="rows.some(row => row.meanings.some(meaning => meaning.canSelect))" class="family-actions">
          <button type="button" :disabled="busy || !selections.length || selections.length !== selectedCount" @click="add">
            {{ selectedCount ? `确认 ${selectedCount} 个` : '加入生词本' }}
          </button>
          <span v-if="selectedCount !== selections.length">请选择已勾选词条的释义</span>
        </div>
      </template>
    </template>
    <p v-if="busy" role="status">{{ saving ? '正在加入…' : '正在读取…' }}</p>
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
interface Candidates { derivedWords: Candidate[]; wordForms: Candidate[] }
interface Row extends Candidate { choice: string; checked: boolean }
interface AddResult { items: Array<{ status: string }> }

const props = defineProps<{ studentId: string; fetcher: (url: string, options?: RequestInit) => Promise<Response>; teacher?: boolean }>()
const emit = defineEmits<{ changed: [] }>()
const query = ref('')
const sources = ref<Sources>(), activeSource = ref<Source>(), candidates = ref<Candidates>(), rows = ref<Row[]>([])
const busy = ref(false), saving = ref(false), error = ref(''), summary = ref('')
const selectedCount = computed(() => rows.value.filter(row => row.checked).length)
const groups = computed(() => [
  { label: '同族词', rows: rows.value.filter(row => row.type.startsWith('derived_')) },
  { label: '其他词形', rows: rows.value.filter(row => !row.type.startsWith('derived_')) },
].filter(group => group.rows.length))
const selectedWords = computed(() => new Set(rows.value.filter(row => row.checked).map(row => row.wordKey)))
const selections = computed(() => rows.value.filter(row => row.checked && row.choice)
  .map(row => ({ relationId: row.relationId, meaningId: row.choice })))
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

function loadCandidates(source: Source) {
  activeSource.value = source
  candidates.value = undefined
  rows.value = []
  void run<Candidates>(() => loadCandidates(source), url('candidates', { wordKey: source.wordKey }), data => {
    candidates.value = data
    rows.value = [...data.derivedWords, ...data.wordForms].map(candidate => {
      const preferred = candidate.matchesLearnedMeaning
        ? candidate.meanings.find(meaning => meaning.canSelect && meaning.meaningId === candidate.preselectedMeaningId)
        : undefined
      return { ...candidate, preselectedMeaningId: preferred?.meaningId, checked: false, choice: preferred?.meaningId ?? '' }
    })
  })
}

function back() {
  summary.value = ''
  activeSource.value = undefined
  loadSources(sources.value?.page)
}

function add() {
  const source = activeSource.value
  if (!source || !selections.value.length || selections.value.length !== selectedCount.value || busy.value) return
  void run<AddResult>(add, url('items'), data => {
    const added = data.items.filter(result => result.status === 'added').length
    const linked = data.items.filter(result => result.status === 'linked').length
    const skipped = data.items.length - added - linked
    summary.value = [added ? `已加入 ${added} 个` : '', linked ? `已记录 ${linked} 个词的来源` : '', skipped ? `${skipped} 个未加入` : '']
      .filter(Boolean).join('，')
    if (added || linked) emit('changed')
    loadCandidates(source)
  }, {
    method: 'POST', headers: { 'Content-Type': 'application/json' },
    body: JSON.stringify({ sourceWordKey: source.wordKey, items: selections.value }),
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
.family-source b, .family-candidate b { overflow-wrap: anywhere; }
.family-label, .family-source span, .family-meanings, .family-candidate p, .word-forms p { color: var(--color-text-secondary); font-size: .875em; }
.family-label { margin-inline-start: 8px; }
.family-candidate, .word-forms li { padding: 8px 0; border-bottom: 1px solid var(--color-border); }
.family-candidate { display: flex; align-items: start; gap: 8px; }
.family-candidate > div { min-width: 0; }
.family-candidate select { display: block; max-width: 100%; margin-top: 4px; }
[role=alert] { color: var(--color-danger-text, var(--color-text-primary)); }
</style>
