<template>
  <Teleport to="body">
    <div v-if="visible" class="editor-overlay">
      <header class="editor-header">
        <div class="tool-group header-actions" role="group" aria-label="批改操作">
          <div class="tool-group history-tools">
            <button class="icon-button" :disabled="historyIndex <= 0" title="撤销" aria-label="撤销" @click="undo">
              <svg viewBox="0 0 24 24" aria-hidden="true"><path d="M9 7 4 12l5 5M5 12h8a6 6 0 0 1 6 6" /></svg>
            </button>
            <button class="icon-button" :disabled="!selectedMarkId" title="删除所选批注" aria-label="删除所选批注" @click="removeSelected">
              <svg viewBox="0 0 24 24" aria-hidden="true"><path d="M4 7h16M9 7V4h6v3m3 0-1 13H7L6 7m4 4v5m4-5v5" /></svg>
            </button>
          </div>
          <span class="toolbar-divider" />
          <span class="save-status" :class="saveStatus" role="status" aria-live="polite">
            <span v-if="saving" class="button-spinner" aria-hidden="true" />
            {{ saveStatusLabel }}
          </span>
        </div>
        <CloseButton variant="quiet" class="close" :disabled="saving" title="关闭" aria-label="关闭" @click="requestClose" />
      </header>

      <div v-if="conflict" class="conflict" role="alert">
        此页已在别处修改，本地修改未保存。
        <button type="button" @click="reloadLatest">放弃本地修改并重新加载</button>
      </div>
      <div class="toolbar" role="toolbar" aria-label="批改工具">
        <div class="tool-group mode-tools">
          <button class="icon-button" :class="{ active: tool === 'pan' }" :aria-pressed="tool === 'pan'" title="拖动" aria-label="拖动" @click="activateTool('pan')">
            <svg viewBox="0 0 24 24" aria-hidden="true"><path d="M8 11V6.5a1.5 1.5 0 0 1 3 0V11m0 0V5.5a1.5 1.5 0 0 1 3 0V11m0 0V7a1.5 1.5 0 0 1 3 0v6m0-2a1.5 1.5 0 0 1 3 0v3.5c0 4.1-2.8 6.5-6.5 6.5H12c-2.2 0-3.6-.8-5-2.4l-3-3.5a1.6 1.6 0 0 1 2.3-2.2L8 14.5V11Z" /></svg>
          </button>
          <button class="icon-button" :class="{ active: tool === 'select' }" :aria-pressed="tool === 'select'" title="选择批注" aria-label="选择批注" @click="activateTool('select')">
            <svg viewBox="0 0 24 24" aria-hidden="true"><path d="m5 3 14 9-6.2 1.2L10 19 5 3Z" /></svg>
          </button>
        </div>
        <span class="toolbar-divider" />
        <div class="tool-group annotation-tools">
          <div class="tool-group brush-tools" role="group" aria-label="批注样式">
            <label class="color-control" title="批注颜色">
              <input v-model="color" type="color" aria-label="批注颜色" />
            </label>
            <label class="width-control" title="画笔粗细">
              <input v-model.number="lineWidth" type="range" min="2" max="16" aria-label="画笔粗细" />
            </label>
          </div>
          <div class="tool-group mark-tools" role="group" aria-label="批注工具">
            <button class="icon-button" :class="{ active: tool === 'pen' }" :aria-pressed="tool === 'pen'" title="画笔" aria-label="画笔" @click="activateTool('pen')">
              <svg viewBox="0 0 24 24" aria-hidden="true"><path d="m4 20 4.3-1 10.9-10.9a2.1 2.1 0 0 0-3-3L5.3 16 4 20Zm10.8-13.5 3 3" /></svg>
            </button>
            <button class="icon-button" :class="{ active: tool === 'check' }" :aria-pressed="tool === 'check'" title="打勾" aria-label="打勾" @click="activateTool('check')">
              <svg viewBox="0 0 24 24" aria-hidden="true"><path d="m4 13 5 5L20 6" /></svg>
            </button>
            <button class="icon-button text-tool" :class="{ active: tool === 'text' }" :aria-pressed="tool === 'text'" title="文字" aria-label="文字" @click="activateTool('text')">T</button>
          </div>
        </div>
      </div>

      <main class="editor-main">
        <div v-if="loadError" class="editor-load-error" role="alert">
          <span class="editor-load-error-mark">!</span>
          <h2>原图加载失败</h2>
          <p>暂时无法读取原图或批注，请重试或关闭批改界面。</p>
          <div class="editor-load-error-actions">
            <button type="button" @click="load">重试</button>
            <button type="button" class="secondary" @click="requestClose">关闭</button>
          </div>
        </div>
        <div
          v-else
          ref="shellRef"
          class="canvas-shell"
          @wheel.prevent="handleWheel"
          @pointerdown="pointerDown"
          @pointermove="pointerMove"
          @pointerup="pointerUp"
          @pointercancel="pointerUp"
        >
          <div v-if="loading" class="loading-preview">
            <img v-if="thumbnailUrl" :src="thumbnailUrl" alt="页面缩略图" />
            <div class="loading-mask">
              <span class="loading-spinner" />
              <span>正在加载原图…</span>
            </div>
          </div>
          <div v-if="!loading" class="viewport-controls" role="group" aria-label="图片缩放" @pointerdown.stop @pointermove.stop @pointerup.stop>
            <button class="viewport-button" :disabled="zoom <= minZoom" title="缩小" aria-label="缩小" @click="zoomOut">
              <svg viewBox="0 0 24 24" aria-hidden="true"><circle cx="10.5" cy="10.5" r="6.5" /><path d="M15.5 15.5 21 21M7.5 10.5h6" /></svg>
            </button>
            <button class="viewport-button" :disabled="zoom >= maxZoom" title="放大" aria-label="放大" @click="zoomIn">
              <svg viewBox="0 0 24 24" aria-hidden="true"><circle cx="10.5" cy="10.5" r="6.5" /><path d="M15.5 15.5 21 21M7.5 10.5h6m-3-3v6" /></svg>
            </button>
            <button class="viewport-button" title="回到初始大小" aria-label="回到初始大小" @click="resetViewport">
              <svg viewBox="0 0 24 24" aria-hidden="true"><path d="M4 10V5h5M5 7a8 8 0 1 1-1 8" /></svg>
            </button>
          </div>
          <div v-if="imageCount > 1" class="image-navigation" role="group" aria-label="切换图片" @pointerdown.stop @pointermove.stop @pointerup.stop>
            <button class="navigation-button" :disabled="loading || saving" title="上一张" aria-label="上一张" @click="navigateBy(-1)">
              <svg viewBox="0 0 24 24" aria-hidden="true"><path d="m15 18-6-6 6-6" /></svg>
            </button>
            <span class="navigation-counter">{{ imageIndex + 1 }} / {{ imageCount }}</span>
            <button class="navigation-button" :disabled="loading || saving" title="下一张" aria-label="下一张" @click="navigateBy(1)">
              <svg viewBox="0 0 24 24" aria-hidden="true"><path d="m9 18 6-6-6-6" /></svg>
            </button>
          </div>
          <div
            v-show="!loading"
            ref="surfaceRef"
            class="image-surface"
            :class="{ panning: tool === 'pan', dragging: panning || pinching, selecting: tool === 'select', transforming: !!selectionTransform }"
            :style="surfaceStyle"
          >
            <img v-if="imageObjectUrl" :src="imageObjectUrl" alt="页面原图" draggable="false" />
            <canvas ref="canvasRef" />
          </div>
        </div>
      </main>
    </div>
  </Teleport>
