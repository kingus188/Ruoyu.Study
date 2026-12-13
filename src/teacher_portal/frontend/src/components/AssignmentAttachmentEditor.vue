<template>
  <section class="attachment-editor" aria-label="作业图片和参考链接">
    <div class="attachment-heading">
      <h3>图片（最多 9 张）</h3>
      <span v-if="modelValue.images.length" class="attachment-count">{{ modelValue.images.length }} / 9</span>
    </div>
    <div class="images" :class="{ empty: modelValue.images.length === 0 }">
      <div v-for="(item, index) in modelValue.images" :key="item.partId || item.path" class="image">
        <img v-image-state :src="imageUrl(item)" :alt="`图片 ${index + 1}`" />
        <span class="image-number" aria-hidden="true">{{ index + 1 }}</span>
        <button type="button" class="remove-image" :disabled="disabled || uploading" :aria-label="`移除图片 ${index + 1}`" @click="removeImage(index)">
          <svg width="16" height="16" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" aria-hidden="true"><path d="m6 6 12 12M6 18 18 6" /></svg>
        </button>
      </div>
      <label v-if="modelValue.images.length < 9" class="upload-tile" :class="{ disabled: disabled || uploading }">
        <input class="upload-input" type="file" aria-label="添加图片" accept="image/jpeg,image/png,image/webp" multiple :disabled="disabled || uploading" @change="upload" />
        <svg class="upload-icon" width="28" height="28" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.5" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true"><rect x="3" y="3" width="18" height="18" rx="3" /><circle cx="8" cy="8" r="1.5" /><path d="m3 16 5-5 4 4 3-3 6 6" /></svg>
        <span class="upload-copy">
          <span class="upload-title">{{ uploading ? '上传中…' : '添加图片' }}</span>
          <span v-if="modelValue.images.length === 0" class="upload-hint">可一次选择多张，单张不超过 15 MB</span>
        </span>
      </label>
    </div>
    <p v-if="uploading" class="upload-status" role="status">图片上传中，请稍候…</p>
    <p v-else-if="modelValue.images.length === 0" class="attachment-help">支持 JPG、PNG、WebP，可上传题目或学习资料。</p>

    <div class="attachment-heading links-heading">
      <h3>参考链接（最多 10 个）</h3>
      <span v-if="modelValue.links.length" class="attachment-count">{{ modelValue.links.length }} / 10</span>
    </div>
    <template v-for="(link, index) in modelValue.links" :key="index">
      <p v-if="link && link === modelValue.exercise" class="attachment-help">已关联学情练习 PDF，编辑作业时保留原文件。</p>
      <div v-else class="link-row">
        <svg class="link-icon" width="18" height="18" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.7" stroke-linecap="round" aria-hidden="true"><path d="m10 13 4-4m-6 6-1 1a4 4 0 0 1-6-6l4-4a4 4 0 0 1 6 0m2 2 1-1a4 4 0 0 1 6 6l-4 4a4 4 0 0 1-6 0" transform="translate(1 1)" /></svg>
        <input :value="link" type="url" inputmode="url" :spellcheck="false" maxlength="2048" :aria-label="`参考链接 ${index + 1}`" placeholder="粘贴 https:// 开头的链接" :disabled="disabled" @input="setLink(index, ($event.target as HTMLInputElement).value)" />
        <button type="button" class="remove-link" :disabled="disabled" :aria-label="`移除参考链接 ${index + 1}`" @click="removeLink(index)">
          <svg width="16" height="16" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" aria-hidden="true"><path d="m6 6 12 12M6 18 18 6" /></svg>
        </button>
      </div>
    </template>
    <button type="button" class="add-link" :disabled="disabled || modelValue.links.length >= 10" @click="change({ links: [...modelValue.links, ''] })">
      <svg width="16" height="16" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" aria-hidden="true"><path d="M12 5v14M5 12h14" /></svg>
      添加链接
    </button>
    <p v-if="error" class="error" role="alert">{{ error }}</p>
  </section>
