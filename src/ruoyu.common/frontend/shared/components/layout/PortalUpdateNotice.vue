<template>
  <aside v-if="visible" class="release-notice" aria-label="页面更新">
    <svg aria-hidden="true" width="20" height="20" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.7" stroke-linecap="round" stroke-linejoin="round">
      <path d="M20 7v5h-5M4 17v-5h5"/><path d="M5.7 8a7 7 0 0 1 11.6-2l2.7 3M4 15l2.7 3A7 7 0 0 0 18.3 16"/>
    </svg>
    <strong role="status">发现新版本</strong>
    <button type="button" class="release-update" @click="reload">更新</button>
    <button type="button" @click="dismiss">稍后</button>
  </aside>
</template>

<script setup lang="ts">
import { ref, watch } from 'vue'
import { usePortalRelease } from '../../composables/usePortalRelease'
import { portalModalSelector } from '../../composables/usePullRefresh'

const props = defineProps<{ blocked?: boolean; scrollArea?: HTMLElement | null }>()
const { pending, dismiss } = usePortalRelease()
const visible = ref(false)
const editing = 'input:not([type="button"]):not([type="submit"]), textarea, select, [contenteditable]:not([contenteditable="false"])'
const blockingSurface = portalModalSelector + ', [role="dialog"], [data-defer-update]'

function blocked() {
  if (props.blocked || document.hidden || document.activeElement?.closest(editing)) return true
  return Array.from(document.querySelectorAll(blockingSurface)).some(el => el.getClientRects().length > 0)
}

function reload() {
  if (pending.value && !blocked()) window.location.reload()
}

// Observe interaction only while another release is available. A notice already in
// the document scrolls with its content; a newly discovered one waits for the top.
watch([pending, () => props.blocked, () => props.scrollArea], ([release, paused], _, cleanup) => {
  visible.value = false
  if (!release || paused) return
  let idle: number | undefined
  const scroll = props.scrollArea ?? window
  function present() {
    idle = undefined
    if (!blocked() && !document.querySelector(':active:not(html):not(body)') &&
        (props.scrollArea?.scrollTop ?? window.scrollY) <= 1) visible.value = true
  }
  function schedule() {
    window.clearTimeout(idle)
    idle = window.setTimeout(present, 650)
  }
  function reconcile() {
    if (blocked()) {
      visible.value = false
      window.clearTimeout(idle)
      idle = undefined
    } else if (!visible.value && idle === undefined) schedule()
  }
  const observer = new MutationObserver(reconcile)
  observer.observe(document.body, { subtree: true, childList: true, attributes: true,
    attributeFilter: ['data-defer-update', 'open', 'inert', 'aria-modal', 'style', 'hidden'] })
  const events = ['focusin', 'focusout', 'visibilitychange']
  for (const type of events) document.addEventListener(type, reconcile)
  for (const type of ['pointerdown', 'pointerup', 'keydown']) document.addEventListener(type, schedule, true)
  scroll.addEventListener('scroll', schedule, { passive: true })
  schedule()
  cleanup(() => {
    observer.disconnect()
    window.clearTimeout(idle)
    for (const type of events) document.removeEventListener(type, reconcile)
    for (const type of ['pointerdown', 'pointerup', 'keydown']) document.removeEventListener(type, schedule, true)
    scroll.removeEventListener('scroll', schedule)
  })
}, { immediate: true, flush: 'post' })
</script>

<style scoped>
.release-notice {
  box-sizing: border-box;
  display: flex;
  align-items: center;
  justify-content: center;
  gap: 10px;
  flex: none;
  width: min(296px, 100%);
  margin: 4px auto 16px;
  padding: 5px 12px;
  border: 1px solid #cedbce;
  border-radius: 12px;
  color: #244b3a;
  background: #ecf1e9;
  font: 15px/1.4 var(--font-sans, sans-serif);
}
strong { white-space: nowrap; }
button {
  min-height: 40px;
  padding: 0 8px;
  border: 0;
  border-radius: 9px;
  background: transparent;
  color: inherit;
  font: inherit;
  white-space: nowrap;
  cursor: pointer;
}
.release-update { margin-left: auto; padding-inline: 14px; color: white; background: #244b3a; }
</style>
