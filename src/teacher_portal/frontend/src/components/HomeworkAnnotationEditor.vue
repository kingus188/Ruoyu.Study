<template>
  <Teleport to="body">
    <div v-if="visible" class="editor-overlay">
      <header class="editor-header">
        <div>
          <strong>在线批改</strong>
          <span>原图始终保留 · 当前为第 {{ annotation?.currentRevisionNumber ?? 0 }} 版</span>
        </div>
        <button class="close" @click="emit('close')">关闭</button>
      </header>

      <div class="toolbar">
        <button v-for="item in tools" :key="item.value" :class="{ active: tool === item.value }" @click="tool = item.value">
          {{ item.label }}
        </button>
        <label>颜色 <input v-model="color" type="color" /></label>
        <label>粗细 <input v-model.number="lineWidth" type="range" min="2" max="16" /></label>
        <div class="zoom-controls">
          <button :disabled="zoom <= minZoom" title="缩小" @click="zoomOut">−</button>
          <button class="zoom-level" title="恢复适应窗口" @click="resetViewport">{{ Math.round(zoom * 100) }}%</button>
          <button :disabled="zoom >= maxZoom" title="放大" @click="zoomIn">＋</button>
        </div>
        <button :disabled="historyIndex <= 0" @click="undo">撤销</button>
        <button :disabled="!selectedMarkId" @click="removeSelected">删除</button>
        <button class="save" :disabled="saving || loading" @click="save">{{ saving ? '保存中…' : '保存' }}</button>
      </div>

      <main class="editor-main">
        <div ref="shellRef" class="canvas-shell" @wheel.prevent="handleWheel">
          <div v-if="loading" class="loading-preview">
            <img v-if="thumbnailUrl" :src="thumbnailUrl" alt="学生作业缩略图" />
            <div class="loading-mask">
              <span class="loading-spinner" />
              <span>正在加载原图…</span>
            </div>
          </div>
          <canvas
            v-show="!loading"
            ref="canvasRef"
            :class="{ panning: tool === 'pan', dragging: panning }"
            :style="canvasStyle"
            @pointerdown="pointerDown"
            @pointermove="pointerMove"
            @pointerup="pointerUp"
            @pointercancel="pointerUp"
          />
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
const tool = ref<Tool>('pen')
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
const panStart = ref({ x: 0, y: 0, translateX: 0, translateY: 0 })
const minZoom = .5
const maxZoom = 5
const zoomStep = .25
const tools: { value: Tool; label: string }[] = [
  { value: 'select', label: '选择' }, { value: 'pen', label: '画笔' },
  { value: 'check', label: '打勾' }, { value: 'text', label: '文字' },
  { value: 'pan', label: '拖动' },
]
const canvasStyle = computed(() => ({
  transform: `translate(${panX.value}px, ${panY.value}px) scale(${zoom.value})`,
  transition: panning.value ? 'none' : 'transform 0.2s var(--ease-out-quart)',
}))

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
  const maxWidth = Math.max(320, shell.clientWidth - 24)
  const maxHeight = Math.max(320, shell.clientHeight - 24)
  const scale = Math.min(maxWidth / source.naturalWidth, maxHeight / source.naturalHeight, 1)
  canvas.width = Math.max(1, Math.round(source.naturalWidth * scale))
  canvas.height = Math.max(1, Math.round(source.naturalHeight * scale))
  render(canvas, source)
}

const render = (canvas: HTMLCanvasElement, source: HTMLImageElement) => {
  const ctx = canvas.getContext('2d')!
  ctx.clearRect(0, 0, canvas.width, canvas.height)
  ctx.drawImage(source, 0, 0, canvas.width, canvas.height)
  for (const mark of marks.value) drawMark(ctx, mark, canvas.width, canvas.height, mark.id === selectedMarkId.value)
  if (drawingMark.value) drawMark(ctx, drawingMark.value, canvas.width, canvas.height, false)
}

const drawMark = (ctx: CanvasRenderingContext2D, mark: AnnotationMark, width: number, height: number, selected: boolean) => {
  ctx.save()
  ctx.strokeStyle = mark.color
  ctx.fillStyle = mark.color
  ctx.lineWidth = Math.max(2, mark.width * width)
  ctx.lineCap = 'round'; ctx.lineJoin = 'round'
  if (mark.type === 'pen' && mark.points?.length) {
    ctx.beginPath(); ctx.moveTo(mark.points[0].x * width, mark.points[0].y * height)
    mark.points.slice(1).forEach(p => ctx.lineTo(p.x * width, p.y * height)); ctx.stroke()
  } else if (mark.type === 'check') {
    const x = (mark.x ?? 0) * width, y = (mark.y ?? 0) * height, size = (mark.size ?? .07) * width
    ctx.beginPath(); ctx.moveTo(x - size * .45, y); ctx.lineTo(x - size * .1, y + size * .38); ctx.lineTo(x + size * .55, y - size * .45); ctx.stroke()
  } else if (mark.type === 'text') {
    ctx.font = `600 ${Math.max(14, (mark.fontSize ?? .035) * width)}px sans-serif`
    ctx.textBaseline = 'top'; ctx.fillText(mark.text ?? '', (mark.x ?? 0) * width, (mark.y ?? 0) * height)
  }
  if (selected) {
    const box = bounds(mark)
    ctx.strokeStyle = '#2563eb'; ctx.lineWidth = 2; ctx.setLineDash([6, 4])
    ctx.strokeRect(box.x * width - 6, box.y * height - 6, box.w * width + 12, box.h * height + 12)
  }
  ctx.restore()
}

