<template>
  <div ref="list" class="scope-books">
    <p v-if="filledRows.length" class="title">学习的词书<small v-if="filledRows.length > 1">按顺序学完一本再学下一本</small></p>

    <ol v-if="filledRows.length" class="rows" aria-label="计划词书">
      <li v-for="{ row, index } in filledRows" :key="row.bookId" class="row" :class="{ open: adjusting === index }">
        <div class="row-main">
          <span class="ip-book-cover" :data-tone="tone(row.bookId)" aria-hidden="true"><b>{{ order(index) }}</b></span>
          <span class="row-body">
            <span class="row-name">{{ bookName(row.bookId) }}</span>
            <small>{{ rowScope(row) }}<template v-if="row.locked"> · 老师安排</template></small>
          </span>
          <span class="row-actions">
            <button v-if="!wholeBookLocked(row)" type="button" class="link" :aria-expanded="adjusting === index" :disabled="disabled" @click="toggleAdjust(index)">{{ adjusting === index ? '收起' : row.locked ? '追加单元' : '调整单元' }}</button>
            <button v-if="!row.locked" type="button" class="link quiet" :disabled="disabled" @click="openPicker(index)">换书</button>
            <button v-if="!row.locked && filledRows.length > 1" type="button" class="link quiet danger" :disabled="disabled" :aria-label="`移除${bookName(row.bookId)}`" @click="remove(index)">移除</button>
          </span>
        </div>
        <p v-if="index === current && unitsError && adjusting !== index" class="hint warn" role="alert">{{ unitsError }} <button type="button" class="link" :disabled="disabled" @click="emit('retry-units')">重试单元</button></p>

        <div v-if="adjusting === index" class="units-panel">
          <div class="units-head">
            <p class="hint">{{ row.locked ? '可以在老师安排的单元后追加单元，或改为整本书。' : '不勾选单元表示整本书；所选单元按勾选顺序学习。' }}</p>
            <button type="button" class="link" :disabled="disabled || !row.unitIds.length" @click="emit('whole-book')">{{ row.locked ? '改为整本书' : '清空，学整本书' }}</button>
          </div>
          <p v-if="unitsLoading" class="hint ip-loading" role="status">正在读取单元…</p>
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
      <div class="tools">
        <input v-model="keyword" class="search" type="search" placeholder="搜索词书名称" aria-label="搜索词书名称" :disabled="disabled" />
        <div v-if="filterValues.category.length || filterValues.educationLevel.length || filterValues.grade.length" class="filters">
          <select v-if="filterValues.category.length" v-model="category" :class="{ set: category }" aria-label="分类" :disabled="disabled"><option value="">分类</option><option v-for="value in filterValues.category" :key="value">{{ value }}</option></select>
          <select v-if="filterValues.educationLevel.length" v-model="educationLevel" :class="{ set: educationLevel }" aria-label="学段" :disabled="disabled"><option value="">学段</option><option v-for="value in filterValues.educationLevel" :key="value">{{ value }}</option></select>
          <select v-if="filterValues.grade.length" v-model="grade" :class="{ set: grade }" aria-label="年级" :disabled="disabled"><option value="">年级</option><option v-for="value in filterValues.grade" :key="value">{{ value }}</option></select>
        </div>
      </div>
      <p v-if="books.length" class="found"><span role="status">{{ filtered ? `找到 ${matches.length} 本` : `共 ${books.length} 本` }}</span><button v-if="filtered" type="button" class="link" :disabled="disabled" @click="clearFilters">清除筛选</button></p>
      <p v-if="booksLoading" class="hint ip-loading" role="status">词书加载中…</p>
      <p v-else-if="booksError" class="hint warn" role="alert">{{ booksError }} <button type="button" class="link" @click="emit('retry-books')">重试</button></p>
      <p v-else-if="!books.length" class="hint" role="status">词库暂时没有可用的词书，暂时无法设置背单词计划</p>
      <p v-else-if="!matches.length" class="hint">没有符合条件的词书。</p>
      <ul v-if="matches.length" class="choices" aria-label="词书">
        <li v-for="book in matches" :key="book.id">
          <button type="button" class="choice" :disabled="disabled || inPlan(book.id)" :data-book="book.id" @click="pick(book.id)">
            <span class="ip-book-cover" :data-tone="tone(book.id)" aria-hidden="true"></span>
            <span class="choice-name">{{ book.bookName }}<small v-if="inPlan(book.id)">已在计划中</small></span>
          </button>
        </li>
      </ul>
    </section>
    <button v-else type="button" class="add" :disabled="disabled || books.length <= filledRows.length" @click="openPicker('add')">＋ 添加词书</button>
  </div>
