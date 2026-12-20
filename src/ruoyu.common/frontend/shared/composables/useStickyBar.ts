import { onBeforeUnmount, onMounted, ref } from 'vue'

/**
 * Keeps a sticky bar flush with the top edge of the portal view.
 *
 * The portal view pads its top, so a bar stuck at `top: 0` stops below that padding and leaves
 * a band where the content scrolls past above it. Bind `gap` as `--stick-gap` and give the bar
 * `top: calc(-1 * var(--stick-gap, 0px))`. `stuck` is true while the bar is pinned, for a soft edge.
 * The padding differs by breakpoint and skin, so it is read from the view rather than hard-coded.
 */
export function useStickyBar(bar: () => Element | null | undefined) {
  const stuck = ref(false)
  const gap = ref(0)
  let frame = 0
  function measure() {
    const element = bar()
    const view = element?.closest('.portal-view')
    if (!element || !view) {
      stuck.value = false
      return
    }
    gap.value = parseFloat(getComputedStyle(view).paddingTop) || 0
    stuck.value =
      view.scrollTop > 0 && element.getBoundingClientRect().top - view.getBoundingClientRect().top <= 0.5
  }
  function schedule() {
    cancelAnimationFrame(frame)
    frame = requestAnimationFrame(measure)
  }
  // Scroll events do not bubble; listening in the capture phase follows the view without holding
  // on to it, so the bar may appear after mount (once data has loaded).
  onMounted(() => {
    document.addEventListener('scroll', schedule, { capture: true, passive: true })
    window.addEventListener('resize', schedule, { passive: true })
    schedule()
  })
  onBeforeUnmount(() => {
    cancelAnimationFrame(frame)
    document.removeEventListener('scroll', schedule, { capture: true })
    window.removeEventListener('resize', schedule)
  })
  return { stuck, gap, schedule }
}
