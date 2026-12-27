<template>
  <div class="photo-picker" :data-defer-update="draft.images.length ? '' : undefined">
    <template v-if="draft.images.length === 0">
      <button type="button" class="dropzone" :disabled="isLocked" @click="albumInput?.click()">
        <span class="dropzone-icon" aria-hidden="true">
          <svg width="24" height="24" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.6" stroke-linecap="round" stroke-linejoin="round">
            <rect x="3" y="3" width="18" height="18" rx="3"/><circle cx="8.5" cy="8.5" r="1.5"/><path d="m21 15-5-5L5 21"/>
          </svg>
        </span>
        <span class="dropzone-title">选择{{ noun }}，或拖到这里</span>
        <span class="dropzone-hint">也可以直接粘贴截图 · 单次最多 {{ limit }} 张</span>
      </button>
      <div class="source-tiles">
        <button type="button" class="source-tile is-camera" :disabled="isLocked" @click="cameraInput?.click()">
          <span class="source-icon" aria-hidden="true"><svg v-bind="icon" width="24" height="24"><path :d="cameraPath"/><circle cx="12" cy="13" r="4"/></svg></span>
          <span>拍照</span>
        </button>
        <button ref="albumButton" type="button" class="source-tile" :disabled="isLocked" @click="albumInput?.click()">
          <span class="source-icon" aria-hidden="true"><svg v-bind="icon" width="24" height="24"><rect x="3" y="3" width="18" height="18" rx="3"/><circle cx="8.5" cy="8.5" r="1.5"/><path d="m21 15-5-5L5 21"/></svg></span>
          <span>从相册选</span>
        </button>
      </div>
      <p class="source-hint">单次最多 {{ limit }} 张，拍完可以放大检查、调整顺序</p>
    </template>

    <template v-else>
      <p class="tray-tip">点{{ noun }}放大检查<span v-if="draft.images.length > 1">，<span class="tip-drag">拖动或</span>用箭头调整顺序</span></p>
      <UploadThumbGrid
        ref="grid"
        :items="draft.images"
        :start-number="startNumber"
        :disabled="draft.isSubmitting"
        :label="`已选${noun}`"
        @open="openPreview"
        @remove="remove"
        @retry="draft.retryUpload"
        @move="move"
      />
      <div v-if="!isFull && !draft.isSubmitting" class="source-row">
        <button type="button" class="source-btn is-camera" @click="cameraInput?.click()">
          <svg v-bind="icon" width="18" height="18"><path :d="cameraPath"/><circle cx="12" cy="13" r="4"/></svg>
          <span>再拍一张</span>
        </button>
        <button type="button" class="source-btn" @click="albumInput?.click()">
          <svg v-bind="icon" width="18" height="18"><rect x="3" y="3" width="18" height="18" rx="3"/><circle cx="8.5" cy="8.5" r="1.5"/><path d="m21 15-5-5L5 21"/></svg>
          <span class="touch-label">从相册选</span><span class="mouse-label">继续添加</span>
        </button>
      </div>
    </template>

    <input ref="cameraInput" type="file" accept="image/*" capture="environment" class="file-input" @change="picked" />
    <input ref="replaceInput" type="file" accept="image/*" class="file-input" @change="replaced" />
    <input ref="albumInput" type="file" accept="image/*" multiple class="file-input" @change="picked" />
    <p class="sr-only" role="status">{{ announcement }}</p>

    <div v-if="isDragOver" class="drop-veil" aria-hidden="true"><span>松开即可添加{{ noun }}</span></div>

    <ImagePreview v-model:visible="previewOpen" v-model:index="previewIndex" :initial-index="previewIndex" :image-urls="draft.images.map(item => item.previewUrl)"
      :return-to="index => grid?.tile(index)">
      <template v-if="canEditPreview" #tools>
        <div class="preview-edit" role="group" :aria-label="`处理这张${noun}`">
          <button v-if="!confirmingRemoval" type="button" :aria-label="`换掉第 ${startNumber + previewIndex} 张`" @click.stop="replaceInput?.click()">
            <svg v-bind="icon" width="18" height="18" stroke-width="1.9"><path d="M3 12a9 9 0 0 1 15-6.7L21 8M21 3v5h-5M21 12a9 9 0 0 1-15 6.7L3 16M3 21v-5h5"/></svg>
            <span>换一张</span>
          </button>
          <button type="button" class="preview-remove" :class="{ 'is-confirming': confirmingRemoval }"
            :aria-label="`${confirmingRemoval ? '确认移除' : '移除'}第 ${startNumber + previewIndex} 张`" @click.stop="removeInPreview">
            <svg v-bind="icon" width="18" height="18" stroke-width="1.9"><path d="M3 6h18M8 6V4h8v2M19 6l-1 14H6L5 6M10 11v5M14 11v5"/></svg>
            <span>{{ confirmingRemoval ? '确认移除' : '移除' }}</span>
          </button>
        </div>
      </template>
    </ImagePreview>
  </div>
