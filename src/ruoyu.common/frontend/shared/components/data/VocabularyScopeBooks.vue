<template>
  <div class="scope-books">
    <p class="title">学习的词书<small v-if="filledRows.length > 1">按顺序学完一本再学下一本</small></p>

    <ol v-if="filledRows.length" class="rows" aria-label="计划词书">
      <li v-for="{ row, index } in filledRows" :key="row.bookId" class="row" :class="{ open: adjusting === index }">
        <div class="row-main">
          <span class="order" aria-hidden="true">{{ order(index) }}</span>
          <span class="row-body">
            <span class="row-name">{{ bookName(row.bookId) }}</span>
            <span class="row-meta">
              <small>{{ rowScope(row) }}<template v-if="row.locked"> · 老师安排</template></small>
              <span class="row-actions">
            <button v-if="!wholeBookLocked(row)" type="button" class="link" :aria-expanded="adjusting === index" :disabled="disabled" @click="toggleAdjust(index)">{{ adjusting === index ? '收起' : row.locked ? '追加单元' : '调整单元' }}</button>
            <button v-if="!row.locked" type="button" class="link" :disabled="disabled" @click="openPicker(index)">换书</button>
            <button v-if="!row.locked && filledRows.length > 1" type="button" class="link" :disabled="disabled" :aria-label="`移除${bookName(row.bookId)}`" @click="remove(index)">移除</button>
              </span>
            </span>
          </span>
        </div>
        <p v-if="index === current && unitsError && adjusting !== index" class="hint warn" role="alert">{{ unitsError }} <button type="button" class="link" :disabled="disabled" @click="emit('retry-units')">重试单元</button></p>

        <div v-if="adjusting === index" class="units-panel">
          <div class="units-head">
            <p class="hint">{{ row.locked ? '可以在老师安排的单元后追加单元，或改为整本书。' : '不勾选单元表示整本书；所选单元按勾选顺序学习。' }}</p>
            <button type="button" class="link" :disabled="disabled || !row.unitIds.length" @click="emit('whole-book')">{{ row.locked ? '改为整本书' : '清空，学整本书' }}</button>
          </div>
          <p v-if="unitsLoading" class="hint" role="status">正在读取单元…</p>
          <p v-else-if="unitsError" class="hint warn" role="alert">{{ unitsError }} <button type="button" class="link" :disabled="disabled" @click="emit('retry-units')">重试单元</button></p>
          <p v-else-if="unitsReady && !units.length" class="hint">该书没有可选单元，将按整本书学习</p>
          <div v-if="unitsReady && units.length" class="units">
            <label v-for="unit in units" :key="unit.id" class="unit" :class="{ active: row.unitIds.includes(unit.id) }">
              <input type="checkbox" :value="unit.id" :checked="row.unitIds.includes(unit.id)" :disabled="disabled || lockedUnit(row, unit.id)" @change="emit('toggle-unit', unit.id)" />
              <span class="unit-order" aria-hidden="true">{{ row.unitIds.includes(unit.id) ? row.unitIds.indexOf(unit.id) + 1 : '' }}</span>
              <span class="unit-title">{{ unitName(unit) }}</span>
              <span class="unit-count">{{ lockedUnit(row, unit.id) ? '老师安排' : unit.wordCount + ' 词' }}</span>
            </label>
          </div>
          <div class="units-foot">
            <span v-if="unitsReady && units.length" class="summary">{{ row.unitIds.length ? `已选 ${row.unitIds.length} 个单元` : '整本书' }} · 约 {{ selectedWords(row) }} 词</span>
            <button type="button" class="done" @click="adjusting = null">完成</button>
          </div>
        </div>
      </li>
    </ol>

    <section v-if="pickTarget !== null" class="picker" aria-label="选择词书">
      <div class="picker-head">
        <p class="picker-title">{{ typeof pickTarget === 'number' && rows[pickTarget]?.bookId ? `换掉「${bookName(rows[pickTarget]!.bookId)}」` : filledRows.length ? '添加词书' : '选择词书' }}</p>
        <button v-if="canCancelPick" type="button" class="link" @click="picking = null">取消</button>
      </div>
      <input v-model="keyword" class="search" type="search" placeholder="搜索词书名称" aria-label="搜索词书名称" :disabled="disabled" />
      <div v-if="filterValues.category.length || filterValues.educationLevel.length || filterValues.grade.length" class="filters">
        <select v-if="filterValues.category.length" v-model="category" aria-label="分类" :disabled="disabled"><option value="">分类</option><option v-for="value in filterValues.category" :key="value">{{ value }}</option></select>
        <select v-if="filterValues.educationLevel.length" v-model="educationLevel" aria-label="学段" :disabled="disabled"><option value="">学段</option><option v-for="value in filterValues.educationLevel" :key="value">{{ value }}</option></select>
        <select v-if="filterValues.grade.length" v-model="grade" aria-label="年级" :disabled="disabled"><option value="">年级</option><option v-for="value in filterValues.grade" :key="value">{{ value }}</option></select>
      </div>
      <p v-if="booksLoading" class="hint" role="status">词书加载中…</p>
      <p v-else-if="booksError" class="hint warn" role="alert">{{ booksError }} <button type="button" class="link" @click="emit('retry-books')">重试</button></p>
      <p v-else-if="!books.length" class="hint" role="status">词库暂时没有可用的词书，暂时无法设置背单词计划</p>
      <p v-else-if="!matches.length" class="hint">没有符合条件的词书。</p>
      <ul v-if="matches.length" class="choices" aria-label="词书">
        <li v-for="book in matches" :key="book.id">
          <button type="button" class="choice" :disabled="disabled || inPlan(book.id)" :data-book="book.id" @click="pick(book.id)">
            <span class="choice-name">{{ book.bookName }}</span>
            <small v-if="inPlan(book.id)">已在计划中</small>
          </button>
        </li>
      </ul>
    </section>
    <button v-else type="button" class="add" :disabled="disabled || books.length <= filledRows.length" @click="openPicker('add')">＋ 添加词书</button>
  </div>
