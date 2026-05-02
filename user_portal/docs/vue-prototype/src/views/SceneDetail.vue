<template>
  <AppLayout active-tab="mistake">
    <div class="tab-panel tab-panel-list">
      <div class="mistake-list-panel">
        <div class="list-header">
          <span class="list-count">共 12 题</span>
          <div class="list-filters">
            <button class="filter-chip active">全部</button>
            <button class="filter-chip">数学</button>
          </div>
        </div>
        <div class="mistake-cards">
          <div class="mistake-card selected">
            <div class="card-thumb" style="background:linear-gradient(135deg,#dbeafe,#bfdbfe)"></div>
            <div class="card-body">
              <div class="card-subject"><span class="subject-dot math"></span>数学</div>
              <div class="card-date">2024-03-15</div>
              <div class="card-tags"><span class="tag">代数</span><span class="tag">方程</span></div>
            </div>
          </div>
        </div>
      </div>
    </div>

    <div class="detail-overlay">
      <div class="detail-backdrop"></div>
      <div class="detail-drawer">
        <div class="drawer-header">
          <div class="drawer-handle"></div>
          <div class="drawer-title-row">
            <h3 class="drawer-title">错题详情</h3>
            <button class="drawer-close">
              <svg width="20" height="20" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2"><line x1="18" y1="6" x2="6" y2="18"/><line x1="6" y1="6" x2="18" y2="18"/></svg>
            </button>
          </div>
        </div>
        <div class="drawer-body">
          <div class="detail-image-section">
            <div class="detail-image-wrapper">
              <div class="detail-image" style="background:linear-gradient(135deg,#dbeafe,#bfdbfe)">
                <div class="image-placeholder">
                  <svg width="40" height="40" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.5"><rect x="3" y="3" width="18" height="18" rx="2" ry="2"/><circle cx="8.5" cy="8.5" r="1.5"/><polyline points="21 15 16 10 5 21"/></svg>
                </div>
              </div>
              <div class="image-nav-overlay">
                <button class="nav-btn">
                  <svg width="20" height="20" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2"><polyline points="15 18 9 12 15 6"/></svg>
                </button>
                <span class="image-counter">1 / 3</span>
                <button class="nav-btn">
                  <svg width="20" height="20" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2"><polyline points="9 18 15 12 9 6"/></svg>
                </button>
              </div>
            </div>
            <div class="thumbnail-strip">
              <div class="thumbnail-item active" style="background:linear-gradient(135deg,#dbeafe,#bfdbfe)"></div>
              <div class="thumbnail-item" style="background:linear-gradient(135deg,#dcfce7,#bbf7d0)"></div>
              <div class="thumbnail-item" style="background:linear-gradient(135deg,#fef3c7,#fde68a)"></div>
            </div>
          </div>
          <div class="detail-info">
            <div class="detail-row">
              <span class="detail-label">科目</span>
              <span class="detail-value"><span class="subject-dot math"></span>数学</span>
            </div>
            <div class="detail-row">
              <span class="detail-label">上传日期</span>
              <span class="detail-value">2024-03-15</span>
            </div>
            <div class="detail-row">
              <span class="detail-label">标签</span>
              <div class="detail-tags">
                <span class="tag">代数</span>
                <span class="tag">方程</span>
              </div>
            </div>
            <div class="detail-row">
              <span class="detail-label">备注</span>
              <span class="detail-value">二元一次方程组，需要加强练习</span>
            </div>
          </div>
          <div class="detail-actions">
            <button class="btn-delete">
              <svg width="16" height="16" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2"><polyline points="3 6 5 6 21 6"/><path d="M19 6v14a2 2 0 0 1-2 2H7a2 2 0 0 1-2-2V6m3 0V4a2 2 0 0 1 2-2h4a2 2 0 0 1 2 2v2"/></svg>
              删除
            </button>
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
  transition: all 0.2s;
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
  transition: all 0.3s;
  position: relative;
}

