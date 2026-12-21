<template>
  <section>
    <div class="cx-page-head">
      <div>
        <p class="cx-eyebrow">UPLOAD RECORDS</p>
        <h1>上传记录<span v-if="totalAll !== null" class="head-count cx-num" :title="`共 ${totalAll} 条`">{{ totalAll }}</span></h1>
        <p>学生拍照上传的错题。打开一条记录，可以旋转或删除图片、重置状态，或把图片分组建成错题。</p>
      </div>
    </div>

    <div v-if="error" class="cx-alert load-error" role="alert">
      <span>{{ error }}</span>
      <button v-if="page !== null || !studentError" type="button" class="cx-btn retry" :disabled="loading" @click="retry">重试</button>
    </div>

    <div class="cx-card list-card" :class="{ 'is-loading': loading && page }">
      <div class="cx-toolbar uploads-toolbar">
        <div class="cx-chips status-chips" role="group" aria-label="按状态筛选">
          <button
            v-for="s in statusFilters"
            :key="s.value"
            type="button"
            class="cx-chip"
            :aria-pressed="applied.status === s.value"
            @click="setStatus(s.value)"
          >
            <span v-if="s.value" class="chip-dot" :class="`dot-${s.value}`" aria-hidden="true"></span>{{ s.label }}
          </button>
        </div>

        <div class="student-search" @focusout="onSearchBlur">
          <svg class="search-icon" width="15" height="15" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" aria-hidden="true"><circle cx="11" cy="11" r="7"/><path d="m20 20-3.5-3.5"/></svg>
          <input
            ref="searchInput"
            v-model="query"
            class="cx-input student-input"
            type="search"
            role="combobox"
            autocomplete="off"
            placeholder="按学生姓名筛选，或粘贴学生 ID"
            aria-label="按学生筛选"
            aria-autocomplete="list"
            :aria-expanded="suggestOpen"
            aria-controls="upload-student-options"
            :aria-activedescendant="suggestOpen && active >= 0 ? `upload-student-${active}` : undefined"
            @keydown="onSearchKey"
            @focus="suggestOpen = suggestions.length > 0 || searching"
          >
          <div v-if="suggestOpen" id="upload-student-options" class="suggest" role="listbox" aria-label="匹配的学生">
            <p v-if="searching && suggestions.length === 0" class="suggest-note">正在查找…</p>
            <p v-else-if="suggestions.length === 0" class="suggest-note">没有叫“{{ query.trim() }}”的学生</p>
            <button
              v-for="(s, i) in suggestions"
              :id="`upload-student-${i}`"
              :key="s.id"
              type="button"
              role="option"
              class="suggest-row"
              :class="{ 'is-active': i === active }"
              :aria-selected="i === active"
              tabindex="-1"
              @mousedown.prevent
              @mouseenter="active = i"
              @click="pickStudent(s)"
            >
              <span class="cx-avatar" :class="avatarTone(s.id)" aria-hidden="true">{{ s.name.slice(0, 1) }}</span>
              <span class="suggest-copy">
                <strong>{{ s.name }}</strong>
                <small>{{ gradeLabel(s.grade) }}<span class="cx-mono"> · {{ s.id.slice(0, 8) }}</span></small>
              </span>
            </button>
          </div>
        </div>
      </div>

      <div v-if="applied.status || applied.studentId" class="filter-strip">
        <span class="filter-label">筛选</span>
        <button v-if="applied.status" type="button" class="filter-chip" :aria-label="`移除状态条件：${uploadStatusLabel(applied.status)}`" @click="setStatus(0)">
          状态：{{ uploadStatusLabel(applied.status) }}
          <svg width="11" height="11" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2.6" stroke-linecap="round" aria-hidden="true"><path d="M6 6l12 12M18 6 6 18"/></svg>
        </button>
        <button v-if="applied.studentId" type="button" class="filter-chip" :aria-label="`移除学生条件：${studentChipLabel}`" @click="clearStudent">
          学生：{{ studentChipLabel }}
          <svg width="11" height="11" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2.6" stroke-linecap="round" aria-hidden="true"><path d="M6 6l12 12M18 6 6 18"/></svg>
        </button>
        <button v-if="applied.status && applied.studentId" type="button" class="cx-link filter-reset" @click="clearAll">清除全部</button>
      </div>

      <div v-if="loading && !page" class="cx-skeleton" aria-busy="true" aria-label="正在加载"><span v-for="n in 6" :key="n"></span></div>
      <div v-else-if="page && page.items.length === 0" class="cx-state">
        <span class="cx-state-icon" aria-hidden="true"><svg width="22" height="22" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.7" stroke-linecap="round" stroke-linejoin="round"><rect x="3" y="4" width="18" height="16" rx="2.5"/><circle cx="9" cy="10" r="2"/><path d="m21 16-5.5-5.5L6 20"/></svg></span>
        <strong>{{ applied.status || applied.studentId ? '没有符合条件的上传记录' : '还没有上传记录' }}</strong>
        <span v-if="applied.status || applied.studentId">换个状态，或清除学生条件再试试</span>
        <button v-if="applied.status || applied.studentId" type="button" class="cx-btn" @click="clearAll">清除筛选</button>
      </div>
      <div v-else-if="page" class="cx-table-wrap">
        <table class="cx-table uploads-table" :aria-busy="loading">
          <thead>
            <tr>
              <th class="th-student">学生</th>
              <th class="th-status">状态</th>
              <th>内容</th>
              <th class="th-time">上传时间</th>
              <th class="cx-actions"><span class="visually-hidden">操作</span></th>
            </tr>
          </thead>
          <tbody>
            <tr
              v-for="row in page.items"
              :key="row.id"
              class="cx-row-link upload-row"
              :class="{ 'needs-care': row.status === 4 }"
              @click="hasTextSelection() || open(row)"
            >
              <td class="cx-cell-main cell-student">
                <div class="cx-who">
                  <span class="cx-avatar" :class="avatarTone(row.studentId)" aria-hidden="true">{{ (row.studentName || '?').slice(0, 1) }}</span>
                  <span class="cx-who-copy">
                    <strong class="row-name">{{ row.studentName || '未知学生' }}</strong>
                    <small class="cx-mono">{{ row.studentId.slice(0, 8) }}</small>
                  </span>
                  <button
                    v-if="applied.studentId !== row.studentId"
                    type="button"
                    class="only-student"
                    :aria-label="`只看${row.studentName || '这名学生'}的记录`"
                    title="只看这名学生"
                    @click.stop="filterStudent(row)"
                  >
                    <svg width="13" height="13" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true"><path d="M4 5h16l-6 7.5V19l-4 1.5v-8z"/></svg>
                  </button>
                </div>
              </td>
              <td class="cell-status"><span class="cx-status" :class="uploadStatusTone(row.status)">{{ uploadStatusLabel(row.status) }}</span></td>
              <td class="cell-content">
                <span class="image-count cx-num">
                  <svg width="14" height="14" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.8" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true"><rect x="3" y="4" width="18" height="16" rx="2.5"/><circle cx="9" cy="10" r="2"/><path d="m21 16-5.5-5.5L6 20"/></svg>{{ row.imageCount }} 张
                </span>
                <span v-if="row.returnReason" class="row-note return-reason" :title="row.returnReason">退回：{{ row.returnReason }}</span>
                <span v-else-if="row.comments" class="row-note" :title="row.comments">{{ row.comments }}</span>
              </td>
              <td class="cell-time cx-num" :title="formatDateTime(row.createdAt)">{{ shortDateTime(row.createdAt) }}</td>
              <td class="cx-actions">
                <button type="button" class="open-btn" :aria-label="`打开${row.studentName || ''}的上传记录`" @click.stop="open(row)">
                  <span class="open-label">打开</span>
                  <svg width="14" height="14" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2.2" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true"><path d="m9 6 6 6-6 6"/></svg>
                </button>
              </td>
            </tr>
          </tbody>
        </table>
      </div>
      <ConsolePager
        v-if="page"
        :page="page.page"
        :page-size="PAGE_SIZE"
        :shown="page.items.length"
        :total="page.total"
        unit="条"
        :disabled="loading"
        @go="load"
      />
    </div>

    <UploadDetailDialog :api="api" :record="opened" @close="opened = null" @changed="onChanged" />
    <ConsoleToast v-model="notice" />
  </section>
