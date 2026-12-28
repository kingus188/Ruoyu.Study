<template>
  <Teleport to="body">
    <div
      v-if="visible"
      ref="overlayRef"
      class="editor-overlay"
      role="dialog"
      aria-modal="true"
      aria-label="在线批改"
      tabindex="-1"
      @pointerdown.capture="handleOverlayPointerDown"
    >
      <header class="editor-header">
        <div class="tool-group header-actions" role="group" aria-label="批改操作">
          <div class="tool-group history-tools segment">
            <button class="icon-button" :disabled="!ready || historyIndex <= 0" title="撤销（⌘/Ctrl Z）" aria-label="撤销" @click="undo">
              <svg viewBox="0 0 24 24" aria-hidden="true"><path d="M9 7 4 12l5 5M5 12h8a6 6 0 0 1 6 6" /></svg>
            </button>
            <button class="icon-button" :disabled="!ready || !selectedMarkId" title="删除所选批注（Delete）" aria-label="删除所选批注" @click="removeSelected">
              <svg viewBox="0 0 24 24" aria-hidden="true"><path d="M4 7h16M9 7V4h6v3m3 0-1 13H7L6 7m4 4v5m4-5v5" /></svg>
            </button>
          </div>
          <span class="save-status" :class="saveStatus" role="status" aria-live="polite">
            <span v-if="saving" class="button-spinner" aria-hidden="true" />
            <span v-else class="save-dot" aria-hidden="true" />
            {{ saveStatusLabel }}
          </span>
          <button v-if="saveStatus === 'failed' && !conflict" type="button" class="save-retry" @click="save">重试</button>
        </div>
        <HomeworkPageNotes v-if="!exam && ready" :key="pageKey" :marks="marks" />
        <CloseButton variant="quiet" class="close" title="关闭（Esc）" aria-label="关闭" @click="requestClose" />
      </header>

      <div class="toolbar" role="toolbar" aria-label="批改工具">
        <div class="tool-group mode-tools segment">
          <button class="icon-button" :class="{ active: tool === 'pan' }" :aria-pressed="tool === 'pan'" :disabled="!ready" title="拖动（H）" aria-label="拖动" @click="activateTool('pan')">
            <svg viewBox="0 0 24 24" aria-hidden="true"><path d="M8 11V6.5a1.5 1.5 0 0 1 3 0V11m0 0V5.5a1.5 1.5 0 0 1 3 0V11m0 0V7a1.5 1.5 0 0 1 3 0v6m0-2a1.5 1.5 0 0 1 3 0v3.5c0 4.1-2.8 6.5-6.5 6.5H12c-2.2 0-3.6-.8-5-2.4l-3-3.5a1.6 1.6 0 0 1 2.3-2.2L8 14.5V11Z" /></svg>
          </button>
          <button class="icon-button" :class="{ active: tool === 'select' }" :aria-pressed="tool === 'select'" :disabled="!ready" title="选择批注（V）" aria-label="选择批注" @click="activateTool('select')">
            <svg viewBox="0 0 24 24" aria-hidden="true"><path d="m5 3 14 9-6.2 1.2L10 19 5 3Z" /></svg>
          </button>
        </div>
        <div ref="styleRef" class="style-control">
          <button
            type="button"
            class="style-button segment"
            :aria-expanded="styleOpen"
            aria-haspopup="true"
            aria-controls="annotation-style-panel"
            :disabled="!ready"
            title="批注颜色与粗细"
            :aria-label="`批注样式：${colorName}，粗细 ${lineWidth}`"
            @click="styleOpen = !styleOpen"
          >
            <span class="style-swatch" :style="{ '--swatch': color, '--dot': `${styleDotSize}px` }" aria-hidden="true" />
            <svg class="style-caret" viewBox="0 0 24 24" aria-hidden="true"><path d="m7 10 5 5 5-5" /></svg>
          </button>
          <div v-if="styleOpen" id="annotation-style-panel" class="style-panel" role="group" aria-label="批注样式">
            <p class="style-label">颜色</p>
            <div class="swatches" role="radiogroup" aria-label="批注颜色" @keydown="handleSwatchKey">
              <button
                v-for="option in colorOptions"
                :key="option.value"
                type="button"
                class="swatch"
                role="radio"
                :aria-checked="color === option.value"
                :tabindex="color === option.value || (isCustomColor && option === colorOptions[0]) ? 0 : -1"
                :aria-label="option.label"
                :title="option.label"
                :style="{ '--swatch': option.value }"
                @click="color = option.value"
              />
              <label class="swatch custom" :class="{ checked: isCustomColor }" title="自定义颜色" :style="isCustomColor ? { '--swatch': color } : undefined">
                <input v-model="color" type="color" aria-label="自定义批注颜色" />
              </label>
            </div>
            <label class="style-label" for="annotation-line-width">粗细<span>{{ lineWidth }}</span></label>
            <input id="annotation-line-width" v-model.number="lineWidth" class="width-range" type="range" min="2" max="16" aria-label="画笔粗细" :style="{ '--swatch': color }" />
            <svg class="width-preview" viewBox="0 0 200 36" aria-hidden="true">
              <path d="M10 24c30-20 50-20 80-4s50 14 100-10" :stroke="color" :stroke-width="lineWidth" />
            </svg>
          </div>
        </div>
        <p class="tool-hint" aria-live="polite">{{ toolHint }}</p>
        <div class="tool-group mark-tools segment" role="group" aria-label="批注工具">
          <button class="icon-button" :class="{ active: tool === 'pen' }" :aria-pressed="tool === 'pen'" :disabled="!ready" title="画笔（P）" aria-label="画笔" @click="activateTool('pen')">
            <svg viewBox="0 0 24 24" aria-hidden="true"><path d="m4 20 4.3-1 10.9-10.9a2.1 2.1 0 0 0-3-3L5.3 16 4 20Zm10.8-13.5 3 3" /></svg>
          </button>
          <button class="icon-button" :class="{ active: tool === 'check' }" :aria-pressed="tool === 'check'" :disabled="!ready" title="打勾（C）" aria-label="打勾" @click="activateTool('check')">
            <svg viewBox="0 0 24 24" aria-hidden="true"><path d="m4 13 5 5L20 6" /></svg>
          </button>
          <button class="icon-button text-tool" :class="{ active: tool === 'text' }" :aria-pressed="tool === 'text'" :disabled="!ready" title="文字（T）" aria-label="文字" @click="activateTool('text')">T</button>
        </div>
      </div>

      <main class="editor-main">
        <!-- Floats over the picture: a save can fail while the teacher is writing, and nothing may move under the pen. -->
        <div v-if="conflict" class="editor-notice conflict" role="alert">
          <template v-if="confirmReload">
            <span>重新加载会丢失本页未保存的批注。</span>
            <button type="button" class="is-main" @click="confirmReload = false">取消</button>
            <button type="button" @click="load()">确认放弃并重新加载</button>
          </template>
          <template v-else>
            <span>此页已在别处修改，本地修改未保存。</span>
            <button type="button" @click="confirmReload = true">放弃本地修改并重新加载</button>
          </template>
        </div>
        <div v-else-if="waitingFor && saving" role="status" class="editor-notice waiting">
          <span v-if="slowSave">批注还没存好，现在{{ waitingFor.page === undefined ? '关闭' : '换一张' }}的话，最后几处可能存不上。</span>
          <span v-else>正在保存批注，存好后自动{{ waitingFor.page === undefined ? '关闭' : '换一张' }}。</span>
          <button v-if="slowSave" type="button" @click="discardAndLeave">不等了，直接{{ waitingFor.page === undefined ? '关闭' : '换一张' }}</button>
        </div>
        <div v-else-if="saveError && saveStatus === 'failed'" role="alert" class="editor-notice save-error">
          <span>{{ saveError }}<template v-if="leaving">，这页的批注还没存上。</template></span>
          <button v-if="leaving" type="button" @click="discardAndLeave">放弃未保存的批注，{{ leaving.page === undefined ? '关闭' : '换一张' }}</button>
        </div>
        <div v-if="loadError" class="editor-load-error" role="alert">
          <span class="editor-load-error-mark" aria-hidden="true">
            <svg viewBox="0 0 24 24"><path d="M4 5h16v14H4zM4 15l4-4 4 4 3-3 5 5" /><path d="m3 3 18 18" /></svg>
          </span>
          <h2>原图加载失败</h2>
          <p>暂时无法读取原图或批注，请重试或关闭批改界面。</p>
          <div class="editor-load-error-actions">
            <button type="button" @click="load()">重试</button>
            <button type="button" class="secondary" @click="requestClose">关闭</button>
          </div>
        </div>
        <div
          v-else
          ref="shellRef"
          class="canvas-shell"
          :class="{ 'has-pager': imageCount > 1 }"
          :style="{ paddingTop: `${shellPaddingTop}px` }"
          @scroll="resetScroll"
          @wheel.prevent="handleWheel"
          @pointerdown="pointerDown"
          @pointermove="pointerMove"
          @pointerup="pointerUp"
          @pointercancel="pointerUp"
        >
          <div v-if="loading" class="loading-preview">
            <img v-if="thumbnailUrl" :src="thumbnailUrl" alt="页面缩略图" />
            <div class="loading-mask" role="status">
              <span class="loading-spinner" aria-hidden="true" />
              <span>正在加载原图…</span>
            </div>
          </div>
          <p v-if="!loading && toolHint" class="canvas-hint" aria-hidden="true">{{ toolHint }}</p>
          <div v-if="!loading" class="viewport-controls" role="group" aria-label="图片缩放" @pointerdown.stop @pointermove.stop @pointerup.stop>
            <button class="viewport-button" :disabled="zoom <= minZoom" title="缩小（-）" aria-label="缩小" @click="zoomOut">
              <svg viewBox="0 0 24 24" aria-hidden="true"><circle cx="10.5" cy="10.5" r="6.5" /><path d="M15.5 15.5 21 21M7.5 10.5h6" /></svg>
            </button>
            <button class="viewport-button" :disabled="zoom >= maxZoom" title="放大（+）" aria-label="放大" @click="zoomIn">
              <svg viewBox="0 0 24 24" aria-hidden="true"><circle cx="10.5" cy="10.5" r="6.5" /><path d="M15.5 15.5 21 21M7.5 10.5h6m-3-3v6" /></svg>
            </button>
            <button class="viewport-button" :title="`回到初始大小（0）· 当前 ${Math.round(zoom * 100)}%`" aria-label="回到初始大小" @click="resetViewport">
              <svg viewBox="0 0 24 24" aria-hidden="true"><path d="M4 10V5h5M5 7a8 8 0 1 1-1 8" /></svg>
            </button>
          </div>
          <div
            v-show="!loading"
            ref="surfaceRef"
            class="image-surface"
            :class="[`tool-${tool}`, { dragging: panning || pinching, transforming: !!selectionTransform }]"
            :style="surfaceStyle"
          >
            <img v-if="imageObjectUrl" :src="imageObjectUrl" alt="页面原图" draggable="false" />
            <canvas ref="canvasRef" />
            <div
              v-if="textDraft"
              :key="textDraft.id"
              class="text-draft"
              :style="textDraftStyle"
              @pointerdown.stop
              @pointermove.stop
              @pointerup.stop
              @wheel.stop
            >
              <textarea
                ref="textInputRef"
                v-model="textDraft.value"
                class="text-draft-input"
                :style="{ width: `${textLayout?.width ?? 5}em` }"
                :rows="textLayout?.lines.length || 1"
                maxlength="200"
                placeholder="输入批注"
                aria-label="批注文字"
                enterkeyhint="done"
                autocomplete="off"
                @select="followCaret"
                @keydown.enter="handleTextEnter"
              />
              <div ref="draftActionsRef" class="text-draft-actions" :class="{ above: textLayout?.above }">
                <button type="button" class="draft-button" title="取消（Esc）" aria-label="取消文字批注" @click="cancelText">
                  <svg viewBox="0 0 24 24" aria-hidden="true"><path d="m6 6 12 12M18 6 6 18" /></svg>
                </button>
                <button type="button" class="draft-button confirm" title="添加（Enter）" aria-label="添加文字批注" :disabled="!textDraft.value.trim()" @click="commitText">
                  <svg viewBox="0 0 24 24" aria-hidden="true"><path d="m5 12 4 4L19 6" /></svg>
                </button>
              </div>
            </div>
          </div>
        </div>
        <!-- Outside the canvas so a picture that fails to load can still be left for the next one. -->
        <div v-if="imageCount > 1" class="image-navigation" role="group" aria-label="切换图片" @pointerdown.stop @pointermove.stop @pointerup.stop>
          <button class="navigation-button" title="上一张（←）" aria-label="上一张" @click="navigateBy(-1)">
            <svg viewBox="0 0 24 24" aria-hidden="true"><path d="m15 18-6-6 6-6" /></svg>
          </button>
          <span class="navigation-counter">第 {{ imageIndex + 1 }} / {{ imageCount }} 张</span>
          <button class="navigation-button" title="下一张（→）" aria-label="下一张" @click="navigateBy(1)">
            <svg viewBox="0 0 24 24" aria-hidden="true"><path d="m9 18 6-6-6-6" /></svg>
          </button>
        </div>
      </main>
    </div>
  </Teleport>
