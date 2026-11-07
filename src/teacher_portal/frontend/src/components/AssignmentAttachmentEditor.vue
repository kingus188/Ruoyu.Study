<template>
  <section class="attachment-editor">
    <label class="field-title">布置图片（最多 9 张）</label>
    <div class="images">
      <div v-for="(item, index) in modelValue.images" :key="item.partId || item.path" class="image">
        <img :src="imageUrl(item)" :alt="`布置图片 ${index + 1}`" />
        <button type="button" :disabled="disabled || uploading" :aria-label="`移除布置图片 ${index + 1}`" @click="removeImage(index)">移除</button>
      </div>
    </div>
    <input type="file" accept="image/jpeg,image/png,image/webp" multiple :disabled="disabled || uploading || modelValue.images.length >= 9" @change="upload" />
    <p v-if="uploading" role="status">图片上传中…</p>
    <label class="field-title">参考链接（最多 10 个）</label>
    <div v-for="(link, index) in modelValue.links" :key="index" class="link-row">
      <input :value="link" type="url" maxlength="2048" :aria-label="`参考链接 ${index + 1}`" placeholder="https://…" :disabled="disabled" @input="setLink(index, ($event.target as HTMLInputElement).value)" />
      <button type="button" :disabled="disabled" :aria-label="`移除参考链接 ${index + 1}`" @click="removeLink(index)">移除</button>
    </div>
    <button type="button" :disabled="disabled || modelValue.links.length >= 10" @click="change({ links: [...modelValue.links, ''] })">＋ 添加链接</button>
    <p v-if="error" class="error" role="alert">{{ error }}</p>
  </section>
</template>
<script setup lang="ts">
import { ref, onBeforeUnmount } from 'vue'
import { useAuth } from '@/composables/useAuth'
import { resolveImageUrl } from '@shared/utils/url'
export interface AssignmentDraft { images: { path?: string; partId?: string; preview?: string }[]; links: string[]; busy?: boolean }
const props = defineProps<{ modelValue: AssignmentDraft; disabled?: boolean }>()
const emit = defineEmits<{ 'update:modelValue': [value: AssignmentDraft] }>()
const { apiFetch } = useAuth()
const uploading = ref(false)
const error = ref('')
const controller = new AbortController()
let disposed = false
const change = (value: Partial<AssignmentDraft>) => emit('update:modelValue', { ...props.modelValue, ...value })
const removeImage = (index: number) => change({ images: props.modelValue.images.filter((_, i) => i !== index) })
const setLink = (index: number, value: string) => change({ links: props.modelValue.links.map((link, i) => i === index ? value : link) })
const removeLink = (index: number) => change({ links: props.modelValue.links.filter((_, i) => i !== index) })
const imageUrl = (item: AssignmentDraft['images'][number]) => resolveImageUrl(`/api/image?path=${encodeURIComponent(item.path || item.preview || '')}&size=medium`) || ''
const upload = async (event: Event) => {
  const input = event.target as HTMLInputElement
  const files = Array.from(input.files || [])
  input.value = ''
  if (uploading.value || props.disabled || files.length === 0) return
  error.value = ''
  if (props.modelValue.images.length + files.length > 9) { error.value = '布置图片最多 9 张'; return }
  if (files.some(file => !['image/jpeg', 'image/png', 'image/webp'].includes(file.type) || file.size > 15 * 1024 * 1024)) {
    error.value = '请选择 JPEG、PNG 或 WebP 图片，单张不超过 15MB'; return
  }
  uploading.value = true
  change({ busy: true })
  const images = [...props.modelValue.images]
  try {
    for (const file of files) {
      const body = new FormData(); body.append('file', file)
      const response = await apiFetch('/api/image/upload-part', { method: 'POST', body, signal: controller.signal })
      const result = await response.json()
      if (!response.ok || !result.partId) throw new Error('图片上传失败，请重试')
      if (disposed) return
      images.push({ partId: result.partId, preview: result.ossPath })
      change({ images: [...images], busy: true })
    }
  } catch (failure) { if (!disposed) error.value = failure instanceof Error ? failure.message : '图片上传失败' }
  finally { if (!disposed) { uploading.value = false; change({ images, busy: false }) } }
}
onBeforeUnmount(() => { disposed = true; controller.abort(); change({ busy: false }) })
</script>
<style scoped>
.attachment-editor { margin: 20px 0; }
.field-title { display: block; font-weight: 600; font-size: 14px; margin: 16px 0 10px; }
.images { display: grid; grid-template-columns: repeat(3, minmax(0, 1fr)); gap: 8px; margin-bottom: 10px; }
.image img { width: 100%; aspect-ratio: 1; object-fit: cover; border-radius: 8px; }
button { padding: 6px 10px; border: 1px solid var(--color-border); border-radius: 6px; color: var(--color-text-primary); background: var(--color-surface); cursor: pointer; }
button:disabled { opacity: .5; cursor: default; }
.link-row { display: flex; gap: 8px; margin-bottom: 8px; }
.link-row input { flex: 1; min-width: 0; padding: 8px; border: 1px solid var(--color-border); border-radius: 6px; background: var(--color-surface); color: var(--color-text-primary); }
.error { color: var(--color-danger, #b42318); font-size: 13px; }
</style>