</template>

<script setup lang="ts">
import { computed, onBeforeUnmount, onMounted, reactive, ref, watch } from 'vue'
import { consoleErrorMessage, type ConsoleApi } from '@shared/utils/consoleApi'
import { avatarTone, hasTextSelection } from '@shared/composables/useConsoleCopy'
import ConsolePager from '@shared/components/console/ConsolePager.vue'
import ConsoleToast from '@shared/components/console/ConsoleToast.vue'
import UploadDetailDialog from './UploadDetailDialog.vue'
import { optionLabel, type ConsoleOption, type ConsoleStudentPage, type ConsoleStudentRow } from './students'
import {
  STUDENT_ID, UPLOAD_STATUSES, formatDateTime, shortDateTime, uploadStatusLabel, uploadStatusTone,
  type ConsoleUploadPage, type ConsoleUploadRow,
} from './uploads'

const props = defineProps<{ api: ConsoleApi }>()

const PAGE_SIZE = 20
const SEARCH_DELAY = 250
const page = ref<ConsoleUploadPage | null>(null)
// The count beside the title is every record, so it comes from an unfiltered load.
const totalAll = ref<number | null>(null)
const loading = ref(false)
const error = ref('')
// An invalid pasted id is the administrator's to fix; retrying would not help.
const studentError = ref(false)
const notice = ref('')
const applied = reactive({ status: 0, studentId: '', studentName: '' })
const opened = ref<ConsoleUploadRow | null>(null)
let sequence = 0

