<template>
  <div v-if="view.images.length || editable" class="crop-parts">
    <div v-if="parts.length" class="crop-grid">
      <figure v-for="(part, index) in parts" :key="index">
        <button v-if="part?.url" type="button" class="crop-frame" :aria-label="`查看第 ${index + 1} 张裁图大图`" @click="previewPart(index)">
          <img :src="part.url" :alt="partLabel(index)" />
          <PhotoZoomIcon badge />
        </button>
        <div v-else class="crop-frame placeholder" :aria-busy="part?.loading">
          <span v-if="part?.loading" role="status">正在加载…</span>
          <template v-else><span :title="part?.error">裁图未加载</span><button type="button" @click="emit('retry', index)">重试此部分</button></template>
        </div>
        <p v-if="fullParts[index]?.error" role="alert">裁图原图加载失败，请再次点图重试。</p>
        <figcaption>裁图 {{ index + 1 }} <button v-if="editable && part?.url" type="button" class="crop-link" :disabled="busy"
          :aria-label="`修改第 ${index + 1} 张裁图`" @click="open(index)">修改裁图</button></figcaption>
      </figure>
    </div>
    <dialog v-if="preview" ref="lightbox" class="part-dialog" aria-label="错题裁图大图" @close="viewing = false; preview = null">
      <ImagePreview inline :visible="viewing" :initial-index="preview.index" :image-urls="preview.urls" @update:visible="lightbox?.close()" />
    </dialog>
    <button v-if="editable" type="button" class="add-crop" :disabled="busy || atLimit" @click="open(view.question.regions.length)">
      {{ atLimit ? '已达 32 张裁图上限' : '＋ 添加裁图' }}
    </button>
    <dialog ref="dialog" class="part-dialog" :aria-label="title" @cancel="onCancel" @close="clearClosedDraft">
      <EmendaCropEditor v-if="draft" fullscreen :adding="adding" :title="title" :regions="[draft]"
        :originals="original ? [original] : []" :sources="sources" :images="images"
        :busy="busy" :can-save="canSave" :message="error" @change="change" @load="emit('load', $event)"
        @back="dialog?.close()" @save="save" />
    </dialog>
  </div>
</template>
<script setup lang="ts">
import PhotoZoomIcon from '../common/PhotoZoomIcon.vue'
import { computed, nextTick, ref, watch } from 'vue'
import EmendaCropEditor from './EmendaCropEditor.vue'
import ImagePreview from './ImagePreview.vue'
import type { Adjustment } from '../../composables/useEmendaWorkspace'
import type { EmendaImageSize, EmendaImageState, EmendaQuestionView, EmendaRegion, EmendaSource } from '../../types/emenda'

