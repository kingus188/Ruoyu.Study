<template>
  <TransitionGroup ref="gridRef" name="page" tag="ol" class="upload-grid" :aria-label="label">
    <li
      v-for="(img, idx) in items"
      :key="img.previewUrl"
      class="upload-thumb"
      :class="[`is-${img.status}`, { 'is-dragged': dragFrom === idx, 'is-target': dragOver === idx && dragFrom !== idx }]"
      :draggable="canReorder"
      @dragstart="startDrag(idx, $event)"
      @dragover="dragAcross(idx, $event)"
      @dragend="endDrag"
      @drop="dropOn(idx, $event)"
    >
      <div class="thumb-frame">
        <button type="button" class="thumb-open" :aria-label="`放大查看第 ${number(idx)} 张`" @click="emit('open', idx)">
          <img :src="img.previewUrl" :alt="`第 ${number(idx)} 张`" draggable="false" />
        </button>
        <span v-if="img.status === 'uploading'" class="thumb-status uploading" role="status">
          <span class="status-spinner" aria-hidden="true"></span>
          <span>上传中</span>
        </span>
        <button
          v-else-if="img.status === 'error'"
          type="button"
          class="thumb-status error"
          :disabled="disabled"
          :aria-label="`第 ${number(idx)} 张上传失败，重新上传`"
          @click="emit('retry', idx)"
        >
          <svg width="18" height="18" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true">
            <polyline points="23 4 23 10 17 10"/>
            <path d="M20.49 15a9 9 0 1 1-2.12-9.36L23 10"/>
          </svg>
          <span>上传失败</span>
          <span class="thumb-status-action">点按重试</span>
        </button>
        <span v-else-if="img.status === 'done'" class="thumb-done" role="img" aria-label="已上传">
          <svg width="12" height="12" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="3" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true">
            <polyline points="20 6 9 17 4 12"/>
          </svg>
        </span>
        <button
          v-if="!disabled && img.status !== 'uploading'"
          type="button"
          class="thumb-remove"
          :aria-label="`移除第 ${number(idx)} 张`"
          @click="emit('remove', idx)"
        >
          <svg width="12" height="12" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2.6" stroke-linecap="round" aria-hidden="true">
            <line x1="18" y1="6" x2="6" y2="18"/>
            <line x1="6" y1="6" x2="18" y2="18"/>
          </svg>
        </button>
      </div>
      <!-- The page number sits below the picture, between the two buttons that change it. -->
      <div class="thumb-order">
        <button v-if="items.length > 1" type="button" class="thumb-move" data-move="-1" :disabled="disabled || idx === 0" :aria-label="`第 ${number(idx)} 张前移`" title="前移" @click="emit('move', idx, idx - 1)">
          <svg width="15" height="15" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2.2" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true"><path d="m15 18-6-6 6-6"/></svg>
        </button>
        <span class="thumb-index" aria-hidden="true">{{ number(idx) }}</span>
        <button v-if="items.length > 1" type="button" class="thumb-move" data-move="1" :disabled="disabled || idx === items.length - 1" :aria-label="`第 ${number(idx)} 张后移`" title="后移" @click="emit('move', idx, idx + 1)">
          <svg width="15" height="15" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2.2" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true"><path d="m9 18 6-6-6-6"/></svg>
        </button>
      </div>
    </li>
  </TransitionGroup>
</template>

<script setup lang="ts">
import { computed, nextTick, ref } from 'vue'
import type { UploadItem } from '@/composables/useHomeworkSubmission'

const props = withDefaults(defineProps<{
  items: UploadItem[]
  /** Number shown on the first picture; appended pictures continue after the submitted ones. */
  startNumber?: number
  disabled?: boolean
  label?: string
}>(), { startNumber: 1, disabled: false, label: '已选图片' })

const emit = defineEmits<{
  open: [index: number]
  remove: [index: number]
  retry: [index: number]
  move: [from: number, to: number]
}>()

const number = (idx: number) => props.startNumber + idx
const canReorder = computed(() => !props.disabled && props.items.length > 1)

// Dragging a tile reorders the set with a mouse; the arrow buttons do the same by touch and keyboard.
const dragFrom = ref<number | null>(null)
const dragOver = ref<number | null>(null)

