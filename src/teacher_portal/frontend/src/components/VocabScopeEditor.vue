<template>
  <div class="scope-editor">
    <VocabularyScopeBooks
      :books="books"
      :books-loading="booksLoading"
      :books-error="booksError"
      :rows="rows"
      :current="rowIndex"
      :units="units"
      :units-loading="unitsLoading"
      :units-ready="unitsReady"
      :units-error="unitsMessage"
      :disabled="disabled"
      @select-row="selectRow"
      @select-book="selectBook"
      @add-row="addRow"
      @remove-row="removeRow"
      @toggle-unit="toggleUnit"
      @whole-book="wholeBook"
      @retry-units="retryUnits"
      @retry-books="emit('retry-books')"
    />

    <fieldset v-if="!scopeOnly" :disabled="disabled">
      <legend>每组词数</legend>
      <div class="daily">
        <button type="button" class="stepper" aria-label="减少每组词数" :disabled="daily <= 1" @click="setDaily(daily - 1)">−</button>
        <input v-model.number="daily" type="number" aria-label="每组词数" min="1" max="200" required />
        <button type="button" class="stepper" aria-label="增加每组词数" :disabled="daily >= 200" @click="setDaily(daily + 1)">＋</button>
        <span class="unit-label">个 / 组</span>
      </div>
      <div class="presets"><button v-for="value in presets" :key="value" type="button" :class="{ active: daily === value }" @click="setDaily(value)">{{ value }}</button></div>
      <p v-if="estimateDays" class="hint">按每组 {{ daily }} 个，约 {{ estimateDays }} 天学完{{ rows.length > 1 ? `「${bookName(current.bookId)}」` : '所选范围' }}的新词</p>
    </fieldset>
  </div>
</template>

<script setup lang="ts">
import { ref, computed, watch, onUnmounted } from 'vue'
import VocabularyScopeBooks from '@shared/components/data/VocabularyScopeBooks.vue'
import {
  useVocabulary,
  type VocabCatalogBook,
  type VocabCatalogUnit,
  type VocabPlanSegment,
  type VocabScopeValue,
} from '@/composables/useVocabulary'

/**
 * The teacher's vocabulary settings form. The book list is the shared VocabularyScopeBooks (the student
 * settings page uses the same one): the plan's books in order, the catalog only when a book is added or
 * replaced, and a book's units only while it is adjusted; the per-group count follows. It starts from
 * initialSegments / initialDaily (re-create it with a new key to start over) and reports every
 * change; ready is false until each book is chosen and a changed book's units have loaded.
 */
const props = defineProps<{
  books: VocabCatalogBook[]
  booksLoading?: boolean
  booksError?: string
  initialSegments?: VocabPlanSegment[] | null
  initialDaily?: number | null
  scopeOnly?: boolean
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

// Units belong to one book at a time; late responses for another book are dropped.
const units = ref<VocabCatalogUnit[]>([])
const unitsBookId = ref('')
const unitsLoading = ref(false)
const unitsError = ref('')
const unitsReady = computed(() => !!current.value.bookId && unitsBookId.value === current.value.bookId)
let unitsController: AbortController | null = null
let unitsGeneration = 0
let disposed = false

const bookName = (id: string) => props.books.find(book => book.id === id)?.bookName ?? id
const usedElsewhere = (id: string) => rows.value.some((row, index) => index !== rowIndex.value && row.bookId === id)
const sameUnits = (left: readonly string[], right: readonly string[]) => left.length === right.length && left.every((id, index) => id === right[index])
const rowChanged = (row: Row) => row.origin === null || row.bookId !== row.origin || !sameUnits(row.unitIds, row.originUnits)
const unitsMessage = computed(() => unitsError.value
  ? rowChanged(current.value) ? '单元列表加载失败，加载成功后才能保存' : '单元列表加载失败，已保留原单元范围' : '')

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
fieldset { display: flex; flex-direction: column; gap: 12px; min-width: 0; margin: 0; padding: 14px 0 0; border: none; border-top: 1px solid var(--color-border-subtle); }
legend { padding: 0; margin-bottom: 4px; font-size: 14px; font-weight: 600; float: left; width: 100%; }
legend + * { clear: both; }
input[type="number"] { font: inherit; font-size: 14px; padding: 8px 10px; min-width: 0; background: var(--color-surface); color: var(--color-text-primary); border: 1px solid var(--color-border); border-radius: var(--radius-sm); }
.daily { display: flex; align-items: center; gap: 8px; }
.daily input { width: 88px; text-align: center; font-size: 18px; font-weight: 600; }
.unit-label { font-size: 13px; color: var(--color-text-tertiary); }
.presets { display: flex; flex-wrap: wrap; gap: 6px; }
.presets button { padding: 6px 14px; border-radius: var(--radius-full); font-size: 13px; }
.presets button.active { background: var(--color-brand); border-color: var(--color-brand); color: var(--color-surface-elevated); }
button { font: inherit; font-size: 14px; border: 1px solid var(--color-border); border-radius: var(--radius-md); background: var(--color-surface-elevated); color: var(--color-text-primary); padding: 10px 16px; cursor: pointer; transition: border-color 0.2s var(--ease-out-quart), background 0.2s var(--ease-out-quart); }
button:hover:not(:disabled) { border-color: var(--color-border-hover); } button:disabled { opacity: 0.5; cursor: default; }
button.stepper { width: 40px; height: 40px; padding: 0; font-size: 18px; }
</style>
