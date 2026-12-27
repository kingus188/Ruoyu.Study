<template>
  <div class="homework-list">
    <section class="homework-filters" aria-label="作业筛选">
      <div class="homework-toolbar">
        <div class="homework-range" :class="{ 'is-open': rangeOpen }" role="group" aria-labelledby="homework-time-label">
          <span class="homework-filter-label" id="homework-time-label">布置时间</span>
          <div id="homework-range-fields" class="homework-range-fields">
            <input v-model="startDate" type="date" aria-label="开始日期" :max="localDate()" aria-describedby="homework-range-help homework-range-error" @change="applyDates" />
            <span aria-hidden="true">至</span>
            <input v-model="endDate" type="date" aria-label="结束日期" :max="localDate()" aria-describedby="homework-range-help homework-range-error" @change="applyDates" />
          </div>
          <div v-glide class="homework-shortcuts" role="group" aria-label="快捷日期范围">
            <button v-for="shortcut in shortcuts" :key="shortcut.days" type="button" class="shortcut-btn" :class="{ active: isRecent(shortcut.days) }" :aria-pressed="isRecent(shortcut.days)" @click="setRecent(shortcut.days)">{{ shortcut.label }}</button>
          </div>
          <!-- A narrow toolbar folds the two date fields behind the range they hold; a wide one always shows them. -->
          <button type="button" class="range-toggle" :aria-expanded="rangeOpen" aria-controls="homework-range-fields" :aria-label="`自选日期，当前 ${rangeText}`" @click="rangeOpen = !rangeOpen">
            {{ rangeText }}
            <svg width="12" height="12" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true"><polyline points="6 9 12 15 18 9" /></svg>
          </button>
          <p id="homework-range-help" class="homework-range-help">单次最多查询 90 天</p>
          <p v-show="rangeError" id="homework-range-error" class="homework-range-error" role="alert">{{ rangeError }}</p>
        </div>
        <PracticeTypeSwitch v-model="practiceType" class="homework-type" />
      </div>
      <div v-glide="'line'" class="ip-tabs" role="group" aria-label="作业状态">
        <button
          v-for="opt in statusFilters"
          :key="opt.value"
          type="button"
          :data-tone="opt.value === 1 ? 'yellow' : undefined"
          :aria-pressed="selectedStatus === opt.value"
          @click="setStatus(opt.value)"
        >
          {{ opt.label }}
          <span v-if="opt.count !== null" class="ip-tab-count" :class="{ 'is-zero': opt.count === 0 }">{{ opt.count }}</span>
          <span v-else class="ip-tab-count is-unknown" aria-hidden="true">–</span>
        </button>
      </div>
    </section>

    <p v-if="listError && !practiceOnly" class="ip-alert" role="alert">{{ listError }} <button type="button" aria-label="重试作业" @click="loadList">重试</button></p>
    <p v-if="practiceOnly && practiceState === 'failed'" class="ip-alert" role="alert">暂时读不到错题重练 <button type="button" @click="changed">重试</button></p>
    <!-- Content -->
    <Transition name="content-fade" mode="out-in">
      <div v-if="practiceOnly ? practiceState === 'loading' : isLoading && !allItems.length" key="loading">
        <SkeletonCard variant="homework-rows" :count="5" />
      </div>
      <div v-else-if="!groupedItems.some(g=>g.items.length+g.practice.length) && !(practiceOnly ? practiceState === 'failed' : listError)" key="empty">
        <EmptyState
          icon="inbox"
          title="当前条件下没有作业"
          description="试试调整日期范围，或作业状态。"
        />
      </div>
      <div v-else key="list" class="list-groups" :class="{ 'is-refreshing': isLoading }">
        <!-- Group by status: each group is one surface with hairlines between rows. -->
        <section v-for="group in groupedItems" :key="group.status" class="list-group" :aria-label="group.total === null ? `${group.label} ${group.items.length + group.practice.length} 份` : `${group.label} 本页 ${group.items.length + group.practice.length} 份，共 ${group.total} 份`">
          <h2 class="ip-group-title" :data-tone="group.tone">
            {{ group.label }}
            <span v-if="group.total === null" class="ip-group-count">{{ group.items.length + group.practice.length }}</span>
            <span v-else class="ip-group-count">本页 {{ group.items.length + group.practice.length }} · 共 {{ group.total }}</span>
          </h2>
          <div class="group-items">
            <PracticeCard class="homework-card" v-for="task in group.practice" :key="task.id" :task="task"
                @open="practiceId = task.id" />
            <HomeworkCard
              v-for="item in group.items"
              :key="item.id"
              :item="item"
              :calendar="calendars[item.id]"
              :detail="details[item.id]"
              @click="openDetail(item)"
            />
          </div>
        </section>
      </div>
    </Transition>

    <ListPagination
      v-if="totalPages > 1 && !practiceOnly"
      :current-page="currentPage"
      :total-pages="totalPages"
      :total-count="totalCount"
      count-unit="份"
      label="作业分页"
      @change="goToPage"
    />

    <PracticeTask v-if="practiceId && studentId" :id="practiceId"
      :student-id="studentId" :fetcher="apiFetch" @close="closePractice" />

    <!-- Detail Drawer -->
    <HomeworkDetail
      :visible="showDetail"
      :homework-id="detailHomeworkId"
      @close="closeDetail"
      @refresh="loadList"
    />
  </div>
