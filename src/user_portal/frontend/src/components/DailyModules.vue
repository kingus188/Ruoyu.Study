<template>
  <ul class="daily-modules" aria-label="日常学习内容">
    <li v-for="item in modules" :key="item.id" class="daily-module" :class="{ active: !item.soon, soon: item.soon }" :aria-current="item.soon ? undefined : 'true'" :aria-disabled="item.soon || undefined">
      <span class="daily-module-icon" aria-hidden="true" v-html="item.icon"></span>
      <span class="daily-module-name">{{ item.name }}</span>
      <span class="daily-module-sub">{{ item.soon ? '即将上线' : item.sub }}</span>
    </li>
  </ul>
</template>

<script setup lang="ts">
// 日常 hosts the daily study modules. 背单词 is the only live module; the others are announced.
const svg = (paths: string) => `<svg viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.7" stroke-linecap="round" stroke-linejoin="round">${paths}</svg>`

const modules = [
  { id: 'vocabulary', name: '背单词', sub: '每日新词与复习', soon: false, icon: svg('<path d="M4 5.5A2.5 2.5 0 0 1 6.5 3H20v17H6.5A2.5 2.5 0 0 1 4 17.5z"/><path d="M4 17.5A2.5 2.5 0 0 1 6.5 15H20M8 7h8M8 10h5"/>') },
  { id: 'knowledge', name: '每日知识点', sub: '', soon: true, icon: svg('<path d="M9 18h6M10 21h4"/><path d="M12 3a6 6 0 0 0-3.6 10.8c.7.6 1.1 1.4 1.1 2.2h5c0-.8.4-1.6 1.1-2.2A6 6 0 0 0 12 3z"/>') },
  { id: 'listening', name: '听课文', sub: '', soon: true, icon: svg('<path d="M4 14v-2a8 8 0 0 1 16 0v2"/><rect x="3" y="14" width="4.5" height="6.5" rx="1.6"/><rect x="16.5" y="14" width="4.5" height="6.5" rx="1.6"/>') },
]
</script>

<style scoped>
.daily-modules {
  display: grid;
  grid-template-columns: repeat(3, minmax(0, 1fr));
  gap: 10px;
  max-width: 760px;
  margin: 0;
  padding: 0;
  list-style: none;
}

.daily-module {
  display: grid;
  grid-template-columns: 36px minmax(0, 1fr);
  align-items: center;
  column-gap: 12px;
  row-gap: 2px;
  min-width: 0;
  padding: 14px 16px;
  border: 1px solid var(--color-border);
  border-radius: var(--radius-md);
  background: var(--color-surface-elevated);
  color: var(--color-text-primary);
}

.daily-module.active {
  border-color: color-mix(in srgb, var(--color-brand) 55%, transparent);
  background: color-mix(in srgb, var(--color-brand) 7%, var(--color-surface-elevated));
}

.daily-module.soon {
  border-style: dashed;
  background: var(--color-surface-subtle);
  color: var(--color-text-tertiary);
}

.daily-module-icon {
  grid-row: span 2;
  display: grid;
  place-items: center;
  width: 36px;
  height: 36px;
  border-radius: 10px;
  background: var(--color-surface-subtle);
  color: var(--color-text-tertiary);
}

.daily-module.active .daily-module-icon {
  background: var(--color-brand);
  color: var(--color-surface-elevated);
}

.daily-module-icon :deep(svg) {
  width: 20px;
  height: 20px;
}

.daily-module-name {
  font-family: var(--font-display);
  font-size: 14px;
  font-weight: 600;
  letter-spacing: 0.03em;
  white-space: nowrap;
}

.daily-module-sub {
  overflow: hidden;
  font-size: 11px;
  color: var(--color-text-muted);
  white-space: nowrap;
  text-overflow: ellipsis;
}

.daily-module.active .daily-module-sub {
  color: var(--color-text-secondary);
}

@media (max-width: 1023px) {
  .daily-module {
    grid-template-columns: minmax(0, 1fr);
    row-gap: 4px;
    padding: 12px;
  }

  .daily-module-icon {
    grid-row: auto;
    margin-bottom: 4px;
  }
}
</style>
