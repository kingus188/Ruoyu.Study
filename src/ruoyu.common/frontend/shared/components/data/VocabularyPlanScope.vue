<template>
  <section class="plan-scope" aria-label="词书与单元">
    <header>
      <h2>词书与单元</h2>
      <button v-if="action" type="button" :disabled="disabled" :aria-expanded="editing" @click="emit('toggle')">{{ action }}</button>
    </header>
    <slot />
  </section>
</template>

<script setup lang="ts">
defineProps<{ action?: string; editing: boolean; disabled?: boolean }>()
const emit = defineEmits<{ toggle: [] }>()
</script>

<style scoped>
.plan-scope {
  min-width: 0;
  padding: clamp(16px, 3vw, 24px);
  border: 1px solid var(--color-border);
  border-top: 3px solid var(--color-brand);
  border-radius: var(--radius-lg);
  background: var(--color-surface-elevated);
  color: var(--color-text-primary);
}
header { display: flex; align-items: center; justify-content: space-between; gap: 12px; }
h2 { margin: 0; font-size: 18px; line-height: 1.4; }
button { min-height: 42px; padding: 6px 14px; border: 1px solid var(--color-border); border-radius: var(--radius-md); background: var(--color-surface-elevated); color: var(--color-text-primary); font: inherit; font-size: 14px; font-weight: 600; cursor: pointer; }
button:hover, button:focus-visible { border-color: var(--color-brand); }
button:disabled { opacity: .55; cursor: default; }
</style>