</template>

<script setup lang="ts">
import PracticeTask from '@shared/components/practice/PracticeTask.vue'
import PracticeCard from '@shared/components/practice/PracticeCard.vue'
import PracticeTypeSwitch from '@shared/components/practice/PracticeTypeSwitch.vue'
import { usePractice } from '@shared/components/practice/feed'
import { useAuth } from '@/composables/useAuth'
import { changed, day } from '@shared/components/practice/practice'

import { ref, computed, watch, onMounted } from 'vue'
import { vGlide } from '@shared/utils/glide'
import type { HomeworkView } from '@/composables/useHomework'
import { useHomeworkList } from '@/composables/useHomeworkList'
import { useLinkedHomework } from '@/composables/useLinkedHomework'
import HomeworkCard from './HomeworkCard.vue'
import HomeworkDetail from './HomeworkDetail.vue'
import EmptyState from '@shared/components/data/EmptyState.vue'
import SkeletonCard from '@shared/components/common/SkeletonCard.vue'
import ListPagination from '@shared/components/common/ListPagination.vue'
import { localDate, recentHomeworkRange } from '@/utils/homeworkDates'

const { studentId, allItems, calendars, details, isLoading, listError, selectedStatus, currentPage, totalPages, totalCount, loadList, refreshPage, setStatus, goToPage,
  appliedRange, startDate, endDate, rangeError, applyDates, setRecent, statusCounts } = useHomeworkList()
const { apiFetch } = useAuth()
const { type: practiceType, only: practiceOnly, active: practiceFeed, state: practiceState, practiceId, closePractice } = usePractice(
  () => studentId.value,
)
const practiceRows = computed(() => practiceFeed.value.filter(r =>
  day(r.assignedAt) >= appliedRange.value.start && day(r.assignedAt) <= appliedRange.value.end))
const practiceFor = (status:number) => practiceRows.value.filter(r => !status ||
  (r.state === 'pending' ? 1 : ['completed','canceled'].includes(r.state) ? 3 : 2) === status)
const countFor = (status:number) => {
  if (practiceOnly.value ? practiceState.value !== 'ready' : !statusCounts.value) return null
  return (practiceOnly.value ? 0 : statusCounts.value?.[status] ?? 0) + practiceFor(status).length
}
const shortcuts = [{ days: 14, label: '最近 2 周' }, { days: 30, label: '最近一月' }]
const isRecent = (days: number) => {
  const range = recentHomeworkRange(days)
  return appliedRange.value.start === range.start && appliedRange.value.end === range.end
}

/** The dates the list was read with, short enough to stand in for the two fields. */
const rangeText = computed(() => [appliedRange.value.start, appliedRange.value.end]
  .map(date => date.slice(5).split('-').map(Number).join('/')).join(' – '))
