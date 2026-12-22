<template>
  <div class="stage">
    <div ref="frame" class="stage-frame">
      <div v-if="!path" class="stage-empty">
        <svg width="26" height="26" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.5" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true"><rect x="3" y="4" width="18" height="16" rx="2.5"/><circle cx="9" cy="10" r="2"/><path d="m21 16-5.5-5.5L6 20"/></svg>
        <strong>这道题没有图片</strong>
        <span>仍可修正学科、年级或学生</span>
      </div>
      <div
        v-else
        ref="view"
        class="stage-view"
        :class="{ 'is-zoomed': zoom > 1, 'is-dragging': dragging }"
        @pointerdown="onDown"
        @pointermove="onMove"
        @pointerup="onUp"
        @pointercancel="drag = null; dragging = false"
        @wheel.ctrl.prevent="onPinch"
      >
        <div class="stage-canvas" :style="{ width: `${box.width * zoom}px`, height: `${box.height * zoom}px` }">
          <img v-image-state
            :key="path"
            :src="imageUrl(path, sharp)"
            :alt="`第 ${index + 1} 张照片`"
            :style="photoStyle"
            draggable="false"
            @load="onLoad"
            @error="onError"
          >
        </div>
      </div>
    </div>

    <div v-if="path" class="stage-bar">
      <div v-if="images.length > 1" class="strip" role="group" aria-label="照片">
        <button
          v-for="(item, i) in images"
          :key="item"
          type="button"
          class="strip-item"
          :aria-label="`第 ${i + 1} 张，共 ${images.length} 张`"
          :aria-pressed="i === index"
          @click="index = i"
        >
          <img v-image-state :src="imageUrl(item)" alt="">
          <span class="cx-num" aria-hidden="true">{{ i + 1 }}</span>
        </button>
      </div>
      <div class="tools" role="group" aria-label="查看照片">
        <button type="button" class="tool" :disabled="zoom <= 1" aria-label="缩小" title="缩小" @click="zoomTo(zoom / STEP)">
          <svg width="16" height="16" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" aria-hidden="true"><path d="M5 12h14"/></svg>
        </button>
        <button type="button" class="tool tool-level cx-num" :disabled="zoom === 1" aria-label="适合窗口" title="适合窗口" @click="zoomTo(1)">{{ Math.round(zoom * 100) }}%</button>
        <button type="button" class="tool" :disabled="zoom >= MAX" aria-label="放大" title="放大" @click="zoomTo(zoom * STEP)">
          <svg width="16" height="16" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" aria-hidden="true"><path d="M12 5v14M5 12h14"/></svg>
        </button>
        <span class="tool-rule" aria-hidden="true"></span>
        <button type="button" class="tool" aria-label="向右转" title="向右转（只影响查看，不改动照片）" @click="turn">
          <svg width="16" height="16" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.9" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true"><path d="M20 9a8 8 0 1 0-1.6 7.6"/><path d="M20 4v5h-5"/></svg>
        </button>
        <a class="tool" :href="imageUrl(path, true)" target="_blank" rel="noopener noreferrer" :aria-label="`在新标签页打开第 ${index + 1} 张原图`" title="在新标签页打开原图">
          <svg width="15" height="15" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true"><path d="M14 4h6v6"/><path d="M20 4l-8 8"/><path d="M18 14v5a1 1 0 0 1-1 1H5a1 1 0 0 1-1-1V7a1 1 0 0 1 1-1h5"/></svg>
        </a>
      </div>
    </div>
  </div>
</template>

<script setup lang="ts">
import { computed, nextTick, onBeforeUnmount, onMounted, reactive, ref, watch } from 'vue'
import { vImageState } from '@shared/utils/imageState'
import { imageUrl } from './options'

/** Shows an item's photos one at a time: click or pinch to zoom, drag to move around, turn a sideways page. */
const props = defineProps<{ images: string[] }>()

