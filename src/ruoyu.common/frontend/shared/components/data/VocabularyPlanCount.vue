<template>
  <section class="plan-count" aria-label="每日学习量">
    <header>
      <h2>每日学习量</h2>
      <button type="button" class="toggle" :disabled="disabled || (!editing && minimum === 200)" :aria-expanded="editing" @click="toggle">
        {{ editing ? '取消调整' : restricted ? '提高词数' : '调整词数' }}
      </button>
    </header>
    <component :is="editing ? 'form' : 'div'" class="body" @submit.prevent="submit">
      <div v-if="editing" class="stepper">
        <button type="button" aria-label="减少词数" :disabled="disabled || amount <= minimum * 2" @click="step(-1)"><svg viewBox="0 0 24 24" aria-hidden="true"><path d="M6 12h12" /></svg></button>
        <label><input v-model.number="draft" aria-label="每日总词数" type="number" inputmode="numeric" :min="minimum * 2" max="400" step="2" required :disabled="disabled" :aria-invalid="!valid" /><span>词 / 天</span></label>
        <button type="button" aria-label="增加词数" :disabled="disabled || amount >= 400" @click="step(1)"><svg viewBox="0 0 24 24" aria-hidden="true"><path d="M6 12h12M12 6v12" /></svg></button>
      </div>
      <p v-else class="total"><span class="lead">每天</span><strong>{{ value * 2 }}</strong><span>词</span></p>
      <div v-if="editing" class="choices" role="group" aria-label="常用词数"><button v-for="count in choices" :key="count" type="button" :aria-pressed="count === draft"
        :disabled="disabled" @click="draft = count">{{ count }}</button></div>
      <p v-if="editing && !valid" class="invalid" role="alert">请输入 {{ minimum * 2 }}–400 之间的偶数。</p>
      <div v-else class="split">
        <span class="bar" aria-hidden="true"><i></i><i></i></span>
        <p><span>新词 <b>{{ shown / 2 }}</b> 个</span><span>复习 <b>{{ shown / 2 }}</b> 个</span></p>
      </div>
      <p v-if="days && (!editing || valid)" class="pace">按这个量，词书约 <b>{{ days }}</b> 天学完一遍。</p>
      <p v-if="note" class="note">{{ note }}</p>
      <p v-if="!editing && minimum === 200" class="note">已达到每天 400 词的上限。</p>
      <button v-if="editing" class="save" :disabled="disabled || !valid || draft === value * 2">{{ persisted ? '保存词数' : '确定词数' }}</button>
    </component>
  </section>
</template>
<script setup lang="ts">
import { computed, ref } from 'vue'
const props = withDefaults(defineProps<{
  value: number; minimum?: number; disabled?: boolean; restricted?: boolean; persisted: boolean; note?: string
  /** Words in the plan's books. When given, the card estimates how many days one pass takes. */
  words?: number
  save: (count: number) => Promise<boolean> | boolean
}>(), { minimum: 1 })
const emit = defineEmits<{ editing: [open: boolean] }>()
const editing = ref(false)
const draft = ref(props.value * 2)
const valid = computed(() => Number.isInteger(draft.value) && draft.value % 2 === 0 && draft.value >= props.minimum * 2 && draft.value <= 400)
// The stepper works from the saved total while the field is empty or not a number.
const amount = computed(() => Number.isFinite(draft.value) ? draft.value : props.value * 2)
const shown = computed(() => editing.value ? draft.value : props.value * 2)
const days = computed(() => props.words && props.words > 0 && shown.value > 0 ? Math.ceil(props.words / (shown.value / 2)) : 0)
// A plan with a minimum offers amounts it can use instead of a row of disabled ones.
const choices = computed(() => [10, 20, 30, 40, 50, 60, 80, 100, 150, 200, 250, 300, 350, 400].filter(count => count >= props.minimum * 2).slice(0, 5))
function toggle() {
  draft.value = props.value * 2
  editing.value = !editing.value
  emit('editing', editing.value)
}
/** Moves to the next multiple of ten, inside the allowed range. */
function step(direction: 1 | -1) {
  const next = direction > 0 ? Math.floor(amount.value / 10) * 10 + 10 : Math.ceil(amount.value / 10) * 10 - 10
  draft.value = Math.min(400, Math.max(props.minimum * 2, next))
}
async function submit() {
  if (!props.disabled && valid.value && draft.value !== props.value * 2 && await props.save(draft.value / 2)) {
    editing.value = false
    emit('editing', false)
  }
}
</script>
<style scoped>
.plan-count { container-type: inline-size; min-width: 0; padding: 20px clamp(16px, 3vw, 24px) 22px; border: 1px solid var(--color-border); border-radius: var(--radius-xl); background: var(--color-surface-elevated); box-shadow: var(--shadow-rest); color: var(--color-text-primary); }
header { display: flex; align-items: center; justify-content: space-between; gap: 10px; min-height: 38px; }
h2 { margin: 0; font-family: var(--font-display); font-size: 19px; font-weight: 600; letter-spacing: .04em; line-height: 1.35; }
p { margin: 0; color: var(--color-text-secondary); font-size: 13px; line-height: 1.6; }
b { font-weight: 600; color: var(--color-text-primary); font-variant-numeric: tabular-nums; }
.body { display: grid; gap: 14px; margin-top: 14px; }
.total { display: flex; align-items: baseline; gap: 8px; font-size: 14px; }
.total strong { font-family: var(--font-display); font-size: 52px; font-weight: 600; line-height: 1; letter-spacing: -.01em; color: var(--color-brand); font-variant-numeric: tabular-nums; }