const rangeOpen = ref(false)
// A refused range explains itself under the fields, so they stay open until it is fixed.
watch(rangeError, message => { if (message) rangeOpen.value = true })

const showDetail = ref(false)
const detailHomeworkId = ref<string | null>(null)

const statusFilters = computed(() => {
  return [
    { value: 0, label: '全部', count: countFor(0) },
    { value: 1, label: '待提交', count: countFor(1) },
    { value: 2, label: '已提交', count: countFor(2) },
    { value: 3, label: '已批阅', count: countFor(3) },
  ]
})

interface ItemGroup {
  status: number
  label: string
  tone: string
  items: HomeworkView[]
  practice: ReturnType<typeof practiceFor>
  /** The group's size across all pages, set only when this page shows part of it. */
  total: number | null
}

/** Group counts cover this page; once a group continues on another page, its header also names the full count. */
const withTotal = (status: number, label: string, items: HomeworkView[]): ItemGroup => {
  const all = countFor(status)
  if (practiceOnly.value) items=[]
  const practice = practiceOnly.value || currentPage.value === 1 ? practiceFor(status) : []
  return { status, label, tone: ['', 'yellow', 'blue', 'green'][status], items, practice, total: typeof all === 'number' && all > items.length + practice.length ? all : null }
}

const groupedItems = computed<ItemGroup[]>(() => {
  // When a specific status filter is selected, show only that group
  if (selectedStatus.value > 0) {
    const labelMap: Record<number, string> = { 1: '待提交', 2: '已提交', 3: '已批阅' }
    return [withTotal(selectedStatus.value, labelMap[selectedStatus.value] || '', allItems.value)]
  }
  // When All is selected, group by status in order: Pending → Submitted → Reviewed
  return [
    withTotal(1, '待提交', allItems.value.filter(i => i.status === 1)),
    withTotal(2, '已提交', allItems.value.filter(i => i.status === 2)),
    withTotal(3, '已批阅', allItems.value.filter(i => i.status === 3)),
  ].filter(group => group.items.length + group.practice.length > 0)
})

const openDetail = (item: HomeworkView) => {
  detailHomeworkId.value = item.id
  showDetail.value = true
}

const closeDetail = () => {
  showDetail.value = false
  detailHomeworkId.value = null
}

watch(studentId, closeDetail, { flush: 'sync' })

// A teacher reminder link opens its homework directly, even when it is not on the current page of the list.
// It waits until mounted: the detail drawer loads when it sees `visible` change, not when it starts open.
const linkedHomeworkId = useLinkedHomework()
const openLinkedHomework = () => {
  const id = linkedHomeworkId.value
  if (!id) return
  linkedHomeworkId.value = null
  detailHomeworkId.value = id
  showDetail.value = true
}
watch(linkedHomeworkId, openLinkedHomework)
onMounted(openLinkedHomework)

// The page heading follows the same date and type filters as the pending tab.
defineExpose({
  pendingCount: computed(() => countFor(1)),
  refresh: loadList,
  refreshPage,
})
</script>

<style scoped>
.homework-list {
  display: flex;
  flex-direction: column;
  gap: 18px;
}

/* The toolbar lays itself out by its own width: the rail takes a third of a small desktop window. */
.homework-filters { display: flex; flex-direction: column; gap: 14px; container: homework-filters / inline-size; }

/* One line: the date range at the left, the type switch at the end. Both are 36px high, and a range error
   only grows the range below them. */
.homework-toolbar { display: flex; flex-wrap: wrap; align-items: flex-start; justify-content: space-between; gap: 12px 16px; min-width: 0; }

