<template>
  <section class="plan-scope" aria-label="教材">
    <header>
      <h2>教材</h2>
      <slot name="status" />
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
.plan-scope { min-width: 0; padding: 20px clamp(16px, 3vw, 24px) 22px; border: 1px solid var(--color-border); border-radius: var(--radius-xl); background: var(--color-surface-elevated); box-shadow: var(--shadow-rest); color: var(--color-text-primary); }
header { display: flex; align-items: center; gap: 10px; min-height: 38px; }
h2 { flex: none; margin: 0; font-family: var(--font-display); font-size: 19px; font-weight: 600; letter-spacing: .04em; line-height: 1.35; }
button { flex: none; min-height: 38px; margin-left: auto; padding: 6px 16px; white-space: nowrap; border: 1px solid var(--color-border); border-radius: var(--radius-full); background: var(--color-surface-elevated); color: var(--color-text-primary); font: inherit; font-size: 13px; font-weight: 600; cursor: pointer; transition: border-color .2s var(--ease-out-quart), color .2s var(--ease-out-quart), transform .15s var(--ease-out-quart); }
button:hover:not(:disabled) { border-color: var(--color-brand); color: var(--color-brand); }
button:active:not(:disabled) { transform: scale(.97); }
button:focus-visible { outline: 2px solid var(--color-brand); outline-offset: 2px; }
button[aria-expanded=true] { color: var(--color-text-secondary); background: transparent; }
button:disabled { opacity: .5; cursor: default; }
@media (max-width: 480px) { h2 { font-size: 17px; } }
@media (max-width: 360px) { header { gap: 6px; } button { padding-inline: 12px; } }
</style>
