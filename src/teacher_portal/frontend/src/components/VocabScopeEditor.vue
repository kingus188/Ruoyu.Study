<template>
  <div class="scope-editor">
    <div class="segments" aria-label="计划词书">
      <p class="segments-title">学习顺序<small>学完一本再学下一本</small></p>
      <ol>
        <li v-for="(row, index) in rows" :key="index" class="segment" :class="{ active: index === rowIndex }">
          <button type="button" class="segment-pick" :aria-pressed="index === rowIndex" :disabled="disabled" @click="selectRow(index)">
            <span class="order" aria-hidden="true">{{ index + 1 }}</span>
            <span class="segment-name">{{ row.bookId ? bookName(row.bookId) : '请选择词书' }}<small>{{ row.unitIds.length ? `${row.unitIds.length} 个单元` : '整书' }}</small></span>
          </button>
          <button v-if="rows.length > 1" type="button" class="link" :disabled="disabled" :aria-label="`移除第 ${index + 1} 本书`" @click="removeRow(index)">移除</button>
        </li>
      </ol>
      <button type="button" class="link add-book" :disabled="disabled || rows.some(row => !row.bookId) || books.length <= rows.length" @click="addRow">＋ 追加词书</button>
    </div>

    <fieldset :disabled="disabled">
      <legend><span class="step">1</span>选择词书</legend>
      <div v-if="filterValues.category.length || filterValues.educationLevel.length || filterValues.grade.length" class="filters">
        <label>分类<select v-model="category"><option value="">全部</option><option v-for="value in filterValues.category" :key="value">{{ value }}</option></select></label>
        <label>学段<select v-model="educationLevel"><option value="">全部</option><option v-for="value in filterValues.educationLevel" :key="value">{{ value }}</option></select></label>
        <label>年级<select v-model="grade"><option value="">全部</option><option v-for="value in filterValues.grade" :key="value">{{ value }}</option></select></label>
      </div>
      <div v-if="bookChoices.length" class="books" role="radiogroup" aria-label="词书">
        <label v-for="book in bookChoices" :key="book.id" class="choice book" :class="{ active: book.id === current.bookId }">
          <input type="radio" name="vocab-scope-book" :value="book.id" :checked="book.id === current.bookId" :disabled="usedElsewhere(book.id)" @change="selectBook(book.id)" />
          <span class="book-name">{{ book.bookName }}<small v-if="!filteredBooks.includes(book)">（当前选择）</small><small v-else-if="usedElsewhere(book.id)">（已在计划中）</small></span>
          <span v-if="bookTags(book).length" class="tags"><span v-for="tag in bookTags(book)" :key="tag">{{ tag }}</span></span>
          <span v-if="text(book.description)" class="book-desc">{{ text(book.description) }}</span>
        </label>
      </div>
      <p v-if="booksLoading" class="hint" role="status">词书加载中…</p>
      <p v-else-if="booksError" class="hint warn" role="alert">{{ booksError }} <button type="button" class="link" @click="emit('retry-books')">重试</button></p>
      <p v-else-if="!books.length" class="hint" role="status">词库暂时没有可用的词书，暂时无法设置背单词计划</p>
      <p v-else-if="!filteredBooks.length" class="hint">没有符合筛选条件的词书。</p>
    </fieldset>

    <fieldset v-if="current.bookId" :disabled="disabled">
      <legend><span class="step">2</span>选择单元</legend>
      <div class="units-head"><p class="hint">不勾选单元表示整书；所选单元按勾选顺序学习。</p><button type="button" class="link" :disabled="!current.unitIds.length" @click="wholeBook">清空，学整书</button></div>
      <p v-if="unitsLoading" class="hint" role="status">正在读取单元…</p>
      <p v-else-if="unitsError" class="hint warn" role="alert">{{ rowChanged(current) ? '单元列表加载失败，加载成功后才能保存' : '单元列表加载失败，已保留原单元范围' }} <button type="button" class="link" @click="retryUnits">重试单元</button></p>
      <p v-else-if="unitsReady && !units.length" class="hint">该书没有可选单元，将按整本书学习</p>
      <div v-if="unitsReady && units.length" class="units">
        <label v-for="unit in units" :key="unit.id" class="choice unit" :class="{ active: current.unitIds.includes(unit.id) }">
          <input type="checkbox" :value="unit.id" :checked="current.unitIds.includes(unit.id)" @change="toggleUnit(unit.id)" />
          <span class="order" aria-hidden="true">{{ current.unitIds.includes(unit.id) ? current.unitIds.indexOf(unit.id) + 1 : '' }}</span>
          <span class="unit-title">{{ getVocabUnitDisplayName(unit) }}</span>
          <span class="unit-count">{{ unit.wordCount }} 词</span>
        </label>
      </div>
      <p v-if="unitsReady && units.length" class="summary">{{ current.unitIds.length ? `已选 ${current.unitIds.length} 个单元` : '整书' }} · 约 {{ selectedWords }} 词</p>
    </fieldset>

    <fieldset :disabled="disabled">
      <legend><span class="step">{{ current.bookId ? 3 : 2 }}</span>每组词数</legend>
      <div class="daily">
        <button type="button" class="stepper" aria-label="减少每组词数" :disabled="daily <= 1" @click="setDaily(daily - 1)">−</button>
        <input v-model.number="daily" type="number" aria-label="每组词数" min="1" max="200" required />
        <button type="button" class="stepper" aria-label="增加每组词数" :disabled="daily >= 200" @click="setDaily(daily + 1)">＋</button>
        <span class="unit-label">个 / 组</span>
      </div>
      <div class="presets"><button v-for="value in presets" :key="value" type="button" :class="{ active: daily === value }" @click="setDaily(value)">{{ value }}</button></div>
      <p v-if="estimateDays" class="hint">按每组 {{ daily }} 个，约 {{ estimateDays }} 天学完{{ rows.length > 1 ? '这本书' : '所选范围' }}的新词</p>
    </fieldset>
  </div>
