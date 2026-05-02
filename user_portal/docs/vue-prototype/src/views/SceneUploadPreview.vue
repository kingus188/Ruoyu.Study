<template>
  <div class="app-container">
    <FloatingParticles />
    <div class="top-header-area">
      <BrandHeader />
      <div class="current-student-bar">
        <div class="student-bar-content">
          <div class="student-bar-info"><span class="student-bar-name">张小明</span></div>
          <div class="student-bar-action">
            <span>切换</span>
            <svg width="12" height="12" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2.5"><polyline points="9 18 15 12 9 6"/></svg>
          </div>
        </div>
      </div>
      <div class="page-tabs">
        <button class="tab-btn active">
          <svg width="16" height="16" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2"><path d="M21 15v4a2 2 0 0 1-2 2H5a2 2 0 0 1-2-2v-4"/><polyline points="17 8 12 3 7 8"/><line x1="12" y1="3" x2="12" y2="15"/></svg>
          <span>上传</span>
        </button>
        <button class="tab-btn">
          <svg width="16" height="16" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2"><line x1="8" y1="6" x2="21" y2="6"/><line x1="8" y1="12" x2="21" y2="12"/><line x1="8" y1="18" x2="21" y2="18"/><line x1="3" y1="6" x2="3.01" y2="6"/><line x1="3" y1="12" x2="3.01" y2="12"/><line x1="3" y1="18" x2="3.01" y2="18"/></svg>
          <span>错题本</span>
        </button>
      </div>
    </div>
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
  </div>
</template>

<script setup>
import BrandHeader from '../components/BrandHeader.vue'
import FloatingParticles from '../components/FloatingParticles.vue'
</script>

