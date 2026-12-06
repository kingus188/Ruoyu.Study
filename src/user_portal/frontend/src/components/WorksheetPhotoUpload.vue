<template>
  <section ref="panel" class="mistake-capture ip-panel" tabindex="-1" aria-labelledby="capture-heading"
    :data-defer-update="preparing || busy || files.length ? '' : undefined"
    @dragover.prevent @drop.prevent="addPhotos(Array.from($event.dataTransfer?.files || []))">
    <header class="mistake-capture-head">
      <div>
        <span class="mistake-capture-kicker">上传错题</span>
        <h2 id="capture-heading">{{ heading }}</h2>
        <p>{{ mode ? '请按页序重新选齐整组照片。' : '按试卷页序添加照片，跨页题也请一起提交。' }}</p>
      </div>
      <a class="capture-guide" href="/guides/worksheet-upload.html" target="_blank" rel="noopener" aria-label="上传错题使用说明" title="上传错题使用说明">?</a>
    </header>

    <input ref="picker" hidden type="file" accept="image/jpeg,image/png" multiple @change="picked">
    <button v-if="!files.length" :disabled="preparing || busy" type="button" class="upload-zone" @click="picker?.click()">
      <svg aria-hidden="true" width="34" height="34" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.5">
        <path d="M21 15v4a2 2 0 0 1-2 2H5a2 2 0 0 1-2-2v-4M7 8l5-5 5 5M12 3v12"/>
      </svg>
      <span><strong>点击上传或拖入照片</strong><small>一次最多 30 张 · JPG / PNG · 超过 10 MiB 的照片会自动压缩</small></span>
    </button>
    <template v-else>
      <div class="selection"><strong>已选 {{ files.length }} / 30 张</strong></div>
      <ol class="pages" aria-label="照片页序">
        <li v-for="(photo, index) in previews" :key="photo.url">
          <button type="button" class="photo-preview" :aria-label="'放大查看第 ' + (index + 1) + ' 页'" @click="openPreview(index)">
            <img :src="photo.url" :alt="'第 ' + (index + 1) + ' 页，' + photo.file.name" loading="lazy" decoding="async">
          </button>
          <span class="worksheet-page-index" aria-hidden="true">{{ index + 1 }}</span>
          <div class="page-actions">
            <button type="button" :disabled="preparing || busy || !index" :aria-label="'第 ' + (index + 1) + ' 页前移'" @click="move(index, -1)">‹</button>
            <button type="button" :disabled="preparing || busy || index === files.length - 1" :aria-label="'第 ' + (index + 1) + ' 页后移'" @click="move(index, 1)">›</button>
            <button type="button" :disabled="preparing || busy" :aria-label="'移除第 ' + (index + 1) + ' 页'" @click="change(files.filter((_, i) => i !== index))">×</button>
          </div>
        </li>
      </ol>
    </template>
    <ImagePreview v-model:visible="previewOpen" :initial-index="previewIndex" :image-urls="previews.map(page => page.url)" />
    <div v-if="busy && !receipt" class="transfer" role="status">
      <progress :value="percent" max="100" aria-label="照片传输进度"></progress>
      <span>{{ percent < 100 ? '正在上传 ' + percent + '%' : '照片已传完，正在等待受理…' }}</span>
    </div>
    <p v-if="localError || error" class="feedback" role="alert">{{ localError || error }}</p>
    <p v-if="receipt && !files.length" class="admitted" role="status">已提交 {{ receipt.count }} 张照片。</p>
    <div v-if="files.length" class="capture-actions">
      <button type="button" :disabled="preparing || busy || files.length >= 30" @click="picker?.click()">继续选图</button>
      <button type="button" :disabled="preparing || busy" @click="clearPhotos">清空</button>
      <button type="button" class="submit" :disabled="preparing || busy" @click="submitPhotos">{{ busy ? '正在提交，请稍候…' : '提交 ' + files.length + ' 张' }}</button>
    </div>
  </section>
</template>

<script setup lang="ts">
import { compressLargePhoto, maxPhotoBytes } from '../utils/chatWorksheetPhoto'
import { computed, onBeforeUnmount, onMounted, ref, watch } from 'vue'
import ImagePreview from '@shared/components/data/ImagePreview.vue'

const props = defineProps<{ files: File[]; busy: boolean; percent: number; receipt: { id: string; count: number } | null; error: string }>()
const draft = defineModel<File[]>('draft', { required: true })
const emit = defineEmits<{ change: [files: File[]]; submit: [] }>()
const panel = ref<HTMLElement>(), picker = ref<HTMLInputElement>()
const mode = ref(''), localError = ref('')
const heading = computed(() => mode.value === 'returned' ? '退回后整组重交' : mode.value === 'failed' ? '重新上传错题照片' : '拍下错题 · 试卷、作业、错题本都可以')
const previewOpen = ref(false), previewIndex = ref(0)
function openPreview(index: number) {
  previewIndex.value = index
  previewOpen.value = true
}
const urls = new Map<File, string>()
const previews = computed(() => props.files.map(file => ({ file, url: urls.get(file)! })))
watch(() => props.files, files => {
  for (const [file, url] of urls) {
    if (!files.includes(file)) { URL.revokeObjectURL(url); urls.delete(file) }
  }
  for (const file of files) {
    if (!urls.has(file)) urls.set(file, URL.createObjectURL(file))
  }
  if (!files.length) previewOpen.value = false
}, { immediate: true, flush: 'sync' })
watch(() => props.receipt, receipt => {
  if (receipt) {
    mode.value = ''
    draft.value = []
  }
})
onMounted(() => {
  if (draft.value.length) emit('change', draft.value)
})
let selection = 0
const preparing = ref(false)
onBeforeUnmount(() => { selection++; urls.forEach(url => URL.revokeObjectURL(url)) })

