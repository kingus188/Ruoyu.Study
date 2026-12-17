import type { Directive } from 'vue'

/**
 * One selection marker that glides between the items of a segmented switch or a tab row, instead of
 * each item switching its own background or underline on and off.
 *
 * `<div v-glide …>` (a thumb behind the active item) or `<nav v-glide="'line'" …>` (an underline on
 * the row's bottom edge). The active item is the direct child with `aria-pressed="true"` or
 * `aria-selected="true"`. The directive writes the item's box into `--glide-x/-y/-w/-h` and sets
 * `data-glide` on the row: `pending` while the marker is placed without motion (first paint, or after
 * no item was active), `on` once later moves animate, `none` while no item is active.
 * `ink-paper.css` draws the marker as the row's `::before`; a component colours it with `--glide-bg`,
 * `--glide-shadow` and `--glide-radius`, and drops the item's own active background or underline under
 * `[data-glide]`, so without the directive (or before it runs) the original static styles still apply.
 */
export type GlideKind = 'pill' | 'line'

export interface GlideBox { x: number; y: number; w: number; h: number }

export function activeGlideItem(row: HTMLElement): HTMLElement | null {
  for (const child of Array.from(row.children)) {
    if (child.getAttribute('aria-pressed') === 'true' || child.getAttribute('aria-selected') === 'true') return child as HTMLElement
  }
  return null
}

/** The item's border box in the row's padding-box coordinates (where an absolute `::before` starts). */
export function glideBox(row: HTMLElement, item: HTMLElement | null): GlideBox | null {
  if (!item || !item.offsetWidth || !row.offsetWidth) return null
  // Offsets ignore transforms, so a drawer still scaling in measures its resting layout.
  if (item.offsetParent === row) return { x: item.offsetLeft, y: item.offsetTop, w: item.offsetWidth, h: item.offsetHeight }
  const r = row.getBoundingClientRect(), i = item.getBoundingClientRect()
  return { x: i.left - r.left - row.clientLeft + row.scrollLeft, y: i.top - r.top - row.clientTop + row.scrollTop, w: i.width, h: i.height }
}

interface Watch { sync: () => void; resize?: ResizeObserver; mutation?: MutationObserver }
const watches = new WeakMap<HTMLElement, Watch>()

function place(row: HTMLElement) {
  const box = glideBox(row, activeGlideItem(row))
  if (!box) {
    if (row.dataset.glide !== 'pending') row.dataset.glide = 'none'
    return
  }
  const moving = row.dataset.glide === 'on'
  if (!moving) row.dataset.glide = 'pending'
  row.style.setProperty('--glide-x', `${box.x}px`)
  row.style.setProperty('--glide-y', `${box.y}px`)
  row.style.setProperty('--glide-w', `${box.w}px`)
  row.style.setProperty('--glide-h', `${box.h}px`)
  if (!moving) {
    // Commit the resting place before motion is switched on, so the marker appears where it belongs.
    void getComputedStyle(row, '::before').transform
    row.dataset.glide = 'on'
  }
}

// Every item's width matters: a bolder active label or a count that grows moves its neighbours.
function observe(row: HTMLElement, watch: Watch) {
  if (!watch.resize) return
  watch.resize.disconnect()
  watch.resize.observe(row)
  for (const item of Array.from(row.children)) watch.resize.observe(item)
}

export const vGlide: Directive<HTMLElement, GlideKind | undefined> = {
  mounted(row, binding) {
    if (binding.value === 'line') row.dataset.glideKind = 'line'
    row.dataset.glide = 'pending'
    const watch: Watch = { sync: () => place(row) }
    if (typeof ResizeObserver !== 'undefined') watch.resize = new ResizeObserver(watch.sync)
    if (typeof MutationObserver !== 'undefined') {
      watch.mutation = new MutationObserver(records => {
        if (records.some(record => record.type === 'childList')) observe(row, watch)
        watch.sync()
      })
      watch.mutation.observe(row, { childList: true, subtree: true, attributes: true, attributeFilter: ['aria-pressed', 'aria-selected', 'class'] })
    }
    watches.set(row, watch)
    observe(row, watch)
    place(row)
  },
  updated(row) {
    place(row)
  },
  beforeUnmount(row) {
    const watch = watches.get(row)
    if (!watch) return
    watch.resize?.disconnect()
    watch.mutation?.disconnect()
    watches.delete(row)
  },
}
