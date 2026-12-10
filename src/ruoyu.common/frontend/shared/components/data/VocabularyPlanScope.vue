<template>
  <section class="plan-scope" aria-label="教材">
    <header>
      <h2>教材</h2>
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
.plan-scope { min-width: 0; padding: clamp(16px, 3vw, 22px); border: 1px solid var(--color-border); border-radius: var(--radius-xl); background: var(--color-surface-elevated); box-shadow: var(--shadow-rest); color: var(--color-text-primary); }
header { position: relative; display: flex; align-items: center; gap: 14px; }
header::before { content: ''; flex: none; width: 44px; height: 44px; border-radius: 14px; background: color-mix(in srgb, var(--color-brand) 10%, var(--paper-high)); box-shadow: inset 0 0 0 1px color-mix(in srgb, var(--color-brand) 16%, transparent); }
header::after { content: ''; position: absolute; left: 11px; top: 50%; width: 22px; height: 22px; margin-top: -11px; background: var(--color-brand); pointer-events: none;
  -webkit-mask: url("data:image/svg+xml,%3Csvg xmlns='http://www.w3.org/2000/svg' viewBox='0 0 24 24' fill='none' stroke='black' stroke-width='1.7' stroke-linecap='round' stroke-linejoin='round'%3E%3Cpath d='M4 5.5A2.5 2.5 0 0 1 6.5 3H20v17H6.5A2.5 2.5 0 0 1 4 17.5z'/%3E%3Cpath d='M4 17.5A2.5 2.5 0 0 1 6.5 15H20M8 7h8M8 10h5'/%3E%3C/svg%3E") center / contain no-repeat;
  mask: url("data:image/svg+xml,%3Csvg xmlns='http://www.w3.org/2000/svg' viewBox='0 0 24 24' fill='none' stroke='black' stroke-width='1.7' stroke-linecap='round' stroke-linejoin='round'%3E%3Cpath d='M4 5.5A2.5 2.5 0 0 1 6.5 3H20v17H6.5A2.5 2.5 0 0 1 4 17.5z'/%3E%3Cpath d='M4 17.5A2.5 2.5 0 0 1 6.5 15H20M8 7h8M8 10h5'/%3E%3C/svg%3E") center / contain no-repeat; }
h2 { flex: 1; min-width: 0; margin: 0; font-family: var(--font-display); font-size: 19px; font-weight: 600; letter-spacing: .04em; line-height: 1.35; }
button { flex: none; min-height: 38px; padding: 6px 16px; white-space: nowrap; border: 1px solid var(--color-border); border-radius: var(--radius-full); background: var(--color-surface-elevated); color: var(--color-text-primary); font: inherit; font-size: 13px; font-weight: 600; cursor: pointer; transition: border-color .2s var(--ease-out-quart), color .2s var(--ease-out-quart), transform .15s var(--ease-out-quart); }
button:hover:not(:disabled) { border-color: var(--color-brand); color: var(--color-brand); }
button:active:not(:disabled) { transform: scale(.97); }
button:focus-visible { outline: 2px solid var(--color-brand); outline-offset: 2px; }
button[aria-expanded=true] { color: var(--color-text-secondary); background: var(--color-surface-subtle); }
button:disabled { opacity: .55; cursor: default; }
@media (max-width: 480px) { header { gap: 12px; } header::before { width: 40px; height: 40px; border-radius: 12px; } header::after { left: 9px; } h2 { font-size: 17px; } }
@media (max-width: 360px) { header::before, header::after { display: none; } }
</style>