.mistake-card.selected {
  border-color: #44403c;
  box-shadow: 0 0 0 1px #44403c;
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

.detail-overlay {
  position: absolute;
  inset: 0;
  z-index: 1000;
  display: flex;
  align-items: flex-end;
  justify-content: center;
}

.detail-backdrop {
  position: absolute;
  inset: 0;
  background: rgba(28, 25, 23, 0.4);
  backdrop-filter: blur(4px);
  -webkit-backdrop-filter: blur(4px);
}

.detail-drawer {
  position: relative;
  z-index: 1;
  width: 100%;
  max-width: 480px;
  max-height: 85vh;
  background: #ffffff;
  border-radius: 24px 24px 0 0;
  box-shadow: 0 -10px 40px rgba(0, 0, 0, 0.1);
  display: flex;
  flex-direction: column;
  overflow: hidden;
}

.drawer-header {
  padding: 12px 20px 0;
}

.drawer-handle {
  width: 36px;
  height: 4px;
  background: #d6d3d1;
  border-radius: 100px;
  margin: 0 auto 12px;
}

.drawer-title-row {
  display: flex;
  align-items: center;
  justify-content: space-between;
}

.drawer-title {
  font-size: 17px;
  font-weight: 600;
  color: #1c1917;
  margin: 0;
}

.drawer-close {
  width: 32px;
  height: 32px;
  border: none;
  background: transparent;
  border-radius: 8px;
  cursor: pointer;
  color: #78716c;
  display: flex;
  align-items: center;
  justify-content: center;
  transition: all 0.2s;
  padding: 0;
}

.drawer-close:hover {
  background: #f5f5f4;
  color: #44403c;
}

.drawer-body {
  padding: 20px;
  overflow-y: auto;
  display: flex;
  flex-direction: column;
  gap: 20px;
}

.detail-image-section {
  display: flex;
  flex-direction: column;
}

.detail-image-wrapper {
  width: 100%;
  border-radius: 16px;
  overflow: hidden;
  background: #f5f5f4;
  margin-bottom: 12px;
  position: relative;
}

.detail-image {
  width: 100%;
  aspect-ratio: 4/3;
  display: flex;
  align-items: center;
  justify-content: center;
}

.image-placeholder {
  color: rgba(59, 130, 246, 0.3);
}

.image-nav-overlay {
  position: absolute;
  bottom: 12px;
  left: 50%;
  transform: translateX(-50%);
  display: flex;
  align-items: center;
  gap: 12px;
  padding: 6px 14px;
  background: rgba(68, 64, 60, 0.7);
  backdrop-filter: blur(8px);
  border-radius: 100px;
}

.image-nav-overlay .nav-btn {
  width: 32px;
  height: 32px;
  border: none;
  background: rgba(255, 255, 255, 0.2);
  border-radius: 50%;
  cursor: pointer;
  display: flex;
  align-items: center;
  justify-content: center;
  color: #ffffff;
  transition: all 0.2s ease;
}

.image-nav-overlay .nav-btn:hover {
  background: rgba(255, 255, 255, 0.35);
}

.image-counter {
  font-size: 13px;
  color: #ffffff;
  font-weight: 500;
  min-width: 40px;
  text-align: center;
}

.thumbnail-strip {
  display: flex;
  gap: 8px;
  padding: 4px;
  overflow-x: auto;
  -webkit-overflow-scrolling: touch;
  scrollbar-width: none;
}

.thumbnail-strip::-webkit-scrollbar {
  display: none;
}

.thumbnail-item {
  width: 56px;
  height: 56px;
  border-radius: 10px;
  overflow: hidden;
  flex-shrink: 0;
  cursor: pointer;
  border: 2px solid transparent;
  transition: all 0.2s ease;
  opacity: 0.6;
}

.thumbnail-item:hover {
  opacity: 0.85;
}

.thumbnail-item.active {
  border-color: #44403c;
  opacity: 1;
}

.detail-info {
  display: flex;
  flex-direction: column;
  gap: 14px;
}

.detail-row {
  display: flex;
  align-items: flex-start;
  gap: 12px;
}

.detail-label {
  font-size: 13px;
  color: #a8a29e;
  min-width: 64px;
  flex-shrink: 0;
  padding-top: 1px;
}

.detail-value {
  font-size: 14px;
  color: #44403c;
  display: flex;
  align-items: center;
  gap: 6px;
}

.detail-tags {
  display: flex;
  gap: 4px;
  flex-wrap: wrap;
}

.detail-actions {
  padding-top: 8px;
  border-top: 1px solid #f5f5f4;
}

.btn-delete {
  display: flex;
  align-items: center;
  gap: 6px;
  padding: 10px 20px;
  border: 1px solid #fecaca;
  background: #fef2f2;
  border-radius: 12px;
  font-size: 14px;
  color: #dc2626;
  cursor: pointer;
  transition: all 0.2s;
}

.btn-delete:hover {
  background: #fee2e2;
  border-color: #fca5a5;
}

@container device (min-width: 768px) {
  .tab-panel-list {
    margin-top: 0;
  }

  .detail-overlay {
    align-items: center;
  }

  .detail-drawer {
    border-radius: 24px;
    max-height: 80vh;
    max-width: 520px;
  }

  .drawer-header {
    padding: 20px 24px 0;
  }

  .drawer-handle {
    display: none;
  }

  .drawer-body {
    padding: 24px;
  }
}
</style>
