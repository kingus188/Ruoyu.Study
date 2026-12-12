<template>
  <section ref="panel" class="mistake-capture ip-panel" :class="{ 'has-files': !!files.length, 'is-dragging': dragging }"
    tabindex="-1" aria-labelledby="capture-heading" :data-defer-update="busy || files.length ? '' : undefined"
    @dragover.prevent="dragOver" @dragleave="dragLeave" @drop.prevent="dropPhotos">
    <header class="mistake-capture-head">
      <h2 id="capture-heading">{{ heading }}</h2>
      <a class="capture-guide" href="/guides/worksheet-upload.html" target="_blank" rel="noopener" aria-label="上传错题使用说明" title="上传错题使用说明">?</a>
    </header>
    <p v-if="mode" class="capture-hint">请按页序重新选齐整组照片。</p>
    <p v-else-if="files.length" class="capture-hint">请核对照片顺序，跨页题请一起提交。</p>
    <p v-else class="capture-hint"><span>按页序选图并提交，</span><span>再到上传记录点击「分析」。</span></p>
    <input ref="picker" hidden type="file" accept="image/jpeg,image/png" multiple @change="picked">
    <div v-if="!files.length" class="capture-start">
      <button :disabled="busy" type="button" class="upload-zone" aria-label="选择照片，点击上传或拖入照片" aria-describedby="capture-limits" @click="picker?.click()">
        <svg width="19" height="19" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.8" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true">
          <path d="M21 15v4a2 2 0 0 1-2 2H5a2 2 0 0 1-2-2v-4M7 8l5-5 5 5M12 3v12"/>
        </svg>
        选择照片
      </button>
      <span id="capture-limits"><span class="drag-hint">或拖入照片<br></span>最多 30 张 · JPG / PNG</span>
    </div>
    <template v-else>
      <div class="selection"><strong>已选 {{ files.length }} / 30 张</strong></div>
      <ol class="pages" aria-label="照片页序">
        <li v-for="(photo, index) in previews" :key="photo.url">
          <button type="button" class="photo-preview" :aria-label="'放大查看第 ' + (index + 1) + ' 页'" @click="openPreview(index)">
            <img :src="photo.url" :alt="'第 ' + (index + 1) + ' 页，' + photo.file.name" loading="lazy" decoding="async">
          </button>
          <span class="worksheet-page-index" aria-hidden="true">{{ index + 1 }}</span>
          <div class="page-actions">
            <button type="button" :disabled="busy || !index" :aria-label="'第 ' + (index + 1) + ' 页前移'" @click="move(index, -1)">‹</button>
            <button type="button" :disabled="busy || index === files.length - 1" :aria-label="'第 ' + (index + 1) + ' 页后移'" @click="move(index, 1)">›</button>
            <button type="button" :disabled="busy" :aria-label="'移除第 ' + (index + 1) + ' 页'" @click="change(files.filter((_, i) => i !== index))">×</button>
          </div>
        </li>
      </ol>
    </template>
    <ImagePreview v-model:visible="previewOpen" :initial-index="previewIndex" :image-urls="previews.map(page => page.url)" />
    <ConfirmDialog
      :visible="!!pendingReset"
      :title="pendingReset?.title ?? ''"
      :description="pendingReset?.description ?? ''"
      :confirm-text="pendingReset?.confirmText"
      managed-focus
      @confirm="confirmReset"
      @cancel="pendingReset = null"
    />
    <div v-if="busy && !receipt" class="transfer" role="status">
      <progress :value="percent" max="100" aria-label="照片传输进度"></progress>
      <span>{{ uploadStatus || (percent < 100 ? '正在上传 ' + percent + '%' : '照片已传完，正在等待受理…') }}</span>
    </div>
    <p v-if="localError || error" class="feedback" role="alert">{{ localError || error }}</p>
    <p v-if="receipt && !files.length" class="admitted" role="status">已提交 {{ receipt.count }} 张照片。在下方上传记录中点击「分析」开始识别。</p>
    <div v-if="files.length" class="capture-actions">
      <button type="button" :disabled="busy || files.length >= 30" @click="picker?.click()">继续选图</button>
      <button type="button" :disabled="busy" @click="clearPhotos">清空</button>
      <button type="button" class="submit" :disabled="busy" @click="submitPhotos">{{ busy ? '正在提交，请稍候…' : '提交 ' + files.length + ' 张' }}</button>
    </div>
  </section>
</template>

<script setup lang="ts">
import { computed, onBeforeUnmount, onMounted, ref, watch } from 'vue'
import ImagePreview from '@shared/components/data/ImagePreview.vue'
import ConfirmDialog from '@shared/components/common/ConfirmDialog.vue'