</template>

<script setup lang="ts">
import { ref, computed, watch, onUnmounted } from 'vue'
import {
  useVocabulary,
  getVocabUnitDisplayName,
  type VocabCatalogBook,
  type VocabCatalogUnit,
  type VocabPlanSegment,
  type VocabScopeValue,
} from '@/composables/useVocabulary'

/**
 * The teacher's vocabulary settings form, laid out like the student settings page: an ordered
 * book list, the selected book's units in learning order and the per-group count. It starts from
 * initialSegments / initialDaily (re-create it with a new key to start over) and reports every
 * change; ready is false until each book is chosen and a changed book's units have loaded.
 */
const props = defineProps<{
  books: VocabCatalogBook[]
  booksLoading?: boolean
  booksError?: string
  initialSegments?: VocabPlanSegment[] | null
  initialDaily?: number | null
  disabled?: boolean
}>()

const emit = defineEmits<{
  change: [value: VocabScopeValue]
  'retry-books': []
}>()

interface Row { bookId: string; unitIds: string[]; origin: string | null; originUnits: string[] }

const { fetchCatalogUnits } = useVocabulary()
const presets = [10, 20, 30, 50]
const initialRows = (): Row[] => {
  const rows = (props.initialSegments ?? []).map(segment => ({
    bookId: segment.bookId, unitIds: [...(segment.unitIds ?? [])], origin: segment.bookId, originUnits: [...(segment.unitIds ?? [])],
  }))
  return rows.length ? rows : [{ bookId: '', unitIds: [], origin: null, originUnits: [] }]
}
const rows = ref<Row[]>(initialRows())
const rowIndex = ref(0)
const daily = ref<number>(props.initialDaily ?? 20)
const current = computed(() => rows.value[rowIndex.value]!)
const category = ref('')
const educationLevel = ref('')
const grade = ref('')

