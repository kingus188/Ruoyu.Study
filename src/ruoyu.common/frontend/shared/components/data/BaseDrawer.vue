<template>
  <Teleport to="body">
    <Transition name="modal">
      <div v-if="visible" class="drawer-overlay" @pointerdown="pressedInside = $event.target !== $event.currentTarget" @click="handleOverlayClick">
        <div
          ref="drawerRef"
          class="drawer-container"
          :role="dialogLabel ? 'dialog' : undefined"
          :aria-modal="dialogLabel ? true : undefined"
          :aria-label="dialogLabel"
          :tabindex="dialogLabel ? -1 : undefined"
          :class="[drawerClass, { 'drag-closing': isDragClosing }]"
          @click.stop
        >
          <div class="drawer-header">
            <slot name="header" />
          </div>
          <div
            class="drawer-handle"
            @touchstart.passive="handleTouchStart"
            @touchmove.passive="handleTouchMove"
            @touchend="handleTouchEnd"
            @touchcancel="handleTouchEnd"
          />
          <div class="drawer-body">
            <slot />
          </div>
          <!-- Actions that stay in view while the body scrolls. -->
          <div v-if="$slots.footer" class="drawer-footer">
            <slot name="footer" />
          </div>
        </div>
      </div>
    </Transition>
  </Teleport>
</template>

<script setup lang="ts">
import { ref, watch, onMounted, onUnmounted, nextTick } from 'vue'
import { useModalManager } from '@/composables/useModalManager'

const props = defineProps<{
  visible: boolean
  maxWidth?: string
  drawerClass?: string
  dialogLabel?: string
  dismissalLocked?: boolean
}>()

const emit = defineEmits<{
  close: []
}>()

const { openModal, closeModal } = useModalManager()
const drawerRef = ref<HTMLElement | null>(null)
const isDragging = ref(false)
const startY = ref(0)
const currentTranslateY = ref(0)
const rafId = ref<number | null>(null)
const isDragClosing = ref(false)
const DRAG_THRESHOLD = 80
let dragTimer: ReturnType<typeof setTimeout> | null = null
let resetTimer: ReturnType<typeof setTimeout> | null = null
let dragGeneration = 0

const resetDrag = (preserveClosing = false) => {
  dragGeneration++
  if (dragTimer !== null) clearTimeout(dragTimer)
  if (resetTimer !== null) clearTimeout(resetTimer)
  dragTimer = null
  resetTimer = null
  if (rafId.value !== null) cancelAnimationFrame(rafId.value)
  rafId.value = null
  isDragging.value = false
  currentTranslateY.value = 0
  if (preserveClosing) return
  isDragClosing.value = false
  if (drawerRef.value) {
    drawerRef.value.style.transition = ''
    drawerRef.value.style.transform = ''
    drawerRef.value.style.willChange = ''
  }
}

const close = () => {
  if (props.dismissalLocked || !props.visible) return
  emit('close')
}

/** Selecting text and letting go outside the panel is a click on the backdrop to the browser, but not a wish to close. */
const pressedInside = ref(false)
const handleOverlayClick = (e: MouseEvent) => {
  if (e.target === e.currentTarget && !pressedInside.value) {
    close()
  }
}

let opener: HTMLElement | null = null
const restoreFocus = () => {
  if (opener?.isConnected) opener.focus({ preventScroll: true })
  opener = null
}

// Only drawers opting into modal semantics own the tab order.
watch(() => props.visible, async visible => {
  if (!props.dialogLabel) return
  if (!visible) return restoreFocus()
  opener = document.activeElement instanceof HTMLElement ? document.activeElement : null
  await nextTick()
  const drawer = drawerRef.value
  if (!props.visible || !drawer) return
  // On a touch screen a field would open the virtual keyboard over the drawer; a heading does not.
  const wanted = drawer.querySelector<HTMLElement>('[data-initial-focus]')
  const initial = wanted && (!wanted.matches('input, textarea, select') || window.matchMedia('(pointer: fine)').matches) ? wanted : null
  ;(initial ?? drawer).focus({ preventScroll: true })
}, { immediate: true })

const handleEscapeKey = (e: KeyboardEvent) => {
  // Escape that ends an input method's composition belongs to the text being typed.
  if (e.isComposing || e.keyCode === 229) return
  if (e.key === 'Escape' && props.visible && !document.querySelector('dialog:modal')) {
    close()
  }
}

