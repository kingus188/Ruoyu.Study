<template>
  <section class="record-photos" :aria-label="paper ? '试卷照片' : '题目图片'">
    <div ref="frame" class="detail-image-wrapper" :class="{ paper, swipes: images.length > 1 }" @pointerdown="swipeStart" @pointermove="swipeMove"
      @pointerup="swipeEnd" @pointercancel="swipeCancel" @click.capture="swallowSwipeClick">
      <div ref="trackRef" class="photo-track">
        <div v-for="slide in slides" :key="keyOf(slide)" class="photo-slide" :class="{ 'is-current': keyOf(slide) === current }"
          :style="slideStyle(slide)" :inert="keyOf(slide) !== current || undefined" :aria-hidden="keyOf(slide) !== current || undefined">
          <button v-if="shown(slide.index)" type="button" class="preview-photo" :aria-label="paper ? '放大原卷' : `放大第 ${slide.index + 1} 张图片`"
            title="查看大图" @click="emit('preview', slide.index)">
            <template v-if="paper">
              <span class="paper-frame" :class="{ 'is-broken': broken.get(images[slide.index]!) === false }" :style="{ '--ratio': ratios[slide.index] || 1 }">
                <img v-image-state :src="shown(slide.index)" :alt="`原卷第 ${slide.index + 1} 页`" draggable="false"
                  @load="fitPaper($event, slide.index)" @error="failPaper(slide.index)" />
                <slot v-if="broken.get(images[slide.index]!) !== false" name="overlay" :index="slide.index" />
              </span>
              <PhotoZoomIcon badge />
            </template>
            <MistakePhoto v-else :key="attempts[slide.index]" :src="images[slide.index]!" :placeholder="thumbnails[slide.index]"
              :alt="`第 ${slide.index + 1} 张题图`" @loaded="broken.delete(images[slide.index]!); renewTile(slide.index)"
              @failed="covered => broken.set(images[slide.index]!, covered)" />
          </button>
          <div v-if="broken.has(images[slide.index]!)" class="photo-notice" :class="{ 'over-photo': broken.get(images[slide.index]!) }" role="alert">
            <span>{{ broken.get(images[slide.index]!) ? '大图' : paper ? '本页' : '题图' }}没有加载出来 <button type="button" @click="reload(slide.index)">重新加载</button></span>
          </div>
          <!-- The small page already in the strip stands in for the large one, with word of how that is doing. -->
          <div v-if="!images[slide.index]" class="photo-pending" :class="{ 'over-photo': shown(slide.index) }">
            <slot name="unavailable" :index="slide.index" />
          </div>
        </div>
      </div>
      <button v-if="canDelete" type="button" class="delete-photo" aria-label="删除当前图片" @click="emit('delete', index)">×</button>
    </div>
    <div v-if="images.length > 1" class="gallery-controls">
      <div ref="strip" class="thumbnail-strip" :aria-label="paper ? '选择页码' : '选择题图'">
        <div v-for="(url, i) in images" :key="i" class="thumb-cell">
          <button type="button" v-lazy-thumbnail="i" class="thumbnail-item" :class="{ active: i === index }"
            :aria-label="paper ? `显示第 ${i + 1} 页` : `显示第 ${i + 1} 张题图`" :aria-pressed="i === index" @click="index = i">
            <img v-if="paper && (thumbnails[i] || url)" v-image-state :src="thumbnails[i] || url" alt="" />
            <MistakePhoto v-else-if="thumbnails[i] || url" :key="`${attempts[i]}-${tileAttempts[i]}`" :src="thumbnails[i] || url" alt="" loading="lazy"
              @loaded="lostTiles.delete(i)" @failed="lostTiles.add(i)" />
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
import { reactive, ref, watch, type ObjectDirective } from 'vue'
import { observeImage } from '../../composables/useLazyImage'
import { keyOf, useSwipeFrame } from '../../composables/useSwipeTrack'
import PhotoZoomIcon from '../common/PhotoZoomIcon.vue'
import { vImageState } from '../../utils/imageState'
import MistakePhoto from '../common/MistakePhoto.vue'

