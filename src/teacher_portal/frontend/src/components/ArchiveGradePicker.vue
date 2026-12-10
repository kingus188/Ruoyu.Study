<template>
  <div ref="picker" class="archive-grade" @focusout="onFocusOut" @keydown.esc.stop="dismiss">
    <span :id="labelId">年级</span>
    <button ref="trigger" type="button" class="grade-trigger" :id="triggerId"
      :aria-labelledby="`${labelId} ${triggerId}`" aria-haspopup="listbox" :aria-expanded="open"
      :aria-controls="open ? listId : undefined" @click="open ? dismiss() : expand()"
      @keydown.down.prevent="expand" @keydown.up.prevent="expand">
      {{ labels[grade - 1] || '待选' }}
      <svg viewBox="0 0 12 12" aria-hidden="true"><path d="m2 4 4 4 4-4" /></svg>
    </button>
    <div v-if="open" class="grade-popup">
      <div :id="listId" ref="list" class="grade-list" role="listbox" :aria-labelledby="labelId" @scroll="syncIndicator"
        @keydown.down.prevent="focusGrade(active - 1)" @keydown.up.prevent="focusGrade(active + 1)"
        @keydown.home.prevent="focusGrade(labels.length)" @keydown.end.prevent="focusGrade(1)">
        <button v-for="value in gradesDescending" :key="value" type="button" role="option"
          :aria-selected="value === grade" tabindex="-1" @focus="active = value" @click="choose(value)">
          {{ labels[value - 1] }}
          <svg v-if="value === grade" viewBox="0 0 14 14" aria-hidden="true"><path d="m2 7 3 3 7-7" /></svg>
        </button>
      </div>
      <span v-if="indicator" aria-hidden="true" class="scroll-track"><span :style="indicator" /></span>
    </div>
  </div>
</template>

<script setup lang="ts">
import { computed, nextTick, ref, useId, watch } from 'vue'

const props = defineProps<{ labels: string[] }>()
const grade = defineModel<number>({ required: true })
const gradesDescending = computed(() => props.labels.map((_, index) => props.labels.length - index))
const labelId = useId()
const triggerId = useId()
const listId = useId()
const picker = ref<HTMLElement | null>(null)
const trigger = ref<HTMLButtonElement | null>(null)
const list = ref<HTMLElement | null>(null)
const active = ref(0)
const open = ref(false)
const indicator = ref<{ top: string; height: string } | null>(null)

// Overlay scrollbars can disappear at rest. Keep a position cue when the browser reserves no gutter.
function syncIndicator() {
  const menu = list.value
  indicator.value = menu && menu.clientWidth === menu.offsetWidth && menu.scrollHeight > menu.clientHeight
    ? { top: `${100 * menu.scrollTop / menu.scrollHeight}%`, height: `${100 * menu.clientHeight / menu.scrollHeight}%` }
    : null
}

function focusGrade(value: number, alignTop = false) {
  const menu = list.value
  const option = menu?.children[props.labels.length - value] as HTMLButtonElement | undefined
  if (!menu || !option) return
  option.focus({ preventScroll: true })
  if (alignTop || option.offsetTop < menu.scrollTop) menu.scrollTop = option.offsetTop
  else if (option.offsetTop + option.offsetHeight > menu.scrollTop + menu.clientHeight) {
    menu.scrollTop = option.offsetTop + option.offsetHeight - menu.clientHeight
  }
}

async function expand() {
  open.value = true
  await nextTick()
  focusGrade(grade.value || 1, true)
  syncIndicator()
}

function dismiss() {
  open.value = false
  trigger.value?.focus({ preventScroll: true })
}

function choose(value: number) {
  grade.value = value
  dismiss()
}

function onFocusOut(event: FocusEvent) {
  if (event.relatedTarget && !picker.value?.contains(event.relatedTarget as Node)) open.value = false
}

watch(open, (visible, _, onCleanup) => {
  if (!visible) return
  const outside = (event: PointerEvent) => {
    if (!picker.value?.contains(event.target as Node)) open.value = false
  }
  document.addEventListener('pointerdown', outside)
  onCleanup(() => document.removeEventListener('pointerdown', outside))
})
</script>

<style scoped>
.archive-grade {
  position: relative;
  margin-inline-start: auto;
  display: inline-flex;
  align-items: center;
  gap: 6px;
  color: var(--color-text-secondary);
  font-size: 13px;
}
.grade-trigger, .grade-list button {
  display: flex;
  align-items: center;
  justify-content: space-between;
  font: inherit;
  color: var(--color-text-primary);
  cursor: pointer;
}
.grade-trigger {
  width: 4.5em;
  min-height: 44px;
  padding: 4px 9px;
  font-size: 16px;
  background: var(--color-surface-elevated);
  border: 1px solid var(--color-border);
  border-radius: var(--radius-md);
}
svg { width: 12px; fill: none; stroke: currentColor; stroke-width: 1.6; }
.grade-trigger[aria-expanded="true"] svg { transform: rotate(180deg); }
.grade-popup {
  position: absolute;
  z-index: 3;
  inset: calc(100% + 4px) 0 auto auto;
  width: 7em;
  overflow: hidden;
  border: 1px solid var(--color-border);
  border-radius: var(--radius-md);
  background: var(--color-surface-elevated);
  box-shadow: var(--shadow-elevated);
}
.grade-list {
  --row-height: 44px;
  position: relative;
  max-height: calc(3 * var(--row-height));
  overflow-y: scroll;
  overscroll-behavior: contain;
}
.grade-list::-webkit-scrollbar { width: 5px; }
.grade-list::-webkit-scrollbar-track { background: var(--color-surface-subtle); }
.grade-list::-webkit-scrollbar-thumb { background: var(--color-text-muted); border-radius: var(--radius-full); }
.scroll-track {
  position: absolute;
  inset: 5px 3px 5px auto;
  width: 3px;
  border-radius: var(--radius-full);
  background: var(--color-border);
  pointer-events: none;
}
.scroll-track span { position: absolute; inset-inline: 0; border-radius: inherit; background: var(--color-text-muted); }
@supports not selector(::-webkit-scrollbar) {
  .grade-list { scrollbar-width: thin; scrollbar-color: var(--color-text-muted) var(--color-surface-subtle); }
}
.grade-list button {
  width: 100%;
  height: var(--row-height);
  padding-inline: 12px;
  font-size: 15px;
  border: 0;
  background: transparent;
}
.grade-list button:hover { background: var(--color-surface-subtle); }
.grade-list button[aria-selected="true"] { background: var(--color-surface-subtle); color: var(--color-brand); font-weight: 600; }
.grade-list button:focus-visible { outline: 2px solid var(--color-brand); outline-offset: -2px; }
</style>
