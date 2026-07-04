<template>
  <div class="preview-grid">
    <div
      v-for="(item, index) in imageList"
      :key="item.id"
      class="preview-item"
      :class="{
        uploading: item.status === 'uploading',
        success: item.status === 'success',
        error: item.status === 'error',
        duplicate: item.status === 'duplicate',
        checking: item.status === 'checking'
      }"
    >
      <img :src="item.previewUrl" alt="预览" class="preview-thumb" />
      <button
        v-if="item.status !== 'uploading'"
        class="preview-remove"
        @click="$emit('remove', index)"
        title="移除"
      >
        <svg width="14" height="14" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2.5">
          <line x1="18" y1="6" x2="6" y2="18"/>
          <line x1="6" y1="6" x2="18" y2="18"/>
        </svg>
      </button>

      <div v-if="item.status === 'checking'" class="status-overlay checking">
        <div class="spinner"></div>
        <span class="overlay-text">校验中</span>
      </div>

      <div v-if="item.status === 'uploading'" class="upload-progress">
        <div class="progress-ring">
          <svg width="32" height="32" viewBox="0 0 32 32">
            <circle cx="16" cy="16" r="12" fill="none" stroke="rgba(255,255,255,0.3)" stroke-width="2"/>
            <circle
              cx="16" cy="16" r="12" fill="none" stroke="var(--color-surface-elevated)"
              stroke-width="2"
              stroke-linecap="round"
              stroke-dasharray="75.4"
              :stroke-dashoffset="75.4 - (75.4 * item.progress / 100)"
              transform="rotate(-90 16 16)"
            />
          </svg>
        </div>
      </div>

      <div v-if="item.status === 'duplicate'" class="status-overlay duplicate">
        <svg width="20" height="20" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2">
          <circle cx="12" cy="12" r="10"/>
          <line x1="12" y1="8" x2="12" y2="12"/>
          <line x1="12" y1="16" x2="12.01" y2="16"/>
        </svg>
        <span class="overlay-text">已存在</span>
      </div>
      <div v-if="item.status === 'duplicate'" class="duplicate-hint">
        {{ item.duplicateHint }}
      </div>

      <div v-if="item.status === 'success'" class="status-badge success">
        <svg width="14" height="14" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2.5">
          <polyline points="20 6 9 17 4 12"/>
        </svg>
      </div>

      <div v-if="item.status === 'error'" class="status-badge error">
        <svg width="14" height="14" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2.5">
          <line x1="12" y1="8" x2="12" y2="12"/>
          <line x1="12" y1="16" x2="12.01" y2="16"/>
        </svg>
      </div>
    </div>

    <div
      v-if="imageList.length < maxCount"
      class="preview-item add-more"
      @click="$emit('add-more')"
    >
      <svg class="add-icon" width="28" height="28" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.5">
        <line x1="12" y1="5" x2="12" y2="19"/>
        <line x1="5" y1="12" x2="19" y2="12"/>
      </svg>
      <span class="add-text">添加</span>
    </div>

    <div
      v-else
      class="preview-item limit-reached"
      @click="$emit('limit-reached')"
    >
      <svg class="limit-icon" width="28" height="28" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.5">
        <circle cx="12" cy="12" r="10"/>
        <line x1="12" y1="8" x2="12" y2="12"/>
        <line x1="12" y1="16" x2="12.01" y2="16"/>
      </svg>
      <span class="limit-text">已满</span>
    </div>
  </div>
</template>

<script setup lang="ts">
export interface ImageItem {
  id: string
  file: File
  previewUrl: string
  status: 'checking' | 'pending' | 'uploading' | 'success' | 'error' | 'duplicate'
  progress: number
  hash: string | null
  duplicateHint: string
}

defineProps<{
  imageList: ImageItem[]
  maxCount: number
}>()

defineEmits<{
  remove: [index: number]
  'add-more': []
  'limit-reached': []
}>()
</script>

<style scoped>
.preview-grid {
  display: grid;
  grid-template-columns: repeat(3, 1fr);
  gap: 10px;
}

.preview-item {
  position: relative;
  aspect-ratio: 1;
  border-radius: 14px;
  overflow: hidden;
  background: var(--color-surface-subtle);
  border: 1.5px solid var(--color-border);
  transition: all 0.3s var(--ease-out-quart);
}

.preview-item:hover {
  transform: translateY(-2px);
  box-shadow: 0 8px 20px -6px color-mix(in srgb, var(--color-brand) 10%, transparent);
}

.preview-item.uploading {
  opacity: 0.8;
}

.preview-item.success {
  border-color: var(--color-accent-green-border);
  box-shadow: 0 0 0 1px color-mix(in srgb, var(--color-accent-green) 10%, transparent);
}

.preview-item.error {
  border-color: var(--color-accent-red-border);
  box-shadow: 0 0 0 1px color-mix(in srgb, var(--color-accent-red) 10%, transparent);
}

.preview-item.duplicate {
  border-color: var(--color-accent-red-border);
}

