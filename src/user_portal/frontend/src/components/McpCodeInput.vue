<template>
  <!-- One real field over drawn cells: caret, selection, paste and screen readers all stay native. -->
  <div class="code" :class="{ 'is-invalid': invalid, 'is-complete': modelValue.length === PAIRING_CODE_LENGTH }">
    <span v-for="slot in SLOTS" :key="slot.position" :class="slot.index < 0 ? 'code-gap' : ['code-cell', { filled: slot.index < modelValue.length, next: slot.index === modelValue.length }]" aria-hidden="true"></span>
    <input
      :id="id"
      ref="field"
      type="text"
      :value="formatPairingCode(modelValue)"
      :aria-invalid="invalid || undefined"
      :aria-describedby="describedby"
      autocomplete="off"
      autocapitalize="characters"
      autocorrect="off"
      spellcheck="false"
      required
      @input="onInput"
      @compositionend="apply($event.target as HTMLInputElement)"
      @paste="onPaste"
    />
  </div>
</template>

<script setup lang="ts">
import { nextTick, ref } from 'vue'
import { PAIRING_CODE_LENGTH, cleanPairingCode, findPairingCode, formatPairingCode } from '../utils/pairingCode'

const props = defineProps<{ id: string; modelValue: string; invalid?: boolean; describedby?: string }>()
const emit = defineEmits<{ 'update:modelValue': [code: string]; rejected: [unreadable: boolean] }>()
const field = ref<HTMLInputElement>()
defineExpose({ focus: () => field.value?.focus() })

// Position 4 and 9 hold the spaces between the groups; index is the character's place in the code.
const SLOTS = Array.from({ length: PAIRING_CODE_LENGTH + 2 }, (_, position) => ({
  position, index: position % 5 === 4 ? -1 : position - Math.floor(position / 5),
}))

const hexCount = (text: string) => text.normalize('NFKC').replace(/[^0-9a-f]/gi, '').length

function onInput(event: Event) {
  if ((event as InputEvent).isComposing) return
  apply(event.target as HTMLInputElement, (event as InputEvent).inputType === 'deleteContentBackward')
}

function apply(input: HTMLInputElement, backward = false) {
  const typed = input.value
  let caret = cleanPairingCode(typed.slice(0, input.selectionStart ?? typed.length)).length
  let code = cleanPairingCode(typed)
  // Backspace on the space between two groups takes the character before it.
  if (backward && caret && code === props.modelValue) {
    code = code.slice(0, caret - 1) + code.slice(caret)
    caret--
  }
  // A full code takes no more characters, like maxlength: cutting the end off would change the code.
  if (!backward && props.modelValue.length === PAIRING_CODE_LENGTH && hexCount(typed) > PAIRING_CODE_LENGTH) {
    caret = Math.max(0, caret - (hexCount(typed) - PAIRING_CODE_LENGTH))
    code = props.modelValue
  }
  emit('rejected', /[^0-9a-f\s-]/i.test(typed.normalize('NFKC')))
  void write(code, caret, backward)
}

function onPaste(event: ClipboardEvent) {
  const text = event.clipboardData?.getData('text') ?? ''
  const code = findPairingCode(text)
  if (!code) {
    // Part of a code may be pasted; letters picked out of words must not pass for one.
    if (!/[g-z]/i.test(text) && hexCount(text) <= PAIRING_CODE_LENGTH) return
    event.preventDefault()
    emit('rejected', true)
    return
  }
  event.preventDefault()
  emit('rejected', false)
  void write(code, code.length)
}

async function write(code: string, caret: number, backward = false) {
  emit('update:modelValue', code)
  await nextTick()
  const input = field.value
  if (!input) return
  const text = formatPairingCode(code)
  // Vue skips an unchanged value, so a rejected character is taken out here.
  if (input.value !== text) input.value = text
  const position = Math.min(text.length, caret + Math.floor(Math.max(0, caret - (backward ? 1 : 0)) / 4))
  if (document.activeElement === input) input.setSelectionRange(position, position)
}
</script>

<style scoped>
/* 14 equal slots: twelve characters and the two spaces between their groups. The letter spacing puts
   every character of the monospaced field in the middle of its slot. */
.code {
  --slot: calc(100cqw / 14);
  position: relative;
  container-type: inline-size;
  display: grid;
  grid-template-columns: repeat(14, minmax(0, 1fr));
  width: 100%;
  height: 56px;
  /* clip, not hidden: focusing the wider field must not scroll the cells. */
  overflow: clip;
}

.code-cell {
  margin: 0 clamp(1px, 0.5cqw, 3px);
  border: 1px solid var(--field-line);
  border-radius: var(--radius-sm);
  background: var(--field-bg);
  transition: border-color 0.18s var(--ease-out-quart), background-color 0.18s var(--ease-out-quart), box-shadow 0.18s var(--ease-out-quart);
}

.code-gap {
  place-self: center;
  width: 8px;
  height: 2px;
  border-radius: 1px;
  background: var(--color-border-hover);
}

.code-cell.filled {
  border-color: color-mix(in srgb, var(--color-brand) 38%, var(--color-border));
  background: color-mix(in srgb, var(--color-brand) 6%, var(--color-surface-elevated));
}

.code:focus-within .code-cell.next {
  border-color: var(--color-brand);
  background: var(--color-surface-elevated);
  box-shadow: inset 0 0 0 1px var(--color-brand);
}

.code:focus-within .code-cell:not(.next) { border-color: color-mix(in srgb, var(--color-brand) 45%, var(--color-border)); }
.code.is-invalid .code-cell:not(.next) { border-color: color-mix(in srgb, var(--color-accent-red) 60%, var(--color-border)); background: var(--color-accent-red-bg); }

.code input {
  position: absolute;
  inset: 0 auto 0 0;
  /* One slot wider than the cells, so the spacing after the last character never scrolls the field. */
  width: calc(100cqw + var(--slot));
  padding: 0 0 0 calc((var(--slot) - 1ch) / 2);
  border: 0;
  outline: 0;
  background: transparent;
  color: var(--color-text-primary);
  font: 600 22px/1 'SFMono-Regular', 'Cascadia Mono', Consolas, 'Roboto Mono', Menlo, monospace;
  letter-spacing: calc(var(--slot) - 1ch);
  text-transform: uppercase;
}

@container (max-width: 420px) {
  .code input { font-size: 18px; }
  .code-cell { border-radius: 6px; }
}

@media (max-width: 480px) { .code { height: 50px; } }
@media (forced-colors: active) { .code:focus-within { outline: 2px solid Highlight; } }
@media (prefers-reduced-motion: reduce) { .code-cell { transition: none; } }
</style>