.homework-range {
  display: grid;
  grid-template-columns: auto minmax(0, 320px) auto auto;
  grid-template-areas: "label fields shortcuts help" ". error error error";
  align-items: center;
  flex: 0 1 auto;
  gap: 4px 12px;
  min-width: 0;
}
.homework-filter-label { grid-area: label; color: var(--color-text-secondary); font-size: 13px; font-weight: 500; white-space: nowrap; }
.range-toggle { display: none; }
.homework-range-fields {
  grid-area: fields;
  display: flex;
  align-items: center;
  gap: 2px;
  min-width: 0;
  height: 36px;
  padding: 0 6px;
  border: 1px solid var(--field-line);
  border-radius: var(--radius-full);
  background: var(--field-bg);
  transition: border-color 0.2s var(--ease-out-quart), box-shadow 0.2s var(--ease-out-quart);
}
.homework-range-fields:hover { border-color: var(--color-border-hover); }
.homework-range-fields:focus-within { border-color: var(--color-brand); box-shadow: var(--field-ring); }
.homework-range-fields input { flex: 1 1 0; width: 0; min-width: 0; height: 34px; padding: 0 6px 0 10px; border: 0; border-radius: var(--radius-full); background: transparent; color: var(--color-text-primary); font-size: 13px; font-variant-numeric: tabular-nums; color-scheme: light; outline: none; cursor: pointer; }
.homework-range-fields > span { flex: none; color: var(--color-text-muted); font-size: 12px; }

/* Shortcuts read as one segmented control, like the 收录 section switch. */
.homework-shortcuts {
  grid-area: shortcuts;
  display: inline-flex;
  gap: 2px;
  padding: 3px;
  border-radius: var(--radius-full);
  background: color-mix(in srgb, var(--color-surface-subtle) 80%, transparent);
  box-shadow: inset 0 0 0 1px var(--color-border-subtle, var(--color-border));
  --glide-shadow: 0 1px 2px rgba(32, 43, 38, 0.08), 0 0 0 1px color-mix(in srgb, var(--color-brand) 14%, transparent);
}
.shortcut-btn {
  min-height: 30px;
  padding: 0 13px;
  border: 0;
  border-radius: var(--radius-full);
  background: transparent;
  color: var(--color-text-secondary);
  font-size: 12.5px;
  font-weight: 500;
  white-space: nowrap;
  cursor: pointer;
  transition: background-color 0.2s var(--ease-out-quart), color 0.2s var(--ease-out-quart), box-shadow 0.2s var(--ease-out-quart);
}
.shortcut-btn.active { background: var(--color-surface-elevated); color: var(--color-brand); font-weight: 600; box-shadow: 0 1px 2px rgba(32, 43, 38, 0.08), 0 0 0 1px color-mix(in srgb, var(--color-brand) 14%, transparent); }
/* With the gliding thumb (ink-paper.css) the raised paper slides between the shortcuts. */
.homework-shortcuts[data-glide] .shortcut-btn.active { background: transparent; box-shadow: none; }
.shortcut-btn:focus-visible, .range-toggle:focus-visible { outline: 2px solid var(--color-brand); outline-offset: 2px; }
.homework-range-help { grid-area: help; margin: 0; color: var(--color-text-muted); font-size: 12px; white-space: nowrap; }
/* The limit is a side note: it shows while there is room beside the range, and the fields always describe it. */
@container homework-filters (min-width: 812px) and (max-width: 959px) {
  .homework-range { position: relative; grid-template-columns: auto minmax(0, 320px) auto; grid-template-areas: "label fields shortcuts" ". error error"; }
  .homework-range-help { position: absolute; width: 1px; height: 1px; overflow: hidden; clip: rect(0 0 0 0); }
}
@media (hover: hover) {
  .shortcut-btn:hover:not(.active) { color: var(--color-text-primary); }
}

