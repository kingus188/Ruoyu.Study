import { computed, ref, watch, type Ref } from 'vue'
import { DESKTOP_QUERY, useMediaQuery } from './useMediaQuery'

const threshold = 72
const stretchRange = 900
export const portalModalSelector = 'dialog[open], [aria-modal="true"], .drawer-overlay, .global-confirm-overlay, .image-preview-overlay, .editor-overlay'

/** The page owns its scroll surface. Dialogs and nested scrollers own their gestures. */
export function usePullRefresh(view: Ref<HTMLElement | null>, action: () => (() => Promise<void>) | undefined) {
  const desktop = useMediaQuery(DESKTOP_QUERY)
  const distance = ref(0)
  const busy = ref(false)
  const ready = computed(() => distance.value >= threshold)
  const pullHeight = computed(() => {
    const extra = Math.max(0, distance.value - threshold)
    // Match the initial drag speed at the threshold, then gradually increase resistance.
    return (Math.min(distance.value, threshold) + extra / (1 + extra / stretchRange)) / 2
  })
  watch([view, action, desktop], ([element, refresh, wide], _, onCleanup) => {
    if (!element || !refresh || wide) return
    let origin: Touch | undefined
    let live = true
    const cancel = () => { origin = undefined; distance.value = 0 }
    const blocked = () => element.scrollTop > 0 || element.closest('[inert]') ||
      Array.from(document.querySelectorAll(portalModalSelector)).some(node => node.getClientRects().length)
    function start(event: TouchEvent) {
      cancel()
      if (busy.value || event.touches.length !== 1 || blocked()) return
      for (const node of event.composedPath()) {
        if (node === element) break
        if (!(node instanceof HTMLElement)) continue
        if (node.matches('input, select, textarea, [contenteditable="true"], [role="dialog"]') ||
            (node.scrollHeight > node.clientHeight && /^(auto|scroll)$/.test(getComputedStyle(node).overflowY))) return
      }
      origin = event.touches[0]
    }
    const move = (event: TouchEvent) => {
      if (!origin) return
      const touch = event.touches[0]
      if (event.touches.length !== 1 || touch.identifier !== origin.identifier || element.scrollTop > 0) return cancel()
      const dy = touch.clientY - origin.clientY
      const dx = Math.abs(touch.clientX - origin.clientX)
      if (Math.max(Math.abs(dy), dx) < 5 && !distance.value) return
      if (dy <= 0 || dx >= dy || !event.cancelable) return cancel()
      event.preventDefault()
      distance.value = dy
    }
    const end = async (event: TouchEvent) => {
      const released = event.changedTouches[0]
      const trigger = origin && !event.touches.length && released?.identifier === origin.identifier &&
        ready.value && released.clientY - origin.clientY >= threshold && !blocked()
      cancel()
      if (!trigger || busy.value) return
      busy.value = true
      try { await refresh() }
      finally { if (live) busy.value = false }
    }
    element.addEventListener('touchstart', start, { passive: true })
    element.addEventListener('touchmove', move, { passive: false })
    element.addEventListener('touchend', end)
    element.addEventListener('touchcancel', cancel)
    onCleanup(() => {
      live = false
      cancel()
      busy.value = false
      element.removeEventListener('touchstart', start)
      element.removeEventListener('touchmove', move)
      element.removeEventListener('touchend', end)
      element.removeEventListener('touchcancel', cancel)
    })
  }, { immediate: true })
  return { distance, pullHeight, busy, ready }
}
