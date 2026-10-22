<template>
  <div class="homework-list">
    <!-- Status filter bar -->
    <div class="filter-bar">
      <button
        v-for="opt in statusFilters"
        :key="opt.value"
        class="filter-btn"
        :class="{ active: selectedStatus === opt.value }"
        @click="setStatus(opt.value)"
      >
        {{ opt.label }}
        <span v-if="opt.count !== null" class="filter-count">{{ opt.count }}</span>
      </button>
    </div>

    <p v-if="listError" role="alert">{{ listError }} <button @click="loadList">重试作业</button></p>
    <p v-if="statsError" role="alert">{{ statsError }} <button @click="loadStats">重试进度</button></p>
    <!-- Content -->
    <Transition name="content-fade" mode="out-in">
      <div v-if="isLoading" key="loading">
        <SkeletonCard :count="3" />
      </div>
      <div v-else-if="allItems.length === 0" key="empty">
        <EmptyState
          icon="inbox"
          title="暂无作业"
          description="教师布置的作业会显示在这里"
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
              :plan-stats="item.planId ? planStats[item.planId] : undefined"
              :stats-loading="statsLoading"
              :stats-error="!!statsError"
              :calendar="calendars[item.id]"
              :detail="details[item.id]"
              @click="openDetail(item)"
            />
          </div>
        </div>
      </div>
    </Transition>

    <p v-if="!isLoading && allItems.length > 0" class="homework-note">
      <svg width="14" height="14" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.8" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true"><circle cx="12" cy="12" r="9"/><path d="M12 11v5M12 8h.01"/></svg>
      <span>普通作业每次最多提交 9 张图片，单份作业累计不超过 30 张；打卡任务每天提交一次，只允许当天打卡。</span>
    </p>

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
import { ref, computed, watch } from 'vue'
import type { HomeworkView } from '@/composables/useHomework'
import { useHomeworkList } from '@/composables/useHomeworkList'
import HomeworkCard from './HomeworkCard.vue'
import HomeworkDetail from './HomeworkDetail.vue'
import EmptyState from '@shared/components/data/EmptyState.vue'
import SkeletonCard from '@shared/components/common/SkeletonCard.vue'

const emit = defineEmits<{ (e: 'vocabulary-learning'): void }>()
const { studentId, allItems, planStats, calendars, details, isLoading, statsLoading, listError, statsError, selectedStatus, currentPage, totalPages, loadList, loadStats, setStatus, goToPage } = useHomeworkList()

const showDetail = ref(false)
const detailHomeworkId = ref<string | null>(null)

const statusFilters = computed(() => {
  const pendingCount = allItems.value.filter(i => i.status === 1).length
  const submittedCount = allItems.value.filter(i => i.status === 2).length
  const reviewedCount = allItems.value.filter(i => i.status === 3).length
  return [
    { value: 0, label: '全部', count: allItems.value.length },
    { value: 1, label: '待提交', count: pendingCount },
    { value: 2, label: '已提交', count: submittedCount },
    { value: 3, label: '已批阅', count: reviewedCount },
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
  if (item.homeworkType === 'VocabularyPlan') { emit('vocabulary-learning'); return }
  detailHomeworkId.value = item.id
  showDetail.value = true
}

const closeDetail = () => {
  showDetail.value = false
  detailHomeworkId.value = null
}

watch(studentId, closeDetail, { flush: 'sync' })

// Expose refresh for parent components
defineExpose({
  refresh: loadList,
})
</script>

<style scoped>
.homework-list {
  display: flex;
  flex-direction: column;
  gap: 16px;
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

.homework-note {
  display: flex;
  gap: 8px;
  margin: 0;
  padding: 11px 13px;
  border: 1px solid var(--color-border);
  border-radius: var(--radius-sm);
  background: color-mix(in srgb, var(--color-surface-subtle) 60%, transparent);
  font-size: 12.5px;
  line-height: 1.65;
  color: var(--color-text-tertiary);
}

.homework-note svg {
  flex: none;
  margin-top: 3px;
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
