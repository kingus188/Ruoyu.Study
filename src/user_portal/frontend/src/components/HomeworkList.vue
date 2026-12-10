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
          <span class="status-tab-label"><i class="status-tab-dot" aria-hidden="true"></i>{{ opt.label }}</span>
          <span v-if="opt.count !== null" class="status-count" :class="{ 'is-zero': opt.count === 0 }">{{ opt.count }}</span>
          <span v-else class="status-count is-unknown" aria-hidden="true">–</span>
          <span v-if="opt.value === 0 && progress" class="status-progress" aria-hidden="true">
            <i v-for="segment in progress" :key="segment.status" :class="`seg-${segment.status}`" :style="{ flexGrow: segment.count }"></i>
          </span>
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
        <SkeletonCard variant="homework-rows" :count="5" />
      </div>
      <div v-else-if="allItems.length === 0 && !listError" key="empty">
        <EmptyState
          icon="inbox"
          title="当前条件下没有作业"
          description="试试调整日期范围，或作业状态。"
        />
      </div>
      <div v-else key="list" class="list-groups" :class="{ 'is-refreshing': isLoading }">
        <!-- Group by status: each group is one surface with hairlines between rows. -->
        <section v-for="group in groupedItems" :key="group.status" class="list-group" :aria-label="`${group.label} ${group.items.length} 份`">
          <div class="group-header" :class="`status-${group.status}`">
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
        </section>
      </div>
    </Transition>

    <!-- Pagination -->
    <nav v-if="totalPages > 1" class="pagination" aria-label="作业分页">
      <button
        type="button"
        class="page-btn"
        aria-label="上一页"
        :disabled="currentPage === 1"
        @click="goToPage(currentPage - 1)"
      >
        <svg width="16" height="16" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" aria-hidden="true">
          <polyline points="15 18 9 12 15 6"/>
        </svg>
      </button>
      <div class="page-numbers">
        <button
          v-for="page in visiblePages"
          :key="page"
          type="button"
          class="page-number"
          :class="{ active: page === currentPage }"
          :aria-current="page === currentPage ? 'page' : undefined"
          @click="goToPage(page)"
        >{{ page }}</button>
      </div>
      <button
        type="button"
        class="page-btn"
        aria-label="下一页"
        :disabled="currentPage === totalPages"
        @click="goToPage(currentPage + 1)"
      >
        <svg width="16" height="16" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" aria-hidden="true">
          <polyline points="9 18 15 12 9 6"/>
        </svg>
      </button>
      <span class="page-summary">共 {{ totalCount }} 份</span>
    </nav>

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

const { studentId, allItems, calendars, details, isLoading, listError, selectedStatus, currentPage, totalPages, totalCount, loadList, refreshPage, setStatus, goToPage,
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
  ].filter(group => group.items.length > 0)
})

