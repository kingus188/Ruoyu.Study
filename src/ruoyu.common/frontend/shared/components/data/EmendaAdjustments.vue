<template>
  <details class="adjustments" @toggle="expanded = ($event.target as HTMLDetailsElement).open">
    <summary>{{ view ? '调整这道题' : '漏题或识别有误？按说明重新提取' }}</summary>
    <fieldset v-if="expanded" :disabled="busy">
      <legend>{{ view ? '只处理本题，不影响同批其他题' : '核对此次上传' }}</legend>
      <div class="choices">
        <button v-for="choice in choices" :key="choice.key" type="button" :aria-pressed="mode === choice.key" @click="mode = choice.key">{{ choice.label }}</button>
      </div>
      <template v-if="mode === 'recrop' && view">
        <EmendaCropEditor v-if="canRead" :regions="regions" :originals="view.question.regions" :sources="sources" :images="images" @change="regions = $event" @load="emit('load', $event)" />
        <p v-else>本门户尚未开放原图重框。</p>
        <button type="button" :disabled="!canRead || !options.canReviseQuestion || !cropChanged" @click="send({ kind: 'recrop', regions })">保存裁切，不确认错题</button>
      </template>
      <template v-if="mode === 'suggest'">
        <label v-if="!view && !reviewer">处理范围
          <select v-model="scope" @change="clearSuggestion"><option value="location">只处理说明指出的位置</option><option value="batch">重新提取整次上传</option></select>
        </label>
        <label>请描述需要改哪里
          <textarea v-model.trim="instruction" maxlength="2000" placeholder="例如：第 12 题的解答延续到第二张图上半页，到第 13 题前为止。" />
        </label>
        <button type="button" :disabled="!options.canSuggest || !instruction" @click="generate">{{ suggestion ? '按补充说明再生成' : '生成建议' }}</button>
        <p>AI 建议不会自动修改错题。请核对后再采纳。</p>
        <section v-if="suggestion" class="candidate">
          <h4>建议预览 · 基于版本 {{ suggestion.expectedVersion }}</h4>
          <p v-if="!suggestion.changes.length">没有建议修改。可补充说明后再试。</p>
          <div v-for="(change, index) in suggestion.changes" :key="suggestion.id + ':' + index">
            <p>{{ change.summary }}</p>
            <EmendaCropEditor v-if="canRead && edits[index]?.length" :regions="edits[index]!" :originals="questions.find(entry => entry.question.id === change.questionId)?.question.regions || []" :sources="sources" :images="images" @load="emit('load', $event)" @change="edits[index] = $event" />
          </div>
          <button type="button" @click="clearSuggestion">放弃建议</button>
          <button type="button" :disabled="!canRead || !suggestion.changes.length" @click="send({ kind: 'apply', suggestionId: suggestion.id, regions: edits })">采纳调整，不确认错题</button>
        </section>
      </template>
      <template v-if="mode === 'not-mistake'">
        <label>为什么不是错题？<textarea v-model.trim="reason" maxlength="2000" /></label>
        <p>更正本题判定，不要求补交图片。</p>
        <button type="button" :disabled="!options.canReviseQuestion || !reason" @click="send({ kind: 'not-mistake', reason })">提交判定更正</button>
      </template>
      <template v-if="mode === 'request-images'">
        <label>这道题还缺什么？<textarea v-model.trim="missing" maxlength="2000" placeholder="例如：请补拍第 12 题最后两行解答。" /></label>
        <button type="button" :disabled="!options.canSupplement || !missing" @click="send({ kind: 'request-images', reason: missing })">发送补图提示</button>
      </template>
      <template v-if="mode === 'append-images'">
        <label>为原题追加图片<input type="file" accept="image/jpeg,image/png" multiple @change="chooseFiles" /></label>
        <p v-if="fileError" role="alert">{{ fileError }}</p>
        <p>不会替换原图；补完后仍待审核。</p>
        <button type="button" :disabled="!options.canSupplement || !files.length" @click="send({ kind: 'append-images', files })">追加到这道错题</button>
      </template>
      <p v-if="!available" role="status">当前服务尚未开放此操作，修改不会提交。</p>
    </fieldset>
  </details>
