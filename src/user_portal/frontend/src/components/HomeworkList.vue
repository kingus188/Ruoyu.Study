<template>
  <div class="homework-list">
    <section class="homework-filters" aria-label="作业筛选">
      <div class="homework-range" role="group" aria-labelledby="homework-time-label">
        <span class="homework-filter-label" id="homework-time-label">布置时间</span>
        <div class="homework-range-fields">
          <input v-model="startDate" type="date" aria-label="开始日期" :max="localDate()" aria-describedby="homework-range-help homework-range-error" @change="applyDates" />
          <span aria-hidden="true">至</span>
          <input v-model="endDate" type="date" aria-label="结束日期" :max="localDate()" aria-describedby="homework-range-help homework-range-error" @change="applyDates" />
        </div>
        <div class="homework-shortcuts" role="group" aria-label="快捷日期范围">
          <button v-for="shortcut in shortcuts" :key="shortcut.days" type="button" class="shortcut-btn" :class="{ active: isRecent(shortcut.days) }" :aria-pressed="isRecent(shortcut.days)" @click="setRecent(shortcut.days)">{{ shortcut.label }}</button>
        </div>
        <p id="homework-range-help" class="homework-range-help">单次最多查询 90 天</p>
        <p v-show="rangeError" id="homework-range-error" class="homework-range-error" role="alert">{{ rangeError }}</p>
      </div>
      <div class="status-tabs" role="group" aria-label="作业状态">
        <button
          v-for="opt in statusFilters"
          :key="opt.value"
          type="button"
          class="status-tab"
          :class="[`status-${opt.value}`, { active: selectedStatus === opt.value }]"
          :aria-pressed="selectedStatus === opt.value"
          @click="setStatus(opt.value)"
        >
          {{ opt.label }}
          <span v-if="opt.count !== null" class="status-count">{{ opt.count }}</span>
        </button>
      </div>
    </section>

    <p v-if="listError" class="homework-error" role="alert">
      <span>{{ listError }}</span>
      <button type="button" class="homework-error-retry" @click="loadList">重试作业</button>
    </p>
    <!-- Content -->
    <Transition name="content-fade" mode="out-in">
      <div v-if="isLoading && !allItems.length" key="loading">
        <SkeletonCard variant="homework" :count="4" />
      </div>
      <div v-else-if="allItems.length === 0 && !listError" key="empty">
        <EmptyState
          icon="inbox"
          title="当前条件下没有作业"
          description="试试调整日期范围，或作业状态。"
        />
      </div>
      <div v-else key="list" class="list-groups">
        <!-- Group by status -->
        <div v-for="group in groupedItems" :key="group.status" class="list-group">
          <div v-if="group.items.length > 0" class="group-header" :class="`status-${group.status}`">
            <span class="group-dot" aria-hidden="true"></span>
            <span class="group-label">{{ group.label }}</span>
            <span class="group-count">{{ group.items.length }}</span>
          </div>
          <div class="group-items">
            <HomeworkCard
              v-for="item in group.items"
              :key="item.id"
              :item="item"
              :calendar="calendars[item.id]"
              :detail="details[item.id]"
              @click="openDetail(item)"
            />
          </div>
        </div>
      </div>
    </Transition>

    <!-- Pagination -->
    <div v-if="totalPages > 1" class="pagination">
      <button
        class="page-btn"
        :disabled="currentPage === 1"
        @click="goToPage(currentPage - 1)"
      >
        <svg width="16" height="16" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2">
          <polyline points="15 18 9 12 15 6"/>
        </svg>
      </button>
      <div class="page-numbers">
        <button
          v-for="page in visiblePages"
          :key="page"
          class="page-number"
          :class="{ active: page === currentPage }"
          @click="goToPage(page)"
        >{{ page }}</button>
      </div>
      <button
        class="page-btn"
        :disabled="currentPage === totalPages"
        @click="goToPage(currentPage + 1)"
      >
        <svg width="16" height="16" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2">
          <polyline points="9 18 15 12 9 6"/>
        </svg>
      </button>
    </div>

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
import { ref, computed, watch, onMounted } from 'vue'
import type { HomeworkView } from '@/composables/useHomework'
import { useHomeworkList } from '@/composables/useHomeworkList'
import { useLinkedHomework } from '@/composables/useLinkedHomework'
import HomeworkCard from './HomeworkCard.vue'
import HomeworkDetail from './HomeworkDetail.vue'
import EmptyState from '@shared/components/data/EmptyState.vue'
import SkeletonCard from '@shared/components/common/SkeletonCard.vue'
import { localDate, recentHomeworkRange } from '@/utils/homeworkDates'

