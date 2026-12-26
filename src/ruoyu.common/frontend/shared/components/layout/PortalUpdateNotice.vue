<template>
  <Transition name="release">
    <aside v-if="visible" class="release-notice" aria-label="页面更新">
      <span class="release-mark" aria-hidden="true">
        <svg width="18" height="18" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.8" stroke-linecap="round" stroke-linejoin="round">
          <path d="m11 3 1.8 4.9L17.7 9.7l-4.9 1.8L11 16.4l-1.8-4.9-4.9-1.8 4.9-1.8z"/><path d="m18 14 .9 2.1 2.1.9-2.1.9-.9 2.1-.9-2.1-2.1-.9 2.1-.9z"/>
        </svg>
      </span>
      <span class="release-copy">
        <strong role="status">发现新版本</strong>
        <small>刷新即可使用最新版</small>
      </span>
      <span class="release-actions">
        <button type="button" class="release-later" @click="dismiss">稍后</button>
        <button type="button" class="release-update" :aria-busy="reloading" @click="reload">
          <svg :class="{ spinning: reloading }" aria-hidden="true" width="15" height="15" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round">
            <path d="M20 11a8 8 0 1 0-2.3 5.7"/><path d="M20 4v7h-7"/>
          </svg>
          更新
        </button>
      </span>
    </aside>
  </Transition>
</template>

<script setup lang="ts">
import { ref, watch } from 'vue'
import { usePortalRelease } from '../../composables/usePortalRelease'
import { portalModalSelector } from '../../composables/usePullRefresh'

const props = defineProps<{ blocked?: boolean; scrollArea?: HTMLElement | null }>()
const { pending, dismiss } = usePortalRelease()
const visible = ref(false)
const reloading = ref(false)
const editing = 'input:not([type="button"]):not([type="submit"]), textarea, select, [contenteditable]:not([contenteditable="false"])'
const blockingSurface = portalModalSelector + ', [role="dialog"], [data-defer-update]'

function blocked() {
  if (props.blocked || document.hidden || document.activeElement?.closest(editing)) return true
  return Array.from(document.querySelectorAll(blockingSurface)).some(el => el.getClientRects().length > 0)
}

function reload() {
  if (!pending.value || blocked()) return
  reloading.value = true
  window.location.reload()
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
  gap: 12px;
  flex: none;
  width: min(360px, 100%);
  margin: 4px auto 16px;
  padding: 8px 8px 8px 10px;
  border: 1px solid var(--color-accent-green-border, #cbdccf);
  border-radius: 16px;
  color: var(--ink, #202b26);
  background:
    linear-gradient(135deg, rgba(232, 240, 233, 0.9), rgba(251, 248, 240, 0.96) 62%),
    var(--paper-high, #fbf8f0);
  box-shadow: 0 1px 2px rgba(32, 43, 38, 0.04), 0 14px 30px -22px rgba(36, 75, 58, 0.45);
  font: 15px/1.35 var(--font-sans, sans-serif);
}
.release-mark {
  display: grid;
  place-items: center;
  flex: none;
  width: 36px;
  height: 36px;
  border-radius: 11px;
  color: #fff;
  background: linear-gradient(150deg, var(--color-brand-light, #3d7561), #244b3a);
  box-shadow: inset 0 1px 0 rgba(255, 255, 255, 0.18), 0 6px 14px -8px rgba(36, 75, 58, 0.8);
}
.release-copy {
  display: flex;
  flex-direction: column;
  min-width: 0;
}
strong {
  font-weight: 600;
  letter-spacing: 0.01em;
  white-space: nowrap;
}
small {
  overflow: hidden;
  color: var(--color-text-tertiary, #57625b);
  font-size: 12.5px;
  white-space: nowrap;
  text-overflow: ellipsis;
}
.release-actions {
  display: flex;
  align-items: center;
  gap: 4px;
  margin-left: auto;
}
button {
  display: inline-flex;
  align-items: center;
  gap: 5px;
  min-height: 40px;
  padding: 0 12px;
  border: 0;
  border-radius: 11px;
  background: transparent;
  color: inherit;
  font: inherit;
  font-size: 14px;
  white-space: nowrap;
  cursor: pointer;
  -webkit-tap-highlight-color: transparent;
  transition: background-color 0.18s ease, transform 0.18s var(--ease-out-quart, ease), box-shadow 0.18s ease;
}
button:focus-visible { outline: 2px solid var(--color-brand-lighter, #6a9382); outline-offset: 2px; }
.release-later { color: var(--color-text-secondary, #48534c); }
.release-later:hover { background: rgba(36, 75, 58, 0.07); }
.release-update {
  padding-inline: 13px 15px;
  font-weight: 600;
  color: #fff;
  background: #244b3a;
  box-shadow: 0 6px 14px -8px rgba(36, 75, 58, 0.9);
}
.release-update:hover { background: #1d3f31; }
button:active { transform: scale(0.96); }
.spinning { animation: release-spin 0.8s linear infinite; }

.release-enter-active { transition: opacity 0.28s ease, transform 0.36s var(--ease-out-expo, ease-out); }
.release-leave-active { transition: opacity 0.16s ease, transform 0.16s ease; }
.release-enter-from { opacity: 0; transform: translateY(-6px) scale(0.98); }
.release-leave-to { opacity: 0; transform: scale(0.98); }

/* 日知 and 明窗: the notice follows the role colour. Paper keeps the fixed ink green above. */
:root:is([data-skin="rizhi"], [data-skin="mingchuang"]) .release-notice {
  border-color: var(--tint-brand-border);
  background: linear-gradient(135deg, var(--tint-brand), var(--paper-high) 62%);
  box-shadow: var(--shadow-hover);
}
:root:is([data-skin="rizhi"], [data-skin="mingchuang"]) .release-mark {
  background: linear-gradient(150deg, var(--color-brand-light), var(--color-brand-deep));
  box-shadow: 0 6px 14px -8px color-mix(in srgb, var(--color-brand) 80%, transparent);
}
:root:is([data-skin="rizhi"], [data-skin="mingchuang"]) .release-later:hover { background: color-mix(in srgb, var(--color-brand) 8%, transparent); }
:root:is([data-skin="rizhi"], [data-skin="mingchuang"]) .release-update {
  background: var(--color-brand);
  box-shadow: 0 6px 14px -8px color-mix(in srgb, var(--color-brand) 90%, transparent);
}
:root:is([data-skin="rizhi"], [data-skin="mingchuang"]) .release-update:hover { background: var(--color-brand-deep); }
:root:is([data-skin="rizhi"], [data-skin="mingchuang"]) button:focus-visible { outline-color: var(--color-brand-lighter); }

@keyframes release-spin { to { transform: rotate(360deg); } }
@media (prefers-reduced-motion: reduce) {
  .release-enter-active, .release-leave-active, button { transition: none; }
  .spinning { animation: none; }
}
@media (max-width: 340px) {
  small { display: none; }
}
</style>
