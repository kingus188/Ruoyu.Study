<template>
  <div class="empty-state" :class="{ 'is-compact': compact, 'is-plain': plain }">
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
      <svg v-else-if="icon === 'paper'" class="empty-icon" viewBox="0 0 24 24" fill="none" stroke-width="1.6">
        <path d="M14 3H7a2 2 0 0 0-2 2v14a2 2 0 0 0 2 2h10a2 2 0 0 0 2-2V8z"/>
        <path d="M14 3v5h5M9 13h6M9 17h4"/>
      </svg>
      <svg v-else-if="icon === 'book'" class="empty-icon" viewBox="0 0 24 24" fill="none" stroke-width="1.6">
        <path d="M12 6.5C10 5 7 4.5 3 5v13c4-.5 7 0 9 1.5 2-1.5 5-2 9-1.5V5c-4-.5-7 0-9 1.5zM12 6.5v13"/>
      </svg>
      <svg v-else-if="icon === 'chart'" class="empty-icon" viewBox="0 0 24 24" fill="none" stroke-width="1.6">
        <path d="M4 20V10m6 10V4m6 16v-7m4 7H2"/>
      </svg>
      <svg v-else-if="icon === 'people'" class="empty-icon" viewBox="0 0 24 24" fill="none" stroke-width="1.6">
        <circle cx="9" cy="8" r="3.5"/>
        <path d="M2.5 20a6.5 6.5 0 0 1 13 0M16 4.5a3.5 3.5 0 0 1 0 7M18 14.5a6.5 6.5 0 0 1 3.5 5.5"/>
      </svg>
      <svg v-else-if="icon === 'calendar'" class="empty-icon" viewBox="0 0 24 24" fill="none" stroke-width="1.6">
        <rect x="3.5" y="5" width="17" height="15.5" rx="2.5"/>
        <path d="M3.5 10h17M8 3v4M16 3v4"/>
      </svg>
      <svg v-else-if="icon === 'check'" class="empty-icon" viewBox="0 0 24 24" fill="none" stroke-width="1.8">
        <path d="M19 7 10 16.5 5 12"/>
      </svg>
      <svg v-else class="empty-icon" viewBox="0 0 24 24" fill="none" stroke-width="1.6">
        <polyline points="22 12 16 12 14 15 10 15 8 12 2 12"/>
        <path d="M5.45 5.11L2 12v6a2 2 0 0 0 2 2h16a2 2 0 0 0 2-2v-6l-3.45-6.89A2 2 0 0 0 16.76 4H7.24a2 2 0 0 0-1.79 1.11z"/>
      </svg>
    </div>
    <div class="empty-copy">
      <p class="empty-title">{{ title }}</p>
      <p v-if="description" class="empty-desc">{{ description }}</p>
    </div>
    <button v-if="actionText" type="button" class="empty-action-btn" @click="$emit('action')">
      {{ actionText }}
    </button>
  </div>
</template>

<script setup lang="ts">
defineProps<{
  icon?: 'inbox' | 'upload' | 'search' | 'paper' | 'book' | 'chart' | 'people' | 'calendar' | 'check'
  title: string
  description?: string
  actionText?: string
  /** One row instead of a tall slip, for a small section that has other content below it. */
  compact?: boolean
  /** No dashed slip, for a list that already sits inside a card. */
  plain?: boolean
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

.empty-copy { display: grid; justify-items: center; gap: 6px; }

.empty-title {
  margin: 0;
  font-family: var(--font-display);
  font-size: 16px;
  font-weight: 600;
  letter-spacing: 0.03em;
  line-height: 1.4;
  color: var(--color-text-primary);
}

.empty-desc {
  max-width: 300px;
  margin: 0;
  font-size: 13px;
  text-wrap: pretty;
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

.empty-state.is-plain { border-color: transparent; background: none; }

/* The compact slip reads as one list row: icon, words, then the action at the end. */
.empty-state.is-compact {
  flex-direction: row;
  justify-content: flex-start;
  gap: 12px;
  min-height: 60px;
  padding: 11px 16px;
  text-align: left;
}
.is-compact .empty-icon-wrapper { flex: none; width: 34px; height: 34px; margin: 0; box-shadow: 0 0 0 1px color-mix(in srgb, var(--color-brand) 12%, transparent); }
.is-compact .empty-icon { width: 17px; height: 17px; }
.is-compact .empty-copy { flex: 1; min-width: 0; justify-items: start; gap: 1px; }
.is-compact .empty-title { font-family: var(--font-sans); font-size: 13.5px; font-weight: 500; letter-spacing: 0; line-height: 1.55; color: var(--color-text-secondary); }
.is-compact .empty-desc { max-width: none; font-size: 12.5px; line-height: 1.55; }
.is-compact .empty-action-btn { flex: none; margin: 0; }

@media (max-width: 480px) {
  .empty-state:not(.is-compact) { padding: 34px 18px 36px; }
  .empty-state:not(.is-compact) .empty-icon-wrapper { width: 46px; height: 46px; margin-bottom: 12px; }
  .empty-state:not(.is-compact) .empty-icon { width: 22px; height: 22px; }
  .empty-state:not(.is-compact) .empty-title { font-size: 15px; }
}

@media (prefers-reduced-motion: reduce) {
  .empty-action-btn { transition: none; }
}
</style>
