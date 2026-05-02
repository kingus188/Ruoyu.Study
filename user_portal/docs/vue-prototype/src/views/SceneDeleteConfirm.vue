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

    <div class="confirm-overlay">
      <div class="confirm-backdrop"></div>
      <div class="confirm-dialog">
        <div class="confirm-icon">
          <svg width="32" height="32" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.5">
            <circle cx="12" cy="12" r="10"/>
            <line x1="12" y1="8" x2="12" y2="12"/>
            <line x1="12" y1="16" x2="12.01" y2="16"/>
          </svg>
        </div>
        <div class="confirm-title">确认删除</div>
        <div class="confirm-message">删除后将无法恢复，确定要删除这道错题吗？</div>
        <div class="confirm-actions">
          <button class="btn-cancel">取消</button>
          <button class="btn-danger">删除</button>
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

.confirm-overlay {
  position: absolute;
  inset: 0;
  z-index: 1000;
  display: flex;
  align-items: center;
  justify-content: center;
}

.confirm-backdrop {
  position: absolute;
  inset: 0;
  background: rgba(28, 25, 23, 0.4);
  backdrop-filter: blur(4px);
  -webkit-backdrop-filter: blur(4px);
}

.confirm-dialog {
  position: relative;
  z-index: 1;
  width: 100%;
  max-width: 300px;
  background: #ffffff;
  border-radius: 20px;
  box-shadow: 0 25px 50px -12px rgba(0, 0, 0, 0.15);
  padding: 28px 24px 24px;
  text-align: center;
}

.confirm-icon {
  color: #f59e0b;
  margin-bottom: 16px;
  display: flex;
  justify-content: center;
}

.confirm-title {
  font-size: 17px;
  font-weight: 600;
  color: #1c1917;
  margin-bottom: 8px;
}

.confirm-message {
  font-size: 14px;
  color: #78716c;
  line-height: 1.6;
  margin-bottom: 24px;
}

.confirm-actions {
  display: flex;
  gap: 10px;
}

.btn-cancel, .btn-danger {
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

.btn-cancel {
  background: #f5f5f4;
  color: #57534e;
  border: 1px solid #e7e5e4;
}

.btn-cancel:hover {
  background: #e7e5e4;
}

.btn-danger {
  background: #ef4444;
  color: #ffffff;
}

.btn-danger:hover {
  background: #dc2626;
  transform: translateY(-1px);
  box-shadow: 0 8px 20px -5px rgba(239, 68, 68, 0.3);
}

@container device (min-width: 768px) {
  .tab-panel-list {
    margin-top: 0;
  }
}
</style>
