<template>
  <svg class="photo-zoom-icon" :class="{ badge }" viewBox="0 0 20 20" fill="none" stroke="currentColor"
    stroke-width="1.6" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true" focusable="false">
    <path v-if="fit" d="M3 7V3h4m6 0h4v4m0 6v4h-4m-6 0H3v-4" />
    <g v-else><circle cx="8" cy="8" r="5" /><path d="m12 12 5 5M5.5 8h5M8 5.5v5" /></g>
  </svg>
</template>

<script setup lang="ts">
defineProps<{ badge?: boolean; fit?: boolean }>()
</script>

<style scoped>
.photo-zoom-icon { display: block; width: 16px; height: 16px; pointer-events: none; }
.photo-zoom-icon.badge {
  position: absolute;
  inset: auto 5px 5px auto;
  box-sizing: border-box;
  width: 22px;
  height: 22px;
  padding: 4px;
  border-radius: 50%;
  color: var(--paper-high);
  background: var(--ink-soft);
}
</style>