function change(files: File[]) {
  localError.value = ''
  draft.value = files
  emit('change', files)
}
async function addPhotos(added: File[]) {
  if (props.busy || preparing.value || !added.length) return
  if (added.some(file => !['image/jpeg', 'image/png'].includes(file.type) || !file.size)) {
    localError.value = '本次选择未添加。请选择非空的 JPG 或 PNG。'
    return
  }
  if (added.length + props.files.length > 30) {
    localError.value = '本次选择未添加。一组最多 30 张，还可添加 ' + (30 - props.files.length) + ' 张。'
    return
  }
  if (added.every(file => file.size <= maxPhotoBytes)) { change([...props.files, ...added]); return }
  const own = ++selection
  preparing.value = true
  try {
    const pages: File[] = []
    for (const file of added) {
      const blob = await compressLargePhoto(file)
      if (own !== selection) return
      pages.push(blob === file ? file : new File([blob], file.name.replace(/\.[^.]*$/, '') + '.jpg', { type: 'image/jpeg' }))
    }
    change([...props.files, ...pages])
  } catch (error) {
    if (own === selection) localError.value = error instanceof Error ? error.message : '照片处理失败，请重新选择。'
  } finally {
    if (own === selection) preparing.value = false
  }
}
function picked(event: Event) {
  const input = event.target as HTMLInputElement
  addPhotos(Array.from(input.files || []))
  input.value = ''
}
function move(index: number, direction: number) {
  const next = [...props.files]
  next.splice(index + direction, 0, ...next.splice(index, 1))
  change(next)
}
function clearPhotos() {
  if (window.confirm('清空已选的全部照片？')) change([])
}
function submitPhotos() {
  localError.value = ''
  emit('submit')
}
function startResubmission(status: string) {
  if (props.busy || preparing.value) { panel.value?.focus(); return }
  if (props.files.length && !window.confirm('要重新选择整组照片吗？当前待提交的照片将被清空。')) return
  change([])
  mode.value = status
  panel.value?.focus()
  picker.value?.click()
}
defineExpose({ startResubmission })
</script>

<style scoped>
.mistake-capture { padding: clamp(16px, 3vw, 28px); min-width: 0; }
.mistake-capture-head, .capture-actions { display: flex; align-items: center; gap: 12px; }
.mistake-capture-head { justify-content: space-between; }
.mistake-capture-kicker, small { color: var(--ink-muted); font-size: 12px; }
h2 { font: 600 clamp(18px, 3vw, 22px)/1.4 var(--font-display); margin: 4px 0; }
p { font-size: 13px; line-height: 1.6; color: var(--ink-muted); }
.capture-guide { display: grid; place-items: center; flex: none; width: 40px; height: 40px; border: 1px solid var(--seal); border-radius: 50%; color: var(--seal); font-weight: 650; text-decoration: none; }
button { font: inherit; cursor: pointer; color: inherit; }
button:disabled { opacity: .45; cursor: default; }
button:focus-visible { outline: 2px solid var(--color-brand); outline-offset: 2px; }
.upload-zone { width: 100%; min-height: 146px; margin-top: 18px; border: 1px dashed var(--color-brand); border-radius: var(--radius-md); background: color-mix(in srgb, var(--color-brand) 4%, var(--paper-high)); display: flex; align-items: center; justify-content: center; gap: 14px; color: var(--color-brand); }
.upload-zone span { display: grid; text-align: left; gap: 6px; }
.selection { margin: 18px 0 9px; font-size: 14px; }
.pages { list-style: none; padding: 0; margin: 0; display: grid; grid-template-columns: repeat(auto-fill, minmax(96px, 1fr)); gap: 8px; max-height: 320px; overflow: auto; }
.pages li { position: relative; min-width: 0; border: 1px solid var(--line); border-radius: 6px; overflow: hidden; background: var(--paper); }
.photo-preview { display: block; width: 100%; border: 0; background: transparent; }
.pages img { display: block; width: 100%; height: 88px; object-fit: contain; }
.worksheet-page-index { pointer-events: none; position: absolute; top: 4px; left: 4px; background: var(--ink); color: white; padding: 2px 6px; border-radius: 3px; font-size: 11px; }
.page-actions { display: flex; background: var(--paper-high); }
.page-actions button { flex: 1; border: 0; background: transparent; font-size: 19px; min-height: 32px; }
.capture-actions { margin-top: 12px; gap: 8px; flex-wrap: wrap; }
.capture-actions button { padding: 8px 12px; min-height: 38px; font-size: 13px; border: 1px solid var(--line); border-radius: var(--radius-sm); background: var(--paper-high); }
.capture-actions .submit { margin-left: auto; background: var(--color-brand); color: white; border-color: var(--color-brand); }
.admitted { margin-top: 8px; color: var(--color-brand); }
.transfer { display: flex; align-items: center; gap: 10px; margin-top: 12px; font-size: 13px; }
.transfer progress { flex: 1; min-width: 0; height: 6px; accent-color: var(--color-brand); }
.feedback { color: var(--seal); margin-top: 10px; }
@media (max-width: 500px) { .upload-zone { min-height: 110px; } .capture-actions { gap: 5px; } .capture-actions button { padding-inline: 9px; } }
</style>