</template>

<script setup lang="ts">
// Choosing, checking and ordering pictures, shared by the homework and check-in submission panels.
import { computed, nextTick, onBeforeUnmount, onMounted, ref, watch } from 'vue'
import ImagePreview from '@shared/components/data/ImagePreview.vue'
import UploadThumbGrid from './UploadThumbGrid.vue'
import type { UploadItem } from '@/composables/useHomeworkSubmission'

interface PhotoDraft {
  images: UploadItem[]
  isSubmitting: boolean
  addFiles: (files: File[]) => number
  removeImage: (index: number) => void
  retryUpload: (index: number) => unknown
  moveImage: (from: number, to: number) => boolean
  replaceImage: (index: number, file: File) => boolean
}

const props = withDefaults(defineProps<{
  draft: PhotoDraft
  limit: number
  startNumber?: number
  noun?: string
}>(), { startNumber: 1, noun: '图片' })

const icon = { viewBox: '0 0 24 24', fill: 'none', stroke: 'currentColor', 'stroke-width': 1.7, 'stroke-linecap': 'round', 'stroke-linejoin': 'round', 'aria-hidden': true } as const
const cameraPath = 'M23 19a2 2 0 0 1-2 2H3a2 2 0 0 1-2-2V8a2 2 0 0 1 2-2h4l2-3h6l2 3h4a2 2 0 0 1 2 2z'

const cameraInput = ref<HTMLInputElement | null>(null)
const albumInput = ref<HTMLInputElement | null>(null)
const replaceInput = ref<HTMLInputElement | null>(null)
const albumButton = ref<HTMLButtonElement | null>(null)
const grid = ref<InstanceType<typeof UploadThumbGrid> | null>(null)
const announcement = ref('')

const isLocked = computed(() => props.draft.isSubmitting || props.limit === 0)
const isFull = computed(() => props.draft.images.length >= props.limit)

const add = (files: File[]) => {
  if (props.draft.isSubmitting || !files.length) return
  const first = props.draft.images.length
  const added = props.draft.addFiles(files)
  if (!added) return
  announcement.value = `已添加 ${added} 张${props.noun}`
  // The button that opened the picker may be gone; keep the keyboard inside the panel.
  if (first === 0) nextTick(() => {
    if (document.activeElement === document.body) grid.value?.focusTile(0)
  })
}

const takeFiles = (event: Event): File[] => {
  const input = event.target as HTMLInputElement
  const files = Array.from(input.files || [])
  input.value = ''
  return files
}

const picked = (event: Event) => add(takeFiles(event))

const move = (from: number, to: number) => {
  if (!props.draft.moveImage(from, to)) return
  announcement.value = `第 ${props.startNumber + from} 张已移到第 ${props.startNumber + to} 张`
  grid.value?.focusTile(to, Math.sign(to - from))
}

// Checking a picture at full size, and fixing it on the spot when it is blurred or cut off.
const previewOpen = ref(false)
const previewIndex = ref(0)
const canEditPreview = computed(() =>
  !props.draft.isSubmitting && !!props.draft.images[previewIndex.value] && props.draft.images[previewIndex.value].status !== 'uploading'
)

const openPreview = (index: number) => {
  previewIndex.value = index
  previewOpen.value = true
}

const remove = (index: number) => {
  const before = props.draft.images.length
  props.draft.removeImage(index)
  const left = props.draft.images.length
  if (left === before) return
  announcement.value = `已移除第 ${props.startNumber + index} 张，还有 ${left} 张`
  if (left === 0) {
    previewOpen.value = false
    void nextTick(() => albumButton.value?.focus({ preventScroll: true }))
  } else if (previewIndex.value >= left) previewIndex.value = left - 1
  if (left > 0 && !previewOpen.value) grid.value?.focusTile(index)
}

// The bin sits among the zoom buttons and the picture may exist nowhere else, so the first tap only arms it.
const confirmingRemoval = ref(false)
let armedAt = 0
let disarm: ReturnType<typeof setTimeout> | undefined
const cancelRemoval = () => {
  clearTimeout(disarm)
  confirmingRemoval.value = false
}
const removeInPreview = () => {
  if (!confirmingRemoval.value) {
    confirmingRemoval.value = true
    armedAt = performance.now()
    disarm = setTimeout(cancelRemoval, 4000)
    return
  }
  // The second half of an accidental double tap confirms nothing.
  if (performance.now() - armedAt < 350) return
  cancelRemoval()
  remove(previewIndex.value)
}
watch([previewIndex, previewOpen], cancelRemoval)
onBeforeUnmount(cancelRemoval)

