<template>
  <section ref="panel" class="mistake-capture ip-panel" :class="{ 'has-files': !!files.length, 'compact-drop': compact, 'is-dragging': dragging }" tabindex="-1" :aria-labelledby="exam ? 'exam-heading' : 'capture-heading'"
    :data-defer-update="busy || files.length ? '' : undefined"
    @dragenter="dragEnter" @dragleave="dragLeave" @dragover.prevent @drop.prevent="dropFiles">
    <header v-if="!compact" class="mistake-capture-head">
      <div v-if="exam" class="mistake-capture-copy">
        <span class="mistake-capture-kicker">上传试卷</span>
        <h2 id="exam-heading">确认试卷页序</h2>
        <p>按试卷实际页序排好后保存，可随时继续补充。</p>
      </div>
      <div v-else class="mistake-capture-copy">
        <span class="mistake-capture-kicker">上传错题<a class="capture-guide" href="/guides/worksheet-upload.html" target="_blank" rel="noopener" aria-label="上传错题使用说明" title="上传错题使用说明">?</a></span>
        <h2 id="capture-heading">{{ heading }}</h2>
        <p>{{ mode ? '请按页序重新选齐整组照片。' : '同一份材料的照片一起提交，保存后可在上传记录中查看。' }}</p>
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
        <strong id="exam-heading">{{ dragging ? '松开即可添加照片' : '上传试卷' }}</strong>
        <small>按页序拍照或选图<span class="drop-tip">，也可拖入照片</span><span class="file-limit">每份最多 {{ limit }} 张 · JPG&nbsp;/&nbsp;PNG</span></small>
      </span>
      <span v-else-if="compact" class="upload-zone-copy">
        <strong id="capture-heading">{{ dragging ? '松开即可添加照片' : '上传错题' }}</strong>
        <small>同一份材料的照片一起传<span class="drop-tip">，也可拖入照片</span><span class="file-limit">每次最多 {{ limit }} 张 · JPG&nbsp;/&nbsp;PNG</span></small>
      </span>
      <span v-else class="upload-zone-copy">
        <strong v-if="dragging">松开即可添加照片</strong>
        <strong v-else><span class="pointer-copy">点击选择或拖入照片</span><span class="touch-copy">拍照或从相册选择</span></strong>
        <small>一次最多 {{ limit }}&nbsp;张 · JPG&nbsp;/&nbsp;PNG<span class="resize-note">大图会自动压缩到上传限制内</span></small>
      </span>
      <span class="upload-zone-cta" aria-hidden="true">选择照片</span>
    </button>
    <template v-else>
      <div class="tray-head">
        <div class="tray-title">
          <strong>已选 {{ files.length }} 张</strong>
          <small>按页序排列，点图片可放大<span class="reorder-tip">，拖动可调整顺序</span></small>
        </div>
        <span class="capacity" :aria-label="'已选 ' + files.length + ' / ' + limit + ' 张'">
          <span class="capacity-count" aria-hidden="true">{{ files.length }}<i>/ {{ limit }}</i></span>
          <span class="capacity-meter" aria-hidden="true"><i :style="{ width: Math.min(100, files.length / limit * 100) + '%' }"></i></span>
        </span>
      </div>
      <ol class="pages" aria-label="照片页序">
        <li v-for="(photo, index) in previews" :key="photo.url" :class="{ 'is-duplicate': flagged.has(index + 1), 'is-dragged': dragFrom === index, 'is-target': dragOver === index && dragFrom !== index }"
          :draggable="!busy" @dragstart="pageDragStart(index, $event)" @dragover="pageDragOver(index, $event)" @dragend="endPageDrag" @drop.prevent.stop="pageDrop(index, $event)">
          <button type="button" class="photo-preview" :aria-label="'放大查看第 ' + (index + 1) + ' 页'" @click="openPreview(index)">
            <img :src="photo.url" :alt="'第 ' + (index + 1) + ' 页，' + photo.file.name" loading="lazy" decoding="async" draggable="false">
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
            <button type="button" :disabled="busy || !index" :aria-label="'第 ' + (index + 1) + ' 页前移'" title="前移" @click="move(index, -1)">
              <svg width="16" height="16" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2.2" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true"><path d="m15 18-6-6 6-6"/></svg>
            </button>
            <button type="button" :disabled="busy || index === files.length - 1" :aria-label="'第 ' + (index + 1) + ' 页后移'" title="后移" @click="move(index, 1)">
              <svg width="16" height="16" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2.2" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true"><path d="m9 18 6-6-6-6"/></svg>
            </button>
            <button type="button" class="remove" :disabled="busy" :aria-label="'移除第 ' + (index + 1) + ' 页'" title="移除" @click="change(files.filter((_, i) => i !== index))">
              <svg width="15" height="15" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2.2" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true"><path d="M18 6 6 18M6 6l12 12"/></svg>
            </button>
          </div>
        </li>
        <li v-if="!busy && files.length < limit" class="add-tile" :class="{ 'is-target': dragOver === files.length }"
          @dragover="pageDragOver(files.length, $event)" @drop.prevent.stop="pageDropAtEnd($event)">
          <button type="button" @click="picker?.click()">
            <span class="add-icon" aria-hidden="true">
              <svg width="20" height="20" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" aria-hidden="true"><path d="M12 5v14M5 12h14"/></svg>
            </span>
            <span>继续选图</span>
            <small>还可添加 {{ limit - files.length }} 张</small>
          </button>
        </li>
      </ol>
    </template>
    <!-- A link cannot sit inside the dropzone button, so the guide badge is laid over its right edge. -->
    <a v-if="compact && !exam" class="capture-guide" href="/guides/worksheet-upload.html" target="_blank" rel="noopener" aria-label="上传错题使用说明" title="上传错题使用说明">?</a>
    <ImagePreview v-model:visible="previewOpen" :initial-index="previewIndex" :image-urls="previews.map(page => page.url)"
      :return-to="index => panel?.querySelectorAll<HTMLElement>('.photo-preview')[index]" />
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
      <span class="transfer-copy">
        <span class="transfer-spinner" aria-hidden="true"></span>
        <span>{{ uploadStatus || (percent < 100 ? '正在上传' : '照片已传完，正在等待受理…') }}</span>
        <b v-if="!uploadStatus && percent < 100">{{ percent }}%</b>
      </span>
      <progress :value="percent" max="100" aria-label="照片传输进度"></progress>
    </div>
    <div v-if="duplicates?.length" class="duplicates" role="alert">
      <strong>{{ blocked.size ? '有重复照片，请核对后再提交' : '这些照片已在另一处收录' }}</strong>
      <div v-for="match in duplicates" :key="match.position">
        第 {{ match.position }} 页
        <template v-if="match.kind === 'draft'">与本次第 {{ match.sourcePosition }} 页相同</template>
        <template v-else-if="match.kind === 'existing'">
          已收录在原{{ exam ? '试卷' : '上传记录' }}第 {{ match.sourcePosition }} 页
          <button type="button" :disabled="busy" @click="emit('openExisting', match.archiveId!)">查看原{{ exam ? '试卷' : '记录' }}</button>
        </template>
        <template v-else>已收录在{{ exam ? '错题本' : '考试档案' }}，可按当前次序复用</template>
      </div>
      <button v-if="blocked.size" type="button" :disabled="busy" @click="change(files.filter((_, i) => !blocked.has(i + 1)))">移除 {{ blocked.size }} 张重复照片</button>
      <button v-else type="button" :disabled="busy" @click="emit('confirmReuse')">确认复用 {{ duplicates.length }} 张照片</button>
    </div>
    <p v-if="localError || error" class="feedback" role="alert">
      <svg width="16" height="16" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true"><circle cx="12" cy="12" r="9"/><path d="M12 8v5M12 16.5v.01"/></svg>
      <span>{{ localError || error }}</span>
    </p>
    <p v-if="receipt && !files.length" class="admitted" role="status">
      <svg width="16" height="16" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2.4" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true"><path d="M20 6 9 17l-5-5"/></svg>
      <span>已成功上传 {{ receipt.count }} 张照片。</span>
    </p>
    <div v-if="files.length" class="capture-actions">
      <button type="button" class="clear" :disabled="busy" @click="clearPhotos">清空</button>
      <button type="button" class="submit" :disabled="busy || !!duplicates?.length" @click="submitPhotos">
        <span>{{ busy ? (exam ? '正在保存…' : '正在提交，请稍候…') : exam ? '保存 ' + files.length + ' 页' : '提交 ' + files.length + ' 张' }}</span>
        <svg v-if="!busy" width="16" height="16" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2.2" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true"><path d="M5 12h14M13 6l6 6-6 6"/></svg>
      </button>
    </div>
    <div v-if="dragging && files.length" class="drop-veil" aria-hidden="true"><span>松开即可添加到末尾</span></div>
  </section>
