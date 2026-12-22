<template>
  <section class="mistakes">
    <div class="cx-page-head">
      <div>
        <p class="cx-eyebrow">MISTAKES</p>
        <h1>错题管理<span v-if="totalAll !== null" class="head-count cx-num" :title="`共 ${totalAll} 道`">{{ totalAll }}</span></h1>
        <p>对照照片核对每道错题，修正标错的学科、年级或学生。数据由错题服务保存。</p>
      </div>
    </div>

    <div v-if="error" class="cx-alert load-error" role="alert">
      <span>{{ error }}</span>
      <button type="button" class="cx-link" :disabled="loading" @click="load(page?.page ?? 1)">重试</button>
    </div>

    <div class="cx-card list-card" :class="{ 'is-loading': loading && page }">
      <div class="filters" role="search" aria-label="筛选错题">
        <div class="filter-row">
          <div class="status-seg" role="group" aria-label="审核状态">
            <button v-for="s in STATUS_FILTERS" :key="s.value" type="button" :aria-pressed="applied.reviewStatus === s.value" @click="setFilter('reviewStatus', s.value)">{{ s.label }}</button>
          </div>
          <select class="cx-select grade-filter" :class="{ 'is-set': applied.grade }" :value="applied.grade" aria-label="年级" @change="setFilter('grade', Number(($event.target as HTMLSelectElement).value))">
            <option :value="0">全部年级</option>
            <optgroup v-for="group in GRADE_STAGES" :key="group.stage" :label="group.stage">
              <option v-for="g in group.grades" :key="g.value" :value="g.value">{{ g.label }}</option>
            </optgroup>
          </select>
          <StudentPicker
            ref="studentPicker"
            class="student-filter"
            :model-value="applied.student"
            :api="api"
            label="按学生筛选"
            placeholder="按学生筛选"
            hotkey="/"
            @update:model-value="setStudent"
          />
        </div>
        <div class="filter-row">
          <div v-scroll-fade class="subject-chips" role="group" aria-label="学科">
            <button type="button" class="cx-chip" :aria-pressed="applied.subject === 0" @click="setFilter('subject', 0)">全部学科</button>
            <button v-for="s in SUBJECTS" :key="s.value" type="button" class="cx-chip" :aria-pressed="applied.subject === s.value" @click="setFilter('subject', s.value)">{{ s.label }}</button>
          </div>
          <span v-if="filtered" class="matches" aria-live="polite">
            <template v-if="page && !loading">找到 <b class="cx-num">{{ page.total }}</b> 道</template>
            <button type="button" class="cx-link" @click="clearFilters">清除筛选</button>
          </span>
        </div>
      </div>

      <div v-if="loading && !page" class="placeholder" aria-busy="true" aria-label="正在加载"><span v-for="n in 6" :key="n"><i></i><i></i><i></i></span></div>
      <div v-else-if="page && page.items.length === 0" class="cx-state">
        <span class="cx-state-icon" aria-hidden="true"><svg width="22" height="22" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.7" stroke-linecap="round" stroke-linejoin="round"><path d="M5 4h11l3 3v13H5z"/><path d="M9 12h6M9 16h4"/></svg></span>
        <strong>{{ filtered ? '没有符合条件的错题' : '还没有错题' }}</strong>
        <span>{{ filtered ? '放宽一个条件再试试' : '学生上传的错题识别后会出现在这里' }}</span>
        <button v-if="filtered" type="button" class="cx-btn" @click="clearFilters">清除筛选</button>
      </div>
      <div v-else-if="page" class="cx-table-wrap">
        <table class="cx-table mistakes-table" :aria-busy="loading">
          <thead>
            <tr><th>错题</th><th>学生</th><th>状态</th><th class="th-time">创建时间</th></tr>
          </thead>
          <tbody>
            <tr v-for="row in page.items" :key="row.id" class="cx-row-link" :class="{ 'is-last-opened': row.id === lastOpened }" @click="hasTextSelection() || open(row)">
              <td class="cx-cell-main">
                <div class="item">
                  <button type="button" class="thumb" :aria-label="`核对${studentLabel(row)}的${subjectLabel(row.subject)}错题`" @click.stop="open(row)">
                    <img v-image-state v-if="row.images.length" :src="imageUrl(row.images[0])" alt="" loading="lazy">
                    <span v-else class="thumb-none" aria-hidden="true">无图片</span>
                    <span v-if="row.images.length > 1" class="thumb-count cx-num" :title="`${row.images.length} 张照片`">{{ row.images.length }} 张</span>
                  </button>
                  <div class="item-copy">
                    <p class="item-meta"><span class="ip-subject" :data-subject="subjectKey(row.subject)">{{ subjectLabel(row.subject) }}</span>{{ gradeLabel(row.grade) }}<span class="meta-time cx-num">{{ formatTime(row.createdAt).slice(5) }}</span></p>
                    <p class="item-cause" :class="{ 'is-none': !row.rootCause }">{{ row.rootCause || '还没有错因' }}</p>
                  </div>
                </div>
              </td>
              <td class="cell-student">
                <div class="cx-who">
                  <span class="cx-avatar" :class="avatarTone(row.studentId)" aria-hidden="true">{{ studentLabel(row).slice(0, 1) }}</span>
                  <span class="cx-who-copy">
                    <strong>{{ studentLabel(row) }}</strong>
                    <small class="cx-mono">{{ row.studentId.slice(0, 8) }}</small>
                  </span>
                  <button v-if="applied.student?.id !== row.studentId" type="button" class="cx-icon-btn only-student" :aria-label="`只看${studentLabel(row)}的错题`" title="只看这名学生" @click.stop="setStudent({ id: row.studentId, name: studentLabel(row), grade: 0 })">
                    <svg width="14" height="14" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true"><path d="M4 5h16l-6 7.5V19l-4 1.5v-8z"/></svg>
                  </button>
                </div>
              </td>
              <td class="cell-status"><span class="cx-status" :class="statusTone(row.reviewStatus)">{{ statusLabel(row.reviewStatus) }}</span></td>
              <td class="cell-time">
                <span class="created cx-num"><span>{{ formatTime(row.createdAt) }}</span><small v-if="row.createdAt">{{ relativeDay(Date.parse(row.createdAt) / 1000) }}</small></span>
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
        unit="道"
        :disabled="loading"
        @go="turnPage"
      />
    </div>

    <MistakeDialog
      :api="api"
      :mistake="opened"
      :position="position"
      :total="page?.total ?? 0"
      :loading="loading"
      :step-error="stepError"
      :saved-note="savedNote"
      @close="opened = null"
      @step="step"
      @saved="onSaved"
    />
    <ConsoleToast v-model="notice" />
  </section>