</template>

<script lang="ts">
/** The pen a teacher picked stays theirs from one homework to the next, until the page is reloaded. */
const lastStyle = { color: '#dc2626', width: 5 }
</script>

<script setup lang="ts">
import HomeworkPageNotes from '@shared/components/data/HomeworkPageNotes.vue'
import { useBackClose } from '@shared/composables/useBackClose'
import { useLeaveGuard } from '@shared/composables/useLeaveGuard'
import CloseButton from '@shared/components/common/CloseButton.vue'
import { computed, nextTick, onBeforeUnmount, ref, shallowRef, toRef, watch } from 'vue'
import { useFrameTransform, wheelZoomFactor, type ViewTransform } from '@shared/composables/useFrameTransform'
import {
  annotationFont,
  annotationLineHeight,
  annotationTextLines,
  wrapAnnotationText,
  defaultAnnotationFontSize,
  drawAnnotationMark,
  newAnnotationId,
  parseAnnotationDocument,
  type AnnotationDocument,
  type AnnotationMark,
  type AnnotationPoint as Point,
} from '@shared/utils/homeworkAnnotation'

type Tool = 'select' | 'pen' | 'check' | 'text' | 'pan'
/** `bottom` is the lowest point of the page, in its own height, where the field and its buttons stay visible. */
interface TextDraft extends Point { id: string; value: string; bottom: number }
type ResizeHandle = 'nw' | 'ne' | 'se' | 'sw'
type MarkBounds = { x: number; y: number; w: number; h: number }
interface SelectionTransform {
  pointerId: number
  markId: string
  mode: 'move' | 'resize'
  start: Point
  original: AnnotationMark
  changed: boolean
  handle?: ResizeHandle
  anchor?: Point
}

const props = defineProps<{
  visible: boolean
  pageKey: string
  exam?: boolean
  thumbnailUrl?: string
  loadPage: () => Promise<{ image: Blob; documentJson?: string; editToken?: string }>
  savePage: (documentJson: string, baseEditToken?: string) => Promise<string>
  imageIndex: number
  imageCount: number
}>()
const emit = defineEmits<{
  close: []
  navigate: [index: number]
  /** Leaving without knowing that these marks are stored. */
  abandon: [documentJson: string]
}>()
const conflict = ref(false)
const confirmReload = ref(false)
const saveError = ref('')
/** Where the teacher was going when an unsaved page held them back; no page means closing. */
const leaving = ref<{ page?: number } | null>(null)
const overlayRef = ref<HTMLElement | null>(null)
const styleRef = ref<HTMLElement | null>(null)
const textInputRef = ref<HTMLTextAreaElement | null>(null)
const canvasRef = ref<HTMLCanvasElement | null>(null)
const shellRef = ref<HTMLElement | null>(null)
const surfaceRef = ref<HTMLElement | null>(null)
const image = ref<HTMLImageElement | null>(null)
const imageObjectUrl = ref<string | null>(null)
const loading = ref(false)
const loadError = ref(false)
const saving = ref(false)
const tool = ref<Tool>('pan')
const color = ref(lastStyle.color)
const lineWidth = ref(lastStyle.width)
watch([color, lineWidth], ([color, width]) => Object.assign(lastStyle, { color, width }))
const marks = ref<AnnotationMark[]>([])
const selectedMarkId = ref<string | null>(null)
const drawingMark = ref<AnnotationMark | null>(null)
const history = ref<AnnotationMark[][]>([[]])
const historyIndex = ref(0)
const batchId = ref(newAnnotationId())
const baseEditToken = ref<string | undefined>()
const savedDocumentJson = ref('')
const hasUnsavedChanges = ref(false)
/** A save went without an answer: the server may hold either document until the next one is confirmed. */
let unanswered = false
useLeaveGuard(hasUnsavedChanges)
// Live pan/zoom. Panning and pinching draw it onto the surface at most once per frame without
// re-rendering the editor; `zoom` (control state) and the pan reset follow when the gesture ends.
const zoom = ref(1)
const view: ViewTransform = { x: 0, y: 0, scale: 1 }
const surfaceTransform = useFrameTransform(surfaceRef)
const commitView = () => {
  if (view.scale <= 1) { view.x = 0; view.y = 0 }
  zoom.value = view.scale
  surfaceTransform.apply(view)
}
const panning = ref(false)
const pinching = ref(false)
const panStart = ref({ x: 0, y: 0, translateX: 0, translateY: 0 })
const surfaceWidth = ref(1)
const surfaceHeight = ref(1)
const minZoom = .5
const maxZoom = 5
const zoomStep = .25
const activePointers = new Map<number, Point>()
const pinchStart = ref({ distance: 0, centerX: 0, centerY: 0, zoom: 1, translateX: 0, translateY: 0 })
// A finger's tap marks the page only when it lifts, since a second finger may turn it into a pinch.
let pendingTap: { pointerId: number; point: Point } | null = null
const touchScreen = !!globalThis.matchMedia?.('(hover: none), (pointer: coarse)').matches
// Shell centre measured when a pinch starts, so pinch moves never force a layout read.
let shellCenter = { x: 0, y: 0 }
const selectionTransform = ref<SelectionTransform | null>(null)
const surfaceStyle = computed(() => ({
  width: `${surfaceWidth.value}px`,
  height: `${surfaceHeight.value}px`,
  transition: panning.value || pinching.value ? 'none' : 'transform 0.2s var(--ease-out-quart)',
}))
const serializeDocument = () => JSON.stringify({ version: 1, marks: marks.value } satisfies AnnotationDocument)
// Annotations save automatically after every grading action; the header only reports progress.
const hasSavedOnce = ref(false)
const saveStatus = computed(() => saving.value ? 'saving' : hasUnsavedChanges.value ? 'failed' : hasSavedOnce.value ? 'saved' : 'idle')
const saveStatusLabel = computed(() => saving.value ? '保存中' : hasUnsavedChanges.value ? '未保存' : hasSavedOnce.value ? '已自动保存' : '自动保存')
// Tools act only on a decoded picture; while it loads or after it fails they stay disabled.
const ready = computed(() => !loading.value && !loadError.value && !conflict.value && !!image.value)

// Mark colours are stored in the annotation document and shown to students, so they stay
// literal values readable on paper rather than portal theme tokens.
const colorOptions = [
  { value: '#dc2626', label: '红色' },
  { value: '#15803d', label: '绿色' },
  { value: '#1d4ed8', label: '蓝色' },
  { value: '#1f2937', label: '黑色' },
] as const
const styleOpen = ref(false)
const isCustomColor = computed(() => !colorOptions.some(option => option.value === color.value))
const colorName = computed(() => colorOptions.find(option => option.value === color.value)?.label ?? '自定义颜色')
/** A share of the page, not of its size on this screen, so 粗细 5 is the same stroke on a phone and on a desktop. */
const strokeWidth = () => lineWidth.value / (480 * Math.max(1, surfaceWidth.value / Math.max(1, surfaceHeight.value)))
const styleDotSize = computed(() => 8 + Math.round((lineWidth.value - 2) * 10 / 14))
const toolHint = computed(() => {
  if (!ready.value) return ''
  if (tool.value === 'pan') return touchScreen ? '拖动查看，双指缩放' : '拖动查看，滚轮缩放'
  if (tool.value === 'select') return selectedMarkId.value ? touchScreen ? '拖动移动，拖角缩放' : '拖动移动，拖角点缩放，Delete 删除' : '点击批注将其选中'
  if (tool.value === 'pen') return touchScreen ? '按住书写，双指缩放' : '按住拖动书写'
  if (tool.value === 'check') return '在答案旁点一下打勾'
  return textDraft.value ? '输入后按回车或点 ✓ 添加' : '点击要写字的位置'
})

