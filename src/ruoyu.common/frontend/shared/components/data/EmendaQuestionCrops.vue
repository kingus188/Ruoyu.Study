<template>
  <div ref="gallery" class="crop-parts" :style="{ '--crop-aspect': aspect }">
    <RecordPhotoGallery ref="photos" v-model:index="active" :images="previews" :thumbnails="thumbnails" lazy-thumbnails @thumbnail-visible="loadThumbnail" @preview="previewPart"
      @reload="i => loadCrop(view.question.id, i, 'detailUrl', true)">
      <template #unavailable="{ index }">
        <div class="placeholder" role="status">
          <template v-if="details[index]?.error">题图加载失败<button type="button" @click="loadCrop(view.question.id, index, 'detailUrl')">重试</button></template>
          <template v-else>正在加载题图…</template>
        </div>
      </template>
    </RecordPhotoGallery>
    <dialog ref="lightbox" class="part-dialog" aria-label="错题裁图大图" @close="leaveViewer">
      <ImagePreview inline gallery-gestures :visible="viewing" :initial-index="active" :image-urls="fullscreenUrls" :thumbnail-urls="previews"
        :load-image="(i, again) => loadCrop(view.question.id, i, 'fullscreenUrl', again)" :original-urls="originalUrls" :load-original="i => loadCrop(view.question.id, i, 'originalUrl')"
        @update:index="active = $event" @update:visible="lightbox?.close()" />
    </dialog>
  </div>
</template>
<script setup lang="ts">
import { computed, ref, watch } from 'vue'
import { useLazyImage } from '../../composables/useLazyImage'
import RecordPhotoGallery from './RecordPhotoGallery.vue'
import ImagePreview from './ImagePreview.vue'
import type { EmendaImagePurpose, EmendaImageState, EmendaQuestionView } from '../../types/emenda'

const props = defineProps<{
  view: EmendaQuestionView; images: Record<string, EmendaImageState>
  cropKey: (id: string, index: number, size?: EmendaImagePurpose) => string
  loadCrop: (id: string, index: number, size?: EmendaImagePurpose, again?: boolean) => Promise<void>
}>()
const gallery = ref<HTMLElement | null>(null)
const { state: { shouldLoad } } = useLazyImage(gallery)
const active = ref(0)
const aspect = computed(() => {
  const image = props.view.images[active.value]
  return image?.width && image.height ? image.width / image.height : 2.5
})
function parts(size: EmendaImagePurpose) {
  return props.view.images.map((_, index) => props.images[props.cropKey(props.view.question.id, index, size)])
}
const details = computed(() => parts('detailUrl'))
const thumbnails = computed(() => parts('thumbnailUrl').map(part => part?.url || ''))
const previews = computed(() => details.value.map((part, i) => part?.url || thumbnails.value[i] || ''))
function loadThumbnail(index: number) {
  if (!thumbnails.value[index]) void props.loadCrop(props.view.question.id, index, 'thumbnailUrl')
}
watch([active, shouldLoad], ([index, visible]) => {
  if (visible && props.view.images[index]) void props.loadCrop(props.view.question.id, index, 'detailUrl')
}, { immediate: true })
const fullscreenUrls = computed(() => parts('fullscreenUrl').map(part => part?.url || ''))
const originalUrls = computed(() => parts('originalUrl').map(part => part?.url || ''))
const lightbox = ref<HTMLDialogElement>()
const viewing = ref(false)
const photos = ref<InstanceType<typeof RecordPhotoGallery> | null>(null)
// Paging replaced the button that opened the viewer, so the browser has nowhere to send the focus back to.
function leaveViewer() {
  viewing.value = false
  photos.value?.resume()?.focus({ preventScroll: true })
}
function previewPart(target: number) {
  active.value = target
  lightbox.value?.showModal()
  viewing.value = true
}
</script>
<style scoped>
.crop-parts { min-width: 0; }
.crop-parts :deep(.detail-image-wrapper) { aspect-ratio: var(--crop-aspect); min-height: 74px; max-height: 112px; }
.crop-parts :deep(.record-photos) { margin-bottom: 0; }
@media (max-width: 650px) {
  .crop-parts :deep(.record-photos) { display: flex; align-items: center; gap: 8px; }
  .crop-parts :deep(.detail-image-wrapper) { flex: 0 0 44%; height: 76px; min-height: 0; }
  .crop-parts :deep(.gallery-controls) { flex: 1; min-width: 0; margin: 0; flex-direction: column; gap: 0; }
  .crop-parts :deep(.thumbnail-strip) { max-width: 100%; }
  .crop-parts :deep(.thumbnail-item) { width: 48px; }
}
.placeholder { height: 100%; display: flex; align-items: center; justify-content: center; gap: 8px; color: var(--ink-muted); font-size: 14px; }
.placeholder { flex-wrap: wrap; align-content: center; gap: 0 4px; }
.placeholder button { min-height: 40px; padding: 0 12px; border: 0; background: none; color: var(--color-brand); font: inherit; font-weight: 600; cursor: pointer; }
.part-dialog { position: fixed; inset: 0; margin: 0; padding: 0; border: 0; border-radius: 0; width: 100%; max-width: none; height: 100dvh; max-height: none; overflow: hidden; background: #0e1724; }
</style>