const props = defineProps<{
  view: EmendaQuestionView; sources: EmendaSource[]; images: Record<string, EmendaImageState>
  editable: boolean; busy: boolean; error: string
  cropKey: (id: string, index: number, size?: EmendaImageSize) => string
  loadCrop: (id: string, index: number, size?: EmendaImageSize) => Promise<void>
  adjust: (id: string, command: Adjustment) => Promise<unknown>
}>()
const emit = defineEmits<{ load: [id: string]; retry: [index: number] }>()
const dialog = ref<HTMLDialogElement>()
const index = ref(0), draft = ref<EmendaRegion | null>(null)
const original = computed(() => props.view.question.regions[index.value])
const adding = computed(() => index.value === props.view.question.regions.length)
const atLimit = computed(() => props.view.question.regions.length >= 32)
// Cards show the small variant; the lightbox loads full crops on demand.
const parts = computed(() => props.view.images.map((_, i) => props.images[props.cropKey(props.view.question.id, i, 'small')]))
const fullParts = computed(() => props.view.images.map((_, i) => props.images[props.cropKey(props.view.question.id, i)]))
const lightbox = ref<HTMLDialogElement>()
const viewing = ref(false)
const preview = ref<{ urls: string[]; index: number } | null>(null)
async function previewPart(target: number) {
  if (!parts.value[target]?.url) return
  await Promise.all(props.view.images.map((_, i) => props.loadCrop(props.view.question.id, i, 'full')))
  const urls = fullParts.value.map(part => part?.url || '')
  const url = urls[target]
  if (!url) return
  preview.value = urls.every(Boolean) ? { urls, index: target } : { urls: [url], index: 0 }
  await nextTick()
  if (lightbox.value?.isConnected) {
    lightbox.value.showModal()
    viewing.value = true
  }
}
const questionLabel = computed(() => props.view.question.questionNumber ? '第 ' + props.view.question.questionNumber + ' 题' : '当前题目')
const title = computed(() => questionLabel.value + ' · 裁图 ' + (index.value + 1))
const canSave = computed(() => {
  const box = draft.value
  if (!props.editable || !box || box.x0 >= box.x1 || box.y0 >= box.y1) return false
  if (adding.value) return !atLimit.value
  const old = original.value
  return !!old && (old.sourceId !== box.sourceId || old.x0 !== box.x0 || old.y0 !== box.y0 || old.x1 !== box.x1 || old.y1 !== box.y1)
})
function partLabel(i: number) { return `题号 ${props.view.question.questionNumber || '未知'}，部分 ${i + 1}` }
async function open(target: number) {
  if (!props.editable || props.busy || !props.sources.length) return
  index.value = target
  const first = props.sources[0]!
  draft.value = original.value ? { ...original.value } : { sourceId: first.id, x0: 0, y0: 0, x1: 0, y1: 0 }
  await nextTick()
  if (props.editable && dialog.value?.isConnected) dialog.value.showModal()
}
watch(() => props.editable, editable => { if (!editable) dialog.value?.close() })
function clearClosedDraft() { if (!dialog.value?.open) draft.value = null }
function onCancel(event: Event) { if (props.busy) event.preventDefault() }
function change(boxes: EmendaRegion[]) { draft.value = boxes[0] || null }
function save() {
  if (props.busy || !canSave.value || !draft.value) return
  const regions = props.view.question.regions.slice()
  regions[index.value] = { ...draft.value }
  void props.adjust(props.view.question.id, { kind: 'recrop', regions })
}
</script>
<style scoped>
.crop-parts { display: grid; gap: 8px; min-width: 0; }
.crop-grid { --tile-width: 146px; display: grid; grid-template-columns: repeat(auto-fill, minmax(0, var(--tile-width))); gap: 10px; }
figure { margin: 0; min-width: 0; }
figcaption { display: flex; align-items: center; justify-content: space-between; min-height: 32px; color: var(--ink-muted); font-size: 12px; }
.crop-frame { position: relative; display: grid; place-items: center; width: 100%; height: 104px; overflow: hidden; padding: 5px; border: 1px solid var(--line); border-radius: 8px; background: var(--paper); cursor: zoom-in; }
.crop-frame img { display: block; width: 100%; height: 100%; min-height: 0; object-fit: contain; }
.placeholder { align-content: center; gap: 4px; cursor: default; color: var(--ink-muted); font-size: 12px; }
.placeholder button { min-height: 30px; }
button { min-height: 44px; padding: 8px 12px; background: var(--paper-high); font: inherit; color: var(--ink); border: 1px solid var(--line); border-radius: 6px; cursor: pointer; }
button:disabled { opacity: .55; cursor: default; }
.crop-link { min-height: 32px; padding: 0 2px; border: 0; background: transparent; color: var(--color-brand); font-size: 12px; }
.add-crop { justify-self: start; border-style: dashed; background: transparent; color: var(--color-brand); font-weight: 600; }
@media (max-width: 650px) {
  .crop-grid { --tile-width: 126px; gap: 8px; }
  .crop-frame { height: 90px; }
}
.error { color: var(--seal); }
.part-dialog { position: fixed; inset: 0; margin: 0; padding: 0; border: 0; border-radius: 0; width: 100%; max-width: none; height: 100dvh; max-height: none; overflow: hidden; background: #0e1724; }
</style>