const { studentId, allItems, calendars, details, isLoading, listError, selectedStatus, currentPage, totalPages, loadList, refreshPage, setStatus, goToPage,
  appliedRange, startDate, endDate, rangeError, applyDates, setRecent, statusCounts } = useHomeworkList()
const shortcuts = [{ days: 14, label: '最近 2 周' }, { days: 30, label: '最近一月' }]
const isRecent = (days: number) => {
  const range = recentHomeworkRange(days)
  return appliedRange.value.start === range.start && appliedRange.value.end === range.end
}

const showDetail = ref(false)
const detailHomeworkId = ref<string | null>(null)

const statusFilters = computed(() => {
  return [
    { value: 0, label: '全部', count: statusCounts.value?.[0] ?? null },
    { value: 1, label: '待提交', count: statusCounts.value ? statusCounts.value[1] ?? 0 : null },
    { value: 2, label: '已提交', count: statusCounts.value ? statusCounts.value[2] ?? 0 : null },
    { value: 3, label: '已批阅', count: statusCounts.value ? statusCounts.value[3] ?? 0 : null },
  ]
})

interface ItemGroup {
  status: number
  label: string
  items: HomeworkView[]
}

const groupedItems = computed<ItemGroup[]>(() => {
  // When a specific status filter is selected, show only that group
  if (selectedStatus.value > 0) {
    const labelMap: Record<number, string> = { 1: '待提交', 2: '已提交', 3: '已批阅' }
    return [{
      status: selectedStatus.value,
      label: labelMap[selectedStatus.value] || '',
      items: allItems.value,
    }]
  }
  // When All is selected, group by status in order: Pending → Submitted → Reviewed
  return [
    { status: 1, label: '待提交', items: allItems.value.filter(i => i.status === 1) },
    { status: 2, label: '已提交', items: allItems.value.filter(i => i.status === 2) },
    { status: 3, label: '已批阅', items: allItems.value.filter(i => i.status === 3) },
  ]
})