const statusFilters = [{ value: 0, label: '全部' }, ...UPLOAD_STATUSES]

async function load(target = 1) {
  const current = ++sequence
  loading.value = true
  const query = new URLSearchParams({ page: String(target), pageSize: String(PAGE_SIZE) })
  if (applied.status) query.set('status', String(applied.status))
  if (applied.studentId) query.set('studentId', applied.studentId)
  try {
    const result = await props.api.get<ConsoleUploadPage>(`/api/console/uploads?${query}`)
    if (current !== sequence) return
    if (result.items.length === 0 && result.total > 0 && target > 1) {
      void load(Math.min(target - 1, Math.ceil(result.total / PAGE_SIZE)))
      return
    }
    page.value = result
    if (!applied.status && !applied.studentId) totalAll.value = result.total
    error.value = ''
    studentError.value = false
    // A pasted id has no name until its records come back.
    if (applied.studentId && !applied.studentName) applied.studentName = result.items.find(r => r.studentName)?.studentName ?? ''
  } catch (e) {
    if (current === sequence) error.value = consoleErrorMessage(e)
  } finally {
    if (current === sequence) loading.value = false
  }
}

function retry() {
  void load(page.value?.page ?? 1)
}

function open(row: ConsoleUploadRow) {
  opened.value = row
}

function setStatus(value: number) {
  if (applied.status === value) return
  applied.status = value
  void load(1)
}

// ---------- Student filter ----------

const searchInput = ref<HTMLInputElement | null>(null)
const query = ref('')
const suggestions = ref<ConsoleStudentRow[]>([])
const suggestOpen = ref(false)
const searching = ref(false)
const active = ref(-1)
const grades = ref<ConsoleOption[]>([])
let searchTimer: ReturnType<typeof setTimeout> | undefined
let searchSequence = 0

const studentChipLabel = computed(() => applied.studentName || `${applied.studentId.slice(0, 8)}…`)
const gradeLabel = (grade: number) => (grades.value.length ? optionLabel(grades.value, grade) : '')

watch(query, (value) => {
  clearTimeout(searchTimer)
  const text = value.trim()
  active.value = -1
  if (!text || STUDENT_ID.test(text)) {
    searchSequence++
    suggestions.value = []
    searching.value = false
    suggestOpen.value = false
    return
  }
  searching.value = true
  suggestOpen.value = true
  searchTimer = setTimeout(() => { void findStudents(text) }, SEARCH_DELAY)
})

async function findStudents(name: string) {
  const current = ++searchSequence
  if (!grades.value.length) {
    props.api.get<{ grades: ConsoleOption[] }>('/api/console/students/options')
      .then(o => { grades.value = o.grades })
      .catch(() => { /* grade labels are optional here */ })
  }
  try {
    const params = new URLSearchParams({ name, page: '1', pageSize: '8' })
    const result = await props.api.get<ConsoleStudentPage>(`/api/console/students?${params}`)
    if (current !== searchSequence) return
    suggestions.value = result.items
    active.value = result.items.length ? 0 : -1
  } catch (e) {
    if (current !== searchSequence) return
    suggestions.value = []
    suggestOpen.value = false
    error.value = `没有查到学生：${consoleErrorMessage(e)}`
  } finally {
    if (current === searchSequence) searching.value = false
  }
}

