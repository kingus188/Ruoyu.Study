<template>
  <div class="homework-list">
    <section class="homework-filters" aria-label="作业筛选">
      <div class="homework-filter-row homework-filter-row--range">
        <span class="homework-filter-label" id="homework-time-label">布置时间</span>
        <div class="homework-range-control" role="group" aria-labelledby="homework-time-label">
          <div class="homework-range-fields">
            <input v-model="startDate" type="date" aria-label="开始日期" :max="localDate()" aria-describedby="homework-range-help homework-range-error" @change="applyDates" />
            <span aria-hidden="true">至</span>
            <input v-model="endDate" type="date" aria-label="结束日期" :max="localDate()" aria-describedby="homework-range-help homework-range-error" @change="applyDates" />
          </div>
          <div class="homework-range-tools">
            <div class="homework-shortcuts" role="group" aria-label="快捷日期范围">
              <button v-for="shortcut in shortcuts" :key="shortcut.days" type="button" class="filter-btn" :class="{ active: isRecent(shortcut.days) }" :aria-pressed="isRecent(shortcut.days)" @click="setRecent(shortcut.days)">{{ shortcut.label }}</button>
            </div>
            <p id="homework-range-help">单次最多查询 90 天</p>
          </div>
          <p v-show="rangeError" id="homework-range-error" class="homework-range-error" role="alert">{{ rangeError }}</p>
        </div>
      </div>
    </section>
    <!-- Status filter bar -->
    <div class="filter-bar" role="group" aria-label="作业状态">
      <button
        v-for="opt in statusFilters"
        :key="opt.value"
        class="filter-btn"
        :class="{ active: selectedStatus === opt.value }"
        :aria-pressed="selectedStatus === opt.value"
        @click="setStatus(opt.value)"
      >
        {{ opt.label }}
        <span v-if="opt.count !== null" class="filter-count">{{ opt.count }}</span>
      </button>
    </div>

    <p v-if="listError" class="homework-error" role="alert">
      <span>{{ listError }}</span>
      <button type="button" class="homework-error-retry" @click="loadList">重试作业</button>
    </p>
    <!-- Content -->
    <Transition name="content-fade" mode="out-in">
      <div v-if="isLoading && !allItems.length" key="loading">
        <SkeletonCard :count="3" />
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
          <div v-if="group.items.length > 0" class="group-header">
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

.homework-filters { display: flex; flex-direction: column; gap: 12px; padding-bottom: 18px; border-bottom: 1px solid var(--color-border); }
.homework-filter-row { display: flex; align-items: flex-start; gap: 16px; min-width: 0; }
.homework-filter-label { flex: 0 0 56px; padding-top: 12px; color: var(--color-text-secondary); font-size: 12px; }
.homework-range-control { min-width: 0; }
.homework-range-fields { display: flex; align-items: center; gap: 4px; width: 340px; max-width: 100%; border: 1px solid var(--color-border-hover); border-radius: var(--radius-sm); background: var(--color-surface-elevated); }
.homework-range-fields:focus-within { border-color: var(--color-brand); }
.homework-range-fields input { flex: 1 1 0; width: 0; min-width: 0; height: 40px; padding: 7px 10px; border: 0; border-radius: var(--radius-sm); background: transparent; color: var(--color-text-primary); color-scheme: light; }
.homework-range-fields > span { color: var(--color-text-tertiary); font-size: 12px; }
.homework-range-tools { display: flex; align-items: center; flex-wrap: wrap; gap: 8px 14px; margin-top: 10px; }
.homework-range-tools p { margin: 0; color: var(--color-text-tertiary); font-size: 11.5px; }
.homework-shortcuts { display: flex; flex-wrap: wrap; gap: 6px; }
.homework-shortcuts .filter-btn { min-height: 34px; font-size: 12px; }
.homework-range-error { margin: 6px 0 0; color: var(--color-accent-red); font-size: 12px; }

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
@media (max-width: 420px) {
  .homework-filter-row--range { display: block; }
  .homework-filter-row--range .homework-filter-label { display: block; padding: 0; margin-bottom: 9px; }
  .homework-range-fields { width: 100%; }
  .homework-range-fields input { padding: 7px; }
  .homework-filter-row { gap: 8px; }
  .homework-filter-label { flex-basis: 48px; font-size: 11px; }
}

.filter-bar {
  display: flex;
  gap: 6px;
  flex-wrap: wrap;
}

.filter-btn {
  display: inline-flex;
  align-items: center;
  gap: 4px;
  padding: 6px 12px;
  border: 1px solid var(--color-border);
  background: var(--color-surface-elevated);
  color: var(--color-text-tertiary);
  border-radius: var(--radius-full);
  font-size: 13px;
  font-weight: 500;
  cursor: pointer;
  transition: all 0.2s var(--ease-out-quart);
}

.filter-btn:hover {
  border-color: var(--color-border-hover);
  color: var(--color-text-secondary);
}

.filter-btn.active {
  background: var(--color-brand);
  color: var(--color-surface-elevated);
  border-color: var(--color-brand);
}

.filter-count {
  font-size: 11px;
  padding: 0 6px;
  background: var(--color-surface-subtle);
  border-radius: var(--radius-full);
  color: var(--color-text-muted);
}

.filter-btn.active .filter-count {
  background: color-mix(in srgb, var(--color-surface-elevated) 20%, transparent);
  color: var(--color-surface-elevated);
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
