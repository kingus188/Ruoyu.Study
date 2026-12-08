<template>
  <section class="plan-count" aria-label="每日学习量">
    <div class="count-heading">
      <div><h2>每日学习量</h2><p v-if="!editing">每天 <strong>{{ value * 2 }}</strong> 词 · 新词 {{ value }} 个，复习 {{ value }} 个</p></div>
      <button type="button" :disabled="disabled || (!editing && minimum === 200)" :aria-expanded="editing" @click="toggle">
        {{ editing ? '取消调整' : restricted ? '提高词数' : '调整词数' }}
      </button>
    </div>
    <form v-if="editing" @submit.prevent="submit">
      <p v-if="note">{{ note }}</p>
      <label>每日总词数
        <input v-model.number="draft" aria-label="每日总词数" type="number" inputmode="numeric" :min="minimum * 2" max="400" step="2" required :disabled="disabled" />
      </label>
      <p v-if="valid">新词 {{ draft / 2 }} 个，复习 {{ draft / 2 }} 个</p>
      <p v-else>请输入 {{ minimum * 2 }}–400 之间的偶数。</p>
      <div class="choices"><button v-for="count in [10, 20, 30, 50]" :key="count" type="button" :aria-pressed="count === draft"
        :disabled="disabled || count < minimum * 2" @click="draft = count">{{ count }}</button></div>
      <button class="save" :disabled="disabled || !valid || draft === value * 2">{{ persisted ? '保存词数' : '确定词数' }}</button>
    </form>
    <p v-else-if="minimum === 200">已达到每天 400 词的上限。</p>
  </section>
</template>
<script setup lang="ts">
import { computed, ref } from 'vue'
const props = withDefaults(defineProps<{
  value: number; minimum?: number; disabled?: boolean; restricted?: boolean; persisted: boolean; note?: string
  save: (count: number) => Promise<boolean> | boolean
}>(), { minimum: 1 })
const emit = defineEmits<{ editing: [open: boolean] }>()
const editing = ref(false)
const draft = ref(props.value * 2)
const valid = computed(() => Number.isInteger(draft.value) && draft.value % 2 === 0 && draft.value >= props.minimum * 2 && draft.value <= 400)
function toggle() {
  draft.value = props.value * 2
  editing.value = !editing.value
  emit('editing', editing.value)
}
async function submit() {
  if (!props.disabled && valid.value && draft.value !== props.value * 2 && await props.save(draft.value / 2)) {
    editing.value = false
    emit('editing', false)
  }
}
</script>
<style scoped>
.plan-count { min-width: 0; padding: clamp(16px, 3vw, 22px); border: 1px solid var(--color-border); border-radius: var(--radius-xl); background: var(--color-surface-elevated); box-shadow: var(--shadow-rest); color: var(--color-text-primary); }
.count-heading { position: relative; display: flex; align-items: center; gap: 14px; }
.count-heading::before { content: ''; flex: none; width: 44px; height: 44px; border-radius: 14px; background: color-mix(in srgb, var(--color-brand) 10%, var(--paper-high)); box-shadow: inset 0 0 0 1px color-mix(in srgb, var(--color-brand) 16%, transparent); }
.count-heading::after { content: ''; position: absolute; left: 11px; top: 50%; width: 22px; height: 22px; margin-top: -11px; background: var(--color-brand); pointer-events: none;
  -webkit-mask: url("data:image/svg+xml,%3Csvg xmlns='http://www.w3.org/2000/svg' viewBox='0 0 24 24' fill='none' stroke='black' stroke-width='1.7' stroke-linecap='round' stroke-linejoin='round'%3E%3Crect x='3.5' y='5' width='17' height='15' rx='3'/%3E%3Cpath d='M8 3v4M16 3v4M3.5 10h17M8 14h3M8 17h6'/%3E%3C/svg%3E") center / contain no-repeat;
  mask: url("data:image/svg+xml,%3Csvg xmlns='http://www.w3.org/2000/svg' viewBox='0 0 24 24' fill='none' stroke='black' stroke-width='1.7' stroke-linecap='round' stroke-linejoin='round'%3E%3Crect x='3.5' y='5' width='17' height='15' rx='3'/%3E%3Cpath d='M8 3v4M16 3v4M3.5 10h17M8 14h3M8 17h6'/%3E%3C/svg%3E") center / contain no-repeat; }
.count-heading > div { flex: 1; min-width: 0; }
h2 { margin: 0; font-family: var(--font-display); font-size: 19px; font-weight: 600; letter-spacing: .04em; line-height: 1.35; }
p { margin: 4px 0 0; color: var(--color-text-secondary); font-size: 13px; line-height: 1.6; }
strong { font-family: var(--font-display); font-size: 22px; font-weight: 600; line-height: 1; color: var(--color-brand); font-variant-numeric: tabular-nums; }
button, input { font: inherit; color: inherit; }
button { flex: none; min-height: 38px; padding: 6px 16px; white-space: nowrap; font-size: 13px; font-weight: 600; border: 1px solid var(--color-border); border-radius: var(--radius-full); background: var(--color-surface-elevated); cursor: pointer; transition: border-color .2s var(--ease-out-quart), background-color .2s var(--ease-out-quart), color .2s var(--ease-out-quart), transform .15s var(--ease-out-quart); }
button:hover:not(:disabled) { border-color: var(--color-brand); color: var(--color-brand); }
button:active:not(:disabled) { transform: scale(.97); }
button:focus-visible, input:focus-visible { outline: 2px solid var(--color-brand); outline-offset: 2px; }
button:disabled { opacity: .5; cursor: default; }
form { display: grid; gap: 14px; margin-top: 16px; padding: 16px; border-radius: var(--radius-lg); background: var(--color-surface-subtle); animation: open .25s var(--ease-out-quart); }
form > p:first-child { margin: 0; font-size: 12px; color: var(--color-text-tertiary); }
label { display: flex; align-items: center; gap: 12px; font-size: 13px; color: var(--color-text-secondary); }
input { width: 5.5em; min-height: 44px; padding: 6px 12px; text-align: center; font-family: var(--font-display); font-size: 22px; font-weight: 600; font-variant-numeric: tabular-nums; border: 1px solid var(--color-border-hover); border-radius: var(--radius-md); background: var(--paper-high); }
label + p { margin: -6px 0 0; font-size: 12px; }
.choices { display: flex; flex-wrap: wrap; gap: 6px; }
.choices button { min-width: 56px; min-height: 36px; padding: 4px 14px; font-variant-numeric: tabular-nums; background: var(--paper-high); }
.choices button[aria-pressed=true] { color: var(--paper-high); border-color: var(--color-brand); background: var(--color-brand); }
.save { min-height: 44px; border-radius: var(--radius-md); font-size: 14px; color: var(--paper-high); border-color: var(--color-brand); background: var(--color-brand); }
.save:hover:not(:disabled) { color: var(--paper-high); background: var(--color-brand-light); }
form + p, .count-heading + p { margin-top: 12px; font-size: 12px; color: var(--color-text-tertiary); }
@keyframes open { from { opacity: 0; transform: translateY(-4px); } }
@media (max-width: 480px) { .count-heading { gap: 12px; } .count-heading::before { width: 40px; height: 40px; border-radius: 12px; } .count-heading::after { left: 9px; } h2 { font-size: 17px; } }
@media (max-width: 360px) { .count-heading::before, .count-heading::after { display: none; } }
@media (prefers-reduced-motion: reduce) { form { animation: none; } }
</style>
