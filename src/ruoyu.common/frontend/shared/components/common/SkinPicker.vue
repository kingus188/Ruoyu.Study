<template>
  <fieldset class="skin-picker" :class="{ 'skin-picker--compact': compact }">
    <legend :class="{ 'skin-legend--hidden': compact }">{{ legend }}</legend>
    <label
      v-for="option in SKIN_OPTIONS"
      :key="option.value"
      class="skin-option"
      :class="{ 'is-selected': skin === option.value }"
    >
      <input
        type="radio"
        class="skin-input"
        :name="name"
        :value="option.value"
        :checked="skin === option.value"
        @change="setSkin(option.value)"
      >
      <!-- A miniature of the skin's layout: its rail, a heading and a card. -->
      <span v-if="!compact" class="skin-swatch" :class="`skin-swatch--${option.value}`" aria-hidden="true">
        <span class="swatch-rail"><i></i><i></i><i></i></span>
        <span class="swatch-main">
          <span class="swatch-title"></span>
          <span class="swatch-card"><i></i><i></i><em></em></span>
        </span>
      </span>
      <span class="skin-copy">
        <b>{{ option.label }}</b>
        <small v-if="!compact">{{ option.hint }}</small>
      </span>
      <svg v-if="!compact" class="skin-check" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2.4" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true"><path d="m5 12.5 4.5 4.5L19 7.5"/></svg>
    </label>
  </fieldset>
</template>

<script setup lang="ts">
import { usePortalSkin } from '../../composables/usePortalSkin'
import { SKIN_OPTIONS } from '../../utils/portalSkin'

withDefaults(defineProps<{
  /** One row of short choices, for menus. */
  compact?: boolean
  legend?: string
  /** Radio group name; two pickers on one page need different names. */
  name?: string
}>(), {
  compact: false,
  legend: '外观',
  name: 'portal-skin',
})

const { skin, setSkin } = usePortalSkin()
</script>

<style scoped>
.skin-picker {
  min-width: 0;
  margin: 0;
  padding: 0;
  border: 0;
  display: grid;
  grid-template-columns: repeat(3, minmax(0, 1fr));
  gap: 10px;
}

/* Floated, so it is laid out as the grid's first row; a plain legend sits on the fieldset's top border. */
legend {
  float: left;
  grid-column: 1 / -1;
  padding: 0;
  color: var(--color-text-tertiary);
  font-size: 12px;
  font-weight: 600;
  letter-spacing: 0.04em;
}

.skin-legend--hidden {
  position: absolute;
  width: 1px;
  height: 1px;
  overflow: hidden;
  clip: rect(0 0 0 0);
  white-space: nowrap;
}

.skin-option {
  position: relative;
  min-width: 0;
  display: flex;
  flex-direction: column;
  gap: 9px;
  padding: 8px 8px 10px;
  border: 1px solid var(--color-border);
  border-radius: var(--radius-md);
  background: var(--color-surface);
  color: var(--color-text-secondary);
  cursor: pointer;
  transition: border-color 0.2s var(--ease-out-quart), background-color 0.2s var(--ease-out-quart), box-shadow 0.2s var(--ease-out-quart);
}

.skin-option:hover {
  border-color: var(--color-border-hover);
}

.skin-option.is-selected {
  border-color: var(--color-brand);
  background: color-mix(in srgb, var(--color-brand) 7%, var(--color-surface-elevated));
  color: var(--color-text-primary);
  box-shadow: 0 0 0 1px var(--color-brand);
}

.skin-option:has(.skin-input:focus-visible) {
  outline: 2px solid var(--color-brand);
  outline-offset: 2px;
}

.skin-input {
  position: absolute;
  inset: 0;
  width: 100%;
  height: 100%;
  margin: 0;
  opacity: 0;
  cursor: pointer;
}

/* The miniatures use each skin's own colours, fixed on purpose: the 纸墨 miniature looks
   the same whichever skin is showing it. */
.skin-swatch {
  position: relative;
  display: flex;
  height: 62px;
  overflow: hidden;
  border-radius: 8px;
  box-shadow: inset 0 0 0 1px rgba(110, 116, 130, 0.2);
}

.swatch-rail {
  width: 24%;
  display: flex;
  flex-direction: column;
  gap: 5px;
  padding: 10px 5px;
}

.swatch-rail i {
  display: block;
  height: 5px;
  border-radius: 2px;
}

.swatch-main {
  flex: 1;
  display: flex;
  flex-direction: column;
  gap: 6px;
  padding: 9px 9px 0;
}

.swatch-title {
  width: 46%;
  height: 6px;
  border-radius: 2px;
}

.swatch-card {
  flex: 1;
  display: flex;
  flex-direction: column;
  gap: 4px;
  padding: 7px 7px 0;
}

.swatch-card i {
  display: block;
  height: 4px;
  border-radius: 2px;
}

.swatch-card i:nth-child(1) { width: 70%; }
.swatch-card i:nth-child(2) { width: 50%; opacity: 0.5; }

