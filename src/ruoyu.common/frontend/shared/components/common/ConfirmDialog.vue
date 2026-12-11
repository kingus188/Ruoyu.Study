<template>
  <Teleport to="body">
    <Transition name="global-modal">
      <div v-if="visible" class="global-confirm-overlay" @click="handleOverlayClick">
        <div ref="dialogRef" class="global-confirm-dialog" :class="dialogClass" :role="managedFocus ? 'dialog' : undefined" :aria-modal="managedFocus ? true : undefined" :aria-label="managedFocus ? title : undefined" :tabindex="managedFocus ? -1 : undefined" @click.stop @keydown="handleKeydown">
          <div v-if="icon" class="confirm-icon" :class="iconType">
            <svg width="24" height="24" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2">
              <template v-if="icon === 'warning'">
                <circle cx="12" cy="12" r="10"/>
                <line x1="12" y1="8" x2="12" y2="12"/>
                <line x1="12" y1="16" x2="12.01" y2="16"/>
              </template>
              <template v-else-if="icon === 'info'">
                <path d="M21 15v4a2 2 0 0 1-2 2H5a2 2 0 0 1-2-2v-4"/>
                <polyline points="17 8 12 3 7 8"/>
                <line x1="12" y1="3" x2="12" y2="15"/>
              </template>
            </svg>
          </div>
          <h3 class="dialog-title confirm-title">{{ title }}</h3>
          <p class="confirm-desc">{{ description }}</p>
          <slot name="extra" />
          <div class="confirm-actions">
            <button type="button" class="btn-cancel" :disabled="cancelDisabled" @click="handleCancel">取消</button>
            <button type="button" class="btn-confirm" :class="confirmBtnClass" :disabled="confirmDisabled" :aria-busy="confirmDisabled" @click="handleConfirm">
              {{ confirmDisabled ? confirmLoadingText : confirmText }}
            </button>
          </div>
        </div>
      </div>
    </Transition>
  </Teleport>
</template>

<script setup lang="ts">
import { nextTick, ref, watch, onBeforeUnmount } from 'vue'

const props = defineProps<{
  visible: boolean
  title: string
  description: string
  icon?: 'warning' | 'info' | null
  iconType?: string
  confirmText?: string
  confirmLoadingText?: string
  confirmDisabled?: boolean
  confirmBtnClass?: string
  dialogClass?: string
  cancelDisabled?: boolean
  managedFocus?: boolean
}>()

const emit = defineEmits<{
  confirm: []
  cancel: []
}>()

const handleConfirm = () => {
  if (!props.confirmDisabled) emit('confirm')
}

const handleCancel = () => {
  if (!props.cancelDisabled) emit('cancel')
}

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
  ;(focusable()[0] ?? dialogRef.value).focus()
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
  background: var(--color-overlay);
  backdrop-filter: blur(12px);
  z-index: 50;
  display: flex;
  align-items: center;
  justify-content: center;
  padding: 20px;
}

.global-confirm-dialog {
  width: 100%;
  max-width: 320px;
  background: var(--color-surface-elevated);
  border-radius: var(--radius-xl);
  padding: 28px;
  text-align: center;
  box-shadow: var(--shadow-elevated);
}

.confirm-icon {
  width: 48px;
  height: 48px;
  border-radius: 50%;
  display: flex;
  align-items: center;
  justify-content: center;
  margin: 0 auto 16px;
}

.confirm-icon.warning {
  background: var(--color-accent-yellow-bg);
  color: var(--color-accent-yellow);
}

.confirm-icon.info {
  background: var(--color-accent-blue-bg);
  color: var(--color-accent-blue);
}

.confirm-title { margin-bottom: 8px; }

.confirm-desc {
  font-size: 13px;
  color: var(--color-text-tertiary);
  margin-bottom: 24px;
  line-height: 1.5;
  /* Keeps a lone character or two from wrapping onto the last line. */
  text-wrap: pretty;
}

.confirm-actions {
  display: flex;
  gap: 10px;
}

.btn-cancel,
.btn-confirm {
  flex: 1;
  height: 44px;
  border-radius: var(--radius-md);
  font-size: 14px;
  font-weight: 500;
  cursor: pointer;
  transition: all 0.3s var(--ease-out-quart);
  border: none;
  display: flex;
  align-items: center;
  justify-content: center;
  gap: 6px;
}

.btn-cancel {
  background: var(--color-surface-subtle);
  color: var(--color-text-secondary);
}

.btn-cancel:hover {
  background: var(--color-border);
}

.btn-confirm {
  background: var(--color-accent-red-bg);
  color: var(--color-accent-red);
}

.btn-confirm:hover:not(:disabled) {
  background: var(--color-accent-red-border);
}

.btn-confirm:disabled {
  opacity: 0.6;
  cursor: not-allowed;
}
.btn-cancel:disabled { opacity: .6; cursor: not-allowed; }

.btn-confirm.primary {
  background: var(--color-brand);
  color: var(--color-surface-elevated);
}

.btn-confirm.primary:hover:not(:disabled) {
  background: var(--color-brand-light);
  transform: translateY(-1px);
  box-shadow: 0 8px 20px -5px color-mix(in srgb, var(--color-brand) 20%, transparent);
}
</style>
