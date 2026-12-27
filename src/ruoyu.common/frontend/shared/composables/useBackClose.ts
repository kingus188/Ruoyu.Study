import { nextTick, onBeforeUnmount, watch, type Ref } from 'vue'

interface Layer { close: () => void }

/** Open layers, the topmost last. */
const layers: Layer[] = []
/** History entries that stand for them, this one included. */
let depth = 0
/** A step back of our own is under way; its popstate asks nothing of a layer. */
let stepping = false
let listening = false

const entryDepth = () => Number(window.history.state?.layers) || 0

/** One history entry per open layer: a layer closed in the page takes its entry along, one that stays open gets it back. */
const sync = () => {
  if (stepping || depth === layers.length) return
  if (depth > layers.length) {
    stepping = true
    window.history.go(layers.length - depth)
    return
  }
  while (depth < layers.length) window.history.pushState({ ...window.history.state, layers: ++depth }, '')
}

const handlePop = () => {
  depth = entryDepth()
  if (stepping) { stepping = false; sync(); return }
  if (depth < layers.length) layers[layers.length - 1].close()
  // A layer may close, ask first, or wait for something on its way; the entries follow what is open after that.
  void nextTick(sync)
}

/** Back (the phone's gesture or the browser's button) closes this layer the way its own close button does, instead of leaving the portal. */
export function useBackClose(open: Ref<boolean>, close: () => void) {
  if (typeof window === 'undefined' || !window.history?.pushState) return
  if (!listening) {
    listening = true
    // The entries of a page that was reloaded with a layer open.
    depth = entryDepth()
    window.addEventListener('popstate', handlePop)
  }
  const layer: Layer = { close }
  const drop = () => { const index = layers.indexOf(layer); if (index >= 0) layers.splice(index, 1) }
  watch(open, value => {
    drop()
    if (value) layers.push(layer)
    void nextTick(sync)
  }, { immediate: true })
  onBeforeUnmount(() => { drop(); void nextTick(sync) })
}
