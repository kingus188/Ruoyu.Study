import { nextTick, onMounted, onUnmounted, watch } from 'vue'

const MARK = 'studyLayer'

/**
 * Gives a full-screen layer its own history entry, so the browser's or phone's Back closes the layer
 * instead of leaving the portal. `close` may only step back inside the layer; it then keeps an entry.
 */
export function useBackToClose(open: () => boolean, close: () => void) {
  let pushed = false, returning = false
  function push() {
    pushed = true
    window.history.pushState({ ...window.history.state, [MARK]: true }, '')
  }
  function sync() {
    if (returning) return // onPopState settles it once the pending step back has finished.
    if (open()) { if (!pushed) push() } else if (pushed) { pushed = false; returning = true; window.history.back() }
  }
  function onPopState() {
    if (returning) returning = false
    else if (pushed) { pushed = false; if (open()) close() }
    // Forward onto the entry of a layer that was closed: there is nothing to show, so step off it again.
    else if (window.history.state?.[MARK] && !open()) { returning = true; window.history.back(); return } else return
    void nextTick(sync)
  }
  onMounted(() => {
    window.addEventListener('popstate', onPopState)
    // A reload inside the layer lands on its entry with the layer closed; the next session reuses it.
    pushed = !!window.history.state?.[MARK]
    if (open()) sync()
  })
  watch(open, sync, { flush: 'post' })
  onUnmounted(() => {
    window.removeEventListener('popstate', onPopState)
    if (!pushed || returning || !window.history.state?.[MARK]) return
    // The page that follows may already have noted something on this entry, so it moves to the one below.
    const { [MARK]: _, ...noted } = window.history.state
    window.addEventListener('popstate', () => window.history.replaceState({ ...window.history.state, ...noted }, ''), { once: true })
    window.history.back()
  })
}
