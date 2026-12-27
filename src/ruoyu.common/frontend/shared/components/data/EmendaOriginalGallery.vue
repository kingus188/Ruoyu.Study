<template>
  <section ref="gallery" class="original-gallery" aria-label="原图" tabindex="-1">
    <header>
      <h3>原图</h3>
      <span class="counter" aria-live="polite">{{ index + 1 }} / {{ sources.length }}</span>
    </header>
    <div class="frame" :class="{ swipes: sources.length > 1 }" @pointerdown="swipeStart" @pointermove="swipeMove" @pointerup="swipeEnd"
      @pointercancel="swipeCancel" @click.capture="swallowSwipeClick">
      <div ref="trackRef" class="track">
        <div v-for="slide in slides" :key="keyOf(slide)" class="slide" :class="{ 'is-current': keyOf(slide) === current }"
          :style="slideStyle(slide)" :inert="keyOf(slide) !== current || undefined" :aria-hidden="keyOf(slide) !== current || undefined">
          <button v-if="stored(slide.index)?.url" class="photo" type="button" :aria-label="`放大第 ${slide.index + 1} 张原图`" title="查看大图" @click="openViewer">
            <img :src="stored(slide.index)!.url" :alt="`第 ${slide.index + 1} 张原图`" draggable="false">
            <PhotoZoomIcon badge />
          </button>
          <div v-else class="photo placeholder" :aria-busy="!stored(slide.index)?.error">
            <template v-if="stored(slide.index)?.error">
              <p role="alert">{{ stored(slide.index)!.error }}</p>
              <button type="button" @click="loadSource(sources[slide.index]!.id, 'detailUrl')">重新加载此图</button>
            </template>
            <template v-else>
              <img v-if="stored(slide.index, 'thumbnailUrl')?.url" :src="stored(slide.index, 'thumbnailUrl')!.url" alt="" draggable="false">
              <span v-if="slide.index === index" role="status" :class="{ 'preview-caption': stored(slide.index, 'thumbnailUrl')?.url }">正在加载预览图…</span>
            </template>
          </div>
        </div>
      </div>
    </div>
    <nav v-if="sources.length > 1" aria-label="原图翻页">
      <button type="button" class="arrow" aria-label="上一张原图" :disabled="index === 0" @click="index--">‹</button>
      <div class="thumbs">
        <button v-for="(source, offset) in strip" :key="source.id" type="button"
          class="thumb" :aria-label="`第 ${start + offset + 1} 张原图`" :aria-pressed="index === start + offset" @click="index = start + offset">
          <img v-if="images['source:' + source.id + '@thumbnailUrl']?.url" :src="images['source:' + source.id + '@thumbnailUrl']!.url" alt="">
          <span>{{ start + offset + 1 }}</span>
        </button>
      </div>
      <button type="button" class="arrow" aria-label="下一张原图" :disabled="index === sources.length - 1" @click="index++">›</button>
    </nav>

    <dialog ref="viewer" class="viewer" aria-label="原图大图" @cancel.prevent="closeViewer" @close="onViewerClose">
      <ImagePreview inline :visible="viewing" :initial-index="index" :image-urls="urls" :thumbnail-urls="previews"
        :load-image="(i, again) => loadSource(sources[i]!.id, 'fullscreenUrl', again)" :original-urls="originals" :load-original="i => loadSource(sources[i]!.id, 'originalUrl')"
        @update:index="index = $event" @update:visible="closeViewer" />
    </dialog>
  </section>
</template>

<script setup lang="ts">
import { useLazyImage } from '../../composables/useLazyImage'
import { keyOf, useSwipeFrame } from '../../composables/useSwipeTrack'
import PhotoZoomIcon from '../common/PhotoZoomIcon.vue'
import { computed, ref, watch } from 'vue'
import ImagePreview from './ImagePreview.vue'
import type { EmendaImagePurpose, EmendaImageState, EmendaSource } from '../../types/emenda'

const props = defineProps<{
  sources: EmendaSource[]
  images: Record<string, EmendaImageState>
  loadSource: (id: string, size?: EmendaImagePurpose, again?: boolean) => Promise<void>
}>()
const index = ref(0)
const gallery = ref<HTMLElement | null>(null)
const { state: { shouldLoad } } = useLazyImage(gallery)
function focusGallery() {
  gallery.value?.focus({ preventScroll: true })
  gallery.value?.scrollIntoView({ block: 'nearest' })
}
defineExpose({ focusGallery })
const viewer = ref<HTMLDialogElement>()
const viewing = ref(false)
/** What has been read of a picture in one size, if anything. */
const stored = (i: number, size: EmendaImagePurpose = 'detailUrl') => props.images['source:' + props.sources[i]?.id + '@' + size]
const previews = computed(() => props.sources.map((_, i) => stored(i)?.url || stored(i, 'thumbnailUrl')?.url || ''))
const urls = computed(() => props.sources.map((_, i) => stored(i, 'fullscreenUrl')?.url || ''))
const originals = computed(() => props.sources.map((_, i) => stored(i, 'originalUrl')?.url || ''))
/** Somebody is about to turn pages: the small pictures on either side come first. */
const touched = ref(false)
const { trackRef, slides, current, slideStyle, swipeStart, swipeMove, swipeEnd, swipeCancel, swallowSwipeClick }
  = useSwipeFrame(index, () => props.sources.length, { gap: 12, approach: () => { touched.value = true } })