const trapTab = (e: KeyboardEvent) => {
  const drawer = drawerRef.value
  if (e.key !== 'Tab' || !props.visible || !drawer || document.querySelector('dialog:modal')) return
  // Another drawer, a picture preview or a dialog opened from this one has the keyboard until it closes.
  const layer = document.activeElement?.closest('.drawer-overlay, .image-preview-overlay, [role="dialog"]')
  if (layer && !layer.contains(drawer) && !drawer.contains(layer)) return
  if (Array.from(document.querySelectorAll('.drawer-overlay')).pop()?.contains(drawer) === false) return
  const controls = Array.from(drawer.querySelectorAll<HTMLElement>(
    'button:enabled, input:enabled, select:enabled, textarea:enabled, a[href], details > summary:first-of-type, [tabindex="0"]'
  )).filter(el => el.tabIndex >= 0 && el.getClientRects().length
    // Chromium can report layout boxes for controls inside a collapsed disclosure.
    && !el.closest('details:not([open]) > :not(summary)'))
  // Inside the drawer the browser moves on by itself, also from a menu item outside the tab order; only the ends wrap.
  const active = document.activeElement
  const ahead = e.shiftKey ? Node.DOCUMENT_POSITION_PRECEDING : Node.DOCUMENT_POSITION_FOLLOWING
  if (active && drawer.contains(active) && controls.some(el => active.compareDocumentPosition(el) & ahead)) return
  e.preventDefault()
  const next = controls[e.shiftKey ? controls.length - 1 : 0]
  ;(next ?? drawer).focus()
}

watch(() => props.visible, visible => {
  // Keep the completed swipe offscreen during the existing leave transition.
  resetDrag(!visible && isDragClosing.value)
  if (visible) openModal()
  else closeModal()
}, { immediate: true, flush: 'sync' })

watch(() => props.dismissalLocked, locked => {
  if (locked) resetDrag()
}, { flush: 'sync' })

onMounted(() => {
  document.addEventListener('keydown', handleEscapeKey)
  // Captured, so a menu that closes on Tab has not yet removed the item the key was pressed on.
  if (props.dialogLabel) document.addEventListener('keydown', trapTab, true)
})

onUnmounted(() => {
  document.removeEventListener('keydown', handleEscapeKey)
  document.removeEventListener('keydown', trapTab, true)
  restoreFocus()
  resetDrag()
  // Safety: release the scroll lock if the component is destroyed while
  // visible (parent unmounts, route change, etc.) so the body never stays locked.
  closeModal()
})

const handleTouchStart = (e: TouchEvent) => {
  if (props.dismissalLocked || !props.visible) return
  resetDrag()
  isDragging.value = true
  startY.value = e.touches[0].clientY
  currentTranslateY.value = 0
  if (rafId.value) {
    cancelAnimationFrame(rafId.value)
    rafId.value = null
  }
  if (drawerRef.value) {
    drawerRef.value.style.transition = 'none'
    drawerRef.value.style.willChange = 'transform'
  }
}

const handleTouchMove = (e: TouchEvent) => {
  if (props.dismissalLocked || !props.visible || !isDragging.value) return
  const deltaY = e.touches[0].clientY - startY.value
  if (deltaY > 0) {
    const resistance = 0.55
    currentTranslateY.value = deltaY * resistance
    if (rafId.value) cancelAnimationFrame(rafId.value)
    const generation = dragGeneration
    rafId.value = requestAnimationFrame(() => {
      if (generation !== dragGeneration || props.dismissalLocked || !props.visible) return
      if (drawerRef.value) {
        drawerRef.value.style.transform = `translateY(${currentTranslateY.value}px)`
      }
    })
  }
}

const handleTouchEnd = () => {
  if (props.dismissalLocked || !props.visible || !isDragging.value) return
  isDragging.value = false
  if (rafId.value) {
    cancelAnimationFrame(rafId.value)
    rafId.value = null
  }
  if (drawerRef.value) {
    drawerRef.value.style.willChange = ''
    if (currentTranslateY.value > DRAG_THRESHOLD) {
      isDragClosing.value = true
      drawerRef.value.style.transition = 'transform 0.35s var(--ease-out-quart)'
      drawerRef.value.style.transform = `translateY(${window.innerHeight}px)`
      const generation = dragGeneration
      dragTimer = setTimeout(() => {
        if (generation !== dragGeneration || props.dismissalLocked || !props.visible) return
        dragTimer = null
        close()
        if (generation !== dragGeneration) return
        resetTimer = setTimeout(() => {
          if (generation === dragGeneration) isDragClosing.value = false
        }, 50)
      }, 300)
    } else {
      drawerRef.value.style.transition = 'transform 0.35s var(--ease-out-expo)'
      drawerRef.value.style.transform = 'translateY(0px)'
    }
  }
}
</script>

<style scoped>
.drawer-overlay {
  /* One inner edge for header, body and footer; a drawer variant overrides it on its container. */
  --drawer-inset: 24px;
  position: fixed;
  inset: 0;
  background: var(--color-overlay);
  backdrop-filter: blur(12px);
  -webkit-backdrop-filter: blur(12px);
  z-index: 50;
  display: flex;
  align-items: flex-end;
  justify-content: center;
}

