<template>
  <button type="button" class="add" :disabled="busy" @click="open"><span aria-hidden="true">＋</span> 增加错题</button>
  <dialog ref="dialog" aria-label="增加错题" @cancel="busy && $event.preventDefault()">
    <form @submit.prevent="send">
      <header><h2 class="dialog-title">增加错题</h2><CloseButton variant="quiet" aria-label="关闭" :disabled="busy" @click="dialog?.close()" /></header>
      <label>想从这次上传的原图里加入哪道题？
        <textarea v-model="instruction" autofocus required maxlength="2000" rows="3" :disabled="busy"
          placeholder="例如：第 15 题也是错题；第 6 题虽然做对了，也想加入错题本。" />
      </label>
      <p v-if="submitted && error" role="alert">{{ error }}</p>
      <footer><button type="submit" :disabled="busy || !instruction.trim()">{{ busy ? '正在从原图找题…' : '加入错题本' }}</button></footer>
    </form>
  </dialog>
</template>

<script setup lang="ts">
import { ref } from 'vue'
import CloseButton from '../common/CloseButton.vue'

const props = defineProps<{ busy: boolean; error: string; submit: (instruction: string) => Promise<void> }>()
const dialog = ref<HTMLDialogElement>(), instruction = ref(''), submitted = ref(false)
function open() {
  submitted.value = false
  dialog.value?.showModal()
}
async function send() {
  if (props.busy || !instruction.value.trim()) return
  submitted.value = true
  await props.submit(instruction.value)
}
</script>

<style scoped>
.add, footer button { min-height: 44px; border-radius: 8px; padding: 8px 16px; font: 600 14px/1.45 var(--font-sans); cursor: pointer; }
.add { background: var(--paper-high); color: var(--color-brand); border: 1px solid var(--line); }
dialog { width: min(440px, calc(100% - 32px)); margin: auto; padding: 0; border: 1px solid var(--line); border-radius: var(--radius-lg); background: var(--paper-high); color: var(--ink); box-shadow: var(--shadow-elevated); }
dialog::backdrop { background: rgb(24 34 28 / 54%); }
form { padding: 18px 20px; }
header, footer { display: flex; align-items: center; justify-content: space-between; }
label { display: grid; gap: 8px; margin-block: 16px; }
textarea { width: 100%; box-sizing: border-box; padding: 10px; resize: vertical; font: inherit; color: inherit; background: var(--paper); border: 1px solid var(--line); border-radius: 6px; }
footer { justify-content: flex-end; }
footer button { border: 0; background: var(--color-brand); color: white; }
button:disabled { opacity: .55; cursor: default; }
[role=alert] { color: var(--seal); margin-bottom: 12px; }
</style>