const visiblePages = computed(() => {
  const pages: number[] = []
  const maxVisible = 5
  let start = Math.max(1, currentPage.value - Math.floor(maxVisible / 2))
  let end = Math.min(totalPages.value, start + maxVisible - 1)
  if (end - start < maxVisible - 1) {
    start = Math.max(1, end - maxVisible + 1)
  }
  for (let i = start; i <= end; i++) {
    pages.push(i)
  }
  return pages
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

// Expose refresh for parent components
defineExpose({
  refresh: loadList,
  refreshPage,
})
</script>

<style scoped>
.homework-list {
  display: flex;
  flex-direction: column;
  gap: 16px;
}

.homework-filters { display: flex; flex-direction: column; gap: 8px; }

/* Date range: one quiet line above the status tabs (label · field · shortcuts · limit). */
.homework-range {
  display: grid;
  grid-template-columns: auto minmax(0, 320px) auto minmax(0, 1fr);
  grid-template-areas: "label fields shortcuts help" ". error error error";
  align-items: center;
  gap: 4px 12px;
  min-width: 0;
}
.homework-filter-label { grid-area: label; color: var(--color-text-secondary); font-size: 12.5px; white-space: nowrap; }
.homework-range-fields {
  grid-area: fields;
  display: flex;
  align-items: center;
  gap: 2px;
  min-width: 0;
  height: 38px;
  padding: 0 6px;
  border: 1px solid var(--color-border-hover);
  border-radius: var(--radius-full);
  background: var(--color-surface-elevated);
  transition: border-color 0.2s var(--ease-out-quart), box-shadow 0.2s var(--ease-out-quart);
}
.homework-range-fields:focus-within { border-color: var(--color-brand); box-shadow: 0 0 0 3px color-mix(in srgb, var(--color-brand) 14%, transparent); }
.homework-range-fields input { flex: 1 1 0; width: 0; min-width: 0; height: 36px; padding: 0 8px; border: 0; border-radius: var(--radius-full); background: transparent; color: var(--color-text-primary); font-size: 13.5px; font-variant-numeric: tabular-nums; color-scheme: light; outline: none; }
.homework-range-fields > span { flex: none; color: var(--color-text-muted); font-size: 12px; }
.homework-shortcuts { grid-area: shortcuts; display: flex; gap: 6px; }
.shortcut-btn {
  min-height: 32px;
  padding: 0 12px;
  border: 1px solid var(--color-border);
  border-radius: var(--radius-full);
  background: transparent;
  color: var(--color-text-secondary);
  font-size: 12.5px;
  white-space: nowrap;
  cursor: pointer;
  transition: background-color 0.2s var(--ease-out-quart), border-color 0.2s var(--ease-out-quart), color 0.2s var(--ease-out-quart);
}
.shortcut-btn.active { border-color: color-mix(in srgb, var(--color-brand) 40%, transparent); background: color-mix(in srgb, var(--color-brand) 9%, var(--color-surface-elevated)); color: var(--color-brand); font-weight: 600; }
.shortcut-btn:focus-visible, .status-tab:focus-visible { outline: 2px solid var(--color-brand); outline-offset: 2px; }
.homework-range-help { grid-area: help; margin: 0; color: var(--color-text-tertiary); font-size: 11.5px; white-space: nowrap; }
.homework-range-error { grid-area: error; margin: 2px 0 0; color: var(--color-accent-red); font-size: 12px; }

/* Status tabs: the same underline language as the Daily page section tabs. */
.status-tabs { display: flex; gap: 26px; padding: 0 2px; border-bottom: 1px solid var(--color-border); }
.status-tab {
  position: relative;
  display: inline-flex;
  align-items: baseline;
  gap: 6px;
  height: 42px;
  padding: 10px 0 0;
  border: 0;
  background: transparent;
  color: var(--color-text-tertiary);
  font-family: var(--font-display);
  font-size: 15px;
  font-weight: 500;
  letter-spacing: 0.03em;
  white-space: nowrap;
  cursor: pointer;
  transition: color 0.2s var(--ease-out-quart);
}
.status-tab::after { content: ""; position: absolute; left: 0; right: 0; bottom: -1px; height: 2px; border-radius: 2px; background: var(--color-brand); transform: scaleX(0); transition: transform 0.25s var(--ease-out-quart); }
.status-tab.active { color: var(--color-text-primary); font-weight: 600; }
.status-tab.active::after { transform: scaleX(1); }
.status-count { font-family: var(--font-mono); font-size: 11px; font-weight: 500; letter-spacing: 0; color: var(--color-text-muted); }
.status-tab.status-1 .status-count { color: var(--color-accent-yellow); }
.status-tab.active .status-count { color: var(--color-brand); }
@media (hover: hover) {
  .shortcut-btn:hover:not(.active) { border-color: var(--color-border-hover); color: var(--color-text-primary); }
  .status-tab:hover { color: var(--color-text-primary); }
}

@media (max-width: 767px) {
  .homework-range { grid-template-columns: minmax(0, 1fr) auto; grid-template-areas: "label shortcuts" "help shortcuts" "fields fields" "error error"; gap: 2px 8px; }
  .homework-filter-label { align-self: end; }
  .homework-range-help { align-self: start; font-size: 11px; }
  .homework-range-fields { margin-top: 8px; }
  .homework-range-fields { height: 40px; }
  .status-tabs { gap: 0; justify-content: space-between; }
  .status-tab { font-size: 14.5px; }
}
@media (max-width: 340px) {
  .homework-range-fields { padding: 0 2px; }
  .homework-range-fields input { padding: 0 4px; font-size: 12.5px; }
  .status-tab { font-size: 13.5px; gap: 4px; }
}

.homework-error {
  display: flex;
  align-items: center;
  justify-content: space-between;
  gap: 12px;
  margin: 0;
  padding: 12px 16px;
  border: 1px solid color-mix(in srgb, var(--color-accent-red) 24%, transparent);
  border-radius: var(--radius-md);
  background: color-mix(in srgb, var(--color-accent-red) 5%, var(--color-surface-elevated));
  color: var(--color-text-secondary);
  font-size: 13px;
}

.homework-error-retry {
  flex: none;
  padding: 6px 14px;
  border: 1px solid color-mix(in srgb, var(--color-accent-red) 32%, transparent);
  border-radius: var(--radius-full);
  background: transparent;
  color: var(--color-accent-red);
  font-size: 12.5px;
  cursor: pointer;
  transition: all 0.2s var(--ease-out-quart);
}

.homework-error-retry:hover {
  background: color-mix(in srgb, var(--color-accent-red) 8%, transparent);
}

.list-groups {
  display: flex;
  flex-direction: column;
  gap: 20px;
}

.list-group {
  display: flex;
  flex-direction: column;
  gap: 8px;
}

.group-header {
  display: flex;
  align-items: center;
  gap: 7px;
  font-size: 12px;
  font-weight: 500;
  letter-spacing: 0.04em;
  color: var(--color-text-tertiary);
}

.group-header::after {
  content: "";
  flex: 1;
  height: 1px;
  background: var(--color-border);
}

.group-dot { width: 6px; height: 6px; border-radius: 50%; background: var(--color-border-hover); }
.group-header.status-1 .group-dot { background: var(--color-accent-yellow); }
.group-header.status-2 .group-dot { background: var(--color-accent-blue); }
.group-header.status-3 .group-dot { background: var(--color-brand); }

.group-count {
  font-family: var(--font-mono);
  font-size: 10px;
  color: var(--color-text-muted);
}

.group-items {
  display: grid;
  grid-template-columns: minmax(0, 1fr);
  gap: 10px;
}

@media (min-width: 1024px) {
  .group-items {
    grid-template-columns: repeat(2, minmax(0, 1fr));
    gap: 12px;
  }
}

.pagination {
  display: flex;
  align-items: center;
  justify-content: center;
  gap: 8px;
  padding: 12px 0;
}

.page-btn {
  width: 32px;
  height: 32px;
  border: 1px solid var(--color-border);
  background: var(--color-surface-elevated);
  border-radius: var(--radius-sm);
  cursor: pointer;
  display: flex;
  align-items: center;
  justify-content: center;
  color: var(--color-text-secondary);
  transition: all 0.2s var(--ease-out-quart);
}

.page-btn:hover:not(:disabled) {
  border-color: var(--color-border-hover);
  background: var(--color-surface-subtle);
}

.page-btn:disabled {
  opacity: 0.4;
  cursor: not-allowed;
}

.page-numbers {
  display: flex;
  gap: 4px;
}

.page-number {
  min-width: 32px;
  height: 32px;
  border: 1px solid var(--color-border);
  background: var(--color-surface-elevated);
  border-radius: var(--radius-sm);
  cursor: pointer;
  font-size: 13px;
  font-weight: 500;
  color: var(--color-text-secondary);
  transition: all 0.2s var(--ease-out-quart);
  padding: 0 8px;
}

.page-number:hover {
  border-color: var(--color-border-hover);
}

.page-number.active {
  background: var(--color-brand);
  color: var(--color-surface-elevated);
  border-color: var(--color-brand);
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