</template>

<script setup lang="ts">
import { computed, onBeforeUnmount, onMounted, ref, watch } from 'vue'
import type { PageMatch } from '@shared/composables/worksheetPages'
import ImagePreview from '@shared/components/data/ImagePreview.vue'
import ConfirmDialog from '@shared/components/common/ConfirmDialog.vue'
import { useLeaveGuard } from '@shared/composables/useLeaveGuard'

const props = defineProps<{ duplicates?: PageMatch[]; exam?: boolean; files: File[]; busy: boolean; percent: number; pageProgress?: { page: number; pagePercent: number }; uploadStatus?: string; receipt: { id: string; count: number } | null; error: string }>()
const limit = computed(() => props.exam ? 60 : 30)
const draft = defineModel<File[]>('draft', { required: true })
const blocked = computed(() => new Set(props.duplicates?.filter(m => m.kind !== 'reuse').map(m => m.position)))
const flagged = computed(() => new Set(props.duplicates?.flatMap(m => m.kind === 'draft' ? [m.position, m.sourcePosition] : [m.position])))
const emit = defineEmits<{ confirmReuse: []; openExisting: [id: string]; change: [files: File[]]; submit: [] }>()
const panel = ref<HTMLElement>(), picker = ref<HTMLInputElement>()
const mode = ref(''), localError = ref('')
// Without a draft the upload is one compact bar, the same for mistakes and exams; a resubmission keeps its explanation.
const compact = computed(() => !props.files.length && (props.exam || !mode.value))
const heading = computed(() => mode.value === 'returned' ? '退回后整组重交' : mode.value === 'failed' ? '重新上传错题照片' : '拍照上传错题')
const previewOpen = ref(false), previewIndex = ref(0)
function openPreview(index: number) {
  previewIndex.value = index
  previewOpen.value = true
}
// Leaving the page, by the browser's Back for one, would throw away pages already put in order.
useLeaveGuard(computed(() => props.files.length > 0))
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
  if (draft.value.length && !props.files.length) emit('change', draft.value)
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
function reorder(from: number, to: number) {
  const next = [...props.files]
  next.splice(to, 0, ...next.splice(from, 1))
  change(next)
}
function move(index: number, direction: number) {
  reorder(index, index + direction)
}
// Dragging files from the desktop highlights the panel; dragging a page tile reorders the set.
const dragging = ref(false), dragFrom = ref<number | null>(null), dragOver = ref<number | null>(null)
let dragDepth = 0
function dragEnter(event: DragEvent) {
  if (props.busy || dragFrom.value !== null || !event.dataTransfer?.types.includes('Files')) return
  dragDepth++
  dragging.value = true
}
function dragLeave() {
  if (!dragging.value) return
  dragDepth = Math.max(0, dragDepth - 1)
  if (!dragDepth) dragging.value = false
}
function dropFiles(event: DragEvent) {
  dragDepth = 0
  dragging.value = false
  if (dragFrom.value === null) addPhotos(Array.from(event.dataTransfer?.files || []))
}
function pageDragStart(index: number, event: DragEvent) {
  if (props.busy) { event.preventDefault(); return }
  dragFrom.value = index
  if (event.dataTransfer) {
    event.dataTransfer.effectAllowed = 'move'
    event.dataTransfer.setData('text/plain', String(index + 1))
  }
}
function pageDragOver(index: number, event: DragEvent) {
  if (dragFrom.value === null) return
  event.preventDefault()
  if (event.dataTransfer) event.dataTransfer.dropEffect = 'move'
  dragOver.value = index
}
function endPageDrag() {
  dragFrom.value = null
  dragOver.value = null
}
function pageDrop(index: number, event: DragEvent) {
  const from = dragFrom.value
  endPageDrag()
  if (from === null) { dropFiles(event); return }
  if (from !== index) reorder(from, index)
}
// The trailing add tile is the "after the last page" slot: a page dropped there moves to the end.
function pageDropAtEnd(event: DragEvent) {
  pageDrop(props.files.length - 1, event)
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
  if (props.duplicates?.length) return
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
  padding: clamp(18px, 2.4vw, 28px);
  /* Clip without becoming a scroll container, so the action bar can stick to the page. */
  overflow: clip;
  background:
    radial-gradient(90% 120% at 100% 0%, color-mix(in srgb, var(--color-brand) 8%, transparent), transparent 60%),
    radial-gradient(70% 90% at 0% 100%, color-mix(in srgb, var(--gold) 7%, transparent), transparent 65%),
    var(--color-surface-elevated);
  transition: box-shadow 0.25s var(--ease-out-quart), border-color 0.25s var(--ease-out-quart);
}