</template>

<script setup lang="ts">
import CloseButton from '@shared/components/common/CloseButton.vue'
import { computed, nextTick, onBeforeUnmount, ref, watch } from 'vue'
import { useToast } from '@shared/composables/useToast'
import { useFrameTransform, type ViewTransform } from '@shared/composables/useFrameTransform'
import {
  drawAnnotationMark,
  newAnnotationId,
  parseAnnotationDocument,
  type AnnotationDocument,
  type AnnotationMark,
  type AnnotationPoint as Point,
} from '@shared/utils/homeworkAnnotation'

type Tool = 'select' | 'pen' | 'check' | 'text' | 'pan'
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
  scaleText?: boolean
  thumbnailUrl?: string
  loadPage: () => Promise<{ image: Blob; documentJson?: string; editToken?: string }>
  savePage: (documentJson: string, baseEditToken?: string) => Promise<string>
  imageIndex: number
  imageCount: number
}>()
const emit = defineEmits<{
  close: []
  navigate: [index: number]
}>()
const conflict = ref(false)
const { showToast } = useToast()
const canvasRef = ref<HTMLCanvasElement | null>(null)
const shellRef = ref<HTMLElement | null>(null)
const surfaceRef = ref<HTMLElement | null>(null)
const image = ref<HTMLImageElement | null>(null)
const imageObjectUrl = ref<string | null>(null)
const loading = ref(false)
const loadError = ref(false)
const saving = ref(false)
const tool = ref<Tool>('pan')
const color = ref('#dc2626')
const lineWidth = ref(5)
const marks = ref<AnnotationMark[]>([])
const selectedMarkId = ref<string | null>(null)
const drawingMark = ref<AnnotationMark | null>(null)
const history = ref<AnnotationMark[][]>([[]])
const historyIndex = ref(0)
const batchId = ref(newAnnotationId())
const baseEditToken = ref<string | undefined>()
const savedDocumentJson = ref('')
const hasUnsavedChanges = ref(false)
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

