<template>
  <section class="original-gallery" aria-label="上传原图">
    <header>
      <h3>上传原图</h3>
      <span class="counter" aria-live="polite">{{ index + 1 }} / {{ sources.length }}</span>
    </header>
    <button v-if="currentImage?.url" class="photo" type="button" :aria-label="`放大第 ${index + 1} 张原图`" @click="openViewer">
      <img :src="currentImage.url" :alt="`第 ${index + 1} 张上传原图`">
      <span class="enlarge" aria-hidden="true">查看大图 ↗</span>
    </button>
    <div v-else class="photo placeholder" :aria-busy="!currentImage?.error">
      <template v-if="currentImage?.error">
        <p role="alert">{{ currentImage.error }}</p>
        <button type="button" @click="loadSource(sources[index]!.id)">重新加载此图</button>
      </template>
      <span v-else role="status">正在加载原图…</span>
    </div>
    <nav v-if="sources.length > 1" aria-label="原图翻页">
      <button type="button" class="arrow" aria-label="上一张原图" :disabled="index === 0" @click="index--">‹</button>
      <div class="thumbs">
        <button v-for="(source, offset) in strip" :key="source.id" type="button"
          class="thumb" :aria-label="`第 ${start + offset + 1} 张原图`" :aria-pressed="index === start + offset" @click="index = start + offset">
          <img v-if="images['source:' + source.id]?.url" :src="images['source:' + source.id]!.url" alt="">
          <span>{{ start + offset + 1 }}</span>
        </button>
      </div>
      <button type="button" class="arrow" aria-label="下一张原图" :disabled="index === sources.length - 1" @click="index++">›</button>
    </nav>

    <dialog ref="viewer" class="viewer" aria-label="原图大图" @close="viewing = false">
      <ImagePreview inline :visible="viewing" :initial-index="index" :image-urls="urls"
        @update:index="index = $event" @update:visible="viewer?.close()" />
    </dialog>
  </section>
</template>

<script setup lang="ts">
import { computed, ref, watch } from 'vue'
import ImagePreview from './ImagePreview.vue'
import type { EmendaImageState, EmendaSource } from '../../types/emenda'

const props = defineProps<{
  sources: EmendaSource[]
  images: Record<string, EmendaImageState>
  loadSource: (id: string) => Promise<void>
}>()
const index = ref(0)
const viewer = ref<HTMLDialogElement>()
const viewing = ref(false)
const urls = computed(() => props.sources.map(source => props.images['source:' + source.id]?.url || ''))
const currentId = computed(() => props.sources[index.value]?.id)
const currentImage = computed(() => props.images['source:' + currentId.value])
const stripSize = 3
const start = computed(() => Math.floor(index.value / stripSize) * stripSize)
const strip = computed(() => props.sources.slice(start.value, start.value + stripSize))

watch(() => props.sources.length, count => { index.value = Math.min(index.value, Math.max(count - 1, 0)) })
function openViewer() {
  viewer.value?.showModal()
  viewing.value = true
}
watch([currentId, currentImage], ([id, state]) => {
  if (id && !state) void props.loadSource(id)
}, { immediate: true })
// The API serves originals only. Prioritize the selected page, then fill the visible thumbnails serially.
watch([() => currentImage.value?.url, () => strip.value.map(source => source.id).join('|')], async ([ready], _, onCleanup) => {
  if (!ready) return
  let cancelled = false
  onCleanup(() => { cancelled = true })
  for (const source of strip.value) {
    if (cancelled) break
    if (!props.images['source:' + source.id]) await props.loadSource(source.id)
  }
}, { immediate: true })
watch(() => currentImage.value?.error, error => { if (error && viewer.value?.open) viewer.value.close() })
</script>

<style scoped>
.original-gallery { min-width: 0; align-self: start; padding: 16px; color: var(--ink); border: 1px solid var(--line); border-radius: var(--radius-md); background: var(--paper-high); }
header, nav, .thumbs { display: flex; align-items: center; }
header, nav { justify-content: space-between; gap: 8px; }
header { margin-bottom: 12px; }
h3 { font: 600 19px/1.4 var(--font-display); }
.counter { color: var(--ink-muted); font: 12px/1.4 var(--font-mono); }
button { font: inherit; color: inherit; cursor: pointer; }
.photo { position: relative; display: grid; place-items: center; width: 100%; height: clamp(260px, 46dvh, 440px); overflow: hidden; padding: 10px; border: 1px solid var(--line); border-radius: 8px; background: var(--paper-deep); cursor: zoom-in; }
.photo img { height: 100%; width: 100%; min-height: 0; object-fit: contain; filter: drop-shadow(0 1px 3px rgb(32 43 38 / 15%)); }
.enlarge { position: absolute; right: 8px; bottom: 8px; padding: 4px 9px; border-radius: 6px; background: var(--ink-soft); color: white; font-size: 12px; }
.placeholder { align-content: center; gap: 10px; padding: 18px; cursor: default; color: var(--color-text-secondary); font-size: 14px; text-align: center; }
.placeholder button, .arrow { min-height: 40px; border: 1px solid var(--line); border-radius: 8px; background: var(--paper-high); padding: 0 10px; }
nav { margin-top: 10px; }
.thumbs { min-width: 0; gap: 6px; }
.thumb { position: relative; width: clamp(36px, 7vw, 54px); height: 46px; overflow: hidden; padding: 2px; border: 1px solid var(--line); border-radius: 6px; background: white; }
.thumb img { display: block; width: 100%; height: 100%; object-fit: cover; object-position: top; }
.thumb span { position: absolute; bottom: 0; right: 0; min-width: 14px; background: var(--ink-soft); color: white; font: 10px/1.45 var(--font-mono); border-top-left-radius: 4px; }
.thumb[aria-pressed=true] { border: 2px solid var(--color-brand); }
.arrow { min-width: 40px; color: var(--color-brand); font-size: 23px; }
.arrow:disabled { opacity: .4; cursor: default; }
.viewer { position: fixed; inset: 0; width: 100%; height: 100dvh; max-width: none; max-height: none; padding: 0; margin: 0; border: 0; background: var(--ink); }
@media (max-width: 959px) {
  .original-gallery { padding: 12px; }
  .photo { height: clamp(175px, 28dvh, 280px); }
}
</style>