const props = defineProps<{ files: File[]; busy: boolean; percent: number; uploadStatus?: string; receipt: { id: string; count: number } | null; error: string }>()
const draft = defineModel<File[]>('draft', { required: true })
const emit = defineEmits<{ change: [files: File[]]; submit: [] }>()
const panel = ref<HTMLElement>(), picker = ref<HTMLInputElement>()
const mode = ref(''), localError = ref('')
const heading = computed(() => mode.value === 'returned' ? '退回后整组重交' : mode.value === 'failed' ? '重新上传错题照片' : '上传错题')
const dragging = ref(false)
function dragOver(event: DragEvent) {
  dragging.value = !props.busy && !!event.dataTransfer?.types.includes('Files')
}
function dragLeave(event: DragEvent) {
  if (!(event.relatedTarget instanceof Node && panel.value?.contains(event.relatedTarget))) dragging.value = false
}
function dropPhotos(event: DragEvent) {
  dragging.value = false
  addPhotos(Array.from(event.dataTransfer?.files || []))
}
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
onBeforeUnmount(() => { urls.forEach(url => URL.revokeObjectURL(url)) })

function change(files: File[]) {
  localError.value = ''
  draft.value = files
  emit('change', files)
}
function addPhotos(added: File[]) {
  if (props.busy || !added.length) return
  if (added.some(file => !['image/jpeg', 'image/png'].includes(file.type) || !file.size)) {
    localError.value = '本次选择未添加。请选择非空的 JPG 或 PNG。'
    return
  }
  if (added.length + props.files.length > 30) {
    localError.value = '本次选择未添加。一组最多 30 张，还可添加 ' + (30 - props.files.length) + ' 张。'
    return
  }
  change([...props.files, ...added])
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
// Clearing the chosen pages asks in the portal's own dialog rather than the browser's confirm box.
const pendingReset = ref<{ title: string; description: string; confirmText: string; run: () => void } | null>(null)
function confirmReset() {
  const run = pendingReset.value?.run
  pendingReset.value = null
  run?.()
}
function clearPhotos() {
  pendingReset.value = { title: '清空已选的全部照片？', description: `清空后需要重新选择这 ${props.files.length} 张照片。`, confirmText: '清空', run: () => change([]) }
}
function submitPhotos() {
  localError.value = ''
  emit('submit')
}
function startResubmission(status: string) {
  if (props.busy) { panel.value?.focus(); return }
  const restart = () => {
    change([])
    mode.value = status
    panel.value?.focus()
    picker.value?.click()
  }
  if (!props.files.length) { restart(); return }
  pendingReset.value = { title: '要重新选择整组照片吗？', description: '当前待提交的照片将被清空。', confirmText: '重新选择', run: restart }
}
defineExpose({ startResubmission })
</script>

<style scoped>
.mistake-capture {
  position: relative;
  isolation: isolate;
  min-width: 0;
  padding: clamp(18px, 3vw, 36px);
  overflow: hidden;
}

.mistake-capture:not(.has-files)::before {
  content: "";
  position: absolute;
  z-index: -1;
  inset: 0 0 0 auto;
  width: 66%;
  background: url('./worksheet-books.webp') right bottom / cover no-repeat;
  mask-image: linear-gradient(to right, transparent 5%, black 45%);
}

.mistake-capture.is-dragging::after {
  content: "松开以添加照片";
  position: absolute;
  inset: 5px;
  display: grid;
  place-items: center;
  border: 2px dashed var(--color-brand);
  border-radius: var(--radius-md);
  background: color-mix(in srgb, var(--color-accent-green-bg) 94%, transparent);
  color: var(--color-brand);
  font-size: 18px;
  font-weight: 600;
  pointer-events: none;
}

.mistake-capture-head, .capture-start, .capture-actions {
  display: flex;
  align-items: center;
  gap: 12px;
}

h2 {
  font: 600 clamp(24px, 2.3vw, 32px)/1.35 var(--font-display);
  letter-spacing: 0.06em;
}

.capture-hint {
  max-width: 46%;
  margin-top: 8px;
  font-size: 14px;
  line-height: 1.7;
  color: var(--color-text-secondary);
  text-wrap: balance;
}
.capture-hint span { display: inline-block; }

.capture-guide {
  position: relative;
  z-index: 1;
  display: grid;
  place-items: center;
  width: 20px;
  height: 20px;
  border: 1px solid color-mix(in srgb, var(--seal) 60%, transparent);
  border-radius: 50%;
  color: var(--seal);
  font-size: 13px;
  font-weight: 600;
  text-decoration: none;
}

.capture-guide:hover {
  background: var(--seal);
  color: var(--paper-high);
}

.capture-guide::after {
  content: "";
  position: absolute;
  inset: -12px;
}

button { font: inherit; cursor: pointer; color: inherit; }
button:disabled { opacity: .45; cursor: default; }
button:focus-visible, .capture-guide:focus-visible { outline: 2px solid var(--color-brand); outline-offset: 3px; }

.capture-start {
  margin-top: 24px;
  gap: 16px;
  color: var(--color-text-secondary);
  font-size: 12px;
  line-height: 1.65;
}

.upload-zone {
  display: inline-flex;
  align-items: center;
  justify-content: center;
  gap: 9px;
  min-height: 46px;
  padding: 0 24px;
  border: none;
  border-radius: var(--radius-full);
  background: var(--color-brand);
  color: var(--paper-high);
  font-size: 15px;
  font-weight: 600;
  letter-spacing: .04em;
  box-shadow: var(--shadow-rest);
  transition: background 0.2s var(--ease-out-quart), box-shadow 0.2s var(--ease-out-quart);
}

/* The illustration and blank space also open the picker. Keep the guide above this target. */
.upload-zone::after { content: ""; position: absolute; inset: 0; }
.upload-zone:hover:not(:disabled) { background: var(--color-brand-light); box-shadow: var(--shadow-hover); }
.upload-zone:active:not(:disabled) { background: var(--ink); }

.has-files { padding: clamp(16px, 2vw, 24px); }
.has-files h2 { font-size: 22px; }
.has-files .capture-hint { max-width: none; }
.admitted, .feedback { width: fit-content; padding: 4px 8px; background: var(--paper-high); border-radius: var(--radius-sm); }

.selection { margin: 18px 0 9px; font-size: 14px; }
.pages { list-style: none; padding: 0; margin: 0; display: grid; grid-template-columns: repeat(auto-fill, minmax(120px, 1fr)); gap: 10px; max-height: 320px; overflow: auto; }
.pages li { position: relative; min-width: 0; border: 1px solid var(--line); border-radius: 6px; overflow: hidden; background: var(--paper); }
.photo-preview { display: block; width: 100%; border: 0; background: transparent; }
.pages img { display: block; width: 100%; height: 88px; object-fit: contain; }
.worksheet-page-index { pointer-events: none; position: absolute; top: 4px; left: 4px; background: var(--ink); color: white; padding: 2px 6px; border-radius: 3px; font-size: 11px; }
.page-actions { display: flex; background: var(--paper-high); }
.page-actions button { flex: 1; border: 0; background: transparent; font-size: 19px; min-height: 40px; }
.pages button:focus-visible { outline-offset: -3px; }
.page-actions button:hover:not(:disabled) { background: var(--color-surface-subtle); }
.capture-actions { margin-top: 12px; gap: 8px; flex-wrap: wrap; }
.capture-actions button { padding: 8px 12px; min-height: 38px; font-size: 13px; border: 1px solid var(--line); border-radius: var(--radius-sm); background: var(--paper-high); }
.capture-actions .submit { margin-left: auto; background: var(--color-brand); color: white; border-color: var(--color-brand); }
.admitted { margin-top: 8px; color: var(--color-brand); font-size: 13px; line-height: 1.6; }
.transfer { display: flex; align-items: center; gap: 10px; margin-top: 12px; font-size: 13px; }
.transfer progress { flex: 1; min-width: 0; height: 6px; accent-color: var(--color-brand); }
.feedback { color: var(--seal); margin-top: 10px; font-size: 13px; line-height: 1.6; }

@media (max-width: 700px) {
  .mistake-capture:not(.has-files)::before {
    width: 72%;
    background-size: auto min(78%, 39vw);
    mask-image: linear-gradient(to right, transparent 19%, black 60%), linear-gradient(to top, black 34%, transparent min(71%, 39vw));
    mask-composite: intersect;
  }
  .capture-hint { max-width: 80%; font-size: 13px; }
  .capture-start { flex-direction: column; align-items: start; gap: 6px; margin-top: 16px; }
  .upload-zone { padding-inline: 18px; min-height: 44px; font-size: 14px; }
  .drag-hint { display: none; }
  .capture-actions { gap: 5px; }
  .capture-actions button { padding-inline: 9px; min-height: 44px; }
}

@media (prefers-reduced-motion: reduce) {
  .upload-zone { transition: none; }
}
</style>
