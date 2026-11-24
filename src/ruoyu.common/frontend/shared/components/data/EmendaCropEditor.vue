<template>
  <section v-if="region" class="crop-layout" :class="{ fullscreen }" :style="{ '--source-aspect': source && source.height > 0 ? source.width / source.height : 1 }" :data-panel="panel" aria-label="调整裁切范围">
    <header v-if="fullscreen" class="canvas-head">
      <button type="button" class="canvas-back" :aria-label="backLabel || '返回单题核对'" :disabled="busy" @click="emit('back')">
        <svg viewBox="0 0 24 24" aria-hidden="true"><path d="m15 5-7 7 7 7" /></svg>
      </button>
      <button type="button" class="source-menu" :aria-expanded="settings" :disabled="busy" @click="settings = !settings; panel = 'source'">
        <strong>{{ title }}</strong><span>
          {{ sourceLabel || (adding ? '添加裁图' : '手动裁切') }} · 原图 {{ sources.findIndex(entry => entry.id === region?.sourceId) + 1 }} / {{ sources.length }} ▾
        </span>
      </button>
      <button type="button" class="save-crop" :disabled="busy || !canSave || !image?.url" @click="emit('save')">{{ busy ? '处理中…' : (saveLabel || '保存裁切') }}</button>
    </header>
    <div v-if="!fullscreen" class="mobile-views" role="group" aria-label="裁切视图">
      <button type="button" :aria-pressed="panel === 'source'" @click="panel = 'source'">原图框选</button>
      <button type="button" :aria-pressed="panel === 'preview'" @click="panel = 'preview'">裁切预览</button>
    </div>
    <div class="canvas-card" :class="{ settings }">
      <header v-show="!fullscreen || settings"><strong>原始照片</strong><div class="selectors">
        <select v-if="regions.length > 1" v-model.number="part" :disabled="busy" aria-label="题图片段"><option v-for="(_, index) in regions" :key="index" :value="index">片段 {{ index + 1 }}</option></select>
        <select :value="region.sourceId" :disabled="busy" aria-label="框选原图" @change="changeSource"><option v-for="(entry, index) in sources" :key="entry.id" :value="entry.id">原图 {{ index + 1 }}</option></select>
        <button v-if="!fullscreen && image?.url" type="button" class="source-zoom" :aria-label="zoomLabel" :title="zoomLabel" @click="toggleZoom">
          <PhotoZoomIcon :fit="zoomed" />
        </button>
      </div></header>
      <div v-if="zoomed && !fullscreen" class="view-tools" role="group" aria-label="放大后的手势">
          <button type="button" :aria-pressed="panning" @click="panning = true">平移查看</button>
          <button type="button" :aria-pressed="!panning" @click="panning = false">编辑选框</button>
      </div>
      <div ref="mat" class="mat" :class="{ zoomed, panning }" :tabindex="zoomed ? 0 : undefined">
        <div v-if="image?.url" class="stage" @pointerdown="start" @pointermove="move" @pointerup="finish" @pointercancel="cancel" @lostpointercapture="cancel">
          <img :src="image.url" alt="用于重新框选的原图" draggable="false" />
          <span v-if="original && original.sourceId === region.sourceId" class="box old" :style="position(original)" />
          <span v-if="hasArea" class="box selection" :style="position(displayBox!)"><i v-for="corner in ['nw','ne','sw','se']" :key="corner" :data-corner="corner" /></span>
        </div>
        <p v-else role="status">{{ image?.loading ? '正在读取原图…' : image?.error || '原图尚未读取。' }} <button v-if="!image?.loading" type="button" @click="emit('load', region.sourceId)">读取原图</button></p>
      </div>
      <div v-show="!fullscreen || settings" class="tools"><span class="key previous">已保存</span><span class="key current">当前选框</span>
        <details><summary>精确微调</summary><div class="bounds"><label v-for="edge in edges" :key="edge.key">{{ edge.label }}（%）
          <input type="number" :disabled="busy" min="0" max="100" step="0.1" :value="Number((region[edge.key]*100).toFixed(2))" @change="setEdge(edge.key, $event)" />
        </label></div></details>
        <button v-if="fullscreen" type="button" @click="settings = false">返回画布</button>
      </div>
    </div>
    <section class="result-card"><header><strong>裁切结果</strong><span>实时预览</span></header>
      <div class="preview-mat">
        <div v-if="image?.url && ratio && displayBox" class="result" :style="{ aspectRatio: ratio, width: fullscreen ? 'min(100cqw, calc(100cqh * ' + ratio + '))' : ratio * 240 + 'px' }">
          <img :src="image.url" alt="当前裁切效果" :style="{ width: 100/(displayBox.x1-displayBox.x0)+'%', left: -100*displayBox.x0/(displayBox.x1-displayBox.x0)+'%', top: -100*displayBox.y0/(displayBox.y1-displayBox.y0)+'%' }" />
        </div><p v-else>读取照片后显示预览</p>
      </div>
    </section>
    <p v-if="fullscreen && (message || (adding && !draftHasArea))" class="canvas-message" role="status">{{ message || '选好原图后，拖动框选需要的部分。' }}</p>
    <nav v-if="fullscreen" class="canvas-tools" aria-label="裁切工具">
      <button v-for="tool in canvasTools" :key="tool.key" type="button" :disabled="busy || !image?.url || (tool.key === 'preview' && !hasArea)"
        :aria-pressed="tool.key === 'zoom' ? zoomed : tool.key === activeTool" @click="selectTool(tool.key)">
        <svg viewBox="0 0 24 24" aria-hidden="true"><path :d="tool.path" /></svg>
        {{ tool.key === 'zoom' && zoomed ? '适合屏幕' : tool.label }}
      </button>
    </nav>
  </section>
