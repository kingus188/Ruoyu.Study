<template>
  <ul class="daily-modules" aria-label="日常学习内容">
    <li v-for="item in modules" :key="item.id">
      <div v-if="item.soon" class="daily-module soon" aria-disabled="true">
        <span class="daily-module-icon" aria-hidden="true" v-html="item.icon"></span>
        <span class="daily-module-name">{{ item.name }}</span>
        <span class="daily-module-sub">即将上线</span>
      </div>
      <button v-else type="button" class="daily-module" :class="{ active: item.id === active }" :aria-current="item.id === active ? 'true' : undefined" @click="emit('select', item.id as DailyModuleId)">
        <span class="daily-module-icon" aria-hidden="true" v-html="item.icon"></span>
        <span class="daily-module-name">{{ item.name }}</span>
        <!-- Each phrase stays whole, so a narrow phone card wraps 每日新词 / 与复习 instead of cutting the line. -->
        <span class="daily-module-sub"><span v-for="phrase in item.sub" :key="phrase">{{ phrase }}</span></span>
      </button>
    </li>
  </ul>
</template>

<script setup lang="ts">
// 日常 hosts the daily study modules. 背单词 and 听课文 are live and switch the content below; 每日知识点 is announced.
type DailyModuleId = 'vocabulary' | 'listening'

defineProps<{ active: DailyModuleId }>()
const emit = defineEmits<{ select: [id: DailyModuleId] }>()
const svg = (paths: string) => `<svg viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.7" stroke-linecap="round" stroke-linejoin="round">${paths}</svg>`

const modules = [
  { id: 'vocabulary', name: '背单词', sub: ['每日新词', '与复习'], soon: false, icon: svg('<path d="M4 5.5A2.5 2.5 0 0 1 6.5 3H20v17H6.5A2.5 2.5 0 0 1 4 17.5z"/><path d="M4 17.5A2.5 2.5 0 0 1 6.5 15H20M8 7h8M8 10h5"/>') },
  { id: 'knowledge', name: '每日知识点', sub: [], soon: true, icon: svg('<path d="M9 18h6M10 21h4"/><path d="M12 3a6 6 0 0 0-3.6 10.8c.7.6 1.1 1.4 1.1 2.2h5c0-.8.4-1.6 1.1-2.2A6 6 0 0 0 12 3z"/>') },
  { id: 'listening', name: '听课文', sub: ['自选课文', '录音'], soon: false, icon: svg('<path d="M4 14v-2a8 8 0 0 1 16 0v2"/><rect x="3" y="14" width="4.5" height="6.5" rx="1.6"/><rect x="16.5" y="14" width="4.5" height="6.5" rx="1.6"/>') },
]
</script>

<style scoped>
.daily-modules {
  display: grid;
  grid-template-columns: repeat(3, minmax(0, 1fr));
  gap: 12px;
  margin: 0;
  padding: 0;
  list-style: none;
}

.daily-modules > li {
  min-width: 0;
}

.daily-module {
  position: relative;
  width: 100%;
  height: 100%;
  font: inherit;
  text-align: left;
  display: grid;
  grid-template-columns: 40px minmax(0, 1fr);
  align-items: center;
  column-gap: 12px;
  row-gap: 2px;
  min-width: 0;
  padding: 14px 16px;
  border: 1px solid var(--color-border);
  border-radius: var(--radius-lg);
  background: var(--color-surface-elevated);
  color: var(--color-text-primary);
  box-shadow: var(--shadow-rest);
}

button.daily-module {
  cursor: pointer;
  transition: border-color 0.2s var(--ease-out-quart), box-shadow 0.25s var(--ease-out-quart), transform 0.25s var(--ease-out-quart), background-color 0.2s var(--ease-out-quart);
}

@media (hover: hover) {
  button.daily-module:hover {
    border-color: var(--color-border-hover);
    box-shadow: var(--shadow-hover);
    transform: translateY(-1px);
  }
}

button.daily-module:active {
  transform: translateY(0) scale(0.99);
  box-shadow: var(--shadow-active);
}

button.daily-module:focus-visible {
  outline: 2px solid var(--color-brand);
  outline-offset: 3px;
}

/* The current module reads as selected: brand ring, tinted paper and a filled icon. */
.daily-module.active,
button.daily-module.active:hover {
  border-color: var(--color-brand);
  background: color-mix(in srgb, var(--color-brand) 6%, var(--color-surface-elevated));
  box-shadow: inset 0 0 0 1px var(--color-brand), 0 10px 24px -20px color-mix(in srgb, var(--color-brand) 80%, transparent);
  transform: none;
}

