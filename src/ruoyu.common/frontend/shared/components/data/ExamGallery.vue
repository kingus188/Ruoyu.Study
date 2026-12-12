<template>
  <RecordPhotoGallery v-model:index="index" paper lazy-thumbnails :images="pages" :thumbnails="thumbs"
    @thumbnail-visible="loadThumbnail" @preview="zoom = true">
    <template #unavailable>
      <div class="placeholder">
        <button v-if="failed" class="ip-alert" type="button" @click="loadCurrent">本页读取失败，点击重新加载</button>
        <span v-else role="status">正在读取原卷…</span>
      </div>
    </template>
  </RecordPhotoGallery>
  <ImagePreview v-model:visible="zoom" v-model:index="index" gallery-gestures :initial-index="index"
    :image-urls="pages" :thumbnail-urls="thumbs" :original-urls="originals" :load-original="loadOriginal" />
</template>

<script setup lang="ts">
import { onBeforeUnmount, ref, watch } from 'vue'
import ImagePreview from './ImagePreview.vue'
import RecordPhotoGallery from './RecordPhotoGallery.vue'
import type { EmendaFetcher } from '../../types/emenda'

const props = defineProps<{ path: string; count: number; fetcher: EmendaFetcher }>()
const index = ref(0)
const zoom = ref(false)
const failed = ref(false)
const pages = ref<string[]>(Array(props.count).fill(''))
const thumbs = ref<string[]>(Array(props.count).fill(''))
const originals = ref<string[]>(Array(props.count).fill(''))
const life = new AbortController()
const pending = new Map<string, Promise<void>>()

// Each mounted gallery belongs to one paper. Zoom and inline paging share the same index and display bytes.
async function load(target: string[], i: number, suffix: string) {
  if (i < 0 || i >= target.length || target[i]) return
  const path = props.path + '/pages/' + (i + 1) + suffix
  if (pending.has(path)) return pending.get(path)
  const request = props.fetcher(path, { signal: life.signal }).then(async response => {
    if (!response.ok) throw new Error('Page unavailable')
    const blob = await response.blob()
    if (!life.signal.aborted) target[i] = URL.createObjectURL(blob)
  }).finally(() => pending.delete(path))
  pending.set(path, request)
  return request
}
function loadThumbnail(i: number) {
  if (!pages.value[i]) void load(thumbs.value, i, '?size=thumbnail').catch(() => {})
}
function loadOriginal(i: number) {
  return load(originals.value, i, '')
}
async function loadCurrent() {
  failed.value = false
  const page = index.value
  try { await load(pages.value, page, '?size=medium') }
  catch {
    if (page === index.value) {
      failed.value = true
      zoom.value = false
    }
  }
}
watch(index, loadCurrent, { immediate: true })
watch([index, zoom], ([i, open]) => {
  if (open) for (const n of [i - 1, i + 1]) void load(pages.value, n, '?size=medium').catch(() => {})
})
onBeforeUnmount(() => {
  life.abort()
  for (const url of [...pages.value, ...thumbs.value, ...originals.value]) if (url) URL.revokeObjectURL(url)
})
</script>

<style scoped>
.record-photos { margin: 0; }
.record-photos :deep(.detail-image-wrapper) { aspect-ratio: auto; height: clamp(230px, 47svh, 540px); max-height: none; background: var(--paper-deep); border-radius: var(--radius-lg); }
.record-photos :deep(.preview-photo) { padding: 12px; }
.record-photos :deep(.preview-photo img) { filter: drop-shadow(0 2px 4px rgb(32 43 38 / 14%)); }
.record-photos :deep(.gallery-controls) { margin-top: 10px; }
.record-photos :deep(.image-navigation) { gap: 6px; }
.record-photos :deep(.nav-btn) { width: 40px; height: 44px; }
.record-photos :deep(.nav-btn svg) { width: 20px; height: 20px; }
.record-photos :deep(.image-counter) { font-size: 13px; }
.record-photos :deep(.thumbnail-item) { width: 44px; height: 48px; }
.record-photos :deep(.thumbnail-item img) { object-position: top; }
.placeholder { height: 100%; display: grid; place-items: center; color: var(--ink-muted); font-size: 14px; }
@media (max-height: 700px) and (max-width: 767px) {
  .record-photos :deep(.detail-image-wrapper) { height: clamp(220px, 43svh, 300px); }
}
@media (min-width: 768px) {
  .record-photos :deep(.detail-image-wrapper) { height: clamp(320px, 66svh, 800px); }
}
</style>