</template>
<script setup lang="ts">
import PhotoZoomIcon from '../common/PhotoZoomIcon.vue'
import { computed, nextTick, ref, watch } from 'vue'
import type { EmendaRegion, EmendaSource, EmendaImageState } from '../../types/emenda'
const props = defineProps<{ regions: EmendaRegion[]; originals: EmendaRegion[]; sources: EmendaSource[]; images: Record<string, EmendaImageState>; fullscreen?: boolean; adding?: boolean; title?: string; saveLabel?: string; sourceLabel?: string; backLabel?: string; busy?: boolean; canSave?: boolean; message?: string }>()
const emit = defineEmits<{ change: [regions: EmendaRegion[]]; load: [sourceId: string]; back: []; save: [] }>()
const canvasTools = [
  { key: 'edit', label: '调框', path: 'M4 9V4h5m6 0h5v5m0 6v5h-5m-6 0H4v-5' },
  { key: 'pan', label: '平移', path: 'M8 12V6a1.5 1.5 0 0 1 3 0v5-7a1.5 1.5 0 0 1 3 0v7-5a1.5 1.5 0 0 1 3 0v6-3a1.5 1.5 0 0 1 3 0v5c0 5-3 7-7 7-2 0-4-1-5-3l-4-5a1.5 1.5 0 0 1 2-2l2 2' },
  { key: 'zoom', label: '放大', path: 'M16.5 10a6.5 6.5 0 1 1-13 0 6.5 6.5 0 0 1 13 0Zm-2 4.5L21 21M7 10h6m-3-3v6' },
  { key: 'preview', label: '预览', path: 'M2 12s4-7 10-7 10 7 10 7-4 7-10 7S2 12 2 12Zm13 0a3 3 0 1 1-6 0 3 3 0 0 1 6 0Z' },
] as const
const settings = ref(!!props.adding && props.sources.length > 1)
const activeTool = computed(() => panel.value === 'preview' ? 'preview' : panning.value ? 'pan' : 'edit')
function selectTool(key: typeof canvasTools[number]['key']) {
  settings.value = false
  panel.value = key === 'preview' ? 'preview' : 'source'
  if (key === 'zoom' || (key === 'pan' && !zoomed.value)) void toggleZoom()
  if (key !== 'preview') panning.value = key === 'pan'
}
const part = ref(0)
const mat = ref<HTMLElement>()
const zoomed = ref(false)
const zoomLabel = computed(() => zoomed.value ? '适合窗口' : '放大原图')
const panning = ref(false)
async function toggleZoom() {
  zoomed.value = !zoomed.value
  panning.value = zoomed.value
  await nextTick()
  const surface = mat.value
  const box = region.value
  if (!zoomed.value || !surface || !box) return
  const stage = surface.querySelector<HTMLElement>('.stage')
  if (!stage) return
  const stageRect = stage.getBoundingClientRect(), surfaceRect = surface.getBoundingClientRect()
  surface.scrollTo({
    left: surface.scrollLeft + stageRect.left - surfaceRect.left + stage.clientWidth * (box.x0 + box.x1) / 2 - surface.clientWidth / 2,
    top: surface.scrollTop + stageRect.top - surfaceRect.top + stage.clientHeight * (box.y0 + box.y1) / 2 - surface.clientHeight / 2,
  })
}
const panel = ref<'source' | 'preview'>('source')
const region = computed(() => props.regions[part.value])
const original = computed(() => props.originals[part.value])
const source = computed(() => props.sources.find(entry => entry.id === region.value?.sourceId))
const image = computed(() => props.images['source:' + region.value?.sourceId])
const preview = ref<EmendaRegion>(), displayBox = computed(() => preview.value || region.value)
const draftHasArea = computed(() => !!region.value && region.value.x0 < region.value.x1 && region.value.y0 < region.value.y1)
const hasArea = computed(() => !!displayBox.value && displayBox.value.x1 > displayBox.value.x0 && displayBox.value.y1 > displayBox.value.y0)
const ratio = computed(() => {
  const box = displayBox.value, page = source.value
  return hasArea.value && box && page && (box.x1-box.x0)*page.width / ((box.y1-box.y0)*page.height)
})
const edges = [{ key: 'x0', label: '左' }, { key: 'y0', label: '上' }, { key: 'x1', label: '右' }, { key: 'y1', label: '下' }] as const
let pan: { pointerId: number; x: number; y: number; left: number; top: number } | undefined
let drag: { pointerId: number; x: number; y: number; action: string; initial: EmendaRegion } | undefined
watch([part, () => region.value?.sourceId], ([, id]) => {
  cancel()
  zoomed.value = false
  panning.value = false
  if (id) emit('load', id)
}, { immediate: true })
watch(() => props.busy, busy => { if (busy) cancel() })
function position(box: EmendaRegion) {
  return { left: box.x0 * 100 + '%', top: box.y0 * 100 + '%', width: (box.x1 - box.x0) * 100 + '%', height: (box.y1 - box.y0) * 100 + '%' }
}
function update(box: EmendaRegion) {
  if (box.x0 < box.x1 && box.y0 < box.y1) emit('change', props.regions.map((old, index) => index === part.value ? box : old))
}
function changeSource(event: Event) {
  const sourceId = (event.target as HTMLSelectElement).value
  if (props.adding) emit('change', [{ sourceId, x0: 0, y0: 0, x1: 0, y1: 0 }])
  else update({ sourceId, x0: 0, y0: 0, x1: 1, y1: 1 })
  if (props.fullscreen) settings.value = false
}
function setEdge(key: 'x0' | 'y0' | 'x1' | 'y1', event: Event) {
  const input = event.target as HTMLInputElement, value = input.valueAsNumber / 100, old = region.value!
  const box = { ...old, [key]: value }
  if (props.adding && !hasArea.value && Number.isFinite(value) && value >= 0 && value <= 1) emit('change', [box])
  else if (Number.isFinite(value) && value >= 0 && value <= 1 && box.x0 < box.x1 && box.y0 < box.y1) update(box)
  else input.value = String(Number((old[key]*100).toFixed(2)))
}
function point(event: PointerEvent) {
  const rect = (event.currentTarget as HTMLElement).getBoundingClientRect()
  return { x: Math.min(1, Math.max(0, (event.clientX - rect.left) / rect.width)), y: Math.min(1, Math.max(0, (event.clientY - rect.top) / rect.height)) }
}
function start(event: PointerEvent) {
  if (props.busy || drag || pan || event.button !== 0 || !region.value) return
  if (panning.value) {
    if (event.pointerType === 'mouse' && mat.value) {
      (event.currentTarget as HTMLElement).setPointerCapture(event.pointerId)
      pan = { pointerId: event.pointerId, x: event.clientX, y: event.clientY, left: mat.value.scrollLeft, top: mat.value.scrollTop }
    }
    return
  }
  const stage = event.currentTarget as HTMLElement
  const target = event.target as HTMLElement
  stage.setPointerCapture(event.pointerId)
  drag = { ...point(event), pointerId: event.pointerId, initial: region.value, action: target.dataset.corner || (target.closest('.selection') ? 'move' : 'draw') }
}
function move(event: PointerEvent) {
  if (pan?.pointerId === event.pointerId && mat.value) {
    mat.value.scrollTo(pan.left + pan.x - event.clientX, pan.top + pan.y - event.clientY)
    return
  }
  if (!drag || drag.pointerId !== event.pointerId || !region.value) return
  const end = point(event)
  const { initial, action } = drag
  if (action === 'move') {
    const dx = Math.max(-initial.x0, Math.min(1-initial.x1, end.x-drag.x))
    const dy = Math.max(-initial.y0, Math.min(1-initial.y1, end.y-drag.y))
    preview.value = { ...initial, x0:initial.x0+dx, x1:initial.x1+dx, y0:initial.y0+dy, y1:initial.y1+dy }
    return
  }
  if (action !== 'draw') {
    const anchorX = action.endsWith('w') ? initial.x1 : initial.x0, anchorY = action.startsWith('n') ? initial.y1 : initial.y0
    preview.value = { ...initial, x0:Math.min(anchorX,end.x), x1:Math.max(anchorX,end.x), y0:Math.min(anchorY,end.y), y1:Math.max(anchorY,end.y) }
    return
  }
  preview.value = { sourceId: region.value.sourceId, x0: Math.min(drag.x, end.x), x1: Math.max(drag.x, end.x), y0: Math.min(drag.y, end.y), y1: Math.max(drag.y, end.y) }
}
function finish(event: PointerEvent) {
  if (pan?.pointerId === event.pointerId) { cancel(); return }
  if (drag?.pointerId !== event.pointerId) return
  move(event); if (preview.value) update(preview.value); cancel()
}
function cancel() { pan = undefined; drag = undefined; preview.value = undefined }
</script>
<style scoped>
.crop-layout { display: grid; grid-template-columns: minmax(0, 1.65fr) minmax(0, 1fr); gap: 14px; align-items: start; min-width: 0; }
.mobile-views { display: none; }
.canvas-card, .result-card { min-width: 0; border: 1px solid var(--line); border-radius: 10px; background: white; overflow: hidden; }
header, .tools { display: flex; align-items: center; flex-wrap: wrap; gap: 8px; padding: 8px 12px; }
header { min-height: 48px; justify-content: space-between; background: var(--paper-high); border-bottom: 1px solid var(--line); }
header strong { font: 600 15px/1.4 var(--font-display); }
header span, .tools { font-size: 12px; color: var(--ink-muted); }
.selectors { font-size: 13px; display: flex; flex-wrap: wrap; gap: 5px; }
select, input, button { max-width: 100%; min-height: 36px; padding: 4px 8px; border: 1px solid var(--line); border-radius: 6px; background: white; color: var(--ink); font: inherit; }
.mat, .preview-mat { display: grid; grid-template-columns: minmax(0, 1fr); place-items: center; min-height: 210px; padding: 22px 14px; }
.selectors .source-zoom { display: grid; place-items: center; width: 44px; min-height: 44px; }
.mat { background-color: #38463f; background-image: radial-gradient(#58665e 1px, transparent 1px); background-size: 10px 10px; }
.stage { position: relative; width: fit-content; max-width: 100%; touch-action: none; user-select: none; cursor: crosshair; box-shadow: 0 4px 12px #16261d55; }
.stage img { display: block; max-width: 100%; max-height: 48dvh; width: auto; height: auto; }
.view-tools { display: flex; align-items: center; flex-wrap: wrap; justify-content: space-between; gap: 4px; padding: 4px 8px; background: #38463f; }
.view-tools button { background: transparent; color: white; border: 1px solid transparent; font-size: 13px; cursor: pointer; }
.view-tools button[aria-pressed=true] { border-color: #a7b7ad; }
.mat.zoomed { display: block; max-height: 48dvh; overflow: auto; overscroll-behavior: contain; }
.zoomed .stage { width: 200%; max-width: none; }
.zoomed .stage img { width: 100%; max-height: none; }
.panning .stage { touch-action: pan-x pan-y; cursor: grab; }
.panning .selection { pointer-events: none; }
.box { position: absolute; pointer-events: none; }
.old { border: 2px dashed #a26139; }
.selection { pointer-events: auto; cursor: move; border: 2px solid #177462; background: #17887310; }
.selection i { position: absolute; width: 10px; height: 10px; background: white; border: 2px solid #177462; border-radius: 3px; }
.selection i:nth-child(odd) { left: -6px; }
.selection i:nth-child(even) { right: -6px; }
.selection i:nth-child(-n+2) { top: -6px; }
.selection i:nth-child(n+3) { bottom: -6px; }
.selection i::after { content: ''; position: absolute; inset: -9px; }
.selection i[data-corner=nw], .selection i[data-corner=se] { cursor: nwse-resize; }
.selection i[data-corner=ne], .selection i[data-corner=sw] { cursor: nesw-resize; }
.tools { border-top: 1px solid var(--line); }
.key { display: inline-flex; gap: 5px; align-items: center; }
.key::before { content: ''; width: 16px; border-top: 2px solid #177462; }
.previous::before { border-top: 2px dashed #a26139; }
details { margin-left: auto; color: var(--ink-soft); }
details[open] { flex-basis: 100%; }
summary { cursor: pointer; padding: 7px 3px; }
.bounds { display: grid; grid-template-columns: repeat(4, minmax(0, 1fr)); gap: 8px; margin-top: 6px; }
.bounds label { display: grid; gap: 4px; }
.bounds input { width: 100%; }
.preview-mat { background: var(--paper); }
.result { position: relative; max-width: 100%; overflow: hidden; box-shadow: 0 2px 8px #38473522; }
.result img { position: absolute; max-width: none; height: auto; }
p { font-size: 13px; color: var(--ink-muted); }
.mat p { color: white; text-align: center; }
@media (max-width: 780px) {
  .crop-layout { grid-template-columns: minmax(0, 1fr); gap: 0; }
  .mobile-views { display: grid; grid-template-columns: 1fr 1fr; border: 1px solid var(--line); border-radius: 10px 10px 0 0; overflow: hidden; }
  .mobile-views button { min-height: 44px; border: 0; border-bottom: 2px solid transparent; border-radius: 0; font-size: 14px; }
  .mobile-views button[aria-pressed=true] { color: var(--color-brand); border-color: var(--color-brand); background: var(--tint); font-weight: 650; }
  .canvas-card, .result-card { border-radius: 0 0 10px 10px; border-top: 0; }
  [data-panel=source] .result-card, [data-panel=preview] .canvas-card { display: none; }
  .canvas-card header > strong { display: none; }
  .selectors { width: 100%; align-items: center; }
  .selectors button { margin-left: auto; }
  .view-tools button, .selectors button, select, input, summary { min-height: 44px; }
  summary { display: list-item; align-content: center; }
  .bounds { grid-template-columns: repeat(2, minmax(0, 1fr)); }
  .mat, .preview-mat { min-height: 160px; padding: 18px 12px; }
}
/* A single canvas fills the phone dialog. The stage itself is the image's
   coordinate system in both layouts, including when zoomed and scrolled. */
.fullscreen {
  display: grid; position: relative; width: 100%; height: 100%; gap: 0; align-items: stretch;
  grid-template: "head" auto "message" auto "canvas" minmax(0, 1fr) "tools" auto / minmax(0, 1fr);
  color: #f4f6f8; background: #0e1724;
}
.canvas-head, .canvas-tools { display: flex; align-items: center; color: #f4f6f8; background: #172331; }
.canvas-head { grid-area: head; flex-wrap: nowrap; gap: 6px; justify-content: start; min-height: 54px; padding: max(4px, env(safe-area-inset-top)) max(12px, env(safe-area-inset-right)) 4px max(5px, env(safe-area-inset-left)); border-color: #ffffff20; }
.canvas-head button, .canvas-tools button { min-height: 44px; background: transparent; color: inherit; border: 0; cursor: pointer; }
.fullscreen svg { width: 20px; height: 20px; fill: none; stroke: currentColor; stroke-width: 1.7; stroke-linecap: round; stroke-linejoin: round; }
.canvas-back { display: grid; place-items: center; flex: none; width: 44px; }
.source-menu { display: grid; align-content: center; min-width: 0; padding: 0; text-align: left; }
.source-menu strong { overflow: hidden; text-overflow: ellipsis; white-space: nowrap; font: 650 16px/1.35 var(--font-sans); }
.source-menu span { color: #b3c1d0; font-size: 12px; }
.canvas-head .save-crop { margin-left: auto; flex: none; padding-inline: 13px; border-radius: 8px; color: #104937; background: #c3f3df; font-weight: 700; }
.canvas-head .save-crop:disabled { background: #30404d; color: #afc1cd; cursor: default; }
.fullscreen .canvas-card, .fullscreen .result-card {
  grid-area: canvas; display: grid; grid-template-rows: auto minmax(0, 1fr) auto;
  min-height: 0; min-width: 0; border: 0; border-radius: 0; background: #0e1724;
}
.fullscreen .canvas-card header { grid-row: 1; }
.fullscreen .canvas-card .tools { grid-row: 3; background: var(--paper-high); color: var(--ink); }
.fullscreen .canvas-card .key { display: none; }
.fullscreen .canvas-card details { margin: 0; }
.fullscreen .canvas-card.settings { overflow: auto; }
.fullscreen .canvas-card.settings .tools { max-height: 48dvh; overflow: auto; }
.fullscreen .result-card { grid-template-rows: minmax(0, 1fr); padding: 8px; }
.fullscreen .result-card header, .fullscreen[data-panel=source] .result-card, .fullscreen[data-panel=preview] .canvas-card { display: none; }
.fullscreen .mat, .fullscreen .preview-mat { container-type: size; min-height: 0; max-height: none; min-width: 0; padding: 0; background: #0e1724; }
.fullscreen .mat { grid-row: 2; display: flex; overflow: auto; overscroll-behavior: contain; }
.fullscreen .mat p { margin: auto; padding: 16px; color: white; }
.fullscreen .mat p button { color: var(--ink); }
.fullscreen .stage { flex: none; margin: auto; overflow: hidden; max-width: none; width: min(calc(100cqw - 12px), calc((100cqh - 12px) * var(--source-aspect))); }
.fullscreen .zoomed .stage { width: min(calc(200cqw - 24px), calc((200cqh - 24px) * var(--source-aspect))); }
.fullscreen .stage img { width: 100%; max-height: none; }
.fullscreen .old { display: none; }
.fullscreen .selection { border: 1.5px solid #0d8068; background: transparent; box-shadow: 0 0 0 200vmax #101b2c4d; }
.fullscreen .selection i { width: 15px; height: 15px; background: transparent; border: solid #50e6b7; border-radius: 1px; filter: drop-shadow(0 0 1px #063d32); }
.fullscreen .selection i::after { inset: -12px; }
.fullscreen i[data-corner=nw] { top: -2px; left: -2px; border-width: 4px 0 0 4px; }
.fullscreen i[data-corner=ne] { top: -2px; right: -2px; border-width: 4px 4px 0 0; }
.fullscreen i[data-corner=sw] { bottom: -2px; left: -2px; border-width: 0 0 4px 4px; }
.fullscreen i[data-corner=se] { bottom: -2px; right: -2px; border-width: 0 4px 4px 0; }
.canvas-tools { grid-area: tools; justify-content: space-around; border-top: 1px solid #ffffff20; padding: 4px 8px max(4px, env(safe-area-inset-bottom)); }
.canvas-tools button { display: grid; place-content: center; justify-items: center; gap: 2px; width: 23%; height: 48px; border-radius: 8px; font-size: 12px; color: #ccd7e2; }
.canvas-tools button[aria-pressed=true] { background: #24433f; color: #a5f2d2; }
.canvas-message { grid-area: message; padding: 8px 12px; color: #fff2cc; background: #453a24; }
@media (orientation: landscape) and (max-height: 500px) {
  .fullscreen { grid-template: "head head" auto "message message" auto "canvas tools" minmax(0, 1fr) / minmax(0, 1fr) auto; }
  .canvas-head { min-height: 44px; padding-block: 0; }
  .canvas-tools { flex-direction: column; padding-inline-end: max(8px, env(safe-area-inset-right)); border-left: 1px solid #ffffff20; border-top: 0; }
  .canvas-tools button { width: 48px; }
}
</style>
