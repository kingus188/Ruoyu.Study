import type { Directive } from 'vue'

export type ScrollFadeEdges = 'start' | 'end' | 'both' | ''

/**
 * Marks a row that scrolls sideways (its scrollbar hidden) with `data-scroll-fade="start|end|both"`,
 * naming each edge that still hides content. `ink-paper.css` fades only those edges, so the reader
 * sees there is more to swipe to on either side, and the first or last item is never dimmed once the
 * row has reached it. A row whose items all fit carries no attribute and no fade.
 */
export function scrollFadeEdges(scrollLeft: number, clientWidth: number, scrollWidth: number): ScrollFadeEdges {
  // One pixel of slack: zoomed screens round scroll positions to fractions.
  const start = scrollLeft > 1
  const end = scrollLeft + clientWidth < scrollWidth - 1
  return start && end ? 'both' : start ? 'start' : end ? 'end' : ''
}

interface Watch { update: () => void; observer?: ResizeObserver }
const watches = new WeakMap<HTMLElement, Watch>()

function sync(row: HTMLElement) {
  const edges = scrollFadeEdges(row.scrollLeft, row.clientWidth, row.scrollWidth)
  if (!edges) row.removeAttribute('data-scroll-fade')
  else if (row.dataset.scrollFade !== edges) row.dataset.scrollFade = edges
}

// The row's own width and each item's width decide what overflows: a count that grows widens its chip.
function observe(row: HTMLElement, watch: Watch) {
  if (!watch.observer) return
  watch.observer.disconnect()
  watch.observer.observe(row)
  for (const item of Array.from(row.children)) watch.observer.observe(item)
}

export const vScrollFade: Directive<HTMLElement> = {
  mounted(row) {
    const watch: Watch = { update: () => sync(row) }
    if (typeof ResizeObserver !== 'undefined') watch.observer = new ResizeObserver(watch.update)
    watches.set(row, watch)
    row.addEventListener('scroll', watch.update, { passive: true })
    observe(row, watch)
    sync(row)
  },
  updated(row) {
    const watch = watches.get(row)
    if (watch) observe(row, watch)
    sync(row)
  },
  beforeUnmount(row) {
    const watch = watches.get(row)
    if (!watch) return
    row.removeEventListener('scroll', watch.update)
    watch.observer?.disconnect()
    watches.delete(row)
  },
}