function applyStudent(id: string, name: string) {
  applied.studentId = id
  applied.studentName = name
  query.value = ''
  suggestOpen.value = false
  void load(1)
}

function pickStudent(student: ConsoleStudentRow) {
  applyStudent(student.id, student.name)
}

function filterStudent(row: ConsoleUploadRow) {
  applyStudent(row.studentId, row.studentName ?? '')
}

function onSearchKey(event: KeyboardEvent) {
  const text = query.value.trim()
  if (event.key === 'ArrowDown' || event.key === 'ArrowUp') {
    if (!suggestions.value.length) return
    event.preventDefault()
    suggestOpen.value = true
    const step = event.key === 'ArrowDown' ? 1 : -1
    active.value = (active.value + step + suggestions.value.length) % suggestions.value.length
  } else if (event.key === 'Enter') {
    event.preventDefault()
    if (STUDENT_ID.test(text)) {
      applyStudent(text.toLowerCase(), '')
    } else if (suggestOpen.value && suggestions.value[active.value]) {
      pickStudent(suggestions.value[active.value])
    } else if (/^[0-9a-f-]{8,}$/i.test(text) && text.includes('-')) {
      studentError.value = true
      error.value = '学生 ID 不完整，请从“学生”页复制完整的 ID'
    }
  } else if (event.key === 'Escape') {
    if (suggestOpen.value) {
      event.preventDefault()
      suggestOpen.value = false
    } else if (query.value) {
      event.preventDefault()
      query.value = ''
    }
  }
}

function onSearchBlur(event: FocusEvent) {
  const next = event.relatedTarget as Node | null
  if (!next || !(event.currentTarget as HTMLElement).contains(next)) suggestOpen.value = false
}

function clearStudent() {
  applied.studentId = ''
  applied.studentName = ''
  if (error.value && studentError.value) error.value = ''
  void load(1)
  searchInput.value?.focus()
}

function clearAll() {
  applied.status = 0
  applied.studentId = ''
  applied.studentName = ''
  query.value = ''
  void load(1)
}

function onChanged(message: string, closed: boolean) {
  // While the record stays open it reports the change itself.
  if (closed) {
    notice.value = message
    opened.value = null
    // The record was deleted; a filtered reload would not refresh the title count.
    if (totalAll.value !== null && (applied.status || applied.studentId)) totalAll.value = Math.max(0, totalAll.value - 1)
  }
  void load(page.value?.page ?? 1)
}

onMounted(() => { void load(1) })
onBeforeUnmount(() => clearTimeout(searchTimer))
</script>

<style scoped>
.head-count {
  display: inline-grid;
  place-items: center;
  min-width: 30px;
  height: 24px;
  margin-left: 10px;
  padding: 0 9px;
  border-radius: var(--radius-full);
  background: color-mix(in srgb, var(--ink) 7%, transparent);
  color: var(--color-text-secondary);
  font-family: inherit;
  font-size: 13px;
  font-weight: 600;
  letter-spacing: 0;
  vertical-align: 4px;
}

.load-error {
  display: flex;
  align-items: center;
  justify-content: space-between;
  gap: 12px;
}

.retry {
  height: 30px;
  flex: none;
}

/* ---------- Card and loading bar ---------- */

.list-card {
  position: relative;
}

.list-card::before {
  content: "";
  position: absolute;
  top: 0;
  left: 0;
  z-index: 2;
  width: 40%;
  height: 2px;
  background: var(--color-brand);
  opacity: 0;
  transform: translateX(-100%);
  pointer-events: none;
}

.list-card.is-loading::before {
  opacity: 1;
  animation: uploads-progress 1s var(--ease-in-out-quart, ease-in-out) infinite;
}

@keyframes uploads-progress {
  to { transform: translateX(250%); }
}

/* ---------- Toolbar ---------- */

.uploads-toolbar {
  justify-content: space-between;
}

.status-chips .cx-chip {
  display: inline-flex;
  align-items: center;
  gap: 6px;
}

.chip-dot {
  width: 6px;
  height: 6px;
  border-radius: 50%;
  background: var(--color-text-muted);
}

.dot-1 { background: var(--color-accent-orange); }
.dot-2,
.dot-3 { background: var(--color-accent-blue); }
.dot-4 { background: var(--color-accent-red); }

.cx-chip[aria-pressed='true'] .chip-dot {
  box-shadow: 0 0 0 1.5px color-mix(in srgb, var(--paper-high) 70%, transparent);
}

