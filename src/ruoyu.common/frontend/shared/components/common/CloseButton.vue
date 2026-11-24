<template>
  <button type="button" class="close-btn" :class="variant" aria-label="关闭" @click="$emit('click', $event)">
    <svg width="16" height="16" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.75" stroke-linecap="round" aria-hidden="true">
      <path d="m5 5 14 14M19 5 5 19" />
    </svg>
  </button>
</template>

<script setup lang="ts">
defineProps<{ variant?: 'default' | 'floating' | 'quiet' }>()
defineEmits<{ click: [event: MouseEvent] }>()
</script>

<style scoped>
.close-btn {
  position: absolute;
  top: 2px;
  right: 4px;
  display: inline-grid;
  place-items: center;
  flex: 0 0 auto;
  width: 44px;
  height: 44px;
  padding: 0;
  border: 0;
  border-radius: var(--radius-sm);
  color: var(--dialog-close-color, var(--color-text-secondary));
  background: var(--dialog-close-backdrop, transparent);
  cursor: pointer;
}
.close-btn.quiet { position: static; }
.close-btn.floating { z-index: 10; }
.close-btn:disabled { opacity: .45; cursor: default; }
.close-btn:focus-visible { outline: 2px solid currentColor; outline-offset: -5px; }
@media (hover: hover) {
  .close-btn:hover:enabled { background: var(--dialog-close-backdrop, radial-gradient(circle, color-mix(in srgb, currentColor 10%, transparent) 0 13px, transparent 14px)); }
}
</style>
