<template>
  <header class="brand-header">
    <h1 class="brand-title brand-name">
      <span class="brand-name-text">若愚智库</span>
      <span class="role-pill">教师</span>
    </h1>
  </header>
</template>

<style scoped>
.brand-header {
  text-align: center;
  padding: 6px 20px 0;
  margin-bottom: 12px;
}

@media (min-width: 768px) {
  .brand-header {
    margin-bottom: 8px;
  }
}

.brand-name {
  font-family: 'Noto Serif SC', 'Songti SC', 'STSong', 'SimSun', serif;
  letter-spacing: 0.2em;
  display: inline-flex;
  align-items: center;
  gap: 10px;
  flex-wrap: wrap;
  justify-content: center;
}

.brand-name-text {
  display: inline-block;
}

.role-pill {
  display: inline-block;
  font-family: -apple-system, BlinkMacSystemFont, 'Segoe UI', 'PingFang SC', 'Hiragino Sans GB', sans-serif;
  font-size: 11px;
  font-weight: 600;
  letter-spacing: 0.1em;
  color: #ffffff;
  background-color: var(--color-accent, #2c5f8d);
  padding: 3px 10px;
  border-radius: 10px;
  line-height: 1.4;
  box-shadow: 0 1px 2px rgba(0, 0, 0, 0.08);
}

@media (min-width: 768px) {
  .role-pill {
    font-size: 12px;
    padding: 4px 12px;
  }
}

.brand-title {
  font-size: 16px;
  color: var(--color-text-primary);
  font-weight: 600;
}

@media (min-width: 768px) {
  .brand-title {
    font-size: 18px;
  }
}
</style>