<style scoped>
.app-container {
  display: flex; flex-direction: column; align-items: center; justify-content: flex-start;
  min-height: 100vh; min-height: 100dvh; position: relative;
  padding-top: max(24px, 4vh); padding-bottom: 40px; gap: 0;
  background-color: #fafaf9;
  background-image: radial-gradient(ellipse at 50% 50%, rgba(245, 243, 240, 0.5) 0%, transparent 70%);
}
.top-header-area { display: flex; flex-direction: column; align-items: center; width: 100%; }
.current-student-bar { margin-bottom: 12px; z-index: 10; padding: 0 16px; width: 100%; display: flex; justify-content: center; pointer-events: none; }
.student-bar-content { display: flex; align-items: center; gap: 10px; padding: 8px 16px; background: rgba(255,255,255,0.85); backdrop-filter: blur(12px); -webkit-backdrop-filter: blur(12px); border: 1px solid rgba(231,229,228,0.6); border-radius: 100px; box-shadow: 0 2px 12px rgba(68,64,60,0.06); pointer-events: auto; cursor: default; max-width: min(360px,85vw); }
.student-bar-info { display: flex; align-items: center; min-width: 0; }
.student-bar-name { font-size: 13px; font-weight: 600; color: #44403c; white-space: nowrap; }
.student-bar-action { display: flex; align-items: center; gap: 2px; margin-left: 4px; padding: 3px 10px; background: #f5f5f4; border-radius: 100px; font-size: 11px; color: #78716c; font-weight: 500; white-space: nowrap; }
.page-tabs { position: relative; display: flex; gap: 8px; padding: 4px; background: rgba(255,255,255,0.8); backdrop-filter: blur(12px); -webkit-backdrop-filter: blur(12px); border: 1px solid rgba(231,229,228,0.6); border-radius: 14px; box-shadow: 0 2px 12px rgba(68,64,60,0.04); z-index: 10; }
.tab-btn { display: flex; align-items: center; justify-content: center; gap: 6px; padding: 8px 0; width: 96px; border: none; background: transparent; border-radius: 10px; font-size: 13px; font-weight: 500; color: #78716c; cursor: pointer; transition: all 0.3s cubic-bezier(0.4, 0, 0.2, 1); white-space: nowrap; }
.tab-btn:hover { color: #57534e; background: rgba(245,245,244,0.6); }
.tab-btn.active { background: #44403c; color: #ffffff; box-shadow: 0 2px 8px rgba(68,64,60,0.15); }
.tab-btn svg { stroke-linecap: round; stroke-linejoin: round; }
.tab-panel { display: flex; flex-direction: column; align-items: center; width: 100%; padding: 0 16px; }
.tab-panel-upload { margin-top: 24px; }

.upload-preview-panel { display: flex; flex-direction: column; gap: 16px; width: min(360px,92vw); }
.preview-grid { display: grid; grid-template-columns: repeat(3, 1fr); gap: 10px; }
.preview-item { position: relative; aspect-ratio: 1; border-radius: 14px; overflow: hidden; background: #f5f5f4; border: 1.5px solid #e7e5e4; transition: all 0.3s cubic-bezier(0.4, 0, 0.2, 1); }
.preview-item.uploading { opacity: 0.8; }
.preview-item.success { border-color: #86efac; }
.preview-item.error { border-color: #fca5a5; }
.preview-item.duplicate { border-color: #fca5a5; }
.preview-item.checking { border-color: #d6d3d1; }
.preview-thumb { width: 100%; height: 100%; object-fit: cover; display: block; }
.preview-remove { position: absolute; top: 6px; right: 6px; width: 24px; height: 24px; background: rgba(68,64,60,0.6); border: none; border-radius: 50%; cursor: pointer; display: flex; align-items: center; justify-content: center; color: #ffffff; opacity: 0; transform: scale(0.8); transition: all 0.25s cubic-bezier(0.4, 0, 0.2, 1); padding: 0; z-index: 2; }
.preview-item:hover .preview-remove { opacity: 1; transform: scale(1); }
.status-overlay { position: absolute; inset: 0; display: flex; flex-direction: column; align-items: center; justify-content: center; gap: 6px; backdrop-filter: blur(2px); z-index: 1; }
.status-overlay.checking { background: rgba(68,64,60,0.25); color: #ffffff; }
.status-overlay.duplicate { background: rgba(220,38,38,0.55); color: #ffffff; }
.overlay-text { font-size: 12px; font-weight: 500; }
.spinner { width: 20px; height: 20px; border: 2px solid rgba(255,255,255,0.3); border-top-color: #ffffff; border-radius: 50%; animation: spin 0.8s linear infinite; }
@keyframes spin { to { transform: rotate(360deg); } }
.duplicate-hint { position: absolute; bottom: 0; left: 0; right: 0; padding: 4px 6px; background: rgba(220,38,38,0.8); color: #ffffff; font-size: 10px; text-align: center; white-space: nowrap; overflow: hidden; text-overflow: ellipsis; z-index: 1; }
.upload-progress { position: absolute; inset: 0; display: flex; align-items: center; justify-content: center; background: rgba(68,64,60,0.35); backdrop-filter: blur(2px); z-index: 1; }
.progress-ring { animation: pulse 1.5s ease-in-out infinite; }
@keyframes pulse { 0%, 100% { transform: scale(1); } 50% { transform: scale(1.05); } }
.status-badge { position: absolute; top: 6px; right: 6px; width: 22px; height: 22px; border-radius: 50%; display: flex; align-items: center; justify-content: center; z-index: 1; }
.status-badge.success { background: #22c55e; color: #ffffff; }
.status-badge.error { background: #ef4444; color: #ffffff; }
.add-more { display: flex; flex-direction: column; align-items: center; justify-content: center; gap: 6px; cursor: pointer; border: 1.5px dashed #d6d3d1; background: #fafaf9; }
.add-more:hover { border-color: #a8a29e; background: #f5f5f4; }
.add-icon { color: #a8a29e; stroke-linecap: round; stroke-linejoin: round; }
.add-more:hover .add-icon { color: #78716c; }
.add-text { font-size: 12px; color: #a8a29e; }
.add-more:hover .add-text { color: #78716c; }
.count-bar-wrapper { display: flex; align-items: center; gap: 12px; padding: 0 4px; }
.count-bar-track { flex: 1; height: 6px; background: #f5f5f4; border-radius: 100px; overflow: hidden; }
.count-bar-fill { height: 100%; background: linear-gradient(90deg, #a8a29e, #57534e); border-radius: 100px; transition: width 0.5s cubic-bezier(0.4, 0, 0.2, 1); }
.count-bar-label { display: flex; align-items: center; gap: 2px; font-size: 13px; font-weight: 500; color: #78716c; white-space: nowrap; }
.count-current { color: #44403c; font-weight: 600; }
.count-separator { color: #a8a29e; }
.count-max { color: #a8a29e; }
.upload-actions { display: flex; flex-direction: column; gap: 12px; padding: 0 4px; }
.action-buttons { display: flex; gap: 10px; }
.btn-secondary, .btn-primary { height: 44px; border-radius: 12px; font-size: 14px; font-weight: 500; cursor: pointer; transition: all 0.3s cubic-bezier(0.4, 0, 0.2, 1); border: none; flex: 1; letter-spacing: 0.02em; }
.btn-secondary { background: #f5f5f4; color: #57534e; border: 1px solid #e7e5e4; }
.btn-secondary:hover { background: #e7e5e4; }
.btn-primary { background: #44403c; color: #ffffff; }
.btn-primary:hover:not(:disabled) { background: #57534e; transform: translateY(-1px); box-shadow: 0 8px 20px -5px rgba(68,64,60,0.2); }
.duplicate-banner { display: flex; align-items: center; gap: 8px; padding: 10px 14px; background: #fef2f2; border: 1px solid #fecaca; border-radius: 10px; font-size: 12px; color: #991b1b; }
.duplicate-banner svg { flex-shrink: 0; color: #dc2626; }

@container device (min-width: 768px) {
  .app-container { justify-content: center; padding-top: 0; padding-bottom: 0; gap: 8px; }
  .tab-panel-upload { margin-top: 0; }
  .student-bar-content { padding: 10px 20px; gap: 12px; }
  .student-bar-name { font-size: 14px; }
  .student-bar-action { font-size: 12px; padding: 4px 12px; }
}
</style>
