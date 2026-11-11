<template>
  <section class="vocabulary-notebook" aria-label="生词本">
    <header class="notebook-head">
      <div>
        <h2>生词本<small v-if="ready"> · {{ items.length }} 个</small></h2>
        <p>{{ teacher ? '为学生加入的词会优先作为每天的新词，学生不能移除老师加入的词。' : '加入的词会优先作为每天的新词；已经学过的词只记在清单里。' }}</p>
      </div>
      <button type="button" class="link" :disabled="!studentId || loading" @click="load">刷新</button>
    </header>
    <p v-if="!studentId" class="status">请先选择学生</p>
    <template v-else>
      <form class="search" role="search" @submit.prevent="search">
        <input v-model="keyword" type="search" maxlength="100" placeholder="输入英文单词或短语" aria-label="搜索单词" />
        <button type="submit" class="primary" :disabled="searching || !keyword.trim()">搜索</button>
      </form>
      <p v-if="!searched && !searching && !searchError" class="hint">先在词库里搜索；词库里没有的词，可以自己填写释义提交审核。</p>
      <p v-if="searchError" class="status error" role="alert">{{ searchError }}</p>
      <p v-else-if="searching" class="status" role="status">正在搜索词库…</p>
      <div v-else-if="searched" class="results" aria-label="词库中的释义">
        <p v-if="!exactFound" class="status">词库里没有「{{ searchedKeyword }}」{{ groups.length ? '，下面是拼写相近的词' : '' }}。</p>
        <article v-for="group in groups" :key="group.wordId" class="result">
          <h3>{{ group.word }}<small v-if="group.phonetic"> {{ group.phonetic }}</small></h3>
          <ul>
            <li v-for="meaning in group.meanings" :key="meaning.meaningId">
              <span class="meaning"><b v-if="meaning.partOfSpeech">{{ meaning.partOfSpeech }}</b> {{ meaning.meaning }}<small>{{ meaning.bookName }}</small></span>
              <button v-if="inNotebook(meaning.wordKey, meaning.meaningKey)" type="button" disabled>已在生词本</button>
              <button v-else type="button" :disabled="saving" @click="addExisting(meaning)">加入</button>
            </li>
          </ul>
        </article>
        <button v-if="!showSubmit" type="button" class="add-new" @click="openSubmit">{{ exactFound ? '没有我要的释义，自己填写' : `自己填写「${searchedKeyword}」的释义` }}</button>
      </div>
      <form v-if="showSubmit" class="submit" @submit.prevent="submit">
        <h3>填写新释义</h3>
        <label>单词或短语<input v-model="draft.word" maxlength="100" required /></label>
        <label>词性<input v-model="draft.partOfSpeech" maxlength="32" placeholder="可选，如 n. / v." /></label>
        <label>中文释义<input v-model="draft.meaning" maxlength="500" required /></label>
        <p class="hint">新释义要经管理员审核，审核通过后才开始学，也才对其他同学可见；没通过的词会留在生词本里并显示原因，不再安排学习，可以修改后重新提交。全新单词审核通过前没有音标和发音。</p>
        <div class="actions">
          <button type="submit" class="primary" :disabled="saving || !draft.word.trim() || !draft.meaning.trim()">提交并加入</button>
          <button type="button" :disabled="saving" @click="showSubmit = false">取消</button>
        </div>
      </form>
      <p v-if="notice" class="status" role="status">{{ notice }}</p>
      <p v-if="error" class="status error" role="alert">{{ error }} <button type="button" :disabled="loading" @click="load">重试</button></p>
      <p v-else-if="loading && !ready" class="status" role="status">正在读取生词本…</p>
      <ul v-if="ready && items.length" class="items" aria-label="生词本里的词">
        <li v-for="item in items" :key="item.id" :class="{ editing: editing === item.id }">
          <span class="item-text"><b>{{ item.word }}</b> <i v-if="item.partOfSpeech">{{ item.partOfSpeech }}</i> {{ item.meaning }}<small v-if="item.status === 'rejected'" class="review">{{ item.reviewComment ? `未通过原因：${item.reviewComment}` : '审核未通过，未说明原因' }}</small><small v-else-if="item.status === 'pending'" class="revision">审核通过后开始学</small><template v-else-if="item.original"><small class="revision">原来填写：{{ originalText(item.original) }}</small><small class="revision">{{ item.reviewComment || '审核时修正了内容' }}</small></template></span>
          <span class="badges">
            <span v-if="item.status === 'pending'" class="badge pending">待审核</span>
            <span v-if="item.status === 'rejected'" class="badge rejected">未通过</span>
            <span v-if="item.status !== 'rejected' && item.original" class="badge revised">审核时已修改</span>
            <span v-if="item.learned" class="badge learned">已学</span>
            <span v-if="item.addedBy === 'teacher'" class="badge teacher">老师加入</span>
          </span>
          <button v-if="item.status === 'rejected' && editing !== item.id" type="button" class="link" :disabled="saving" :aria-label="`修改并重新提交 ${item.word}`" @click="openResubmit(item)">修改并重新提交</button>
          <button v-if="teacher || item.addedBy === 'student'" type="button" class="link" :disabled="saving" :aria-label="`移除 ${item.word}`" @click="remove(item)">移除</button>
          <form v-if="editing === item.id" class="submit resubmit" :aria-label="`修改 ${item.word}`" @submit.prevent="resubmit(item)">
            <label>单词或短语<input v-model="edit.word" maxlength="100" required /></label>
            <label>词性<input v-model="edit.partOfSpeech" maxlength="32" placeholder="可选，如 n. / v." /></label>
            <label>中文释义<input v-model="edit.meaning" maxlength="500" required /></label>
            <p class="hint">修改后重新提交给管理员审核，审核通过后开始学。</p>
            <p v-if="editError" class="status error" role="alert">{{ editError }}</p>
            <div class="actions">
              <button type="submit" class="primary" :disabled="saving || !edit.word.trim() || !edit.meaning.trim()">重新提交</button>
              <button type="button" :disabled="saving" @click="editing = ''">取消</button>
            </div>
          </form>
        </li>
      </ul>
      <p v-else-if="ready" class="status">生词本还是空的，搜索单词加入吧。</p>
    </template>
  </section>
