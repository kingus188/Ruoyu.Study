<template>
  <button class="close-btn" :class="variant" @click="$emit('click')">
    <svg width="16" height="16" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2">
      <line x1="18" y1="6" x2="6" y2="18"/>
      <line x1="6" y1="6" x2="18" y2="18"/>
    </svg>
  </button>
</template>

<script setup lang="ts">
defineProps<{
  variant?: 'default' | 'floating'
}>()

defineEmits<{
  click: []
}>()
</script>

<style scoped>
.close-btn {
  position: relative;
  top: auto;
  right: auto;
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
  flex-shrink: 0;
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
  background: rgba(255, 255, 255, 0.9);
  backdrop-filter: blur(12px);
  box-shadow: 0 2px 8px rgba(0, 0, 0, 0.08);
  z-index: 10;
}

.close-btn.floating:hover {
  background: #ffffff;
  transform: scale(1.05);
}
</style>
