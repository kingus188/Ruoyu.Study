<template>
  <button :type="variant === 'quiet' ? 'button' : undefined" class="close-btn" :class="variant" @click="$emit('click')">
    <svg width="16" height="16" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2">
      <line x1="18" y1="6" x2="6" y2="18"/>
      <line x1="6" y1="6" x2="18" y2="18"/>
    </svg>
  </button>
</template>

<script setup lang="ts">
defineProps<{
  variant?: 'default' | 'floating' | 'quiet'
}>()

defineEmits<{
  click: []
}>()
</script>

<style scoped>
.close-btn {
  position: absolute;
  top: 4px;
  right: 4px;
  width: 32px;
  height: 32px;
  border: none;
  background: var(--color-surface-subtle);
  border-radius: 50%;
  cursor: pointer;
  display: flex;
  align-items: center;
  justify-content: center;
  transition: all 0.3s var(--ease-out-expo);
  color: var(--color-text-tertiary);
}

.close-btn:active {
  transform: scale(0.9);
  background: var(--color-border);
}

@media (hover: hover) and (pointer: fine) {
  .close-btn:hover {
    background: var(--color-border);
    transform: rotate(90deg) scale(1.1);
    color: var(--color-text-secondary);
  }
}

.close-btn.floating {
  background: color-mix(in srgb, var(--color-surface-elevated) 90%, transparent);
  backdrop-filter: blur(12px);
  box-shadow: 0 2px 8px color-mix(in srgb, var(--color-text-primary) 8%, transparent);
  z-index: 10;
}

.close-btn.floating:hover {
  background: var(--color-surface-elevated);
  transform: scale(1.05);
}
.close-btn.quiet {
  position: static;
  flex: 0 0 44px;
  width: 44px;
  height: 44px;
  padding: 0;
  border: 0;
  background: transparent;
  box-shadow: none;
  color: var(--color-text-secondary);
  transform: none;
}
.close-btn.quiet svg { width: 16px; height: 16px; stroke-width: 1.75; }
.close-btn.quiet:focus-visible { outline: 2px solid var(--color-brand); outline-offset: -5px; }
@media (hover: hover) {
  .close-btn.quiet:hover { background: radial-gradient(circle, var(--color-surface-subtle) 0 12px, transparent 13px); }
}
</style>
