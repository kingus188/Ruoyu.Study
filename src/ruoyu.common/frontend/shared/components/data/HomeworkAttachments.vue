<template>
  <section v-if="attachments?.length" class="assignment-attachments" aria-label="作业附件">
    <h3>作业附件</h3>
    <div v-if="images.length" class="attachment-images">
      <button v-for="(item, index) in images" :key="item.imagePath!" type="button" @click="previewIndex = index; preview = true">
        <img :src="imageUrl(item.imagePath!, 'medium')" :alt="item.displayName || `作业图片 ${index + 1}`" loading="lazy" />
      </button>
    </div>
    <ul v-if="links.length" class="attachment-links">
      <li v-for="(item, index) in links" :key="index"><a :href="safeUrl(item.url)" target="_blank" rel="noopener noreferrer">{{ item.displayName || item.url }}</a></li>
    </ul>
    <ImagePreview v-model:visible="preview" :image-urls="images.map(item => imageUrl(item.imagePath!, 'full'))" :initial-index="previewIndex" />
  </section>
</template>
<script setup lang="ts">
import { computed, ref, watch } from 'vue'
import ImagePreview from './ImagePreview.vue'
import { resolveImageUrl } from '../../utils/url'
export interface HomeworkAttachment { id?: string; kind: string; imagePath?: string | null; url?: string | null; displayName?: string | null; sortOrder?: number }
const props = defineProps<{ attachments?: HomeworkAttachment[] | null }>()
const preview = ref(false)
const previewIndex = ref(0)
const safeUrl = (value?: string | null) => {
  try { const url = new URL(value || ''); return ['http:', 'https:'].includes(url.protocol) && !url.username && !url.password ? url.href : undefined }
  catch { return undefined }
}
const images = computed(() => (props.attachments ?? []).filter(a => a.kind === 'image' && a.imagePath))
const links = computed(() => (props.attachments ?? []).filter(a => a.kind === 'link' && safeUrl(a.url)))
const imageUrl = (path: string, size: string) => resolveImageUrl(`/api/image?path=${encodeURIComponent(path)}&size=${size}`) || ''
watch(() => props.attachments, () => { preview.value = false; previewIndex.value = 0 })
</script>
<style scoped>
.assignment-attachments { margin: 20px 0; }
h3 { font-size: 14px; margin: 0 0 12px; }
.attachment-images { display: grid; grid-template-columns: repeat(3, minmax(0, 1fr)); gap: 10px; }
.attachment-images button { padding: 0; overflow: hidden; border: 1px solid var(--color-border); border-radius: 8px; background: var(--color-surface); cursor: pointer; }
.attachment-images img { width: 100%; aspect-ratio: 1; object-fit: cover; display: block; }
.attachment-links { padding-left: 20px; }
.attachment-links li { margin: 10px 0; overflow-wrap: anywhere; }
a { color: var(--color-brand); }
</style>
