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
              cx="16" cy="16" r="12" fill="none" stroke="#ffffff"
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
  background: #f5f5f4;
  border: 1.5px solid #e7e5e4;
  transition: all 0.3s cubic-bezier(0.4, 0, 0.2, 1);
}

.preview-item:hover {
  transform: translateY(-2px);
  box-shadow: 0 8px 20px -6px rgba(68, 64, 60, 0.1);
}

.preview-item.uploading {
  opacity: 0.8;
}

.preview-item.success {
  border-color: #86efac;
  box-shadow: 0 0 0 1px rgba(34, 197, 94, 0.1);
}

.preview-item.error {
  border-color: #fca5a5;
  box-shadow: 0 0 0 1px rgba(220, 38, 38, 0.1);
}

.preview-item.duplicate {
  border-color: #fca5a5;
}

.preview-item.checking {
  border-color: #d6d3d1;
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
  background: rgba(68, 64, 60, 0.6);
  border: none;
  border-radius: 50%;
  cursor: pointer;
  display: flex;
  align-items: center;
  justify-content: center;
  color: #ffffff;
  opacity: 0;
  transform: scale(0.8);
  transition: all 0.25s cubic-bezier(0.4, 0, 0.2, 1);
  padding: 0;
  z-index: 2;
}

.preview-item:hover .preview-remove {
  opacity: 1;
  transform: scale(1);
}

.preview-remove:hover {
  background: rgba(68, 64, 60, 0.85);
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
  background: rgba(68, 64, 60, 0.25);
  color: #ffffff;
}

.status-overlay.duplicate {
  background: rgba(220, 38, 38, 0.55);
  color: #ffffff;
}

.overlay-text {
  font-size: 12px;
  font-weight: 500;
}

.spinner {
  width: 20px;
  height: 20px;
  border: 2px solid rgba(255, 255, 255, 0.3);
  border-top-color: #ffffff;
  border-radius: 50%;
  animation: spin 0.8s linear infinite;
}

@keyframes spin {
  to { transform: rotate(360deg); }
}

.duplicate-hint {
  position: absolute;
  bottom: 0;
  left: 0;
  right: 0;
  padding: 4px 6px;
  background: rgba(220, 38, 38, 0.8);
  color: #ffffff;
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
  background: rgba(68, 64, 60, 0.35);
  backdrop-filter: blur(2px);
  z-index: 1;
}

.progress-ring {
  animation: pulse 1.5s ease-in-out infinite;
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
  background: #22c55e;
  color: #ffffff;
}

.status-badge.error {
  background: #ef4444;
  color: #ffffff;
}

.add-more {
  display: flex;
  flex-direction: column;
  align-items: center;
  justify-content: center;
  gap: 6px;
  cursor: pointer;
  border: 1.5px dashed #d6d3d1;
  background: #fafaf9;
  transition: all 0.3s cubic-bezier(0.4, 0, 0.2, 1);
}

.add-more:hover {
  border-color: #a8a29e;
  background: #f5f5f4;
  transform: translateY(-2px);
  box-shadow: 0 8px 20px -6px rgba(68, 64, 60, 0.08);
}

.add-more:active {
  transform: scale(0.96);
}

.add-icon {
  color: #a8a29e;
  stroke-linecap: round;
  stroke-linejoin: round;
  transition: all 0.3s ease;
}

.add-more:hover .add-icon {
  color: #78716c;
  transform: scale(1.1);
}

.add-text {
  font-size: 12px;
  color: #a8a29e;
  transition: color 0.3s ease;
}

.add-more:hover .add-text {
  color: #78716c;
}

.limit-reached {
  display: flex;
  flex-direction: column;
  align-items: center;
  justify-content: center;
  gap: 6px;
  cursor: pointer;
  border: 1.5px dashed #fecaca;
  background: #fef2f2;
  transition: all 0.3s cubic-bezier(0.4, 0, 0.2, 1);
}

.limit-reached:hover {
  background: #fee2e2;
  transform: translateY(-2px);
}

.limit-icon {
  color: #f87171;
}

.limit-text {
  font-size: 12px;
  color: #f87171;
  font-weight: 500;
}
</style>
