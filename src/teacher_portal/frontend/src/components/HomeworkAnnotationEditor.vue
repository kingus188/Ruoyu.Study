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
        <button :disabled="historyIndex <= 0" @click="undo">撤销</button>
        <button :disabled="historyIndex >= history.length - 1" @click="redo">重做</button>
        <button :disabled="!selectedMarkId" @click="removeSelected">删除所选</button>
        <button class="save" :disabled="saving || loading" @click="save">{{ saving ? '保存中…' : '保存新版本' }}</button>
      </div>
      <div v-if="selectedMark" class="selection-bar">
        <span>已选择：{{ markLabel(selectedMark) }} · 本批次共 {{ selectedBatchMarks.length }} 个标记</span>
        <button @click="revertSelectedMark">撤回此标记</button>
        <button @click="revertSelectedBatch">撤回本批次</button>
      </div>

      <main class="editor-main">
        <div class="canvas-shell" ref="shellRef">
          <div v-if="loading" class="loading">正在加载原图…</div>
          <canvas
            v-show="!loading"
            ref="canvasRef"
            @pointerdown="pointerDown"
            @pointermove="pointerMove"
            @pointerup="pointerUp"
            @pointercancel="pointerUp"
          />
        </div>
        <aside class="history-panel">
          <h3>版本历史</h3>
          <p v-if="!annotation?.revisions.length" class="muted">尚未保存批注</p>
          <div
            v-for="revision in annotation?.revisions ?? []"
            :key="revision.id"
            class="revision"
          >
            <span>第 {{ revision.revisionNumber }} 版</span>
            <small>{{ formatTime(revision.createdAt) }} · {{ changeKindLabel(revision.changeKind) }}</small>
            <em v-if="revision.id === annotation?.currentRevisionId">当前</em>
            <div v-else class="revision-actions">
              <button :disabled="rollingBack" @click="rollback(revision.id)">整体回退</button>
              <button :disabled="loadingRecovery" @click="inspectRevision(revision.id, revision.revisionNumber)">选择性恢复</button>
            </div>
          </div>

          <section v-if="recoveryRevisionNumber" class="recovery-panel">
            <h4>从第 {{ recoveryRevisionNumber }} 版恢复</h4>
            <p v-if="recoverableGroups.length === 0" class="muted">该版本没有当前已撤回的标记。</p>
            <div v-for="(group, groupIndex) in recoverableGroups" :key="group.batchId" class="recovery-group">
              <div>
                <strong>批次 {{ groupIndex + 1 }}</strong>
                <small>{{ group.marks.length }} 个可恢复标记</small>
                <button @click="restoreBatch(group.marks)">恢复整批</button>
              </div>
              <button v-for="mark in group.marks" :key="mark.id" class="restore-mark" @click="restoreMark(mark)">
                恢复{{ markLabel(mark) }}
              </button>
            </div>
          </section>
          <p class="tip">撤回或恢复会先更新当前画布；点击“保存新版本”后持久化。历史版本和学生原图始终保留。</p>
        </aside>
      </main>
    </div>
  </Teleport>
</template>

<script setup lang="ts">
import { computed, nextTick, onBeforeUnmount, ref, watch } from 'vue'
import { useAuth } from '@/composables/useAuth'
import { useHomework, type HomeworkAnnotation } from '@/composables/useHomework'
import { useToast } from '@shared/composables/useToast'

type Tool = 'select' | 'pen' | 'check' | 'text'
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
  annotation?: HomeworkAnnotation | null
}>()
const emit = defineEmits<{ close: []; saved: [] }>()
const { apiFetch } = useAuth()
const { saveHomeworkAnnotation, rollbackHomeworkAnnotation, fetchHomeworkAnnotationRevision } = useHomework()
const { showToast } = useToast()
const canvasRef = ref<HTMLCanvasElement | null>(null)
const shellRef = ref<HTMLElement | null>(null)
const image = ref<HTMLImageElement | null>(null)
const imageObjectUrl = ref<string | null>(null)
const loading = ref(false)
const saving = ref(false)
const rollingBack = ref(false)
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
const recoveryRevisionNumber = ref<number | null>(null)
const recoveryMarks = ref<AnnotationMark[]>([])
const loadingRecovery = ref(false)
const tools: { value: Tool; label: string }[] = [
  { value: 'select', label: '选择' }, { value: 'pen', label: '画笔' },
  { value: 'check', label: '打勾' }, { value: 'text', label: '文字' },
]
const selectedMark = computed(() => marks.value.find(mark => mark.id === selectedMarkId.value) ?? null)
const selectedBatchMarks = computed(() => selectedMark.value
  ? marks.value.filter(mark => mark.batchId === selectedMark.value!.batchId)
  : [])
