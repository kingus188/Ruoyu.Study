<template>
  <Teleport to="body" :disabled="inline">
    <Transition name="global-modal">
      <div v-if="visible" class="global-confirm-overlay" @click="handleOverlayClick">
        <div
          ref="dialogRef"
          class="global-confirm-dialog"
          :class="dialogClass"
          :role="managedFocus ? 'dialog' : undefined"
          :aria-modal="managedFocus ? true : undefined"
          :aria-label="managedFocus ? title : undefined"
          :aria-describedby="managedFocus ? descriptionId : undefined"
          :tabindex="managedFocus ? -1 : undefined"
          @click.stop
          @keydown="handleKeydown"
        >
          <div class="confirm-heading">
            <span v-if="icon" class="confirm-icon" :class="iconType || icon" aria-hidden="true">
              <svg width="22" height="22" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.8" stroke-linecap="round" stroke-linejoin="round">
                <path v-if="icon === 'switch'" d="M3 8h17l-4-4M21 16H4l4 4"/>
                <template v-else>
                  <circle cx="12" cy="12" r="9"/>
                  <path :d="icon === 'warning' ? 'M12 7.5v5M12 16h.01' : 'M12 11v5M12 8h.01'"/>
                </template>
              </svg>
            </span>
            <h3 class="dialog-title confirm-title">{{ title }}</h3>
          </div>
          <p :id="descriptionId" class="confirm-desc">{{ description }}</p>
          <slot name="extra" />
          <div class="confirm-actions">
            <button type="button" class="btn-cancel" :disabled="cancelDisabled" @click="handleCancel">{{ cancelText }}</button>
            <button type="button" class="btn-confirm" :class="confirmBtnClass" :disabled="confirmDisabled" :aria-busy="confirmDisabled" @click="handleConfirm">
              <span v-if="confirmDisabled" class="global-spinner" aria-hidden="true"></span>
              {{ confirmDisabled ? confirmLoadingText : confirmText }}
            </button>
          </div>
        </div>
      </div>
    </Transition>
  </Teleport>
</template>

<script setup lang="ts">
import { nextTick, ref, toRef, useId, watch, onBeforeUnmount } from 'vue'
import { useBackClose } from '@shared/composables/useBackClose'

const props = withDefaults(defineProps<{
  visible: boolean
  title: string
  description: string
  icon?: 'warning' | 'info' | 'switch' | null
  iconType?: string
  confirmText?: string
  cancelText?: string
  confirmLoadingText?: string
  confirmDisabled?: boolean
  confirmBtnClass?: string
  dialogClass?: string
  cancelDisabled?: boolean
  managedFocus?: boolean
  /** Keep the confirmation inside a native modal dialog in the browser top layer. */
  inline?: boolean
}>(), { icon: 'warning', cancelText: '取消' })

const descriptionId = useId()
const emit = defineEmits<{
  confirm: []
  cancel: []
}>()

const handleConfirm = () => {
  if (props.visible && !props.confirmDisabled) emit('confirm')
}

const handleCancel = () => {
  if (props.visible && !props.cancelDisabled) emit('cancel')
}

// Asked over a drawer or a picture, Back answers the question; it does not close what lies underneath.
useBackClose(toRef(props, 'visible'), handleCancel)

const handleOverlayClick = (e: MouseEvent) => {
  if (e.target === e.currentTarget) {
    handleCancel()
  }
}

const dialogRef = ref<HTMLElement | null>(null)
let previousFocus: HTMLElement | null = null
const focusable = () => Array.from(dialogRef.value?.querySelectorAll<HTMLElement>('button:not(:disabled), input:not(:disabled), textarea:not(:disabled), select:not(:disabled), a[href], [tabindex="0"]') ?? [])
const restoreFocus = () => {
  if (previousFocus?.isConnected) previousFocus.focus()
  previousFocus = null
}
watch(() => props.visible, async visible => {
  if (!props.managedFocus) return
  if (!visible) { restoreFocus(); return }
  await nextTick()
  if (!props.visible || !dialogRef.value) return
  previousFocus = document.activeElement instanceof HTMLElement ? document.activeElement : null
  ;(focusable()[0] ?? dialogRef.value).focus({ preventScroll: true })
}, { immediate: true })
watch(() => [props.cancelDisabled, props.confirmDisabled], async () => {
  if (!props.managedFocus || !props.visible) return
  await nextTick()
  const dialog = dialogRef.value
  if (!props.visible || !dialog) return
  // Disabling the clicked button can move browser focus back to the page.
  const active = document.activeElement
  if (!dialog.contains(active) || (active instanceof HTMLButtonElement && active.disabled)) {
    ;(focusable()[0] ?? dialog).focus({ preventScroll: true })
  }
})
onBeforeUnmount(restoreFocus)
const handleKeydown = (event: KeyboardEvent) => {
  if (!props.managedFocus) return
  if (event.key === 'Escape') { event.stopPropagation(); event.preventDefault(); handleCancel() }
  if (event.key === 'Tab') {
    event.stopPropagation()
    const controls = focusable()
    if (!controls.length) { event.preventDefault(); dialogRef.value?.focus(); return }
    const index = controls.indexOf(document.activeElement as HTMLElement)
    if (event.shiftKey ? index <= 0 : index === controls.length - 1 || index < 0) {
      event.preventDefault(); controls[event.shiftKey ? controls.length - 1 : 0]?.focus()
    }
  }
}
</script>