watch([index, () => touched.value || viewing.value], ([i, near]) => {
  if (!near) return
  for (const beside of [i - 1, i + 1]) {
    if (props.sources[beside] && !stored(beside, 'thumbnailUrl')) void props.loadSource(props.sources[beside]!.id, 'thumbnailUrl')
  }
})
const currentId = computed(() => props.sources[index.value]?.id)
const currentImage = computed(() => stored(index.value))
const stripSize = 3
const start = computed(() => Math.floor(index.value / stripSize) * stripSize)
const strip = computed(() => props.sources.slice(start.value, start.value + stripSize))

watch(() => props.sources.length, count => { index.value = Math.min(index.value, Math.max(count - 1, 0)) })
function openViewer() {
  viewer.value?.showModal()
  viewing.value = true
}
function closeViewer() {
  viewing.value = false
  viewer.value?.close()
}
function onViewerClose() {
  // A delayed native close event may arrive after the user has retried.
  if (viewer.value?.open) return
  viewing.value = false
  // Paging may have replaced the button that opened the viewer.
  const photo = gallery.value?.querySelector<HTMLElement>('.is-current button.photo') ?? gallery.value
  photo?.focus({ preventScroll: true })
}
watch([currentId, currentImage, shouldLoad], ([id, state, visible]) => {
  if (visible && id && !state) void props.loadSource(id, 'detailUrl')
}, { immediate: true })
// Prioritize the selected page, then fill the visible strip thumbnails serially.
watch([() => currentImage.value?.url, () => strip.value.map(source => source.id).join('|')], async ([ready], _, onCleanup) => {
  if (!ready) return
  let cancelled = false
  onCleanup(() => { cancelled = true })
  for (const source of strip.value) {
    if (cancelled) break
    if (!props.images['source:' + source.id + '@thumbnailUrl']) await props.loadSource(source.id, 'thumbnailUrl')
  }
}, { immediate: true })
</script>

<style scoped>
.original-gallery { min-width: 0; align-self: start; padding: 10px; color: var(--ink); border: 1px solid var(--line); border-radius: var(--radius-md); background: var(--paper-high); }
header, nav, .thumbs { display: flex; align-items: center; }
header, nav { justify-content: space-between; gap: 8px; }
header { margin-bottom: 12px; }
h3 { font: 600 .9375rem/1.5 var(--font-sans); }
.counter { color: var(--ink-muted); font: 12px/1.4 var(--font-sans); font-variant-numeric: tabular-nums; }
button { font: inherit; color: inherit; cursor: pointer; }
.frame { position: relative; height: 156px; overflow: hidden; border: 1px solid var(--line); border-radius: 8px; background: var(--paper-deep); }
.frame.swipes { touch-action: pan-y pinch-zoom; }
/* Moves with the finger, then arrives in `slideMs`. */
.track { position: absolute; inset: 0; transition: transform .32s var(--ease-out-quart); }
.slide { position: absolute; top: 0; bottom: 0; width: 100%; }
.photo { position: relative; display: grid; place-items: center; width: 100%; height: 100%; padding: 4px; border: 0; background: none; cursor: zoom-in; }
.photo:focus-visible { outline: 2px solid var(--color-brand); outline-offset: -3px; border-radius: 7px; }
.photo img { height: 100%; width: 100%; min-height: 0; object-fit: contain; filter: drop-shadow(0 1px 3px rgb(32 43 38 / 15%)); }
.placeholder { align-content: center; gap: 10px; padding: 18px; cursor: default; color: var(--color-text-secondary); font-size: 14px; text-align: center; }
.placeholder:has(img) { grid-template-rows: minmax(0, 1fr); padding: 10px; }
.preview-caption { position: absolute; bottom: 12px; padding: 4px 10px; border: 1px solid var(--line); border-radius: 6px; background: var(--paper-high); }
.placeholder button, .arrow { min-height: 40px; border: 1px solid var(--line); border-radius: 8px; background: var(--paper-high); padding: 0 10px; }
nav { margin-top: 10px; }
.thumbs { min-width: 0; gap: 6px; }
.thumb { position: relative; width: clamp(36px, 7vw, 54px); height: 46px; overflow: hidden; padding: 2px; border: 1px solid var(--line); border-radius: 6px; background: white; }
.thumb img { display: block; width: 100%; height: 100%; object-fit: cover; object-position: top; }
.thumb span { position: absolute; bottom: 0; right: 0; min-width: 14px; background: var(--ink-soft); color: white; font: 10px/1.45 var(--font-sans); font-variant-numeric: tabular-nums; border-top-left-radius: 4px; }
.thumb[aria-pressed=true] { border: 2px solid var(--color-brand); }
.arrow { min-width: 44px; min-height: 44px; color: var(--color-brand); font-size: 17px; }
.arrow:disabled { opacity: .4; cursor: default; }
.viewer { position: fixed; inset: 0; width: 100%; height: 100dvh; max-width: none; max-height: none; padding: 0; margin: 0; border: 0; background: var(--ink); }
@media (max-width: 959px) {
  .frame { height: 112px; }
}
@media (prefers-reduced-motion: reduce) { .track { transition: none; } }
</style>
