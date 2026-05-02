<template>
  <AppLayout active-tab="upload">
    <div class="tab-panel tab-panel-upload">
      <div class="upload-success-panel">
        <div class="success-ring-wrapper">
          <div class="success-ring">
            <svg class="ring-svg" viewBox="0 0 100 100">
              <defs>
                <linearGradient id="ring-gradient" x1="0%" y1="0%" x2="100%" y2="100%">
                  <stop offset="0%" style="stop-color:#86efac"/>
                  <stop offset="50%" style="stop-color:#22c55e"/>
                  <stop offset="100%" style="stop-color:#16a34a"/>
                </linearGradient>
              </defs>
              <circle class="ring-bg" cx="50" cy="50" r="42" fill="none" stroke="#f0fdf4" stroke-width="6"/>
              <circle class="ring-progress" cx="50" cy="50" r="42" fill="none" stroke="url(#ring-gradient)" stroke-width="6" stroke-linecap="round" stroke-dasharray="263.9" stroke-dashoffset="0" transform="rotate(-90 50 50)"/>
            </svg>
            <div class="success-check">
              <svg width="32" height="32" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2.5" stroke-linecap="round" stroke-linejoin="round">
                <polyline points="20 6 9 17 4 12"/>
              </svg>
            </div>
          </div>
        </div>
        <div class="success-text">上传成功</div>
        <div class="success-detail">3 张图片已添加到错题本</div>
        <div class="success-actions">
          <button class="btn-secondary">继续上传</button>
          <button class="btn-primary">查看错题本</button>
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

.upload-success-panel {
  display: flex;
  flex-direction: column;
  align-items: center;
  gap: 20px;
  padding: 40px 20px;
  width: min(360px, 92vw);
}

.success-ring-wrapper {
  position: relative;
  width: 96px;
  height: 96px;
}

.success-ring {
  position: relative;
  width: 100%;
  height: 100%;
}

.ring-svg {
  width: 100%;
  height: 100%;
  animation: ring-appear 0.6s cubic-bezier(0.34, 1.56, 0.64, 1) forwards;
}

.ring-bg {
  opacity: 0.5;
}

.ring-progress {
  animation: ring-draw 1s cubic-bezier(0.4, 0, 0.2, 1) 0.2s forwards;
  stroke-dashoffset: 263.9;
}

@keyframes ring-draw {
  to {
    stroke-dashoffset: 0;
  }
}

@keyframes ring-appear {
  from {
    transform: scale(0.5);
    opacity: 0;
  }
  to {
    transform: scale(1);
    opacity: 1;
  }
}

.success-check {
  position: absolute;
  top: 50%;
  left: 50%;
  transform: translate(-50%, -50%);
  color: #22c55e;
  animation: check-appear 0.4s cubic-bezier(0.34, 1.56, 0.64, 1) 0.6s forwards;
  opacity: 0;
}

@keyframes check-appear {
  from {
    opacity: 0;
    transform: translate(-50%, -50%) scale(0.5);
  }
  to {
    opacity: 1;
    transform: translate(-50%, -50%) scale(1);
  }
}

.success-text {
  font-size: 18px;
  font-weight: 600;
  color: #44403c;
  animation: text-appear 0.4s ease 0.8s forwards;
  opacity: 0;
}

.success-detail {
  font-size: 14px;
  color: #78716c;
  animation: text-appear 0.4s ease 0.9s forwards;
  opacity: 0;
}

@keyframes text-appear {
  from {
    opacity: 0;
    transform: translateY(8px);
  }
  to {
    opacity: 1;
    transform: translateY(0);
  }
}

.success-actions {
  display: flex;
  gap: 10px;
  width: 100%;
  animation: text-appear 0.4s ease 1s forwards;
  opacity: 0;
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

.btn-primary:hover {
  background: #57534e;
  transform: translateY(-1px);
  box-shadow: 0 8px 20px -5px rgba(68, 64, 60, 0.2);
}

@container device (min-width: 768px) {
  .tab-panel-upload {
    margin-top: 0;
  }

  .success-ring-wrapper {
    width: 120px;
    height: 120px;
  }
}
</style>