const startDrag = (idx: number, event: DragEvent) => {
  if (!canReorder.value) { event.preventDefault(); return }
  dragFrom.value = idx
  if (event.dataTransfer) {
    event.dataTransfer.effectAllowed = 'move'
    event.dataTransfer.setData('text/plain', String(number(idx)))
  }
}

const dragAcross = (idx: number, event: DragEvent) => {
  if (dragFrom.value === null) return
  event.preventDefault()
  if (event.dataTransfer) event.dataTransfer.dropEffect = 'move'
  dragOver.value = idx
}

const endDrag = () => {
  dragFrom.value = null
  dragOver.value = null
}

const dropOn = (idx: number, event: DragEvent) => {
  const from = dragFrom.value
  if (from === null) return
  event.preventDefault()
  endDrag()
  if (from !== idx) emit('move', from, idx)
}

const gridRef = ref<{ $el?: unknown } | null>(null)

/** Keeps the keyboard on the grid after a tile was moved (its arrow), removed or added (a nearby tile). */
const focusTile = async (idx: number, step = 0) => {
  await nextTick()
  const grid = gridRef.value?.$el
  if (!(grid instanceof HTMLElement)) return
  const tile = grid.querySelectorAll<HTMLElement>('.upload-thumb:not(.page-leave-active)')[Math.min(idx, props.items.length - 1)]
  const arrows = step ? [step, -step].map(value => tile?.querySelector<HTMLButtonElement>(`[data-move="${value}"]`)) : []
  const target = arrows.find(button => button && !button.disabled) ?? tile?.querySelector<HTMLElement>('.thumb-open')
  target?.focus({ preventScroll: true })
}

/** The button that opens a picture, for a viewer that goes back to it. */
const tile = (idx: number) => {
  const grid = gridRef.value?.$el
  return grid instanceof HTMLElement ? grid.querySelectorAll<HTMLElement>('.upload-thumb:not(.page-leave-active) .thumb-open')[idx] : null
}

defineExpose({ focusTile, tile })
</script>

<style scoped>
.upload-grid {
  display: grid;
  grid-template-columns: repeat(auto-fill, minmax(104px, 1fr));
  gap: 12px;
  margin: 0;
  padding: 0;
  list-style: none;
}

.upload-thumb {
  display: flex;
  flex-direction: column;
  min-width: 0;
  overflow: hidden;
  border: 1px solid var(--color-border);
  border-radius: 12px;
  background: var(--color-surface-elevated);
  box-shadow: var(--shadow-rest);
  transition: border-color 0.2s var(--ease-out-quart), box-shadow 0.2s var(--ease-out-quart), opacity 0.2s;
}

.upload-thumb[draggable="true"] { cursor: grab; }
.upload-thumb:hover { border-color: var(--color-border-hover); box-shadow: var(--shadow-hover); }
.upload-thumb.is-error { border-color: var(--color-accent-red); }
.upload-thumb.is-dragged { opacity: 0.4; }
.upload-thumb.is-target {
  border-color: var(--color-brand);
  box-shadow: 0 0 0 3px color-mix(in srgb, var(--color-brand) 22%, transparent);
}

.thumb-frame {
  position: relative;
  overflow: hidden;
}

.thumb-open {
  display: block;
  width: 100%;
  padding: 0;
  border: 0;
  background: transparent;
  cursor: zoom-in;
}

.thumb-open:focus-visible { outline: 2px solid var(--color-brand); outline-offset: -3px; }

/* The whole page stays visible: a cropped tile hides whether a photo cuts off the work. */
.thumb-open img {
  display: block;
  width: 100%;
  aspect-ratio: 3 / 4;
  object-fit: contain;
  background: color-mix(in srgb, var(--paper-deep) 70%, var(--paper));
  transition: transform 0.35s var(--ease-out-quart);
}

.thumb-open:hover img { transform: scale(1.03); }

.thumb-order {
  display: flex;
  align-items: center;
  justify-content: center;
  min-height: 34px;
  border-top: 1px solid var(--color-border-subtle);
}

