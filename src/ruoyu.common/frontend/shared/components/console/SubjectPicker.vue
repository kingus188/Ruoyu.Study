<template>
  <div class="subject-picker">
    <div class="picker-bar">
      <span class="picker-count">已选 <b>{{ options.filter(o => modelValue.includes(o.value)).length }}</b> / {{ options.length }}</span>
      <span class="picker-tools">
        <button type="button" class="cx-link" :disabled="disabled || options.every(o => modelValue.includes(o.value))" @click="emit('update:modelValue', ordered([...modelValue, ...options.map(o => o.value)]))">全选</button>
        <button type="button" class="cx-link" :disabled="disabled || modelValue.length === 0" @click="emit('update:modelValue', [])">清空</button>
      </span>
    </div>
    <div class="picker-grid" role="group" :aria-label="label">
      <label v-for="s in options" :key="s.value" class="picker-tile" :class="{ 'is-on': modelValue.includes(s.value) }">
        <input type="checkbox" :checked="modelValue.includes(s.value)" :disabled="disabled" @change="toggle(s.value)">
        <span class="picker-glyph" aria-hidden="true">{{ subjectGlyph(s.label) }}</span>
        <span class="picker-name">{{ s.label }}</span>
        <svg class="picker-tick" width="14" height="14" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2.6" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true"><path d="m5 12.5 4.5 4.5L19 7.5"/></svg>
      </label>
    </div>
    <p v-if="baseline" class="picker-diff" :class="{ 'is-idle': !opened.length && !closed.length }" aria-live="polite">
      <template v-if="!opened.length && !closed.length">还没有改动</template>
      <template v-else>
        <span v-if="opened.length" class="diff-open">{{ addedLabel }} {{ opened.join('、') }}</span>
        <span v-if="closed.length" class="diff-close">{{ removedLabel }} {{ closed.join('、') }}</span>
      </template>
    </p>
  </div>
</template>

<script setup lang="ts">
import { computed } from 'vue'
import { orderSubjects, subjectGlyph, type ConsoleOption } from '@shared/utils/consoleLists'

const props = withDefaults(defineProps<{
  modelValue: number[]
  options: ConsoleOption[]
  label: string
  /** The subjects chosen before this edit; when given, the picker lists what saving will change. */
  baseline?: number[] | null
  disabled?: boolean
  /** How the change line names subjects that saving adds and removes. */
  addedLabel?: string
  removedLabel?: string
}>(), { baseline: null, disabled: false, addedLabel: '新开放', removedLabel: '将关闭' })

const emit = defineEmits<{ 'update:modelValue': [value: number[]] }>()

// A subject Student reports but the options do not list keeps its value and reads as #value.
const names = (values: number[]) => values.map(v => props.options.find(o => o.value === v)?.label ?? `#${v}`)
const opened = computed(() => props.baseline ? names(ordered(props.modelValue.filter(v => !props.baseline!.includes(v)))) : [])
const closed = computed(() => props.baseline ? names(ordered(props.baseline.filter(v => !props.modelValue.includes(v)))) : [])

const ordered = (values: number[]) => orderSubjects(values, props.options)

function toggle(value: number) {
  const next = props.modelValue.includes(value)
    ? props.modelValue.filter(v => v !== value)
    : [...props.modelValue, value]
  emit('update:modelValue', ordered(next))
}
</script>

<style scoped>
.picker-bar {
  display: flex;
  align-items: center;
  justify-content: space-between;
  gap: 12px;
  margin-bottom: 10px;
}

.picker-count {
  color: var(--color-text-tertiary);
  font-size: 12.5px;
  font-variant-numeric: tabular-nums;
}

.picker-count b {
  color: var(--color-text-primary);
  font-weight: 600;
}

.picker-tools {
  display: flex;
  gap: 2px;
  margin-right: -9px;
}

.picker-grid {
  display: grid;
  grid-template-columns: repeat(auto-fill, minmax(104px, 1fr));
  gap: 8px;
}

.picker-tile {
  position: relative;
  display: flex;
  align-items: center;
  gap: 9px;
  min-height: 44px;
  padding: 7px 10px 7px 8px;
  border: 1px solid var(--color-border);
  border-radius: 12px;
  background: var(--paper-high);
  color: var(--color-text-secondary);
  font-size: 13.5px;
  cursor: pointer;
  user-select: none;
  transition: border-color 0.15s ease, background 0.15s ease, color 0.15s ease, box-shadow 0.15s ease;
}

.picker-tile:hover {
  border-color: var(--color-border-hover);
}

.picker-tile input {
  position: absolute;
  opacity: 0;
  pointer-events: none;
}

.picker-tile:has(input:focus-visible) {
  outline: 2px solid var(--color-brand);
  outline-offset: 2px;
}

.picker-tile:has(input:disabled) {
  cursor: not-allowed;
  opacity: 0.6;
}

.picker-glyph {
  width: 28px;
  height: 28px;
  flex: none;
  display: grid;
  place-items: center;
  border-radius: 8px;
  background: color-mix(in srgb, var(--ink) 5%, var(--paper-high));
  color: var(--color-text-tertiary);
  font-family: var(--font-display);
  font-size: 14px;
  font-weight: 600;
  transition: background 0.15s ease, color 0.15s ease;
}

.picker-name {
  flex: 1;
  min-width: 0;
  white-space: nowrap;
}

.picker-tick {
  flex: none;
  color: var(--color-brand);
  opacity: 0;
  transform: scale(0.6);
  transition: opacity 0.15s ease, transform 0.2s var(--ease-spring, ease);
}

.picker-tile.is-on {
  border-color: color-mix(in srgb, var(--color-brand) 50%, transparent);
  background: color-mix(in srgb, var(--color-brand) 7%, var(--paper-high));
  box-shadow: inset 0 0 0 1px color-mix(in srgb, var(--color-brand) 22%, transparent);
  color: var(--color-text-primary);
  font-weight: 500;
}

.picker-tile.is-on .picker-glyph {
  background: var(--color-brand);
  color: var(--paper-high);
}

.picker-tile.is-on .picker-tick {
  opacity: 1;
  transform: none;
}

.picker-diff {
  display: flex;
  flex-wrap: wrap;
  gap: 6px 14px;
  margin-top: 12px;
  padding: 9px 12px;
  border-radius: 10px;
  background: color-mix(in srgb, var(--color-brand) 6%, var(--paper-high));
  color: var(--color-text-secondary);
  font-size: 12.5px;
  line-height: 1.6;
}

.picker-diff.is-idle {
  background: color-mix(in srgb, var(--ink) 4%, var(--paper-high));
  color: var(--color-text-muted);
}

.diff-open,
.diff-close {
  display: inline-flex;
  align-items: center;
  gap: 6px;
}

.diff-open::before,
.diff-close::before {
  content: "";
  width: 7px;
  height: 7px;
  border-radius: 50%;
}

.diff-open { color: var(--color-accent-green); }
.diff-open::before { background: var(--color-accent-green); }
.diff-close { color: var(--color-accent-red); }
.diff-close::before { background: var(--color-accent-red); }

@media (prefers-reduced-motion: reduce) {
  .picker-tick { transition: none; }
}
</style>