</template>

<script setup lang="ts">
import { computed, onUnmounted, reactive, ref, watch } from 'vue'

// A rejected item stays listed with Lexarbor's reason (reviewComment, null when none was given) and is not learned.
// A revised item (review approved it with changed text) carries original, what was entered, and the note in reviewComment.
interface Original { word: string; partOfSpeech: string | null; meaning: string }
interface Item { id: string; wordKey: string; meaningKey: string; word: string; partOfSpeech: string | null; meaning: string; status: 'ready' | 'pending' | 'rejected'; reviewComment?: string | null; original?: Original | null; addedBy: 'student' | 'teacher'; addedAt: string; learned: boolean }
interface Match { wordId: string; word: string; wordKey: string; phoneticUk: string | null; phoneticUs: string | null; bookId: string; bookName: string; meaningId: string; partOfSpeech: string | null; meaning: string; meaningKey: string }

// teacher: the Teacher Portal's routes for the selected student; otherwise the student's own User Portal routes.
const props = defineProps<{ studentId: string; fetcher: (url: string, options?: RequestInit) => Promise<Response>; teacher?: boolean }>()

const items = ref<Item[]>([]), matches = ref<Match[]>([])
const ready = ref(false), loading = ref(false), saving = ref(false), searching = ref(false), searched = ref(false), showSubmit = ref(false)
const error = ref(''), searchError = ref(''), notice = ref(''), keyword = ref(''), searchedKeyword = ref('')
const draft = reactive({ word: '', partOfSpeech: '', meaning: '' })
// The rejected item being edited for resubmission (its id, or '' when no form is open).
const editing = ref(''), editError = ref('')
const edit = reactive({ word: '', partOfSpeech: '', meaning: '' })
let generation = 0, request: AbortController | null = null, searchRequest: AbortController | null = null

const student = () => encodeURIComponent(props.studentId)
const url = (path: '' | 'search' | 'items' | string) => props.teacher
  ? path === 'search' ? 'api/admin/vocabulary/notebook/search' : `api/admin/vocabulary/students/${student()}/notebook${path ? '/' + path : ''}`
  : `/api/vocabulary/notebook${path ? '/' + path : ''}?studentId=${student()}`
const append = (path: string, query: string) => path + (path.includes('?') ? '&' : '?') + query
const originalText = (original: Original) => [original.word, original.partOfSpeech, original.meaning].filter(Boolean).join(' ')

const groups = computed(() => {
  const byWord = new Map<string, { wordId: string; word: string; wordKey: string; phonetic: string; meanings: Match[] }>()
  for (const match of matches.value) {
    const group = byWord.get(match.wordId) ?? { wordId: match.wordId, word: match.word, wordKey: match.wordKey, phonetic: match.phoneticUs || match.phoneticUk ? `/${match.phoneticUs || match.phoneticUk}/` : '', meanings: [] }
    group.meanings.push(match)
    byWord.set(match.wordId, group)
  }
  return [...byWord.values()]
})
// Lexarbor's catalog key: trimmed, ASCII letters lowered. Its search also lists
// longer words with the same prefix, which do not mean the keyword itself is known.
const catalogKey = (text: string) => text.trim().replace(/[A-Z]/g, letter => letter.toLowerCase())
const exactFound = computed(() => groups.value.some(group => group.wordKey === catalogKey(searchedKeyword.value)))
// Notebook items and catalog meanings share Lexarbor's comparison keys (the memory-card key).
// A rejected item does not count: adding the catalog meaning replaces it.
const inNotebook = (wordKey: string, meaningKey: string) => items.value.some(item =>
  item.status !== 'rejected' && item.wordKey === wordKey && item.meaningKey === meaningKey)