</template>

<script setup lang="ts">
import { ref, computed, watch } from 'vue'

/** A catalog book; only the name and the three filter fields are shown. */
export interface ScopeBook { id: string; bookName: string; category?: string | null; educationLevel?: string | null; grade?: string | null }
export interface ScopeUnit { id: string; number: number; title?: string | null; wordCount: number }
/** One book of the plan as edited. locked rows (a teacher-controlled plan seen by the student) keep their book and lockedUnitIds. */
export interface ScopeRow { bookId: string; unitIds: string[]; locked?: boolean; lockedUnitIds?: string[] }

/**
 * The book list of a vocabulary plan, shared by the student settings page and the teacher settings form.
 * It only shows the plan's books; the catalog appears when a book is added or replaced, and a book's
 * units only when it is being adjusted. The owner keeps the rows and the current row's units: this
 * component asks it to select a row (load its units), choose a book for the current row, append an
 * empty row, remove a row, toggle a unit or reset to the whole book.
 */
const props = defineProps<{
  books: ScopeBook[]
  rows: ScopeRow[]
  /** The row whose units are loaded. */
  current: number
  units: ScopeUnit[]
  unitsLoading?: boolean
  unitsReady?: boolean
  unitsError?: string
  booksLoading?: boolean
  booksError?: string
  disabled?: boolean
}>()

const emit = defineEmits<{
  'select-row': [index: number]
  'select-book': [bookId: string]
  'add-row': []
  'remove-row': [index: number]
  'toggle-unit': [unitId: string]
  'whole-book': []
  'retry-units': []
  'retry-books': []
}>()

const adjusting = ref<number | null>(null)
// 'add' appends a book; a number replaces that row's book.
const picking = ref<'add' | number | null>(null)
const keyword = ref('')
const category = ref('')
const educationLevel = ref('')
const grade = ref('')

