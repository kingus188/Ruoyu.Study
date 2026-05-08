<template>
  <header class="brand-header">
    <div class="brand-badge">
      <svg class="brand-icon" width="18" height="18" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.8" stroke-linecap="round" stroke-linejoin="round">
        <path d="M20 21v-2a4 4 0 0 0-4-4H8a4 4 0 0 0-4 4v2"/>
        <circle cx="12" cy="7" r="4"/>
        <path d="M16 3.13a4 4 0 0 1 0 7.75"/>
      </svg>
      <span class="brand-label">教师端</span>
    </div>
    <h1 class="brand-title brand-name">若愚智库</h1>
    <p class="brand-subtitle">Teacher Portal</p>
  </header>
</template>

<style scoped>
.brand-header {
  text-align: center;
  padding: 0 20px;
  margin-bottom: 16px;
  display: flex;
  flex-direction: column;
  align-items: center;
  gap: 6px;
}

@media (min-width: 768px) {
  .brand-header {
    margin-bottom: 8px;
  }
}

.brand-badge {
  display: inline-flex;
  align-items: center;
  gap: 5px;
  padding: 4px 12px;
  background: var(--color-brand);
  color: #ffffff;
  border-radius: var(--radius-full);
  font-size: 12px;
  font-weight: 600;
  letter-spacing: 0.05em;
  margin-bottom: 4px;
  box-shadow: 0 2px 8px rgba(15, 23, 42, 0.15);
}

.brand-icon {
  flex-shrink: 0;
}

.brand-name {
  letter-spacing: 0.15em;
  font-weight: 700;
}

.brand-title {
  font-size: 18px;
  color: var(--color-text-primary);
  font-weight: 700;
}

@media (min-width: 768px) {
  .brand-title {
    font-size: 20px;
  }
}

.brand-subtitle {
  font-size: 10px;
  color: var(--color-text-muted);
  letter-spacing: 0.3em;
  text-transform: uppercase;
  font-weight: 500;
}
</style>
