<template>
  <section ref="panel" class="mistake-capture ip-panel" :class="{ 'has-files': !!files.length, 'exam-drop': exam && !files.length }" tabindex="-1" :aria-labelledby="exam ? 'exam-heading' : 'capture-heading'"
    :data-defer-update="busy || files.length ? '' : undefined"
    @dragover.prevent @drop.prevent="addPhotos(Array.from($event.dataTransfer?.files || []))">
    <header v-if="!exam || files.length" class="mistake-capture-head">
      <div v-if="exam" class="mistake-capture-copy">
        <span class="mistake-capture-kicker">上传试卷</span>
        <h2 id="exam-heading">确认试卷页序</h2>
        <p>点图片放大，用下方箭头调整顺序。</p>
      </div>
      <div v-else class="mistake-capture-copy">
        <span class="mistake-capture-kicker">上传错题<a class="capture-guide" href="/guides/worksheet-upload.html" target="_blank" rel="noopener" aria-label="上传错题使用说明" title="上传错题使用说明">?</a></span>
        <h2 id="capture-heading">{{ heading }}</h2>
        <p>{{ mode ? '请按页序重新选齐整组照片。' : '按试卷页序添加照片，跨页题也请一起提交。' }}</p>
        <ol class="capture-steps" aria-label="上传流程">
          <li><span aria-hidden="true">1</span>拍照或选图</li>
          <li><span aria-hidden="true">2</span>系统识别判错</li>
          <li><span aria-hidden="true">3</span>核对后收录</li>
        </ol>
      </div>
    </header>

    <input ref="picker" hidden type="file" accept="image/jpeg,image/png" multiple @change="picked">
    <button v-if="!files.length" :disabled="busy" type="button" class="upload-zone" @click="picker?.click()">
      <span class="upload-zone-icon" aria-hidden="true">
        <svg width="24" height="24" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.7" stroke-linecap="round" stroke-linejoin="round">
          <path d="M21 15v4a2 2 0 0 1-2 2H5a2 2 0 0 1-2-2v-4M7 8l5-5 5 5M12 3v12"/>
        </svg>
      </span>
      <span v-if="exam" class="upload-zone-copy">
        <strong id="exam-heading">上传试卷</strong>
        <small>按页序拍照或选图<span class="drop-tip">，也可拖入照片</span><span class="file-limit">每份最多 {{ limit }} 张 · JPG&nbsp;/&nbsp;PNG</span></small>
      </span>
      <span v-else class="upload-zone-copy">
        <strong>点击上传或拖入照片</strong>
        <small>一次最多 {{ limit }}&nbsp;张 · JPG&nbsp;/&nbsp;PNG · 按上传限制自动调整尺寸</small>
      </span>
      <span class="upload-zone-cta" aria-hidden="true">选择照片</span>
    </button>
    <template v-else>
      <div class="selection"><strong>已选 {{ files.length }} / {{ limit }} 张</strong></div>
      <ol class="pages" aria-label="照片页序">
        <li v-for="(photo, index) in previews" :key="photo.url">
          <button type="button" class="photo-preview" :aria-label="'放大查看第 ' + (index + 1) + ' 页'" @click="openPreview(index)">
            <img :src="photo.url" :alt="'第 ' + (index + 1) + ' 页，' + photo.file.name" loading="lazy" decoding="async">
          </button>
          <span class="worksheet-page-index" aria-hidden="true">{{ index + 1 }}</span>
          <span v-if="busy && pageProgress && index === pageProgress.page" class="photo-sending" aria-hidden="true">
            <b>{{ pageProgress.pagePercent }}%</b>
            <span class="photo-meter"><i :style="{ width: pageProgress.pagePercent + '%' }"></i></span>
          </span>
          <span v-else-if="busy && pageProgress && index < pageProgress.page" class="photo-sent" aria-hidden="true">
            <svg width="12" height="12" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="3" stroke-linecap="round" stroke-linejoin="round"><path d="M20 6 9 17l-5-5"/></svg>
          </span>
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
      <button type="button" :disabled="busy || files.length >= limit" @click="picker?.click()">继续选图</button>
      <button type="button" :disabled="busy" @click="clearPhotos">清空</button>
      <button type="button" class="submit" :disabled="busy" @click="submitPhotos">{{ busy ? (exam ? '正在保存…' : '正在提交，请稍候…') : exam ? '保存 ' + files.length + ' 页' : '提交 ' + files.length + ' 张' }}</button>
    </div>
  </section>