// Text marks are typed in place on the picture instead of a browser prompt. The draft lives
// inside the zoomed surface so it is drawn at the size the saved mark will have.
const textDraft = ref<TextDraft | null>(null)
const draftFontSize = computed(() => defaultAnnotationFontSize * surfaceWidth.value)
const textDraftStyle = computed(() => {
  const draft = textDraft.value
  if (!draft) return {}
  // A phone zooms the page into a field under 16px, so the field keeps that size and is scaled to the mark's.
  const size = touchScreen ? Math.max(16, draftFontSize.value) : draftFontSize.value
  const scale = draftFontSize.value / size
  return {
    left: `${(textLayout.value?.x ?? draft.x) * 100}%`,
    top: `${(textLayout.value?.y ?? draft.y) * 100}%`,
    color: color.value,
    fontSize: `${size}px`,
    transform: scale === 1 ? undefined : `scale(${scale})`,
    '--zoom': String(zoom.value * scale),
  }
})
/** The margin a note keeps from the page's edges, as a share of the page's width. */
const textInset = .02
/** Width of a line in em, measured in the font the mark is drawn with. */
const lineWidthEm = (line: string) => {
  const size = 100
  const ctx = canvasRef.value?.getContext('2d')
  if (!ctx) return line.length
  ctx.save()
  ctx.font = annotationFont(size)
  const width = ctx.measureText(line).width / size
  ctx.restore()
  return width
}
/** The longest text mark the exam service stores, line breaks included. */
const maxNoteLength = 200
const noteLines = (value: string) => {
  const longest = (1 - 2 * textInset) / defaultAnnotationFontSize
  return wrapAnnotationText(value.replace(/\s*\n\s*/g, ' '), line => lineWidthEm(line) <= longest)
}
/** Whole characters are taken off the end until the note fits with its breaks. */
const clipNote = (value: string) => {
  if (value.length <= maxNoteLength / 2) return value
  const chars = [...value]
  while (chars.length && noteLines(chars.join('')).join('\n').length > maxNoteLength) chars.pop()
  return chars.join('')
}
/**
 * Where the note being typed will stand: from the point pressed while it fits, then further left, then
 * on more lines and further up, so that no word runs off the page.
 */
const textLayout = computed(() => {
  const draft = textDraft.value
  if (!draft) return null
  const em = defaultAnnotationFontSize
  const lines = noteLines(draft.value)
  const width = Math.max(0, ...lines.map(line => lineWidthEm(line.trimEnd())))
  const height = Math.max(1, lines.length) * annotationLineHeight * em * surfaceWidth.value / surfaceHeight.value
  const x = Math.max(Math.min(textInset, draft.x), Math.min(draft.x, 1 - textInset - width * em))
  const y = Math.max(0, Math.min(draft.y, 1 - height))
  const buttons = (touchScreen ? 50 : 42) / (surfaceHeight.value * zoom.value)
  return { x, y, lines, width: Math.min(Math.max(5, width + 1), Math.max(5, (1 - x) / em - .2)), above: y + height + buttons > draft.bottom }
})
const draftActionsRef = ref<HTMLElement | null>(null)
/** The part of the shell that neither the zoom controls nor the pager cover, in screen pixels. */
const clearArea = () => {
  const shell = shellRef.value!, rect = shell.getBoundingClientRect(), margin = 8
  const controls = shell.querySelector<HTMLElement>('.viewport-controls')
  const pager = props.imageCount > 1 ? parseFloat(getComputedStyle(shell).paddingBottom) || 0 : 0
  const top = rect.top + (controls ? controls.offsetTop + controls.offsetHeight : 0) + margin
  return { left: rect.left + margin, right: rect.left + shell.clientWidth - margin, top, bottom: Math.max(top + 60, rect.top + shell.clientHeight - Math.max(margin, pager)) }
}
/** How far a span has to move to lie within another; its start wins when it is longer. */
const shiftInto = (start: number, end: number, from: number, to: number) => start < from ? from - start : end > to ? Math.max(from - start, to - end) : 0
/**
 * On an enlarged page a long note runs out of view. The page moves along with the caret, as a text field would scroll,
 * and the two buttons stay in view wherever the note begins.
 */
const followCaret = () => {
  const draft = textDraft.value, layout = textLayout.value, input = textInputRef.value, actions = draftActionsRef.value
  if (!draft || !layout || !input || !actions || !shellRef.value?.clientWidth) return
  const area = clearArea()
  // Where the page is heading: measured on screen it may still be on its way there.
  const pageBox = () => {
    const center = pictureCenter(shellRef.value!), width = surfaceWidth.value * view.scale, height = surfaceHeight.value * view.scale
    return { left: center.x + view.x - width / 2, top: center.y + view.y - height / 2, width, height }
  }
  const page = pageBox()
  let before = input.selectionEnd ?? draft.value.length, row = 0
  while (row < layout.lines.length - 1 && before > layout.lines[row].length) before -= layout.lines[row++].length
  const caret = page.left + (layout.x + lineWidthEm((layout.lines[row] ?? '').slice(0, before)) * defaultAnnotationFontSize) * page.width
  const lineHeight = annotationLineHeight * defaultAnnotationFontSize * page.width
  const line = page.top + layout.y * page.height + row * lineHeight
  // The last few words stay readable in front of the caret.
  const lead = Math.min((area.right - area.left) / 2, Math.min(4, lineWidthEm((layout.lines[row] ?? '').slice(0, before)) + .3) * defaultAnnotationFontSize * page.width)
  const dx = shiftInto(caret - lead, caret + 12, area.left, area.right), dy = shiftInto(line, line + lineHeight, area.top, area.bottom)
  if (view.scale > 1 && (dx || dy)) {
    view.x += dx
    view.y += dy
    draft.bottom -= dy / page.height
    commitView()
  }
  void nextTick(() => {
    const at = textLayout.value, box = pageBox(), unit = Number(textDraftStyle.value['--zoom'])
    if (!draftActionsRef.value || !at) return
    const left = box.left + at.x * box.width - 5 * unit, top = box.top + at.y * box.height
    const start = at.above ? top - 6 * unit - actions.offsetHeight : top + (input.offsetHeight + 3) * unit
    let dx = shiftInto(left, left + actions.offsetWidth, area.left, area.right)
    const dy = shiftInto(start, start + actions.offsetHeight, area.top, area.bottom)
    // On a low screen the pager sits in the corner, beside the page rather than below it.
    const pager = overlayRef.value?.querySelector('.image-navigation')?.getBoundingClientRect()
    if (pager && start + dy + actions.offsetHeight > pager.top && left + dx + actions.offsetWidth > pager.left && left + dx < pager.right) dx = pager.left - 8 - actions.offsetWidth - left
    actions.style.setProperty('--shift-x', String(dx))
    actions.style.setProperty('--shift-y', String(dy))
  })
}
// The field stops where the stored note does, so nothing typed disappears on adding it.
watch(() => textDraft.value?.value, value => {
  if (!textDraft.value || !value) return
  const kept = clipNote(value)
  if (kept !== value) textDraft.value.value = kept
})
watch(() => [textDraft.value?.id, textDraft.value?.value, zoom.value], () => { if (textDraft.value) followCaret() }, { flush: 'post' })
/** The browser scrolls clipped content to a caret it cannot see, and the controls would go with it. */
const resetScroll = () => { const shell = shellRef.value; if (shell) shell.scrollLeft = shell.scrollTop = 0 }
const beginText = (point: Point) => {
  commitText()
  // Keep the input and both actions in the visible part of the page, even when zoomed.
  const rect = canvasRef.value!.getBoundingClientRect()
  const shell = shellRef.value?.getBoundingClientRect()
  const right = Math.min(rect.width, shell ? shell.left + shell.width - rect.left : rect.width)
  const pagerHeight = props.imageCount > 1 ? parseFloat(globalThis.getComputedStyle?.(shellRef.value!).paddingBottom) || 0 : 0
  const bottom = Math.min(rect.height, shell ? shell.top + shell.height - rect.top - pagerHeight : rect.height)
  const font = draftFontSize.value * zoom.value
  const fieldWidth = Math.max(76, 5 * font + 8)
  const fieldHeight = 1.2 * font + 6
  const x = Math.max(0, Math.min(point.x, (right - fieldWidth) / rect.width))
  const y = Math.max(0, Math.min(point.y, (bottom - fieldHeight) / rect.height))
  textDraft.value = { id: newAnnotationId(), x, y, value: '', bottom: bottom / rect.height }
  // Focus as soon as the field renders, and once more after the pointer sequence in case the
  // press itself moved focus. Not tied to animation frames, which stop in background tabs.
  const focusDraft = () => { if (textInputRef.value && document.activeElement !== textInputRef.value) textInputRef.value.focus() }
  void nextTick(focusDraft)
  setTimeout(focusDraft)
}
const commitText = () => {
  const draft = textDraft.value
  if (!draft) return
  draft.value = clipNote(draft.value.trim())
  const { x, y, lines } = textLayout.value!
  textDraft.value = null
  const value = lines.join('\n')
  if (!value) return
  marks.value.push({ id: draft.id, batchId: batchId.value, type: 'text', color: color.value, width: 0, x, y, text: value, fontSize: defaultAnnotationFontSize, createdAt: new Date().toISOString() })
  const saved = commit()
  redraw()
  return saved
}
const cancelText = () => { textDraft.value = null }
const handleTextEnter = (event: KeyboardEvent) => {
  // Enter also confirms a Chinese IME candidate; only a plain Enter adds the mark.
  if (event.isComposing || event.keyCode === 229) return
  event.preventDefault()
  commitText()
}

const activateTool = (value: Tool) => {
  commitText()
  styleOpen.value = false
  tool.value = value
  activePointers.clear()
  pendingTap = null
  const wasGesturing = panning.value || pinching.value
  panning.value = false
  pinching.value = false
  if (wasGesturing) commitView()
  selectionTransform.value = null
  if (value !== 'select') selectedMarkId.value = null
  redraw()
}

