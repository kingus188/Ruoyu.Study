<template>
  <EmendaCropEditor v-if="drawing && region" fullscreen :adding="!view" :title="heading" save-label="使用选区" :source-label="view ? '调整选区' : '框选整道题'" back-label="返回编辑"
    :regions="[region]" :originals="original ? [original] : []" :sources="sources" :images="images" :busy="busy"
    :can-save="hasArea" @back="backFromCanvas" @load="emit('load', $event)" @change="changeRegion" @save="drawing = false" />
  <section v-else class="region-review" :aria-label="heading">
    <header><div><small>本次上传</small><h2 class="dialog-title">{{ heading }}</h2></div><button type="button" :disabled="busy" @click="emit('back')">返回</button></header>
    <div class="body">
      <label v-if="view && regions.length > 1">选择裁图
        <select v-model.number="part" :disabled="busy" @change="changePart"><option v-for="(_, i) in regions" :key="i" :value="i">裁图 {{ i + 1 }}</option></select>
      </label>
      <section v-if="view && beforeImage && ready" class="before"><strong>已保存的裁图</strong>
        <img :src="beforeImage" alt="修改前的裁图" />
      </section>
      <div class="caption"><strong>原图 {{ sources.findIndex(s => s.id === region?.sourceId) + 1 }} · 当前选区</strong>
        <button type="button" :disabled="busy" @click="drawing = true">调整选区</button></div>
      <div v-if="region && source && hasArea && image?.url" class="preview" :style="{ aspectRatio: source.width * (region.x1-region.x0) / (source.height * (region.y1-region.y0)) }">
        <img :src="image.url" alt="选区中的题干和原作答" :style="{ width: 100/(region.x1-region.x0)+'%', left:-100*region.x0/(region.x1-region.x0)+'%', top:-100*region.y0/(region.y1-region.y0)+'%' }" />
      </div>
      <button v-if="!image?.url" type="button" :disabled="busy || image?.loading" @click="region && emit('load', region.sourceId)">读取原图</button>
      <button v-if="options.canAnalyzeRegion" type="button" class="ai" :disabled="busy || !image?.url" @click="analyze">
        {{ busy ? '处理中…' : view ? 'AI 调整这张裁图' : 'AI 辅助填写' }}
      </button>
      <p v-if="feedback" role="status">{{ feedback }}</p>
      <div v-if="!view" class="fields">
        <div class="pair"><label>学科<select v-model.number="draft.subject" :disabled="busy"><option disabled :value="0">选择学科</option><option v-for="n in allowedSubjects" :key="n" :value="n">{{ subjectNames[n] }}</option></select></label>
          <label>题号（选填）<input v-model.trim="draft.questionNumber" maxlength="64" :disabled="busy" /></label></div>
        <label>题目<textarea v-model.trim="draft.statement" rows="2" maxlength="8000" :disabled="busy" /></label>
        <div class="pair"><label>原作答<textarea v-model.trim="draft.studentAnswer" rows="2" maxlength="8000" :disabled="busy" /></label>
          <label>参考答案<textarea v-model.trim="draft.referenceAnswer" rows="2" maxlength="16000" :disabled="busy" /></label></div>
        <label>判错依据<textarea v-model.trim="draft.evidence" rows="2" maxlength="16000" :disabled="busy" /></label>
      </div>
      <p v-if="error" role="alert">{{ error }}</p>
    </div>
    <footer><button type="button" class="save" :disabled="busy || !ready" @click="save">保存并返回</button></footer>
  </section>
</template>
<script setup lang="ts">
import { computed, reactive, ref, watch } from 'vue'
import type { AnalyzeRegion, EmendaImageState, EmendaOptions, EmendaQuestionView, EmendaRegion, EmendaSource, EmendaSuggestion } from '../../types/emenda'
import type { Adjustment } from '../../composables/useEmendaWorkspace'
import EmendaCropEditor from './EmendaCropEditor.vue'

const props = defineProps<{ view?: EmendaQuestionView; options: EmendaOptions; sources: EmendaSource[]; images: Record<string, EmendaImageState>;
  version: number; busy: boolean; error?: string; analyzeRegion: AnalyzeRegion; adjust: (id: string | null, command: Adjustment) => Promise<EmendaSuggestion | undefined> }>()
const emit = defineEmits<{ load: [id: string]; back: [] }>()
const heading = computed(() => props.view ? '第 ' + (props.view.question.questionNumber || '—') + ' 题 · AI 调框' : '补录漏题')
const part = ref(0), drawing = ref(!props.view), feedback = ref('')
const regions = ref<EmendaRegion[]>(props.view?.question.regions.map(r => ({ ...r })) ||
  (props.sources[0] ? [{ sourceId: props.sources[0].id, x0:0, y0:0, x1:0, y1:0 }] : []))