async function call<T>(path: string, options: RequestInit = {}): Promise<T> {
  const response = await props.fetcher(path, { cache: 'no-store', ...options })
  const body = await response.json().catch(() => null)
  if (!response.ok || body?.success !== true) throw new Error(typeof body?.message === 'string' ? body.message : '生词本暂时不可用，请重试')
  return body.data as T
}

async function load() {
  request?.abort()
  const epoch = ++generation, controller = request = new AbortController()
  if (!props.studentId) return
  loading.value = true; error.value = ''
  try {
    const data = await call<{ items: Item[] }>(url(''), { signal: controller.signal })
    if (epoch !== generation) return
    items.value = Array.isArray(data.items) ? data.items : []
    ready.value = true
  } catch (failure) {
    if (epoch === generation && !controller.signal.aborted) error.value = failure instanceof Error ? failure.message : '生词本暂时不可用，请重试'
  } finally {
    if (epoch === generation) loading.value = false
  }
}

async function search() {
  const text = keyword.value.trim()
  if (!text) return
  searchRequest?.abort()
  const controller = searchRequest = new AbortController()
  searching.value = true; searchError.value = ''; notice.value = ''; showSubmit.value = false
  try {
    const data = await call<{ items: Match[] }>(append(url('search'), 'keyword=' + encodeURIComponent(text)), { signal: controller.signal })
    if (controller !== searchRequest) return
    matches.value = Array.isArray(data.items) ? data.items : []
    searchedKeyword.value = text; searched.value = true
    if (!exactFound.value) openSubmit()
  } catch (failure) {
    if (controller === searchRequest && !controller.signal.aborted) searchError.value = failure instanceof Error ? failure.message : '词库暂时不可用，请重试'
  } finally {
    if (controller === searchRequest) searching.value = false
  }
}

function openSubmit() {
  draft.word = searchedKeyword.value || keyword.value.trim(); draft.partOfSpeech = ''; draft.meaning = ''
  showSubmit.value = true
}

async function save(body: object, success: string | ((entry: Item | null) => string)) {
  saving.value = true; notice.value = ''; error.value = ''
  try {
    const entry = await call<Item>(url('items'), { method: 'POST', body: JSON.stringify(body), headers: { 'Content-Type': 'application/json' } })
    notice.value = typeof success === 'string' ? success : success(entry ?? null)
    await load()
  } catch (failure) {
    error.value = failure instanceof Error ? failure.message : '加入失败，请重试'
  } finally {
    saving.value = false
  }
}

const addExisting = (match: Match) => save({ word: match.word, meaningId: match.meaningId }, `已加入「${match.word}」`)

async function submit() {
  const word = draft.word.trim(), meaning = draft.meaning.trim()
  if (!word || !meaning) return
  await save({ word, meaning, ...(draft.partOfSpeech.trim() ? { partOfSpeech: draft.partOfSpeech.trim() } : {}) }, entry => entry?.status === 'ready' ? `已提交「${word}」，已通过审核，可以开始学` : `已提交「${word}」，审核通过后开始学`)
  if (!error.value) showSubmit.value = false
}

function openResubmit(item: Item) {
  edit.word = item.word; edit.partOfSpeech = item.partOfSpeech ?? ''; edit.meaning = item.meaning
  editError.value = ''; notice.value = ''; editing.value = item.id
}

// Either the student or a teacher may resubmit any rejected word; on failure the form stays open with the message.
async function resubmit(item: Item) {
  const word = edit.word.trim(), meaning = edit.meaning.trim(), partOfSpeech = edit.partOfSpeech.trim()
  if (!word || !meaning) return
  saving.value = true; notice.value = ''; editError.value = ''
  try {
    const entry = await call<Item>(url(`items/${encodeURIComponent(item.id)}/resubmit`), { method: 'POST', body: JSON.stringify({ word, meaning, ...(partOfSpeech ? { partOfSpeech } : {}) }), headers: { 'Content-Type': 'application/json' } })
    editing.value = ''
    notice.value = entry?.status === 'ready' ? `已重新提交「${word}」，已通过审核` : `已重新提交「${word}」，审核通过后开始学`
    await load()
  } catch (failure) {
    editError.value = failure instanceof Error ? failure.message : '重新提交失败，请重试'
  } finally {
    saving.value = false
  }
}