const STEP = 1.5
const MAX = 5
const frame = ref<HTMLElement | null>(null)
const view = ref<HTMLElement | null>(null)
const box = reactive({ width: 0, height: 0 })
const index = ref(0)
const zoom = ref(1)
const turns = ref(0)
// The medium copy is usually cached from the list, so it shows first and the original replaces it.
const sharp = ref(false)
let sharpFailed = false

const path = computed(() => props.images[index.value] ?? '')

const photoStyle = computed(() => {
  const sideways = turns.value % 2 === 1
  return {
    width: `${(sideways ? box.height : box.width) * zoom.value}px`,
    height: `${(sideways ? box.width : box.height) * zoom.value}px`,
    transform: `translate(-50%, -50%) rotate(${turns.value * 90}deg)`,
  }
})

function reset() {
  zoom.value = 1
  turns.value = 0
  sharp.value = false
  sharpFailed = false
}

watch(() => props.images, () => { index.value = 0; reset() })
watch(index, reset)

function onLoad() {
  if (!sharp.value && !sharpFailed) sharp.value = true
}

function onError() {
  // Keep the medium copy when only the original cannot be read.
  if (!sharp.value) return
  sharpFailed = true
  sharp.value = false
}

/** Zooms while the given point of the view (its centre by default) stays where it is. */
async function zoomTo(target: number, at?: { x: number, y: number }) {
  const el = view.value
  const next = Math.min(MAX, Math.max(1, target < 1.05 ? 1 : target))
  if (!el || next === zoom.value) return
  const x = at?.x ?? el.clientWidth / 2
  const y = at?.y ?? el.clientHeight / 2
  const ratio = next / zoom.value
  const left = (el.scrollLeft + x) * ratio - x
  const top = (el.scrollTop + y) * ratio - y
  zoom.value = next
  await nextTick()
  el.scrollTo(left, top)
}

function turn() {
  turns.value = (turns.value + 1) % 4
}

const pointIn = (event: MouseEvent) => {
  const rect = view.value!.getBoundingClientRect()
  return { x: event.clientX - rect.left, y: event.clientY - rect.top }
}

function onPinch(event: WheelEvent) {
  void zoomTo(zoom.value * Math.exp(-event.deltaY / 120), pointIn(event))
}

// A press that does not move is a click (zoom in there, or back to fit); a moving one drags the page.
// Touch scrolls natively, so only a tap is handled for it.
const drag = ref<{ x: number, y: number, left: number, top: number } | null>(null)
const dragging = ref(false)

function onDown(event: PointerEvent) {
  if (event.button !== 0 || !view.value) return
  drag.value = { x: event.clientX, y: event.clientY, left: view.value.scrollLeft, top: view.value.scrollTop }
  if (event.pointerType === 'mouse') view.value.setPointerCapture(event.pointerId)
}

function onMove(event: PointerEvent) {
  const from = drag.value
  if (!from || !view.value) return
  const dx = event.clientX - from.x
  const dy = event.clientY - from.y
  if (Math.hypot(dx, dy) > 4) dragging.value = true
  if (dragging.value && event.pointerType === 'mouse') view.value.scrollTo(from.left - dx, from.top - dy)
}

function onUp(event: PointerEvent) {
  if (drag.value && !dragging.value) void zoomTo(zoom.value > 1 ? 1 : 2.25, pointIn(event))
  drag.value = null
  dragging.value = false
}

let observer: ResizeObserver | undefined
onMounted(() => {
  const measure = () => {
    box.width = frame.value?.clientWidth ?? 0
    box.height = frame.value?.clientHeight ?? 0
  }
  measure()
  observer = new ResizeObserver(measure)
  if (frame.value) observer.observe(frame.value)
})
onBeforeUnmount(() => observer?.disconnect())
</script>

<style scoped>
.stage {
  display: flex;
  flex-direction: column;
  min-width: 0;
  min-height: 0;
  background: color-mix(in srgb, var(--ink) 9%, var(--paper));
}

.stage-frame {
  position: relative;
  flex: 1;
  min-height: 0;
  overflow: hidden;
}

.stage-view {
  position: absolute;
  inset: 0;
  overflow: hidden;
  cursor: zoom-in;
  user-select: none;
}