</template>

<script setup lang="ts">
import { computed, onBeforeUnmount, onMounted, reactive, ref } from 'vue'
import ConsolePager from '@shared/components/console/ConsolePager.vue'
import ConsoleToast from '@shared/components/console/ConsoleToast.vue'
import { avatarTone, hasTextSelection } from '@shared/composables/useConsoleCopy'
import { consoleErrorMessage, type ConsoleApi } from '@shared/utils/consoleApi'
import { relativeDay } from '@shared/utils/consoleLists'
import { vImageState } from '@shared/utils/imageState'
import { vScrollFade } from '@shared/utils/scrollFade'
import MistakeDialog from './MistakeDialog.vue'
import StudentPicker from './StudentPicker.vue'
import { REVIEW_STATUSES, SUBJECTS, formatTime, imageUrl } from './options'
import {
  GRADE_STAGES, draftChanges, gradeLabel, statusLabel, statusTone, studentLabel, subjectKey, subjectLabel,
  type MistakePage, type MistakeRow, type StudentOption,
} from './mistakes'

const props = defineProps<{ api: ConsoleApi }>()

const PAGE_SIZE = 20
const STATUS_FILTERS = [{ value: 0, label: '全部' }, ...REVIEW_STATUSES]
const page = ref<MistakePage | null>(null)
// The count beside the title is every item, so it comes from an unfiltered load.
const totalAll = ref<number | null>(null)
const loading = ref(false)
const error = ref('')
const notice = ref('')
const applied = reactive({ student: null as StudentOption | null, subject: 0, grade: 0, reviewStatus: 0 })
const opened = ref<MistakeRow | null>(null)
const lastOpened = ref('')
const savedNote = ref('')
// Why the open dialog could not go on; the list's own alert stays behind it.
const stepError = ref('')
const studentPicker = ref<InstanceType<typeof StudentPicker> | null>(null)
let sequence = 0