async function remove(item: Item) {
  saving.value = true; notice.value = ''; error.value = ''
  try {
    await call(url(`items/${encodeURIComponent(item.id)}/remove`), { method: 'POST', body: '{}', headers: { 'Content-Type': 'application/json' } })
    items.value = items.value.filter(entry => entry.id !== item.id)
  } catch (failure) {
    error.value = failure instanceof Error ? failure.message : '移除失败，请重试'
  } finally {
    saving.value = false
  }
}

watch(() => props.studentId, () => {
  items.value = []; matches.value = []; ready.value = false; searched.value = false; showSubmit.value = false; editing.value = ''; editError.value = ''
  keyword.value = ''; notice.value = ''; searchError.value = ''
  void load()
}, { immediate: true })
onUnmounted(() => { generation++; request?.abort(); searchRequest?.abort() })
</script>

<style scoped>
.vocabulary-notebook { display: flex; flex-direction: column; gap: 14px; }
.notebook-head { display: flex; align-items: flex-start; justify-content: space-between; gap: 12px; }
.notebook-head h2 { margin: 0; font-size: 18px; }
.notebook-head h2 small { font-size: 13px; font-weight: 400; color: var(--color-text-tertiary); }
.notebook-head p { margin: 4px 0 0; font-size: 13px; color: var(--color-text-tertiary); }
.search { display: flex; gap: 8px; }
.search input { flex: 1; min-width: 0; }
input { font: inherit; font-size: 14px; padding: 9px 12px; background: var(--color-surface); color: var(--color-text-primary); border: 1px solid var(--color-border); border-radius: var(--radius-sm); }
.results, .submit { display: flex; flex-direction: column; gap: 10px; padding: 14px; border: 1px solid var(--color-border); border-radius: var(--radius-md); background: var(--color-surface-elevated); }
.result h3, .submit h3 { margin: 0 0 6px; font-size: 15px; }
.result h3 small { margin-left: 6px; font-weight: 400; color: var(--color-text-tertiary); }
.result ul, .items { list-style: none; margin: 0; padding: 0; display: flex; flex-direction: column; gap: 6px; }
.result li, .items li { display: flex; align-items: center; gap: 10px; min-width: 0; }
.items li { padding: 10px 12px; border: 1px solid var(--color-border-subtle); border-radius: var(--radius-md); background: var(--color-surface-elevated); }
.meaning, .item-text { flex: 1; min-width: 0; font-size: 14px; overflow-wrap: anywhere; }
.meaning small { display: block; font-size: 12px; color: var(--color-text-tertiary); }
.item-text i { font-style: normal; color: var(--color-text-tertiary); }
.item-text .review { display: block; margin-top: 2px; font-size: 12px; color: var(--color-accent-red); }
.item-text .revision { display: block; margin-top: 2px; font-size: 12px; color: var(--color-text-tertiary); }
.submit label { display: flex; flex-direction: column; gap: 4px; font-size: 12px; color: var(--color-text-tertiary); }
.hint, .status { margin: 0; font-size: 13px; color: var(--color-text-tertiary); }
.status.error { color: var(--color-accent-red); }
.badges { display: flex; flex-shrink: 0; gap: 4px; }
.badge { padding: 1px 8px; font-size: 11px; border-radius: var(--radius-full); color: var(--color-text-secondary); background: var(--color-surface-subtle); }
.badge.pending { color: var(--color-accent-orange); background: var(--color-accent-orange-bg); }
.badge.rejected { color: var(--color-accent-red); background: var(--color-accent-red-bg); }
.badge.learned { color: var(--color-accent-green); background: var(--color-accent-green-bg); }
.badge.teacher { color: var(--color-accent-blue); background: var(--color-accent-blue-bg); }
.actions { display: flex; gap: 8px; }
.items li.editing { flex-wrap: wrap; }
.resubmit { flex-basis: 100%; }
button { font: inherit; font-size: 13px; flex-shrink: 0; border: 1px solid var(--color-border); border-radius: var(--radius-md); background: var(--color-surface-elevated); color: var(--color-text-primary); padding: 8px 14px; cursor: pointer; }
button:disabled { opacity: 0.5; cursor: default; }
button.primary { background: var(--color-brand); border-color: var(--color-brand); color: var(--color-surface-elevated); font-weight: 600; }
button.add-new { align-self: flex-start; }
button.link { align-self: flex-start; padding: 4px 8px; border: none; background: transparent; font-size: 12px; color: var(--color-text-tertiary); }
@media (max-width: 480px) { .items li { flex-wrap: wrap; } }
</style>