.student-search {
  position: relative;
  flex: 0 1 300px;
  min-width: 220px;
}

.search-icon {
  position: absolute;
  top: 50%;
  left: 11px;
  color: var(--color-text-muted);
  transform: translateY(-50%);
  pointer-events: none;
}

.student-input {
  width: 100%;
  padding-left: 33px;
}

.suggest {
  position: absolute;
  top: calc(100% + 6px);
  right: 0;
  left: 0;
  z-index: 20;
  max-height: 320px;
  padding: 5px;
  border: 1px solid var(--color-border);
  border-radius: 12px;
  background: var(--color-surface-elevated);
  box-shadow: var(--shadow-elevated);
  overflow-y: auto;
}

.suggest-note {
  margin: 0;
  padding: 10px 10px;
  color: var(--color-text-muted);
  font-size: 12.5px;
}

.suggest-row {
  display: flex;
  align-items: center;
  gap: 10px;
  width: 100%;
  padding: 6px 8px;
  border: 0;
  border-radius: 8px;
  background: transparent;
  color: var(--color-text-primary);
  font: inherit;
  text-align: left;
  cursor: pointer;
}

.suggest-row.is-active {
  background: color-mix(in srgb, var(--color-brand) 9%, transparent);
}

.suggest-row .cx-avatar {
  width: 28px;
  height: 28px;
  font-size: 12px;
}

.suggest-copy {
  display: flex;
  flex-direction: column;
  min-width: 0;
  line-height: 1.35;
}

.suggest-copy strong {
  font-size: 13.5px;
  font-weight: 600;
}

.suggest-copy small {
  color: var(--color-text-muted);
  font-size: 11.5px;
}

/* ---------- Applied filters ---------- */

.filter-strip {
  display: flex;
  flex-wrap: wrap;
  align-items: center;
  gap: 8px;
  padding: 0 16px 12px;
  border-bottom: 1px solid var(--color-border-subtle);
  animation: strip-in 0.2s ease;
}

@keyframes strip-in {
  from { opacity: 0; transform: translateY(-3px); }
}

.filter-label {
  color: var(--color-text-muted);
  font-size: 12px;
}

.filter-chip {
  display: inline-flex;
  align-items: center;
  gap: 6px;
  height: 26px;
  padding: 0 8px 0 10px;
  border: 1px solid color-mix(in srgb, var(--color-brand) 30%, transparent);
  border-radius: var(--radius-full);
  background: color-mix(in srgb, var(--color-brand) 7%, var(--paper-high));
  color: var(--color-brand);
  font: inherit;
  font-size: 12.5px;
  cursor: pointer;
  transition: background 0.15s ease;
}

.filter-chip svg {
  opacity: 0.7;
}

.filter-chip:hover {
  background: color-mix(in srgb, var(--color-brand) 13%, var(--paper-high));
}

.filter-chip:focus-visible {
  outline: 2px solid var(--color-brand);
  outline-offset: 2px;
}

.filter-reset {
  height: 26px;
  font-size: 12.5px;
}

/* ---------- Table ---------- */

.uploads-table {
  table-layout: fixed;
}

.th-student { width: 25%; }
.th-status { width: 104px; }
.th-time { width: 128px; }

.uploads-table th.cx-actions {
  width: 76px;
}

.visually-hidden {
  position: absolute;
  width: 1px;
  height: 1px;
  overflow: hidden;
  clip-path: inset(50%);
  white-space: nowrap;
}

.upload-row {
  position: relative;
}

.upload-row.needs-care td:first-child {
  box-shadow: inset 3px 0 0 var(--color-accent-red);
}

.cell-student .cx-who {
  min-width: 0;
}

.cell-student .cx-who-copy {
  min-width: 0;
}

.row-name {
  display: block;
  overflow: hidden;
  text-overflow: ellipsis;
  white-space: nowrap;
}

.only-student {
  width: 26px;
  height: 26px;
  flex: none;
  display: grid;
  place-items: center;
  margin-left: 2px;
  padding: 0;
  border: 1px solid transparent;
  border-radius: 7px;
  background: transparent;
  color: var(--color-text-muted);
  cursor: pointer;
  opacity: 0;
  transition: opacity 0.15s ease, background 0.15s ease, color 0.15s ease;
}

.upload-row:hover .only-student,
.only-student:focus-visible {
  opacity: 1;
}

