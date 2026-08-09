<template>
  <Teleport to="body">
    <div v-if="visible" class="editor-overlay">
      <header class="editor-header">
        <div>
          <strong>在线批改</strong>
          <span>原图始终保留 · 当前为第 {{ annotation?.currentRevisionNumber ?? 0 }} 版</span>
        </div>
        <button class="icon-button close" title="关闭" aria-label="关闭" @click="emit('close')">
          <svg viewBox="0 0 24 24" aria-hidden="true"><path d="M18 6 6 18M6 6l12 12" /></svg>
        </button>
      </header>

      <div class="toolbar" role="toolbar" aria-label="批改工具">
        <div class="tool-group mode-tools">
          <button class="icon-button" :class="{ active: tool === 'pan' }" title="拖动" aria-label="拖动" @click="activateTool('pan')">
            <svg viewBox="0 0 24 24" aria-hidden="true"><path d="M8 11V6.5a1.5 1.5 0 0 1 3 0V11m0 0V5.5a1.5 1.5 0 0 1 3 0V11m0 0V7a1.5 1.5 0 0 1 3 0v6m0-2a1.5 1.5 0 0 1 3 0v3.5c0 4.1-2.8 6.5-6.5 6.5H12c-2.2 0-3.6-.8-5-2.4l-3-3.5a1.6 1.6 0 0 1 2.3-2.2L8 14.5V11Z" /></svg>
          </button>
          <button class="icon-button" :class="{ active: tool === 'select' }" title="选择批注" aria-label="选择批注" @click="activateTool('select')">
            <svg viewBox="0 0 24 24" aria-hidden="true"><path d="m5 3 14 9-6.2 1.2L10 19 5 3Z" /></svg>
          </button>
        </div>
        <span class="toolbar-divider" />
        <div class="tool-group annotation-tools">
          <button class="icon-button" :class="{ active: tool === 'pen' }" title="画笔" aria-label="画笔" @click="activateTool('pen')">
            <svg viewBox="0 0 24 24" aria-hidden="true"><path d="m4 20 4.3-1 10.9-10.9a2.1 2.1 0 0 0-3-3L5.3 16 4 20Zm10.8-13.5 3 3" /></svg>
          </button>
          <button class="icon-button" :class="{ active: tool === 'check' }" title="打勾" aria-label="打勾" @click="activateTool('check')">
            <svg viewBox="0 0 24 24" aria-hidden="true"><path d="m4 13 5 5L20 6" /></svg>
          </button>
          <button class="icon-button text-tool" :class="{ active: tool === 'text' }" title="文字" aria-label="文字" @click="activateTool('text')">T</button>
          <label class="color-control" title="批注颜色">
            <input v-model="color" type="color" aria-label="批注颜色" />
          </label>
          <label class="width-control" title="画笔粗细">
            <svg viewBox="0 0 24 24" aria-hidden="true"><path d="M4 8h16M4 13h16M4 18h16" /></svg>
            <input v-model.number="lineWidth" type="range" min="2" max="16" aria-label="画笔粗细" />
          </label>
        </div>
        <span class="toolbar-divider" />
        <div class="tool-group action-tools">
          <button class="icon-button" :disabled="historyIndex <= 0" title="撤销" aria-label="撤销" @click="undo">
            <svg viewBox="0 0 24 24" aria-hidden="true"><path d="M9 7 4 12l5 5M5 12h8a6 6 0 0 1 6 6" /></svg>
          </button>
          <button class="icon-button" :disabled="!selectedMarkId" title="删除所选批注" aria-label="删除所选批注" @click="removeSelected">
            <svg viewBox="0 0 24 24" aria-hidden="true"><path d="M4 7h16M9 7V4h6v3m3 0-1 13H7L6 7m4 4v5m4-5v5" /></svg>
          </button>
          <button class="icon-button save" :class="{ saving }" :disabled="saving || loading" :title="saving ? '保存中' : '保存'" :aria-label="saving ? '保存中' : '保存'" @click="save">
            <svg viewBox="0 0 24 24" aria-hidden="true"><path d="M5 4h12l2 2v14H5V4Zm3 0v6h8V4M8 20v-7h8v7" /></svg>
          </button>
        </div>
      </div>

      <main class="editor-main">
        <div
          ref="shellRef"
          class="canvas-shell"
          @wheel.prevent="handleWheel"
          @pointerdown="pointerDown"
          @pointermove="pointerMove"
          @pointerup="pointerUp"
          @pointercancel="pointerUp"
        >
          <div v-if="loading" class="loading-preview">
            <img v-if="thumbnailUrl" :src="thumbnailUrl" alt="学生作业缩略图" />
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
          <div
            v-show="!loading"
            class="image-surface"
            :class="{ panning: tool === 'pan', dragging: panning || pinching }"
            :style="surfaceStyle"
          >
            <img v-if="imageObjectUrl" :src="imageObjectUrl" alt="学生作业原图" draggable="false" />
            <canvas ref="canvasRef" />
          </div>
        </div>
      </main>
    </div>
  </Teleport>
