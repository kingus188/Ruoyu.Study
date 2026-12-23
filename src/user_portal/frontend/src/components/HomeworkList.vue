<template>
  <div class="homework-list">
    <section class="homework-filters" aria-label="作业筛选">
      <div class="homework-toolbar">
        <div class="homework-range" role="group" aria-labelledby="homework-time-label">
          <span class="homework-filter-label" id="homework-time-label">布置时间</span>
          <div class="homework-range-fields">
            <input v-model="startDate" type="date" aria-label="开始日期" :max="localDate()" aria-describedby="homework-range-help homework-range-error" @change="applyDates" />
            <span aria-hidden="true">至</span>
            <input v-model="endDate" type="date" aria-label="结束日期" :max="localDate()" aria-describedby="homework-range-help homework-range-error" @change="applyDates" />
          </div>
          <div v-glide class="homework-shortcuts" role="group" aria-label="快捷日期范围">
            <button v-for="shortcut in shortcuts" :key="shortcut.days" type="button" class="shortcut-btn" :class="{ active: isRecent(shortcut.days) }" :aria-pressed="isRecent(shortcut.days)" @click="setRecent(shortcut.days)">{{ shortcut.label }}</button>
          </div>
          <p id="homework-range-help" class="homework-range-help">单次最多查询 90 天</p>
          <p v-show="rangeError" id="homework-range-error" class="homework-range-error" role="alert">{{ rangeError }}</p>
        </div>
        <PracticeTypeSwitch v-model="practiceType" class="homework-type" />
      </div>
      <div v-glide="'line'" class="status-tabs" role="group" aria-label="作业状态">
        <button
          v-for="opt in statusFilters"
          :key="opt.value"
          type="button"
          class="status-tab"
          :class="[`status-${opt.value}`, { active: selectedStatus === opt.value }]"
          :aria-pressed="selectedStatus === opt.value"
          @click="setStatus(opt.value)"
        >
          <span class="status-tab-label"><i class="status-tab-dot" aria-hidden="true"></i>{{ opt.label }}</span>
          <span v-if="opt.count !== null" class="status-count" :class="{ 'is-zero': opt.count === 0 }">{{ opt.count }}</span>
          <span v-else class="status-count is-unknown" aria-hidden="true">–</span>
        </button>
      </div>
    </section>

    <p v-if="listError" class="ip-alert" role="alert">{{ listError }} <button type="button" @click="loadList">重试作业</button></p>
    <!-- Content -->
    <Transition name="content-fade" mode="out-in">
      <div v-if="isLoading && !allItems.length" key="loading">
        <SkeletonCard variant="homework-rows" :count="5" />
      </div>
      <div v-else-if="!groupedItems.some(g=>g.items.length+g.practice.length) && !listError" key="empty">
        <EmptyState
          icon="inbox"
          title="当前条件下没有作业"
          description="试试调整日期范围，或作业状态。"
        />
      </div>
      <div v-else key="list" class="list-groups" :class="{ 'is-refreshing': isLoading }">
        <!-- Group by status: each group is one surface with hairlines between rows. -->
        <section v-for="group in groupedItems" :key="group.status" class="list-group" :aria-label="group.total === null ? `${group.label} ${group.items.length + group.practice.length} 份` : `${group.label} 本页 ${group.items.length + group.practice.length} 份，共 ${group.total} 份`">
          <div class="group-header" :class="`status-${group.status}`">
            <span class="group-dot" aria-hidden="true"></span>
            <span class="group-label">{{ group.label }}</span>
            <span v-if="group.total === null" class="group-count">{{ group.items.length + group.practice.length }}</span>
            <span v-else class="group-count is-partial">本页 {{ group.items.length + group.practice.length }}<i>·</i>共 {{ group.total }}</span>
          </div>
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
import { day } from '@shared/components/practice/practice'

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
const { type: practiceType, only: practiceOnly, active: practiceFeed, practiceId, closePractice } = usePractice(
  () => studentId.value,
)
const practiceRows = computed(() => practiceFeed.value.filter(r =>
  day(r.assignedAt) >= appliedRange.value.start && day(r.assignedAt) <= appliedRange.value.end))
const practiceFor = (status:number) => practiceRows.value.filter(r => !status ||
  (r.state === 'pending' ? 1 : ['completed','canceled'].includes(r.state) ? 3 : 2) === status)
