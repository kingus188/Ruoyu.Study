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
.plan-count { min-width: 0; padding: 16px clamp(16px, 3vw, 24px); border: 1px solid var(--color-border); border-radius: var(--radius-lg); background: var(--color-surface-elevated); color: var(--color-text-primary); }
.count-heading, .choices, label { display: flex; align-items: center; gap: 8px; }
.count-heading { justify-content: space-between; }
h2 { font-size: 17px; margin: 0; }
p { margin: 5px 0 0; color: var(--color-text-secondary); font-size: 14px; }
strong { font-size: 18px; color: var(--color-text-primary); }
form { display: grid; gap: 12px; margin-top: 12px; }
label { font-size: 14px; }
button, input { min-height: 42px; padding: 6px 14px; border: 1px solid var(--color-border); border-radius: var(--radius-md); background: var(--color-surface-elevated); color: inherit; font: inherit; font-size: 14px; }
input { width: 6em; } button { cursor: pointer; font-weight: 600; }
button:disabled { opacity: .5; cursor: default; }
.choices button[aria-pressed=true] { border-color: var(--color-brand); }
.save { background: var(--color-brand); color: var(--color-surface-elevated); }
</style>
