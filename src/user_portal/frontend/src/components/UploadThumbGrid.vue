<template>
  <div class="upload-grid">
    <div
      v-for="(img, idx) in items"
      :key="img.previewUrl"
      class="upload-thumb"
      :class="`is-${img.status}`"
    >
      <img :src="img.previewUrl" :alt="`第 ${number(idx)} 张`" />
      <span class="thumb-index" aria-hidden="true">{{ number(idx) }}</span>
      <span v-if="img.status === 'uploading'" class="thumb-status uploading" role="status">
        <span class="status-spinner" aria-hidden="true"></span>
        <span>上传中</span>
      </span>
      <button
        v-else-if="img.status === 'error'"
        type="button"
        class="thumb-status error"
        :disabled="disabled"
        :aria-label="`第 ${number(idx)} 张上传失败，重新上传`"
        @click="emit('retry', idx)"
      >
        <svg width="16" height="16" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true">
          <polyline points="23 4 23 10 17 10"/>
          <path d="M20.49 15a9 9 0 1 1-2.12-9.36L23 10"/>
        </svg>
        <span>上传失败</span>
        <span class="thumb-status-action">点按重试</span>
      </button>
      <span v-else-if="img.status === 'done'" class="thumb-done" role="img" aria-label="已上传">
        <svg width="12" height="12" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="3" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true">
          <polyline points="20 6 9 17 4 12"/>
        </svg>
      </span>
      <button
        type="button"
        class="thumb-remove"
        :aria-label="`移除第 ${number(idx)} 张`"
        :disabled="disabled || img.status === 'uploading'"
        @click="emit('remove', idx)"
      >
        <svg width="12" height="12" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2.6" stroke-linecap="round" aria-hidden="true">
          <line x1="18" y1="6" x2="6" y2="18"/>
          <line x1="6" y1="6" x2="18" y2="18"/>
        </svg>
      </button>
    </div>
    <button
      v-if="canAdd"
      type="button"
      class="thumb-add"
      :disabled="disabled"
      @click="emit('add')"
    >
      <svg width="22" height="22" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.6" stroke-linecap="round" aria-hidden="true">
        <line x1="12" y1="5" x2="12" y2="19"/>
        <line x1="5" y1="12" x2="19" y2="12"/>
      </svg>
      <span>继续添加</span>
    </button>
  </div>
</template>

<script setup lang="ts">
import type { UploadItem } from '@/composables/useHomeworkSubmission'

const props = withDefaults(defineProps<{
  items: UploadItem[]
  /** Number shown on the first picture; appended pictures continue after the submitted ones. */
  startNumber?: number
  canAdd: boolean
  disabled?: boolean
}>(), { startNumber: 1, disabled: false })

const emit = defineEmits<{
  add: []
  remove: [index: number]
  retry: [index: number]
}>()

const number = (idx: number) => props.startNumber + idx
</script>

<style scoped>
.upload-grid {
  display: grid;
  grid-template-columns: repeat(auto-fill, minmax(88px, 1fr));
  gap: 10px;
}

.upload-thumb {
  position: relative;
  aspect-ratio: 1;
  border-radius: 10px;
  overflow: hidden;
  border: 1px solid var(--color-border);
  background: var(--color-surface-subtle);
}

.upload-thumb.is-error {
  border-color: var(--color-accent-red);
}

.upload-thumb img {
  width: 100%;
  height: 100%;
  object-fit: cover;
  display: block;
}

.thumb-index {
  position: absolute;
  top: 6px;
  left: 6px;
  z-index: 1;
  display: inline-flex;
  align-items: center;
  justify-content: center;
  min-width: 20px;
  height: 20px;
  padding: 0 6px;
  box-sizing: border-box;
  border-radius: 999px;
  background: color-mix(in srgb, var(--color-text-primary) 72%, transparent);
  color: var(--color-surface-elevated);
  font-size: 11px;
  font-weight: 600;
  line-height: 1;
  font-variant-numeric: tabular-nums;
  pointer-events: none;
}

.thumb-status {
  position: absolute;
  inset: 0;
  display: flex;
  flex-direction: column;
  align-items: center;
  justify-content: center;
  gap: 4px;
  padding: 0;
  border: none;
  color: var(--color-surface-elevated);
  font-family: inherit;
  font-size: 12px;
  font-weight: 600;
  line-height: 1.2;
}

.thumb-status.uploading {
  background: color-mix(in srgb, var(--color-text-primary) 48%, transparent);
}

.thumb-status.error {
  background: color-mix(in srgb, var(--color-accent-red) 82%, transparent);
  cursor: pointer;
}

.thumb-status.error:disabled {
  cursor: not-allowed;
}

.thumb-status-action {
  font-size: 11px;
  font-weight: 400;
  opacity: 0.9;
}

.status-spinner {
  width: 18px;
  height: 18px;
  border: 2px solid color-mix(in srgb, var(--color-surface-elevated) 35%, transparent);
  border-top-color: var(--color-surface-elevated);
  border-radius: 50%;
  animation: thumb-spin 0.7s linear infinite;
}

.thumb-done {
  position: absolute;
  right: 6px;
  bottom: 6px;
  display: inline-flex;
  align-items: center;
  justify-content: center;
  width: 20px;
  height: 20px;
  border-radius: 50%;
  background: var(--color-brand);
  color: var(--color-surface-elevated);
  pointer-events: none;
}

/* 24px visible, 40px to the finger. */
.thumb-remove {
  position: absolute;
  top: 4px;
  right: 4px;
  z-index: 1;
  width: 24px;
  height: 24px;
  padding: 0;
  border-radius: 50%;
  background: color-mix(in srgb, var(--color-text-primary) 72%, transparent);
  color: var(--color-surface-elevated);
  border: none;
  cursor: pointer;
  display: flex;
  align-items: center;
  justify-content: center;
  transition: background 0.2s var(--ease-out-quart);
}

.thumb-remove::before {
  content: '';
  position: absolute;
  inset: -8px;
}

.thumb-remove:hover:not(:disabled) {
  background: var(--color-accent-red);
}

.thumb-remove:disabled {
  opacity: 0.4;
  cursor: not-allowed;
}

.thumb-add {
  aspect-ratio: 1;
  border: 1.5px dashed var(--color-border-hover);
  border-radius: 10px;
  background: var(--color-surface);
  display: flex;
  flex-direction: column;
  align-items: center;
  justify-content: center;
  gap: 4px;
  cursor: pointer;
  color: var(--color-text-muted);
  font-family: inherit;
  font-size: 12px;
  transition: border-color 0.2s var(--ease-out-quart), color 0.2s var(--ease-out-quart), background 0.2s var(--ease-out-quart);
}

.thumb-add:hover:not(:disabled) {
  border-color: var(--color-brand);
  color: var(--color-brand);
  background: var(--color-surface-subtle);
}

.thumb-add:disabled {
  opacity: 0.5;
  cursor: not-allowed;
}

@keyframes thumb-spin {
  to { transform: rotate(360deg); }
}

@media (prefers-reduced-motion: reduce) {
  .status-spinner {
    animation-duration: 1.6s;
  }
}
</style>
