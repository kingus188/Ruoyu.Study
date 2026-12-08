<template>
  <div v-if="view.images.length" ref="gallery" class="crop-parts" :style="{ '--crop-aspect': aspect }">
    <RecordPhotoGallery :images="previews" :thumbnails="thumbnails" lazy-thumbnails @thumbnail-visible="loadThumbnail" @select="active = $event" @preview="previewPart">
      <template #unavailable="{ index }">
        <div class="placeholder" role="status">
          <template v-if="details[index]?.error">题图加载失败 <button type="button" @click="loadCrop(view.question.id, index, 'detailUrl')">重新加载</button></template>
          <template v-else>正在加载题图…</template>
        </div>
      </template>
    </RecordPhotoGallery>
    <p v-if="enlarged[active]?.error" role="alert">大图加载失败，请再次点图重试。</p>
    <dialog ref="lightbox" class="part-dialog" aria-label="错题裁图大图" @close="viewing = false">
      <ImagePreview inline gallery-gestures :visible="viewing" :initial-index="active" :image-urls="fullscreenUrls" :thumbnail-urls="previews"
        :original-urls="originalUrls" :load-original="i => loadCrop(view.question.id, i, 'originalUrl')"
        @update:index="active = $event" @update:visible="lightbox?.close()" />
    </dialog>
  </div>
  <p v-else class="placeholder">暂无裁图</p>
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
  loadCrop: (id: string, index: number, size?: EmendaImagePurpose) => Promise<void>
}>()
const gallery = ref<HTMLElement | null>(null)
const { state: { shouldLoad } } = useLazyImage(gallery)
const active = ref(0)
const displayImages = computed(() => props.view.primaryImage ? [props.view.primaryImage] : props.view.images)
const aspect = computed(() => {
  const image = displayImages.value[active.value]
  return image?.width && image.height ? image.width / image.height : 2.5
})
function parts(size: EmendaImagePurpose) {
  return displayImages.value.map((_, index) => props.images[props.cropKey(props.view.question.id, index, size)])
}
const details = computed(() => parts('detailUrl'))
const thumbnails = computed(() => parts('thumbnailUrl').map(part => part?.url || ''))
const previews = computed(() => details.value.map((part, i) => part?.url || thumbnails.value[i] || ''))
function loadThumbnail(index: number) {
  if (!thumbnails.value[index]) void props.loadCrop(props.view.question.id, index, 'thumbnailUrl')
}
watch([active, shouldLoad], ([index, visible]) => {
  if (visible && displayImages.value[index]) void props.loadCrop(props.view.question.id, index, 'detailUrl')
}, { immediate: true })
const enlarged = computed(() => parts('fullscreenUrl'))
const fullscreenUrls = computed(() => enlarged.value.map(part => part?.url || ''))
const originalUrls = computed(() => parts('originalUrl').map(part => part?.url || ''))
const lightbox = ref<HTMLDialogElement>()
const viewing = ref(false)
function previewPart(target: number) {
  active.value = target
  lightbox.value?.showModal()
  viewing.value = true
}
watch([viewing, active], ([open, i]) => {
  if (open) void props.loadCrop(props.view.question.id, i, 'fullscreenUrl')
})
watch(() => enlarged.value[active.value]?.error, error => { if (error && lightbox.value?.open) lightbox.value.close() })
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
[role=alert] { color: var(--seal); font-size: 14px; }
.part-dialog { position: fixed; inset: 0; margin: 0; padding: 0; border: 0; border-radius: 0; width: 100%; max-width: none; height: 100dvh; max-height: none; overflow: hidden; background: #0e1724; }
</style>