// Units belong to one book at a time; late responses for another book are dropped.
const units = ref<VocabCatalogUnit[]>([])
const unitsBookId = ref('')
const unitsLoading = ref(false)
const unitsError = ref('')
const unitsReady = computed(() => !!current.value.bookId && unitsBookId.value === current.value.bookId)
let unitsController: AbortController | null = null
let unitsGeneration = 0
let disposed = false

const text = (value: unknown) => typeof value === 'string' ? value.trim() : ''
const bookName = (id: string) => props.books.find(book => book.id === id)?.bookName ?? id
const bookTags = (book: VocabCatalogBook) => [book.category, book.educationLevel, book.grade].map(text).filter(Boolean)
const valuesOf = (field: 'category' | 'educationLevel' | 'grade') => [...new Set(props.books.map(book => text(book[field])).filter(Boolean))]
const filterValues = computed(() => ({ category: valuesOf('category'), educationLevel: valuesOf('educationLevel'), grade: valuesOf('grade') }))
const filteredBooks = computed(() => props.books.filter(book =>
  (!category.value || text(book.category) === category.value) &&
  (!educationLevel.value || text(book.educationLevel) === educationLevel.value) &&
  (!grade.value || text(book.grade) === grade.value)))
// Keep the current book visible even when the filters hide it.
const bookChoices = computed(() => {
  const selected = props.books.find(book => book.id === current.value.bookId)
  return selected && !filteredBooks.value.includes(selected) ? [selected, ...filteredBooks.value] : filteredBooks.value
})
const usedElsewhere = (id: string) => rows.value.some((row, index) => index !== rowIndex.value && row.bookId === id)
const sameUnits = (left: readonly string[], right: readonly string[]) => left.length === right.length && left.every((id, index) => id === right[index])
const rowChanged = (row: Row) => row.origin === null || row.bookId !== row.origin || !sameUnits(row.unitIds, row.originUnits)

// Unit word counts are an upper bound: the server de-duplicates words shared across units.
const selectedWords = computed(() => units.value.filter(unit => !current.value.unitIds.length || current.value.unitIds.includes(unit.id))
  .reduce((sum, unit) => sum + unit.wordCount, 0))
const estimateDays = computed(() => unitsReady.value && selectedWords.value > 0 && daily.value >= 1 ? Math.ceil(selectedWords.value / daily.value) : 0)

const value = computed<VocabScopeValue>(() => {
  const segments = rows.value.map(row => ({ bookId: row.bookId, unitIds: row.unitIds.length ? [...row.unitIds] : null }))
  const initial = props.initialSegments ?? []
  const scopeChanged = segments.length !== initial.length || segments.some((segment, index) =>
    segment.bookId !== initial[index]!.bookId || !sameUnits(segment.unitIds ?? [], initial[index]!.unitIds ?? []))
  const dailyValid = Number.isInteger(daily.value) && daily.value >= 1 && daily.value <= 200
  // A changed book is saved only after its unit list has loaded, so the units shown are the units sent.
  const ready = dailyValid && rows.value.every(row => !!row.bookId) && !(rowChanged(current.value) && !unitsReady.value)
  return { segments, dailyNewWords: daily.value, ready, scopeChanged }
})
watch(value, next => emit('change', next), { immediate: true })

function loadUnits() {
  unitsController?.abort()
  const generation = ++unitsGeneration
  const bookId = current.value.bookId
  units.value = []
  unitsBookId.value = ''
  unitsError.value = ''
  unitsLoading.value = false
  if (!bookId) return
  const controller = new AbortController()
  unitsController = controller
  unitsLoading.value = true
  const live = () => !disposed && !controller.signal.aborted && generation === unitsGeneration && current.value.bookId === bookId
  fetchCatalogUnits(bookId, controller.signal).then((result) => {
    if (!live()) return
    if (result.success) {
      units.value = result.data ?? []
      unitsBookId.value = bookId
    } else unitsError.value = result.message || '单元列表加载失败'
  }).catch(() => {
    if (live()) unitsError.value = '单元列表加载失败'
  }).finally(() => {
    if (generation === unitsGeneration) unitsLoading.value = false
  })
}