const text = (value: unknown) => typeof value === 'string' ? value.trim() : ''
const filledRows = computed(() => props.rows.map((row, index) => ({ row, index })).filter(({ row }) => !!row.bookId))
// A row without a book (a new plan) always opens the catalog for that row.
const emptyRow = computed(() => props.rows.findIndex(row => !row.bookId))
const pickTarget = computed(() => emptyRow.value >= 0 ? emptyRow.value : picking.value)
const canCancelPick = computed(() => emptyRow.value < 0 && picking.value !== null)
const order = (index: number) => filledRows.value.findIndex(item => item.index === index) + 1
const bookName = (id: string) => props.books.find(book => book.id === id)?.bookName ?? id
const rowScope = (row: ScopeRow) => row.unitIds.length ? `${row.unitIds.length} 个单元` : '整本书'
const wholeBookLocked = (row: ScopeRow) => !!row.locked && !row.lockedUnitIds?.length
const lockedUnit = (row: ScopeRow, id: string) => !!row.locked && !!row.lockedUnitIds?.includes(id)
const unitName = (unit: ScopeUnit) => unit.title?.trim() || `第${unit.number}单元`
const inPlan = (id: string) => props.rows.some(row => row.bookId === id)
// Unit word counts are an upper bound: the server de-duplicates words shared across units.
const selectedWords = (row: ScopeRow) => props.units.filter(unit => !row.unitIds.length || row.unitIds.includes(unit.id))
  .reduce((sum, unit) => sum + unit.wordCount, 0)

const valuesOf = (field: 'category' | 'educationLevel' | 'grade') => [...new Set(props.books.map(book => text(book[field])).filter(Boolean))]
const filterValues = computed(() => ({ category: valuesOf('category'), educationLevel: valuesOf('educationLevel'), grade: valuesOf('grade') }))
const matches = computed(() => {
  const search = keyword.value.trim().toLowerCase()
  return props.books.filter(book =>
    (!search || book.bookName.toLowerCase().includes(search)) &&
    (!category.value || text(book.category) === category.value) &&
    (!educationLevel.value || text(book.educationLevel) === educationLevel.value) &&
    (!grade.value || text(book.grade) === grade.value))
})

function toggleAdjust(index: number) {
  if (props.disabled) return
  if (adjusting.value === index) { adjusting.value = null; return }
  picking.value = null
  if (index !== props.current) emit('select-row', index)
  adjusting.value = index
}

function openPicker(target: 'add' | number) {
  if (props.disabled) return
  adjusting.value = null
  picking.value = target
}

function pick(bookId: string) {
  const target = pickTarget.value
  if (props.disabled || target === null || inPlan(bookId)) return
  if (target === 'add') emit('add-row')
  else if (target !== props.current) emit('select-row', target)
  emit('select-book', bookId)
  picking.value = null
  keyword.value = ''
}

function remove(index: number) {
  if (props.disabled) return
  emit('remove-row', index)
  if (adjusting.value === index) adjusting.value = null
  else if (adjusting.value !== null && adjusting.value > index) adjusting.value--
}

// A row list replaced from outside (a reload) closes the open panels.
watch(() => props.rows.length, (next, previous) => {
  if (next < previous && adjusting.value !== null && adjusting.value >= next) adjusting.value = null
})
</script>