.stage-view.is-zoomed {
  overflow: auto;
  overscroll-behavior: contain;
  cursor: grab;
  scrollbar-width: none;
}

.stage-view.is-dragging {
  cursor: grabbing;
}

.stage-view::-webkit-scrollbar {
  display: none;
}

.stage-canvas {
  position: relative;
}

.stage-canvas img {
  position: absolute;
  top: 50%;
  left: 50%;
  max-width: none;
  padding: 18px;
  object-fit: contain;
  -webkit-user-drag: none;
}

.stage-empty {
  height: 100%;
  display: grid;
  align-content: center;
  justify-items: center;
  gap: 4px;
  color: var(--color-text-tertiary);
  font-size: 13px;
}

.stage-empty strong {
  margin-top: 8px;
  color: var(--color-text-secondary);
  font-size: 14px;
  font-weight: 600;
}

/* ---------- Photos and tools ---------- */

.stage-bar {
  display: flex;
  align-items: center;
  gap: 12px;
  min-height: 56px;
  padding: 8px 12px;
  border-top: 1px solid var(--color-border);
  background: color-mix(in srgb, var(--paper) 60%, var(--paper-high));
}

.strip {
  display: flex;
  gap: 8px;
  min-width: 0;
  padding: 3px;
  overflow-x: auto;
  scrollbar-width: none;
}

.strip-item {
  position: relative;
  width: 48px;
  height: 48px;
  flex: none;
  padding: 0;
  overflow: hidden;
  border: 1px solid var(--color-border);
  border-radius: var(--radius-sm);
  background: var(--color-surface-subtle);
  cursor: pointer;
  transition: box-shadow 0.2s var(--ease-out-quart), border-color 0.2s var(--ease-out-quart);
}

.strip-item img {
  display: block;
  width: 100%;
  height: 100%;
  object-fit: cover;
  object-position: top;
}

.strip-item span {
  position: absolute;
  right: 3px;
  bottom: 3px;
  min-width: 16px;
  padding: 0 4px;
  border-radius: 5px;
  background: color-mix(in srgb, var(--ink) 72%, transparent);
  color: var(--paper-high);
  font-size: 10.5px;
  line-height: 16px;
}

.strip-item:hover {
  border-color: var(--color-border-hover);
}

.strip-item[aria-pressed='true'] {
  border-color: var(--color-brand);
  box-shadow: 0 0 0 2px color-mix(in srgb, var(--color-brand) 30%, transparent);
}

/* The strip's tiles are too small for the failed label; the icon alone stays. */
.strip-item[data-image-state='failed']::after {
  content: none;
}

.strip-item[data-image-state='failed']::before {
  top: 12px;
}

.tools {
  display: flex;
  align-items: center;
  gap: 2px;
  margin-left: auto;
}

.tool {
  min-width: 34px;
  height: 34px;
  display: inline-grid;
  place-items: center;
  padding: 0;
  border: 0;
  border-radius: var(--radius-sm);
  background: transparent;
  color: var(--color-text-secondary);
  font: inherit;
  cursor: pointer;
  transition: background 0.2s var(--ease-out-quart), color 0.2s var(--ease-out-quart);
}

.tool:hover:not(:disabled) {
  background: color-mix(in srgb, var(--ink) 7%, transparent);
  color: var(--color-text-primary);
}

.tool:disabled {
  cursor: default;
  opacity: 0.4;
}

.tool-level {
  min-width: 50px;
  font-size: 12.5px;
}

.tool-level:disabled {
  opacity: 0.75;
}

.tool-rule {
  width: 1px;
  height: 18px;
  margin: 0 6px;
  background: var(--color-border);
}

.tool:focus-visible,
.strip-item:focus-visible {
  outline: 2px solid var(--color-brand);
  outline-offset: 1px;
}

@media (max-width: 640px) {
  .tool {
    min-width: 40px;
    height: 40px;
  }

  /* The photos need the room; a tap already goes back to fit. */
  .tool-level {
    display: none;
  }

  .tool-rule {
    margin: 0 2px;
  }

  .stage-canvas img {
    padding: 10px;
  }
}
</style>
