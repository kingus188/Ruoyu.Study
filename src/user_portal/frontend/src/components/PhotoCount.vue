<template>
  <span class="photo-count" role="img" :aria-label="`已选 ${count} 张，单次最多 ${limit} 张`">
    <span class="photo-count-text"><b>{{ count }}</b> / {{ limit }} 张</span>
    <span class="photo-count-meter"><i :style="{ width: `${limit ? Math.min(100, count / limit * 100) : 0}%` }"></i></span>
  </span>
</template>

<script setup lang="ts">
defineProps<{ count: number; limit: number }>()
</script>

<style scoped>
.photo-count { flex: none; display: grid; justify-items: end; gap: 6px; padding-top: 3px; }
.photo-count-text { font-size: 12px; line-height: 1; color: var(--color-text-muted); font-variant-numeric: tabular-nums; }
.photo-count-text b { font-size: 16px; font-weight: 600; color: var(--color-brand); }
.photo-count-meter { width: 76px; height: 4px; overflow: hidden; border-radius: 999px; background: color-mix(in srgb, var(--color-text-primary) 9%, transparent); }
.photo-count-meter i { display: block; height: 100%; border-radius: inherit; background: var(--color-brand); transition: width 0.3s var(--ease-out-quart); }
@media (prefers-reduced-motion: reduce) { .photo-count-meter i { transition: none; } }
</style>