const filtered = computed(() => Boolean(applied.student || applied.subject || applied.grade || applied.reviewStatus))
const pageCount = computed(() => Math.max(1, Math.ceil((page.value?.total ?? 0) / PAGE_SIZE)))
const indexOf = (id: string) => page.value?.items.findIndex(row => row.id === id) ?? -1
const position = computed(() => (opened.value && page.value ? (page.value.page - 1) * PAGE_SIZE + Math.max(0, indexOf(opened.value.id)) + 1 : 0))

/** Loads one page of the filtered list; false when it failed or a newer load replaced it. */
async function load(target = 1): Promise<boolean> {
  const current = ++sequence
  loading.value = true
  const query = new URLSearchParams({ page: String(target), pageSize: String(PAGE_SIZE) })
  if (applied.student) query.set('studentId', applied.student.id)
  for (const key of ['subject', 'grade', 'reviewStatus'] as const) if (applied[key]) query.set(key, String(applied[key]))
  try {
    const result = await props.api.get<MistakePage>(`/api/console/mistakes?${query}`)
    if (current !== sequence) return false
    // A save that moved the last row of the last page out of the filter leaves an empty page.
    if (result.items.length === 0 && result.total > 0 && target > 1) {
      return await load(Math.min(target - 1, Math.ceil(result.total / PAGE_SIZE)))
    }
    page.value = result
    if (!filtered.value) totalAll.value = result.total
    error.value = ''
    return true
  } catch (e) {
    if (current === sequence) error.value = consoleErrorMessage(e)
    return false
  } finally {
    if (current === sequence) loading.value = false
  }
}

async function turnPage(target: number) {
  if (await load(target)) window.scrollTo({ top: 0 })
}

function setFilter(key: 'subject' | 'grade' | 'reviewStatus', value: number) {
  if (applied[key] === value) return
  applied[key] = value
  void load(1)
}

function setStudent(student: StudentOption | null) {
  applied.student = student
  void load(1)
}

function clearFilters() {
  Object.assign(applied, { student: null, subject: 0, grade: 0, reviewStatus: 0 })
  void load(1)
}

function open(row: MistakeRow) {
  savedNote.value = ''
  stepError.value = ''
  show(row)
}

function show(row: MistakeRow) {
  opened.value = row
  lastOpened.value = row.id
}

/** Goes to the item before or after the open one, turning the list's page when it runs out. */
async function step(delta: 1 | -1) {
  if (!opened.value || !page.value || loading.value) return
  savedNote.value = ''
  stepError.value = ''
  const target = indexOf(opened.value.id) + delta
  if (page.value.items[target]) {
    show(page.value.items[target])
    return
  }
  const nextPage = page.value.page + delta
  if (nextPage < 1 || nextPage > pageCount.value) return
  const from = opened.value.id
  const loaded = await load(nextPage)
  if (opened.value?.id !== from) return
  if (loaded) {
    const row = page.value.items[delta === 1 ? 0 : page.value.items.length - 1]
    if (row) show(row)
  } else {
    stepError.value = error.value
  }
}

