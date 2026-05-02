<template>
  <AppLayout active-tab="upload">
    <div class="tab-panel tab-panel-upload">
      <div class="upload-preview-panel">
        <div class="preview-grid">
          <div class="preview-item success">
            <div class="preview-thumb" style="background:linear-gradient(135deg,#dbeafe,#bfdbfe)"></div>
            <button class="preview-remove"><svg width="14" height="14" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2.5"><line x1="18" y1="6" x2="6" y2="18"/><line x1="6" y1="6" x2="18" y2="18"/></svg></button>
            <div class="status-badge success"><svg width="14" height="14" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2.5"><polyline points="20 6 9 17 4 12"/></svg></div>
          </div>
          <div class="preview-item checking">
            <div class="preview-thumb" style="background:linear-gradient(135deg,#dcfce7,#bbf7d0)"></div>
            <button class="preview-remove"><svg width="14" height="14" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2.5"><line x1="18" y1="6" x2="6" y2="18"/><line x1="6" y1="6" x2="18" y2="18"/></svg></button>
            <div class="status-overlay checking"><div class="spinner"></div><span class="overlay-text">校验中</span></div>
          </div>
          <div class="preview-item duplicate">
            <div class="preview-thumb" style="background:linear-gradient(135deg,#fef9c3,#fde047)"></div>
            <button class="preview-remove"><svg width="14" height="14" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2.5"><line x1="18" y1="6" x2="6" y2="18"/><line x1="6" y1="6" x2="18" y2="18"/></svg></button>
            <div class="status-overlay duplicate"><svg width="20" height="20" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2"><circle cx="12" cy="12" r="10"/><line x1="12" y1="8" x2="12" y2="12"/><line x1="12" y1="16" x2="12.01" y2="16"/></svg><span class="overlay-text">已存在</span></div>
            <div class="duplicate-hint">已存在于 2024-03-15</div>
          </div>
          <div class="preview-item error">
            <div class="preview-thumb" style="background:linear-gradient(135deg,#fee2e2,#fecaca)"></div>
            <button class="preview-remove"><svg width="14" height="14" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2.5"><line x1="18" y1="6" x2="6" y2="18"/><line x1="6" y1="6" x2="18" y2="18"/></svg></button>
            <div class="status-badge error"><svg width="14" height="14" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2.5"><line x1="12" y1="8" x2="12" y2="12"/><line x1="12" y1="16" x2="12.01" y2="16"/></svg></div>
          </div>
          <div class="preview-item uploading">
            <div class="preview-thumb" style="background:linear-gradient(135deg,#f3e8ff,#d8b4fe)"></div>
            <div class="upload-progress"><div class="progress-ring"><svg width="32" height="32" viewBox="0 0 32 32"><circle cx="16" cy="16" r="12" fill="none" stroke="rgba(255,255,255,0.3)" stroke-width="2"/><circle cx="16" cy="16" r="12" fill="none" stroke="#ffffff" stroke-width="2" stroke-linecap="round" stroke-dasharray="75.4" stroke-dashoffset="20" transform="rotate(-90 16 16)"/></svg></div></div>
          </div>
          <div class="preview-item add-more">
            <svg class="add-icon" width="28" height="28" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.5"><line x1="12" y1="5" x2="12" y2="19"/><line x1="5" y1="12" x2="19" y2="12"/></svg>
            <span class="add-text">添加</span>
          </div>
        </div>
        <div class="count-bar-wrapper">
          <div class="count-bar-track"><div class="count-bar-fill" style="width:55%"></div></div>
          <div class="count-bar-label"><span class="count-current">5</span><span class="count-separator">/</span><span class="count-max">9</span></div>
        </div>
        <div class="upload-actions">
          <div class="action-buttons">
            <button class="btn-secondary">清空</button>
            <button class="btn-primary">上传 2 张图片</button>
          </div>
          <div class="duplicate-banner">
            <svg width="14" height="14" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2"><circle cx="12" cy="12" r="10"/><line x1="12" y1="8" x2="12" y2="12"/><line x1="12" y1="16" x2="12.01" y2="16"/></svg>
            <span>存在重复图片，请移除标记为「已存在」的图片后再上传</span>
          </div>
        </div>
      </div>
    </div>
  </AppLayout>
