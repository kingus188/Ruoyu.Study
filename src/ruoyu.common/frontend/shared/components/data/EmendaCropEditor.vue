<template>
  <fieldset class="crop-editor">
    <legend>裁切预览</legend>
    <label>题图片段 <select v-model.number="part"><option v-for="(_, index) in regions" :key="index" :value="index">第 {{ index + 1 }} 部分</option></select></label>
    <template v-if="region">
      <label>框选原图 <select :value="region.sourceId" @change="changeSource"><option v-for="(source, index) in sources" :key="source.id" :value="source.id">原图 {{ index + 1 }}</option></select></label>
      <p>在原图上拖动重画，或输入边界比例。虚线是原框，实线是当前草稿。</p>
      <div v-if="image?.url" class="stage" @pointerdown="start" @pointermove="move" @pointerup="finish" @pointercancel="cancel" @lostpointercapture="cancel">
        <img :src="image.url" alt="用于重新框选的原图" draggable="false" />
        <span v-if="original && original.sourceId === region.sourceId" class="box old" :style="position(original)" />
        <span class="box" :style="position(preview || region)" />
      </div>
      <p v-else role="status">{{ image?.loading ? '正在读取原图…' : image?.error || '原图尚未读取。' }}
        <button v-if="!image?.loading" type="button" @click="emit('load', region.sourceId)">读取原图</button>
      </p>
      <div class="bounds"><label v-for="edge in edges" :key="edge.key">{{ edge.label }}
        <input type="number" min="0" max="1" step="0.001" :value="region[edge.key]" @change="setEdge(edge.key, $event)" />
      </label></div>
      <div v-if="image?.url && ratio" class="result" :style="{ aspectRatio: ratio, width: ratio * 150 + 'px' }">
        <img :src="image.url" alt="当前裁切效果" :style="{ width: 100/(region.x1-region.x0)+'%', left: -100*region.x0/(region.x1-region.x0)+'%', top: -100*region.y0/(region.y1-region.y0)+'%' }" />
      </div>
    </template>
  </fieldset>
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
const ratio = computed(() => {
  const box = region.value, page = source.value
  return box && page && (box.x1-box.x0)*page.width / ((box.y1-box.y0)*page.height)
})
const edges = [{ key: 'x0', label: '左' }, { key: 'y0', label: '上' }, { key: 'x1', label: '右' }, { key: 'y1', label: '下' }] as const
const preview = ref<EmendaRegion>()
let drag: { pointerId: number; x: number; y: number } | undefined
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
  const input = event.target as HTMLInputElement, value = input.valueAsNumber, old = region.value!
  const box = { ...old, [key]: value }
  if (Number.isFinite(value) && value >= 0 && value <= 1 && box.x0 < box.x1 && box.y0 < box.y1) update(box)
  else input.value = String(old[key])
}
function point(event: PointerEvent) {
  const rect = (event.currentTarget as HTMLElement).getBoundingClientRect()
  return { x: Math.min(1, Math.max(0, (event.clientX - rect.left) / rect.width)), y: Math.min(1, Math.max(0, (event.clientY - rect.top) / rect.height)) }
}
function start(event: PointerEvent) {
  if (drag || event.button !== 0) return
  const stage = event.currentTarget as HTMLElement
  stage.setPointerCapture(event.pointerId)
  drag = { ...point(event), pointerId: event.pointerId }
}
function move(event: PointerEvent) {
  if (!drag || drag.pointerId !== event.pointerId || !region.value) return
  const end = point(event)
  preview.value = { sourceId: region.value.sourceId, x0: Math.min(drag.x, end.x), x1: Math.max(drag.x, end.x), y0: Math.min(drag.y, end.y), y1: Math.max(drag.y, end.y) }
}
function finish(event: PointerEvent) {
  if (drag?.pointerId !== event.pointerId) return
  move(event); if (preview.value) update(preview.value); cancel()
}
function cancel() { drag = undefined; preview.value = undefined }
</script>
<style scoped>
.crop-editor { min-width: 0; display: grid; gap: 10px; border: 1px solid var(--line); }
.stage { position: relative; width: fit-content; max-width: 100%; touch-action: none; cursor: crosshair; }
.stage img { display: block; max-width: 100%; height: auto; user-select: none; }
.box { pointer-events: none; position: absolute; box-sizing: border-box; border: 2px solid #00665e; background: #0087771c; }
.old { border: 2px dashed #982d27; background: none; }
.bounds { display: flex; flex-wrap: wrap; gap: 8px; }
.bounds input { width: 6em; }
.result { position: relative; max-width: 100%; justify-self: start; overflow: hidden; }
.result img { position: absolute; max-width: none; height: auto; }
</style>