<style scoped>
.global-confirm-overlay {
  position: fixed;
  inset: 0;
  z-index: 50;
  display: grid;
  place-items: center;
  grid-template: minmax(0, 1fr) / minmax(0, 1fr);
  padding: max(16px, env(safe-area-inset-top)) max(16px, env(safe-area-inset-right))
           max(16px, env(safe-area-inset-bottom)) max(16px, env(safe-area-inset-left));
  background: var(--color-overlay);
  -webkit-backdrop-filter: blur(6px);
  backdrop-filter: blur(6px);
}

.global-confirm-dialog {
  --inset: clamp(18px, 5vw, 24px);
  width: min(100%, 392px);
  max-height: 100%;
  overflow-y: auto;
  overscroll-behavior: contain;
  padding: var(--inset) var(--inset) 0;
  border-radius: var(--radius-xl);
  background: var(--color-surface-elevated);
  box-shadow: var(--shadow-elevated);
  text-align: left;
}

.confirm-heading {
  display: flex;
  align-items: center;
  gap: 12px;
}

.confirm-title { color: var(--color-text-primary); }

.confirm-icon {
  display: grid;
  place-items: center;
  flex: none;
  width: 38px;
  height: 38px;
  border-radius: var(--radius-md);
  background: var(--role-accent-soft);
  color: var(--color-brand);
}

.confirm-icon.warning {
  background: var(--color-accent-red-bg);
  color: var(--color-accent-red);
}

.confirm-desc {
  margin: 14px 0 0;
  color: var(--color-text-secondary);
  font-size: 13.5px;
  line-height: 1.7;
  text-wrap: pretty;
  overflow-wrap: anywhere;
}

.confirm-actions {
  position: sticky;
  bottom: 0;
  display: flex;
  gap: 10px;
  margin-top: 20px;
  padding: 16px 0 var(--inset);
  border-top: 1px solid var(--color-border);
  background: var(--color-surface-elevated);
}

/* Soften the cut edge when a long description scrolls behind the actions. */
.confirm-actions::before {
  content: "";
  position: absolute;
  inset: -13px 0 auto;
  height: 12px;
  background: linear-gradient(transparent, var(--color-surface-elevated));
  pointer-events: none;
}

.btn-cancel,
.btn-confirm {
  flex: 1;
  display: flex;
  align-items: center;
  justify-content: center;
  gap: 6px;
  min-width: 0;
  min-height: 44px;
  padding: 8px;
  border: 1px solid transparent;
  border-radius: var(--radius-md);
  font-size: 14px;
  font-weight: 600;
  cursor: pointer;
}

.btn-cancel {
  border-color: var(--color-border);
  background: var(--color-surface-elevated);
  color: var(--color-text-secondary);
}

.btn-confirm {
  background: var(--color-accent-red);
  color: var(--color-surface-elevated);
}

.btn-confirm.primary { background: var(--color-brand); }
.confirm-actions button:disabled { opacity: .6; cursor: not-allowed; }
.confirm-actions button:focus-visible { outline: 2px solid var(--color-brand); outline-offset: 3px; }
.confirm-actions button:active:not(:disabled) { box-shadow: inset var(--shadow-active); }

.btn-confirm .global-spinner {
  width: 15px;
  height: 15px;
  flex: none;
  border-color: color-mix(in srgb, currentColor 35%, transparent);
  border-top-color: currentColor;
}

@media (max-height: 480px) {
  .global-confirm-dialog { --inset: 16px; width: min(100%, 540px); }
  .confirm-icon { width: 32px; height: 32px; }
  .confirm-desc { margin-top: 10px; line-height: 1.55; }
  .confirm-actions { margin-top: 14px; padding-top: 12px; }
}

@media (hover: hover) {
  .btn-cancel:hover:not(:disabled) { border-color: var(--color-border-hover); background: var(--color-surface); }
  .btn-confirm:hover:not(:disabled) { background: color-mix(in srgb, var(--color-accent-red) 86%, var(--color-text-primary)); }
  .btn-confirm.primary:hover:not(:disabled) { background: var(--color-brand-light); }
}

@media (prefers-reduced-motion: no-preference) {
  .confirm-actions button { transition: background-color .2s var(--ease-out-quart), border-color .2s var(--ease-out-quart); }
}

@media (prefers-reduced-motion: reduce) {
  .btn-confirm .global-spinner { animation: none; }
}
</style>