const cloneMarks = (value: readonly AnnotationMark[]): AnnotationMark[] => value.map(mark => ({
  ...mark,
  points: mark.points?.map(point => ({ ...point })),
}))
let generation = 0
const load = async (paging = false) => {
  const ticket = ++generation
  // A pen still on the glass when the editor closes never reports being lifted.
  penPointer = strokePointer = pendingTap = null
  if (!props.visible || !props.pageKey) return
  conflict.value = false
  confirmReload.value = false
  leaving.value = null
  saveError.value = ''
  saving.value = false
  pendingSave = false
  hasUnsavedChanges.value = false
  unanswered = false
  historyIndex.value = 0
  hasSavedOnce.value = false
  drawingMark.value = null
  loading.value = true
  loadError.value = false
  try {
    // A page opens for looking; paging on keeps the tool in hand.
    if (!paging) tool.value = 'pan'
    textDraft.value = null
    styleOpen.value = false
    image.value = null
    selectedMarkId.value = null
    selectionTransform.value = null
    batchId.value = newAnnotationId()
    resetViewport()
    const page = await props.loadPage()
    if (ticket !== generation) return
    marks.value = parseAnnotationDocument(page.documentJson).marks
    savedDocumentJson.value = serializeDocument()
    baseEditToken.value = page.editToken
    history.value = [cloneMarks(marks.value)]
    historyIndex.value = 0
    const blob = page.image
    if (imageObjectUrl.value) URL.revokeObjectURL(imageObjectUrl.value)
    imageObjectUrl.value = URL.createObjectURL(blob)
    const loaded = new Image()
    loaded.src = imageObjectUrl.value
    await loaded.decode()
    if (ticket !== generation) return
    image.value = loaded
    // Fit once the zoom controls are back, since a wide picture is fitted below them.
    loading.value = false
    await nextTick()
    if (ticket === generation) resizeCanvas()
  } catch {
    if (ticket !== generation) return
    loadError.value = true
  } finally { if (ticket === generation) loading.value = false }
}

// Room above the picture: the shell inset, or the zoom controls' strip when the picture is wide.
const shellInset = 12
const shellPaddingTop = ref(shellInset)
const resizeCanvas = () => {
  const canvas = canvasRef.value
  const source = image.value
  const shell = shellRef.value
  if (!canvas || !source || !shell) return
  // The shell's bottom padding keeps the picture clear of the picture pager. A picture wide
  // enough to reach under the zoom controls is also fitted below them.
  const style = getComputedStyle(shell)
  const maxWidth = Math.max(1, shell.clientWidth - parseFloat(style.paddingLeft) - parseFloat(style.paddingRight))
  // With hardly any room left (the page enlarged to 400%) the picture runs under the pager and is moved by hand, not shrunk to a dot.
  const heightBelow = (top: number) => Math.max(240, shell.clientHeight - top - parseFloat(style.paddingBottom))
  let fitScale = Math.min(maxWidth / source.naturalWidth, heightBelow(shellInset) / source.naturalHeight, 1)
  let top = shellInset
  const controls = shell.querySelector<HTMLElement>('.viewport-controls')
  if (controls) {
    const clearWidth = shell.clientWidth - 2 * (shell.clientWidth - controls.offsetLeft + 8)
    if (source.naturalWidth * fitScale > clearWidth) {
      top = controls.offsetTop + controls.offsetHeight + 8
      fitScale = Math.min(maxWidth / source.naturalWidth, heightBelow(top) / source.naturalHeight, 1)
    }
  }
  shellPaddingTop.value = top
  surfaceWidth.value = Math.max(1, Math.round(source.naturalWidth * fitScale))
  surfaceHeight.value = Math.max(1, Math.round(source.naturalHeight * fitScale))
  const pixelRatio = Math.min(2, window.devicePixelRatio || 1)
  canvas.width = Math.max(1, Math.round(surfaceWidth.value * pixelRatio))
  canvas.height = Math.max(1, Math.round(surfaceHeight.value * pixelRatio))
  redraw()
}

const render = (canvas: HTMLCanvasElement, source?: HTMLImageElement) => {
  const ctx = canvas.getContext('2d')!
  ctx.clearRect(0, 0, canvas.width, canvas.height)
  if (source) ctx.drawImage(source, 0, 0, canvas.width, canvas.height)
  for (const mark of marks.value) drawMark(ctx, mark, canvas.width, canvas.height, mark.id === selectedMarkId.value)
  if (drawingMark.value) drawMark(ctx, drawingMark.value, canvas.width, canvas.height, false)
}

// Selection chrome is drawn on the canvas, which cannot read the skin's brand colour by itself.
const brandColor = () => (overlayRef.value && globalThis.getComputedStyle?.(overlayRef.value).getPropertyValue('--color-brand').trim()) || '#3f5b79'
const selectionHandleFill = '#fbf8f0'
const drawMark = (ctx: CanvasRenderingContext2D, mark: AnnotationMark, width: number, height: number, selected: boolean) => {
  const pixelRatio = width / Math.max(1, surfaceWidth.value)
  drawAnnotationMark(ctx, mark, width, height, {
    minimumLineWidth: props.exam ? 2 * pixelRatio : 0,
  })
  if (!selected) return

  ctx.save()
  const box = selectionBounds(mark)
  const selectionColor = brandColor()
  ctx.strokeStyle = selectionColor; ctx.lineWidth = 2 * pixelRatio; ctx.setLineDash([6 * pixelRatio, 4 * pixelRatio])
  ctx.strokeRect(box.x * width, box.y * height, box.w * width, box.h * height)
  ctx.setLineDash([])
  const handleSize = 9 * pixelRatio
  ctx.fillStyle = selectionHandleFill
  ctx.strokeStyle = selectionColor
  for (const corner of Object.values(handlePoints(box))) {
    ctx.fillRect(corner.x * width - handleSize / 2, corner.y * height - handleSize / 2, handleSize, handleSize)
    ctx.strokeRect(corner.x * width - handleSize / 2, corner.y * height - handleSize / 2, handleSize, handleSize)
  }
  ctx.restore()
}