.swatch-card em {
  width: 34%;
  height: 7px;
  margin-top: 2px;
}

/* 纸墨: warm paper, dark ink rail, hairline card, square-ish corners. */
.skin-swatch--paper { background: #f3efe6; }
.skin-swatch--paper .swatch-rail { background: #1d2a24; }
.skin-swatch--paper .swatch-rail i { background: rgba(243, 239, 230, 0.32); }
.skin-swatch--paper .swatch-rail i:nth-child(2) { background: #6a9382; }
.skin-swatch--paper .swatch-title { background: #202b26; border-radius: 1px; }
.skin-swatch--paper .swatch-card { background: #fbf8f0; border: 1px solid #ded5c7; border-bottom: 0; border-radius: 4px 4px 0 0; }
.skin-swatch--paper .swatch-card i { background: #34423a; }
.skin-swatch--paper .swatch-card em { background: #2f6350; border-radius: 2px; }

/* 日知: rice paper, a narrow light rail under a cinnabar seal, a landscape card, mineral blue. */
.skin-swatch--rizhi { background: #f6f4ee; }
.skin-swatch--rizhi .swatch-rail { width: 15%; padding-inline: 4px; background: #fbfaf6; box-shadow: 1px 0 0 #e6e2d8; }
.skin-swatch--rizhi .swatch-rail i { background: #dcd8cd; border-radius: 3px; }
.skin-swatch--rizhi .swatch-rail i:first-child { background: #c2452f; border-radius: 2px; }
.skin-swatch--rizhi .swatch-rail i:nth-child(2) { background: #2f6f87; }
.skin-swatch--rizhi .swatch-title { background: #1f2a2e; border-radius: 2px; box-shadow: 0 3px 0 -1px #dde874; }
.skin-swatch--rizhi .swatch-card { background: linear-gradient(180deg, #f3f6f0 0 34%, #a8cdbf 34% 58%, #3e7f95 58%); border-radius: 7px 7px 0 0; box-shadow: 0 4px 12px rgba(31, 42, 46, 0.1); }
.skin-swatch--rizhi .swatch-card i { background: #1f2a2e; }
.skin-swatch--rizhi .swatch-card em { background: #fff; border-radius: 999px; }

/* 明窗: a cool grey canvas, a white sidebar with an indigo current item, a white card. */
.skin-swatch--mingchuang { background: #f3f4f9; }
.skin-swatch--mingchuang .swatch-rail { background: #fff; box-shadow: 1px 0 0 #e4e7f1; }
.skin-swatch--mingchuang .swatch-rail i { background: #e4e7f1; border-radius: 3px; }
.skin-swatch--mingchuang .swatch-rail i:first-child { background: #4f46e5; border-radius: 2px; }
.skin-swatch--mingchuang .swatch-rail i:nth-child(2) { background: #eef0fe; }
.skin-swatch--mingchuang .swatch-title { background: #1b2238; border-radius: 3px; }
.skin-swatch--mingchuang .swatch-card { background: #fff; border-radius: 7px 7px 0 0; box-shadow: 0 0 0 1px #e4e7f1, 0 4px 12px rgba(27, 34, 56, 0.06); }
.skin-swatch--mingchuang .swatch-card i { background: #475069; }
.skin-swatch--mingchuang .swatch-card em { background: #4f46e5; border-radius: 4px; }

.skin-copy {
  min-width: 0;
  display: flex;
  flex-direction: column;
  line-height: 1.35;
}

.skin-copy b {
  font-size: 13.5px;
  font-weight: 600;
}

.skin-copy small {
  margin-top: 2px;
  color: var(--color-text-tertiary);
  font-size: 11.5px;
}

.skin-check {
  position: absolute;
  top: 13px;
  right: 13px;
  width: 18px;
  height: 18px;
  padding: 3px;
  border-radius: 50%;
  background: var(--color-brand);
  color: var(--color-on-brand);
  opacity: 0;
  transform: scale(0.6);
  transition: opacity 0.2s var(--ease-out-quart), transform 0.2s var(--ease-spring);
}

.is-selected .skin-check {
  opacity: 1;
  transform: none;
}

/* Compact: a segmented row, as in the account menu. */
.skin-picker--compact {
  gap: 0;
  padding: 3px;
  border: 1px solid var(--color-border);
  border-radius: var(--radius-full);
  background: var(--color-surface-subtle);
}

.skin-picker--compact .skin-option {
  align-items: center;
  justify-content: center;
  min-height: 34px;
  padding: 0 8px;
  border: 0;
  border-radius: var(--radius-full);
  background: transparent;
}

.skin-picker--compact .skin-option.is-selected {
  background: var(--color-surface-elevated);
  color: var(--color-brand);
  box-shadow: var(--shadow-rest);
}

.skin-picker--compact .skin-copy b {
  font-size: 13px;
  white-space: nowrap;
}

@media (pointer: coarse) {
  .skin-picker--compact .skin-option { min-height: 40px; }
}

@media (prefers-reduced-motion: reduce) {
  .skin-option,
  .skin-check { transition: none; }
}
</style>