</template>

<script setup lang="ts">
import { computed, nextTick, onBeforeUnmount, ref, watch } from 'vue'
import { useAuth } from '@/composables/useAuth'
import { useHomework, type HomeworkAnnotation } from '@/composables/useHomework'
import { useToast } from '@shared/composables/useToast'

type Tool = 'select' | 'pen' | 'check' | 'text' | 'pan'
type Point = { x: number; y: number }
interface AnnotationMark {
  id: string
  batchId: string
  type: 'pen' | 'check' | 'text'
  color: string
  width: number
  points?: Point[]
  x?: number
  y?: number
  size?: number
  text?: string
  fontSize?: number
  createdAt?: string
}
interface AnnotationDocument { version: 1; marks: AnnotationMark[] }

const props = defineProps<{
  visible: boolean
  homeworkId: string
  sourceImagePath: string
  thumbnailUrl?: string
  annotation?: HomeworkAnnotation | null
}>()
const emit = defineEmits<{ close: []; saved: [] }>()
const { apiFetch } = useAuth()
const { saveHomeworkAnnotation } = useHomework()
const { showToast } = useToast()
const canvasRef = ref<HTMLCanvasElement | null>(null)
const shellRef = ref<HTMLElement | null>(null)
const image = ref<HTMLImageElement | null>(null)
const imageObjectUrl = ref<string | null>(null)
const loading = ref(false)
const saving = ref(false)
const tool = ref<Tool>('pan')
const color = ref('#dc2626')
const lineWidth = ref(5)
const marks = ref<AnnotationMark[]>([])
const selectedMarkId = ref<string | null>(null)
const drawingMark = ref<AnnotationMark | null>(null)
const history = ref<AnnotationMark[][]>([[]])
const historyIndex = ref(0)
const batchId = ref(crypto.randomUUID())
const pendingChangeKind = ref('save')
const zoom = ref(1)
const panX = ref(0)
const panY = ref(0)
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
const surfaceStyle = computed(() => ({
  width: `${surfaceWidth.value}px`,
  height: `${surfaceHeight.value}px`,
  transform: `translate(${panX.value}px, ${panY.value}px) scale(${zoom.value})`,
  transition: panning.value || pinching.value ? 'none' : 'transform 0.2s var(--ease-out-quart)',
}))

const activateTool = (value: Tool) => {
  tool.value = value
  activePointers.clear()
  panning.value = false
  pinching.value = false
}

const cloneMarks = (value: readonly AnnotationMark[]): AnnotationMark[] => value.map(mark => ({
  ...mark,
  points: mark.points?.map(point => ({ ...point })),
}))
const parseDocument = (): AnnotationMark[] => {
  if (!props.annotation?.currentDocumentJson) return []
  try {
    const data = JSON.parse(props.annotation.currentDocumentJson) as AnnotationDocument
    return Array.isArray(data.marks) ? data.marks : []
  } catch { return [] }
}

