<template>
  <div class="guide-bar">
    <a class="guide-brand" href="/" aria-label="若愚智库，返回学生端">
      <span class="guide-seal" aria-hidden="true">若</span>
      <span>若愚智库</span>
    </a>
    <slot />
  </div>
</template>

<style scoped>
.guide-bar { display: flex; align-items: center; gap: 12px; min-height: 68px; }

.guide-brand {
  display: inline-flex;
  align-items: center;
  gap: 11px;
  min-height: 44px;
  margin-right: auto;
  color: var(--color-text-primary);
  font-family: var(--font-display);
  font-size: 18px;
  font-weight: 600;
  letter-spacing: 0.06em;
  text-decoration: none;
  white-space: nowrap;
}

.guide-seal {
  display: grid;
  place-items: center;
  width: 32px;
  height: 32px;
  border-radius: 6px;
  outline: 1px solid color-mix(in srgb, var(--paper-high) 80%, transparent);
  outline-offset: -4px;
  background: var(--seal);
  color: var(--paper-high);
  font-size: 17px;
  letter-spacing: 0;
}

/* The one plain button of the bar: leave for the portal, or copy the link. */
.guide-bar > :slotted(.guide-bar-action) {
  display: inline-flex;
  flex: none;
  align-items: center;
  gap: 7px;
  min-height: 40px;
  padding: 0 16px;
  border: 1px solid var(--color-border);
  border-radius: var(--radius-full);
  background: var(--color-surface-elevated);
  color: var(--color-text-secondary);
  font: 500 13px/1 var(--font-sans);
  text-decoration: none;
  white-space: nowrap;
  cursor: pointer;
  transition: border-color 0.2s var(--ease-out-quart), color 0.2s var(--ease-out-quart);
}

.guide-brand:focus-visible,
.guide-bar > :slotted(.guide-bar-action):focus-visible { outline: 2px solid var(--color-brand); outline-offset: 2px; border-radius: var(--radius-full); }

:root[data-skin="mingchuang"] .guide-seal { border-radius: 9px; outline: 0; background: var(--mingchuang-gradient); color: #fff; }

@media (hover: hover) { .guide-bar > :slotted(.guide-bar-action):hover { border-color: var(--color-border-hover); color: var(--color-text-primary); } }
@media (pointer: coarse) { .guide-bar > :slotted(.guide-bar-action) { min-height: 44px; } }
</style>
