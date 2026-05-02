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
      <div class="upload-zone-wrapper">
        <div class="upload-zone">
          <div class="upload-content">
            <svg class="upload-icon" viewBox="0 0 24 24" fill="none" stroke-width="1.5">
              <path d="M21 15v4a2 2 0 0 1-2 2H5a2 2 0 0 1-2-2v-4"/>
              <polyline points="17 8 12 3 7 8"/>
              <line x1="12" y1="3" x2="12" y2="15"/>
            </svg>
            <div class="upload-text">
              点击上传或拍照
              <span class="upload-hint">最多 9 张</span>
            </div>
          </div>
        </div>
      </div>
    </div>

    <Teleport to="body">
      <div class="selector-overlay">
        <div class="selector-backdrop"></div>
        <div class="selector-drawer">
          <div class="drawer-header">
            <div class="drawer-handle"></div>
            <div class="drawer-title-row">
              <h3 class="drawer-title">选择学生</h3>
              <button class="drawer-close">
                <svg width="20" height="20" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2"><line x1="18" y1="6" x2="6" y2="18"/><line x1="6" y1="6" x2="18" y2="18"/></svg>
              </button>
            </div>
          </div>
          <div class="drawer-body">
            <div class="search-bar">
              <svg class="search-icon" width="16" height="16" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2"><circle cx="11" cy="11" r="8"/><line x1="21" y1="21" x2="16.65" y2="16.65"/></svg>
              <input class="search-input" type="text" placeholder="搜索学生姓名" />
            </div>
            <div class="student-list">
              <div class="student-item selected">
                <div class="student-avatar">张</div>
                <div class="student-info">
                  <div class="student-name">张小明</div>
                  <div class="student-meta">三年级 2班</div>
                </div>
                <div class="student-check">
                  <svg width="18" height="18" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2.5"><polyline points="20 6 9 17 4 12"/></svg>
                </div>
              </div>
              <div class="student-item">
                <div class="student-avatar">李</div>
                <div class="student-info">
                  <div class="student-name">李小红</div>
                  <div class="student-meta">三年级 1班</div>
                </div>
              </div>
              <div class="student-item">
                <div class="student-avatar">王</div>
                <div class="student-info">
                  <div class="student-name">王小刚</div>
                  <div class="student-meta">四年级 3班</div>
                </div>
              </div>
              <div class="student-item">
                <div class="student-avatar">赵</div>
                <div class="student-info">
                  <div class="student-name">赵小丽</div>
                  <div class="student-meta">五年级 1班</div>
                </div>
              </div>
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
.tab-panel-upload { margin-top: 24px; }
.upload-zone-wrapper { display: flex; flex-direction: column; align-items: center; gap: 12px; width: min(360px, 90vw); }
.upload-zone { position: relative; width: min(320px, 85vw); height: min(420px, 65vh); border: 1px dashed #dddad6; border-radius: 20px; background: linear-gradient(145deg, #ffffff 0%, #fafaf9 60%, #f5f5f4 100%); cursor: pointer; overflow: hidden; user-select: none; }
.upload-content { position: absolute; inset: 0; display: flex; flex-direction: column; align-items: center; justify-content: center; gap: 24px; padding: 32px; }
.upload-icon { width: 56px; height: 56px; stroke: #a8a29e; stroke-linecap: round; stroke-linejoin: round; }
.upload-text { text-align: center; color: #78716c; font-size: 14px; line-height: 1.8; }
.upload-hint { display: block; font-size: 12px; color: #a8a29e; margin-top: 6px; }

.selector-overlay { position: fixed; inset: 0; z-index: 1000; display: flex; align-items: flex-end; justify-content: center; }
.selector-backdrop { position: absolute; inset: 0; background: rgba(28, 25, 23, 0.4); backdrop-filter: blur(4px); -webkit-backdrop-filter: blur(4px); }
.selector-drawer {
  position: relative; z-index: 1;
  width: min(480px, 100vw); max-height: 70vh;
  background: #ffffff; border-radius: 24px 24px 0 0;
  box-shadow: 0 -10px 40px rgba(0, 0, 0, 0.1);
  display: flex; flex-direction: column;
  overflow: hidden;
}
.drawer-header { padding: 12px 20px 0; }
.drawer-handle { width: 36px; height: 4px; background: #d6d3d1; border-radius: 100px; margin: 0 auto 12px; }
.drawer-title-row { display: flex; align-items: center; justify-content: space-between; }
.drawer-title { font-size: 17px; font-weight: 600; color: #1c1917; margin: 0; }
.drawer-close { width: 32px; height: 32px; border: none; background: transparent; border-radius: 8px; cursor: pointer; color: #78716c; display: flex; align-items: center; justify-content: center; transition: all 0.2s; padding: 0; }
.drawer-close:hover { background: #f5f5f4; color: #44403c; }
.drawer-body { padding: 16px 20px 20px; overflow-y: auto; display: flex; flex-direction: column; gap: 14px; }
.search-bar { display: flex; align-items: center; gap: 8px; padding: 0 14px; height: 42px; background: #fafaf9; border: 1px solid #e7e5e4; border-radius: 12px; transition: all 0.2s; }
.search-bar:focus-within { border-color: #a8a29e; background: #ffffff; }
.search-icon { color: #a8a29e; flex-shrink: 0; }
.search-input { flex: 1; border: none; background: transparent; font-size: 14px; color: #1c1917; outline: none; }
.search-input::placeholder { color: #a8a29e; }
.student-list { display: flex; flex-direction: column; gap: 4px; }
.student-item {
  display: flex; align-items: center; gap: 12px; padding: 12px 14px;
  border-radius: 14px; cursor: pointer; transition: all 0.2s;
}
.student-item:hover { background: #f5f5f4; }
.student-item.selected { background: #f0fdf4; }
.student-avatar {
  width: 40px; height: 40px; border-radius: 12px;
  background: linear-gradient(135deg, #44403c, #57534e);
  color: #ffffff; display: flex; align-items: center; justify-content: center;
  font-size: 14px; font-weight: 600; flex-shrink: 0;
}
.student-info { flex: 1; min-width: 0; }
.student-name { font-size: 14px; font-weight: 600; color: #1c1917; }
.student-meta { font-size: 12px; color: #a8a29e; margin-top: 2px; }
.student-check { color: #22c55e; display: flex; align-items: center; justify-content: center; }

@container device (min-width: 768px) {
  .app-container { justify-content: center; padding-top: 0; padding-bottom: 0; gap: 8px; }
  .tab-panel-upload { margin-top: 0; }
  .student-bar-content { padding: 10px 20px; gap: 12px; }
  .student-bar-name { font-size: 14px; }
  .student-bar-action { font-size: 12px; padding: 4px 12px; }
  .selector-overlay { align-items: center; }
  .selector-drawer { border-radius: 24px; max-height: 70vh; max-width: 440px; }
  .drawer-header { padding: 20px 24px 0; }
  .drawer-handle { display: none; }
  .drawer-body { padding: 16px 24px 24px; }
}
</style>
