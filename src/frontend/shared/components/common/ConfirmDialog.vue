<template>
  <Teleport to="body">
    <Transition name="global-modal">
      <div v-if="visible" class="global-confirm-overlay" @click="handleOverlayClick">
        <div class="global-confirm-dialog" :class="dialogClass" @click.stop>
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
          <h3 class="confirm-title">{{ title }}</h3>
          <p class="confirm-desc">{{ description }}</p>
          <slot name="extra" />
          <div class="confirm-actions">
            <button class="btn-cancel" @click="handleCancel">取消</button>
            <button class="btn-confirm" :class="confirmBtnClass" :disabled="confirmDisabled" @click="handleConfirm">
              {{ confirmDisabled ? confirmLoadingText : confirmText }}
            </button>
          </div>
        </div>
      </div>
    </Transition>
  </Teleport>
</template>

<script setup lang="ts">
defineProps<{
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
}>()

const emit = defineEmits<{
  confirm: []
  cancel: []
}>()

const handleConfirm = () => {
  emit('confirm')
}

const handleCancel = () => {
  emit('cancel')
}

const handleOverlayClick = (e: MouseEvent) => {
  if (e.target === e.currentTarget) {
    emit('cancel')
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

.confirm-title {
  font-size: 17px;
  font-weight: 600;
  color: var(--color-text-primary);
  margin-bottom: 8px;
}

.confirm-desc {
  font-size: 13px;
  color: var(--color-text-tertiary);
  margin-bottom: 24px;
  line-height: 1.5;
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
