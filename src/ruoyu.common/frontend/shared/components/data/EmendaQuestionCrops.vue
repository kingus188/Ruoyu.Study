<template>
  <div v-if="view.images.length" ref="gallery" class="crop-parts" :style="{ '--crop-aspect': aspect }">
    <RecordPhotoGallery :images="previews" :thumbnails="thumbnails" lazy-thumbnails @thumbnail-visible="loadThumbnail" @select="active = $event" @preview="previewPart">
      <template #unavailable="{ index }">
        <div class="placeholder" role="status">
          <template v-if="medium[index]?.error">题图加载失败 <button type="button" @click="loadCrop(view.question.id, index, 'medium')">重新加载</button></template>
          <template v-else>正在加载题图…</template>
        </div>
      </template>
    </RecordPhotoGallery>
    <p v-if="fullParts[active]?.error" role="alert">裁图原图加载失败，请再次点图重试。</p>
    <dialog v-if="preview" ref="lightbox" class="part-dialog" aria-label="错题裁图大图" @close="viewing = false; preview = null">
      <ImagePreview inline :visible="viewing" :initial-index="preview.index" :image-urls="preview.urls" @update:visible="lightbox?.close()" />
    </dialog>
  </div>
  <p v-else class="placeholder">暂无裁图</p>
</template>
<script setup lang="ts">
import { computed, nextTick, ref, watch } from 'vue'
import { useLazyImage } from '../../composables/useLazyImage'
import RecordPhotoGallery from './RecordPhotoGallery.vue'
import ImagePreview from './ImagePreview.vue'
import type { EmendaImageSize, EmendaImageState, EmendaQuestionView } from '../../types/emenda'

const props = defineProps<{
  view: EmendaQuestionView; images: Record<string, EmendaImageState>
  cropKey: (id: string, index: number, size?: EmendaImageSize) => string
  loadCrop: (id: string, index: number, size?: EmendaImageSize) => Promise<void>
}>()
const gallery = ref<HTMLElement | null>(null)
const { state: { shouldLoad } } = useLazyImage(gallery)
const active = ref(0)
const aspect = computed(() => {
  const image = props.view.images[active.value]
  return image?.width && image.height ? image.width / image.height : 2.5
})
function parts(size: EmendaImageSize) {
  return props.view.images.map((_, index) => props.images[props.cropKey(props.view.question.id, index, size)])
}
const medium = computed(() => parts('medium'))
const thumbnails = computed(() => parts('small').map(part => part?.url || ''))
const previews = computed(() => medium.value.map((part, i) => part?.url || thumbnails.value[i] || ''))
function loadThumbnail(index: number) {
  if (index !== active.value && !previews.value[index]) void props.loadCrop(props.view.question.id, index, 'small')
}
watch([active, shouldLoad], ([index, visible]) => {
  if (visible && props.view.images[index]) void props.loadCrop(props.view.question.id, index, 'medium')
}, { immediate: true })
const fullParts = computed(() => parts('full'))
const lightbox = ref<HTMLDialogElement>()
const viewing = ref(false)
const preview = ref<{ urls: string[]; index: number } | null>(null)
async function previewPart(target: number) {
  if (!previews.value[target]) return
  await Promise.all(props.view.images.map((_, i) => props.loadCrop(props.view.question.id, i, 'full')))
  const urls = fullParts.value.map(part => part?.url || '')
  const url = urls[target]
  if (!url) return
  preview.value = urls.every(Boolean) ? { urls, index: target } : { urls: [url], index: 0 }
  await nextTick()
  if (lightbox.value?.isConnected) {
    lightbox.value.showModal()
    viewing.value = true
  }
}
</script>
<style scoped>
.crop-parts { min-width: 0; }
.crop-parts :deep(.detail-image-wrapper) { aspect-ratio: var(--crop-aspect); min-height: 106px; max-height: 44svh; }
.crop-parts :deep(.record-photos) { margin-bottom: 0; }
.placeholder { height: 100%; display: flex; align-items: center; justify-content: center; gap: 8px; color: var(--ink-muted); font-size: 14px; }
[role=alert] { color: var(--seal); font-size: 14px; }
.part-dialog { position: fixed; inset: 0; margin: 0; padding: 0; border: 0; border-radius: 0; width: 100%; max-width: none; height: 100dvh; max-height: none; overflow: hidden; background: #0e1724; }
</style>
