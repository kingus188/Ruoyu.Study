import { onMounted, onUnmounted, watch } from 'vue'

/** A second tap lands this close to the first one. */
const SAME_SPOT_PX = 48
/** Nobody reads a new screen and answers it on the same spot within this time. */
const SETTLE_MS = 450
/** Steady tapping gets through again after this, so the buttons never seem dead. */
const LONGEST_MS = 900
/** Someone who kept tapping has to pause this long before that spot answers a new question… */
const PAUSE_MS = 1000
/** …for at most this long after the question appeared. */
const LONGEST_PAUSE_MS = 2500

/**
 * Drops the extra tap of a double tap when the screen changed under the finger, so tapping 下一题 twice
 * cannot answer the question that has just appeared. Tapping on while that question loads, or right after
 * it appeared, asks for a real pause first. Taps elsewhere and the keyboard are never held back.
 */
export function useRepeatedTapGuard(view: () => unknown, answering: () => boolean = () => false) {
  const NEVER = Number.NEGATIVE_INFINITY
  let x = NEVER, y = x, changedAt = x, lastTap = x
  // Presses are counted apart from clicks: a disabled button, such as 下一题 while it waits, gets no click.
  let pressX = NEVER, pressY = NEVER, pressedAt = NEVER, previousPress = NEVER, presses = 0, impatient = false
  const near = (event: MouseEvent, atX: number, atY: number) => Math.hypot(event.clientX - atX, event.clientY - atY) <= SAME_SPOT_PX
  watch(view, () => {
    changedAt = performance.now(); lastTap = NEVER
    impatient = presses > 1 && answering(); presses = 0
  }, { flush: 'post' })
  function onPress(event: PointerEvent) {
    const same = near(event, pressX, pressY)
    previousPress = same ? pressedAt : NEVER
    presses = same ? presses + 1 : 1
    pressX = event.clientX; pressY = event.clientY; pressedAt = performance.now()
  }
  function onClick(event: MouseEvent) {
    // Keyboard and scripted clicks carry no click count.
    if (!event.detail) return
    const now = performance.now(), shown = now - changedAt
    const repeated = now - Math.max(changedAt, lastTap) < SETTLE_MS && shown < LONGEST_MS
    const hurried = impatient && now - previousPress < PAUSE_MS && shown < LONGEST_PAUSE_MS
    if ((repeated || hurried) && near(event, x, y)) {
      lastTap = now // A third tap right behind the second is no answer either.
      impatient = answering()
      event.preventDefault(); event.stopImmediatePropagation()
      return
    }
    x = event.clientX; y = event.clientY
  }
  onMounted(() => { window.addEventListener('pointerdown', onPress, true); window.addEventListener('click', onClick, true) })
  onUnmounted(() => { window.removeEventListener('pointerdown', onPress, true); window.removeEventListener('click', onClick, true) })
}