function selectBook(bookId: string) {
  if (props.disabled || !bookId || bookId === current.value.bookId || usedElsewhere(bookId)) return
  current.value.bookId = bookId
  current.value.unitIds = []
  loadUnits()
}

function selectRow(index: number) {
  if (props.disabled || index === rowIndex.value || !rows.value[index]) return
  rowIndex.value = index
  loadUnits()
}

/** Appends an empty book after the current list; the teacher then picks the book and its units. */
function addRow() {
  if (props.disabled || rows.value.some(row => !row.bookId) || props.books.length <= rows.value.length) return
  rows.value.push({ bookId: '', unitIds: [], origin: null, originUnits: [] })
  rowIndex.value = rows.value.length - 1
  loadUnits()
}

function removeRow(index: number) {
  if (props.disabled || rows.value.length <= 1 || !rows.value[index]) return
  const selected = rowIndex.value
  rows.value.splice(index, 1)
  rowIndex.value = Math.min(index < selected ? selected - 1 : selected, rows.value.length - 1)
  if (index === selected) loadUnits()
}

function toggleUnit(unitId: string) {
  const ids = current.value.unitIds
  current.value.unitIds = ids.includes(unitId) ? ids.filter(id => id !== unitId) : [...ids, unitId]
}

const wholeBook = () => { current.value.unitIds = [] }
const retryUnits = () => { if (!props.disabled && current.value.bookId) loadUnits() }
const setDaily = (count: number) => { daily.value = Math.min(200, Math.max(1, Math.round(Number(count) || 1))) }

loadUnits()
onUnmounted(() => { disposed = true; unitsGeneration++; unitsController?.abort() })
</script>

