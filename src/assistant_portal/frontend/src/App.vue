<script setup lang="ts">
// Assistant Portal 骨架页面
// 后续模块实现时替换为完整的登录 + 业务路由结构

const appTitle = '若愚智库 · 助教后台'
const buildTime = '2026-07-04'
const phase = '骨架阶段'
</script>

<template>
  <div class="container">
    <header class="header">
      <div class="logo">AP</div>
      <h1>{{ appTitle }}</h1>
    </header>
    <main class="main">
      <div class="placeholder-card">
        <div class="phase-badge">{{ phase }}</div>
        <h2>Assistant Portal 骨架已就位</h2>
        <p class="subtitle">构建时间：{{ buildTime }}</p>
        <p class="hint">
          后续模块实现将包括：
        </p>
        <ul class="feature-list">
          <li>助教认证（短信登录 + Identity 回调）</li>
          <li>错题上传与审核（复用 Mistake 服务）</li>
          <li>文档上传（复用 DocLibrary 服务）</li>
          <li>题库管理（复用 QuestionBank 服务）</li>
        </ul>
        <p class="api-hint">
          API 健康检查：<a href="/health" target="_blank">GET /health</a>
        </p>
      </div>
    </main>
    <footer class="footer">
      <span>Ruoyu.Study · Assistant Portal · v0.1.0</span>
    </footer>
  </div>
</template>

<style scoped>
.container {
  min-height: 100vh;
  display: flex;
  flex-direction: column;
  background: linear-gradient(135deg, #667eea 0%, #764ba2 100%);
  color: #ffffff;
}

.header {
  display: flex;
  align-items: center;
  gap: 16px;
  padding: 24px 32px;
  background: rgba(0, 0, 0, 0.15);
}

.logo {
  width: 48px;
  height: 48px;
  border-radius: 12px;
  background: #ffffff;
  color: #2563eb;
  font-weight: 700;
  font-size: 20px;
  display: flex;
  align-items: center;
  justify-content: center;
  letter-spacing: 1px;
}

.header h1 {
  margin: 0;
  font-size: 22px;
  font-weight: 600;
}

.main {
  flex: 1;
  display: flex;
  align-items: center;
  justify-content: center;
  padding: 32px;
}

.placeholder-card {
  background: rgba(255, 255, 255, 0.95);
  color: #1f2937;
  padding: 48px 56px;
  border-radius: 16px;
  box-shadow: 0 20px 60px rgba(0, 0, 0, 0.2);
  max-width: 560px;
  text-align: center;
}

.phase-badge {
  display: inline-block;
  padding: 4px 12px;
  background: #dbeafe;
  color: #1e40af;
  border-radius: 999px;
  font-size: 12px;
  font-weight: 600;
  margin-bottom: 16px;
}

h2 {
  margin: 0 0 8px;
  font-size: 24px;
  color: #111827;
}

.subtitle {
  margin: 0 0 24px;
  color: #6b7280;
  font-size: 14px;
}

.hint {
  margin: 0 0 12px;
  color: #374151;
  font-size: 14px;
  text-align: left;
}

.feature-list {
  list-style: none;
  padding: 0;
  margin: 0 0 24px;
  text-align: left;
}

.feature-list li {
  padding: 8px 0;
  color: #4b5563;
  font-size: 14px;
  border-bottom: 1px dashed #e5e7eb;
}

.feature-list li:last-child {
  border-bottom: none;
}

.api-hint {
  margin: 0;
  color: #6b7280;
  font-size: 13px;
}

.api-hint a {
  color: #2563eb;
  text-decoration: none;
}

.api-hint a:hover {
  text-decoration: underline;
}

.footer {
  padding: 16px 32px;
  text-align: center;
  background: rgba(0, 0, 0, 0.15);
  font-size: 12px;
  color: rgba(255, 255, 255, 0.85);
}
</style>
