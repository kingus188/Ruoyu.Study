<template>
  <section v-if="region" class="crop-layout" :data-panel="panel" aria-label="调整裁切范围">
    <div class="mobile-views" role="group" aria-label="裁切视图">
      <button type="button" :aria-pressed="panel === 'source'" @click="panel = 'source'">原图框选</button>
      <button type="button" :aria-pressed="panel === 'preview'" @click="panel = 'preview'">裁切预览</button>
    </div>
    <div class="canvas-card">
      <header><strong>原始照片</strong><div class="selectors">
        <select v-if="regions.length > 1" v-model.number="part" aria-label="题图片段"><option v-for="(_, index) in regions" :key="index" :value="index">片段 {{ index + 1 }}</option></select>
        <select :value="region.sourceId" aria-label="框选原图" @change="changeSource"><option v-for="(entry, index) in sources" :key="entry.id" :value="entry.id">原图 {{ index + 1 }}</option></select>
        <button v-if="image?.url" type="button" :aria-pressed="zoomed" @click="toggleZoom">{{ zoomed ? '适合窗口' : '放大原图' }}</button>
      </div></header>
      <div v-if="zoomed" class="view-tools" role="group" aria-label="放大后的手势">
          <button type="button" :aria-pressed="panning" @click="panning = true">平移查看</button>
          <button type="button" :aria-pressed="!panning" @click="panning = false">编辑选框</button>
      </div>
      <div ref="mat" class="mat" :class="{ zoomed, panning }" :tabindex="zoomed ? 0 : undefined">
        <div v-if="image?.url" class="stage" @pointerdown="start" @pointermove="move" @pointerup="finish" @pointercancel="cancel" @lostpointercapture="cancel">
          <img :src="image.url" alt="用于重新框选的原图" draggable="false" />
          <span v-if="original && original.sourceId === region.sourceId" class="box old" :style="position(original)" />
          <span class="box selection" :style="position(displayBox!)"><i v-for="corner in ['nw','ne','sw','se']" :key="corner" :data-corner="corner" /></span>
        </div>
        <p v-else role="status">{{ image?.loading ? '正在读取原图…' : image?.error || '原图尚未读取。' }} <button v-if="!image?.loading" type="button" @click="emit('load', region.sourceId)">读取原图</button></p>
      </div>
      <div class="tools"><span class="key previous">已保存</span><span class="key current">当前选框</span>
        <details><summary>精确微调</summary><div class="bounds"><label v-for="edge in edges" :key="edge.key">{{ edge.label }}（%）
          <input type="number" min="0" max="100" step="0.1" :value="Number((region[edge.key]*100).toFixed(2))" @change="setEdge(edge.key, $event)" />
        </label></div></details>
      </div>
    </div>
    <section class="result-card"><header><strong>裁切结果</strong><span>实时预览</span></header>
      <div class="preview-mat">
        <div v-if="image?.url && ratio && displayBox" class="result" :style="{ aspectRatio: ratio, width: ratio * 240 + 'px' }">
          <img :src="image.url" alt="当前裁切效果" :style="{ width: 100/(displayBox.x1-displayBox.x0)+'%', left: -100*displayBox.x0/(displayBox.x1-displayBox.x0)+'%', top: -100*displayBox.y0/(displayBox.y1-displayBox.y0)+'%' }" />
        </div><p v-else>读取照片后显示预览</p>
      </div>
    </section>
  </section>
</template>
<script setup lang="ts">
import { computed, nextTick, ref, watch } from 'vue'
import type { EmendaRegion, EmendaSource, EmendaImageState } from '../../types/emenda'
const props = defineProps<{ regions: EmendaRegion[]; originals: EmendaRegion[]; sources: EmendaSource[]; images: Record<string, EmendaImageState> }>()
const emit = defineEmits<{ change: [regions: EmendaRegion[]]; load: [sourceId: string] }>()
const part = ref(0)
const mat = ref<HTMLElement>()
const zoomed = ref(false)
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
  surface.scrollTo({
    left: stage.clientWidth * (box.x0 + box.x1) / 2 - surface.clientWidth / 2,
    top: stage.clientHeight * (box.y0 + box.y1) / 2 - surface.clientHeight / 2,
  })
}
const panel = ref<'source' | 'preview'>('source')
const region = computed(() => props.regions[part.value])
const original = computed(() => props.originals[part.value])
const source = computed(() => props.sources.find(entry => entry.id === region.value?.sourceId))
const image = computed(() => props.images['source:' + region.value?.sourceId])
const preview = ref<EmendaRegion>(), displayBox = computed(() => preview.value || region.value)
const ratio = computed(() => {
  const box = displayBox.value, page = source.value
  return box && page && (box.x1-box.x0)*page.width / ((box.y1-box.y0)*page.height)
})
const edges = [{ key: 'x0', label: '左' }, { key: 'y0', label: '上' }, { key: 'x1', label: '右' }, { key: 'y1', label: '下' }] as const
let pan: { pointerId: number; x: number; y: number; left: number; top: number } | undefined
let drag: { pointerId: number; x: number; y: number; action: string; initial: EmendaRegion } | undefined
watch(() => region.value?.sourceId, id => { cancel(); if (id) emit('load', id) }, { immediate: true })
function position(box: EmendaRegion) {
  return { left: box.x0 * 100 + '%', top: box.y0 * 100 + '%', width: (box.x1 - box.x0) * 100 + '%', height: (box.y1 - box.y0) * 100 + '%' }
}
function update(box: EmendaRegion) {
  if (box.x0 < box.x1 && box.y0 < box.y1) emit('change', props.regions.map((old, index) => index === part.value ? box : old))
}
function changeSource(event: Event) {
  update({ sourceId: (event.target as HTMLSelectElement).value, x0: 0, y0: 0, x1: 1, y1: 1 })
}
function setEdge(key: 'x0' | 'y0' | 'x1' | 'y1', event: Event) {
  const input = event.target as HTMLInputElement, value = input.valueAsNumber / 100, old = region.value!
  const box = { ...old, [key]: value }
  if (Number.isFinite(value) && value >= 0 && value <= 1 && box.x0 < box.x1 && box.y0 < box.y1) update(box)
  else input.value = String(Number((old[key]*100).toFixed(2)))
}
function point(event: PointerEvent) {
  const rect = (event.currentTarget as HTMLElement).getBoundingClientRect()
  return { x: Math.min(1, Math.max(0, (event.clientX - rect.left) / rect.width)), y: Math.min(1, Math.max(0, (event.clientY - rect.top) / rect.height)) }
}
function start(event: PointerEvent) {
  if (drag || pan || event.button !== 0 || !region.value) return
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
</style>
