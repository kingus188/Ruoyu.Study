<template>
  <section class="record-photos" :aria-label="paper ? '试卷照片' : '题目图片'">
    <div class="detail-image-wrapper" :class="{ paper }" @pointerdown="swipeStart" @pointerup="swipeEnd"
      @pointercancel="swipeCancel" @click.capture="swallowSwipeClick">
      <button v-if="images[index]" type="button" class="preview-photo" :aria-label="paper ? '放大原卷' : `放大第 ${index + 1} 张图片`"
        title="查看大图" @click="emit('preview', index)">
        <template v-if="paper">
          <span class="paper-frame" :style="{ '--ratio': ratio }">
            <img :key="images[index]" v-image-state :src="images[index]" :alt="`原卷第 ${index + 1} 页`" @load="fitPaper" />
            <slot name="overlay" :index="index" />
          </span>
          <PhotoZoomIcon badge />
        </template>
        <MistakeImage v-else :src="images[index]" :alt="`第 ${index + 1} 张题图`" />
      </button>
      <slot v-else name="unavailable" :index="index" />
      <button v-if="canDelete" type="button" class="delete-photo" aria-label="删除当前图片" @click="emit('delete', index)">×</button>
    </div>
    <div v-if="images.length > 1" class="gallery-controls">
      <div ref="strip" class="thumbnail-strip" :aria-label="paper ? '选择页码' : '选择题图'">
        <div v-for="(url, i) in images" :key="i" class="thumb-cell">
          <button type="button" v-lazy-thumbnail="i" class="thumbnail-item" :class="{ active: i === index }"
            :aria-label="paper ? `显示第 ${i + 1} 页` : `显示第 ${i + 1} 张题图`" :aria-pressed="i === index" @click="index = i">
            <img v-if="paper && (thumbnails[i] || url)" v-image-state :src="thumbnails[i] || url" alt="" />
            <MistakeImage v-else-if="thumbnails[i] || url" :src="thumbnails[i] || url" alt="" loading="lazy" />
            <span v-else>{{ i + 1 }}</span>
          </button>
          <slot name="badge" :index="i" />
          <button v-if="canDelete" type="button" class="delete-thumb" :aria-label="`删除第 ${i + 1} 张图片`"
            @click="emit('delete', i)">×</button>
        </div>
      </div>
      <div class="image-navigation">
        <button type="button" class="nav-btn prev" :disabled="paper && index === 0" :aria-label="paper ? '上一页' : '上一张题图'" @click="step(-1)">
          <svg viewBox="0 0 24 24" aria-hidden="true"><path d="m14 6-6 6 6 6" /></svg>
        </button>
        <span class="image-counter" aria-live="polite">{{ index + 1 }} / {{ images.length }}</span>
        <button type="button" class="nav-btn next" :disabled="paper && index === images.length - 1" :aria-label="paper ? '下一页' : '下一张题图'" @click="step(1)">
          <svg viewBox="0 0 24 24" aria-hidden="true"><path d="m10 6 6 6-6 6" /></svg>
        </button>
      </div>
    </div>
  </section>
</template>

<script setup lang="ts">
import { ref, onBeforeUnmount, watch, type ObjectDirective } from 'vue'
import { observeImage } from '../../composables/useLazyImage'
import PhotoZoomIcon from '../common/PhotoZoomIcon.vue'
import { vImageState } from '../../utils/imageState'
import MistakeImage from '../common/MistakeImage.vue'

const props = defineProps<{ paper?: boolean; images: string[]; thumbnails: string[]; canDelete?: boolean; lazyThumbnails?: boolean }>()
const emit = defineEmits<{ preview: [index: number]; delete: [index: number]; select: [index: number]; thumbnailVisible: [index: number] }>()
const index = defineModel<number>('index', { default: 0 })
const ratio = ref(1)
function fitPaper(event: Event) {
  const image = event.target as HTMLImageElement
  if (image.naturalHeight) ratio.value = image.naturalWidth / image.naturalHeight
}
const strip = ref<HTMLElement | null>(null)

const observers = new WeakMap<HTMLElement, () => void>()
const vLazyThumbnail: ObjectDirective<HTMLElement, number> = {
  mounted(el, { value }) {
    if (props.lazyThumbnails) observers.set(el, observeImage(el, () => emit('thumbnailVisible', value)))
  },
  unmounted(el) { observers.get(el)?.() },
}

// The viewer turns pages on a horizontal touch swipe, as the zoom does; vertical drags keep scrolling the page.
const swipeDistance = 48
// A click that follows a swipe never acts on the viewer; the guard only covers the gesture that produced it.
const swipeGuardMs = 300
const swiped = ref(false)
let swipe: { id: number; x: number; y: number } | null = null
let swipeGuard: ReturnType<typeof setTimeout> | undefined
function swipeStart(e: PointerEvent) {
  swiped.value = false
  if (!props.paper || !e.isPrimary || e.pointerType === 'mouse') return swipeCancel()
  swipe = { id: e.pointerId, x: e.clientX, y: e.clientY }
}
function swipeEnd(e: PointerEvent) {
  if (!swipe || e.pointerId !== swipe.id) return
  const dx = e.clientX - swipe.x
  const dy = e.clientY - swipe.y
  swipe = null
  if (Math.abs(dx) < swipeDistance || Math.abs(dx) <= Math.abs(dy)) return
  swiped.value = true
  clearTimeout(swipeGuard)
  swipeGuard = setTimeout(() => { swiped.value = false }, swipeGuardMs)
  // One swipe turns one page, and stops at either end like the pager.
  const delta = -Math.sign(dx)
  step(delta)
}
function swipeCancel() {
  swipe = null
}
function swallowSwipeClick(e: MouseEvent) {
  if (!swiped.value) return
  swiped.value = false
  clearTimeout(swipeGuard)
  e.stopPropagation()
}
onBeforeUnmount(() => clearTimeout(swipeGuard))