</template>
<script setup lang="ts">
import { vImageState } from '@shared/utils/imageState'
import { ref, onBeforeUnmount } from 'vue'
import { useAuth } from '@/composables/useAuth'
import { resolveImageUrl } from '@shared/utils/url'
export interface AssignmentDraft { images: { path?: string; partId?: string; preview?: string }[]; links: string[]; exercise?: string; busy?: boolean }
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
  if (props.modelValue.images.length + files.length > 9) { error.value = '图片最多 9 张'; return }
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
onBeforeUnmount(() => { disposed = true; controller.abort() })
</script>
<style scoped>
.attachment-editor { margin: 24px 0; padding-top: 22px; border-top: 1px solid var(--color-border-subtle); }
.attachment-heading { display: flex; align-items: center; justify-content: space-between; gap: 8px; margin-bottom: 12px; }
.attachment-heading h3 { margin: 0; font: inherit; font-size: 14px; font-weight: 600; color: var(--color-text-primary); }
.attachment-count { font-size: 12px; color: var(--color-text-muted); font-variant-numeric: tabular-nums; }
.images { display: grid; grid-template-columns: repeat(3, minmax(0, 1fr)); gap: 10px; }
.images.empty { grid-template-columns: minmax(0, 1fr); }
.image { position: relative; min-width: 0; aspect-ratio: 1; border: 1px solid var(--color-border-subtle); border-radius: 12px; overflow: hidden; background: var(--color-surface); }
.image img { display: block; width: 100%; height: 100%; object-fit: cover; }
.image-number { position: absolute; bottom: 8px; left: 8px; min-width: 21px; padding: 2px 5px; border-radius: 5px; background: #17212bb3; color: #fff; text-align: center; font-size: 11px; }
.remove-image { position: absolute; top: 5px; right: 5px; width: 36px; height: 36px; border: 0; border-radius: 50%; background: #17212bd9; color: #fff; }
button { display: inline-flex; align-items: center; justify-content: center; flex-shrink: 0; font: inherit; cursor: pointer; transition: background .15s, border-color .15s; }
button:disabled { opacity: .45; cursor: not-allowed; }
button:focus-visible { outline: 2px solid var(--color-brand); outline-offset: 3px; }
.remove-image:focus-visible { outline-color: #fff; outline-offset: -4px; }
.upload-tile { position: relative; min-width: 0; aspect-ratio: 1; display: flex; flex-direction: column; align-items: center; justify-content: center; gap: 10px; padding: 12px; box-sizing: border-box; border: 1px dashed color-mix(in srgb, var(--color-brand) 40%, var(--color-border)); border-radius: 12px; background: color-mix(in srgb, var(--color-brand) 3%, var(--color-surface-elevated)); color: var(--color-brand); cursor: pointer; transition: border-color .15s, background .15s; }
.empty .upload-tile { aspect-ratio: auto; min-height: 104px; flex-direction: row; gap: 14px; padding: 18px; }
.upload-input { position: absolute; inset: 0; width: 100%; height: 100%; opacity: 0; cursor: pointer; }
.upload-tile:focus-within { outline: 2px solid var(--color-brand); outline-offset: 3px; }
.upload-tile.disabled { opacity: .55; cursor: not-allowed; }
.upload-input:disabled { cursor: not-allowed; }
.upload-icon { flex-shrink: 0; }
.upload-copy { display: flex; flex-direction: column; gap: 4px; }
.upload-title { font-size: 13px; font-weight: 600; }
.upload-hint { color: var(--color-text-secondary); font-size: 12px; line-height: 1.5; }
.attachment-help, .upload-status { margin: 9px 0 0; color: var(--color-text-secondary); font-size: 12px; line-height: 1.6; }
.upload-status { color: var(--color-brand); }
.links-heading { margin-top: 24px; }
.link-row { display: flex; align-items: center; gap: 10px; min-width: 0; padding: 4px 5px 4px 12px; margin-bottom: 9px; border: 1px solid var(--color-border); border-radius: 10px; background: var(--color-surface); }
.link-row:focus-within { border-color: var(--color-brand); box-shadow: 0 0 0 3px color-mix(in srgb, var(--color-brand) 12%, transparent); }
.link-icon { flex-shrink: 0; color: var(--color-text-muted); }
.link-row input { flex: 1; min-width: 0; height: 38px; padding: 0; border: 0; background: transparent; color: var(--color-text-primary); font: inherit; font-size: 14px; outline: none; }
.link-row input::placeholder { color: var(--color-text-muted); }
.remove-link { width: 36px; height: 36px; border: 0; border-radius: 7px; background: transparent; color: var(--color-text-secondary); }
.add-link { min-height: 42px; gap: 6px; padding: 8px 12px; border: 1px solid var(--color-border); border-radius: 9px; background: var(--color-surface-elevated); color: var(--color-brand); font-size: 13px; font-weight: 500; }
.error { margin: 14px 0 0; padding: 10px 12px; border-radius: 9px; color: var(--color-accent-red); background: color-mix(in srgb, var(--color-accent-red) 6%, var(--color-surface-elevated)); font-size: 13px; line-height: 1.6; }
@media (hover: hover) and (pointer: fine) {
  .upload-tile:hover:not(.disabled) { border-color: var(--color-brand); background: color-mix(in srgb, var(--color-brand) 7%, var(--color-surface-elevated)); }
  .add-link:hover:not(:disabled), .remove-link:hover:not(:disabled) { background: var(--color-surface-subtle); }
  .remove-image:hover:not(:disabled) { background: #17212b; }
}
@media (max-width: 767px) {
  .link-row input { font-size: 16px; }
  .remove-image, .remove-link { width: 40px; height: 40px; }
}
@media (max-width: 359px) {
  .images { gap: 8px; }
  .empty .upload-tile { padding: 14px; gap: 10px; }
  .upload-hint { font-size: 11px; }
  .link-icon { display: none; }
}
@media (prefers-reduced-motion: reduce) {
  button, .upload-tile { transition: none; }
}
</style>