.daily-module.active::after {
  content: '';
  position: absolute;
  top: 12px;
  right: 12px;
  width: 7px;
  height: 7px;
  border-radius: var(--radius-full);
  background: var(--color-brand);
  box-shadow: 0 0 0 3px color-mix(in srgb, var(--color-brand) 16%, transparent);
}

.daily-module.soon {
  border-style: dashed;
  border-color: var(--color-border-hover);
  background: transparent;
  box-shadow: none;
  color: var(--color-text-tertiary);
}

.daily-module-icon {
  grid-row: span 2;
  display: grid;
  place-items: center;
  width: 40px;
  height: 40px;
  border-radius: 12px;
  background: color-mix(in srgb, var(--color-brand) 9%, var(--color-surface-elevated));
  color: var(--color-brand);
  transition: background-color 0.2s var(--ease-out-quart), color 0.2s var(--ease-out-quart);
}

.daily-module.active .daily-module-icon {
  background: var(--color-brand);
  color: var(--paper-high);
  box-shadow: inset 0 -2px 0 rgba(0, 0, 0, 0.12);
}

.daily-module.soon .daily-module-icon {
  background: var(--color-surface-subtle);
  color: var(--color-text-muted);
}

.daily-module-icon :deep(svg) {
  width: 20px;
  height: 20px;
}

.daily-module-name {
  font-family: var(--font-display);
  font-size: 15px;
  font-weight: 600;
  letter-spacing: 0.04em;
  white-space: nowrap;
}

.daily-module-sub {
  font-size: 12px;
  line-height: 1.45;
  color: var(--color-text-tertiary);
}

.daily-module-sub > span {
  display: inline-block;
  max-width: 100%;
  overflow: hidden;
  white-space: nowrap;
  text-overflow: ellipsis;
  vertical-align: top;
}

.daily-module.active .daily-module-sub {
  color: var(--color-text-secondary);
}

.daily-module.soon .daily-module-sub {
  justify-self: start;
  padding: 1px 8px;
  border-radius: var(--radius-full);
  background: color-mix(in srgb, var(--color-border) 55%, transparent);
  color: var(--color-text-secondary);
  font-size: 11px;
  letter-spacing: 0.04em;
}

@media (max-width: 1023px) {
  .daily-modules {
    gap: 8px;
  }

  /* Content sits at the top, so the icons and names stay level when one subtitle wraps to two lines. */
  .daily-module {
    grid-template-columns: minmax(0, 1fr);
    align-content: start;
    row-gap: 4px;
    padding: 12px;
  }

  .daily-module-icon {
    grid-row: auto;
    width: 36px;
    height: 36px;
    margin-bottom: 4px;
  }
}

@media (max-width: 360px) {
  .daily-module {
    padding-inline: 9px;
  }

  .daily-module-name {
    font-size: 14px;
    letter-spacing: 0;
  }
}

/* Short phones keep today's action above the tab bar. */
@media (max-width: 480px) and (max-height: 740px) {
  .daily-module { padding-block: 10px; row-gap: 2px; }
  .daily-module-icon { width: 30px; height: 30px; border-radius: 10px; }
  .daily-module-icon :deep(svg) { width: 17px; height: 17px; }
  .daily-module-sub { font-size: 11px; }
}

@media (max-width: 480px) and (max-height: 640px) {
  .daily-module-icon { display: none; }
  .daily-module.active::after { top: 9px; right: 9px; }
}

@media (max-width: 480px) and (max-height: 600px) {
  .daily-module { align-content: center; }
  .daily-module:not(.soon) .daily-module-sub { display: none; }
}

/* A phone held sideways: one line each. */
@media (min-width: 640px) and (max-width: 1023px) and (max-height: 480px) {
  .daily-module { grid-template-columns: 26px auto minmax(0, 1fr); align-items: center; column-gap: 8px; padding: 8px 12px; }
  .daily-module-icon { width: 26px; height: 26px; margin: 0; border-radius: 8px; }
  .daily-module-icon :deep(svg) { width: 15px; height: 15px; }
  .daily-module:not(.soon) .daily-module-sub { display: none; }
  .daily-module.soon .daily-module-sub { white-space: nowrap; }
  .daily-module.active::after { top: calc(50% - 3.5px); }
}

/* Forced colours drop the tint and the dot that mark the current module. */
@media (forced-colors: active) {
  .daily-module.active { outline: 3px solid Highlight; outline-offset: -2px; }
}

@media (prefers-reduced-motion: reduce) {
  button.daily-module,
  button.daily-module:hover,
  button.daily-module:active {
    transition: none;
    transform: none;
  }
}
</style>