// Share of the whole range per status, drawn as one thin bar under the 全部 count.
const progress = computed(() => {
  const counts = statusCounts.value
  if (!counts || !(counts[0] > 0)) return null
  const segments = [3, 2, 1].map(status => ({ status, count: counts[status] ?? 0 })).filter(segment => segment.count > 0)
  return segments.length > 0 ? segments : null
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
  gap: 18px;
}

.homework-filters { display: flex; flex-direction: column; gap: 14px; }

/* Date range: one quiet toolbar line (label · field · shortcuts · limit) above the status tiles. */
.homework-range {
  display: grid;
  grid-template-columns: auto minmax(0, 320px) auto minmax(0, 1fr);
  grid-template-areas: "label fields shortcuts help" ". error error error";
  align-items: center;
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
}
.shortcut-btn {
  min-height: 30px;
  padding: 0 13px;
  border: 0;
  border-radius: var(--radius-full);
  background: transparent;
  color: var(--color-text-tertiary);
  font-size: 12.5px;
  font-weight: 500;
  white-space: nowrap;
  cursor: pointer;
  transition: background-color 0.2s var(--ease-out-quart), color 0.2s var(--ease-out-quart), box-shadow 0.2s var(--ease-out-quart);
}
.shortcut-btn.active { background: var(--color-surface-elevated); color: var(--color-brand); font-weight: 600; box-shadow: 0 1px 2px rgba(32, 43, 38, 0.08), 0 0 0 1px color-mix(in srgb, var(--color-brand) 14%, transparent); }
.shortcut-btn:focus-visible, .status-tab:focus-visible { outline: 2px solid var(--color-brand); outline-offset: 2px; }
.homework-range-help { grid-area: help; justify-self: end; margin: 0; color: var(--color-text-muted); font-size: 11.5px; white-space: nowrap; }
.homework-range-error { grid-area: error; margin: 2px 0 0; color: var(--color-accent-red); font-size: 12px; }

/* Status filter: four count tiles. The numbers are range totals, the bar under 全部 shows the mix. */
.status-tabs {
  display: grid;
  grid-template-columns: repeat(4, minmax(0, 1fr));
  gap: 10px;
}
.status-tab {
  position: relative;
  display: flex;
  flex-direction: column;
  align-items: flex-start;
  gap: 6px;
  min-width: 0;
  padding: 13px 16px 14px;
  border: 1px solid var(--color-border);
  border-radius: 14px;
  background: color-mix(in srgb, var(--color-surface-elevated) 72%, transparent);
  color: var(--color-text-tertiary);
  text-align: left;
  font: inherit;
  cursor: pointer;
  overflow: hidden;
  transition: background-color 0.2s var(--ease-out-quart), border-color 0.2s var(--ease-out-quart), box-shadow 0.25s var(--ease-out-quart), transform 0.25s var(--ease-out-quart);
}
.status-tab-label { display: inline-flex; align-items: center; gap: 7px; font-size: 12.5px; font-weight: 500; letter-spacing: 0.04em; white-space: nowrap; }
.status-tab-dot { width: 7px; height: 7px; border-radius: 50%; background: var(--color-text-muted); }
.status-tab.status-0 .status-tab-dot { background: var(--color-text-secondary); }
.status-tab.status-1 .status-tab-dot { background: var(--color-accent-yellow); }
.status-tab.status-2 .status-tab-dot { background: var(--color-accent-blue); }
.status-tab.status-3 .status-tab-dot { background: var(--color-accent-green); }
.status-count {
  font-family: var(--font-display);
  font-size: 26px;
  font-weight: 600;
  line-height: 1;
  font-variant-numeric: tabular-nums;
  color: var(--color-text-primary);
}
.status-count.is-unknown { color: var(--color-text-muted); }
.status-tab.status-1 .status-count:not(.is-unknown, .is-zero) { color: var(--color-accent-yellow); }
.status-count.is-zero { color: var(--color-text-muted); }
.status-tab.active {
  border-color: color-mix(in srgb, var(--color-brand) 45%, transparent);
  background: var(--color-surface-elevated);
  color: var(--color-text-primary);
  box-shadow: 0 0 0 3px color-mix(in srgb, var(--color-brand) 10%, transparent), var(--shadow-rest);
}
.status-tab.active .status-tab-label { font-weight: 600; }
.status-progress {
  position: absolute;
  right: 16px;
  bottom: 18px;
  display: flex;
  gap: 2px;
  width: 38%;
  max-width: 96px;
  height: 5px;
  border-radius: var(--radius-full);
  overflow: hidden;
}
.status-progress i { min-width: 3px; }
.status-progress .seg-1 { background: var(--color-accent-yellow); }
.status-progress .seg-2 { background: var(--color-accent-blue); }
.status-progress .seg-3 { background: var(--color-accent-green); }
@media (hover: hover) {
  .shortcut-btn:hover:not(.active) { color: var(--color-text-primary); }
  .status-tab:hover:not(.active) { border-color: var(--color-border-hover); background: var(--color-surface-elevated); transform: translateY(-1px); }
}
.status-tab:active { transform: translateY(0) scale(0.99); }

@media (max-width: 767px) {
  .homework-range { grid-template-columns: minmax(0, 1fr) auto; grid-template-areas: "label shortcuts" "help shortcuts" "fields fields" "error error"; gap: 2px 8px; }
  .homework-filter-label { align-self: end; }
  .homework-range-help { align-self: start; justify-self: start; font-size: 11px; }
  .homework-range-fields { margin-top: 8px; height: 40px; }
  .status-tabs { gap: 6px; }
  .status-tab { align-items: center; gap: 5px; padding: 10px 4px 11px; border-radius: 12px; }
  .status-tab-label { gap: 5px; font-size: 11.5px; letter-spacing: 0.02em; }
  .status-tab-dot { width: 6px; height: 6px; }
  .status-count { font-size: 21px; }
  .status-progress { position: static; width: 70%; height: 4px; margin-top: 1px; }
}
@media (max-width: 340px) {
  .homework-range-fields { padding: 0 2px; }
  .homework-range-fields input { padding: 0 4px; font-size: 12.5px; }
  .status-tab-label { font-size: 11px; }
  .status-tab-dot { display: none; }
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
  font-family: var(--font-mono);
  font-size: 10.5px;
  font-weight: 500;
  line-height: 18px;
  text-align: center;
  letter-spacing: 0;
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

.pagination {
  position: relative;
  display: flex;
  align-items: center;
  justify-content: center;
  gap: 6px;
  padding: 4px 0 12px;
}

.page-btn,
.page-number {
  min-width: 34px;
  height: 34px;
  padding: 0 8px;
  border: 1px solid var(--color-border);
  background: var(--color-surface-elevated);
  border-radius: var(--radius-full);
  cursor: pointer;
  display: inline-flex;
  align-items: center;
  justify-content: center;
  color: var(--color-text-secondary);
  font-size: 13px;
  font-weight: 500;
  font-variant-numeric: tabular-nums;
  transition: background-color 0.2s var(--ease-out-quart), border-color 0.2s var(--ease-out-quart), color 0.2s var(--ease-out-quart);
}
.page-btn:focus-visible, .page-number:focus-visible { outline: 2px solid var(--color-brand); outline-offset: 2px; }
.page-btn:disabled { opacity: 0.4; cursor: not-allowed; }
.page-numbers { display: flex; gap: 4px; }
.page-number.active { background: var(--color-brand); color: var(--color-surface-elevated); border-color: var(--color-brand); }
.page-summary { position: absolute; right: 4px; color: var(--color-text-muted); font-size: 12px; }
@media (hover: hover) {
  .page-btn:hover:not(:disabled), .page-number:hover:not(.active) { border-color: var(--color-border-hover); color: var(--color-text-primary); }
}
@media (max-width: 767px) {
  .page-summary { display: none; }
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