const replaced = (event: Event) => {
  const [file] = takeFiles(event)
  if (file && props.draft.replaceImage(previewIndex.value, file)) announcement.value = `已换掉第 ${props.startNumber + previewIndex.value} 张`
}

// Files may be dropped anywhere while the panel is open: outside it, the browser would otherwise open
// the picture in place of the page and lose the draft. A drag that starts on this page is never a
// chosen file, though Chrome attaches one when a picture of the page, such as an attachment, is dragged.
const isDragOver = ref(false)
let dragDepth = 0
let fromPage = false
const pageDragStart = () => { fromPage = true }
const pageDragEnd = () => { fromPage = false }
const carriesFiles = (event: DragEvent) => !fromPage && !!event.dataTransfer && Array.from(event.dataTransfer.types).includes('Files')

const dragEnter = (event: DragEvent) => {
  if (!carriesFiles(event)) return
  dragDepth++
  isDragOver.value = !isLocked.value && !previewOpen.value
}
const dragMove = (event: DragEvent) => { if (carriesFiles(event)) event.preventDefault() }
const dragLeave = (event: DragEvent) => {
  if (!carriesFiles(event)) return
  dragDepth = Math.max(0, dragDepth - 1)
  if (dragDepth === 0) isDragOver.value = false
}
const drop = (event: DragEvent) => {
  if (!carriesFiles(event)) return
  event.preventDefault()
  dragDepth = 0
  isDragOver.value = false
  if (!isLocked.value && !previewOpen.value) add(Array.from(event.dataTransfer?.files ?? []))
}

/** Pasted pictures are added; pasted text still goes into the note. */
const paste = (event: ClipboardEvent) => {
  const files = Array.from(event.clipboardData?.files ?? []).filter(file => file.type.startsWith('image/'))
  if (!files.length || isLocked.value || previewOpen.value || event.clipboardData?.types.includes('text/plain')) return
  event.preventDefault()
  add(files)
}

const listeners: [string, (event: never) => void][] = [
  ['dragstart', pageDragStart], ['dragend', pageDragEnd],
  ['dragenter', dragEnter], ['dragover', dragMove], ['dragleave', dragLeave], ['drop', drop], ['paste', paste],
]
onMounted(() => listeners.forEach(([name, handler]) => window.addEventListener(name, handler as EventListener)))
onBeforeUnmount(() => listeners.forEach(([name, handler]) => window.removeEventListener(name, handler as EventListener)))
</script>

<style scoped>
.photo-picker { position: relative; }
.file-input { display: none; }

.sr-only {
  position: absolute;
  width: 1px;
  height: 1px;
  margin: -1px;
  overflow: hidden;
  clip-path: inset(50%);
  white-space: nowrap;
}

/* ---------- Nothing chosen yet ---------- */
.dropzone {
  width: 100%;
  min-height: 168px;
  padding: 22px 16px;
  border: 1.5px dashed color-mix(in srgb, var(--color-brand) 40%, var(--color-border));
  border-radius: 14px;
  background:
    repeating-linear-gradient(0deg, transparent 0 27px, color-mix(in srgb, var(--color-brand) 5%, transparent) 27px 28px),
    color-mix(in srgb, var(--color-brand) 4%, var(--color-surface-elevated));
  display: flex;
  flex-direction: column;
  align-items: center;
  justify-content: center;
  gap: 5px;
  cursor: pointer;
  font-family: inherit;
  transition: border-color 0.2s var(--ease-out-quart), background-color 0.2s var(--ease-out-quart);
}

.dropzone:hover:not(:disabled) {
  border-color: var(--color-brand);
  background-color: color-mix(in srgb, var(--color-brand) 9%, var(--color-surface-elevated));
}

.dropzone-icon, .source-icon {
  display: grid;
  place-items: center;
  width: 50px;
  height: 50px;
  border-radius: 15px;
  background: var(--color-brand);
  color: var(--color-surface-elevated);
}

.dropzone-icon { margin-bottom: 8px; transition: transform 0.25s var(--ease-out-quart); }
.dropzone:hover:not(:disabled) .dropzone-icon { transform: translateY(-3px); }

.dropzone-title {
  font-size: 15px;
  font-weight: 600;
  color: var(--color-text-primary);
}

.dropzone-hint {
  font-size: 12.5px;
  color: var(--color-text-muted);
}

.source-tiles { display: none; grid-template-columns: 1fr 1fr; gap: 10px; }

.source-tile {
  display: flex;
  flex-direction: column;
  align-items: center;
  justify-content: center;
  gap: 10px;
  min-height: 124px;
  padding: 16px 8px;
  border: 1px solid var(--color-border);
  border-radius: 14px;
  background: var(--color-surface-elevated);
  box-shadow: var(--shadow-rest);
  color: var(--color-text-primary);
  font-family: inherit;
  font-size: 15px;
  font-weight: 600;
  cursor: pointer;
  transition: background 0.15s, transform 0.15s var(--ease-out-quart);
}