function step(offset: number) {
  if (props.paper && (index.value + offset < 0 || index.value + offset >= props.images.length)) return
  index.value = (index.value + offset + props.images.length) % props.images.length
}

watch(() => props.images.length, length => {
  index.value = Math.min(index.value, Math.max(0, length - 1))
})

watch(index, () => {
  emit('select', index.value)
  const track = strip.value
  const cell = track?.children[index.value]
  if (!track || !cell) return
  const bounds = track.getBoundingClientRect()
  const selected = cell.getBoundingClientRect()
  if (selected.left < bounds.left) track.scrollLeft += selected.left - bounds.left
  else if (selected.right > bounds.right) track.scrollLeft += selected.right - bounds.right
}, { flush: 'post' })
</script>

<style>
@media (min-width: 768px) {
  /* A loading photo skeleton takes the same frame, so the drawer opens at its final width. */
  .drawer-overlay > .drawer-container.detail-drawer:is(:has(.record-photos), :not(.legacy-upload):has(.skeleton-detail--media)) {
    width: min(1100px, calc(100vw - 48px));
    max-width: none;
  }
  .drawer-overlay > .drawer-container.detail-drawer:is(:has(.record-photos), :not(.legacy-upload):has(.skeleton-detail--media)) .drawer-body {
    padding: 28px 22px 20px;
  }
  .detail-drawer .detail-main:has(> .record-photos) {
    display: grid;
    grid-template-columns: minmax(0, 3fr) minmax(0, 2fr);
    align-items: start;
    gap: clamp(16px, 2vw, 28px);
  }
  .detail-drawer .detail-main:has(> .record-photos):has(.recap) {
    grid-template-columns: repeat(2, minmax(0, 1fr));
  }
}
@media (max-width: 767px) {
  .detail-drawer:has(.recap) .detail-image-wrapper { aspect-ratio: 1.9; }
}
</style>

<style scoped>
.record-photos {
  min-width: 0;
  margin-bottom: 14px;
}
.detail-image-wrapper {
  position: relative;
  width: 100%;
  aspect-ratio: 3 / 2;
  max-height: 38svh;
  overflow: hidden;
  border: 1px solid var(--line);
  border-radius: 10px;
  background: var(--paper);
}
.detail-image-wrapper.paper { touch-action: pan-y pinch-zoom; }
.preview-photo {
  position: absolute;
  inset: 0;
  width: 100%;
  height: 100%;
  padding: 0;
  border: 0;
  background: transparent;
  cursor: zoom-in;
}
.paper .preview-photo { container-type: size; display: grid; place-items: center; }
.paper-frame { display: block; position: relative; width: min(100cqw, 100cqh * var(--ratio)); aspect-ratio: var(--ratio); }
.preview-photo:focus-visible { outline: 2px solid var(--color-brand); outline-offset: -3px; }
.preview-photo img {
  display: block;
  width: 100%;
  height: 100%;
  object-fit: contain;
}
.gallery-controls {
  display: flex;
  align-items: center;
  justify-content: space-between;
  gap: 8px;
  margin-top: 6px;
}
.thumbnail-strip {
  display: flex;
  gap: 6px;
  min-width: 0;
  overflow-x: auto;
  padding: 2px;
  scrollbar-width: thin;
}
.thumb-cell { position: relative; flex: none; }
.thumbnail-item {
  display: block;
  width: 58px;
  height: 44px;
  padding: 2px;
  border: 1px solid var(--line);
  border-radius: 7px;
  overflow: hidden;
  background: var(--paper-high);
  cursor: pointer;
}
.thumbnail-item img { width: 100%; height: 100%; object-fit: cover; display: block; border-radius: 4px; }
.thumbnail-item.active { border-color: var(--color-brand); box-shadow: 0 0 0 1px var(--color-brand); }
.image-navigation { display: flex; flex: none; align-items: center; gap: 2px; }
.nav-btn {
  display: grid;
  place-items: center;
  width: 36px;
  height: 40px;
  padding: 0;
  background: transparent;
  border: none;
  border-radius: 7px;
  color: var(--ink-soft);
  cursor: pointer;
}
.nav-btn:disabled { opacity: .4; cursor: default; }
.nav-btn svg { width: 16px; height: 16px; fill: none; stroke: currentColor; stroke-width: 1.8; }
.image-counter { color: var(--ink-soft); font-size: 12px; font-variant-numeric: tabular-nums; white-space: nowrap; }
@media (hover: hover) {
  .nav-btn:hover { background: var(--paper-deep); color: var(--color-brand); }
  .thumbnail-item:hover { border-color: var(--color-brand); }
}
.delete-photo, .delete-thumb {
  position: absolute;
  top: 4px;
  right: 4px;
  display: grid;
  place-items: center;
  border: 0;
  border-radius: 50%;
  background: var(--color-accent-red);
  color: white;
  cursor: pointer;
}
.delete-photo { inset: 8px auto auto 8px; width: 32px; height: 32px; }
.delete-thumb { width: 18px; height: 18px; }
@media (min-width: 768px) {
  .record-photos { margin-bottom: 0; }
  .detail-image-wrapper { aspect-ratio: 8 / 5; max-height: 56svh; }
}
</style>