.thumb-index {
  flex: 1;
  color: var(--color-text-primary);
  font-size: 13px;
  font-weight: 600;
  line-height: 1;
  text-align: center;
  font-variant-numeric: tabular-nums;
}

.thumb-move {
  flex: 1 1 36%;
  display: grid;
  place-items: center;
  align-self: stretch;
  padding: 0;
  border: 0;
  background: transparent;
  color: var(--color-text-secondary);
  cursor: pointer;
  transition: background 0.15s, color 0.15s;
}

.thumb-move:hover:not(:disabled) {
  background: color-mix(in srgb, var(--color-brand) 9%, transparent);
  color: var(--color-brand);
}

.thumb-move:focus-visible { outline: 2px solid var(--color-brand); outline-offset: -3px; border-radius: 10px; }
.thumb-move:disabled { opacity: 0.28; cursor: default; }

.thumb-status {
  position: absolute;
  inset: 0;
  display: flex;
  flex-direction: column;
  align-items: center;
  justify-content: center;
  gap: 4px;
  padding: 0;
  border: none;
  color: var(--color-surface-elevated);
  font-family: inherit;
  font-size: 12px;
  font-weight: 600;
  line-height: 1.2;
}

.thumb-status.uploading {
  background: color-mix(in srgb, var(--color-text-primary) 52%, transparent);
  pointer-events: none;
}

.thumb-status.error {
  background: color-mix(in srgb, var(--color-accent-red) 84%, transparent);
  cursor: pointer;
}

.thumb-status.error:focus-visible { outline: 2px solid currentColor; outline-offset: -5px; }
.thumb-status.error:disabled { cursor: not-allowed; }

.thumb-status-action {
  font-size: 11px;
  font-weight: 400;
  opacity: 0.9;
}

.status-spinner {
  width: 20px;
  height: 20px;
  border: 2px solid color-mix(in srgb, var(--color-surface-elevated) 35%, transparent);
  border-top-color: var(--color-surface-elevated);
  border-radius: 50%;
  animation: thumb-spin 0.7s linear infinite;
}

.thumb-done {
  position: absolute;
  right: 6px;
  bottom: 6px;
  display: inline-flex;
  align-items: center;
  justify-content: center;
  width: 22px;
  height: 22px;
  border-radius: 50%;
  background: var(--color-brand);
  color: var(--color-surface-elevated);
  box-shadow: 0 0 0 2px var(--color-surface-elevated);
  pointer-events: none;
  animation: thumb-pop 0.3s var(--ease-out-quart);
}

/* 24px visible, 40px to the finger. */
.thumb-remove {
  position: absolute;
  top: 6px;
  right: 6px;
  z-index: 1;
  width: 24px;
  height: 24px;
  padding: 0;
  border-radius: 50%;
  background: color-mix(in srgb, var(--color-text-primary) 72%, transparent);
  color: var(--color-surface-elevated);
  border: none;
  cursor: pointer;
  display: flex;
  align-items: center;
  justify-content: center;
  transition: background 0.2s var(--ease-out-quart);
}

.thumb-remove::before {
  content: '';
  position: absolute;
  inset: -8px;
}

.thumb-remove:hover { background: var(--color-accent-red); }
.thumb-remove:focus-visible { outline: 2px solid var(--color-brand); outline-offset: 2px; }

@media (max-width: 560px) {
  .upload-grid { grid-template-columns: repeat(3, minmax(0, 1fr)); gap: 8px; }
  .thumb-order { min-height: 38px; }
}

/* Tiles slide to their new place, so a changed order can be followed. */
.page-move { transition: transform 0.28s var(--ease-out-quart); }
.page-enter-active { transition: opacity 0.22s var(--ease-out-quart), transform 0.22s var(--ease-out-quart); }
.page-enter-from { opacity: 0; transform: scale(0.94); }
.page-leave-active { display: none; }

@keyframes thumb-spin {
  to { transform: rotate(360deg); }
}

@keyframes thumb-pop {
  from { transform: scale(0.4); opacity: 0; }
}

@media (prefers-reduced-motion: reduce) {
  .status-spinner { animation-duration: 1.6s; }
  .thumb-done { animation: none; }
  .thumb-open img, .page-move, .page-enter-active { transition: none; }
}
</style>