async function onSaved(updated: MistakeRow, next: boolean) {
  const before = opened.value
  if (!before || !page.value) return
  const index = indexOf(before.id)
  const at = page.value.page
  const summary = draftChanges(before, {
    subject: updated.subject,
    grade: updated.grade,
    student: { id: updated.studentId, name: studentLabel(updated), grade: 0 },
  }).map(c => `${c.field}改为${c.to}`).join('，') || '没有变化'
  // The saved row shows at once, even if the reload below fails.
  if (index >= 0) page.value.items[index] = updated
  if (!next) {
    opened.value = null
    notice.value = `已保存：${summary}`
    await load(at)
    return
  }
  opened.value = updated
  stepError.value = ''
  // Closing the dialog, or opening another item, while the list loads ends the trip to the next one.
  const leftDialog = () => {
    if (opened.value?.id === updated.id) return false
    notice.value = `已保存：${summary}`
    return true
  }
  await load(at)
  if (leftDialog()) return
  // The item may no longer match the filters; then the one after it has moved into its place.
  const kept = indexOf(updated.id)
  let row = page.value.page === at ? page.value.items[kept >= 0 ? kept + 1 : index] : undefined
  if (!row && page.value.page === at && at < pageCount.value) {
    if (await load(at + 1)) row = page.value.items[0]
    if (leftDialog()) return
  }
  if (row) {
    show(row)
    savedNote.value = `上一道已保存：${summary}`
  } else if (error.value) {
    stepError.value = `已保存：${summary}。没能打开下一道：${error.value}`
  } else {
    opened.value = null
    notice.value = `已保存：${summary}。后面没有错题了`
  }
}

/** "/" jumps to the student search, unless the reader is typing or the dialog is open. */
function onKeydown(event: KeyboardEvent) {
  if (event.key !== '/' || event.ctrlKey || event.metaKey || event.altKey || opened.value) return
  if ((event.target as HTMLElement | null)?.closest('input, textarea, select, [contenteditable="true"]')) return
  event.preventDefault()
  studentPicker.value?.focus()
}

onMounted(() => {
  window.addEventListener('keydown', onKeydown)
  void load(1)
})
onBeforeUnmount(() => {
  sequence++
  window.removeEventListener('keydown', onKeydown)
})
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
  background: color-mix(in srgb, var(--color-brand) 10%, var(--paper-high));
  color: var(--color-brand);
  font-family: var(--font-sans);
  font-size: 13px;
  font-weight: 600;
  letter-spacing: 0;
  vertical-align: 4px;
}

.load-error {
  align-items: center;
}

.load-error > span {
  flex: 1;
}

.load-error .cx-link {
  height: 26px;
  margin: -4px -6px -4px 0;
  color: inherit;
  font-weight: 600;
}

/* ---------- List card ---------- */

/* The student matches float over the list, so the card must not clip them. */
.list-card {
  position: relative;
  overflow: visible;
}

.list-card::before {
  content: "";
  position: absolute;
  top: 0;
  right: var(--radius-lg);
  left: var(--radius-lg);
  z-index: 2;
  height: 2px;
  background: linear-gradient(90deg, transparent, var(--color-brand), transparent) 0 0 / 40% 100% no-repeat;
  opacity: 0;
  pointer-events: none;
}

.list-card.is-loading::before {
  opacity: 1;
  animation: mistakes-progress 1s var(--ease-in-out-quart) infinite;
}

@keyframes mistakes-progress {
  from { background-position: -70% 0; }
  to { background-position: 170% 0; }
}

/* ---------- Filters: every choice applies at once ---------- */

.filters {
  display: grid;
  gap: 10px;
  padding: 12px 14px;
  border-bottom: 1px solid var(--color-border-subtle);
  border-radius: calc(var(--radius-lg) - 1px) calc(var(--radius-lg) - 1px) 0 0;
  background: color-mix(in srgb, var(--paper) 45%, var(--paper-high));
}

.filter-row {
  display: flex;
  align-items: center;
  gap: 8px;
  min-width: 0;
}

.status-seg {
  display: flex;
  gap: 2px;
  height: 36px;
  margin-right: auto;
  padding: 3px;
  border-radius: 10px;
  background: color-mix(in srgb, var(--ink) 6%, transparent);
}