</template>

<script setup>
import AppLayout from '../components/AppLayout.vue'
</script>

<style scoped>
.tab-panel {
  display: flex;
  flex-direction: column;
  align-items: center;
  width: 100%;
  padding: 0 16px;
}

.tab-panel-upload {
  margin-top: 24px;
}

.upload-preview-panel {
  display: flex;
  flex-direction: column;
  gap: 16px;
  width: 100%;
  max-width: min(360px, 92vw);
}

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

.preview-item.uploading {
  opacity: 0.8;
}

.preview-item.success {
  border-color: #86efac;
}

.preview-item.error {
  border-color: #fca5a5;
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
  to {
    transform: rotate(360deg);
  }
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
  0%, 100% {
    transform: scale(1);
  }
  50% {
    transform: scale(1.05);
  }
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
}

.add-more:hover {
  border-color: #a8a29e;
  background: #f5f5f4;
}

.add-icon {
  color: #a8a29e;
  stroke-linecap: round;
  stroke-linejoin: round;
}

.add-more:hover .add-icon {
  color: #78716c;
}

.add-text {
  font-size: 12px;
  color: #a8a29e;
}

.add-more:hover .add-text {
  color: #78716c;
}

.count-bar-wrapper {
  display: flex;
  align-items: center;
  gap: 12px;
  padding: 0 4px;
}

.count-bar-track {
  flex: 1;
  height: 6px;
  background: #f5f5f4;
  border-radius: 100px;
  overflow: hidden;
}

.count-bar-fill {
  height: 100%;
  background: linear-gradient(90deg, #a8a29e, #57534e);
  border-radius: 100px;
  transition: width 0.5s cubic-bezier(0.4, 0, 0.2, 1);
}

.count-bar-label {
  display: flex;
  align-items: center;
  gap: 2px;
  font-size: 13px;
  font-weight: 500;
  color: #78716c;
  white-space: nowrap;
}

.count-current {
  color: #44403c;
  font-weight: 600;
}

.count-separator {
  color: #a8a29e;
}

.count-max {
  color: #a8a29e;
}

.upload-actions {
  display: flex;
  flex-direction: column;
  gap: 12px;
  padding: 0 4px;
}

.action-buttons {
  display: flex;
  gap: 10px;
}

.btn-secondary, .btn-primary {
  height: 44px;
  border-radius: 12px;
  font-size: 14px;
  font-weight: 500;
  cursor: pointer;
  transition: all 0.3s cubic-bezier(0.4, 0, 0.2, 1);
  border: none;
  flex: 1;
  letter-spacing: 0.02em;
}

.btn-secondary {
  background: #f5f5f4;
  color: #57534e;
  border: 1px solid #e7e5e4;
}

.btn-secondary:hover {
  background: #e7e5e4;
}

.btn-primary {
  background: #44403c;
  color: #ffffff;
}

.btn-primary:hover:not(:disabled) {
  background: #57534e;
  transform: translateY(-1px);
  box-shadow: 0 8px 20px -5px rgba(68, 64, 60, 0.2);
}

.duplicate-banner {
  display: flex;
  align-items: center;
  gap: 8px;
  padding: 10px 14px;
  background: #fef2f2;
  border: 1px solid #fecaca;
  border-radius: 10px;
  font-size: 12px;
  color: #991b1b;
}

.duplicate-banner svg {
  flex-shrink: 0;
  color: #dc2626;
}

@container device (min-width: 768px) {
  .tab-panel-upload {
    margin-top: 0;
  }
}
</style>