const recoverableGroups = computed(() => {
  const currentIds = new Set(marks.value.map(mark => mark.id))
  const groups = new Map<string, AnnotationMark[]>()
  for (const mark of recoveryMarks.value.filter(mark => !currentIds.has(mark.id))) {
    const key = mark.batchId || `legacy-${mark.id}`
    const group = groups.get(key) ?? []
    group.push(mark); groups.set(key, group)
  }
  return [...groups.entries()].map(([batchId, groupMarks]) => ({ batchId, marks: groupMarks }))
})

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
    recoveryRevisionNumber.value = null
    recoveryMarks.value = []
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
  const point = normalizedPoint(event)
  canvasRef.value?.setPointerCapture(event.pointerId)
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
  if (!drawingMark.value?.points) return
  drawingMark.value.points.push(normalizedPoint(event)); redraw()
}
const pointerUp = () => {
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
const redo = () => { if (historyIndex.value < history.value.length - 1) { historyIndex.value++; marks.value = cloneMarks(history.value[historyIndex.value]); redraw() } }
const removeSelected = () => revertSelectedMark()
const revertSelectedMark = () => {
  if (!selectedMarkId.value) return
  marks.value = marks.value.filter(mark => mark.id !== selectedMarkId.value)
  pendingChangeKind.value = 'mark_revert'; commit(); redraw()
}
const revertSelectedBatch = () => {
  if (!selectedMark.value) return
  const targetBatchId = selectedMark.value.batchId
  marks.value = marks.value.filter(mark => mark.batchId !== targetBatchId)
  pendingChangeKind.value = 'batch_revert'; commit(); redraw()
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
    showToast('批注已保存为新版本', 'success'); emit('saved')
  } catch (error) { showToast(error instanceof Error ? error.message : '保存批注失败', 'warning') }
  finally { saving.value = false }
}
const rollback = async (revisionId: string) => {
  if (!props.annotation || rollingBack.value || !window.confirm('确定回退到这个版本吗？原有历史仍会保留。')) return
  rollingBack.value = true
  const result = await rollbackHomeworkAnnotation(props.homeworkId, props.annotation.id, revisionId, props.annotation.currentRevisionNumber)
  rollingBack.value = false
  if (!result.success) { showToast(result.message || '回退失败', 'warning'); return }
  showToast('已回退并生成新的历史记录', 'success'); emit('saved')
}
const inspectRevision = async (revisionId: string, revisionNumber: number) => {
  if (!props.annotation || loadingRecovery.value) return
  loadingRecovery.value = true
  const result = await fetchHomeworkAnnotationRevision(props.homeworkId, props.annotation.id, revisionId)
  loadingRecovery.value = false
  if (!result.success || !result.data) { showToast(result.message || '获取历史批注失败', 'warning'); return }
  try {
    const document = JSON.parse(result.data.documentJson) as AnnotationDocument
    recoveryMarks.value = Array.isArray(document.marks) ? document.marks : []
    recoveryRevisionNumber.value = revisionNumber
  } catch { showToast('历史批注数据格式无效', 'warning') }
}
const restoreMark = (mark: AnnotationMark) => {
  if (marks.value.some(current => current.id === mark.id)) return
  marks.value.push(cloneMarks([mark])[0]); pendingChangeKind.value = 'mark_restore'; commit(); redraw()
}
const restoreBatch = (batchMarks: AnnotationMark[]) => {
  const currentIds = new Set(marks.value.map(mark => mark.id))
  const missing = batchMarks.filter(mark => !currentIds.has(mark.id))
  if (!missing.length) return
  marks.value.push(...cloneMarks(missing)); pendingChangeKind.value = 'batch_restore'; commit(); redraw()
}
const markLabel = (mark: AnnotationMark) => mark.type === 'pen' ? '笔迹' : mark.type === 'check' ? '勾号' : `文字“${(mark.text ?? '').slice(0, 12)}”`
const changeKindLabel = (value: string) => ({
  save: '保存', rollback: '整体回退', mark_revert: '撤回标记', batch_revert: '撤回批次',
  mark_restore: '恢复标记', batch_restore: '恢复批次',
}[value] ?? value)
const formatTime = (value: string) => new Date(value).toLocaleString('zh-CN', { month: '2-digit', day: '2-digit', hour: '2-digit', minute: '2-digit' })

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
.selection-bar { display: flex; align-items: center; gap: 8px; padding: 8px 16px; background: #1e3a5f; border-bottom: 1px solid rgba(255,255,255,.12); font-size: 13px; }.selection-bar span { margin-right: auto; }
.editor-main { flex: 1; min-height: 0; display: grid; grid-template-columns: 1fr 240px; }.canvas-shell { min-width: 0; min-height: 0; display: flex; align-items: center; justify-content: center; overflow: auto; padding: 12px; }.canvas-shell canvas { max-width: 100%; box-shadow: 0 12px 40px rgba(0,0,0,.45); touch-action: none; cursor: crosshair; }.loading { color: #cbd5e1; }
.history-panel { overflow: auto; padding: 14px; background: #111827; border-left: 1px solid rgba(255,255,255,.12); }.history-panel h3 { margin: 0 0 12px; }.revision { position: relative; width: 100%; display: flex; flex-direction: column; align-items: flex-start; gap: 3px; margin-bottom: 8px; padding: 9px; border: 1px solid rgba(255,255,255,.14); border-radius: var(--radius-sm); background: rgba(255,255,255,.05); }.revision small { color: #94a3b8; }.revision em { position: absolute; right: 8px; top: 8px; color: #93c5fd; font-size: 11px; font-style: normal; }.revision-actions { display: flex; gap: 5px; margin-top: 5px; }.revision-actions button { padding: 5px 7px; font-size: 11px; }.muted,.tip { color: #94a3b8; font-size: 12px; line-height: 1.6; }
.recovery-panel { margin-top: 14px; padding-top: 12px; border-top: 1px solid rgba(255,255,255,.12); }.recovery-panel h4 { margin: 0 0 9px; }.recovery-group { margin-bottom: 9px; padding: 8px; border-radius: var(--radius-sm); background: rgba(37,99,235,.12); }.recovery-group > div { display: flex; align-items: center; gap: 6px; flex-wrap: wrap; }.recovery-group small { color: #94a3b8; }.recovery-group button { padding: 5px 7px; font-size: 11px; }.restore-mark { margin: 6px 5px 0 0; }
@media (max-width: 760px) { .editor-main { grid-template-columns: 1fr; grid-template-rows: 1fr auto; }.history-panel { max-height: 160px; border-left: 0; border-top: 1px solid rgba(255,255,255,.12); }.toolbar .save { margin-left: 0; } }
</style>