/* Too narrow for the fields beside the type switch: they fold behind the range they hold. */
@container homework-filters (max-width: 811px) {
  .homework-range { position: relative; grid-template-columns: auto minmax(0, 1fr); grid-template-areas: "shortcuts toggle"; gap: 0 10px; width: 340px; }
  .homework-range.is-open { grid-template-areas: "shortcuts toggle" "label help" "fields fields" "error error"; row-gap: 8px; }
  .homework-range:not(.is-open) :is(.homework-range-fields, .homework-filter-label) { display: none; }
  .homework-range-help { justify-self: end; }
  .homework-range:not(.is-open) .homework-range-help { position: absolute; width: 1px; height: 1px; overflow: hidden; clip: rect(0 0 0 0); }
  .homework-range-error { margin: 0; }
  .range-toggle {
    grid-area: toggle;
    justify-self: start;
    display: inline-flex;
    align-items: center;
    gap: 5px;
    min-height: 36px;
    padding: 0 6px;
    border: 0;
    border-radius: var(--radius-sm);
    background: transparent;
    color: var(--color-text-secondary);
    font: 500 13px/1 var(--font-sans);
    font-variant-numeric: tabular-nums;
    white-space: nowrap;
    cursor: pointer;
  }
  .range-toggle svg { color: var(--color-text-tertiary); transition: transform 0.2s var(--ease-out-quart); }
  .range-toggle:hover, .range-toggle[aria-expanded="true"] { color: var(--color-brand); }
  .range-toggle[aria-expanded="true"] svg { transform: rotate(180deg); }
}
/* A phone: the type switch fills the first line, the range the second. */
@container homework-filters (max-width: 599px) {
  .homework-toolbar { flex-direction: column; align-items: stretch; gap: 10px; }
  .homework-type { order: -1; }
  .homework-range { width: auto; }
  .homework-range-fields { height: 42px; }
  .range-toggle { justify-self: end; min-height: 40px; padding-right: 2px; }
}
@media (max-width: 767px) { .shortcut-btn { min-height: 34px; } }
@media (max-width: 340px) {
  .homework-range-fields { padding: 0 2px; }
  .homework-range-fields input { padding: 0 4px; font-size: 12.5px; }
  .shortcut-btn { padding: 0 9px; }
}
@media (prefers-reduced-motion: reduce) { .range-toggle svg { transition: none; } }

.list-groups {
  display: flex;
  flex-direction: column;
  gap: 26px;
  transition: opacity 0.2s var(--ease-out-quart);
}
.list-groups.is-refreshing { opacity: 0.6; }

.list-group {
  display: flex;
  flex-direction: column;
  gap: 11px;
}

/* One surface per group; rows are separated by inset hairlines. */
.group-items {
  display: flex;
  flex-direction: column;
  border: 1px solid var(--color-border);
  border-radius: 16px;
  background: var(--color-surface-elevated);
  box-shadow: var(--shadow-rest);
  overflow: hidden;
}
.group-items > :deep(.homework-card + .homework-card) { box-shadow: inset 0 1px 0 var(--color-border-subtle, var(--color-border)); }
.group-items > :deep(.homework-card:first-child) { border-radius: 15px 15px 0 0; }
.group-items > :deep(.homework-card:last-child) { border-radius: 0 0 15px 15px; }
.group-items > :deep(.homework-card:only-child) { border-radius: 15px; }

/* 明窗: each homework is its own white card, one column on a phone and two from 900px. */
:root[data-skin="mingchuang"] .group-items {
  display: grid;
  grid-template-columns: minmax(0, 1fr);
  gap: 10px;
  border: 0;
  border-radius: 0;
  background: transparent;
  box-shadow: none;
  overflow: visible;
}
:root[data-skin="mingchuang"] .group-items > :deep(.homework-card) {
  border: 1px solid var(--color-border);
  border-radius: var(--radius-lg);
  background: var(--color-surface-elevated);
  box-shadow: var(--shadow-rest);
  transition: box-shadow 0.2s var(--ease-out-quart), border-color 0.2s var(--ease-out-quart);
}
@media (hover: hover) {
  :root[data-skin="mingchuang"] .group-items > :deep(.homework-card:hover) {
    background: var(--color-surface-elevated);
    border-color: color-mix(in srgb, var(--color-brand) 28%, var(--color-border));
    box-shadow: var(--shadow-hover);
  }
}
@media (min-width: 900px) {
  :root[data-skin="mingchuang"] .group-items { grid-template-columns: repeat(2, minmax(0, 1fr)); gap: 14px; }
}

.content-fade-enter-active,
.content-fade-leave-active {
  transition: opacity 0.2s var(--ease-out-quart);
}

.content-fade-enter-from,
.content-fade-leave-to {
  opacity: 0;
}
</style>