const countFor = (status:number) => {
  if (!statusCounts.value && !practiceOnly.value) return null
  return (practiceOnly.value ? 0 : statusCounts.value?.[status] ?? 0) + practiceFor(status).length
}
const shortcuts = [{ days: 14, label: '最近 2 周' }, { days: 30, label: '最近一月' }]
const isRecent = (days: number) => {
  const range = recentHomeworkRange(days)
  return appliedRange.value.start === range.start && appliedRange.value.end === range.end
}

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
  return { status, label, items, practice, total: typeof all === 'number' && all > items.length + practice.length ? all : null }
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

.homework-filters { display: flex; flex-direction: column; gap: 14px; }

/* The range takes the spare width, so the type switch ends the line; once it no longer fits it starts
   its own line at the left. Both are 36px high, and a range error only grows the range below them. */
.homework-toolbar { display: flex; flex-wrap: wrap; align-items: flex-start; gap: 12px 16px; min-width: 0; }

/* Date range: one quiet toolbar line (label · field · shortcuts · limit) above the status tiles.
   The limit follows the shortcuts, so it reads as part of the range rather than a stray note at the far edge. */
.homework-range {
  display: grid;
  grid-template-columns: auto minmax(0, 320px) auto minmax(0, 1fr);
  grid-template-areas: "label fields shortcuts help" ". error error error";
  align-items: center;
  flex: 1 1 660px;
  gap: 4px 12px;
  min-width: 0;
}
.homework-filter-label { grid-area: label; color: var(--color-text-secondary); font-size: 12.5px; font-weight: 500; white-space: nowrap; }
.homework-range-fields {
  grid-area: fields;
  display: flex;
  align-items: center;
  gap: 2px;
  min-width: 0;
  height: 36px;
  padding: 0 6px;
  border: 1px solid var(--color-border);
  border-radius: var(--radius-full);
  background: var(--color-surface-elevated);
  box-shadow: var(--shadow-rest);
  transition: border-color 0.2s var(--ease-out-quart), box-shadow 0.2s var(--ease-out-quart);
}
.homework-range-fields:hover { border-color: var(--color-border-hover); }
.homework-range-fields:focus-within { border-color: var(--color-brand); box-shadow: 0 0 0 3px color-mix(in srgb, var(--color-brand) 14%, transparent); }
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
.shortcut-btn:focus-visible, .status-tab:focus-visible { outline: 2px solid var(--color-brand); outline-offset: 2px; }
.homework-range-help { grid-area: help; justify-self: start; margin: 0; color: var(--color-text-muted); font-size: 11.5px; white-space: nowrap; }
.homework-range-error { grid-area: error; margin: 2px 0 0; color: var(--color-accent-red); font-size: 12px; }

/* Status filters stay lighter than the work below: content-width underline tabs like the Daily section tabs. */
.status-tabs {
  display: flex;
  align-items: flex-end;
  gap: 28px;
  padding: 0 2px;
  border-bottom: 1px solid var(--color-border);
}
.status-tab {
  position: relative;
  display: inline-flex;
  align-items: center;
  gap: 8px;
  min-width: 0;
  min-height: 44px;
  padding: 8px 0 11px;
  border: 0;
  border-radius: 0;
  background: transparent;
  color: var(--color-text-tertiary);
  font: inherit;
  cursor: pointer;
  transition: color 0.2s var(--ease-out-quart);
}
.status-tab::after {
  content: "";
  position: absolute;
  right: 0;
  bottom: -1px;
  left: 0;
  height: 2px;
  border-radius: var(--radius-full);
  background: var(--color-brand);
  opacity: 0;
  transform: scaleX(0.4);
  transition: opacity 0.2s var(--ease-out-quart), transform 0.2s var(--ease-out-quart);
}
.status-tab-label { display: inline-flex; align-items: center; gap: 7px; font-size: 13.5px; font-weight: 500; letter-spacing: 0.03em; white-space: nowrap; }
.status-tab-dot { width: 6px; height: 6px; border-radius: 50%; background: var(--color-text-muted); }
.status-tab.status-0 .status-tab-dot { display: none; }
.status-tab.status-1 .status-tab-dot { background: var(--color-accent-yellow); }
.status-tab.status-2 .status-tab-dot { background: var(--color-accent-blue); }
.status-tab.status-3 .status-tab-dot { background: var(--color-accent-green); }
.status-count {
  min-width: 20px;
  padding: 1px 6px;
  border-radius: var(--radius-full);
  background: var(--color-surface-subtle);
  color: var(--color-text-secondary);
  font-size: 12px;
  font-weight: 600;
  line-height: 1.4;
  text-align: center;
  font-variant-numeric: tabular-nums;
  transition: background-color 0.2s var(--ease-out-quart), color 0.2s var(--ease-out-quart);
}
.status-count.is-unknown,
.status-count.is-zero { background: transparent; color: var(--color-text-muted); font-weight: 400; }
.status-tab.status-1 .status-count:not(.is-unknown, .is-zero) { background: var(--color-accent-yellow-bg); color: var(--color-accent-yellow); }
.status-tab.active .status-tab-label { color: var(--color-text-primary); font-weight: 600; }
.status-tab.active::after { opacity: 1; transform: scaleX(1); }
/* One underline slides along the rule (ink-paper.css) instead of each tab drawing its own. */
.status-tabs[data-glide] .status-tab::after { display: none; }
.status-tab.active .status-count:not(.is-unknown, .is-zero) { background: var(--color-accent-green-bg); color: var(--color-brand); }
.status-tab.active.status-1 .status-count:not(.is-unknown, .is-zero) { background: var(--color-accent-yellow-bg); color: var(--color-accent-yellow); }
@media (hover: hover) {
  .shortcut-btn:hover:not(.active) { color: var(--color-text-primary); }
  .status-tab:hover:not(.active) { color: var(--color-text-primary); }
}

