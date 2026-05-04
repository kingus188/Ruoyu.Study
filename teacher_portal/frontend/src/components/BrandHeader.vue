<template>
  <header class="brand-header">
    <h1 class="brand-title brand-name">若愚智库</h1>
    <p class="brand-subtitle">RuoYu ZhiKu · Teacher</p>
  </header>
</template>

<style scoped>
.brand-header {
  text-align: center;
  padding: 0 20px;
  margin-bottom: 16px;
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
  color: #44403c;
  font-weight: 600;
}

@media (min-width: 768px) {
  .brand-title {
    font-size: 18px;
  }
}

.brand-subtitle {
  font-size: 10px;
  color: #a8a29e;
  margin-top: 4px;
  letter-spacing: 0.25em;
  text-transform: uppercase;
}
</style>
