<template>
  <section class="record-photos" aria-label="题目图片">
    <div class="detail-image-wrapper">
      <button v-if="images[index]" type="button" class="preview-photo" :aria-label="`放大第 ${index + 1} 张图片`"
        title="查看大图" @click="emit('preview', index)">
        <MistakeImage :src="images[index]" :alt="`第 ${index + 1} 张题图`" />
      </button>
      <slot v-else name="unavailable" :index="index" />
      <button v-if="canDelete" type="button" class="delete-photo" aria-label="删除当前图片" @click="emit('delete', index)">×</button>
    </div>
    <div v-if="images.length > 1" class="gallery-controls">
      <div ref="strip" class="thumbnail-strip" aria-label="选择题图">
        <div v-for="(url, i) in images" :key="i" class="thumb-cell">
          <button type="button" v-lazy-thumbnail="i" class="thumbnail-item" :class="{ active: i === index }"
            :aria-label="`显示第 ${i + 1} 张题图`" :aria-pressed="i === index" @click="index = i">
            <MistakeImage v-if="thumbnails[i] || url" :src="thumbnails[i] || url" alt="" loading="lazy" />
            <span v-else>{{ i + 1 }}</span>
          </button>
          <button v-if="canDelete" type="button" class="delete-thumb" :aria-label="`删除第 ${i + 1} 张图片`"
            @click="emit('delete', i)">×</button>
        </div>
      </div>
      <div class="image-navigation">
        <button type="button" class="nav-btn prev" aria-label="上一张题图" @click="step(-1)">
          <svg viewBox="0 0 24 24" aria-hidden="true"><path d="m14 6-6 6 6 6" /></svg>
        </button>
        <span class="image-counter" aria-live="polite">{{ index + 1 }} / {{ images.length }}</span>
        <button type="button" class="nav-btn next" aria-label="下一张题图" @click="step(1)">
          <svg viewBox="0 0 24 24" aria-hidden="true"><path d="m10 6 6 6-6 6" /></svg>
        </button>
      </div>
    </div>
  </section>
</template>

<script setup lang="ts">
import { ref, watch, type ObjectDirective } from 'vue'
import { observeImage } from '../../composables/useLazyImage'
import MistakeImage from '../common/MistakeImage.vue'

const props = defineProps<{ images: string[]; thumbnails: string[]; canDelete?: boolean; lazyThumbnails?: boolean }>()
const emit = defineEmits<{ preview: [index: number]; delete: [index: number]; select: [index: number]; thumbnailVisible: [index: number] }>()
const index = ref(0)
const strip = ref<HTMLElement | null>(null)

const observers = new WeakMap<HTMLElement, () => void>()
const vLazyThumbnail: ObjectDirective<HTMLElement, number> = {
  mounted(el, { value }) {
    if (props.lazyThumbnails) observers.set(el, observeImage(el, () => emit('thumbnailVisible', value)))
  },
  unmounted(el) { observers.get(el)?.() },
}

function step(offset: number) {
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