const normalizedPoint = (event: PointerEvent): Point => {
  const rect = canvasRef.value!.getBoundingClientRect()
  return { x: (event.clientX - rect.left) / rect.width, y: (event.clientY - rect.top) / rect.height }
}
const pointerDown = (event: PointerEvent) => {
  canvasRef.value?.setPointerCapture(event.pointerId)
  if (tool.value === 'pan') {
    panning.value = true
    panStart.value = { x: event.clientX, y: event.clientY, translateX: panX.value, translateY: panY.value }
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
      width: lineWidth.value / Math.max(320, canvasRef.value!.width),
      points: [point],
    }
  } else if (tool.value === 'check') {
    marks.value.push({ id: crypto.randomUUID(), batchId: batchId.value, type: 'check', color: color.value, width: lineWidth.value / Math.max(320, canvasRef.value!.width), x: point.x, y: point.y, size: .07, createdAt: new Date().toISOString() }); commit()
  } else {
    const value = window.prompt('请输入批注文字')?.trim()
    if (value) { marks.value.push({ id: crypto.randomUUID(), batchId: batchId.value, type: 'text', color: color.value, width: 0, x: point.x, y: point.y, text: value.slice(0, 200), fontSize: .035, createdAt: new Date().toISOString() }); commit() }
  }
  redraw()
}
const pointerMove = (event: PointerEvent) => {
  if (panning.value) {
    panX.value = panStart.value.translateX + event.clientX - panStart.value.x
    panY.value = panStart.value.translateY + event.clientY - panStart.value.y
    return
  }
  if (!drawingMark.value?.points) return
  drawingMark.value.points.push(normalizedPoint(event)); redraw()
}
const pointerUp = (event: PointerEvent) => {
  if (panning.value) {
    panning.value = false
    canvasRef.value?.releasePointerCapture(event.pointerId)
    return
  }
  if (!drawingMark.value) return
  if ((drawingMark.value.points?.length ?? 0) > 1) marks.value.push(drawingMark.value)
  drawingMark.value = null; commit(); redraw()
}
const redraw = () => { if (canvasRef.value && image.value) render(canvasRef.value, image.value) }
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
const resetViewport = () => { zoom.value = 1; panX.value = 0; panY.value = 0; panning.value = false }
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
.editor-header, .toolbar { display: flex; align-items: center; gap: 10px; padding: 10px 16px; background: #111827; border-bottom: 1px solid rgba(255,255,255,.12); }
.editor-header { justify-content: space-between; }.editor-header div { display: flex; flex-direction: column; gap: 2px; }.editor-header span { color: #94a3b8; font-size: 12px; }
button { border: 1px solid rgba(255,255,255,.18); border-radius: var(--radius-sm); padding: 8px 11px; background: rgba(255,255,255,.08); color: white; cursor: pointer; } button:hover:not(:disabled), button.active { background: #334155; } button:disabled { opacity: .4; cursor: not-allowed; }
.toolbar { flex-wrap: wrap; }.toolbar label { display: flex; align-items: center; gap: 5px; font-size: 13px; color: #cbd5e1; }.toolbar input[type=color] { width: 30px; height: 28px; border: 0; padding: 0; background: transparent; }.toolbar .save { margin-left: auto; background: #2563eb; }
.zoom-controls { display: flex; align-items: center; gap: 4px; }.zoom-controls button { min-width: 34px; padding: 8px; }.zoom-controls .zoom-level { min-width: 58px; font-variant-numeric: tabular-nums; }
.editor-main { flex: 1; min-height: 0; display: flex; }
.canvas-shell { position: relative; min-width: 0; min-height: 0; flex: 1; display: flex; align-items: center; justify-content: center; overflow: hidden; padding: 12px; }
.canvas-shell canvas { flex: none; box-shadow: 0 12px 40px rgba(0,0,0,.45); touch-action: none; cursor: crosshair; transform-origin: center; will-change: transform; }
.canvas-shell canvas.panning { cursor: grab; }.canvas-shell canvas.dragging { cursor: grabbing; }
.loading-preview { position: relative; width: 100%; height: 100%; display: flex; align-items: center; justify-content: center; overflow: hidden; }
.loading-preview img { max-width: 100%; max-height: 100%; object-fit: contain; filter: blur(3px) brightness(.68); box-shadow: 0 12px 40px rgba(0,0,0,.45); }
.loading-mask { position: absolute; inset: 0; display: flex; flex-direction: column; align-items: center; justify-content: center; gap: 10px; color: #e2e8f0; font-size: 13px; background: rgba(15,23,42,.18); pointer-events: none; }
.loading-spinner { width: 36px; height: 36px; border: 3px solid rgba(255,255,255,.2); border-top-color: rgba(255,255,255,.9); border-radius: 50%; animation: annotationSpin .8s var(--ease-in-out-quart) infinite; }
@keyframes annotationSpin { to { transform: rotate(360deg); } }
@media (max-width: 760px) { .toolbar .save { margin-left: 0; } }
</style>
