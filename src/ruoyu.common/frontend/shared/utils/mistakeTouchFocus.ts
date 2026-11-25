import type { ObjectDirective } from 'vue'

// WebKit can match :focus-visible on both ends of a dialog round trip after a tap.
// Track input across the page and its teleported drawers, without moving DOM focus.
const attribute = 'data-mistake-touch'

function pointerDown(event: PointerEvent) {
  document.documentElement.toggleAttribute(attribute, event.pointerType === 'touch' || event.pointerType === 'pen')
}

function clearTouch() {
  document.documentElement.removeAttribute(attribute)
}

export const vMistakeTouchFocus: ObjectDirective = {
  mounted() {
    document.addEventListener('pointerdown', pointerDown, true)
    document.addEventListener('keydown', clearTouch, true)
  },
  beforeUnmount() {
    document.removeEventListener('pointerdown', pointerDown, true)
    document.removeEventListener('keydown', clearTouch, true)
    clearTouch()
  },
}
