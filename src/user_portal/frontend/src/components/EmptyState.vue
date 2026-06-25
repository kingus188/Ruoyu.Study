<template>
  <div class="empty-state">
    <div class="empty-icon-wrapper">
      <svg v-if="icon === 'upload'" class="empty-icon" viewBox="0 0 24 24" fill="none" stroke-width="1.5">
        <path d="M21 15v4a2 2 0 0 1-2 2H5a2 2 0 0 1-2-2v-4"/>
        <polyline points="17 8 12 3 7 8"/>
        <line x1="12" y1="3" x2="12" y2="15"/>
      </svg>
      <svg v-else-if="icon === 'search'" class="empty-icon" viewBox="0 0 24 24" fill="none" stroke-width="1.5">
        <circle cx="11" cy="11" r="8"/>
        <line x1="21" y1="21" x2="16.65" y2="16.65"/>
      </svg>
      <svg v-else class="empty-icon" viewBox="0 0 24 24" fill="none" stroke-width="1.5">
        <polyline points="22 12 16 12 14 15 10 15 8 12 2 12"/>
        <path d="M5.45 5.11L2 12v6a2 2 0 0 0 2 2h16a2 2 0 0 0 2-2v-6l-3.45-6.89A2 2 0 0 0 16.76 4H7.24a2 2 0 0 0-1.79 1.11z"/>
      </svg>
    </div>
    <p class="empty-title">{{ title }}</p>
    <p v-if="description" class="empty-desc">{{ description }}</p>
    <button v-if="actionText" class="empty-action-btn" @click="$emit('action')">
      {{ actionText }}
    </button>
  </div>
</template>

<script setup lang="ts">
defineProps<{
  icon?: 'inbox' | 'upload' | 'search'
  title: string
  description?: string
  actionText?: string
}>()

defineEmits<{
  action: []
}>()
</script>

<style scoped>
.empty-state {
  display: flex;
  flex-direction: column;
  align-items: center;
  justify-content: center;
  padding: 64px 20px;
  gap: 16px;
}

.empty-icon-wrapper {
  width: 80px;
  height: 80px;
  border-radius: 50%;
  background: var(--color-surface-subtle);
  display: flex;
  align-items: center;
  justify-content: center;
}

.empty-icon {
  width: 40px;
  height: 40px;
  stroke: var(--color-border-hover);
  stroke-linecap: round;
  stroke-linejoin: round;
}

.empty-title {
  font-size: 15px;
  color: var(--color-text-tertiary);
  font-weight: 500;
}

.empty-desc {
  font-size: 13px;
  color: var(--color-text-muted);
  text-align: center;
  max-width: 280px;
  line-height: 1.6;
}

.empty-action-btn {
  margin-top: 8px;
  padding: 10px 24px;
  background: var(--color-brand);
  color: var(--color-surface-elevated);
  border: none;
  border-radius: var(--radius-md);
  font-size: 14px;
  font-weight: 500;
  cursor: pointer;
  transition: all 0.2s var(--ease-out-quart);
}

.empty-action-btn:hover {
  background: var(--color-brand-light);
  transform: translateY(-1px);
  box-shadow: 0 4px 12px color-mix(in srgb, var(--color-brand) 15%, transparent);
}

.empty-action-btn:active {
  transform: translateY(0);
}
</style>