const normalizedPoint = (event: PointerEvent): Point => {
  const rect = canvasRef.value!.getBoundingClientRect()
  return { x: (event.clientX - rect.left) / rect.width, y: (event.clientY - rect.top) / rect.height }
}
// Zoom scales the picture around its own untransformed centre. The shell pads the top and
// bottom unequally (zoom controls, pager), so that is not the shell's centre.
const pictureCenter = (shell: HTMLElement) => {
  const rect = shell.getBoundingClientRect()
  const surface = surfaceRef.value
  return surface?.offsetWidth
    ? { x: rect.left + surface.offsetLeft + surface.offsetWidth / 2, y: rect.top + surface.offsetTop + surface.offsetHeight / 2 }
    : { x: rect.left + rect.width / 2, y: rect.top + rect.height / 2 }
}
const pointerPair = () => [...activePointers.values()].slice(0, 2)
const pairDistance = ([first, second]: Point[]) => Math.hypot(second.x - first.x, second.y - first.y)
const pairCenter = ([first, second]: Point[]) => ({ x: (first.x + second.x) / 2, y: (first.y + second.y) / 2 })
const beginPinch = () => {
  const shell = shellRef.value
  const pair = pointerPair()
  if (!shell || pair.length < 2) return
  shellCenter = pictureCenter(shell)
  const center = pairCenter(pair)
  pinchStart.value = {
    distance: Math.max(1, pairDistance(pair)),
    centerX: center.x - shellCenter.x,
    centerY: center.y - shellCenter.y,
    zoom: view.scale,
    translateX: view.x,
    translateY: view.y,
  }
  panning.value = false
  pinching.value = true
}
/** The pointer that is at work: a hand resting on the glass must not join in while a pen or another finger draws. */
let strokePointer: number | null = null
let penPointer: number | null = null
const pointerDown = (event: PointerEvent) => {
  if (penPointer !== null && event.pointerType !== 'pen') return
  // A tap outside the open style panel only closes it.
  if (styleOpen.value || dismissedBy === event) { styleOpen.value = false; dismissedBy = undefined; return }
  if (!ready.value) return
  if (event.pointerType === 'mouse' && event.button !== 0) return
  // The pen takes over from a hand that was already resting on the glass, whatever that hand had begun.
  if (event.pointerType === 'pen') {
    activePointers.clear()
    cancelStroke()
    if (pinching.value || panning.value) { pinching.value = panning.value = false; commitView() }
  }
  const touch = event.pointerType === 'touch'
  if (touch && tool.value !== 'pan') {
    activePointers.set(event.pointerId, { x: event.clientX, y: event.clientY })
    // Two fingers zoom whatever the tool is, and what the first one began is taken back.
    if (activePointers.size >= 2) {
      shellRef.value?.setPointerCapture(event.pointerId)
      cancelStroke()
      beginPinch()
      return
    }
  }
  if (tool.value !== 'pan' && event.target !== canvasRef.value) return
  shellRef.value?.setPointerCapture(event.pointerId)
  if (event.pointerType === 'pen') penPointer = event.pointerId
  if (tool.value === 'pan') {
    activePointers.set(event.pointerId, { x: event.clientX, y: event.clientY })
    if (activePointers.size >= 2) beginPinch()
    else {
      panning.value = true
      panStart.value = { x: event.clientX, y: event.clientY, translateX: view.x, translateY: view.y }
    }
    return
  }
  const point = normalizedPoint(event)
  if (tool.value === 'select') {
    const selectedMark = marks.value.find(mark => mark.id === selectedMarkId.value)
    const handle = selectedMark ? resizeHandleAt(point, selectedMark) : null
    const hit = handle ? selectedMark : hitTest(point)
    selectedMarkId.value = hit?.id ?? null
    selectionTransform.value = hit ? {
      pointerId: event.pointerId,
      markId: hit.id,
      mode: handle ? 'resize' : 'move',
      start: point,
      original: cloneMarks([hit])[0],
      changed: false,
      handle: handle ?? undefined,
      anchor: handle ? oppositeCorner(bounds(hit), handle) : undefined,
    } : null
    redraw()
    return
  }
  if (tool.value === 'pen') {
    strokePointer = event.pointerId
    drawingMark.value = {
      id: newAnnotationId(),
      batchId: batchId.value,
      createdAt: new Date().toISOString(),
      type: 'pen',
      color: color.value,
      width: strokeWidth(),
      points: [point],
    }
  } else if (touch) {
    pendingTap = { pointerId: event.pointerId, point }
  } else {
    event.preventDefault?.()
    placeMark(point)
  }
  redraw()
}
const placeMark = (point: Point) => {
  if (tool.value === 'text') { beginText(point); return }
  if (tool.value !== 'check') return
  // Near an edge the whole check stays on the page.
  marks.value.push(moveMark({ id: newAnnotationId(), batchId: batchId.value, type: 'check', color: color.value, width: strokeWidth(), x: point.x, y: point.y, size: .07, createdAt: new Date().toISOString() }, 0, 0))
  commit()
}
const cancelStroke = () => {
  pendingTap = null
  drawingMark.value = null
  const transform = selectionTransform.value
  selectionTransform.value = null
  if (transform) marks.value = marks.value.map(mark => mark.id === transform.markId ? transform.original : mark)
  redraw()
}
const pointerMove = (event: PointerEvent) => {
  if (penPointer !== null && event.pointerId !== penPointer) return
  if (activePointers.has(event.pointerId)) {
    activePointers.set(event.pointerId, { x: event.clientX, y: event.clientY })
  }
  if (pinching.value && activePointers.size >= 2) {
    const pair = pointerPair()
    const center = pairCenter(pair)
    const nextZoom = Math.min(maxZoom, Math.max(minZoom, pinchStart.value.zoom * pairDistance(pair) / pinchStart.value.distance))
    const currentCenterX = center.x - shellCenter.x
    const currentCenterY = center.y - shellCenter.y
    const imagePointX = (pinchStart.value.centerX - pinchStart.value.translateX) / pinchStart.value.zoom
    const imagePointY = (pinchStart.value.centerY - pinchStart.value.translateY) / pinchStart.value.zoom
    view.scale = nextZoom
    view.x = currentCenterX - imagePointX * nextZoom
    view.y = currentCenterY - imagePointY * nextZoom
    surfaceTransform.schedule(view)
    return
  }
  if (tool.value === 'pan' && panning.value) {
    view.x = panStart.value.translateX + event.clientX - panStart.value.x
    view.y = panStart.value.translateY + event.clientY - panStart.value.y
    surfaceTransform.schedule(view)
    return
  }
  const transform = selectionTransform.value
  if (tool.value === 'select' && transform?.pointerId === event.pointerId) {
    const point = normalizedPoint(event)
    const index = marks.value.findIndex(mark => mark.id === transform.markId)
    if (index < 0) return
    const nextMark = transform.mode === 'move'
      ? moveMark(transform.original, point.x - transform.start.x, point.y - transform.start.y)
      : resizeMark(transform, point)
    marks.value[index] = nextMark
    transform.changed = transform.changed || Math.hypot(point.x - transform.start.x, point.y - transform.start.y) > .00001
    redraw()
    return
  }
  if (!drawingMark.value?.points || event.pointerId !== strokePointer) return
  // Pointer capture keeps reporting moves beyond the paper. Persist only page coordinates.
  const { x, y } = normalizedPoint(event)
  drawingMark.value.points.push({ x: Math.max(0, Math.min(1, x)), y: Math.max(0, Math.min(1, y)) })
  redraw()
}
const pointerUp = (event: PointerEvent) => {
  if (penPointer !== null && event.pointerId !== penPointer) { activePointers.delete(event.pointerId); return }
  penPointer = null
  if (tool.value === 'pan') {
    activePointers.delete(event.pointerId)
    if (activePointers.size >= 2) beginPinch()
    else if (activePointers.size === 1) {
      const remaining = [...activePointers.values()][0]
      pinching.value = false
      panning.value = true
      panStart.value = { x: remaining.x, y: remaining.y, translateX: view.x, translateY: view.y }
    } else {
      panning.value = false
      pinching.value = false
      commitView()
    }
    const shell = shellRef.value
    if (shell?.hasPointerCapture(event.pointerId)) shell.releasePointerCapture(event.pointerId)
    return
  }
  activePointers.delete(event.pointerId)
  if (pinching.value) {
    // The finger left behind neither draws nor pans.
    if (activePointers.size < 2) { pinching.value = false; commitView() }
    return
  }
  if (pendingTap?.pointerId === event.pointerId) {
    const { point } = pendingTap
    pendingTap = null
    if (event.type !== 'pointercancel') { placeMark(point); redraw() }
    return
  }
  if (tool.value === 'select' && selectionTransform.value?.pointerId === event.pointerId) {
    const transform = selectionTransform.value
    selectionTransform.value = null
    if (event.type === 'pointercancel') {
      const index = marks.value.findIndex(mark => mark.id === transform.markId)
      if (index >= 0) marks.value[index] = transform.original
    } else if (transform.changed) commit(true)
    redraw()
    const shell = shellRef.value
    if (shell?.hasPointerCapture(event.pointerId)) shell.releasePointerCapture(event.pointerId)
    return
  }
  if (drawingMark.value && event.pointerId === strokePointer) {
    // A tap without a stroke draws nothing, so there is nothing to save or undo either.
    const drawn = (drawingMark.value.points?.length ?? 0) > 1
    if (drawn) marks.value.push(drawingMark.value)
    drawingMark.value = null
    if (drawn) void commit()
    redraw()
  }
  const shell = shellRef.value
  if (shell?.hasPointerCapture(event.pointerId)) shell.releasePointerCapture(event.pointerId)
}
// An inline failure notice changes the available height without a window resize.
watch(() => conflict.value || !!saveError.value && saveStatus.value === 'failed', resizeCanvas, { flush: 'post' })
const redraw = () => { if (canvasRef.value) render(canvasRef.value) }
const commit = (preserveSelection = false) => {
  history.value = history.value.slice(0, historyIndex.value + 1)
  history.value.push(cloneMarks(marks.value)); historyIndex.value++
  hasUnsavedChanges.value = true
  if (!preserveSelection) selectedMarkId.value = null
  return save()
}
const undo = () => {
  if (!ready.value || historyIndex.value <= 0) return
  historyIndex.value--
  marks.value = cloneMarks(history.value[historyIndex.value])
  // A save in flight, or one that was never answered, may have replaced the state we just restored.
  hasUnsavedChanges.value = saving.value || unanswered || serializeDocument() !== savedDocumentJson.value
  selectedMarkId.value = null
  redraw()
  if (hasUnsavedChanges.value) void save()
}
const removeSelected = () => revertSelectedMark()
const revertSelectedMark = () => {
  if (!selectedMarkId.value) return
  marks.value = marks.value.filter(mark => mark.id !== selectedMarkId.value)
  commit(); redraw()
}

const setZoom = (value: number, anchorX = 0, anchorY = 0) => {
  const nextZoom = Math.min(maxZoom, Math.max(minZoom, value))
  if (nextZoom === view.scale) return
  const ratio = nextZoom / view.scale
  view.x = anchorX - (anchorX - view.x) * ratio
  view.y = anchorY - (anchorY - view.y) * ratio
  view.scale = nextZoom
  commitView()
}
const zoomIn = () => setZoom(view.scale + zoomStep)
const zoomOut = () => setZoom(view.scale - zoomStep)
const resetViewport = () => {
  view.x = 0
  view.y = 0
  view.scale = 1
  panning.value = false
  pinching.value = false
  activePointers.clear()
  commitView()
}
const handleWheel = (event: WheelEvent) => {
  const shell = shellRef.value
  if (!shell || loading.value) return
  const center = pictureCenter(shell)
  const anchorX = event.clientX - center.x
  const anchorY = event.clientY - center.y
  setZoom(view.scale * wheelZoomFactor(event), anchorX, anchorY)
}

const bounds = (mark: AnnotationMark): MarkBounds => {
  if (mark.type === 'pen' && mark.points?.length) {
    const xs = mark.points.map(p => p.x), ys = mark.points.map(p => p.y)
    return { x: Math.min(...xs), y: Math.min(...ys), w: Math.max(.01, Math.max(...xs) - Math.min(...xs)), h: Math.max(.01, Math.max(...ys) - Math.min(...ys)) }
  }
  // Mark sizes are fractions of the image width, but y coordinates use its height.
  const width = canvasRef.value?.width || surfaceWidth.value
  const height = canvasRef.value?.height || surfaceHeight.value
  if (mark.type === 'check') {
    const size = mark.size ?? .07
    const vertical = size * width / height
    return { x: (mark.x ?? 0) - size * .45, y: (mark.y ?? 0) - vertical * .45, w: size, h: vertical * .83 }
  }
  const size = (mark.fontSize ?? defaultAnnotationFontSize) * width
  const ctx = canvasRef.value?.getContext('2d')
  const lines = annotationTextLines(mark.text)
  let textWidth = Math.max(1, ...lines.map(line => line.length)) * size
  if (ctx) {
    ctx.save()
    ctx.font = annotationFont(size)
    textWidth = Math.max(...lines.map(line => ctx.measureText(line).width))
    ctx.restore()
  }
  return { x: mark.x ?? 0, y: mark.y ?? 0, w: textWidth / width, h: (1 + (lines.length - 1) * annotationLineHeight) * size / height }
}
const hitTest = (point: Point) => [...marks.value].reverse().find(mark => { const b = bounds(mark), pad = .025; return point.x >= b.x-pad && point.x <= b.x+b.w+pad && point.y >= b.y-pad && point.y <= b.y+b.h+pad })