const activateTool = (value: Tool) => {
  tool.value = value
  activePointers.clear()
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
const reloadLatest = () => {
  if (window.confirm('放弃本页未保存的修改，读取最新批注？')) void load()
}
const load = async () => {
  const ticket = ++generation
  if (!props.visible || !props.pageKey) return
  conflict.value = false
  hasUnsavedChanges.value = false
  historyIndex.value = 0
  hasSavedOnce.value = false
  drawingMark.value = null
  loading.value = true
  loadError.value = false
  try {
    tool.value = 'pan'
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
    await nextTick()
    resizeCanvas()
  } catch {
    if (ticket !== generation) return
    loadError.value = true
    showToast('原图或批注加载失败，请重试', 'warning')
  } finally { if (ticket === generation) loading.value = false }
}

const resizeCanvas = () => {
  const canvas = canvasRef.value
  const source = image.value
  const shell = shellRef.value
  if (!canvas || !source || !shell) return
  const maxWidth = Math.max(1, shell.clientWidth - 24)
  const maxHeight = Math.max(1, shell.clientHeight - 24)
  const fitScale = Math.min(maxWidth / source.naturalWidth, maxHeight / source.naturalHeight, 1)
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

const drawMark = (ctx: CanvasRenderingContext2D, mark: AnnotationMark, width: number, height: number, selected: boolean) => {
  const pixelRatio = width / Math.max(1, surfaceWidth.value)
  drawAnnotationMark(ctx, mark, width, height, {
    minimumLineWidth: 2 * pixelRatio,
    minimumFontSize: props.scaleText ? 0 : 14 * pixelRatio,
  })
  if (!selected) return

  ctx.save()
  const box = selectionBounds(mark)
  ctx.strokeStyle = '#2563eb'; ctx.lineWidth = 2 * pixelRatio; ctx.setLineDash([6 * pixelRatio, 4 * pixelRatio])
  ctx.strokeRect(box.x * width, box.y * height, box.w * width, box.h * height)
  ctx.setLineDash([])
  const handleSize = 9 * pixelRatio
  ctx.fillStyle = '#f8fafc'
  ctx.strokeStyle = '#2563eb'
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
const pointerPair = () => [...activePointers.values()].slice(0, 2)
const pairDistance = ([first, second]: Point[]) => Math.hypot(second.x - first.x, second.y - first.y)
const pairCenter = ([first, second]: Point[]) => ({ x: (first.x + second.x) / 2, y: (first.y + second.y) / 2 })
const beginPinch = () => {
  const shell = shellRef.value
  const pair = pointerPair()
  if (!shell || pair.length < 2) return
  const rect = shell.getBoundingClientRect()
  shellCenter = { x: rect.left + rect.width / 2, y: rect.top + rect.height / 2 }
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
const pointerDown = (event: PointerEvent) => {
  if (loading.value) return
  if (event.pointerType === 'mouse' && event.button !== 0) return
  if (tool.value !== 'pan' && event.target !== canvasRef.value) return
  shellRef.value?.setPointerCapture(event.pointerId)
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
    drawingMark.value = {
      id: newAnnotationId(),
      batchId: batchId.value,
      createdAt: new Date().toISOString(),
      type: 'pen',
      color: color.value,
      width: lineWidth.value / Math.max(1, surfaceWidth.value),
      points: [point],
    }
  } else if (tool.value === 'check') {
    marks.value.push({ id: newAnnotationId(), batchId: batchId.value, type: 'check', color: color.value, width: lineWidth.value / Math.max(1, surfaceWidth.value), x: point.x, y: point.y, size: .07, createdAt: new Date().toISOString() }); commit()
  } else {
    const value = window.prompt('请输入批注文字')?.trim()
    if (value) { marks.value.push({ id: newAnnotationId(), batchId: batchId.value, type: 'text', color: color.value, width: 0, x: point.x, y: point.y, text: value.slice(0, 200), fontSize: .035, createdAt: new Date().toISOString() }); commit() }
  }
  redraw()
}
const pointerMove = (event: PointerEvent) => {
  if (tool.value === 'pan' && activePointers.has(event.pointerId)) {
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
  if (!drawingMark.value?.points) return
  // Pointer capture keeps reporting moves beyond the paper. Persist only page coordinates.
  const { x, y } = normalizedPoint(event)
  drawingMark.value.points.push({ x: Math.max(0, Math.min(1, x)), y: Math.max(0, Math.min(1, y)) })
  redraw()
}
const pointerUp = (event: PointerEvent) => {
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
  if (drawingMark.value) {
    if ((drawingMark.value.points?.length ?? 0) > 1) marks.value.push(drawingMark.value)
    drawingMark.value = null; commit(); redraw()
  }
  const shell = shellRef.value
  if (shell?.hasPointerCapture(event.pointerId)) shell.releasePointerCapture(event.pointerId)
}
const redraw = () => { if (canvasRef.value) render(canvasRef.value) }
const commit = (preserveSelection = false) => {
  history.value = history.value.slice(0, historyIndex.value + 1)
  history.value.push(cloneMarks(marks.value)); historyIndex.value++
  hasUnsavedChanges.value = true
  if (!preserveSelection) selectedMarkId.value = null
  void save()
}
const undo = () => {
  if (historyIndex.value <= 0) return
  historyIndex.value--
  marks.value = cloneMarks(history.value[historyIndex.value])
  // An in-flight save can still overwrite the state we just restored.
  hasUnsavedChanges.value = saving.value || serializeDocument() !== savedDocumentJson.value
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
  const rect = shell.getBoundingClientRect()
  const anchorX = event.clientX - rect.left - rect.width / 2
  const anchorY = event.clientY - rect.top - rect.height / 2
  setZoom(view.scale + (event.deltaY > 0 ? -zoomStep : zoomStep), anchorX, anchorY)
}

const bounds = (mark: AnnotationMark): MarkBounds => {
  if (mark.type === 'pen' && mark.points?.length) {
    const xs = mark.points.map(p => p.x), ys = mark.points.map(p => p.y)
    return { x: Math.min(...xs), y: Math.min(...ys), w: Math.max(.01, Math.max(...xs) - Math.min(...xs)), h: Math.max(.01, Math.max(...ys) - Math.min(...ys)) }
  }
  if (mark.type === 'check') { const size = mark.size ?? .07; return { x: (mark.x ?? 0) - size / 2, y: (mark.y ?? 0) - size / 2, w: size, h: size } }
  return { x: mark.x ?? 0, y: mark.y ?? 0, w: Math.min(.5, Math.max(.06, (mark.text?.length ?? 1) * .022)), h: mark.fontSize ?? .04 }
}
const hitTest = (point: Point) => [...marks.value].reverse().find(mark => { const b = bounds(mark), pad = .025; return point.x >= b.x-pad && point.x <= b.x+b.w+pad && point.y >= b.y-pad && point.y <= b.y+b.h+pad })

const selectionBounds = (mark: AnnotationMark): MarkBounds => {
  const box = bounds(mark)
  const padX = 6 / Math.max(1, surfaceWidth.value)
  const padY = 6 / Math.max(1, surfaceHeight.value)
  return { x: box.x - padX, y: box.y - padY, w: box.w + padX * 2, h: box.h + padY * 2 }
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
  if (resized.size != null) resized.size *= scale
  if (resized.fontSize != null) resized.fontSize *= scale
  return resized
}

let pendingSave = false
const save = async () => {
  if (!hasUnsavedChanges.value || conflict.value) return
  if (saving.value) { pendingSave = true; return }
  saving.value = true
  try {
    await nextTick()
    await new Promise<void>(resolve => requestAnimationFrame(() => resolve()))
    const documentJson = serializeDocument()
    baseEditToken.value = await props.savePage(documentJson, baseEditToken.value)
    savedDocumentJson.value = documentJson
    // A mark may have been added while the request was in flight; only report a
    // clean state when the canvas still matches the acknowledged document.
    hasUnsavedChanges.value = serializeDocument() !== documentJson
    hasSavedOnce.value = true
  } catch (error) {
    if (error instanceof Error && error.name === 'AnnotationConflict') conflict.value = true
    showToast(error instanceof Error ? error.message : '保存批注失败', 'warning')
  } finally {
    saving.value = false
    const retryPending = pendingSave && hasUnsavedChanges.value
    pendingSave = false
    if (retryPending) void save()
  }
}
// Leaving (or switching pictures) no longer asks whether to discard edits: if the
// last automatic save failed, it is retried once here and only proceeds on success.
const flushUnsavedChanges = async () => {
  if (!hasUnsavedChanges.value) return true
  await save()
  return !hasUnsavedChanges.value
}
const navigateBy = async (offset: number) => {
  if (loading.value || saving.value || props.imageCount <= 1 || !(await flushUnsavedChanges())) return
  emit('navigate', (props.imageIndex + offset + props.imageCount) % props.imageCount)
}
const requestClose = async () => {
  if (saving.value || !(await flushUnsavedChanges())) return
  emit('close')
}
watch(() => [props.visible, props.pageKey], load, { immediate: true })
window.addEventListener('resize', resizeCanvas)
onBeforeUnmount(() => { generation++; window.removeEventListener('resize', resizeCanvas); if (imageObjectUrl.value) URL.revokeObjectURL(imageObjectUrl.value) })
</script>

<style scoped>
.conflict { padding: 8px 12px; color: #fef3c7; background: #78350f; font-size: 14px; }
.conflict button { color: inherit; text-decoration: underline; border: none; background: transparent; cursor: pointer; }
.editor-overlay { --editor-inline-padding: 16px; --viewport-controls-padding: 6px; position: fixed; inset: 0; z-index: 160; display: flex; flex-direction: column; background: #0f172a; color: white; }
.editor-header, .toolbar { display: flex; align-items: center; padding: 10px var(--editor-inline-padding); background: #111827; border-bottom: 1px solid rgba(255,255,255,.12); }
.editor-header { justify-content: space-between; }
.toolbar { gap: 10px; flex-wrap: nowrap; overflow-x: auto; scrollbar-width: thin; }
.tool-group { display: flex; align-items: center; gap: 6px; flex: none; }
.header-actions { gap: 10px; }
.annotation-tools { min-width: 0; flex: 1 1 auto; }
.brush-tools { min-width: 0; flex: 1 1 auto; }
.mark-tools { flex: none; }
.toolbar-divider { width: 1px; height: 26px; flex: none; background: rgba(255,255,255,.14); }
.icon-button, .viewport-button { width: 38px; height: 38px; flex: none; display: inline-flex; align-items: center; justify-content: center; padding: 0; border: 1px solid rgba(255,255,255,.18); border-radius: var(--radius-sm); background: rgba(255,255,255,.08); color: white; cursor: pointer; transition: background 0.2s var(--ease-out-quart), opacity 0.2s var(--ease-out-quart), transform 0.2s var(--ease-out-quart); }
.icon-button:hover:not(:disabled), .viewport-button:hover:not(:disabled) { background: #334155; }.icon-button.active { border-color: #93c5fd; background: #2563eb; color: #fff; box-shadow: 0 0 0 2px rgba(96,165,250,.38); }.icon-button:active:not(:disabled), .viewport-button:active:not(:disabled) { transform: scale(.95); }.icon-button:disabled, .viewport-button:disabled { opacity: .35; cursor: not-allowed; }
.icon-button svg, .viewport-button svg, .navigation-button svg, .width-control svg { width: 20px; height: 20px; fill: none; stroke: currentColor; stroke-width: 2; stroke-linecap: round; stroke-linejoin: round; }
.text-tool { font: 600 19px/1 Inter, sans-serif; }.close { --dialog-close-color: white; }
.color-control { position: relative; width: 38px; height: 38px; flex: none; border: 1px solid rgba(255,255,255,.18); border-radius: var(--radius-sm); background: rgba(255,255,255,.08); overflow: hidden; cursor: pointer; }
.color-control input { position: absolute; inset: 3px; width: calc(100% - 6px); height: calc(100% - 6px); padding: 0; border: 0; border-radius: 6px; background: transparent; cursor: pointer; }
.color-control input::-webkit-color-swatch-wrapper { padding: 0; }.color-control input::-webkit-color-swatch { border: 0; border-radius: 5px; }.color-control input::-moz-color-swatch { border: 0; border-radius: 5px; }
.width-control { height: 38px; min-width: 80px; max-width: 320px; flex: 1 1 140px; display: flex; align-items: center; padding: 0 8px; border: 1px solid rgba(255,255,255,.18); border-radius: var(--radius-sm); background: rgba(255,255,255,.08); color: #cbd5e1; }.width-control input { min-width: 0; width: 100%; accent-color: #ef4444; cursor: pointer; }
.save-status { display: inline-flex; align-items: center; gap: 7px; flex: none; height: 38px; padding: 0 11px; border: 1px solid rgba(255,255,255,.18); border-radius: var(--radius-sm); background: rgba(255,255,255,.08); color: #94a3b8; font-size: 12px; white-space: nowrap; }
.save-status.saving { color: #e2e8f0; }
.save-status.saved { color: #86efac; }
.save-status.failed { border-color: rgba(248,113,113,.55); background: rgba(248,113,113,.12); color: #fca5a5; }
.button-spinner { width: 18px; height: 18px; border: 2px solid rgba(255,255,255,.3); border-top-color: #fff; border-radius: 50%; animation: annotationSpin .7s linear infinite; }
.save-status .button-spinner { width: 13px; height: 13px; }
.editor-main { flex: 1; min-height: 0; display: flex; }
.editor-load-error { flex: 1; min-height: 0; display: flex; flex-direction: column; align-items: center; justify-content: center; gap: 8px; padding: 24px; text-align: center; background: radial-gradient(70% 70% at 50% 30%, rgba(255,255,255,.06), transparent 70%); }
.editor-load-error-mark { width: 42px; height: 42px; display: grid; place-items: center; margin-bottom: 4px; border: 1px solid rgba(248,113,113,.55); border-radius: 50%; color: #fca5a5; font-family: var(--font-mono); font-size: 20px; }
.editor-load-error h2 { margin: 0; font-family: var(--font-display); font-size: 22px; font-weight: 500; letter-spacing: .04em; color: #f8fafc; }
.editor-load-error p { max-width: 360px; margin: 0; color: #94a3b8; font-size: 12px; line-height: 1.7; }
.editor-load-error-actions { display: flex; gap: 8px; margin-top: 8px; }
.editor-load-error-actions button { padding: 9px 15px; border: 1px solid #2563eb; border-radius: var(--radius-sm); background: #2563eb; color: #fff; font-size: 12px; cursor: pointer; }
.editor-load-error-actions button.secondary { border-color: rgba(255,255,255,.2); background: rgba(255,255,255,.08); color: #e2e8f0; }
.editor-load-error-actions button:hover { filter: brightness(1.08); }
.canvas-shell { position: relative; min-width: 0; min-height: 0; flex: 1; display: flex; align-items: center; justify-content: center; overflow: hidden; padding: 12px; touch-action: none; }
.viewport-controls { position: absolute; top: 12px; right: calc(var(--editor-inline-padding) - var(--viewport-controls-padding) - 1px); z-index: 3; display: flex; gap: 6px; padding: var(--viewport-controls-padding); border: 1px solid rgba(255,255,255,.12); border-radius: var(--radius-md); background: rgba(15,23,42,.68); box-shadow: var(--shadow-elevated); }
.viewport-button { width: 38px; height: 38px; border-color: transparent; background: rgba(255,255,255,.08); }
.image-navigation { position: absolute; bottom: 16px; left: 50%; z-index: 3; display: flex; align-items: center; gap: 10px; padding: 7px 12px; border: 1px solid rgba(255,255,255,.12); border-radius: var(--radius-full); background: rgba(15,23,42,.72); box-shadow: var(--shadow-elevated); transform: translateX(-50%); }
.navigation-button { width: 34px; height: 34px; display: inline-flex; align-items: center; justify-content: center; padding: 0; border: 0; border-radius: 50%; background: rgba(255,255,255,.1); color: white; cursor: pointer; }.navigation-button:hover:not(:disabled) { background: rgba(255,255,255,.22); }.navigation-button:disabled { opacity: .35; cursor: not-allowed; }.navigation-counter { min-width: 44px; color: #e2e8f0; font-size: 12px; font-variant-numeric: tabular-nums; text-align: center; }
.image-surface { position: relative; flex: none; transform-origin: center; box-shadow: 0 12px 40px rgba(0,0,0,.45); will-change: transform; }
.image-surface img { display: block; width: 100%; height: 100%; object-fit: contain; user-select: none; -webkit-user-drag: none; image-rendering: auto; }
.image-surface canvas { position: absolute; inset: 0; width: 100%; height: 100%; touch-action: none; cursor: crosshair; }
.image-surface.panning canvas { cursor: grab; }.image-surface.dragging canvas { cursor: grabbing; }
.image-surface.selecting canvas { cursor: default; }.image-surface.transforming canvas { cursor: move; }
.loading-preview { position: relative; width: 100%; height: 100%; display: flex; align-items: center; justify-content: center; overflow: hidden; }
.loading-preview img { max-width: 100%; max-height: 100%; object-fit: contain; filter: blur(3px) brightness(.68); box-shadow: 0 12px 40px rgba(0,0,0,.45); }
.loading-mask { position: absolute; inset: 0; display: flex; flex-direction: column; align-items: center; justify-content: center; gap: 10px; color: #e2e8f0; font-size: 13px; background: rgba(15,23,42,.18); pointer-events: none; }
.loading-spinner { width: 36px; height: 36px; border: 3px solid rgba(255,255,255,.2); border-top-color: rgba(255,255,255,.9); border-radius: 50%; animation: annotationSpin .8s var(--ease-in-out-quart) infinite; }
@keyframes annotationSpin { to { transform: rotate(360deg); } }
@media (max-width: 760px) {
  .editor-overlay { --editor-inline-padding: 10px; --viewport-controls-padding: 4px; }
  .editor-header { padding-block: 8px; }.toolbar { padding-block: 8px; gap: 7px; }.tool-group { gap: 4px; }.header-actions { gap: 7px; }.toolbar-divider { height: 24px; }
  .icon-button { width: 36px; height: 36px; }.width-control { height: 36px; min-width: 72px; max-width: none; padding: 0 6px; }.color-control { width: 36px; height: 36px; }
  .save-status { height: 36px; padding: 0 9px; }
  .viewport-controls { top: 8px; gap: 4px; }.viewport-button { width: 36px; height: 36px; }
}
@media (max-width: 380px) {
  .editor-overlay { --editor-inline-padding: 4px; }
  .toolbar { gap: 5px; overflow-x: hidden; }
  .toolbar .tool-group, .history-tools { gap: 3px; }
  .header-actions { gap: 5px; }
  .toolbar .icon-button, .toolbar .color-control, .editor-header .icon-button { width: 34px; height: 34px; }
  .save-status { height: 34px; padding: 0 8px; font-size: 11px; }
  .toolbar .width-control { height: 34px; min-width: 64px; padding: 0 5px; }
}
</style>