<style scoped>
.scope-books { display: flex; flex-direction: column; gap: 10px; min-width: 0; color: var(--color-text-primary); }
p { margin: 0; line-height: 1.6; }
.title { display: flex; flex-wrap: wrap; align-items: baseline; gap: 4px 8px; font-size: 14px; font-weight: 600; }
.title small { font-size: 12px; font-weight: 400; color: var(--color-text-tertiary); }
.hint { font-size: 12px; color: var(--color-text-tertiary); }
.hint.warn { color: var(--color-accent-red); }
.rows, .choices { list-style: none; margin: 0; padding: 0; display: flex; flex-direction: column; gap: 8px; }
.row { display: flex; flex-direction: column; gap: 8px; padding: 10px 12px; border: 1px solid var(--color-border); border-radius: var(--radius-md); background: var(--color-surface-elevated); }
.row.open { border-color: var(--color-brand); box-shadow: 0 0 0 1px var(--color-brand); }
.row-main { display: flex; align-items: flex-start; gap: 10px; min-width: 0; }
.row-body { flex: 1; min-width: 0; display: flex; flex-direction: column; }
.row-meta { display: flex; align-items: center; justify-content: space-between; gap: 8px; }
.row-meta small { min-width: 0; font-size: 12px; color: var(--color-text-tertiary); }
.order, .unit-order { flex-shrink: 0; display: inline-flex; align-items: center; justify-content: center; width: 20px; height: 20px; font-size: 11px; font-weight: 600; border-radius: var(--radius-full); }
.order { color: var(--color-surface-elevated); background: var(--color-brand); }
.order { margin-top: 1px; }
.row-name { font-size: 14px; font-weight: 500; overflow-wrap: anywhere; }
.row-actions { flex-shrink: 0; display: flex; align-items: center; margin-right: -6px; }
.units-panel { display: flex; flex-direction: column; gap: 10px; padding-top: 10px; border-top: 1px solid var(--color-border-subtle); }
.units-head { display: flex; align-items: flex-start; justify-content: space-between; gap: 8px; }
.units-head button { flex-shrink: 0; white-space: nowrap; }
.units { display: grid; grid-template-columns: repeat(auto-fill, minmax(150px, 1fr)); gap: 6px; max-height: 260px; overflow-y: auto; }
.unit { position: relative; display: flex; align-items: center; gap: 8px; padding: 8px 10px; font-size: 13px; cursor: pointer; border: 1px solid var(--color-border); border-radius: var(--radius-sm); background: var(--color-surface-elevated); }
.unit.active { border-color: var(--color-brand); background: var(--color-surface-subtle); }
.unit input { position: absolute; opacity: 0; pointer-events: none; }
.unit:has(input:focus-visible) { outline: 2px solid var(--color-brand); outline-offset: 2px; }
.unit:has(input:disabled) { cursor: default; opacity: 0.6; }
.unit-order { border: 1px solid var(--color-border-hover); color: var(--color-surface-elevated); }
.unit.active .unit-order { background: var(--color-brand); border-color: var(--color-brand); }
.unit-title { flex: 1; min-width: 0; overflow-wrap: anywhere; }
.unit-count { flex-shrink: 0; font-size: 12px; color: var(--color-text-tertiary); }
.units-foot { display: flex; align-items: center; justify-content: space-between; gap: 8px; }
.summary { font-size: 13px; font-weight: 500; }
.picker { display: flex; flex-direction: column; gap: 8px; padding: 12px; border: 1px dashed var(--color-border-hover); border-radius: var(--radius-md); background: var(--color-surface-subtle); }
.picker-head { display: flex; align-items: center; justify-content: space-between; gap: 8px; }
.picker-title { font-size: 13px; font-weight: 600; overflow-wrap: anywhere; }
.search, select { font: inherit; font-size: 14px; min-width: 0; padding: 8px 10px; color: var(--color-text-primary); background: var(--color-surface-elevated); border: 1px solid var(--color-border); border-radius: var(--radius-sm); }
.filters { display: grid; grid-template-columns: repeat(auto-fit, minmax(88px, 1fr)); gap: 6px; }
.filters select { font-size: 13px; padding: 7px 8px; }
.choices { max-height: 280px; overflow-y: auto; gap: 4px; }
.choice { width: 100%; display: flex; align-items: center; justify-content: space-between; gap: 8px; padding: 10px 12px; text-align: left; }
.choice-name { min-width: 0; overflow-wrap: anywhere; }
.choice small { flex-shrink: 0; font-size: 12px; color: var(--color-text-tertiary); }
button { font: inherit; font-size: 14px; border: 1px solid var(--color-border); border-radius: var(--radius-md); background: var(--color-surface-elevated); color: var(--color-text-primary); cursor: pointer; transition: border-color 0.2s var(--ease-out-quart), background 0.2s var(--ease-out-quart); }
button:hover:not(:disabled) { border-color: var(--color-border-hover); }
button:disabled { opacity: 0.5; cursor: default; }
button.link { padding: 4px 6px; border: none; background: transparent; font-size: 13px; color: var(--color-brand); }
button.link:hover:not(:disabled) { color: var(--color-brand-light); }
.done { padding: 6px 16px; font-size: 13px; }
.add { align-self: flex-start; padding: 8px 14px; font-size: 13px; color: var(--color-brand); border-style: dashed; }
@media (max-width: 480px) {
  .units { grid-template-columns: 1fr 1fr; }
  .add { align-self: stretch; }
}
</style>
