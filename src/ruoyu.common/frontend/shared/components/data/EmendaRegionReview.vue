<template>
  <EmendaCropEditor v-if="drawing && region" fullscreen :title="heading" save-label="使用选区" source-label="调整选区" back-label="返回编辑"
    :regions="[region]" :originals="original ? [original] : []" :sources="sources" :images="images" :busy="busy"
    :can-save="hasArea" @back="backFromCanvas" @load="emit('load', $event)" @change="changeRegion" @save="drawing = false" />
  <section v-else class="region-review" :aria-label="heading">
    <header><div><small>本次上传</small><h2 class="dialog-title">{{ heading }}</h2></div><button type="button" :disabled="busy" @click="emit('back')">返回</button></header>
    <div class="body">
      <label v-if="regions.length > 1">选择裁图
        <select v-model.number="part" :disabled="busy" @change="changePart"><option v-for="(_, i) in regions" :key="i" :value="i">裁图 {{ i + 1 }}</option></select>
      </label>
      <section v-if="beforeImage && ready" class="before"><strong>已保存的裁图</strong>
        <img :src="beforeImage" alt="修改前的裁图" />
      </section>
      <div class="caption"><strong>原图 {{ sources.findIndex(s => s.id === region?.sourceId) + 1 }} · 当前选区</strong>
        <button type="button" :disabled="busy" @click="drawing = true">调整选区</button></div>
      <div v-if="region && source && hasArea && image?.url" class="preview" :style="{ aspectRatio: source.width * (region.x1-region.x0) / (source.height * (region.y1-region.y0)) }">
        <img :src="image.url" alt="选区中的题干和原作答" :style="{ width: 100/(region.x1-region.x0)+'%', left:-100*region.x0/(region.x1-region.x0)+'%', top:-100*region.y0/(region.y1-region.y0)+'%' }" />
      </div>
      <button v-if="!image?.url" type="button" :disabled="busy || image?.loading" @click="region && emit('load', region.sourceId)">读取原图</button>
      <button v-if="options.canAnalyzeRegion" type="button" class="ai" :disabled="busy || !image?.url" @click="analyze">
        {{ busy ? '处理中…' : 'AI 调整这张裁图' }}
      </button>
      <p v-if="feedback" role="status">{{ feedback }}</p>
      <p v-if="error" role="alert">{{ error }}</p>
    </div>
    <footer><button type="button" class="save" :disabled="busy || !ready" @click="save">保存并返回</button></footer>
  </section>
</template>
<script setup lang="ts">
import { computed, ref, watch } from 'vue'
import type { AnalyzeRegion, EmendaImageState, EmendaOptions, EmendaQuestionView, EmendaRegion, EmendaSource, EmendaSuggestion } from '../../types/emenda'
import type { Adjustment } from '../../composables/useEmendaWorkspace'
import EmendaCropEditor from './EmendaCropEditor.vue'

const props = defineProps<{ view: EmendaQuestionView; options: EmendaOptions; sources: EmendaSource[]; images: Record<string, EmendaImageState>;
  version: number; busy: boolean; error?: string; analyzeRegion: AnalyzeRegion; adjust: (id: string, command: Adjustment) => Promise<EmendaSuggestion | undefined> }>()
const emit = defineEmits<{ load: [id: string]; back: [] }>()
const heading = computed(() => '第 ' + (props.view.question.questionNumber || '—') + ' 题 · AI 调框')
const part = ref(0), drawing = ref(false), feedback = ref('')
const regions = ref<EmendaRegion[]>(props.view.question.regions.map(region => ({ ...region })))
const region = computed(() => regions.value[part.value]), original = computed(() => props.view.question.regions[part.value])
const source = computed(() => props.sources.find(s => s.id === region.value?.sourceId))
const beforeImage = computed(() => props.images['crop:' + props.version + ':' + props.view.question.id + ':' + part.value + '@small']?.url)
const image = computed(() => props.images['source:' + region.value?.sourceId])
const hasArea = computed(() => !!region.value && region.value.x1 > region.value.x0 && region.value.y1 > region.value.y0)
const ready = computed(() => hasArea.value && JSON.stringify(regions.value) !== JSON.stringify(props.view.question.regions))
watch(() => region.value?.sourceId, id => { if (id) emit('load', id) }, { immediate:true })
function changePart() { feedback.value = '' }
function changeRegion(boxes: EmendaRegion[]) {
  if (!boxes[0]) return
  regions.value[part.value] = boxes[0]
  feedback.value = ''
}
function backFromCanvas() { if (hasArea.value) drawing.value = false; else emit('back') }
async function analyze() {
  if (!region.value || props.busy) return
  const result = await props.analyzeRegion(props.view.question.id, region.value)
  if (!result) return
  const q = result.question
  if (!q || !result.region) { feedback.value = '未识别出与选区匹配的题目，可调整选区或手动处理。'; return }
  changeRegion([result.region])
  feedback.value = !ready.value ? 'AI 建议与当前裁图一致。' : 'AI 建议已显示，请核对后保存。'
}
function save() {
  if (props.busy || !ready.value) return
  void props.adjust(props.view.question.id, { kind:'recrop', regions:regions.value })
}
</script>
<style scoped>
.region-review { display:flex; flex-direction:column; height:100%; min-height:0; color:var(--ink); background:var(--paper); }
header, footer, .body { padding:14px clamp(14px,4vw,32px); } header, .caption { display:flex; align-items:center; gap:10px; justify-content:space-between; }
header,footer { background:var(--paper-high); border-block:1px solid var(--line); } header h2 { margin:0; } small { color:var(--ink-muted); }
.body { flex:1; min-height:0; overflow:auto; } .body > * { margin-bottom:12px; } .preview { position:relative; overflow:hidden; width:100%; max-width:680px; background:white; } .preview img { position:absolute; max-width:none; }
button, input, select, textarea { font:inherit; border-radius:6px; border:1px solid var(--line); padding:8px; color:var(--ink); background:var(--paper-high); min-height:44px; }
button { cursor:pointer; } button:disabled { opacity:.55; } label { display:grid; gap:4px; min-width:0; }
.before img { display:block; width:100%; margin-top:6px; } .before strong,.caption strong { font-size:14px; }
.save { background:var(--color-brand); color:white; width:100%; font-weight:600; } footer { padding-bottom:max(14px,env(safe-area-inset-bottom)); } .ai { color:var(--color-brand); font-weight:600; }
</style>
