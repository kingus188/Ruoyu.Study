<template>
  <header class="brand-header">
    <h1 class="brand-title brand-name">若愚智库 · 教师</h1>
    <p class="brand-subtitle">Teacher Portal</p>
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

.brand-subtitle {
  font-size: 10px;
  color: var(--color-text-muted);
  margin-top: 4px;
  letter-spacing: 0.25em;
  text-transform: uppercase;
}
</style>
