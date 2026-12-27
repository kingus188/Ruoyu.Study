import { onScopeDispose, watch, type Ref } from 'vue'

/** Pan offset in CSS pixels and zoom factor of a pannable, zoomable image. */
export interface ViewTransform {
  x: number
  y: number
  scale: number
}

export const transformCss = ({ x, y, scale }: ViewTransform) => `translate3d(${x}px, ${y}px, 0) scale(${scale})`

/**
 * How much one wheel event zooms. A notch of a mouse wheel (100–120px) is about a quarter; a trackpad sends many small
 * events, which add up by distance, and marks a pinch with ctrlKey and smaller figures. A sideways scroll changes nothing.
 */
export const wheelZoomFactor = (event: WheelEvent) => {
  const pixels = event.deltaY * (event.deltaMode === 1 ? 16 : event.deltaMode === 2 ? 120 : 1) * (event.ctrlKey ? 4 : 1)
  return Math.exp(-Math.max(-120, Math.min(120, pixels)) * .002)
}

/**
 * Writes a pan/zoom transform straight to `target.style.transform`, bypassing component re-render.
 *
 * Touch and pointer moves arrive at the input rate, which can exceed the display rate. Routing each
 * move through reactive state re-renders the whole viewer and patches its styles every time, which
 * stalls dragging on phones. Gesture handlers call `schedule` with the live transform, which is
 * written at most once per animation frame. Discrete changes (buttons, wheel, gesture end) call
 * `apply`, which writes immediately and drops any frame still pending, so a stale gesture position
 * can never overwrite the final one. The last transform is re-applied when the element is
 * replaced, e.g. when a `v-if` mounts it again. `css` turns the transform into its CSS value.
 */
export function useFrameTransform(target: Ref<HTMLElement | null>, css: (transform: ViewTransform) => string = transformCss) {
  let frame = 0
  let latest: ViewTransform = { x: 0, y: 0, scale: 1 }

  const write = () => {
    frame = 0
    if (target.value) target.value.style.transform = css(latest)
  }

  const cancel = () => {
    if (frame) cancelAnimationFrame(frame)
    frame = 0
  }

  const schedule = (transform: ViewTransform) => {
    latest = { ...transform }
    if (!frame) frame = requestAnimationFrame(write)
  }

  const apply = (transform: ViewTransform) => {
    latest = { ...transform }
    cancel()
    write()
  }

  watch(target, () => apply(latest), { flush: 'post' })
  onScopeDispose(cancel)

  return { schedule, apply }
}
