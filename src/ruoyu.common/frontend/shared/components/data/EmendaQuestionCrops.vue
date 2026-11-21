<template>
  <div v-if="view.images.length || editable" class="crop-parts">
    <figure v-for="(part, index) in parts" :key="index">
      <figcaption>部分 {{ index + 1 }} / {{ parts.length }}</figcaption>
      <button v-if="part?.url && editable" type="button" class="crop-link" :disabled="busy"
        :aria-label="`修改第 ${index + 1} 张裁图`" @click="open(index)">
        <img :src="part.url" :alt="partLabel(index)" />
        <span aria-hidden="true">修改裁图 ›</span>
      </button>
      <img v-else-if="part?.url" :src="part.url" :alt="partLabel(index)" />
      <p v-else-if="part?.loading">图片读取中…</p>
      <div v-else><p class="error">{{ part?.error || '图片尚未读取' }}</p>
        <button type="button" @click="emit('retry', index)">重试此部分</button>
      </div>
    </figure>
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
import { computed, nextTick, ref, watch } from 'vue'
import EmendaCropEditor from './EmendaCropEditor.vue'
import type { Adjustment } from '../../composables/useEmendaWorkspace'
import type { EmendaImageState, EmendaQuestionView, EmendaRegion, EmendaSource } from '../../types/emenda'

const props = defineProps<{
  view: EmendaQuestionView; sources: EmendaSource[]; images: Record<string, EmendaImageState>
  editable: boolean; busy: boolean; error: string
  cropKey: (id: string, index: number) => string
  adjust: (id: string, command: Adjustment) => Promise<unknown>
}>()
const emit = defineEmits<{ load: [id: string]; retry: [index: number] }>()
const dialog = ref<HTMLDialogElement>()
const index = ref(0), draft = ref<EmendaRegion | null>(null)
const original = computed(() => props.view.question.regions[index.value])
const adding = computed(() => index.value === props.view.question.regions.length)
const atLimit = computed(() => props.view.question.regions.length >= 32)
const parts = computed(() => props.view.images.map((_, i) => props.images[props.cropKey(props.view.question.id, i)]))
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
figure { padding: 10px; border: 1px solid var(--line); border-radius: 6px; background: var(--paper-high); }
figcaption { margin-bottom: 6px; color: var(--ink-muted); font-size: 13px; }
img { display: block; margin: auto; max-width: 100%; height: auto; }
button { min-height: 44px; padding: 8px 12px; background: var(--paper-high); font: inherit; color: var(--ink); border: 1px solid var(--line); border-radius: 6px; cursor: pointer; }
button:disabled { opacity: .55; cursor: default; }
.crop-link { display: grid; gap: 5px; width: 100%; padding: 0; border: 0; background: transparent; }
.crop-link span { justify-self: end; color: var(--color-brand); font-size: 12px; }
.add-crop { border-style: dashed; background: transparent; color: var(--color-brand); font-weight: 600; }
.error { color: var(--seal); }
.part-dialog { position: fixed; inset: 0; margin: 0; padding: 0; border: 0; border-radius: 0; width: 100%; max-width: none; height: 100dvh; max-height: none; overflow: hidden; background: #0e1724; }
</style>
