<template>
  <section v-if="region" class="crop-layout" aria-label="调整裁切范围">
    <div class="canvas-card">
      <header><strong>原始照片</strong><div class="selectors">
        <select v-if="regions.length > 1" v-model.number="part" aria-label="题图片段"><option v-for="(_, index) in regions" :key="index" :value="index">片段 {{ index + 1 }}</option></select>
        <select :value="region.sourceId" aria-label="框选原图" @change="changeSource"><option v-for="(entry, index) in sources" :key="entry.id" :value="entry.id">原图 {{ index + 1 }}</option></select>
      </div></header>
      <div class="mat">
        <div v-if="image?.url" class="stage" @pointerdown="start" @pointermove="move" @pointerup="finish" @pointercancel="cancel" @lostpointercapture="cancel">
          <img :src="image.url" alt="用于重新框选的原图" draggable="false" />
          <span v-if="original && original.sourceId === region.sourceId" class="box old" :style="position(original)" />
          <span class="box selection" :style="position(displayBox!)"><i v-for="corner in ['nw','ne','sw','se']" :key="corner" :data-corner="corner" /></span>
        </div>
        <p v-else role="status">{{ image?.loading ? '正在读取原图…' : image?.error || '原图尚未读取。' }} <button v-if="!image?.loading" type="button" @click="emit('load', region.sourceId)">读取原图</button></p>
      </div>
      <div class="tools"><span class="key previous">原范围</span><span class="key current">新范围</span>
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
import { computed, ref, watch } from 'vue'
import type { EmendaRegion, EmendaSource, EmendaImageState } from '../../types/emenda'
const props = defineProps<{ regions: EmendaRegion[]; originals: EmendaRegion[]; sources: EmendaSource[]; images: Record<string, EmendaImageState> }>()
const emit = defineEmits<{ change: [regions: EmendaRegion[]]; load: [sourceId: string] }>()
const part = ref(0)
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
  if (drag || event.button !== 0 || !region.value) return
  const stage = event.currentTarget as HTMLElement
  const target = event.target as HTMLElement
  stage.setPointerCapture(event.pointerId)
  drag = { ...point(event), pointerId: event.pointerId, initial: region.value, action: target.dataset.corner || (target.closest('.selection') ? 'move' : 'draw') }
}
function move(event: PointerEvent) {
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
  if (drag?.pointerId !== event.pointerId) return
  move(event); if (preview.value) update(preview.value); cancel()
}
function cancel() { drag = undefined; preview.value = undefined }
</script>
<style scoped>
.crop-layout { display:grid; grid-template-columns:minmax(0,1.5fr) minmax(0,1fr); gap:14px; min-width:0; align-items:start }
.canvas-card,.result-card { border:1px solid var(--line); border-radius:12px; background:white; overflow:hidden; min-width:0 }
header,.tools { display:flex; align-items:center; gap:10px; padding:10px 14px; flex-wrap:wrap }
header { min-height:48px; justify-content:space-between; border-bottom:1px solid var(--line) }
header strong { font-size:14px } header span { font-size:12px; color:var(--ink-muted) }
.selectors { display:flex; flex-wrap:wrap; gap:4px }
select,input,button { font:inherit; color:var(--ink); border:1px solid var(--line); background:#fff; border-radius:6px; padding:4px; max-width:100% }
select { font-size:12px; min-height:30px }
.mat,.preview-mat { display:grid; grid-template-columns:minmax(0,1fr); place-items:center; min-height:180px; min-width:0; padding:18px 12px; background:#eaece8 }
.mat { background-image:radial-gradient(#c5cbc4 1px, transparent 1px); background-size:9px 9px }
.stage { position:relative; width:fit-content; max-width:100%; touch-action:none; cursor:crosshair; user-select:none; box-shadow:0 2px 8px #293c3020 }
.stage img { display:block; max-width:100%; max-height:45dvh; width:auto; height:auto; user-select:none }
.box { pointer-events:none; position:absolute; box-sizing:border-box }
.selection { border:2px solid #177462; background:#17887312; pointer-events:auto; cursor:move } .old { border:2px dashed #a26139 }
.selection i { position:absolute; width:7px; height:7px; border:1px solid #176650; border-radius:2px; background:white }
.selection i:nth-child(odd){left:-4px}.selection i:nth-child(even){right:-4px}.selection i:nth-child(-n+2){top:-4px}.selection i:nth-child(n+3){bottom:-4px}
.selection i::after { content:''; position:absolute; inset:-7px }.selection i[data-corner=nw],.selection i[data-corner=se]{cursor:nwse-resize}.selection i[data-corner=ne],.selection i[data-corner=sw]{cursor:nesw-resize}
.tools { font-size:12px; min-height:42px; border-top:1px solid var(--line) }
.key { display:inline-flex; gap:5px; align-items:center }
.key::before { content:''; width:17px; border-top:2px solid #177462 }.previous::before { border-top:2px dashed #a26139 }
details { margin-left:auto; color:var(--ink-soft) } details[open] { flex-basis:100% } summary { cursor:pointer }
.bounds { display:grid; grid-template-columns:repeat(4,minmax(0,1fr)); gap:6px; margin-top:8px }
.bounds label { display:grid; gap:4px } .bounds input {width:100%}
.preview-mat { background:var(--paper-high); min-height:180px }
.result { position:relative; max-width:100%; overflow:hidden; box-shadow:0 1px 7px #38473518 }
.result img { position:absolute; max-width:none; height:auto }
p { font-size:13px; color:var(--ink-muted) }
@media (max-width:700px) { .crop-layout {grid-template-columns:minmax(0,1fr)} .mat,.preview-mat { min-height:95px } }
</style>
