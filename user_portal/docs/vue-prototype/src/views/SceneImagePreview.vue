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
        <button class="tab-btn">
          <svg width="16" height="16" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2"><path d="M21 15v4a2 2 0 0 1-2 2H5a2 2 0 0 1-2-2v-4"/><polyline points="17 8 12 3 7 8"/><line x1="12" y1="3" x2="12" y2="15"/></svg>
          <span>上传</span>
        </button>
        <button class="tab-btn active">
          <svg width="16" height="16" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2"><line x1="8" y1="6" x2="21" y2="6"/><line x1="8" y1="12" x2="21" y2="12"/><line x1="8" y1="18" x2="21" y2="18"/><line x1="3" y1="6" x2="3.01" y2="6"/><line x1="3" y1="12" x2="3.01" y2="12"/><line x1="3" y1="18" x2="3.01" y2="18"/></svg>
          <span>错题本</span>
        </button>
      </div>
    </div>
    <div class="tab-panel tab-panel-list">
      <div class="mistake-list-panel">
        <div class="list-header">
          <span class="list-count">共 12 题</span>
          <div class="list-filters">
            <button class="filter-chip active">全部</button>
          </div>
        </div>
        <div class="mistake-cards">
          <div class="mistake-card">
            <div class="card-thumb" style="background:linear-gradient(135deg,#dbeafe,#bfdbfe)"></div>
            <div class="card-body">
              <div class="card-subject"><span class="subject-dot math"></span>数学</div>
              <div class="card-date">2024-03-15</div>
              <div class="card-tags"><span class="tag">代数</span></div>
            </div>
          </div>
        </div>
      </div>
    </div>

    <Teleport to="body">
      <div class="preview-overlay">
        <div class="preview-backdrop"></div>
        <div class="preview-container">
          <div class="preview-header">
            <button class="preview-close">
              <svg width="24" height="24" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2"><line x1="18" y1="6" x2="6" y2="18"/><line x1="6" y1="6" x2="18" y2="18"/></svg>
            </button>
            <span class="preview-counter">1 / 1</span>
          </div>
          <div class="preview-body">
            <div class="preview-image" style="background:linear-gradient(135deg,#dbeafe,#bfdbfe)">
              <div class="image-placeholder">
                <svg width="60" height="60" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1"><rect x="3" y="3" width="18" height="18" rx="2" ry="2"/><circle cx="8.5" cy="8.5" r="1.5"/><polyline points="21 15 16 10 5 21"/></svg>
              </div>
            </div>
          </div>
          <div class="preview-footer">
            <div class="preview-info">
              <span class="preview-subject"><span class="subject-dot math"></span>数学</span>
              <span class="preview-date">2024-03-15</span>
            </div>
          </div>
        </div>
      </div>
    </Teleport>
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
.tab-panel-list { margin-top: 20px; }
.mistake-list-panel { display: flex; flex-direction: column; gap: 14px; width: min(400px, 92vw); }
.list-header { display: flex; align-items: center; justify-content: space-between; gap: 12px; }
.list-count { font-size: 13px; color: #78716c; font-weight: 500; white-space: nowrap; }
.list-filters { display: flex; gap: 6px; }
.filter-chip { padding: 5px 12px; border: 1px solid #e7e5e4; background: #ffffff; border-radius: 100px; font-size: 12px; color: #78716c; cursor: pointer; white-space: nowrap; }
.filter-chip.active { background: #44403c; border-color: #44403c; color: #ffffff; }
.mistake-cards { display: flex; flex-direction: column; gap: 10px; }
.mistake-card { display: flex; gap: 12px; padding: 12px; background: #ffffff; border: 1px solid #e7e5e4; border-radius: 16px; }
.card-thumb { width: 72px; height: 72px; border-radius: 12px; flex-shrink: 0; }
.card-body { flex: 1; display: flex; flex-direction: column; gap: 4px; }
.card-subject { display: flex; align-items: center; gap: 6px; font-size: 14px; font-weight: 600; color: #44403c; }
.subject-dot { width: 8px; height: 8px; border-radius: 50%; flex-shrink: 0; }
.subject-dot.math { background: #3b82f6; }
.card-date { font-size: 12px; color: #a8a29e; }
.card-tags { display: flex; gap: 4px; flex-wrap: wrap; margin-top: 2px; }
.tag { padding: 2px 8px; background: #f5f5f4; border-radius: 6px; font-size: 11px; color: #78716c; }

.preview-overlay { position: fixed; inset: 0; z-index: 1000; display: flex; align-items: center; justify-content: center; }
.preview-backdrop { position: absolute; inset: 0; background: rgba(0, 0, 0, 0.85); }
.preview-container { position: relative; z-index: 1; width: 100%; height: 100%; display: flex; flex-direction: column; }
.preview-header { display: flex; align-items: center; justify-content: space-between; padding: 16px 20px; color: #ffffff; }
.preview-close { width: 40px; height: 40px; border: none; background: rgba(255,255,255,0.1); border-radius: 50%; cursor: pointer; color: #ffffff; display: flex; align-items: center; justify-content: center; transition: all 0.2s; padding: 0; }
.preview-close:hover { background: rgba(255,255,255,0.2); }
.preview-counter { font-size: 14px; font-weight: 500; }
.preview-body { flex: 1; display: flex; align-items: center; justify-content: center; padding: 0 20px; }
.preview-image { max-width: 90%; max-height: 70vh; border-radius: 12px; overflow: hidden; display: flex; align-items: center; justify-content: center; aspect-ratio: 4/3; width: 100%; }
.image-placeholder { color: rgba(255,255,255,0.2); }
.preview-footer { padding: 16px 20px; }
.preview-info { display: flex; align-items: center; gap: 12px; color: #ffffff; }
.preview-subject { display: flex; align-items: center; gap: 6px; font-size: 14px; font-weight: 500; }
.preview-date { font-size: 13px; color: rgba(255,255,255,0.6); }

@container device (min-width: 768px) {
  .app-container { justify-content: center; padding-top: 0; padding-bottom: 0; gap: 8px; }
  .tab-panel-list { margin-top: 0; }
  .student-bar-content { padding: 10px 20px; gap: 12px; }
  .student-bar-name { font-size: 14px; }
  .student-bar-action { font-size: 12px; padding: 4px 12px; }
}
</style>