const props = defineProps<{ paper?: boolean; images: string[]; thumbnails: string[]; canDelete?: boolean; lazyThumbnails?: boolean }>()
const emit = defineEmits<{ preview: [index: number]; delete: [index: number]; reload: [index: number]; thumbnailVisible: [index: number]; approach: [] }>()
const index = defineModel<number>('index', { default: 0 })
const ratios = ref<Record<number, number>>({})
function fitPaper(event: Event, i: number) {
  const image = event.target as HTMLImageElement
  if (image.naturalHeight) ratios.value[i] = image.naturalWidth / image.naturalHeight
  // After a page that cannot be shown, what loads here is the small one.
  if (broken.has(props.images[i]!)) broken.set(props.images[i]!, true)
}
/** Pictures that did not arrive, and whether the small one shows in their place. */
const broken = reactive(new Map<string, boolean>())
const attempts = reactive<Record<number, number>>({})
function shown(i: number) {
  const url = props.images[i] || ''
  return props.paper && (!url || broken.has(url)) ? props.thumbnails[i] || url : url
}
/** A page that cannot be shown leaves the small one of the strip in its place, unless that has failed as well. */
function failPaper(i: number) {
  const url = props.images[i]
  if (url) broken.set(url, !broken.has(url) && !!props.thumbnails[i] && props.thumbnails[i] !== url)
}
/** Tiles of the strip that did not arrive. */
const lostTiles = new Set<number>()
const tileAttempts = reactive<Record<number, number>>({})
function renewTile(i: number) {
  if (lostTiles.delete(i)) tileAttempts[i] = (tileAttempts[i] ?? 0) + 1
}
/** Asks for both sizes again: where one did not arrive, the other often has not either. */
function reload(i: number) {
  broken.delete(props.images[i]!)
  attempts[i] = (attempts[i] ?? 0) + 1
  emit('reload', i)
}
/** The viewer over the page has closed: what had failed gets another try, and the photo in view is the place to go on from. */
function resume() {
  props.images.forEach((url, i) => {
    if (broken.has(url)) reload(i)
    else renewTile(i)
  })
  return frame.value?.querySelector<HTMLElement>('.is-current .preview-photo') ?? null
}
defineExpose({ resume })
const frame = ref<HTMLElement | null>(null)
const strip = ref<HTMLElement | null>(null)

const observers = new WeakMap<HTMLElement, () => void>()
const vLazyThumbnail: ObjectDirective<HTMLElement, number> = {
  mounted(el, { value }) {
    if (props.lazyThumbnails) observers.set(el, observeImage(el, () => emit('thumbnailVisible', value)))
  },
  unmounted(el) { observers.get(el)?.() },
}

const { trackRef, slides, current, turn, slideStyle, swipeStart, swipeMove, swipeEnd, swipeCancel, swallowSwipeClick }
  = useSwipeFrame(index, () => props.images.length, { gap: 12, approach: () => emit('approach') })
function step(offset: 1 | -1) {
  if (props.paper && (index.value + offset < 0 || index.value + offset >= props.images.length)) return
  turn(offset)
}

watch(index, () => {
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
  /* Clear of the floating close button, on the same edges as the cards below. */
  .detail-drawer .detail-main > .record-photos,
  .detail-drawer:not(.legacy-upload) .skeleton-detail--media > .bone-media { width: auto; margin-top: 14px; margin-inline: 4px; }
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
.detail-image-wrapper.swipes { touch-action: pan-y pinch-zoom; }
/* Moves with the finger, then arrives in `slideMs`. */
.photo-track { position: absolute; inset: 0; transition: transform .32s var(--ease-out-quart); }
.photo-slide { position: absolute; top: 0; bottom: 0; width: 100%; }
.photo-pending { height: 100%; }
.photo-pending.over-photo {
  position: absolute;
  inset: auto 0 10px;
  width: fit-content;
  height: auto;
  max-width: calc(100% - 20px);
  margin: auto;
  padding: 4px 12px;
  border: 1px solid var(--line);
  border-radius: var(--radius-full);
  background: var(--paper-high);
  animation: pending-in .2s ease-out .3s backwards;
}
.photo-notice {
  position: absolute;
  inset: 0;
  display: grid;
  place-items: center;
  pointer-events: none;
  font-size: 14px;
  color: var(--ink-soft);
}
.paper-frame.is-broken::before, .paper-frame.is-broken::after, .preview-photo :deep(.mistake-photo)::before, .preview-photo :deep(.mistake-photo)::after { display: none; }
.photo-notice.over-photo { align-items: end; padding-bottom: 8px; }
.photo-notice > span { display: inline-flex; align-items: center; gap: 4px; padding-left: 14px; border: 1px solid var(--line); border-radius: var(--radius-full); background: var(--paper-high); }
.photo-notice button { min-height: 40px; padding: 0 14px 0 8px; border: 0; background: none; color: var(--color-brand); font: inherit; font-weight: 600; cursor: pointer; pointer-events: auto; }
@keyframes pending-in { from { opacity: 0; } }
@media (prefers-reduced-motion: reduce) { .photo-track { transition: none; } }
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
/* Drawn over the picture, which would cover an outline of the button itself. */
.preview-photo:focus-visible { outline: none; }
.preview-photo:focus-visible::after { content: ''; position: absolute; inset: 0; outline: 2px solid var(--color-brand); outline-offset: -3px; border-radius: 9px; }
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
.thumbnail-item { position: relative; --photo-fit: cover; --photo-position: left top; }
.thumbnail-item :deep(.mistake-photo) { inset: 2px; border-radius: 4px; overflow: hidden; }
.thumbnail-item :deep([data-image-state="failed"])::before { top: calc(50% - 11px); }
.thumbnail-item :deep([data-image-state="failed"])::after { display: none; }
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
