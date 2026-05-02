<template>
  <AppLayout active-tab="upload">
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
  .tab-panel-upload {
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