@media (min-width: 768px) {
  .drawer-overlay {
    align-items: center;
  }
}

.drawer-container {
  width: 100%;
  max-width: v-bind(maxWidth);
  max-height: 90vh;
  background: var(--color-surface-elevated);
  border-radius: var(--radius-xl) var(--radius-xl) 0 0;
  position: relative;
  box-shadow: 0 -8px 32px color-mix(in srgb, var(--color-brand) 8%, transparent);
  display: flex;
  flex-direction: column;
}

@media (min-width: 768px) {
  .drawer-container {
    width: auto;
    min-width: 380px;
    border-radius: var(--radius-xl);
    box-shadow: 0 20px 48px -10px color-mix(in srgb, var(--color-brand) 10%, transparent);
  }
}

.drawer-header {
  position: relative;
  flex-shrink: 0;
  padding: 16px 16px 0;
}

.drawer-header:has(> .dialog-heading-row) {
  /* The close target's 16px glyph sits 14px inside its 44px box: line the glyph up with the content edge. */
  padding: 9px calc(var(--drawer-inset) - 14px) 9px var(--drawer-inset);
  border-bottom: 1px solid var(--color-border-subtle);
}
.drawer-header:has(> .dialog-heading-row) + .drawer-handle {
  order: -1;
  margin-top: 8px;
}

.drawer-handle {
  width: 40px;
  height: 4px;
  background: var(--color-border);
  border-radius: 2px;
  margin: 4px auto 0;
  touch-action: pan-y;
  cursor: grab;
  flex-shrink: 0;
}

.drawer-handle:active {
  cursor: grabbing;
}

@media (hover: hover) and (pointer: fine) {
  .drawer-handle {
    display: none;
  }
}

.drawer-body {
  flex: 1;
  min-height: 0;
  overflow-y: auto;
  scrollbar-width: thin;
  scrollbar-color: color-mix(in srgb, var(--color-border) 60%, transparent) transparent;
  -webkit-overflow-scrolling: touch;
  padding: 16px var(--drawer-inset) 40px;
}

.drawer-footer {
  flex-shrink: 0;
  display: flex;
  align-items: center;
  gap: 10px;
  padding: 12px var(--drawer-inset) max(12px, env(safe-area-inset-bottom));
  border-top: 1px solid var(--color-border);
  background: var(--color-surface-elevated);
  border-radius: 0 0 var(--radius-xl) var(--radius-xl);
}

.drawer-body::-webkit-scrollbar {
  width: 6px;
}

.drawer-body::-webkit-scrollbar-track {
  background: transparent;
}

.drawer-body::-webkit-scrollbar-thumb {
  background: color-mix(in srgb, var(--color-border) 60%, transparent);
  border-radius: 3px;
}

.drawer-body::-webkit-scrollbar-thumb:hover {
  background: color-mix(in srgb, var(--color-border) 80%, transparent);
}

.modal-enter-active .drawer-overlay {
  animation: overlayFadeIn 0.4s var(--ease-out-quart) forwards;
}

.modal-leave-active .drawer-overlay {
  animation: overlayFadeOut 0.4s var(--ease-out-quart) forwards;
}

.modal-enter-active .drawer-container {
  animation: drawerSlideIn 0.5s var(--ease-out-quart) forwards;
}

.modal-leave-active .drawer-container {
  animation: drawerSlideOut 0.4s var(--ease-out-quart) forwards;
}

.modal-leave-active .drawer-container.drag-closing {
  animation: none !important;
}

@media (min-width: 768px) {
  .modal-enter-active .drawer-container {
    animation: drawerScaleIn 0.5s var(--ease-out-quart) forwards;
  }
  .modal-leave-active .drawer-container {
    animation: drawerScaleOut 0.4s var(--ease-out-quart) forwards;
  }
}

@keyframes overlayFadeIn {
  from {
    opacity: 0;
    visibility: hidden;
  }
  to {
    opacity: 1;
    visibility: visible;
  }
}

@keyframes overlayFadeOut {
  from {
    opacity: 1;
    visibility: visible;
  }
  to {
    opacity: 0;
    visibility: hidden;
  }
}

@keyframes drawerSlideIn {
  from {
    transform: translateY(100%);
  }
  to {
    transform: translateY(0);
  }
}

@keyframes drawerSlideOut {
  from {
    transform: translateY(0);
  }
  to {
    transform: translateY(100%);
  }
}

@keyframes drawerScaleIn {
  from {
    transform: scale(0.9) translateY(20px);
    opacity: 0;
  }
  to {
    transform: scale(1) translateY(0);
    opacity: 1;
  }
}

@keyframes drawerScaleOut {
  from {
    transform: scale(1) translateY(0);
    opacity: 1;
  }
  to {
    transform: scale(0.9) translateY(20px);
    opacity: 0;
  }
}
</style>