const region = computed(() => regions.value[part.value]), original = computed(() => props.view?.question.regions[part.value])
const source = computed(() => props.sources.find(s => s.id === region.value?.sourceId))
const beforeImage = computed(() => props.view && props.images['crop:' + props.version + ':' + props.view.question.id + ':' + part.value + '@small']?.url)
const image = computed(() => props.images['source:' + region.value?.sourceId])
const hasArea = computed(() => !!region.value && region.value.x1 > region.value.x0 && region.value.y1 > region.value.y0)
const subjectNames = ['', '语文','数学','英语','物理','化学','生物','历史','地理','政治']
const allowedSubjects = props.options.editableSubjects || [1,2,3,4,5,6,7,8,9]
const emptyDraft = () => ({ questionNumber:'', subject:allowedSubjects.length === 1 ? allowedSubjects[0]! : 0, statement:'', studentAnswer:'', referenceAnswer:'', evidence:'' })
const draft = reactive(emptyDraft())
const ready = computed(() => hasArea.value && (props.view ? JSON.stringify(regions.value) !== JSON.stringify(props.view.question.regions) :
  draft.subject && draft.statement && draft.studentAnswer && draft.referenceAnswer && draft.evidence))
watch(() => region.value?.sourceId, id => { if (id) emit('load', id) }, { immediate:true })
function changePart() { feedback.value = '' }
function changeRegion(boxes: EmendaRegion[]) {
  if (!boxes[0]) return
  if (!props.view && JSON.stringify(region.value) !== JSON.stringify(boxes[0])) Object.assign(draft, emptyDraft())
  regions.value[part.value] = boxes[0]
  feedback.value = ''
}
function backFromCanvas() { if (hasArea.value) drawing.value = false; else emit('back') }
async function analyze() {
  if (!region.value || props.busy) return
  const result = await props.analyzeRegion(props.view?.question.id ?? null, region.value)
  if (!result) return
  const q = result.question
  if (!q || !result.region) { feedback.value = '未识别出与选区匹配的题目，可调整选区或手动处理。'; return }
  if (!props.view && q.outcome !== 'incorrect') {
    feedback.value = q.outcome === 'correct' ? 'AI 识别为正确，未填入错题。' : '原作答不足以判错，请核对原图。'
    return
  }
  if (props.view) changeRegion([result.region])
  else Object.assign(draft, { subject:q.subject, questionNumber:q.questionNumber || '', statement:q.statement,
    studentAnswer:q.studentAnswer || '', referenceAnswer:q.referenceAnswer, evidence:q.evidence })
  feedback.value = props.view && !ready.value ? 'AI 建议与当前裁图一致。' : 'AI 建议已显示，请核对后保存。'
}
function save() {
  if (props.busy || !ready.value) return
  if (props.view) void props.adjust(props.view.question.id, { kind:'recrop', regions:regions.value })
  else void props.adjust(null, { kind:'missing-question', ...draft, questionNumber:draft.questionNumber || null, regions:regions.value })
}
</script>
<style scoped>
.region-review { display:flex; flex-direction:column; height:100%; min-height:0; color:var(--ink); background:var(--paper); }
header, footer, .body { padding:14px clamp(14px,4vw,32px); } header, .caption, .pair { display:flex; align-items:center; gap:10px; justify-content:space-between; }
header,footer { background:var(--paper-high); border-block:1px solid var(--line); } header h2 { margin:0; } small { color:var(--ink-muted); }
.body { flex:1; min-height:0; overflow:auto; } .body > *,.fields { margin-bottom:12px; } .preview { position:relative; overflow:hidden; width:100%; max-width:680px; background:white; } .preview img { position:absolute; max-width:none; }
button, input, select, textarea { font:inherit; border-radius:6px; border:1px solid var(--line); padding:8px; color:var(--ink); background:var(--paper-high); min-height:44px; }
button { cursor:pointer; } button:disabled { opacity:.55; } label { display:grid; gap:4px; min-width:0; } textarea { resize:vertical; } .fields { display:grid; gap:10px; } .pair { align-items:start; } .pair label { flex:1; }
.before img { display:block; width:100%; margin-top:6px; } .before strong,.caption strong { font-size:14px; }
.save { background:var(--color-brand); color:white; width:100%; font-weight:600; } footer { padding-bottom:max(14px,env(safe-area-inset-bottom)); } .ai { color:var(--color-brand); font-weight:600; }
</style>