/* Half new words, half review: the bar and its two captions share the same halves. */
.split { display: grid; gap: 8px; min-width: 0; }
.bar { display: grid; grid-template-columns: 1fr 1fr; gap: 3px; height: 8px; }
.bar i { border-radius: var(--radius-full) 2px 2px var(--radius-full); background: var(--color-brand); }
.bar i + i { border-radius: 2px var(--radius-full) var(--radius-full) 2px; background: color-mix(in srgb, var(--color-brand) 32%, var(--paper-high)); }
.split p { display: grid; grid-template-columns: 1fr 1fr; gap: 3px; }
.pace { padding-top: 14px; border-top: 1px solid var(--color-border-subtle); }
.note { font-size: 12px; color: var(--color-text-tertiary); }
.invalid { color: var(--color-accent-red); }

button, input { font: inherit; color: inherit; }
button { cursor: pointer; border: 1px solid var(--color-border); background: var(--color-surface-elevated); transition: border-color .2s var(--ease-out-quart), background-color .2s var(--ease-out-quart), color .2s var(--ease-out-quart), transform .15s var(--ease-out-quart); }
button:hover:not(:disabled) { border-color: var(--color-brand); color: var(--color-brand); }
button:active:not(:disabled) { transform: scale(.97); }
button:focus-visible { outline: 2px solid var(--color-brand); outline-offset: 2px; }
button:disabled { cursor: default; opacity: .5; }
.toggle { flex: none; min-height: 38px; padding: 6px 16px; white-space: nowrap; font-size: 13px; font-weight: 600; border-radius: var(--radius-full); }
.toggle[aria-expanded=true] { color: var(--color-text-secondary); }

.stepper { display: flex; align-items: center; gap: 4px; padding: 4px; border: 1px solid var(--color-border-hover); border-radius: var(--radius-lg); background: var(--paper-high); transition: border-color .2s var(--ease-out-quart), box-shadow .2s var(--ease-out-quart); }
.stepper:focus-within { border-color: var(--color-brand); box-shadow: 0 0 0 3px color-mix(in srgb, var(--color-brand) 14%, transparent); }
.stepper button { flex: none; display: grid; place-items: center; width: 44px; height: 52px; border: 0; border-radius: calc(var(--radius-lg) - 5px); color: var(--color-brand); background: color-mix(in srgb, var(--color-brand) 8%, transparent); }
.stepper button:hover:not(:disabled) { background: color-mix(in srgb, var(--color-brand) 15%, transparent); }
.stepper svg { width: 20px; height: 20px; fill: none; stroke: currentColor; stroke-width: 1.8; stroke-linecap: round; }
.stepper label { flex: 1; min-width: 0; display: flex; align-items: baseline; justify-content: center; gap: 6px; font-size: 13px; white-space: nowrap; color: var(--color-text-tertiary); cursor: text; }
.stepper input { width: 2.1em; min-width: 0; padding: 0; text-align: right; font-family: var(--font-display); font-size: 34px !important; font-weight: 600; line-height: 1.3; color: var(--color-brand); font-variant-numeric: tabular-nums; border: 0; outline: 0; background: transparent; appearance: textfield; -moz-appearance: textfield; }
@supports (field-sizing: content) { .stepper input { field-sizing: content; width: auto; min-width: 1.1em; max-width: 3em; } }
.stepper input[aria-invalid=true] { color: var(--color-accent-red); }
.stepper input::-webkit-inner-spin-button, .stepper input::-webkit-outer-spin-button { margin: 0; -webkit-appearance: none; }
.choices { display: grid; grid-template-columns: repeat(auto-fit, minmax(0, 1fr)); grid-auto-flow: column; gap: 6px; }
.choices button { min-width: 0; min-height: 40px; padding: 0; font-size: 14px; font-weight: 600; font-variant-numeric: tabular-nums; border-radius: var(--radius-md); background: var(--paper-high); }
.choices button[aria-pressed=true] { color: var(--color-brand); border-color: var(--color-brand); background: color-mix(in srgb, var(--color-brand) 10%, var(--paper-high)); box-shadow: inset 0 0 0 1px var(--color-brand); }
.save { min-height: 46px; border-radius: var(--radius-md); font-size: 14px; font-weight: 600; color: var(--color-on-brand); border-color: var(--color-brand); background: var(--color-brand); }
.save:hover:not(:disabled) { color: var(--color-on-brand); background: var(--color-brand-light); }
.save:disabled { opacity: 1; color: var(--color-text-muted); border-color: transparent; background: var(--color-surface-subtle); }

/* A wide card (tablet, teacher drawer) sets the total beside its split instead of above a long bar. */
@container (min-width: 520px) {
  div.body { grid-template-columns: auto minmax(0, 1fr); align-items: center; column-gap: 32px; }
  div.body > :is(.pace, .note) { grid-column: 1 / -1; }
}
@media (max-width: 480px) { h2 { font-size: 17px; } }
@media (hover: none), (pointer: coarse) { .choices button { min-height: 44px; } }
@media (prefers-reduced-motion: reduce) { button, .stepper { transition: none; } }
</style>
