<template>
  <section class="guide-step" :class="{ active }">
    <h2><span class="step-number" aria-hidden="true">{{ step }}</span>{{ title }}</h2>
    <div class="step-body">
      <slot />
      <div class="step-frames" role="group" :aria-label="`「${title}」的图示`">
        <button v-for="item in screens" :key="item.index" type="button" class="ip-chip" :aria-pressed="walkthrough.current.value === item.index" @click="walkthrough.open(item.index)">
          <svg viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.8" stroke-linejoin="round" aria-hidden="true"><rect x="7" y="3" width="10" height="18" rx="2.5"/><path d="M11 18h2" stroke-linecap="round"/></svg>
          图示 {{ item.index + 1 }}
        </button>
      </div>
    </div>
  </section>
</template>

<script setup lang="ts">
import { computed, inject } from 'vue'
import { WALKTHROUGH } from './walkthrough'

const props = defineProps<{ step: number; title: string }>()
const walkthrough = inject(WALKTHROUGH)!
const screens = computed(() => walkthrough.frames.map((frame, index) => ({ index, step: frame.step })).filter(item => item.step === props.step))
const active = computed(() => walkthrough.frames[walkthrough.current.value]?.step === props.step)
</script>

<style scoped>
/* Numbered marks on one line down the page; the step on the phone is the filled one. */
.guide-step { position: relative; padding: 0 0 34px 52px; }
.guide-step::before { content: ""; position: absolute; top: 38px; bottom: 2px; left: 16px; width: 1.5px; background: var(--color-border); }
.guide-step:last-of-type { padding-bottom: 0; }
.guide-step:last-of-type::before { content: none; }
h2 { font-family: var(--font-display); font-size: 21px; font-weight: 600; letter-spacing: 0.02em; line-height: 34px; }
.step-number {
  position: absolute;
  top: 0;
  left: 0;
  display: grid;
  place-items: center;
  width: 34px;
  height: 34px;
  border: 1.5px solid var(--tint-brand-border);
  border-radius: 50%;
  background: var(--color-surface-elevated);
  color: var(--color-brand);
  font: 600 15px/1 var(--font-sans);
  transition: background-color 0.3s var(--ease-out-quart), color 0.3s var(--ease-out-quart), border-color 0.3s var(--ease-out-quart);
}
.active .step-number { border-color: var(--color-brand); background: var(--color-brand); color: var(--color-on-brand); }

.step-body { margin-top: 6px; color: var(--color-text-secondary); font-size: 15px; line-height: 1.8; }
.step-body :slotted(p + p), .step-body :slotted(p + ul), .step-body :slotted(ul + p) { margin-top: 10px; }
.step-body :slotted(ul) { display: grid; gap: 1px; overflow: hidden; margin-bottom: 0; padding: 0; border: 1px solid var(--color-border); border-radius: var(--radius-md); background: var(--color-border-subtle); list-style: none; }
.step-body :slotted(li) { display: grid; grid-template-columns: 5.2em minmax(0, 1fr); gap: 12px; padding: 10px 16px; background: var(--color-surface-elevated); font-size: 14px; line-height: 1.7; }
.step-body :slotted(strong), .step-body :slotted(p) :deep(strong) { color: var(--color-text-primary); font-weight: 600; }
.step-frames { display: flex; flex-wrap: wrap; gap: 8px; margin-top: 14px; }
.step-frames svg { width: 15px; height: 15px; }

@media (max-width: 600px) {
  .guide-step { padding-left: 44px; }
  .guide-step::before { left: 14px; }
  .step-number { width: 30px; height: 30px; top: 2px; font-size: 14px; }
  .guide-step h2 { font-size: 19px; }
  .step-body :slotted(li) { grid-template-columns: 4.6em minmax(0, 1fr); padding: 10px 14px; }
}
@media (prefers-reduced-motion: reduce) { .step-number { transition: none; } }
</style>