const selectionBounds = (mark: AnnotationMark): MarkBounds => {
  const box = bounds(mark)
  const padX = 6 / Math.max(1, surfaceWidth.value)
  const padY = 6 / Math.max(1, surfaceHeight.value)
  // The canvas ends at the page, so the frame stops where its corner handles still show whole.
  const x = Math.max(padX, box.x - padX), y = Math.max(padY, box.y - padY)
  return { x, y, w: Math.max(0, Math.min(1 - padX, box.x + box.w + padX) - x), h: Math.max(0, Math.min(1 - padY, box.y + box.h + padY) - y) }
}
const handlePoints = (box: MarkBounds): Record<ResizeHandle, Point> => ({
  nw: { x: box.x, y: box.y },
  ne: { x: box.x + box.w, y: box.y },
  se: { x: box.x + box.w, y: box.y + box.h },
  sw: { x: box.x, y: box.y + box.h },
})
const resizeHandleAt = (point: Point, mark: AnnotationMark): ResizeHandle | null => {
  const hitRadiusX = 16 / Math.max(1, surfaceWidth.value)
  const hitRadiusY = 16 / Math.max(1, surfaceHeight.value)
  for (const [handle, corner] of Object.entries(handlePoints(selectionBounds(mark))) as [ResizeHandle, Point][]) {
    if (Math.abs(point.x - corner.x) <= hitRadiusX && Math.abs(point.y - corner.y) <= hitRadiusY) return handle
  }
  return null
}
const cornerPoint = (box: MarkBounds, handle: ResizeHandle): Point => handlePoints(box)[handle]
const oppositeCorner = (box: MarkBounds, handle: ResizeHandle): Point => cornerPoint(box, ({ nw: 'se', ne: 'sw', se: 'nw', sw: 'ne' } satisfies Record<ResizeHandle, ResizeHandle>)[handle])
const moveMark = (mark: AnnotationMark, requestedX: number, requestedY: number): AnnotationMark => {
  const box = bounds(mark)
  const deltaX = Math.min(Math.max(requestedX, -box.x), 1 - box.x - box.w)
  const deltaY = Math.min(Math.max(requestedY, -box.y), 1 - box.y - box.h)
  const moved = cloneMarks([mark])[0]
  if (moved.points) moved.points = moved.points.map(point => ({ x: point.x + deltaX, y: point.y + deltaY }))
  if (moved.x != null) moved.x += deltaX
  if (moved.y != null) moved.y += deltaY
  return moved
}
const maxScaleInsideImage = (box: MarkBounds, anchor: Point, handle: ResizeHandle) => {
  const corner = cornerPoint(box, handle)
  const deltaX = corner.x - anchor.x
  const deltaY = corner.y - anchor.y
  const limitX = deltaX > 0 ? (1 - anchor.x) / deltaX : (0 - anchor.x) / deltaX
  const limitY = deltaY > 0 ? (1 - anchor.y) / deltaY : (0 - anchor.y) / deltaY
  return Math.max(.1, Math.min(10, limitX, limitY))
}
const resizeMark = (transform: SelectionTransform, point: Point): AnnotationMark => {
  const handle = transform.handle!
  const anchor = transform.anchor!
  const startVector = { x: transform.start.x - anchor.x, y: transform.start.y - anchor.y }
  const currentVector = { x: point.x - anchor.x, y: point.y - anchor.y }
  const denominator = startVector.x ** 2 + startVector.y ** 2
  const requestedScale = denominator > 0
    ? (currentVector.x * startVector.x + currentVector.y * startVector.y) / denominator
    : 1
  const originalBounds = bounds(transform.original)
  const minimumScale = Math.max(.1, .012 / Math.max(originalBounds.w, originalBounds.h))
  const scale = Math.min(maxScaleInsideImage(originalBounds, anchor, handle), Math.max(minimumScale, requestedScale))
  const resized = cloneMarks([transform.original])[0]
  const scalePoint = (value: Point): Point => ({ x: anchor.x + (value.x - anchor.x) * scale, y: anchor.y + (value.y - anchor.y) * scale })
  if (resized.points) resized.points = resized.points.map(scalePoint)
  if (resized.x != null && resized.y != null) {
    const position = scalePoint({ x: resized.x, y: resized.y })
    resized.x = position.x
    resized.y = position.y
  }
  resized.width *= scale
  if (resized.type === 'check') resized.size = (resized.size ?? .07) * scale
  if (resized.type === 'text') resized.fontSize = (resized.fontSize ?? defaultAnnotationFontSize) * scale
  return resized
}

let pendingSave = false
const save = async () => {
  if (!hasUnsavedChanges.value || conflict.value) return
  if (saving.value) { pendingSave = true; return }
  const ticket = generation
  saving.value = true
  try {
    await nextTick()
    await new Promise<void>(resolve => requestAnimationFrame(() => resolve()))
    if (ticket !== generation) return
    const documentJson = serializeDocument()
    const token = await props.savePage(documentJson, baseEditToken.value)
    if (ticket !== generation) return
    baseEditToken.value = token
    savedDocumentJson.value = documentJson
    unanswered = false
    // A mark may have been added while the request was in flight; only report a
    // clean state when the canvas still matches the acknowledged document.
    hasUnsavedChanges.value = serializeDocument() !== documentJson
    saveError.value = ''
    leaving.value = null
    hasSavedOnce.value = true
  } catch (error) {
    if (ticket !== generation) return
    if (error instanceof Error && error.name === 'AnnotationConflict') {
      styleOpen.value = false
      conflict.value = true
    }
    else {
      const refused = error instanceof Error && error.name === 'Error'
      unanswered ||= !refused
      // The browser's own words for a dropped or timed-out request are not for teachers.
      saveError.value = (error instanceof Error && (refused || error.name === 'AnnotationUnanswered') && error.message) || '没连上服务器，批注没保存'
    }
  } finally {
    if (ticket === generation) {
      saving.value = false
      const retryPending = pendingSave && hasUnsavedChanges.value
      pendingSave = false
      if (retryPending) void save()
    }
  }
}
const saveSettled = () => new Promise<void>(resolve => {
  const stop = watch(saving, busy => { if (!busy) { stop(); resolve() } }, { flush: 'sync' })
})
// Commit an open draft, wait for a write on its way or retry a previously failed one once. New edits
// while waiting must not be discarded by the original navigation request.
const waitingFor = shallowRef<{ page?: number } | null>(null)
/** The save has taken long enough to offer leaving without its answer. */
const slowSave = ref(false)
const leaveAfterDraft = async (target: { page?: number }) => {
  if (waitingFor.value || drawingMark.value || selectionTransform.value?.changed) return false
  // The notice above the page is the way out of a conflict.
  if (conflict.value) { confirmReload.value ||= target.page === undefined; return false }
  const ticket = generation
  waitingFor.value = target
  slowSave.value = false
  const timer = setTimeout(() => { slowSave.value = true }, 4000)
  try {
    const drafted = commitText()
    if (!saving.value) await (drafted ?? save())
    while (saving.value && ticket === generation) await saveSettled()
  } finally { clearTimeout(timer); if (waitingFor.value === target) waitingFor.value = null }
  if (ticket !== generation || textDraft.value || conflict.value) return false
  if (hasUnsavedChanges.value) { if (saveError.value) leaving.value = target; return false }
  return true
}
const pageAt = (offset: number) => (props.imageIndex + offset + props.imageCount) % props.imageCount
const navigateBy = async (offset: number) => {
  if (props.imageCount <= 1) return
  const page = pageAt(offset)
  if (await leaveAfterDraft({ page })) emit('navigate', page)
}
const requestClose = async () => {
  if (await leaveAfterDraft({})) emit('close')
}
useBackClose(toRef(props, 'visible'), () => {
  const notes = overlayRef.value?.querySelector<HTMLDialogElement>('dialog[open]')
  if (notes) notes.close()
  else void requestClose()
})
const discardAndLeave = () => {
  const target = leaving.value ?? waitingFor.value
  if (!target || (saving.value && !slowSave.value)) return
  // An answer still on its way belongs to a page that was left.
  generation++
  saving.value = pendingSave = false
  leaving.value = waitingFor.value = null
  hasUnsavedChanges.value = false
  emit('abandon', serializeDocument())
  if (target.page === undefined) emit('close')
  else emit('navigate', target.page)
}

// Runs in the capture phase, so presses on controls that stop propagation still close the panel.
let dismissedBy: PointerEvent | undefined
const handleOverlayPointerDown = (event: PointerEvent) => {
  if (!styleOpen.value || styleRef.value?.contains(event.target as Node)) return
  styleOpen.value = false
  // Only this press is swallowed: the canvas handler runs within the same dispatch.
  dismissedBy = event
}

// Keyboard shortcuts for desktop grading. Letters pick tools, as listed in each tool's tooltip.
const shortcutTools: Record<string, Tool> = { h: 'pan', v: 'select', p: 'pen', c: 'check', t: 'text' }
const isTypingTarget = (target: EventTarget | null) => {
  const element = target as HTMLElement | null
  return !!element && (element.tagName === 'INPUT' || element.tagName === 'TEXTAREA' || element.isContentEditable)
}
// Tab stays inside the editor while it covers the page.
const trapFocus = (event: KeyboardEvent) => {
  const root = overlayRef.value
  if (!root) return
  const controls = Array.from(root.querySelectorAll<HTMLElement>('button:enabled, input:enabled, textarea:enabled'))
    .filter(element => element.getClientRects().length)
  if (!controls.length) return
  const index = controls.indexOf(document.activeElement as HTMLElement)
  if (index < 0 || (event.shiftKey ? index === 0 : index === controls.length - 1)) {
    event.preventDefault()
    controls[event.shiftKey ? controls.length - 1 : 0].focus()
  }
}
/** The arrows move the choice, as in any radio group; Tab goes on to the custom colour. */
const handleSwatchKey = (event: KeyboardEvent) => {
  const swatches = Array.from((event.currentTarget as HTMLElement).querySelectorAll<HTMLElement>('[role="radio"]')), at = swatches.indexOf(event.target as HTMLElement)
  const step = event.key === 'ArrowRight' || event.key === 'ArrowDown' ? 1 : event.key === 'ArrowLeft' || event.key === 'ArrowUp' ? -1 : 0
  if (at < 0 || !step) return
  event.preventDefault()
  const next = (at + step + swatches.length) % swatches.length
  color.value = colorOptions[next].value
  swatches[next].focus()
}
// Listens in the capture phase: the review drawer underneath closes on Escape and traps Tab
// from `document`, so the editor handles those keys first and keeps them from the drawer.
const handleKeydown = (event: KeyboardEvent) => {
  if (!props.visible || overlayRef.value?.querySelector('dialog[open]')) return
  if (event.key === 'Escape' || event.key === 'Tab') event.stopPropagation()
  if (event.isComposing || event.keyCode === 229) return
  if (event.key === 'Tab') { trapFocus(event); return }
  if (styleOpen.value && event.target && styleRef.value?.contains(event.target as Node) &&
      (event.key === 'ArrowLeft' || event.key === 'ArrowRight')) return
  if (event.key === 'Escape') {
    event.preventDefault()
    if (confirmReload.value) confirmReload.value = false
    else if (styleOpen.value) { styleOpen.value = false; styleRef.value?.querySelector<HTMLElement>('.style-button')?.focus() }
    else if (textDraft.value) cancelText()
    else if (selectedMarkId.value) { selectedMarkId.value = null; redraw() }
    else void requestClose()
    return
  }
  if (isTypingTarget(event.target) || drawingMark.value || selectionTransform.value?.changed) return
  const key = event.key.toLowerCase()
  if ((event.metaKey || event.ctrlKey) && !event.altKey && !event.shiftKey && key === 'z') {
    event.preventDefault()
    event.stopPropagation()
    undo()
    return
  }
  if (event.metaKey || event.ctrlKey || event.altKey) return
  // Arrows also leave a picture that failed to load; the other keys need a loaded picture.
  if ((key === 'arrowleft' || key === 'arrowright') && props.imageCount > 1) void navigateBy(key === 'arrowleft' ? -1 : 1)
  else if (!ready.value) return
  else if (shortcutTools[key]) activateTool(shortcutTools[key])
  else if ((key === 'delete' || key === 'backspace') && selectedMarkId.value) removeSelected()
  else if (key === '+' || key === '=') zoomIn()
  else if (key === '-') zoomOut()
  else if (key === '0') resetViewport()
  else return
  event.preventDefault()
  event.stopPropagation()
}

