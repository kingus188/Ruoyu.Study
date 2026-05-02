<template>
  <AppLayout active-tab="mistake">
    <div class="tab-panel tab-panel-list">
      <div class="mistake-list-panel">
        <div class="list-header">
          <span class="list-count">共 12 题</span>
          <div class="list-filters">
            <button class="filter-chip active">全部</button>
            <button class="filter-chip">数学</button>
            <button class="filter-chip">语文</button>
            <button class="filter-chip">英语</button>
          </div>
        </div>
        <div class="mistake-cards">
          <div class="mistake-card">
            <div class="card-thumb" style="background:linear-gradient(135deg,#dbeafe,#bfdbfe)"></div>
            <div class="card-body">
              <div class="card-subject"><span class="subject-dot math"></span>数学</div>
              <div class="card-date">2024-03-15</div>
              <div class="card-tags"><span class="tag">代数</span><span class="tag">方程</span></div>
            </div>
            <button class="card-delete">
              <svg width="16" height="16" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2"><polyline points="3 6 5 6 21 6"/><path d="M19 6v14a2 2 0 0 1-2 2H7a2 2 0 0 1-2-2V6m3 0V4a2 2 0 0 1 2-2h4a2 2 0 0 1 2 2v2"/></svg>
            </button>
          </div>
          <div class="mistake-card">
            <div class="card-thumb" style="background:linear-gradient(135deg,#dcfce7,#bbf7d0)"></div>
            <div class="card-body">
              <div class="card-subject"><span class="subject-dot chinese"></span>语文</div>
              <div class="card-date">2024-03-14</div>
              <div class="card-tags"><span class="tag">阅读理解</span></div>
            </div>
            <button class="card-delete">
              <svg width="16" height="16" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2"><polyline points="3 6 5 6 21 6"/><path d="M19 6v14a2 2 0 0 1-2 2H7a2 2 0 0 1-2-2V6m3 0V4a2 2 0 0 1 2-2h4a2 2 0 0 1 2 2v2"/></svg>
            </button>
          </div>
          <div class="mistake-card">
            <div class="card-thumb" style="background:linear-gradient(135deg,#fef9c3,#fde047)"></div>
            <div class="card-body">
              <div class="card-subject"><span class="subject-dot english"></span>英语</div>
              <div class="card-date">2024-03-13</div>
              <div class="card-tags"><span class="tag">语法</span><span class="tag">时态</span></div>
            </div>
            <button class="card-delete">
              <svg width="16" height="16" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2"><polyline points="3 6 5 6 21 6"/><path d="M19 6v14a2 2 0 0 1-2 2H7a2 2 0 0 1-2-2V6m3 0V4a2 2 0 0 1 2-2h4a2 2 0 0 1 2 2v2"/></svg>
            </button>
          </div>
          <div class="mistake-card">
            <div class="card-thumb" style="background:linear-gradient(135deg,#f3e8ff,#d8b4fe)"></div>
            <div class="card-body">
              <div class="card-subject"><span class="subject-dot math"></span>数学</div>
              <div class="card-date">2024-03-12</div>
              <div class="card-tags"><span class="tag">几何</span></div>
            </div>
            <button class="card-delete">
              <svg width="16" height="16" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2"><polyline points="3 6 5 6 21 6"/><path d="M19 6v14a2 2 0 0 1-2 2H7a2 2 0 0 1-2-2V6m3 0V4a2 2 0 0 1 2-2h4a2 2 0 0 1 2 2v2"/></svg>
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
  overflow-x: auto;
  scrollbar-width: none;
}

.list-filters::-webkit-scrollbar {
  display: none;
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

.filter-chip:hover {
  border-color: #d6d3d1;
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
  transition: all 0.3s cubic-bezier(0.4, 0, 0.2, 1);
  position: relative;
}

.mistake-card:hover {
  border-color: #d6d3d1;
  box-shadow: 0 4px 12px rgba(68, 64, 60, 0.06);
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
  min-width: 0;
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

.subject-dot.chinese {
  background: #22c55e;
}

.subject-dot.english {
  background: #eab308;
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

.card-delete {
  position: absolute;
  top: 8px;
  right: 8px;
  width: 28px;
  height: 28px;
  border: none;
  background: transparent;
  border-radius: 8px;
  cursor: pointer;
  color: #a8a29e;
  display: flex;
  align-items: center;
  justify-content: center;
  transition: all 0.2s;
  opacity: 0;
  padding: 0;
}

.mistake-card:hover .card-delete {
  opacity: 1;
}

.card-delete:hover {
  background: #fef2f2;
  color: #ef4444;
}

@container device (min-width: 768px) {
  .tab-panel-list {
    margin-top: 0;
  }

  .mistake-cards {
    display: grid;
    grid-template-columns: repeat(2, 1fr);
    gap: 12px;
  }

  .card-delete {
    opacity: 1;
  }
}
</style>