.status-seg button {
  padding: 0 14px;
  border: 0;
  border-radius: var(--radius-sm);
  background: transparent;
  color: var(--color-text-secondary);
  font: inherit;
  font-size: 13px;
  white-space: nowrap;
  cursor: pointer;
  transition: background 0.2s var(--ease-out-quart), color 0.2s var(--ease-out-quart);
}

.status-seg button:hover {
  color: var(--color-text-primary);
}

.status-seg button[aria-pressed='true'] {
  background: var(--paper-high);
  box-shadow: var(--shadow-rest);
  color: var(--color-text-primary);
  font-weight: 600;
}

.status-seg button:focus-visible {
  outline: 2px solid var(--color-brand);
  outline-offset: 1px;
}

.grade-filter.is-set {
  border-color: color-mix(in srgb, var(--color-brand) 45%, transparent);
  background-color: color-mix(in srgb, var(--color-brand) 7%, var(--paper-high));
}

.student-filter {
  width: 248px;
}

.subject-chips {
  display: flex;
  flex: 0 1 auto;
  gap: 6px;
  min-width: 0;
  /* Room for the focus ring inside the scrolling row. */
  margin: -3px;
  padding: 3px;
  overflow-x: auto;
  scrollbar-width: none;
}

.subject-chips::-webkit-scrollbar {
  display: none;
}

.subject-chips .cx-chip {
  height: 28px;
  flex: none;
}

.subject-chips .cx-chip:focus-visible {
  outline: 2px solid var(--color-brand);
  outline-offset: 1px;
}

.matches {
  display: inline-flex;
  align-items: center;
  gap: 4px;
  flex: none;
  height: 28px;
  margin-left: auto;
  color: var(--color-text-tertiary);
  font-size: 12.5px;
  white-space: nowrap;
}

.matches b {
  color: var(--color-text-primary);
  font-weight: 600;
}

.matches .cx-link {
  margin-right: -6px;
  font-size: 12.5px;
}

/* ---------- Rows ---------- */

.mistakes-table td {
  padding-top: 10px;
  padding-bottom: 10px;
}

.mistakes-table tr:last-child td:first-child {
  border-bottom-left-radius: var(--radius-lg);
}

.mistakes-table .cx-cell-main {
  width: 100%;
}

.is-last-opened {
  box-shadow: inset 2px 0 0 color-mix(in srgb, var(--color-brand) 55%, transparent);
}

.item {
  display: flex;
  align-items: center;
  gap: 16px;
  min-width: 0;
}

.thumb {
  position: relative;
  width: 104px;
  height: 70px;
  flex: none;
  display: block;
  padding: 0;
  overflow: hidden;
  border: 1px solid var(--color-border);
  border-radius: 10px;
  background: var(--color-surface-subtle);
  cursor: pointer;
  transition: border-color 0.2s var(--ease-out-quart), box-shadow 0.2s var(--ease-out-quart);
}

.thumb img {
  display: block;
  width: 100%;
  height: 100%;
  object-fit: cover;
  object-position: top;
  transition: transform 0.3s var(--ease-out-quart);
}

tr:hover .thumb {
  border-color: var(--color-border-hover);
  box-shadow: var(--shadow-rest);
}

tr:hover .thumb img {
  transform: scale(1.04);
}

.thumb:focus-visible {
  outline: 2px solid var(--color-brand);
  outline-offset: 2px;
}

.thumb-none {
  color: var(--color-text-tertiary);
  font-size: 12px;
}

.thumb-count {
  position: absolute;
  right: 5px;
  bottom: 5px;
  padding: 0 6px;
  border-radius: 6px;
  background: color-mix(in srgb, var(--ink) 74%, transparent);
  color: var(--paper-high);
  font-size: 11px;
  line-height: 18px;
}

.item-copy {
  min-width: 0;
}

.item-meta {
  display: flex;
  align-items: center;
  gap: 8px;
  color: var(--color-text-tertiary);
  font-size: 12.5px;
  white-space: nowrap;
}

.meta-time {
  display: none;
}

.item-cause {
  display: -webkit-box;
  margin-top: 5px;
  overflow: hidden;
  -webkit-box-orient: vertical;
  -webkit-line-clamp: 2;
  color: var(--color-text-primary);
  font-size: 14px;
  line-height: 1.55;
}