.preview-item.checking {
  border-color: var(--color-border-hover);
}

.preview-thumb {
  width: 100%;
  height: 100%;
  object-fit: cover;
  display: block;
}

.preview-remove {
  position: absolute;
  top: 6px;
  right: 6px;
  width: 24px;
  height: 24px;
  background: color-mix(in srgb, var(--color-brand) 60%, transparent);
  border: none;
  border-radius: 50%;
  cursor: pointer;
  display: flex;
  align-items: center;
  justify-content: center;
  color: var(--color-surface-elevated);
  opacity: 0;
  transform: scale(0.8);
  transition: all 0.2s var(--ease-out-quart);
  padding: 0;
  z-index: 2;
}

.preview-item:hover .preview-remove {
  opacity: 1;
  transform: scale(1);
}

.preview-remove:hover {
  background: color-mix(in srgb, var(--color-brand) 85%, transparent);
  transform: scale(1.1);
}

.preview-remove:active {
  transform: scale(0.9);
}

.status-overlay {
  position: absolute;
  inset: 0;
  display: flex;
  flex-direction: column;
  align-items: center;
  justify-content: center;
  gap: 6px;
  backdrop-filter: blur(2px);
  z-index: 1;
}

.status-overlay.checking {
  background: color-mix(in srgb, var(--color-brand) 25%, transparent);
  color: var(--color-surface-elevated);
}

.status-overlay.duplicate {
  background: color-mix(in srgb, var(--color-accent-red) 55%, transparent);
  color: var(--color-surface-elevated);
}

.overlay-text {
  font-size: 12px;
  font-weight: 500;
}

.spinner {
  width: 20px;
  height: 20px;
  border: 2px solid color-mix(in srgb, var(--color-surface-elevated) 30%, transparent);
  border-top-color: var(--color-surface-elevated);
  border-radius: 50%;
  animation: globalSpin 0.8s linear infinite;
}

@keyframes globalSpin {
  to { transform: rotate(360deg); }
}

.duplicate-hint {
  position: absolute;
  bottom: 0;
  left: 0;
  right: 0;
  padding: 4px 6px;
  background: color-mix(in srgb, var(--color-accent-red) 80%, transparent);
  color: var(--color-surface-elevated);
  font-size: 10px;
  text-align: center;
  white-space: nowrap;
  overflow: hidden;
  text-overflow: ellipsis;
  z-index: 1;
}

.upload-progress {
  position: absolute;
  inset: 0;
  display: flex;
  align-items: center;
  justify-content: center;
  background: color-mix(in srgb, var(--color-brand) 35%, transparent);
  backdrop-filter: blur(2px);
  z-index: 1;
}

.progress-ring {
  animation: pulse 1.5s var(--ease-in-out-quart) infinite;
}

@keyframes pulse {
  0%, 100% { transform: scale(1); }
  50% { transform: scale(1.05); }
}

.status-badge {
  position: absolute;
  top: 6px;
  right: 6px;
  width: 22px;
  height: 22px;
  border-radius: 50%;
  display: flex;
  align-items: center;
  justify-content: center;
  z-index: 1;
}

.status-badge.success {
  background: var(--color-accent-green);
  color: var(--color-surface-elevated);
}

.status-badge.error {
  background: var(--color-accent-red);
  color: var(--color-surface-elevated);
}

.add-more {
  display: flex;
  flex-direction: column;
  align-items: center;
  justify-content: center;
  gap: 6px;
  cursor: pointer;
  border: 1.5px dashed var(--color-border-hover);
  background: var(--color-surface);
  transition: all 0.3s var(--ease-out-quart);
}

.add-more:hover {
  border-color: var(--color-text-muted);
  background: var(--color-surface-subtle);
  transform: translateY(-2px);
  box-shadow: 0 8px 20px -6px color-mix(in srgb, var(--color-brand) 8%, transparent);
}

.add-more:active {
  transform: scale(0.96);
}

.add-icon {
  color: var(--color-text-muted);
  stroke-linecap: round;
  stroke-linejoin: round;
  transition: all 0.3s var(--ease-out-quart);
}

.add-more:hover .add-icon {
  color: var(--color-text-tertiary);
  transform: scale(1.1);
}

.add-text {
  font-size: 12px;
  color: var(--color-text-muted);
  transition: color 0.3s var(--ease-out-quart);
}

.add-more:hover .add-text {
  color: var(--color-text-tertiary);
}

.limit-reached {
  display: flex;
  flex-direction: column;
  align-items: center;
  justify-content: center;
  gap: 6px;
  cursor: pointer;
  border: 1.5px dashed var(--color-accent-red-border);
  background: var(--color-accent-red-bg);
  transition: all 0.3s var(--ease-out-quart);
}

.limit-reached:hover {
  background: color-mix(in srgb, var(--color-accent-red-bg) 80%, transparent);
  transform: translateY(-2px);
}

.limit-icon {
  color: var(--color-accent-red);
}

.limit-text {
  font-size: 12px;
  color: var(--color-accent-red);
  font-weight: 500;
}
</style>
