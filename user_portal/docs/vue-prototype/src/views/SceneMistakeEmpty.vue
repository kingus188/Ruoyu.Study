<template>
  <AppLayout active-tab="mistake">
    <div class="tab-panel tab-panel-list">
      <div class="empty-state">
        <div class="empty-icon">
          <svg width="48" height="48" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.5" stroke-linecap="round" stroke-linejoin="round">
            <path d="M14 2H6a2 2 0 0 0-2 2v16a2 2 0 0 0 2 2h12a2 2 0 0 0 2-2V8z"/>
            <polyline points="14 2 14 8 20 8"/>
            <line x1="9" y1="15" x2="15" y2="15"/>
          </svg>
        </div>
        <div class="empty-text">还没有错题</div>
        <div class="empty-hint">上传错题图片后，这里会显示整理好的错题列表</div>
        <button class="empty-action">去上传</button>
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

.tab-panel-list {
  margin-top: 20px;
  width: 100%;
  max-width: min(400px, 92vw);
}

.empty-state {
  display: flex;
  flex-direction: column;
  align-items: center;
  gap: 16px;
  padding: 60px 20px;
  text-align: center;
}

.empty-icon {
  color: #d6d3d1;
}

.empty-text {
  font-size: 16px;
  font-weight: 600;
  color: #44403c;
}

.empty-hint {
  font-size: 13px;
  color: #a8a29e;
  max-width: 240px;
  line-height: 1.6;
}

.empty-action {
  margin-top: 8px;
  padding: 10px 28px;
  background: #44403c;
  color: #ffffff;
  border: none;
  border-radius: 12px;
  font-size: 14px;
  font-weight: 500;
  cursor: pointer;
  transition: all 0.3s cubic-bezier(0.4, 0, 0.2, 1);
}

.empty-action:hover {
  background: #57534e;
  transform: translateY(-1px);
  box-shadow: 0 8px 20px -5px rgba(68, 64, 60, 0.2);
}

@container device (min-width: 768px) {
  .tab-panel-list {
    margin-top: 0;
  }
}
</style>