.item-cause.is-none {
  color: var(--color-text-muted);
}

.cell-student,
.cell-status,
.cell-time {
  white-space: nowrap;
}

.cell-student .cx-who {
  min-width: 158px;
}

.only-student {
  margin-left: auto;
  opacity: 0;
  transition: opacity 0.2s var(--ease-out-quart), background 0.2s var(--ease-out-quart);
}

tr:hover .only-student,
.only-student:focus-visible {
  opacity: 1;
}

.created {
  display: inline-flex;
  flex-direction: column;
  font-size: 13px;
  line-height: 1.4;
}

.created small {
  color: var(--color-text-muted);
  font-size: 11.5px;
}

/* ---------- First load ---------- */

.placeholder span {
  display: grid;
  grid-template-columns: 104px minmax(0, 1fr);
  grid-template-rows: 1fr 1fr;
  gap: 10px 16px;
  height: 91px;
  padding: 10px 16px;
  border-bottom: 1px solid var(--color-border-subtle);
}

.placeholder span:last-child {
  border-bottom: 0;
}

.placeholder i {
  align-self: end;
  width: 120px;
  height: 12px;
  border-radius: 6px;
  background: var(--color-surface-subtle);
  animation: mistakes-pulse 1.4s var(--ease-in-out-quart) infinite alternate;
}

.placeholder i:first-child {
  grid-row: 1 / -1;
  width: 100%;
  height: 100%;
  border-radius: 10px;
}

.placeholder i:last-child {
  align-self: start;
  width: min(320px, 80%);
}

@keyframes mistakes-pulse {
  to { opacity: 0.45; }
}

/* ---------- Narrower than the full table: the date joins the first column ---------- */

@media (max-width: 1180px) {
  .th-time,
  .cell-time {
    display: none;
  }

  .meta-time {
    display: inline;
  }

  .meta-time::before {
    content: "·";
    margin-right: 8px;
  }
}

@media (max-width: 860px) {
  .filter-row {
    flex-wrap: wrap;
  }

  .status-seg {
    flex: 1 0 100%;
  }

  .status-seg button {
    flex: 1;
    padding: 0 6px;
  }

  .grade-filter,
  .student-filter {
    flex: 1 1 0;
    width: auto;
  }

  .subject-chips {
    flex: 1 1 100%;
  }
}

@media (max-width: 640px) {
  .status-seg,
  .grade-filter {
    height: 40px;
  }

  .grade-filter {
    flex: none;
  }

  .subject-chips .cx-chip {
    height: 32px;
  }

  /* A row is a card: photo and cause, then the student and the status. */
  .mistakes-table tbody tr {
    gap: 12px;
    padding: 14px;
  }

  .mistakes-table td {
    padding: 0;
  }

  .mistakes-table td.cx-cell-main {
    margin-bottom: 0;
  }

  .mistakes-table .item {
    align-items: flex-start;
    width: 100%;
    gap: 12px;
  }

  .thumb {
    width: 92px;
    height: 92px;
  }

  .mistakes-table td.cell-student {
    grid-column: 1;
    justify-content: flex-start;
    text-align: left;
  }

  .mistakes-table td.cell-status {
    grid-column: 2;
  }

  .mistakes-table td.cell-time,
  .cell-student small,
  .only-student {
    display: none;
  }

  .cell-student .cx-avatar {
    width: 24px;
    height: 24px;
    font-size: 11.5px;
  }

  .cell-student .cx-who {
    gap: 8px;
  }

  .cell-student strong {
    font-size: 13px;
    font-weight: 500;
  }
}

@media (hover: none) and (min-width: 641px) {
  .only-student {
    opacity: 1;
  }
}

@media (prefers-reduced-motion: reduce) {
  .list-card.is-loading::before {
    animation: none;
    background-size: 100% 100%;
  }

  .placeholder i {
    animation: none;
  }

  .thumb img {
    transition: none;
  }
}
</style>
