<template>
  <AppLayout active-tab="mistake">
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
}

.mistake-list-panel {
  display: flex;
  flex-direction: column;
  gap: 14px;
  width: 100%;
  max-width: min(400px, 92vw);
}

.list-header {
  display: flex;
  align-items: center;
  justify-content: space-between;
  gap: 12px;
}

.list-count {
  font-size: 13px;
  color: #78716c;
  font-weight: 500;
  white-space: nowrap;
}

.list-filters {
  display: flex;
  gap: 6px;
}

.filter-chip {
  padding: 5px 12px;
  border: 1px solid #e7e5e4;
  background: #ffffff;
  border-radius: 100px;
  font-size: 12px;
  color: #78716c;
  cursor: pointer;
  white-space: nowrap;
}

.filter-chip.active {
  background: #44403c;
  border-color: #44403c;
  color: #ffffff;
}

.mistake-cards {
  display: flex;
  flex-direction: column;
  gap: 10px;
}

.mistake-card {
  display: flex;
  gap: 12px;
  padding: 12px;
  background: #ffffff;
  border: 1px solid #e7e5e4;
  border-radius: 16px;
}

.card-thumb {
  width: 72px;
  height: 72px;
  border-radius: 12px;
  flex-shrink: 0;
}

.card-body {
  flex: 1;
  display: flex;
  flex-direction: column;
  gap: 4px;
}

.card-subject {
  display: flex;
  align-items: center;
  gap: 6px;
  font-size: 14px;
  font-weight: 600;
  color: #44403c;
}

.subject-dot {
  width: 8px;
  height: 8px;
  border-radius: 50%;
  flex-shrink: 0;
}

.subject-dot.math {
  background: #3b82f6;
}

.card-date {
  font-size: 12px;
  color: #a8a29e;
}

.card-tags {
  display: flex;
  gap: 4px;
  flex-wrap: wrap;
  margin-top: 2px;
}

.tag {
  padding: 2px 8px;
  background: #f5f5f4;
  border-radius: 6px;
  font-size: 11px;
  color: #78716c;
}

.preview-overlay {
  position: absolute;
  inset: 0;
  z-index: 1000;
  display: flex;
  align-items: center;
  justify-content: center;
}

.preview-backdrop {
  position: absolute;
  inset: 0;
  background: rgba(0, 0, 0, 0.85);
}

.preview-container {
  position: relative;
  z-index: 1;
  width: 100%;
  height: 100%;
  display: flex;
  flex-direction: column;
}

.preview-header {
  display: flex;
  align-items: center;
  justify-content: space-between;
  padding: 16px 20px;
  color: #ffffff;
}

.preview-close {
  width: 40px;
  height: 40px;
  border: none;
  background: rgba(255, 255, 255, 0.1);
  border-radius: 50%;
  cursor: pointer;
  color: #ffffff;
  display: flex;
  align-items: center;
  justify-content: center;
  transition: all 0.2s;
  padding: 0;
}

.preview-close:hover {
  background: rgba(255, 255, 255, 0.2);
}

.preview-counter {
  font-size: 14px;
  font-weight: 500;
}

.preview-body {
  flex: 1;
  display: flex;
  align-items: center;
  justify-content: center;
  padding: 0 20px;
}

.preview-image {
  max-width: 100%;
  max-height: 85vh;
  border-radius: 12px;
  overflow: hidden;
  display: flex;
  align-items: center;
  justify-content: center;
  width: 100%;
}

.image-placeholder {
  color: rgba(255, 255, 255, 0.2);
}

.preview-footer {
  padding: 16px 20px;
}

.preview-info {
  display: flex;
  align-items: center;
  gap: 12px;
  color: #ffffff;
}

.preview-subject {
  display: flex;
  align-items: center;
  gap: 6px;
  font-size: 14px;
  font-weight: 500;
}

.preview-date {
  font-size: 13px;
  color: rgba(255, 255, 255, 0.6);
}

@container device (min-width: 768px) {
  .tab-panel-list {
    margin-top: 0;
  }
}
</style>