<style scoped>
.scope-editor { display: flex; flex-direction: column; gap: 14px; color: var(--color-text-primary); }
p { line-height: 1.6; color: var(--color-text-secondary); font-size: 14px; margin: 0; }
.hint { font-size: 12px; color: var(--color-text-tertiary); }
.hint.warn { color: var(--color-accent-red); }
fieldset { display: flex; flex-direction: column; gap: 12px; min-width: 0; margin: 0; padding: 14px 0 0; border: none; border-top: 1px solid var(--color-border-subtle); }
legend { display: flex; align-items: center; gap: 8px; padding: 0; margin-bottom: 4px; font-size: 14px; font-weight: 600; float: left; width: 100%; }
legend + * { clear: both; }
.step { display: inline-flex; align-items: center; justify-content: center; width: 20px; height: 20px; font-size: 12px; color: var(--color-surface-elevated); background: var(--color-brand); border-radius: var(--radius-full); }
.filters { display: grid; grid-template-columns: repeat(3, minmax(0, 1fr)); gap: 8px; }
.filters label { display: flex; flex-direction: column; gap: 4px; font-size: 12px; color: var(--color-text-tertiary); }
select, input[type="number"] { font: inherit; font-size: 14px; padding: 8px 10px; min-width: 0; background: var(--color-surface); color: var(--color-text-primary); border: 1px solid var(--color-border); border-radius: var(--radius-sm); }
.books { display: grid; grid-template-columns: repeat(auto-fill, minmax(200px, 1fr)); gap: 8px; max-height: 320px; overflow-y: auto; }
.choice { position: relative; display: flex; cursor: pointer; border: 1px solid var(--color-border); border-radius: var(--radius-md); background: var(--color-surface-elevated); transition: border-color 0.2s var(--ease-out-quart), background 0.2s var(--ease-out-quart); }
.choice:hover { border-color: var(--color-border-hover); }
.choice.active { border-color: var(--color-brand); background: var(--color-surface-subtle); box-shadow: 0 0 0 1px var(--color-brand); }
.choice input { position: absolute; opacity: 0; pointer-events: none; }
.choice:has(input:focus-visible) { outline: 2px solid var(--color-brand); outline-offset: 2px; }
.choice:has(input:disabled), fieldset:disabled .choice { cursor: default; opacity: 0.6; }
.book { flex-direction: column; gap: 6px; padding: 12px 14px; }
.book-name { font-size: 14px; font-weight: 600; } .book-name small { font-weight: 400; color: var(--color-text-tertiary); }
.tags { display: flex; flex-wrap: wrap; gap: 4px; } .tags span { padding: 1px 8px; font-size: 11px; color: var(--color-text-secondary); background: var(--color-surface-subtle); border-radius: var(--radius-full); }
.book-desc { font-size: 12px; color: var(--color-text-tertiary); line-height: 1.5; }
.units-head { display: flex; align-items: center; justify-content: space-between; gap: 8px; }
.units-head button { flex-shrink: 0; white-space: nowrap; }
.units { display: grid; grid-template-columns: repeat(auto-fill, minmax(160px, 1fr)); gap: 8px; max-height: 280px; overflow-y: auto; }
.unit { align-items: center; gap: 8px; padding: 10px 12px; font-size: 13px; }
.order { flex-shrink: 0; display: inline-flex; align-items: center; justify-content: center; width: 20px; height: 20px; font-size: 11px; font-weight: 600; border: 1px solid var(--color-border-hover); border-radius: var(--radius-full); color: var(--color-surface-elevated); }
.unit.active .order { background: var(--color-brand); border-color: var(--color-brand); }
.unit-title { flex: 1; min-width: 0; overflow-wrap: anywhere; } .unit-count { flex-shrink: 0; font-size: 12px; color: var(--color-text-tertiary); }
.summary { font-size: 13px; font-weight: 500; color: var(--color-text-primary); }
.segments { display: flex; flex-direction: column; gap: 8px; }
.segments-title { display: flex; align-items: baseline; gap: 8px; font-size: 14px; font-weight: 600; color: var(--color-text-primary); }
.segments-title small { font-size: 12px; font-weight: 400; color: var(--color-text-tertiary); }
.segments ol { list-style: none; margin: 0; padding: 0; display: flex; flex-direction: column; gap: 6px; }
.segment { display: flex; align-items: center; gap: 8px; min-width: 0; }
.segment-pick { flex: 1; min-width: 0; display: flex; align-items: center; gap: 10px; padding: 8px 12px; text-align: left; }
.segment.active .segment-pick { border-color: var(--color-brand); box-shadow: 0 0 0 1px var(--color-brand); }
.segment .order { background: var(--color-brand); border-color: var(--color-brand); }
.segment-name { flex: 1; min-width: 0; font-size: 14px; font-weight: 500; overflow-wrap: anywhere; }
.segment-name small { display: block; font-size: 12px; font-weight: 400; color: var(--color-text-tertiary); }
.add-book { align-self: flex-start; }
.daily { display: flex; align-items: center; gap: 8px; }
.daily input { width: 88px; text-align: center; font-size: 18px; font-weight: 600; }
.unit-label { font-size: 13px; color: var(--color-text-tertiary); }
.presets { display: flex; flex-wrap: wrap; gap: 6px; }
.presets button { padding: 6px 14px; border-radius: var(--radius-full); font-size: 13px; }
.presets button.active { background: var(--color-brand); border-color: var(--color-brand); color: var(--color-surface-elevated); }
button { font: inherit; font-size: 14px; border: 1px solid var(--color-border); border-radius: var(--radius-md); background: var(--color-surface-elevated); color: var(--color-text-primary); padding: 10px 16px; cursor: pointer; transition: border-color 0.2s var(--ease-out-quart), background 0.2s var(--ease-out-quart); }
button:hover:not(:disabled) { border-color: var(--color-border-hover); } button:disabled { opacity: 0.5; cursor: default; }
button.stepper { width: 40px; height: 40px; padding: 0; font-size: 18px; }
button.link { padding: 4px 8px; border: none; background: transparent; font-size: 12px; color: var(--color-text-tertiary); }
button.link:hover:not(:disabled) { color: var(--color-text-primary); }
@media (max-width: 480px) { .filters { gap: 6px; } .books { grid-template-columns: 1fr; } }
</style>