/* The empty state lays its copy and dropzone out as a grid; selected photos keep a stacked flow. */
.mistake-capture:not(.has-files) { display: grid; gap: 16px; }
.mistake-capture.has-files { display: grid; gap: 16px; }

.mistake-capture-head, .capture-actions { display: flex; align-items: center; gap: 12px; }
.mistake-capture-head { justify-content: space-between; align-items: flex-start; }

.mistake-capture-copy {
  position: relative;
  flex: 1;
  min-width: 0;
  display: grid;
  gap: 8px;
}

.mistake-capture-kicker {
  display: inline-flex;
  align-items: center;
  gap: 8px;
  font-family: var(--font-mono);
  font-size: 10.5px;
  letter-spacing: 0.16em;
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
  font: 600 clamp(21px, 2.4vw, 26px)/1.3 var(--font-display);
  letter-spacing: 0.03em;
  color: var(--ink);
  word-break: keep-all;
  overflow-wrap: break-word;
  text-wrap: balance;
}

.has-files h2 { font-size: clamp(18px, 2vw, 21px); }

p {
  max-width: 34em;
  font-size: 13.5px;
  line-height: 1.7;
  color: var(--color-text-secondary);
  text-wrap: pretty;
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
  letter-spacing: 0;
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

/* ---------- Dropzone ---------- */
.upload-zone {
  position: relative;
  display: grid;
  grid-template-columns: auto minmax(0, 1fr);
  align-items: center;
  gap: 12px 14px;
  width: 100%;
  min-height: 112px;
  padding: 16px 18px;
  border: 1.5px dashed color-mix(in srgb, var(--color-brand) 38%, transparent);
  border-radius: var(--radius-lg);
  background:
    repeating-linear-gradient(0deg, transparent 0 27px, color-mix(in srgb, var(--color-brand) 4%, transparent) 27px 28px),
    color-mix(in srgb, var(--color-brand) 4%, var(--paper-high));
  text-align: left;
  transition: border-color 0.2s var(--ease-out-quart), background-color 0.2s var(--ease-out-quart), transform 0.2s var(--ease-out-quart), box-shadow 0.2s var(--ease-out-quart);
}

.upload-zone:hover:not(:disabled),
.is-dragging .upload-zone {
  border-style: solid;
  border-color: var(--color-brand);
  background-color: color-mix(in srgb, var(--color-brand) 8%, var(--paper-high));
  box-shadow: var(--shadow-hover);
}

.upload-zone:hover:not(:disabled) { transform: translateY(-1px); }
.upload-zone:active:not(:disabled) { transform: translateY(0) scale(0.995); box-shadow: var(--shadow-active); }

.is-dragging .upload-zone {
  box-shadow: 0 0 0 4px color-mix(in srgb, var(--color-brand) 14%, transparent), var(--shadow-hover);
}

.upload-zone-icon {
  display: grid;
  place-items: center;
  width: 48px;
  height: 48px;
  border-radius: 14px;
  background: linear-gradient(160deg, var(--color-brand-light), var(--color-brand));
  color: var(--paper-high);
  box-shadow: 0 10px 22px -12px color-mix(in srgb, var(--color-brand) 80%, transparent), inset 0 1px 0 rgba(255, 255, 255, 0.14);
  transition: transform 0.3s var(--ease-spring);
}

.upload-zone:hover:not(:disabled) .upload-zone-icon,
.is-dragging .upload-zone-icon { transform: translateY(-3px); }

.upload-zone-copy {
  min-width: 0;
  display: grid;
  gap: 4px;
}

.upload-zone-copy strong {
  font-size: 15px;
  font-weight: 600;
  color: var(--ink);
}

.upload-zone-copy small {
  font-size: 12px;
  line-height: 1.55;
  color: var(--color-text-tertiary);
}

.resize-note { display: block; }
.touch-copy { display: none; }
@media (hover: none) and (pointer: coarse) {
  .pointer-copy, .reorder-tip { display: none; }
  .touch-copy { display: inline; }
}

.upload-zone-cta {
  grid-column: 1 / -1;
  justify-self: start;
  display: inline-flex;
  align-items: center;
  height: 36px;
  padding: 0 18px;
  border-radius: var(--radius-md);
  background: var(--color-brand);
  color: var(--paper-high);
  font-size: 13px;
  font-weight: 600;
  box-shadow: 0 6px 14px -8px color-mix(in srgb, var(--color-brand) 80%, transparent);
  transition: background 0.2s var(--ease-out-quart);
}

.upload-zone:hover:not(:disabled) .upload-zone-cta { background: var(--color-brand-light); }

/* ---------- Selected pages ---------- */
.tray-head {
  display: flex;
  align-items: flex-end;
  justify-content: space-between;
  gap: 16px;
  padding-top: 14px;
  border-top: 1px solid var(--color-border-subtle);
}

.tray-title { display: grid; gap: 3px; min-width: 0; }
.tray-title strong { font-size: 15px; font-weight: 600; color: var(--ink); }
.tray-title small { font-size: 12.5px; color: var(--color-text-tertiary); }

.capacity { display: grid; justify-items: end; gap: 6px; flex: none; }
.capacity-count { font: 600 15px/1 var(--font-sans); font-variant-numeric: tabular-nums; color: var(--color-brand); }
.capacity-count i { margin-left: 3px; font-style: normal; font-weight: 500; font-size: 12px; color: var(--color-text-muted); }
.capacity-meter { width: 84px; height: 4px; overflow: hidden; border-radius: var(--radius-full); background: var(--color-surface-subtle); }
.capacity-meter i { display: block; height: 100%; border-radius: inherit; background: var(--color-brand); transition: width 0.3s var(--ease-out-quart); }

/* The page list grows with the page rather than scrolling on its own: a nested scroller would trap a
   swipe that starts on a photo, so a long set could only be scrolled from outside the list on a phone.
   The sticky action bar keeps 提交 in reach instead. */
.pages {
  list-style: none;
  padding: 2px;
  margin: 0 -2px;
  display: grid;
  grid-template-columns: repeat(auto-fill, minmax(104px, 1fr));
  gap: 12px;
}

.pages li {
  position: relative;
  min-width: 0;
  display: flex;
  flex-direction: column;
  border: 1px solid var(--line);
  border-radius: var(--radius-md);
  overflow: hidden;
  background: var(--paper-deep);
  box-shadow: var(--shadow-rest);
  transition: transform 0.2s var(--ease-out-quart), box-shadow 0.2s var(--ease-out-quart), border-color 0.2s var(--ease-out-quart), opacity 0.2s;
}

.pages li:not(.add-tile):hover { border-color: var(--color-border-hover); box-shadow: var(--shadow-hover); }
.pages li[draggable="true"] { cursor: grab; }
.pages li.is-dragged { opacity: 0.4; transform: scale(0.97); }
.pages li.is-target { border-color: var(--color-brand); box-shadow: 0 0 0 3px color-mix(in srgb, var(--color-brand) 22%, transparent); }

/* Scrolled to after the viewer, a page and its buttons stay clear of the sticky action bar. */
.photo-preview { display: block; width: 100%; padding: 0; border: 0; background: transparent; cursor: zoom-in; scroll-margin-bottom: 140px; }
.pages img {
  display: block;
  width: 100%;
  aspect-ratio: 3 / 4;
  height: auto;
  object-fit: contain;
  background: color-mix(in srgb, var(--paper-deep) 70%, var(--paper));
  transition: transform 0.35s var(--ease-out-quart);
}
.photo-preview:hover img { transform: scale(1.03); }

.worksheet-page-index {
  pointer-events: none;
  position: absolute;
  top: 7px;
  left: 7px;
  display: grid;
  place-items: center;
  min-width: 22px;
  height: 22px;
  padding: 0 6px;
  border-radius: var(--radius-full);
  background: color-mix(in srgb, var(--ink) 86%, transparent);
  color: var(--paper-high);
  font: 600 11px/1 var(--font-sans);
  font-variant-numeric: tabular-nums;
  box-shadow: 0 2px 6px rgba(24, 34, 28, 0.22);
}

/* The page being sent covers its photo; stored pages keep a check. */
.photo-sending {
  position: absolute;
  inset: 0 0 36px;
  pointer-events: none;
  display: grid;
  align-content: end;
  justify-items: center;
  gap: 6px;
  padding-bottom: 12px;
  background: color-mix(in srgb, var(--ink) 46%, transparent);
  color: var(--paper-high);
  font: 600 12px/1 var(--font-sans);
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
  top: 7px;
  right: 7px;
  pointer-events: none;
  display: grid;
  place-items: center;
  width: 22px;
  height: 22px;
  border-radius: var(--radius-full);
  background: var(--color-accent-green);
  color: var(--paper-high);
  box-shadow: 0 2px 6px rgba(24, 34, 28, 0.22);
}

.page-actions {
  display: flex;
  border-top: 1px solid var(--color-border-subtle);
  background: var(--paper-high);
}
.page-actions button {
  flex: 1;
  display: grid;
  place-items: center;
  min-height: 36px;
  border: 0;
  background: transparent;
  color: var(--color-text-secondary);
  transition: background 0.15s, color 0.15s;
}
.page-actions button + button { border-left: 1px solid var(--color-border-subtle); }
.page-actions button:hover:not(:disabled) { background: color-mix(in srgb, var(--color-brand) 8%, transparent); color: var(--color-brand); }
.page-actions .remove:hover:not(:disabled) { background: var(--color-accent-red-bg); color: var(--seal); }
.page-actions button:disabled { opacity: .3; }

.pages .add-tile {
  border: 1.5px dashed color-mix(in srgb, var(--color-brand) 35%, transparent);
  background: color-mix(in srgb, var(--color-brand) 3%, var(--paper-high));
  box-shadow: none;
}
.pages .add-tile:hover { border-style: solid; border-color: var(--color-brand); background: color-mix(in srgb, var(--color-brand) 7%, var(--paper-high)); }
.add-tile button {
  flex: 1;
  display: grid;
  place-content: center;
  justify-items: center;
  gap: 6px;
  aspect-ratio: 3 / 5;
  padding: 12px;
  border: 0;
  background: transparent;
  color: var(--color-brand);
  font-size: 13px;
  font-weight: 600;
}
.add-tile small { font-size: 11.5px; font-weight: 500; color: var(--color-text-muted); }
.add-icon {
  display: grid;
  place-items: center;
  width: 38px;
  height: 38px;
  border-radius: 50%;
  background: color-mix(in srgb, var(--color-brand) 12%, transparent);
  transition: transform 0.3s var(--ease-spring), background 0.2s;
}
.add-tile:hover .add-icon { transform: rotate(90deg); background: var(--color-brand); color: var(--paper-high); }

/* ---------- Actions and feedback ---------- */
/* The actions stay in reach while a long set scrolls past. Sticky offsets stop at the shell's bottom padding
   (26px, 54px from 1024px in PortalShell), so the negative offset lets the bar meet the screen edge. */
.capture-actions {
  position: sticky;
  bottom: -26px;
  z-index: 1;
  justify-content: space-between;
  gap: 10px;
  margin: 0 calc(-1 * clamp(18px, 2.4vw, 28px)) calc(-1 * clamp(18px, 2.4vw, 28px));
  padding: 14px clamp(18px, 2.4vw, 28px);
  border-top: 1px solid var(--color-border-subtle);
  background: color-mix(in srgb, var(--paper-high) 94%, transparent);
  box-shadow: 0 -12px 24px -22px rgba(24, 34, 28, 0.45);
  backdrop-filter: blur(8px);
}
.capture-actions button {
  display: inline-flex;
  align-items: center;
  justify-content: center;
  gap: 8px;
  min-height: 42px;
  padding: 0 18px;
  border: 1px solid var(--line);
  border-radius: var(--radius-md);
  background: var(--paper-high);
  font-size: 13.5px;
  font-weight: 600;
  transition: background 0.2s var(--ease-out-quart), border-color 0.2s var(--ease-out-quart), color 0.2s, transform 0.2s var(--ease-out-quart), box-shadow 0.2s;
}
.capture-actions .clear { color: var(--color-text-secondary); }
.capture-actions .clear:hover:not(:disabled) { border-color: color-mix(in srgb, var(--seal) 45%, transparent); color: var(--seal); background: var(--color-accent-red-bg); }
.capture-actions .submit {
  min-width: 148px;
  padding: 0 22px;
  background: var(--color-brand);
  border-color: var(--color-brand);
  color: var(--paper-high);
  box-shadow: 0 10px 20px -12px color-mix(in srgb, var(--color-brand) 85%, transparent);
}
.capture-actions .submit:hover:not(:disabled) { background: var(--color-brand-light); transform: translateY(-1px); }
.capture-actions .submit svg { transition: transform 0.2s var(--ease-out-quart); }
.capture-actions .submit:hover:not(:disabled) svg { transform: translateX(3px); }

.admitted, .feedback {
  display: flex;
  align-items: flex-start;
  gap: 8px;
  max-width: none;
  padding: 10px 14px;
  border-radius: var(--radius-md);
  font-size: 13px;
  line-height: 1.6;
}
.admitted svg, .feedback svg { flex: none; margin-top: 2px; }
.admitted { border: 1px solid var(--color-accent-green-border); background: var(--color-accent-green-bg); color: var(--color-brand); font-weight: 600; }
.feedback { border: 1px solid var(--color-accent-red-border); background: var(--color-accent-red-bg); color: var(--seal); }

.transfer {
  display: grid;
  gap: 8px;
  padding: 12px 14px;
  border: 1px solid var(--color-border-subtle);
  border-radius: var(--radius-md);
  background: color-mix(in srgb, var(--color-brand) 4%, var(--paper-high));
  font-size: 13px;
  color: var(--color-text-secondary);
}
.transfer-copy { display: flex; align-items: center; gap: 8px; }
.transfer-copy b { margin-left: auto; font: 600 13px/1 var(--font-sans); font-variant-numeric: tabular-nums; color: var(--color-brand); }
.transfer-spinner {
  width: 14px;
  height: 14px;
  border: 2px solid color-mix(in srgb, var(--color-brand) 22%, transparent);
  border-top-color: var(--color-brand);
  border-radius: 50%;
  animation: capture-spin 0.8s linear infinite;
}
.transfer progress { width: 100%; height: 6px; accent-color: var(--color-brand); }
@keyframes capture-spin { to { transform: rotate(360deg); } }

/* Files dragged over a filled panel. */
.drop-veil {
  position: absolute;
  inset: 8px;
  z-index: 2;
  display: grid;
  place-items: center;
  border: 2px dashed var(--color-brand);
  border-radius: var(--radius-lg);
  background: color-mix(in srgb, var(--paper-high) 86%, transparent);
  backdrop-filter: blur(2px);
  pointer-events: none;
}
.drop-veil span {
  padding: 10px 18px;
  border-radius: var(--radius-full);
  background: var(--color-brand);
  color: var(--paper-high);
  font-size: 14px;
  font-weight: 600;
  box-shadow: var(--shadow-hover);
}

/* Desktop: the copy explains, the dropzone acts. */
@media (min-width: 1024px) {
  .mistake-capture:not(.has-files, .compact-drop) {
    grid-template-columns: minmax(0, 1.15fr) minmax(260px, 0.85fr);
    column-gap: clamp(24px, 3vw, 40px);
    align-items: center;
  }

  .mistake-capture:not(.has-files, .compact-drop) .mistake-capture-head { grid-column: 1; }
  .capture-actions { bottom: -54px; }

  .mistake-capture:not(.has-files, .compact-drop) .upload-zone {
    grid-column: 2;
    grid-row: 1 / span 4;
    align-self: stretch;
    grid-template-columns: minmax(0, 1fr);
    justify-items: center;
    align-content: center;
    gap: 10px;
    min-height: 184px;
    text-align: center;
  }

  .mistake-capture:not(.has-files, .compact-drop) .upload-zone-copy { justify-items: center; }
  .mistake-capture:not(.has-files, .compact-drop) .upload-zone-cta { justify-self: center; margin-top: 4px; }
}

/* Leave room for the archive when there is no draft. */
.mistake-capture.compact-drop {
  container-type: inline-size;
  padding: 0;
  border: 0;
  box-shadow: none;
  background: transparent;
  overflow: visible;
}
.compact-drop .upload-zone { grid-template-columns: auto minmax(0, 1fr) auto; min-height: 96px; }
.compact-drop .upload-zone-copy strong { color: var(--ink); font: 600 20px/1.35 var(--font-display); }
.compact-drop .file-limit::before { content: " · "; }
/* On a phone the limit takes a line of its own, so the formats never wrap alone. */
@container (max-width: 460px) {
  .compact-drop .file-limit { display: block; }
  .compact-drop .file-limit::before { content: none; }
}
.compact-drop .upload-zone-cta { grid-column: 3; min-height: 40px; }
@container (max-width: 580px) {
  .compact-drop .upload-zone { grid-template-columns: auto minmax(0, 1fr); gap: 10px; }
  .compact-drop .upload-zone-cta, .compact-drop .drop-tip { display: none; }
  .compact-drop .upload-zone-copy strong { font-size: 18px; }
}
/* The mistake bar's help badge sits after the call to action, or in its place once that is hidden. */
.compact-drop .capture-guide { position: absolute; top: 50%; right: 18px; transform: translateY(-50%); background: var(--paper-high); }
.compact-drop .capture-guide:hover { background: var(--seal); }
.compact-drop:has(.capture-guide) .upload-zone { padding-right: 54px; }


/* Phones and tablets keep the help link in the corner so the title keeps its full width. */
@media (max-width: 1023px) {
  .capture-guide {
    position: absolute;
    top: -4px;
    right: 0;
  }
}

@media (max-width: 600px) {
  .mistake-capture:not(.compact-drop) { padding: 18px 16px; }
  .mistake-capture:not(.compact-drop) .capture-actions { margin: 0 -16px -18px; padding: 12px 16px; }
  .mistake-capture:not(.has-files, .compact-drop) .upload-zone {
    grid-template-columns: auto minmax(0, 1fr);
    min-height: 0;
    padding: 16px;
    gap: 14px;
  }
  /* The whole zone is the button on phones; its own label already says what a tap does. */
  .mistake-capture:not(.has-files, .compact-drop) .upload-zone-cta,
  .mistake-capture:not(.has-files, .compact-drop) .resize-note { display: none; }
  .upload-zone-icon { width: 42px; height: 42px; border-radius: 12px; }
  .pages { grid-template-columns: repeat(3, minmax(0, 1fr)); gap: 8px; }
  .page-actions button { min-height: 34px; }
  .add-tile small { display: none; }
  .tray-title small { font-size: 12px; }
  .capture-actions .submit { flex: 1; }
}

@media (prefers-reduced-motion: reduce) {
  .photo-meter i, .upload-zone, .upload-zone-icon, .pages li, .pages img, .add-icon, .capture-actions button, .capacity-meter i { transition: none; }
  .transfer-spinner { animation: none; }
}
.pages li.is-duplicate { outline: 2px solid var(--color-brand); outline-offset: 2px; }
.duplicates { margin: 12px 0; padding: 12px; background: var(--color-brand-light); border-radius: 12px; font-size: 14px; line-height: 1.7; }
.duplicates button { color: var(--color-brand); border: 0; background: transparent; padding: 8px; cursor: pointer; font-weight: 600; }
.duplicates > button { background: var(--paper-high); border-radius: 8px; margin-top: 6px; }

/* 明窗: the drop zone is a quiet white-to-indigo card with the gradient tile; on the 收录 page, once
   there is room, it becomes a centred hero — tile, line and button centred in one column. */
:root[data-skin="mingchuang"] .upload-zone {
  border: 1px solid var(--color-border);
  background: linear-gradient(180deg, var(--color-surface-elevated), var(--tint-brand));
  box-shadow: var(--shadow-rest);
}
:root[data-skin="mingchuang"] .upload-zone-icon { border-radius: 16px; background: var(--mingchuang-gradient); }
:root[data-skin="mingchuang"] .upload-zone-cta { border-radius: 11px; }
:root[data-skin="mingchuang"] .compact-drop .upload-zone-copy strong { font-weight: 700; }
@container (min-width: 581px) {
  :root[data-skin="mingchuang"] .compact-drop .upload-zone { grid-template-columns: minmax(0, 1fr); justify-items: center; gap: 10px; min-height: 0; padding: 26px 24px 24px; text-align: center; }
  :root[data-skin="mingchuang"] .compact-drop:has(.capture-guide) .upload-zone { padding-right: 24px; }
  :root[data-skin="mingchuang"] .compact-drop .upload-zone-icon { width: 58px; height: 58px; border-radius: 17px; }
  :root[data-skin="mingchuang"] .compact-drop .upload-zone-copy { justify-items: center; }
  :root[data-skin="mingchuang"] .compact-drop .upload-zone-copy strong { font-size: 18px; }
  :root[data-skin="mingchuang"] .compact-drop .upload-zone-cta { grid-column: 1; justify-self: center; margin-top: 4px; }
  :root[data-skin="mingchuang"] .compact-drop .capture-guide { top: 16px; transform: none; }
}
</style>