// Move focus into the editor while it is open so shortcuts and screen readers start there,
// and hand it back to the thumbnail that opened it afterwards.
let returnFocus: HTMLElement | null = null
const restoreFocus = () => {
  returnFocus?.focus?.({ preventScroll: true })
  returnFocus = null
}
watch(() => props.visible, async visible => {
  if (visible) {
    returnFocus = (globalThis.document?.activeElement as HTMLElement | null) ?? null
    await nextTick()
    overlayRef.value?.focus({ preventScroll: true })
  } else {
    textDraft.value = null
    styleOpen.value = false
    restoreFocus()
  }
}, { immediate: true })

watch(() => [props.visible, props.pageKey], (_, previous) => load(!!previous?.[0]), { immediate: true })
window.addEventListener('resize', resizeCanvas)
window.addEventListener('keydown', handleKeydown, true)
onBeforeUnmount(() => {
  generation++
  restoreFocus()
  window.removeEventListener('resize', resizeCanvas)
  window.removeEventListener('keydown', handleKeydown, true)
  if (imageObjectUrl.value) URL.revokeObjectURL(imageObjectUrl.value)
})
</script>

<style scoped>
/* A dark lightbox shared in tone with ImagePreview, so a picture looks the same whether it is
   viewed or graded. Active tools take the Teacher brand. */
.editor-overlay {
  --editor-inline-padding: 16px;
  --viewport-controls-padding: 3px;
  --editor-bg: #121313;
  --bar: #1a1b1b;
  --control: rgb(39 40 40 / 96%);
  --control-hover: #353636;
  --rim: inset 0 0 0 1px rgb(255 255 255 / 12%);
  --text: #f4f2ed;
  --text-muted: #a4a7a4;
  --tool-size: 36px;
  position: fixed;
  inset: 0;
  z-index: 160;
  display: flex;
  flex-direction: column;
  background: var(--editor-bg);
  color: var(--text);
  outline: none;
}
.editor-header,
.toolbar {
  display: flex;
  align-items: center;
  gap: 10px;
  padding: 7px var(--editor-inline-padding);
  background: var(--bar);
  border-bottom: 1px solid rgb(255 255 255 / 7%);
}
.editor-header { justify-content: space-between; flex-wrap: wrap; padding-block: 6px; }
.tool-group { display: flex; align-items: center; gap: 2px; flex: none; }
.header-actions { gap: 12px; min-width: 0; }
.segment { padding: 3px; border-radius: 12px; background: var(--control); box-shadow: var(--rim); }

.icon-button,
.viewport-button,
.navigation-button,
.draft-button {
  display: inline-flex;
  align-items: center;
  justify-content: center;
  flex: none;
  padding: 0;
  border: 0;
  color: inherit;
  background: transparent;
  cursor: pointer;
  transition: background-color .16s var(--ease-out-quart), color .16s var(--ease-out-quart), opacity .16s var(--ease-out-quart), transform .16s var(--ease-out-quart);
}
.icon-button,
.viewport-button { width: var(--tool-size); height: var(--tool-size); border-radius: 9px; }
.icon-button svg,
.viewport-button svg,
.navigation-button svg,
.draft-button svg,
.style-caret,
.editor-load-error-mark svg { width: 20px; height: 20px; fill: none; stroke: currentColor; stroke-width: 1.8; stroke-linecap: round; stroke-linejoin: round; }
.text-tool { font: 600 18px/1 var(--font-display); }
.icon-button.active {
  color: #fff;
  background: var(--color-brand-light);
  box-shadow: inset 0 0 0 1px rgb(255 255 255 / 22%), 0 6px 16px -8px color-mix(in srgb, var(--color-brand-lighter) 80%, transparent);
}
.icon-button:active:not(:disabled),
.viewport-button:active:not(:disabled),
.navigation-button:active:not(:disabled) { transform: scale(.94); }
.icon-button:disabled,
.viewport-button:disabled,
.navigation-button:disabled,
.style-button:disabled { opacity: .32; cursor: not-allowed; }
@media (hover: hover) {
  .icon-button:hover:not(:disabled):not(.active),
  .viewport-button:hover:not(:disabled),
  .navigation-button:hover:not(:disabled),
  .style-button:hover:not(:disabled) { background: var(--control-hover); }
}
.editor-overlay button:focus-visible,
.swatch.custom:focus-within { outline: 2px solid var(--text); outline-offset: 1px; }
.close { --dialog-close-color: var(--text); }

