<template>
  <form class="hint-editor" :aria-label="label" @submit.prevent="send" @keydown.esc.stop.prevent="!busy && emit('close')">
    <label>{{ label }}
      <textarea v-model="draft" data-panel-focus rows="2" maxlength="2000" :disabled="busy" :placeholder="placeholder" />
    </label>
    <div class="hint-footer">
      <button type="button" :disabled="busy" @click="emit('close')">收起</button>
      <button type="submit" class="send" :disabled="!submit || busy || (!allowEmpty && !draft.trim())">{{ busy ? '处理中…' : action }}<span v-if="!submit"> · 即将开放</span></button>
    </div>
  </form>
</template>
<script setup lang="ts">
const draft = defineModel<string>({ default: '' })
const props = defineProps<{ label: string; placeholder: string; action: string; busy: boolean; allowEmpty?: boolean; submit?: (text: string) => Promise<void> }>()
const emit = defineEmits<{ close: [] }>()
function send() {
  if (props.submit && !props.busy && (props.allowEmpty || draft.value.trim())) void props.submit(draft.value.trim())
}
</script>
<style scoped>
.hint-editor { container-type: inline-size; min-width: 0; padding: 14px 16px; border: 1px solid var(--line); border-radius: 10px; background: var(--paper-high); color: var(--ink); }
label { display: grid; gap: 8px; font-weight: 600; font-size: 14px; }
textarea { box-sizing: border-box; width: 100%; min-height: 72px; padding: 9px 12px; resize: vertical; border: 1px solid var(--field-line); border-radius: var(--radius-md); font: 400 16px/1.5 var(--font-sans); background: var(--field-bg); color: var(--ink); }
textarea::placeholder { color: var(--ink-muted); opacity: 1; }
@container (max-width: 300px) {
  textarea { min-height: 118px; }
}
.hint-footer { display:flex; align-items:center; justify-content:flex-end; flex-wrap:wrap; gap:8px; margin-top:8px; }

button { min-height:44px; padding:6px 12px; border:0; background:transparent; color:var(--ink-soft); cursor:pointer; font:inherit; }
.send { border-radius:6px; background:var(--color-brand); color:white; font-weight:600; }
.send:disabled { color: var(--ink-muted); background: var(--paper); border: 1px solid var(--line); cursor: default; }
</style>
