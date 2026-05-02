<template>
  <div class="app-container">
    <FloatingParticles />

    <div class="top-header-area">
      <BrandHeader />

      <div class="current-student-bar">
        <div class="student-bar-content">
          <div class="student-bar-info">
            <span class="student-bar-name">张小明</span>
          </div>
          <div class="student-bar-action">
            <span>切换</span>
            <svg width="12" height="12" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2.5">
              <polyline points="9 18 15 12 9 6"/>
            </svg>
          </div>
        </div>
      </div>

      <div class="page-tabs">
        <button class="tab-btn active">
          <svg width="16" height="16" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2">
            <path d="M21 15v4a2 2 0 0 1-2 2H5a2 2 0 0 1-2-2v-4"/>
            <polyline points="17 8 12 3 7 8"/>
            <line x1="12" y1="3" x2="12" y2="15"/>
          </svg>
          <span>上传</span>
        </button>
        <button class="tab-btn">
          <svg width="16" height="16" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2">
            <line x1="8" y1="6" x2="21" y2="6"/>
            <line x1="8" y1="12" x2="21" y2="12"/>
            <line x1="8" y1="18" x2="21" y2="18"/>
            <line x1="3" y1="6" x2="3.01" y2="6"/>
            <line x1="3" y1="12" x2="3.01" y2="12"/>
            <line x1="3" y1="18" x2="3.01" y2="18"/>
          </svg>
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
              <span class="upload-hint desktop-only">支持 JPG、PNG 格式</span>
            </div>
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
  display: flex;
  flex-direction: column;
  align-items: center;
  justify-content: flex-start;
  min-height: 100vh;
  min-height: 100dvh;
  position: relative;
  padding-top: max(24px, 4vh);
  padding-bottom: 40px;
  gap: 0;
  background-color: #fafaf9;
  background-image:
    radial-gradient(ellipse at 50% 50%, rgba(245, 243, 240, 0.5) 0%, transparent 70%);
}

.top-header-area {
  display: flex;
  flex-direction: column;
  align-items: center;
  width: 100%;
}

.current-student-bar {
  margin-bottom: 12px;
  z-index: 10;
  padding: 0 16px;
  width: 100%;
  display: flex;
  justify-content: center;
  pointer-events: none;
}

.student-bar-content {
  display: flex;
  align-items: center;
  gap: 10px;
  padding: 8px 16px;
  background: rgba(255, 255, 255, 0.85);
  backdrop-filter: blur(12px);
  -webkit-backdrop-filter: blur(12px);
  border: 1px solid rgba(231, 229, 228, 0.6);
  border-radius: 100px;
  box-shadow: 0 2px 12px rgba(68, 64, 60, 0.06);
  pointer-events: auto;
  cursor: default;
  transition: all 0.3s cubic-bezier(0.4, 0, 0.2, 1);
  max-width: min(360px, 85vw);
}

.student-bar-info {
  display: flex;
  align-items: center;
  min-width: 0;
}

.student-bar-name {
  font-size: 13px;
  font-weight: 600;
  color: #44403c;
  white-space: nowrap;
}

.student-bar-action {
  display: flex;
  align-items: center;
  gap: 2px;
  margin-left: 4px;
  padding: 3px 10px;
  background: #f5f5f4;
  border-radius: 100px;
  font-size: 11px;
  color: #78716c;
  font-weight: 500;
  white-space: nowrap;
  transition: all 0.2s ease;
}

.page-tabs {
  position: relative;
  display: flex;
  gap: 8px;
  padding: 4px;
  background: rgba(255, 255, 255, 0.8);
  backdrop-filter: blur(12px);
  -webkit-backdrop-filter: blur(12px);
  border: 1px solid rgba(231, 229, 228, 0.6);
  border-radius: 14px;
  box-shadow: 0 2px 12px rgba(68, 64, 60, 0.04);
  z-index: 10;
}

.tab-btn {
  display: flex;
  align-items: center;
  justify-content: center;
  gap: 6px;
  padding: 8px 0;
  width: 96px;
  border: none;
  background: transparent;
  border-radius: 10px;
  font-size: 13px;
  font-weight: 500;
  color: #78716c;
  cursor: pointer;
  transition: all 0.3s cubic-bezier(0.4, 0, 0.2, 1);
  white-space: nowrap;
}

.tab-btn:hover {
  color: #57534e;
  background: rgba(245, 245, 244, 0.6);
}

.tab-btn.active {
  background: #44403c;
  color: #ffffff;
  box-shadow: 0 2px 8px rgba(68, 64, 60, 0.15);
}

.tab-btn svg {
  stroke-linecap: round;
  stroke-linejoin: round;
}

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

.upload-zone-wrapper {
  display: flex;
  flex-direction: column;
  align-items: center;
  gap: 12px;
  width: min(360px, 90vw);
}

.upload-zone {
  position: relative;
  width: min(320px, 85vw);
  height: min(420px, 65vh);
  border: 1px dashed #dddad6;
  border-radius: 20px;
  background: linear-gradient(145deg, #ffffff 0%, #fafaf9 60%, #f5f5f4 100%);
  transition: all 0.4s cubic-bezier(0.4, 0, 0.2, 1);
  cursor: pointer;
  overflow: hidden;
  -webkit-touch-callout: none;
  user-select: none;
}

.upload-content {
  position: absolute;
  inset: 0;
  display: flex;
  flex-direction: column;
  align-items: center;
  justify-content: center;
  gap: 24px;
  padding: 32px;
}

.upload-icon {
  width: 56px;
  height: 56px;
  stroke: #a8a29e;
  stroke-linecap: round;
  stroke-linejoin: round;
  transition: all 0.4s cubic-bezier(0.4, 0, 0.2, 1);
}

.upload-text {
  text-align: center;
  color: #78716c;
  font-size: 14px;
  line-height: 1.8;
  font-weight: 400;
  transition: color 0.3s ease;
}

.upload-hint {
  display: block;
  font-size: 12px;
  color: #a8a29e;
  margin-top: 6px;
}

.desktop-only {
  display: none;
}

@container device (min-width: 768px) {
  .app-container {
    justify-content: center;
    padding-top: 0;
    padding-bottom: 0;
    gap: 8px;
  }

  .brand-header {
    margin-bottom: 8px;
  }

  .student-bar-content {
    padding: 10px 20px;
    gap: 12px;
  }

  .student-bar-name {
    font-size: 14px;
  }

  .student-bar-action {
    font-size: 12px;
    padding: 4px 12px;
  }

  .tab-panel-upload,
  .tab-panel-list {
    margin-top: 0;
  }

  .upload-icon {
    width: 64px;
    height: 64px;
  }

  .desktop-only {
    display: block;
  }
}
</style>