</template>

<script setup lang="ts">
import { computed, onBeforeUnmount, onMounted, ref, watch } from 'vue'
import ImagePreview from '@shared/components/data/ImagePreview.vue'
import ConfirmDialog from '@shared/components/common/ConfirmDialog.vue'

const props = defineProps<{ exam?: boolean; files: File[]; busy: boolean; percent: number; pageProgress?: { page: number; pagePercent: number }; uploadStatus?: string; receipt: { id: string; count: number } | null; error: string }>()
const limit = computed(() => props.exam ? 60 : 30)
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
  if (added.length + props.files.length > limit.value) {
    localError.value = '本次选择未添加。一组最多 ' + limit.value + ' 张，还可添加 ' + (limit.value - props.files.length) + ' 张。'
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
defineExpose({ startResubmission, choosePhotos: () => picker.value?.click() })
</script>

<style scoped>
.mistake-capture {
  position: relative;
  min-width: 0;
  padding: clamp(16px, 2.2vw, 24px);
  overflow: hidden;
  background:
    radial-gradient(120% 150% at 100% 0%, color-mix(in srgb, var(--color-brand) 9%, transparent), transparent 62%),
    var(--color-surface-elevated);
}

/* The empty state lays its copy and dropzone out as a grid; selected photos keep the original stacked flow. */
.mistake-capture:not(.has-files) { display: grid; gap: 14px; }
.mistake-capture.has-files { padding: clamp(16px, 3vw, 28px); }

.mistake-capture-head, .capture-actions { display: flex; align-items: center; gap: 12px; }
.mistake-capture-head { justify-content: space-between; align-items: flex-start; }

.mistake-capture-copy {
  position: relative;
  flex: 1;
  min-width: 0;
  display: grid;
  gap: 6px;
}

.mistake-capture-kicker {
  display: inline-flex;
  align-items: center;
  gap: 8px;
  font-family: var(--font-mono);
  font-size: 10px;
  letter-spacing: 0.14em;
  color: var(--color-text-secondary);
}

.mistake-capture-kicker::before {
  content: "";
  width: 16px;
  height: 1px;
  background: var(--color-brand);
  opacity: 0.7;
}

h2 {
  font: 600 clamp(19px, 2.4vw, 24px)/1.35 var(--font-display);
  letter-spacing: 0.02em;
  /* Wrap at the "·" and "、" between phrases, in even lines, so no word such as 可以 is split. */
  word-break: keep-all;
  overflow-wrap: break-word;
  text-wrap: balance;
}

p {
  font-size: 13.5px;
  line-height: 1.65;
  color: var(--color-text-secondary);
}

.capture-steps {
  display: none;
  flex-wrap: wrap;
  gap: 6px 18px;
  margin-top: 6px;
  list-style: none;
  font-size: 12.5px;
  color: var(--color-text-secondary);
}

.capture-steps li {
  display: inline-flex;
  align-items: center;
  gap: 7px;
}

.capture-steps span {
  display: grid;
  place-items: center;
  width: 19px;
  height: 19px;
  border: 1px solid color-mix(in srgb, var(--color-brand) 45%, transparent);
  border-radius: 50%;
  color: var(--color-brand);
  font-family: var(--font-mono);
  font-size: 10px;
  font-weight: 600;
}

.capture-guide {
  position: relative;
  display: grid;
  place-items: center;
  flex: none;
  width: 22px;
  height: 22px;
  border: 1px solid color-mix(in srgb, var(--seal) 55%, transparent);
  border-radius: 50%;
  color: var(--seal);
  font-size: 12px;
  font-weight: 600;
  line-height: 1;
  text-decoration: none;
  transition: background 0.2s var(--ease-out-quart), color 0.2s var(--ease-out-quart);
}

.capture-guide:hover {
  background: var(--seal);
  color: var(--paper-high);
}

/* The visible badge stays small; its touch area is 44px. */
.capture-guide::after {
  content: "";
  position: absolute;
  inset: -12px;
}

button { font: inherit; cursor: pointer; color: inherit; }
button:disabled { opacity: .45; cursor: default; }
button:focus-visible { outline: 2px solid var(--color-brand); outline-offset: 2px; }

.upload-zone {
  display: grid;
  grid-template-columns: auto minmax(0, 1fr);
  align-items: center;
  gap: 12px 14px;
  width: 100%;
  min-height: 112px;
  padding: 16px 18px;
  border: 1.5px dashed color-mix(in srgb, var(--color-brand) 45%, transparent);
  border-radius: var(--radius-lg);
  background: color-mix(in srgb, var(--color-brand) 5%, var(--paper-high));
  text-align: left;
  transition: border-color 0.2s var(--ease-out-quart), background 0.2s var(--ease-out-quart), transform 0.2s var(--ease-out-quart), box-shadow 0.2s var(--ease-out-quart);
}

.upload-zone:hover:not(:disabled) {
  border-style: solid;
  border-color: var(--color-brand);
  background: color-mix(in srgb, var(--color-brand) 9%, var(--paper-high));
  transform: translateY(-1px);
  box-shadow: var(--shadow-hover);
}

.upload-zone-icon {
  display: grid;
  place-items: center;
  width: 48px;
  height: 48px;
  border-radius: 14px;
  background: var(--color-brand);
  color: var(--paper-high);
  box-shadow: 0 8px 18px -10px color-mix(in srgb, var(--color-brand) 70%, transparent);
}

.upload-zone-copy {
  min-width: 0;
  display: grid;
  gap: 4px;
}

.upload-zone-copy strong {
  font-size: 15px;
  font-weight: 600;
  color: var(--color-brand);
}

.upload-zone-copy small {
  font-size: 12px;
  line-height: 1.55;
  color: var(--color-text-secondary);
}

.upload-zone-cta {
  grid-column: 1 / -1;
  justify-self: start;
  display: inline-flex;
  align-items: center;
  height: 34px;
  padding: 0 16px;
  border-radius: var(--radius-full);
  background: var(--color-brand);
  color: var(--paper-high);
  font-size: 13px;
  font-weight: 600;
}

.selection { margin: 18px 0 9px; font-size: 14px; }
.pages { list-style: none; padding: 0; margin: 0; display: grid; grid-template-columns: repeat(auto-fill, minmax(96px, 1fr)); gap: 8px; max-height: 320px; overflow: auto; }
.pages li { position: relative; min-width: 0; border: 1px solid var(--line); border-radius: 6px; overflow: hidden; background: var(--paper); }
.photo-preview { display: block; width: 100%; border: 0; background: transparent; }
.pages img { display: block; width: 100%; height: 88px; object-fit: contain; }
.worksheet-page-index { pointer-events: none; position: absolute; top: 4px; left: 4px; background: var(--ink); color: white; padding: 2px 6px; border-radius: 3px; font-size: 11px; }
/* The page being sent covers its photo; stored pages keep a check. */
.photo-sending {
  position: absolute;
  inset: 0 0 32px;
  pointer-events: none;
  display: grid;
  align-content: end;
  justify-items: center;
  gap: 6px;
  padding-bottom: 10px;
  border-radius: 6px;
  background: color-mix(in srgb, var(--ink) 42%, transparent);
  color: var(--paper-high);
  font: 600 12px/1 var(--font-mono);
  font-variant-numeric: tabular-nums;
}
.photo-meter {
  width: 72%;
  height: 4px;
  overflow: hidden;
  border-radius: var(--radius-full);
  background: color-mix(in srgb, var(--paper-high) 35%, transparent);
}
.photo-meter i {
  display: block;
  height: 100%;
  border-radius: inherit;
  background: var(--paper-high);
  transition: width 0.2s var(--ease-out-quart);
}
.photo-sent {
  position: absolute;
  top: 4px;
  right: 4px;
  pointer-events: none;
  display: grid;
  place-items: center;
  width: 22px;
  height: 22px;
  border-radius: var(--radius-full);
  background: var(--color-accent-green);
  color: var(--paper-high);
}
.page-actions { display: flex; background: var(--paper-high); }
.page-actions button { flex: 1; border: 0; background: transparent; font-size: 19px; min-height: 32px; }
.capture-actions { margin-top: 12px; gap: 8px; flex-wrap: wrap; }
.capture-actions button { padding: 8px 12px; min-height: 38px; font-size: 13px; border: 1px solid var(--line); border-radius: var(--radius-sm); background: var(--paper-high); }
.capture-actions .submit { margin-left: auto; background: var(--color-brand); color: white; border-color: var(--color-brand); }
.admitted { margin-top: 8px; color: var(--color-brand); font-size: 13px; line-height: 1.6; }
.transfer { display: flex; align-items: center; gap: 10px; margin-top: 12px; font-size: 13px; }
.transfer progress { flex: 1; min-width: 0; height: 6px; accent-color: var(--color-brand); }
.feedback { color: var(--seal); margin-top: 10px; font-size: 13px; line-height: 1.6; }

/* Desktop: the copy explains, the dropzone acts. */
@media (min-width: 1024px) {
  .mistake-capture:not(.has-files, .exam-drop) {
    grid-template-columns: minmax(0, 1fr) minmax(320px, 400px);
    column-gap: 32px;
    align-items: center;
  }

  .mistake-capture:not(.has-files, .exam-drop) .mistake-capture-head { grid-column: 1; }
  .mistake-capture:not(.has-files, .exam-drop) .capture-steps { display: flex; }

  .mistake-capture:not(.has-files, .exam-drop) .upload-zone {
    grid-column: 2;
    grid-row: 1 / span 4;
    align-self: stretch;
    grid-template-columns: minmax(0, 1fr);
    justify-items: center;
    align-content: center;
    gap: 10px;
    min-height: 176px;
    text-align: center;
  }

  .mistake-capture:not(.has-files, .exam-drop) .upload-zone-copy { justify-items: center; }
  .mistake-capture:not(.has-files, .exam-drop) .upload-zone-cta { justify-self: center; margin-top: 4px; }
}

/* Leave room for the archive when there is no draft. */
.mistake-capture.exam-drop {
  padding: 0;
  border: 0;
  box-shadow: none;
  background: transparent;
  overflow: visible;
}
.exam-drop .upload-zone { grid-template-columns: auto minmax(0, 1fr) auto; min-height: 96px; }
.exam-drop .upload-zone-copy strong { color: var(--ink); font: 600 20px/1.35 var(--font-display); }
.exam-drop .file-limit::before { content: " · "; }
@container (max-width: 354px) {
  .exam-drop .file-limit { display: block; }
  .exam-drop .file-limit::before { content: none; }
}
.exam-drop .upload-zone-cta { grid-column: 3; min-height: 40px; }
@container (max-width: 580px) {
  .exam-drop .upload-zone { grid-template-columns: auto minmax(0, 1fr); gap: 10px; }
  .exam-drop .upload-zone-cta, .exam-drop .drop-tip { display: none; }
  .exam-drop .upload-zone-copy strong { font-size: 18px; }
}

/* Phones and tablets keep the help link in the corner so the title keeps its full width. */
@media (max-width: 1023px) {
  .capture-guide {
    position: absolute;
    top: -4px;
    right: 0;
  }
}

@media (max-width: 500px) {
  .upload-zone { min-height: 96px; padding: 14px; }
  .capture-actions { gap: 5px; }
  .capture-actions button { padding-inline: 9px; }
}

@media (prefers-reduced-motion: reduce) {
  .photo-meter i, .upload-zone { transition: none; }
}
</style>