</template>

<script setup lang="ts">
import { ref, computed, nextTick, watch } from 'vue'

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

const list = ref<HTMLElement | null>(null)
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
// The catalog position picks the cover, so a book looks the same in the plan and in the catalog.
const tone = (id: string) => Math.max(0, props.books.findIndex(book => book.id === id)) % 5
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

const filtered = computed(() => !!(keyword.value.trim() || category.value || educationLevel.value || grade.value))
function clearFilters() {
  keyword.value = category.value = educationLevel.value = grade.value = ''
  focusIn('.search')
}
/** The control that was used is gone after the list changes; keep the keyboard next to where it was. */
function focusIn(selector: string) {
  void nextTick(() => list.value?.querySelector<HTMLElement>(selector)?.focus({ preventScroll: true }))
}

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
  void nextTick(() => {
    const picker = list.value?.querySelector<HTMLElement>('.picker')
    picker?.querySelector<HTMLElement>('.picker-head .link')?.focus({ preventScroll: true })
    picker?.scrollIntoView({ block: 'nearest', behavior: 'smooth' })
  })
}

function pick(bookId: string) {
  const target = pickTarget.value
  if (props.disabled || target === null || inPlan(bookId)) return
  if (target === 'add') emit('add-row')
  else if (target !== props.current) emit('select-row', target)
  emit('select-book', bookId)
  picking.value = null
  keyword.value = ''
  focusIn(target === 'add' ? '.row:last-child .row-actions .link' : `.row:nth-child(${target + 1}) .row-actions .link`)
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
.scope-books { display: flex; flex-direction: column; gap: 12px; min-width: 0; color: var(--color-text-primary); }
p { margin: 0; line-height: 1.6; }
.title { display: flex; flex-wrap: wrap; align-items: baseline; gap: 4px 10px; font-size: 12px; font-weight: 600; letter-spacing: .08em; color: var(--color-text-tertiary); }
.title small { font-size: 12px; font-weight: 400; letter-spacing: 0; }
.hint { font-size: 12px; color: var(--color-text-tertiary); }
.hint.warn { color: var(--color-accent-red); }
.rows, .choices { list-style: none; margin: 0; padding: 0; }
.rows { display: flex; flex-direction: column; gap: 10px; }

/* Plan books */
.row { container-type: inline-size; border: 1px solid var(--color-border); border-radius: var(--radius-lg); background: var(--paper-high); transition: border-color .2s var(--ease-out-quart), box-shadow .2s var(--ease-out-quart); }
.row.open { border-color: color-mix(in srgb, var(--color-brand) 55%, var(--color-border)); box-shadow: 0 14px 30px -24px var(--color-brand); }
.row > .hint { padding: 0 14px 12px; }
.row-main { display: grid; grid-template-columns: auto minmax(0, 1fr) auto; align-items: center; gap: 4px 14px; padding: 12px 14px; }
.row-body { min-width: 0; display: grid; gap: 3px; }
.row-name { font-size: 15px; font-weight: 600; line-height: 1.45; overflow-wrap: anywhere; }
.row-body small { font-size: 12px; color: var(--color-text-tertiary); }
.row-actions { display: flex; align-items: center; gap: 2px; margin-right: -4px; }
@container (max-width: 430px) {
  .row-main > .ip-book-cover { grid-row: 1 / 3; }
  .row-actions { grid-column: 2; margin: 0 0 0 -10px; }
}

/* Units */
.units-panel { display: flex; flex-direction: column; gap: 12px; margin: 0 14px; padding: 12px 0 14px; border-top: 1px solid var(--color-border-subtle); animation: open .25s var(--ease-out-quart); }
.units-head { display: flex; align-items: center; justify-content: space-between; gap: 8px; }
.units-head button { flex-shrink: 0; margin-right: -10px; white-space: nowrap; }
.units { display: grid; grid-template-columns: repeat(auto-fill, minmax(210px, 1fr)); gap: 8px; max-height: 312px; overflow-y: auto; padding: 2px; }
.unit { position: relative; display: flex; align-items: center; gap: 10px; min-height: 44px; padding: 8px 12px; font-size: 13px; line-height: 1.45; cursor: pointer; border: 1px solid var(--color-border); border-radius: var(--radius-md); background: var(--color-surface-elevated); transition: border-color .2s var(--ease-out-quart), background-color .2s var(--ease-out-quart), transform .15s var(--ease-out-quart); }
.unit:hover { border-color: var(--color-border-hover); }
.unit:active { transform: scale(.98); }
.unit.active { border-color: var(--color-brand); background: color-mix(in srgb, var(--color-brand) 7%, var(--color-surface-elevated)); }
.unit input { position: absolute; opacity: 0; pointer-events: none; }
.unit:has(input:focus-visible) { outline: 2px solid var(--color-brand); outline-offset: 2px; }
.unit:has(input:disabled) { cursor: default; opacity: .6; transform: none; }
.unit-order { flex-shrink: 0; display: inline-flex; align-items: center; justify-content: center; width: 22px; height: 22px; font-size: 11px; font-weight: 700; border-radius: var(--radius-full); border: 1.5px solid var(--color-border-hover); color: var(--paper-high); transition: background-color .2s var(--ease-out-quart), border-color .2s var(--ease-out-quart); }
.unit.active .unit-order { background: var(--color-brand); border-color: var(--color-brand); }
.unit-title { flex: 1; min-width: 0; font-weight: 500; overflow-wrap: anywhere; }
.unit.active .unit-title { color: var(--color-brand); }
.unit-count { flex-shrink: 0; font-size: 12px; color: var(--color-text-tertiary); font-variant-numeric: tabular-nums; }
.units-foot { display: flex; align-items: center; justify-content: space-between; gap: 8px; }
.summary { font-size: 13px; font-weight: 600; font-variant-numeric: tabular-nums; }

/* Catalog */
.picker { container-type: inline-size; display: flex; flex-direction: column; gap: 12px; animation: open .25s var(--ease-out-quart); }
.rows + .picker { padding-top: 16px; border-top: 1px solid var(--color-border-subtle); }
.picker-head { display: flex; align-items: center; justify-content: space-between; gap: 8px; }
.picker-title { font-size: 15px; font-weight: 600; overflow-wrap: anywhere; }
.tools { display: grid; gap: 8px; }
.found { display: flex; align-items: center; justify-content: space-between; min-height: 28px; font-size: 12px; color: var(--color-text-tertiary); }
.found .link { margin-right: -6px; }
.search, select { font: inherit; font-size: 14px; min-width: 0; min-height: 40px; box-sizing: border-box; color: var(--color-text-primary); background-color: var(--paper-high); border: 1px solid var(--color-border); border-radius: var(--radius-md); transition: border-color .2s var(--ease-out-quart), box-shadow .2s var(--ease-out-quart); }
.search { padding: 8px 12px 8px 36px; background: var(--paper-high) url("data:image/svg+xml,%3Csvg xmlns='http://www.w3.org/2000/svg' viewBox='0 0 24 24' fill='none' stroke='%23948d80' stroke-width='2' stroke-linecap='round'%3E%3Ccircle cx='11' cy='11' r='6.5'/%3E%3Cpath d='m16 16 4 4'/%3E%3C/svg%3E") 12px center / 16px no-repeat; }
.search::-webkit-search-cancel-button { cursor: pointer; }
select { appearance: none; -webkit-appearance: none; padding: 7px 30px 7px 12px; font-size: 13px; cursor: pointer; background: var(--paper-high) url("data:image/svg+xml,%3Csvg xmlns='http://www.w3.org/2000/svg' viewBox='0 0 24 24' fill='none' stroke='%23948d80' stroke-width='2' stroke-linecap='round' stroke-linejoin='round'%3E%3Cpath d='m7 10 5 5 5-5'/%3E%3C/svg%3E") right 10px center / 14px no-repeat; }
.search:hover, select:hover:not(:disabled) { border-color: var(--color-border-hover); }
.search:focus, select:focus { outline: none; border-color: var(--color-brand); box-shadow: 0 0 0 3px color-mix(in srgb, var(--color-brand) 16%, transparent); }
select.set { color: var(--color-brand); font-weight: 600; border-color: color-mix(in srgb, var(--color-brand) 50%, var(--color-border)); background-color: color-mix(in srgb, var(--color-brand) 7%, var(--paper-high)); }
.filters { display: grid; grid-auto-flow: column; grid-auto-columns: minmax(0, 1fr); gap: 8px; }
@container (min-width: 560px) { .tools { grid-template-columns: minmax(0, 1fr) auto; } .filters { grid-auto-columns: 104px; } }
.choices { display: grid; grid-template-columns: repeat(auto-fill, minmax(210px, 1fr)); gap: 10px; max-height: 372px; overflow-y: auto; padding: 2px; }
.choice { width: 100%; height: 100%; display: flex; align-items: center; gap: 14px; padding: 12px 14px; text-align: left; border-radius: var(--radius-lg); background: var(--paper-high); }
.choice .ip-book-cover { transition: transform .25s var(--ease-out-quart); transform-origin: left center; }
@media (hover: hover) { .choice:hover:not(:disabled) { border-color: var(--color-brand); box-shadow: var(--shadow-hover); } .choice:hover:not(:disabled) .ip-book-cover { transform: perspective(260px) rotateY(-16deg); } }
.choice-name { flex: 1; min-width: 0; font-weight: 600; line-height: 1.5; overflow-wrap: anywhere; }
.choice small { display: block; font-size: 12px; font-weight: 400; }
.choice:disabled { opacity: 1; background: transparent; }
.choice:disabled .ip-book-cover { opacity: .45; }
.choice:disabled .choice-name { color: var(--color-text-tertiary); }

/* Buttons */
button { font: inherit; font-size: 14px; border: 1px solid var(--color-border); border-radius: var(--radius-md); background: var(--color-surface-elevated); color: var(--color-text-primary); cursor: pointer; transition: border-color .2s var(--ease-out-quart), background-color .2s var(--ease-out-quart), color .2s var(--ease-out-quart), transform .15s var(--ease-out-quart), box-shadow .2s var(--ease-out-quart); }
button:hover:not(:disabled) { border-color: var(--color-border-hover); }
button:active:not(:disabled) { transform: scale(.98); }
button:focus-visible { outline: 2px solid var(--color-brand); outline-offset: 2px; }
button:disabled { opacity: .5; cursor: default; }
button.link { padding: 4px 10px; border: none; border-radius: var(--radius-full); background: transparent; font-size: 13px; font-weight: 500; color: var(--color-brand); }
button.link { min-height: 34px; }
button.link.quiet { color: var(--color-text-secondary); }
button.link:hover:not(:disabled) { color: var(--color-brand); background: color-mix(in srgb, var(--color-brand) 8%, transparent); }
button.link.danger:hover:not(:disabled) { color: var(--color-accent-red); background: var(--color-accent-red-bg); }
.done { padding: 6px 18px; font-size: 13px; font-weight: 600; border-radius: var(--radius-full); color: var(--color-brand); border-color: color-mix(in srgb, var(--color-brand) 40%, transparent); }
.done:hover:not(:disabled) { color: var(--paper-high); background: var(--color-brand); border-color: var(--color-brand); }
.add { align-self: stretch; min-height: 42px; padding: 8px 14px; font-size: 13px; font-weight: 600; color: var(--color-brand); border-style: dashed; border-color: color-mix(in srgb, var(--color-brand) 35%, var(--color-border)); border-radius: var(--radius-lg); background: transparent; }
.add:hover:not(:disabled) { border-color: var(--color-brand); background: color-mix(in srgb, var(--color-brand) 5%, transparent); }
@keyframes open { from { opacity: 0; transform: translateY(-4px); } }
@container (max-width: 430px) { .units, .choices { grid-template-columns: minmax(0, 1fr); } }
@media (hover: none), (pointer: coarse) { button.link { min-height: 40px; } }
@media (prefers-reduced-motion: reduce) { .units-panel, .picker { animation: none; } .choice .ip-book-cover { transition: none; } .choice:hover:not(:disabled) .ip-book-cover { transform: none; } }
</style>