.save-status { display: inline-flex; align-items: center; gap: 7px; min-width: 0; color: var(--text-muted); font-size: 12.5px; white-space: nowrap; }
.save-dot { width: 7px; height: 7px; flex: none; border-radius: 50%; background: currentColor; opacity: .55; }
.save-status.saved { color: #a9cdb6; }
.save-status.saved .save-dot { opacity: 1; background: #6fb08a; }
.save-status.saving { color: var(--text); }
.save-status.failed { color: #f0b3a3; }
.save-status.failed .save-dot { opacity: 1; background: #e07a62; }
.save-retry { height: 30px; padding: 0 12px; border: 0; border-radius: var(--radius-full); color: var(--text); background: var(--control); box-shadow: var(--rim); font: inherit; font-size: 12.5px; cursor: pointer; }
.button-spinner { width: 12px; height: 12px; flex: none; border: 2px solid rgb(255 255 255 / 25%); border-top-color: var(--text); border-radius: 50%; animation: annotationSpin .7s linear infinite; }

.toolbar { position: relative; z-index: 4; }
.style-control { position: relative; flex: none; }
.style-button { display: inline-flex; align-items: center; gap: 2px; height: calc(var(--tool-size) + 6px); padding: 0 6px 0 3px; border: 0; color: var(--text-muted); cursor: pointer; transition: background-color .16s var(--ease-out-quart); }
.style-swatch { width: var(--tool-size); height: var(--tool-size); display: grid; place-items: center; }
.style-swatch::before { content: ''; width: var(--dot); height: var(--dot); border-radius: 50%; background: var(--swatch); box-shadow: 0 0 0 2px var(--bar), 0 0 0 3px rgb(255 255 255 / 30%); }
.style-caret { width: 16px; height: 16px; transition: transform .2s var(--ease-out-quart); }
.style-button[aria-expanded='true'] .style-caret { transform: rotate(180deg); }
.style-panel {
  position: absolute;
  top: calc(100% + 8px);
  left: 0;
  width: 236px;
  display: grid;
  gap: 8px;
  padding: 14px;
  border-radius: var(--radius-md);
  background: #232424;
  box-shadow: var(--rim), 0 24px 48px -16px rgb(0 0 0 / 60%);
  animation: stylePanelIn .18s var(--ease-out-quart);
}
.style-label { display: flex; justify-content: space-between; margin: 0; color: var(--text-muted); font-size: 12px; }
.style-label span { color: var(--text); font-variant-numeric: tabular-nums; }
.swatches { display: flex; gap: 8px; margin-bottom: 4px; }
.swatch { position: relative; width: 34px; height: 34px; flex: none; padding: 0; border: 0; border-radius: 50%; background: var(--swatch); box-shadow: inset 0 0 0 1px rgb(255 255 255 / 30%); cursor: pointer; transition: transform .16s var(--ease-out-quart); }
.swatch[aria-checked='true'],
.swatch.custom.checked { box-shadow: 0 0 0 2px #232424, 0 0 0 4px var(--text); }
.swatch:active { transform: scale(.92); }
.swatch.custom { overflow: hidden; background: conic-gradient(#e0533d, #e0b13d, #5bb36a, #3d8be0, #9b5de0, #e0533d); }
.swatch.custom.checked { background: var(--swatch); }
.swatch.custom input { position: absolute; inset: 0; width: 100%; height: 100%; opacity: 0; cursor: pointer; }
.width-range { width: 100%; margin: 0; accent-color: var(--swatch); cursor: pointer; }
.width-preview { width: 100%; height: 36px; fill: none; stroke-linecap: round; border-radius: var(--radius-sm); background: var(--paper-high); }
.tool-hint { flex: 1 1 auto; min-width: 0; margin: 0; overflow: hidden; color: var(--text-muted); font-size: 12.5px; text-align: center; text-overflow: ellipsis; white-space: nowrap; }

.editor-main { position: relative; flex: 1; min-height: 0; display: flex; }
/* Clears the zoom controls at the top right. */
.editor-notice { position: absolute; top: 10px; left: 50%; z-index: 3; display: flex; flex-wrap: wrap; align-items: center; gap: 8px; width: max-content; max-width: min(620px, calc(100% - 320px)); box-sizing: border-box; min-height: 42px; padding: 5px 6px 5px 14px; border-radius: 12px; color: #fef3c7; background: #78350f; box-shadow: inset 0 0 0 1px rgb(254 243 199 / 22%), 0 12px 32px -12px rgb(0 0 0 / 70%); font-size: 13.5px; line-height: 1.5; transform: translateX(-50%); }
/* A save normally lands before this shows. */
.editor-notice.waiting { color: var(--text); background: var(--control-hover); animation: noticeIn .2s .6s both; }
@keyframes noticeIn { from { opacity: 0; } }
.editor-notice span { margin-right: 6px; padding-block: 4px; }
.editor-notice button { min-height: 32px; padding: 0 14px; border: 1px solid rgb(254 243 199 / 50%); border-radius: var(--radius-full); color: inherit; background: transparent; font: inherit; font-size: 13px; cursor: pointer; }
.editor-notice button.is-main { border-color: transparent; color: #78350f; background: #fef3c7; font-weight: 600; }
.editor-load-error { flex: 1; min-height: 0; display: flex; flex-direction: column; align-items: center; justify-content: center; gap: 8px; padding: 24px 24px 70px; text-align: center; }
.editor-load-error-mark { width: 52px; height: 52px; display: grid; place-items: center; margin-bottom: 6px; border-radius: 50%; color: #f0b3a3; background: rgb(224 122 98 / 12%); box-shadow: inset 0 0 0 1px rgb(224 122 98 / 35%); }
.editor-load-error-mark svg { width: 24px; height: 24px; }
.editor-load-error h2 { margin: 0; font-family: var(--font-display); font-size: 20px; font-weight: 500; letter-spacing: .04em; color: var(--text); }
.editor-load-error p { max-width: 320px; margin: 0; color: var(--text-muted); font-size: 13px; line-height: 1.7; }
.editor-load-error-actions { display: flex; gap: 8px; margin-top: 10px; }
.editor-load-error-actions button { min-width: 88px; height: 40px; padding: 0 18px; border: 0; border-radius: var(--radius-full); color: #fff; background: var(--color-brand-light); font: inherit; font-size: 13px; cursor: pointer; transition: filter .16s var(--ease-out-quart); }
.editor-load-error-actions button.secondary { color: var(--text); background: var(--control); box-shadow: var(--rim); }
.editor-load-error-actions button:hover { filter: brightness(1.12); }

/* Top padding clears the zoom controls, bottom padding the picture pager. */
.canvas-shell { position: relative; min-width: 0; min-height: 0; flex: 1; display: flex; align-items: center; justify-content: center; overflow: hidden; overflow: clip; padding: 12px 12px 16px; touch-action: none; }
.canvas-shell.has-pager { padding-bottom: 70px; }
.viewport-controls { position: absolute; top: 10px; right: calc(var(--editor-inline-padding) - var(--viewport-controls-padding)); z-index: 3; display: flex; gap: 2px; padding: var(--viewport-controls-padding); border-radius: 12px; background: var(--control); box-shadow: var(--rim); }
.canvas-hint { position: absolute; top: 10px; left: var(--editor-inline-padding); z-index: 3; display: none; max-width: calc(100% - 2 * var(--editor-inline-padding) - 3 * var(--tool-size) - 20px); margin: 0; padding: 0 12px; border-radius: var(--radius-full); color: var(--text); background: var(--control); box-shadow: var(--rim); font-size: 12px; line-height: calc(var(--tool-size) + 6px); white-space: nowrap; overflow: hidden; text-overflow: ellipsis; pointer-events: none; }
.image-navigation { position: absolute; bottom: 14px; left: 50%; z-index: 3; display: flex; align-items: center; gap: 4px; padding: 4px; border-radius: var(--radius-full); background: var(--control); box-shadow: var(--rim), 0 12px 32px -12px rgb(0 0 0 / 60%); transform: translateX(-50%); }
.navigation-button { width: 40px; height: 40px; border-radius: 50%; }
.navigation-counter { min-width: 76px; color: var(--text); font-size: 13px; font-variant-numeric: tabular-nums; text-align: center; white-space: nowrap; }

.image-surface { position: relative; flex: none; transform-origin: center; box-shadow: 0 0 0 1px rgb(255 255 255 / 6%), 0 24px 60px -18px rgb(0 0 0 / 70%); will-change: transform; }
.image-surface img { display: block; width: 100%; height: 100%; object-fit: contain; user-select: none; -webkit-user-drag: none; image-rendering: auto; }
.image-surface canvas { position: absolute; inset: 0; width: 100%; height: 100%; touch-action: none; cursor: crosshair; }
.image-surface.tool-pan canvas { cursor: grab; }
.image-surface.dragging canvas { cursor: grabbing; }
.image-surface.tool-select canvas { cursor: default; }
.image-surface.tool-text canvas { cursor: text; }
.image-surface.transforming canvas { cursor: move; }

/* In-place text entry: typed at the size and colour the saved mark will have. */
.text-draft { position: absolute; z-index: 2; display: flex; flex-direction: column; align-items: flex-start; transform-origin: left top; }
.text-draft-input {
  box-sizing: content-box;
  resize: none;
  overflow: hidden;
  white-space: pre-wrap;
  margin: -3px 0 0 -5px;
  padding: 2px 4px;
  border: 0;
  border-radius: 4px;
  outline: 1.5px dashed currentColor;
  outline-offset: 0;
  color: inherit;
  background: rgb(255 255 255 / 82%);
  font: 600 1em/1.25 sans-serif;
  font-size: 1em !important;
}
.text-draft-input::placeholder { color: inherit; opacity: .45; }
.text-draft-actions { display: flex; gap: 4px; margin: 6px 0 0 -5px; transform: translate(calc(var(--shift-x, 0) * 1px / var(--zoom)), calc(var(--shift-y, 0) * 1px / var(--zoom))) scale(calc(1 / var(--zoom))); transform-origin: left top; }
.text-draft-actions.above { position: absolute; bottom: calc(100% + 6px); transform-origin: left bottom; }
.draft-button { width: 32px; height: 32px; border-radius: 50%; color: var(--text); background: var(--control); box-shadow: var(--rim), 0 6px 16px -6px rgb(0 0 0 / 50%); }
.draft-button svg { width: 16px; height: 16px; stroke-width: 2.2; }
.draft-button.confirm { color: #fff; background: var(--color-brand-light); }
.draft-button:disabled { opacity: .45; cursor: not-allowed; }

.loading-preview { position: relative; width: 100%; height: 100%; display: flex; align-items: center; justify-content: center; overflow: hidden; }
.loading-preview img { max-width: 100%; max-height: 100%; object-fit: contain; filter: blur(4px) brightness(.62); }
.loading-mask { position: absolute; inset: 0; display: flex; flex-direction: column; align-items: center; justify-content: center; gap: 12px; color: var(--text); font-size: 13px; pointer-events: none; }
.loading-spinner { width: 32px; height: 32px; border: 2.5px solid rgb(255 255 255 / 20%); border-top-color: var(--text); border-radius: 50%; animation: annotationSpin .8s var(--ease-in-out-quart) infinite; }
@keyframes annotationSpin { to { transform: rotate(360deg); } }
@keyframes stylePanelIn { from { opacity: 0; transform: translateY(-4px); } }

@media (max-width: 760px) {
  .editor-overlay { --editor-inline-padding: 10px; --tool-size: 34px; }
  .editor-header, .toolbar { gap: 8px; padding-block: 6px; }
  .header-actions { gap: 10px; }
  /* The toolbar copy keeps its room and stays readable to screen readers; the canvas copy shows. */
  .tool-hint { color: transparent; }
  .canvas-hint { display: block; }
  .canvas-shell { padding-inline: 8px; }
}
@media (max-width: 380px) {
  .editor-overlay { --editor-inline-padding: 6px; --tool-size: 32px; }
  .editor-header, .toolbar { gap: 6px; }
  .header-actions { gap: 8px; }
  .save-status { font-size: 12px; }
  /* 重试 and the notice already say it; the words would push 关闭 to a second line. */
  .save-status.failed:has(+ .save-retry) { gap: 0; font-size: 0; }
  .style-panel { width: 214px; padding: 12px; }
  .swatches { gap: 6px; }
  .swatch { width: 31px; height: 31px; }
}
/* Beside a narrow picture the message takes a line of its own, so its buttons stay together. */
@media (max-width: 1000px) { .editor-notice:has(button) span { flex: 1 0 100%; margin: 0; padding-bottom: 0; } .editor-notice:has(button) { padding: 6px 10px 10px 14px; } }
/* The zoom controls and the tool's hint share the top line on a phone; a notice goes under them. */
@media (max-width: 760px) {
  .editor-notice { top: calc(var(--tool-size) + 24px); max-width: calc(100% - 20px); }
}
/* Fingers: 40px tools with room between them. */
@media (pointer: coarse) {
  .editor-overlay { --tool-size: 40px; }
  .history-tools { --tool-size: 36px; }
  .history-tools .icon-button,
  .save-retry,
  .swatch { position: relative; }
  .history-tools .icon-button::after,
  .save-retry::after,
  .swatch::after { content: ''; position: absolute; inset: -5px 0; }
  .swatch::after { inset: -5px -4px; }
  .swatch.custom { overflow: visible; }
  .swatch.custom input { inset: -5px -4px; width: auto; height: auto; }
  .draft-button { width: 40px; height: 40px; }
  .width-range { height: 40px; margin-block: -8px; }
  .editor-notice button { min-height: 40px; }
}
/* A phone on its side has width to spare and no height: one bar, and the pager beside the picture. */
@media (max-height: 480px) and (min-width: 700px) {
  .editor-overlay { display: grid; grid-template: auto minmax(0, 1fr) / auto minmax(0, 1fr); }
  .editor-header { grid-area: 1 / 2; flex-wrap: nowrap; }
  .toolbar { grid-area: 1 / 1; padding-right: 0; }
  .toolbar .tool-hint { display: none; }
  .editor-main { grid-area: 2 / 1 / auto / span 2; }
  .canvas-shell.has-pager { padding-bottom: 12px; }
  .image-navigation { left: auto; right: var(--editor-inline-padding); transform: none; }
  .canvas-hint { display: block; }
  .editor-notice.editor-notice:has(button) { padding: 5px 6px 5px 14px; }
  .editor-notice.editor-notice:has(button) span { flex: 0 1 auto; margin-right: 6px; }
}
@media (prefers-reduced-motion: reduce) {
  .style-panel { animation: none; }
  .style-caret, .icon-button, .viewport-button, .navigation-button, .swatch { transition: none; }
}
</style>