@media (max-width: 767px) {
  .homework-toolbar { flex-direction: column; align-items: stretch; }
  .homework-range { flex: none; grid-template-columns: minmax(0, 1fr) auto; grid-template-areas: "label shortcuts" "help shortcuts" "fields fields" "error error"; gap: 2px 8px; }
  .homework-filter-label { align-self: end; }
  .homework-range-help { align-self: start; justify-self: start; font-size: 11px; }
  .homework-range-fields { margin-top: 8px; height: 40px; }
  /* Four equal tabs fill a phone's width; each underline still spans only its own tab. */
  .status-tabs { display: grid; grid-template-columns: repeat(4, minmax(0, 1fr)); gap: 6px; }
  .status-tab { justify-content: center; gap: 5px; padding: 8px 2px 11px; }
  .status-tab-label { gap: 5px; font-size: 12.5px; letter-spacing: 0.02em; }
  .status-tab-dot { width: 5px; height: 5px; }
  .status-count { min-width: 18px; padding-inline: 5px; font-size: 11.5px; }
}
@media (max-width: 340px) {
  .homework-range-fields { padding: 0 2px; }
  .homework-range-fields input { padding: 0 4px; font-size: 12.5px; }
  .status-tab-label { font-size: 11px; }
  .status-tab-dot { display: none; }
}
@media (prefers-reduced-motion: reduce) {
  .status-tab,
  .status-tab::after { transition: none; }
}

.list-groups {
  display: flex;
  flex-direction: column;
  gap: 22px;
  transition: opacity 0.2s var(--ease-out-quart);
}
.list-groups.is-refreshing { opacity: 0.6; }

.list-group {
  display: flex;
  flex-direction: column;
  gap: 9px;
}

.group-header {
  display: flex;
  align-items: center;
  gap: 8px;
  padding: 0 4px;
  font-size: 13px;
  font-weight: 600;
  letter-spacing: 0.05em;
  color: var(--color-text-secondary);
}

.group-dot { width: 7px; height: 7px; border-radius: 50%; background: var(--color-border-hover); }
.group-header.status-1 .group-dot { background: var(--color-accent-yellow); }
.group-header.status-2 .group-dot { background: var(--color-accent-blue); }
.group-header.status-3 .group-dot { background: var(--color-accent-green); }

.group-count {
  min-width: 20px;
  height: 18px;
  padding: 0 6px;
  border-radius: var(--radius-full);
  background: var(--color-surface-subtle);
  color: var(--color-text-tertiary);
  font-variant-numeric: tabular-nums;
  font-size: 10.5px;
  font-weight: 500;
  line-height: 18px;
  text-align: center;
  letter-spacing: 0;
}
.group-count.is-partial {
  display: inline-flex;
  align-items: center;
  gap: 4px;
  padding: 0 8px;
  font-family: var(--font-sans);
  font-size: 11px;
  font-variant-numeric: tabular-nums;
  letter-spacing: 0.02em;
}
.group-count.is-partial i { font-style: normal; color: var(--color-text-muted); }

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

/* 明窗 draws the status tabs as the same grey track as the type switch, so the chosen label shares its colour. */
:root[data-skin="mingchuang"] .status-tab.active .status-tab-label { color: var(--color-brand); }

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
