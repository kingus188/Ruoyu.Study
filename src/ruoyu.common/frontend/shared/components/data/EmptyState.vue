<template>
  <div class="empty-state">
    <div class="empty-icon-wrapper" aria-hidden="true">
      <svg v-if="icon === 'upload'" class="empty-icon" viewBox="0 0 24 24" fill="none" stroke-width="1.6">
        <path d="M21 15v4a2 2 0 0 1-2 2H5a2 2 0 0 1-2-2v-4"/>
        <polyline points="17 8 12 3 7 8"/>
        <line x1="12" y1="3" x2="12" y2="15"/>
      </svg>
      <svg v-else-if="icon === 'search'" class="empty-icon" viewBox="0 0 24 24" fill="none" stroke-width="1.6">
        <circle cx="11" cy="11" r="7"/>
        <line x1="20" y1="20" x2="16" y2="16"/>
      </svg>
      <svg v-else class="empty-icon" viewBox="0 0 24 24" fill="none" stroke-width="1.6">
        <polyline points="22 12 16 12 14 15 10 15 8 12 2 12"/>
        <path d="M5.45 5.11L2 12v6a2 2 0 0 0 2 2h16a2 2 0 0 0 2-2v-6l-3.45-6.89A2 2 0 0 0 16.76 4H7.24a2 2 0 0 0-1.79 1.11z"/>
      </svg>
    </div>
    <p class="empty-title">{{ title }}</p>
    <p v-if="description" class="empty-desc">{{ description }}</p>
    <button v-if="actionText" type="button" class="empty-action-btn" @click="$emit('action')">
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
/* A quiet dashed slip, the same empty language as the upload records and the exam archive:
   it marks where the cards will appear instead of floating a grey disc in the middle of the page. */
.empty-state {
  display: flex;
  flex-direction: column;
  align-items: center;
  justify-content: center;
  padding: 44px 24px 46px;
  border: 1px dashed var(--color-border);
  border-radius: var(--radius-lg);
  background: color-mix(in srgb, var(--color-surface-elevated) 60%, transparent);
  text-align: center;
  animation: emptyRise 0.45s var(--ease-out-quart) both;
}

.empty-icon-wrapper {
  display: grid;
  place-items: center;
  width: 52px;
  height: 52px;
  margin-bottom: 14px;
  border-radius: 50%;
  background: color-mix(in srgb, var(--color-brand) 7%, var(--color-surface-elevated));
  box-shadow:
    0 0 0 1px color-mix(in srgb, var(--color-brand) 12%, transparent),
    0 0 0 6px color-mix(in srgb, var(--color-brand) 4%, transparent);
  color: color-mix(in srgb, var(--color-brand) 72%, var(--color-text-tertiary));
}

.empty-icon {
  width: 24px;
  height: 24px;
  stroke: currentColor;
  stroke-linecap: round;
  stroke-linejoin: round;
}

.empty-title {
  font-family: var(--font-display);
  font-size: 16px;
  font-weight: 600;
  letter-spacing: 0.03em;
  line-height: 1.4;
  color: var(--color-text-primary);
}

.empty-desc {
  max-width: 300px;
  margin-top: 6px;
  font-size: 13px;
  line-height: 1.65;
  color: var(--color-text-tertiary);
}

.empty-action-btn {
  min-height: 36px;
  margin-top: 18px;
  padding: 0 18px;
  border: 0;
  border-radius: var(--radius-full);
  background: var(--color-brand);
  color: var(--paper-high);
  font-size: 13px;
  font-weight: 600;
  cursor: pointer;
  transition: background-color 0.2s var(--ease-out-quart), transform 0.2s var(--ease-out-quart), box-shadow 0.2s var(--ease-out-quart);
}

.empty-action-btn:focus-visible {
  outline: 2px solid var(--color-brand);
  outline-offset: 2px;
}

@media (hover: hover) {
  .empty-action-btn:hover {
    background: var(--color-brand-light);
    transform: translateY(-1px);
    box-shadow: 0 6px 14px -6px color-mix(in srgb, var(--color-brand) 45%, transparent);
  }
}

.empty-action-btn:active { transform: translateY(0); }

@keyframes emptyRise {
  from { opacity: 0; transform: translateY(4px); }
  to { opacity: 1; transform: none; }
}

@media (max-width: 480px) {
  .empty-state { padding: 34px 18px 36px; }
  .empty-icon-wrapper { width: 46px; height: 46px; margin-bottom: 12px; }
  .empty-icon { width: 22px; height: 22px; }
  .empty-title { font-size: 15px; }
}

@media (prefers-reduced-motion: reduce) {
  .empty-state { animation: none; }
  .empty-action-btn { transition: none; }
}
</style>