</template>
<script setup lang="ts">
import { computed, ref, watch } from 'vue'
import EmendaCropEditor from './EmendaCropEditor.vue'
import type { Adjustment } from '../../composables/useEmendaWorkspace'
import type { EmendaOptions, EmendaSource, EmendaQuestionView, EmendaSuggestion, EmendaImageState, EmendaRegion, EmendaItem } from '../../types/emenda'
const props = defineProps<{
  view?: EmendaQuestionView; item?: EmendaItem; questions: EmendaQuestionView[]; sources: EmendaSource[]
  images: Record<string, EmendaImageState>; options: EmendaOptions; reviewer?: boolean; busy: boolean
  adjust: (questionId: string | null, command: Adjustment) => Promise<EmendaSuggestion | undefined>
}>()
const emit = defineEmits<{ load: [id: string] }>()
type Mode = Exclude<Adjustment['kind'], 'apply'>
const expanded = ref(false), mode = ref<Mode>(props.view ? 'recrop' : 'suggest')
const scope = ref<'location' | 'batch'>('location')
const instruction = ref(''), missing = ref(''), reason = ref(''), fileError = ref('')
const regions = ref<EmendaRegion[]>(props.view?.question.regions.map(region => ({ ...region })) || [])
const suggestion = ref<EmendaSuggestion>(), edits = ref<EmendaRegion[][]>([])
const files = ref<File[]>([])
const canRead = computed(() => !props.reviewer || props.options.canReadOriginals)
const cropChanged = computed(() => JSON.stringify(regions.value) !== JSON.stringify(props.view?.question.regions))
const choices = computed(() => {
  const actions: { key: Mode; label: string }[] = []
  if (props.view) actions.push({ key: 'recrop', label: '手动调框' })
  actions.push({ key: 'suggest', label: '让 AI 按说明重提' })
  if (props.item?.reviewStatus === 1) actions.push({ key: 'not-mistake', label: '这不是错题' },
    { key: 'request-images', label: '请补图' }, { key: 'append-images', label: '我来补图' })
  return actions
})
watch(choices, actions => {
  if (!actions.some(action => action.key === mode.value)) mode.value = props.view ? 'recrop' : 'suggest'
})
watch([expanded, mode], () => {
  files.value = []
  fileError.value = ''
})
const available = computed(() => mode.value === 'suggest' ? props.options.canSuggest
  : mode.value === 'request-images' || mode.value === 'append-images' ? props.options.canSupplement : props.options.canReviseQuestion)
function send(command: Adjustment) { return props.adjust(props.view?.question.id ?? null, command) }
function clearSuggestion() { suggestion.value = undefined; edits.value = [] }
async function generate() {
  const next = await send({ kind: 'suggest', instruction: instruction.value, scope: props.view ? 'question' : scope.value, previousId: suggestion.value?.id })
  if (next) { suggestion.value = next; edits.value = next.changes.map(change => change.regions.map(region => ({ ...region }))); instruction.value = '' }
}
function chooseFiles(event: Event) {
  const input = event.target as HTMLInputElement
  files.value = Array.from(input.files || [])
  fileError.value = ''
  if (files.value.length > 30 || files.value.some(file => !['image/jpeg', 'image/png'].includes(file.type) || !file.size || file.size > 15 * 1024 * 1024)) {
    files.value = []; input.value = ''; fileError.value = '请选择最多 30 张 JPEG 或 PNG 图片，每张不超过 15 MiB。'
  }
}
</script>
<style scoped>
.adjustments { margin-block: 14px; padding: 12px; background: var(--paper); border: 1px solid var(--line); border-radius: var(--radius-sm); }
summary { cursor: pointer; font-weight: 600; }
fieldset { display: grid; gap: 10px; border: 0; padding: 10px 0 0; min-width: 0; }
legend, p { margin: 0; color: var(--ink-muted); font-size: 14px; }
label { display: grid; gap: 4px; }
.choices { display: flex; flex-wrap: wrap; gap: 6px; }
button, textarea, select { font: inherit; max-width: 100%; }
button { justify-self: start; padding: 6px 10px; cursor: pointer; }
button:disabled { cursor: not-allowed; }
button[aria-pressed=true] { outline: 2px solid var(--color-brand); }
textarea { min-height: 5em; }
.candidate { display: grid; gap: 8px; border-left: 3px solid var(--color-brand); padding-left: 12px; }
</style>
