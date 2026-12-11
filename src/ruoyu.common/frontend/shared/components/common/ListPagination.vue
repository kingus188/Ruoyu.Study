<template>
  <nav class="list-pagination" :aria-label="label">
    <div class="list-pagination-controls">
      <button type="button" class="list-pagination-button list-pagination-direction" :disabled="currentPage <= 1" aria-label="上一页" @click="selectPage(currentPage - 1)">
        <svg viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.8" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true"><path d="m15 18-6-6 6-6" /></svg>
        <span>上一页</span>
      </button>
      <div class="list-pagination-numbers">
        <button
          v-for="page in visiblePages"
          :key="page"
          type="button"
          class="list-pagination-button list-pagination-number"
          :class="{ active: page === currentPage }"
          :aria-label="`第 ${page} 页`"
          :aria-current="page === currentPage ? 'page' : undefined"
          @click="selectPage(page)"
        >{{ page }}</button>
      </div>
      <button type="button" class="list-pagination-button list-pagination-direction" :disabled="currentPage >= totalPages" aria-label="下一页" @click="selectPage(currentPage + 1)">
        <span>下一页</span>
        <svg viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.8" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true"><path d="m9 18 6-6-6-6" /></svg>
      </button>
    </div>
    <span class="list-pagination-summary">第 {{ currentPage }} / {{ totalPages }} 页<template v-if="totalCount !== undefined"> · 共 {{ totalCount }} {{ countUnit }}</template></span>
  </nav>
</template>

<script setup lang="ts">
import { computed } from 'vue'
import { useMediaQuery } from '../../composables/useMediaQuery'

const props = withDefaults(defineProps<{
  currentPage: number
  totalPages: number
  totalCount?: number
  countUnit?: string
  label?: string
}>(), {
  countUnit: '条',
  label: '分页',
})

const emit = defineEmits<{ change: [page: number] }>()
const compact = useMediaQuery('(max-width: 480px)')
const visiblePages = computed(() => {
  const count = compact.value ? 3 : 5
  const start = Math.max(1, Math.min(props.currentPage - Math.floor(count / 2), props.totalPages - count + 1))
  return Array.from({ length: Math.min(count, props.totalPages) }, (_, index) => start + index)
})

function selectPage(page: number) {
  if (page >= 1 && page <= props.totalPages && page !== props.currentPage) emit('change', page)
}
</script>

<style scoped>
.list-pagination {
  position: relative;
  display: flex;
  flex-wrap: wrap;
  align-items: center;
  justify-content: center;
  gap: 8px;
  padding: 8px 0;
  color: var(--color-text-secondary);
}
.list-pagination-controls,
.list-pagination-numbers {
  display: flex;
  align-items: center;
  gap: 4px;
}
.list-pagination-button {
  display: inline-flex;
  align-items: center;
  justify-content: center;
  gap: 4px;
  min-width: 40px;
  height: 40px;
  padding: 0 10px;
  border: 1px solid transparent;
  border-radius: var(--radius-full);
  background: transparent;
  color: var(--color-text-secondary);
  font: inherit;
  font-size: 13px;
  font-variant-numeric: tabular-nums;
  cursor: pointer;
  transition: color 0.2s var(--ease-out-quart), background-color 0.2s var(--ease-out-quart), border-color 0.2s var(--ease-out-quart);
}
.list-pagination-direction {
  padding-inline: 12px;
  border-color: var(--color-border);
  background: color-mix(in srgb, var(--color-surface-elevated) 65%, transparent);
}
.list-pagination-direction svg {
  width: 15px;
  height: 15px;
  flex: none;
}
.list-pagination-number.active {
  background: color-mix(in srgb, var(--color-brand) 12%, var(--color-surface-elevated));
  color: var(--color-brand);
  font-weight: 600;
  box-shadow: inset 0 0 0 1px color-mix(in srgb, var(--color-brand) 24%, transparent);
}
.list-pagination-button:focus-visible {
  outline: 2px solid var(--color-brand);
  outline-offset: 2px;
}
.list-pagination-button:disabled {
  opacity: 0.38;
  cursor: default;
}
.list-pagination-button:active:not(:disabled) {
  background: var(--color-surface-subtle);
}
.list-pagination-summary {
  color: var(--color-text-muted);
  font-size: 11.5px;
  font-variant-numeric: tabular-nums;
  white-space: nowrap;
}
@media (hover: hover) {
  .list-pagination-button:hover:not(:disabled, .active) {
    border-color: var(--color-border-hover);
    background: var(--color-surface-subtle);
    color: var(--color-text-primary);
  }
  .list-pagination-number.active:hover {
    background: color-mix(in srgb, var(--color-brand) 17%, var(--color-surface-elevated));
  }
}
@media (min-width: 768px) {
  .list-pagination-summary {
    position: absolute;
    right: 4px;
  }
}
@media (max-width: 767px) {
  .list-pagination-summary {
    flex-basis: 100%;
    text-align: center;
  }
}
@media (max-width: 480px) {
  .list-pagination-direction {
    width: 40px;
    padding: 0;
  }
  .list-pagination-direction span {
    position: absolute;
    width: 1px;
    height: 1px;
    overflow: hidden;
    clip: rect(0 0 0 0);
    white-space: nowrap;
  }
}
@media (prefers-reduced-motion: reduce) {
  .list-pagination-button { transition: none; }
}
</style>
