<template>
  <Teleport to="body">
    <Transition name="console-toast">
      <div v-if="message" class="console-toast" role="status">
        <svg width="16" height="16" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2.2" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true"><circle cx="12" cy="12" r="9"/><path d="m8 12.5 2.7 2.7L16 9.8"/></svg>
        <span>{{ message }}</span>
        <button type="button" class="toast-close" aria-label="关闭提示" @click="message = ''">
          <svg width="12" height="12" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2.4" stroke-linecap="round" aria-hidden="true"><path d="M6 6l12 12M18 6 6 18"/></svg>
        </button>
      </div>
    </Transition>
  </Teleport>
</template>

<script setup lang="ts">
import { onBeforeUnmount, watch } from 'vue'

/** A brief confirmation at the bottom of the page; it clears itself after a few seconds. */
const message = defineModel<string>({ required: true })

const NOTICE_TIME = 4500
let timer: ReturnType<typeof setTimeout> | undefined

watch(message, (value) => {
  clearTimeout(timer)
  if (value) timer = setTimeout(() => { message.value = '' }, NOTICE_TIME)
})

onBeforeUnmount(() => clearTimeout(timer))
</script>

<style scoped>
.console-toast {
  position: fixed;
  bottom: max(24px, env(safe-area-inset-bottom));
  left: 50%;
  z-index: 1200;
  display: flex;
  align-items: center;
  gap: 10px;
  max-width: min(520px, calc(100vw - 32px));
  padding: 10px 10px 10px 14px;
  border: 1px solid color-mix(in srgb, var(--paper-high) 14%, transparent);
  border-radius: 12px;
  background: var(--ink);
  box-shadow: var(--shadow-elevated);
  color: var(--paper-high);
  font-size: 13.5px;
  line-height: 1.5;
  transform: translateX(-50%);
}

.console-toast > svg {
  flex: none;
  color: color-mix(in srgb, var(--color-accent-green) 55%, var(--paper-high));
}

.toast-close {
  width: 26px;
  height: 26px;
  flex: none;
  display: grid;
  place-items: center;
  margin-left: 4px;
  padding: 0;
  border: 0;
  border-radius: 7px;
  background: transparent;
  color: color-mix(in srgb, var(--paper-high) 70%, transparent);
  cursor: pointer;
}

.toast-close:hover {
  background: color-mix(in srgb, var(--paper-high) 12%, transparent);
  color: var(--paper-high);
}

.toast-close:focus-visible {
  outline: 2px solid var(--paper-high);
  outline-offset: 1px;
}

.console-toast-enter-active,
.console-toast-leave-active {
  transition: opacity 0.22s ease, transform 0.3s var(--ease-out-quart, ease);
}

.console-toast-enter-from,
.console-toast-leave-to {
  opacity: 0;
  transform: translate(-50%, 12px);
}

@media (prefers-reduced-motion: reduce) {
  .console-toast-enter-active,
  .console-toast-leave-active {
    transition: none;
  }
}
</style>