const load = async () => {
  if (!props.visible || !props.homeworkId || !props.sourceImagePath) return
  loading.value = true
  try {
    tool.value = 'pan'
    selectedMarkId.value = null
    batchId.value = crypto.randomUUID()
    pendingChangeKind.value = 'save'
    resetViewport()
    marks.value = parseDocument()
    history.value = [cloneMarks(marks.value)]
    historyIndex.value = 0
    const response = await apiFetch(`/api/homework/${props.homeworkId}/annotation-source?sourceImagePath=${encodeURIComponent(props.sourceImagePath)}`)
    if (!response.ok) throw new Error('load failed')
    const blob = await response.blob()
    if (imageObjectUrl.value) URL.revokeObjectURL(imageObjectUrl.value)
    imageObjectUrl.value = URL.createObjectURL(blob)
    const loaded = new Image()
    loaded.src = imageObjectUrl.value
    await loaded.decode()
    image.value = loaded
    await nextTick()
    resizeCanvas()
  } catch {
    showToast('原图加载失败，暂时无法批注', 'warning')
    emit('close')
  } finally { loading.value = false }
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
  ctx.save()
  ctx.strokeStyle = mark.color
  ctx.fillStyle = mark.color
  ctx.lineWidth = Math.max(2 * pixelRatio, mark.width * width)
  ctx.lineCap = 'round'; ctx.lineJoin = 'round'
  if (mark.type === 'pen' && mark.points?.length) {
    ctx.beginPath(); ctx.moveTo(mark.points[0].x * width, mark.points[0].y * height)
    mark.points.slice(1).forEach(p => ctx.lineTo(p.x * width, p.y * height)); ctx.stroke()
  } else if (mark.type === 'check') {
    const x = (mark.x ?? 0) * width, y = (mark.y ?? 0) * height, size = (mark.size ?? .07) * width
    ctx.beginPath(); ctx.moveTo(x - size * .45, y); ctx.lineTo(x - size * .1, y + size * .38); ctx.lineTo(x + size * .55, y - size * .45); ctx.stroke()
  } else if (mark.type === 'text') {
    ctx.font = `600 ${Math.max(14 * pixelRatio, (mark.fontSize ?? .035) * width)}px sans-serif`
    ctx.textBaseline = 'top'; ctx.fillText(mark.text ?? '', (mark.x ?? 0) * width, (mark.y ?? 0) * height)
  }
  if (selected) {
    const box = bounds(mark)
    ctx.strokeStyle = '#2563eb'; ctx.lineWidth = 2 * pixelRatio; ctx.setLineDash([6 * pixelRatio, 4 * pixelRatio])
    ctx.strokeRect(box.x * width - 6 * pixelRatio, box.y * height - 6 * pixelRatio, box.w * width + 12 * pixelRatio, box.h * height + 12 * pixelRatio)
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
  const center = pairCenter(pair)
  pinchStart.value = {
    distance: Math.max(1, pairDistance(pair)),
    centerX: center.x - rect.left - rect.width / 2,
    centerY: center.y - rect.top - rect.height / 2,
    zoom: zoom.value,
    translateX: panX.value,
    translateY: panY.value,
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
      panStart.value = { x: event.clientX, y: event.clientY, translateX: panX.value, translateY: panY.value }
    }
    return
  }
  const point = normalizedPoint(event)
  if (tool.value === 'select') { selectedMarkId.value = hitTest(point)?.id ?? null; redraw(); return }
  if (tool.value === 'pen') {
    drawingMark.value = {
      id: crypto.randomUUID(),
      batchId: batchId.value,
      createdAt: new Date().toISOString(),
      type: 'pen',
      color: color.value,
      width: lineWidth.value / Math.max(1, surfaceWidth.value),
      points: [point],
    }
  } else if (tool.value === 'check') {
    marks.value.push({ id: crypto.randomUUID(), batchId: batchId.value, type: 'check', color: color.value, width: lineWidth.value / Math.max(1, surfaceWidth.value), x: point.x, y: point.y, size: .07, createdAt: new Date().toISOString() }); commit()
  } else {
    const value = window.prompt('请输入批注文字')?.trim()
    if (value) { marks.value.push({ id: crypto.randomUUID(), batchId: batchId.value, type: 'text', color: color.value, width: 0, x: point.x, y: point.y, text: value.slice(0, 200), fontSize: .035, createdAt: new Date().toISOString() }); commit() }
  }
  redraw()
}
const pointerMove = (event: PointerEvent) => {
  if (tool.value === 'pan' && activePointers.has(event.pointerId)) {
    activePointers.set(event.pointerId, { x: event.clientX, y: event.clientY })
  }
  if (pinching.value && activePointers.size >= 2) {
    const shell = shellRef.value
    const pair = pointerPair()
    if (!shell) return
    const rect = shell.getBoundingClientRect()
    const center = pairCenter(pair)
    const nextZoom = Math.min(maxZoom, Math.max(minZoom, pinchStart.value.zoom * pairDistance(pair) / pinchStart.value.distance))
    const currentCenterX = center.x - rect.left - rect.width / 2
    const currentCenterY = center.y - rect.top - rect.height / 2
    const imagePointX = (pinchStart.value.centerX - pinchStart.value.translateX) / pinchStart.value.zoom
    const imagePointY = (pinchStart.value.centerY - pinchStart.value.translateY) / pinchStart.value.zoom
    zoom.value = nextZoom
    panX.value = currentCenterX - imagePointX * nextZoom
    panY.value = currentCenterY - imagePointY * nextZoom
    return
  }
  if (tool.value === 'pan' && panning.value) {
    panX.value = panStart.value.translateX + event.clientX - panStart.value.x
    panY.value = panStart.value.translateY + event.clientY - panStart.value.y
    return
  }
  if (!drawingMark.value?.points) return
  drawingMark.value.points.push(normalizedPoint(event)); redraw()
}
const pointerUp = (event: PointerEvent) => {
  if (tool.value === 'pan') {
    activePointers.delete(event.pointerId)
    if (activePointers.size >= 2) beginPinch()
    else if (activePointers.size === 1) {
      const remaining = [...activePointers.values()][0]
      pinching.value = false
      panning.value = true
      panStart.value = { x: remaining.x, y: remaining.y, translateX: panX.value, translateY: panY.value }
    } else {
      panning.value = false
      pinching.value = false
      if (zoom.value <= 1) { panX.value = 0; panY.value = 0 }
    }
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
const commit = () => {
  history.value = history.value.slice(0, historyIndex.value + 1)
  history.value.push(cloneMarks(marks.value)); historyIndex.value++; selectedMarkId.value = null
}
const undo = () => { if (historyIndex.value > 0) { historyIndex.value--; marks.value = cloneMarks(history.value[historyIndex.value]); redraw() } }
const removeSelected = () => revertSelectedMark()
const revertSelectedMark = () => {
  if (!selectedMarkId.value) return
  marks.value = marks.value.filter(mark => mark.id !== selectedMarkId.value)
  pendingChangeKind.value = 'mark_revert'; commit(); redraw()
}

const setZoom = (value: number, anchorX = 0, anchorY = 0) => {
  const nextZoom = Math.min(maxZoom, Math.max(minZoom, value))
  if (nextZoom === zoom.value) return
  const ratio = nextZoom / zoom.value
  panX.value = anchorX - (anchorX - panX.value) * ratio
  panY.value = anchorY - (anchorY - panY.value) * ratio
  zoom.value = nextZoom
  if (zoom.value <= 1) { panX.value = 0; panY.value = 0 }
}
const zoomIn = () => setZoom(zoom.value + zoomStep)
const zoomOut = () => setZoom(zoom.value - zoomStep)
const resetViewport = () => {
  zoom.value = 1
  panX.value = 0
  panY.value = 0
  panning.value = false
  pinching.value = false
  activePointers.clear()
}
const handleWheel = (event: WheelEvent) => {
  const shell = shellRef.value
  if (!shell || loading.value) return
  const rect = shell.getBoundingClientRect()
  const anchorX = event.clientX - rect.left - rect.width / 2
  const anchorY = event.clientY - rect.top - rect.height / 2
  setZoom(zoom.value + (event.deltaY > 0 ? -zoomStep : zoomStep), anchorX, anchorY)
}

const bounds = (mark: AnnotationMark) => {
  if (mark.type === 'pen' && mark.points?.length) {
    const xs = mark.points.map(p => p.x), ys = mark.points.map(p => p.y)
    return { x: Math.min(...xs), y: Math.min(...ys), w: Math.max(.01, Math.max(...xs) - Math.min(...xs)), h: Math.max(.01, Math.max(...ys) - Math.min(...ys)) }
  }
  if (mark.type === 'check') { const size = mark.size ?? .07; return { x: (mark.x ?? 0) - size / 2, y: (mark.y ?? 0) - size / 2, w: size, h: size } }
  return { x: mark.x ?? 0, y: mark.y ?? 0, w: Math.min(.5, Math.max(.06, (mark.text?.length ?? 1) * .022)), h: mark.fontSize ?? .04 }
}
const hitTest = (point: Point) => [...marks.value].reverse().find(mark => { const b = bounds(mark), pad = .025; return point.x >= b.x-pad && point.x <= b.x+b.w+pad && point.y >= b.y-pad && point.y <= b.y+b.h+pad })

const exportImage = async (): Promise<Blob> => {
  const source = image.value!
  const scale = Math.min(1, 4096 / Math.max(source.naturalWidth, source.naturalHeight))
  const canvas = document.createElement('canvas')
  canvas.width = Math.round(source.naturalWidth * scale); canvas.height = Math.round(source.naturalHeight * scale)
  const previousSelection = selectedMarkId.value
  selectedMarkId.value = null
  render(canvas, source)
  selectedMarkId.value = previousSelection
  return await new Promise((resolve, reject) => canvas.toBlob(blob => blob ? resolve(blob) : reject(new Error('export failed')), 'image/jpeg', .92))
}
const save = async () => {
  if (saving.value) return
  saving.value = true
  try {
    const blob = await exportImage()
    const documentJson = JSON.stringify({ version: 1, marks: marks.value } satisfies AnnotationDocument)
    const result = await saveHomeworkAnnotation(
      props.homeworkId, props.sourceImagePath, documentJson,
      props.annotation?.currentRevisionNumber ?? 0, blob, pendingChangeKind.value)
    if (!result.success) throw new Error(result.message)
    showToast('批注已保存', 'success'); emit('saved')
  } catch (error) { showToast(error instanceof Error ? error.message : '保存批注失败', 'warning') }
  finally { saving.value = false }
}
watch(() => [props.visible, props.sourceImagePath, props.annotation?.currentRevisionId], load, { immediate: true })
window.addEventListener('resize', resizeCanvas)
onBeforeUnmount(() => { window.removeEventListener('resize', resizeCanvas); if (imageObjectUrl.value) URL.revokeObjectURL(imageObjectUrl.value) })
</script>

<style scoped>
.editor-overlay { position: fixed; inset: 0; z-index: 160; display: flex; flex-direction: column; background: #0f172a; color: white; }
.editor-header, .toolbar { display: flex; align-items: center; padding: 10px 16px; background: #111827; border-bottom: 1px solid rgba(255,255,255,.12); }
.editor-header { justify-content: space-between; }.editor-header div { display: flex; flex-direction: column; gap: 2px; }.editor-header span { color: #94a3b8; font-size: 12px; }
.toolbar { gap: 10px; flex-wrap: nowrap; overflow-x: auto; scrollbar-width: thin; }
.tool-group { display: flex; align-items: center; gap: 6px; flex: none; }.action-tools { margin-left: auto; }
.toolbar-divider { width: 1px; height: 26px; flex: none; background: rgba(255,255,255,.14); }
.icon-button, .viewport-button { width: 38px; height: 38px; flex: none; display: inline-flex; align-items: center; justify-content: center; padding: 0; border: 1px solid rgba(255,255,255,.18); border-radius: var(--radius-sm); background: rgba(255,255,255,.08); color: white; cursor: pointer; transition: background 0.2s var(--ease-out-quart), opacity 0.2s var(--ease-out-quart), transform 0.2s var(--ease-out-quart); }
.icon-button:hover:not(:disabled), .icon-button.active, .viewport-button:hover:not(:disabled) { background: #334155; }.icon-button:active:not(:disabled), .viewport-button:active:not(:disabled) { transform: scale(.95); }.icon-button:disabled, .viewport-button:disabled { opacity: .35; cursor: not-allowed; }
.icon-button svg, .viewport-button svg, .width-control svg { width: 20px; height: 20px; fill: none; stroke: currentColor; stroke-width: 2; stroke-linecap: round; stroke-linejoin: round; }
.text-tool { font: 600 19px/1 Inter, sans-serif; }.close { width: 36px; height: 36px; }
.color-control { position: relative; width: 38px; height: 38px; flex: none; border: 1px solid rgba(255,255,255,.18); border-radius: var(--radius-sm); background: rgba(255,255,255,.08); overflow: hidden; cursor: pointer; }
.color-control input { position: absolute; inset: 3px; width: calc(100% - 6px); height: calc(100% - 6px); padding: 0; border: 0; border-radius: 6px; background: transparent; cursor: pointer; }
.color-control input::-webkit-color-swatch-wrapper { padding: 0; }.color-control input::-webkit-color-swatch { border: 0; border-radius: 5px; }.color-control input::-moz-color-swatch { border: 0; border-radius: 5px; }
.width-control { height: 38px; display: flex; align-items: center; gap: 7px; padding: 0 8px; border: 1px solid rgba(255,255,255,.18); border-radius: var(--radius-sm); background: rgba(255,255,255,.08); color: #cbd5e1; }.width-control svg { width: 17px; }.width-control input { width: 82px; accent-color: #ef4444; cursor: pointer; }
.save { background: #2563eb; }.save:hover:not(:disabled) { background: #1d4ed8; }.save.saving { opacity: .65; }
.editor-main { flex: 1; min-height: 0; display: flex; }
.canvas-shell { position: relative; min-width: 0; min-height: 0; flex: 1; display: flex; align-items: center; justify-content: center; overflow: hidden; padding: 12px; touch-action: none; }
.viewport-controls { position: absolute; top: 12px; right: 12px; z-index: 3; display: flex; gap: 6px; padding: 6px; border: 1px solid rgba(255,255,255,.12); border-radius: var(--radius-md); background: rgba(15,23,42,.68); box-shadow: var(--shadow-elevated); backdrop-filter: blur(10px); }
.viewport-button { width: 38px; height: 38px; border-color: transparent; background: rgba(255,255,255,.08); }
.image-surface { position: relative; flex: none; transform-origin: center; box-shadow: 0 12px 40px rgba(0,0,0,.45); will-change: transform; }
.image-surface img { display: block; width: 100%; height: 100%; object-fit: contain; user-select: none; -webkit-user-drag: none; image-rendering: auto; }
.image-surface canvas { position: absolute; inset: 0; width: 100%; height: 100%; touch-action: none; cursor: crosshair; }
.image-surface.panning canvas { cursor: grab; }.image-surface.dragging canvas { cursor: grabbing; }
.loading-preview { position: relative; width: 100%; height: 100%; display: flex; align-items: center; justify-content: center; overflow: hidden; }
.loading-preview img { max-width: 100%; max-height: 100%; object-fit: contain; filter: blur(3px) brightness(.68); box-shadow: 0 12px 40px rgba(0,0,0,.45); }
.loading-mask { position: absolute; inset: 0; display: flex; flex-direction: column; align-items: center; justify-content: center; gap: 10px; color: #e2e8f0; font-size: 13px; background: rgba(15,23,42,.18); pointer-events: none; }
.loading-spinner { width: 36px; height: 36px; border: 3px solid rgba(255,255,255,.2); border-top-color: rgba(255,255,255,.9); border-radius: 50%; animation: annotationSpin .8s var(--ease-in-out-quart) infinite; }
@keyframes annotationSpin { to { transform: rotate(360deg); } }
@media (max-width: 760px) {
  .editor-header, .toolbar { padding: 8px 10px; }.editor-header span { font-size: 11px; }
  .toolbar { gap: 7px; }.tool-group { gap: 4px; }.action-tools { margin-left: 0; }.toolbar-divider { height: 24px; }
  .icon-button { width: 36px; height: 36px; }.width-control { height: 36px; padding: 0 6px; }.width-control input { width: 62px; }.color-control { width: 36px; height: 36px; }
  .viewport-controls { top: 8px; right: 8px; gap: 4px; padding: 4px; }.viewport-button { width: 36px; height: 36px; }
}
</style>