.source-tile .source-icon { background: color-mix(in srgb, var(--color-brand) 12%, transparent); color: var(--color-brand); }
.source-tile.is-camera {
  border-color: color-mix(in srgb, var(--color-brand) 40%, var(--color-border));
  background: color-mix(in srgb, var(--color-brand) 7%, var(--color-surface-elevated));
}
.source-tile.is-camera .source-icon { background: var(--color-brand); color: var(--color-surface-elevated); }
.source-tile:active:not(:disabled) { transform: scale(0.98); }

.source-hint {
  display: none;
  margin: 10px 0 0;
  font-size: 12.5px;
  line-height: 1.6;
  text-align: center;
  color: var(--color-text-muted);
}

.dropzone:focus-visible, .source-tile:focus-visible, .source-btn:focus-visible { outline: 2px solid var(--color-brand); outline-offset: 2px; }
.dropzone:disabled, .source-tile:disabled { opacity: 0.5; cursor: not-allowed; }

/* ---------- Chosen pictures ---------- */
.tray-tip {
  margin: 0 0 10px;
  font-size: 12.5px;
  line-height: 1.6;
  color: var(--color-text-muted);
}

.source-row { display: flex; gap: 10px; margin-top: 12px; }
.source-btn.is-camera, .touch-label { display: none; }

.source-btn {
  flex: 1;
  display: flex;
  align-items: center;
  justify-content: center;
  gap: 7px;
  min-height: 44px;
  padding: 0 12px;
  border: 1px solid color-mix(in srgb, var(--color-brand) 32%, var(--color-border));
  border-radius: 12px;
  background: color-mix(in srgb, var(--color-brand) 5%, var(--color-surface-elevated));
  color: var(--color-brand);
  font-family: inherit;
  font-size: 14px;
  font-weight: 600;
  cursor: pointer;
  transition: border-color 0.2s var(--ease-out-quart), background 0.2s var(--ease-out-quart);
}

.source-btn:hover { border-color: var(--color-brand); background: color-mix(in srgb, var(--color-brand) 10%, var(--color-surface-elevated)); }

/* A finger gets the camera and the album as two buttons; a mouse gets one place to click or drop on. */
@media (hover: none) and (pointer: coarse) {
  .dropzone, .tip-drag, .mouse-label { display: none; }
  .source-btn.is-camera { display: flex; }
  .touch-label { display: inline; }
  .source-tiles { display: grid; }
  .source-hint { display: block; }
}

.drop-veil {
  position: absolute;
  inset: -6px;
  z-index: 2;
  display: grid;
  place-items: center;
  border: 2px dashed var(--color-brand);
  border-radius: 16px;
  background: color-mix(in srgb, var(--color-surface-elevated) 88%, transparent);
  pointer-events: none;
}

.drop-veil span {
  padding: 10px 20px;
  border-radius: 999px;
  background: var(--color-brand);
  color: var(--color-surface-elevated);
  font-size: 14px;
  font-weight: 600;
}

/* ---------- Tools inside the dark full-size preview ---------- */
.preview-edit {
  display: flex;
  height: 44px;
  overflow: hidden;
  border-radius: 24px;
  background: var(--control);
  box-shadow: var(--rim);
}

.preview-edit button {
  display: flex;
  align-items: center;
  justify-content: center;
  gap: 6px;
  min-width: 44px;
  padding: 0 14px;
  border: 0;
  background: transparent;
  color: #faf9f6;
  font: inherit;
  font-size: 13px;
  white-space: nowrap;
  cursor: pointer;
}

.preview-edit button + button { border-left: 1px solid rgb(255 255 255 / 16%); }
@media (hover: hover) { .preview-edit button:hover { background: #414242; } }
.preview-edit .is-confirming, .preview-edit .is-confirming:hover { background: #b3372c; color: #fff; }
.preview-edit button:focus-visible { outline: 2px solid currentColor; outline-offset: -4px; }

/* Icons alone on a phone, held either way: beside the picture there is no room for words. */
@media (max-width: 720px), (orientation: landscape) and (max-height: 500px) {
  .preview-edit button { padding: 0 12px; }
  .preview-edit span { display: none; }
  /* Takes the width of both buttons, so nothing in the toolbar moves. */
  .preview-edit .is-confirming { width: 89px; padding: 0 8px; gap: 4px; }
  .preview-edit .is-confirming span { display: inline; font-size: 12px; }
  .preview-edit .is-confirming svg { display: none; }
}

@media (prefers-reduced-motion: reduce) {
  .dropzone, .dropzone-icon, .source-tile, .source-btn { transition: none; }
}
</style>