.only-student:hover {
  border-color: var(--color-border);
  background: var(--paper-high);
  color: var(--color-brand);
}

.only-student:focus-visible {
  outline: 2px solid var(--color-brand);
  outline-offset: 1px;
}

.cell-status {
  white-space: nowrap;
}

.cell-content {
  overflow: hidden;
  white-space: nowrap;
}

.image-count {
  display: inline-flex;
  flex: none;
  align-items: center;
  gap: 6px;
  margin-right: 12px;
  color: var(--color-text-secondary);
  white-space: nowrap;
  vertical-align: middle;
}

.image-count svg {
  color: var(--color-text-muted);
}

.row-note {
  display: inline-block;
  max-width: calc(100% - 70px);
  overflow: hidden;
  color: var(--color-text-secondary);
  text-overflow: ellipsis;
  white-space: nowrap;
  vertical-align: middle;
}

.return-reason {
  color: var(--color-accent-orange);
}

.cell-time {
  color: var(--color-text-tertiary);
  white-space: nowrap;
}

.open-btn {
  display: inline-flex;
  align-items: center;
  gap: 2px;
  height: 30px;
  padding: 0 6px 0 10px;
  border: 1px solid transparent;
  border-radius: var(--radius-sm);
  background: transparent;
  color: var(--color-brand);
  font: inherit;
  font-size: 13px;
  font-weight: 600;
  cursor: pointer;
  transition: background 0.15s ease, border-color 0.15s ease;
}

.upload-row:hover .open-btn {
  border-color: var(--color-border);
  background: var(--paper-high);
}

.open-btn svg {
  transition: transform 0.15s ease;
}

.upload-row:hover .open-btn svg {
  transform: translateX(2px);
}

.open-btn:focus-visible {
  outline: 2px solid var(--color-brand);
  outline-offset: 1px;
}

/* ---------- Narrow screens ---------- */

@media (max-width: 1100px) {
  .th-student { width: 27%; }
  .th-time { width: 112px; }
  .open-label { display: none; }
  .uploads-table th.cx-actions { width: 48px; }
  .open-btn { padding: 0 7px; }
}

@media (hover: none) {
  .only-student {
    opacity: 1;
  }
}

/* Phones: one compact card per record. */
@media (max-width: 640px) {
  .uploads-toolbar {
    flex-direction: column;
    flex-wrap: nowrap;
    align-items: stretch;
  }

  .status-chips {
    flex-wrap: nowrap;
    margin: 0 -14px;
    padding: 0 14px 2px;
    overflow-x: auto;
    scrollbar-width: none;
  }

  .status-chips .cx-chip {
    flex: none;
  }

  .student-search {
    flex: 1 1 auto;
    min-width: 0;
  }

  .uploads-table,
  .uploads-table tbody {
    display: block;
  }

  .uploads-table thead {
    display: none;
  }

  .uploads-table tr.upload-row {
    display: grid;
    grid-template-columns: minmax(0, 1fr) auto;
    grid-template-areas:
      "who status"
      "content time";
    align-items: center;
    gap: 4px 10px;
    padding: 12px 14px;
    border-bottom: 1px solid var(--color-border-subtle);
  }

  .uploads-table tr.upload-row td {
    display: block;
    padding: 0;
    border: 0;
    text-align: left;
  }

  .uploads-table tr.upload-row td.cell-student { grid-area: who; margin: 0; }
  .uploads-table tr.upload-row td.cell-status { grid-area: status; }

  .uploads-table tr.upload-row td.cell-content {
    grid-area: content;
    padding-left: 46px;
    font-size: 12.5px;
  }

  .uploads-table tr.upload-row td.cell-time {
    grid-area: time;
    font-size: 12px;
    text-align: right;
  }

  .uploads-table tr.upload-row td.cx-actions {
    display: none;
  }

  .row-note {
    max-width: calc(100% - 56px);
  }

  .image-count {
    margin-right: 10px;
  }

  .upload-row.needs-care td:first-child {
    box-shadow: none;
  }

  .upload-row.needs-care {
    box-shadow: inset 3px 0 0 var(--color-accent-red);
  }
}

@media (prefers-reduced-motion: reduce) {
  .list-card.is-loading::before {
    animation: none;
    width: 100%;
    transform: none;
    opacity: 0.5;
  }

  .filter-strip {
    animation: none;
  }
}
</style>
