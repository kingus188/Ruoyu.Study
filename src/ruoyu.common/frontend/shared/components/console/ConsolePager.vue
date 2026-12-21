<template>
  <nav v-if="total > 0" class="cx-pager" aria-label="分页">
    <span class="cx-num">第 {{ rangeStart }}–{{ rangeEnd }} {{ unit }}，共 {{ total }} {{ unit }}</span>
    <span v-if="count > 1" class="cx-pager-nav">
      <button type="button" class="cx-btn pager-step" :disabled="disabled || page <= 1" aria-label="上一页" @click="$emit('go', page - 1)">
        <svg width="14" height="14" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2.2" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true"><path d="m15 6-6 6 6 6"/></svg>
      </button>
      <template v-for="(n, i) in pageWindow(page, count)" :key="n || `gap-${i}`">
        <span v-if="n === 0" class="pager-gap" aria-hidden="true">…</span>
        <button
          v-else
          type="button"
          class="pager-num cx-num"
          :class="{ 'is-current': n === page }"
          :aria-current="n === page ? 'page' : undefined"
          :aria-label="`第 ${n} 页`"
          :disabled="disabled"
          @click="n !== page && $emit('go', n)"
        >{{ n }}</button>
      </template>
      <button type="button" class="cx-btn pager-step" :disabled="disabled || page >= count" aria-label="下一页" @click="$emit('go', page + 1)">
        <svg width="14" height="14" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2.2" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true"><path d="m9 6 6 6-6 6"/></svg>
      </button>
    </span>
  </nav>
</template>

<script setup lang="ts">
import { computed } from 'vue'
import { pageWindow } from '@shared/utils/consoleLists'

/** Numbered pages under a console list: "第 21–40 名，共 57 名" and the page buttons. */
const props = defineProps<{ page: number, pageSize: number, shown: number, total: number, unit: string, disabled?: boolean }>()
defineEmits<{ go: [page: number] }>()

const count = computed(() => Math.max(1, Math.ceil(props.total / props.pageSize)))
const rangeStart = computed(() => (props.page - 1) * props.pageSize + 1)
const rangeEnd = computed(() => rangeStart.value + props.shown - 1)
</script>

<style scoped>
.cx-pager-nav {
  gap: 4px;
}

.pager-step {
  width: 30px;
  padding: 0;
}

.pager-num {
  min-width: 30px;
  height: 30px;
  padding: 0 6px;
  border: 1px solid transparent;
  border-radius: var(--radius-sm);
  background: transparent;
  color: var(--color-text-secondary);
  font: inherit;
  font-size: 12.5px;
  cursor: pointer;
  transition: background 0.15s ease, color 0.15s ease;
}

.pager-num:hover:not(:disabled):not(.is-current) {
  background: color-mix(in srgb, var(--ink) 6%, transparent);
  color: var(--color-text-primary);
}

.pager-num.is-current {
  border-color: var(--ink);
  background: var(--ink);
  color: var(--paper-high);
  font-weight: 600;
  cursor: default;
}

.pager-num:focus-visible {
  outline: 2px solid var(--color-brand);
  outline-offset: 2px;
}

.pager-gap {
  min-width: 18px;
  color: var(--color-text-muted);
  text-align: center;
}

@media (max-width: 640px) {
  .cx-pager {
    flex-direction: column;
    gap: 8px;
  }
}
</style>
