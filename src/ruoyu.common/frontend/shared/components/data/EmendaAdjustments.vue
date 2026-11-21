<template>
  <div class="adjustments">
    <button type="button" class="launch" @click="openEditor">
      <span class="mark" :class="{ crop: view }" aria-hidden="true">{{ view ? '' : '+' }}</span>
      {{ view ? (item?.supplementReason ? '查看要求并补图' : '调整这道题') : '指出漏题或错分' }}
      <span class="arrow" aria-hidden="true">›</span>
    </button>
    <dialog ref="dialog" class="editor" :class="{ immersive: fullCrop || regional }" @cancel="onCancel" :aria-label="view ? '单题核对' : '重新提取'" @close="expanded = false; fullCrop = false; regional = false">
      <EmendaRegionReview v-if="expanded && regional" :view="view" :version="version" :sources="sources" :images="images" :options="options"
        :busy="busy" :error="error" :adjust="adjust" :analyze-region="analyzeRegion" @load="emit('load', $event)" @back="regional = false" />
      <EmendaCropEditor v-else-if="expanded && fullCrop && view" fullscreen
        :title="view.question.questionNumber ? '第 ' + view.question.questionNumber + ' 题' : '当前题目'"
        :regions="regions" :originals="view.question.regions" :sources="sources" :images="images"
        :busy="busy" :can-save="ready" :message="error || (!available ? '当前服务尚未开放保存裁切。' : '')"
        @change="regions = $event" @load="emit('load', $event)" @back="leaveCanvas" @save="submit" />
      <template v-else-if="expanded">
        <header class="head"><div class="heading"><span class="eyebrow">{{ view ? '单题核对' : '上传记录' }} · 版本 {{ version }}</span>
          <h2>{{ view ? (view.question.questionNumber ? '第 ' + view.question.questionNumber + ' 题' : '当前题目') : '重新提取' }}<small v-if="subject">{{ subject }}</small></h2></div>
          <button class="close" type="button" aria-label="关闭调整" @click="dialog?.close()">×</button>
        </header>
        <div class="workbench">
          <nav v-if="view" class="tabs" aria-label="调整类型">
            <button v-for="tab in tabs" :key="tab.value" :aria-pressed="group === tab.value" type="button" :disabled="busy" @click="selectGroup(tab.value)"><span class="tool-icon" :class="tab.value" aria-hidden="true"></span>{{ tab.label }}</button>
          </nav>
          <div class="scroll">
            <fieldset :disabled="busy" class="content">
              <div class="section-head" :class="{ framing: mode === 'recrop' }"><div class="mode-description"><h3>{{ !view && options.canAddQuestion && !options.canSuggest ? '补录整道漏题' : titles[mode] }}</h3><p>{{ !view && options.canAddQuestion && !options.canSuggest ? '选一张已上传的原图，圈入遗漏的题干和原作答。' : descriptions[mode] }}</p></div>
                <div v-if="view && group !== 'judgment'" class="switcher" aria-label="操作方式">
                  <button v-for="choice in choices" :key="choice.key" type="button" :aria-pressed="mode === choice.key" :data-choice="choice.key" @click="chooseMode(choice.key)">{{ choice.label }}</button>
                </div>
                <details v-if="mode === 'recrop'" class="gesture-help"><summary>调框说明</summary><p>{{ descriptions.recrop }}</p></details>
              </div>
              <template v-if="mode === 'recrop' && view">
                <p v-if="!regions.length" class="message">此题暂无可调整的裁切范围。</p>
                <section v-else-if="phone && canRead" class="reference">
                  <span class="overline">当前题图</span>
                  <img v-if="firstCrop" :src="firstCrop" alt="本题已保存的第一张题图" />
                  <p>点「手动调框」进入全屏编辑。</p>
                </section>
                <EmendaCropEditor v-else-if="canRead" :regions="regions" :originals="view.question.regions" :sources="sources" :images="images" @change="regions = $event" @load="emit('load', $event)" />
                <p v-else class="message">本门户尚未开放原图重框。</p>
              </template>
              <button v-if="!view && options.canAddQuestion && sources.length" class="primary region-entry" type="button" @click="regional = true">从原图圈出一道漏题</button>
              <template v-if="mode === 'suggest' && (options.canSuggest || !options.canAddQuestion)">
                <section v-if="suggestion" class="candidate">
                  <div class="note"><strong>建议预览 · 基于版本 {{ suggestion.expectedVersion }}</strong><p v-if="lastInstruction">你的说明：{{ lastInstruction }}</p></div>
                  <p v-if="!suggestion.changes.length">没有建议修改，可补充说明再试。</p>
                  <div v-for="(change, index) in suggestion.changes" :key="suggestion.id + ':' + index">
                    <p class="change">{{ change.summary }}</p>
                    <EmendaCropEditor v-if="canRead && edits[index]?.length" :regions="edits[index]!" :originals="questions.find(entry => entry.question.id === change.questionId)?.question.regions || []" :sources="sources" :images="images" @load="emit('load', $event)" @change="edits[index] = $event" />
                  </div>
                  <button type="button" class="text-btn" @click="refining = !refining">{{ refining ? '收起说明' : '补充说明，再生成' }}</button>
                </section>
                <div v-if="!suggestion || refining" class="form-card">
                  <details v-if="canRead && sources.length" class="source-lookup" @toggle="onSourceToggle">
                    <summary>对照上传原图</summary>
                    <label>查看原图<select v-model="referenceSource" @change="emit('load', referenceSource)">
                      <option v-for="(source, index) in sources" :key="source.id" :value="source.id">原图 {{ index + 1 }}</option>
                    </select></label>
                    <img v-if="images['source:' + referenceSource]?.url" :src="images['source:' + referenceSource]?.url" alt="核对说明时参照的上传原图" />
                    <p v-else-if="images['source:' + referenceSource]?.loading" role="status">正在读取原图…</p>
                    <button v-else type="button" class="secondary" @click="emit('load', referenceSource)">重新读取原图</button>
                  </details>
                  <label v-if="!view && !reviewer">处理范围<select v-model="scope" @change="clearSuggestion"><option value="location">只处理说明指出的位置</option><option value="batch">重新提取整次上传</option></select></label>
                  <label>请描述需要改哪里<textarea v-model.trim="instruction" maxlength="2000" placeholder="例如：补入第 12 题最后一行解答，到第 13 题前为止。" /></label>
                  <button v-if="suggestion" class="secondary" type="button" :disabled="!options.canSuggest || !instruction" @click="generate">按补充说明再生成</button>
                </div>
              </template>
              <div v-if="group === 'supplement' || mode === 'not-mistake'" class="evidence-layout">
                <div class="form-card">
                  <template v-if="mode === 'request-images'"><label>这道题还缺什么？<textarea v-model.trim="missing" maxlength="2000" placeholder="例如：请补拍第 12 题的最后两行，让等号右侧也在画面内。" /></label><span class="hint">这段说明会显示在本题的补图入口。</span></template>
                  <template v-if="mode === 'not-mistake'"><label>为什么不是错题？<textarea v-model.trim="reason" maxlength="2000" placeholder="说明 AI 误判的位置和依据。" /></label></template>
                  <template v-if="mode === 'append-images'">
                    <div v-if="item?.supplementReason" class="note"><strong>需要补拍的内容</strong><p>{{ item.supplementReason }}</p></div>
                    <ul v-if="files.length" class="files"><li v-for="(file,index) in files" :key="index"><img :src="thumbnails[index]" alt="" loading="lazy" /><div><strong>{{ file.name }}</strong><small>已选择 · {{ Math.max(1, Math.round(file.size/1024)) }} KB</small></div></li></ul>
                    <label class="picker" :class="{compact:files.length}"><span v-if="!files.length" class="upload-icon" aria-hidden="true">↑</span><strong>{{ files.length ? '重新选择照片' : '选择补充照片' }}</strong><span v-if="!files.length">JPG 或 PNG · 每张最多 15 MiB</span><input type="file" aria-label="为原题追加图片" accept="image/jpeg,image/png" multiple @change="chooseFiles" /></label>
                    <p v-if="fileError" role="alert" class="message">{{ fileError }}</p>
                  </template>
                </div>
                <section class="reference"><span class="overline">本题记录</span><h4>{{ view?.question.statement || '已提取的题目' }}</h4>
                  <img v-if="firstCrop" :src="firstCrop" alt="本题已保存的第一张题图" />
                  <p v-if="view?.question.studentAnswer">原作答：{{ view.question.studentAnswer }}</p>
                </section>
              </div>
              <p v-if="!available && (view || !options.canAddQuestion)" class="message" role="status">当前服务尚未开放此操作，修改不会提交。</p>
              <p v-if="error" class="message error" role="alert">{{ error }}</p>
            </fieldset>
          </div>
        </div>
        <footer><p>{{ footnote }}</p><div>
          <button type="button" class="secondary" :disabled="busy" @click="suggestion && mode === 'suggest' ? clearSuggestion() : dialog?.close()">{{ suggestion && mode === 'suggest' ? '放弃建议' : '关闭' }}</button>
          <button v-if="!(phone && mode === 'recrop') && (view || options.canSuggest || !options.canAddQuestion)" type="button" class="primary" :disabled="busy || !ready" @click="submit">{{ busy ? '处理中…' : actionLabel }}</button>
        </div></footer>
      </template>
    </dialog>
  </div>
</template>
<script setup lang="ts">
import { computed, nextTick, ref, watch } from 'vue'
import { useMediaQuery } from '../../composables/useMediaQuery'
import EmendaRegionReview from './EmendaRegionReview.vue'
import EmendaCropEditor from './EmendaCropEditor.vue'
import type { Adjustment } from '../../composables/useEmendaWorkspace'
import type { AnalyzeRegion, EmendaOptions, EmendaSource, EmendaQuestionView, EmendaSuggestion, EmendaImageState, EmendaRegion, EmendaItem } from '../../types/emenda'
const props = defineProps<{
  view?: EmendaQuestionView; item?: EmendaItem; questions: EmendaQuestionView[]; sources: EmendaSource[]
  version: number; subject?: string; error?: string; images: Record<string, EmendaImageState>; options: EmendaOptions; reviewer?: boolean; busy: boolean
  analyzeRegion: AnalyzeRegion
  adjust: (questionId: string | null, command: Adjustment) => Promise<EmendaSuggestion | undefined>
}>()
const emit = defineEmits<{ load: [id: string] }>()
type Mode = Exclude<Adjustment['kind'], 'apply' | 'missing-question'>
const dialog = ref<HTMLDialogElement>(), refining = ref(false), lastInstruction = ref('')
const fullCrop = ref(false), regional = ref(false)
const phone = useMediaQuery('(max-width: 780px), (pointer: coarse) and (max-height: 500px)')
function chooseMode(next: Mode) {
  if (next === 'suggest' && props.view && props.options.canAnalyzeRegion && !props.options.canSuggest) {
    regional.value = true
    return
  }
  mode.value = next
  if (next === 'recrop' && phone.value && canRead.value && regions.value.length) {
    fullCrop.value = true
    nextTick(() => dialog.value?.querySelector<HTMLButtonElement>('.canvas-back')?.focus())
  }
}
async function leaveCanvas() {
  if (props.busy) return
  fullCrop.value = false
  await nextTick()
  dialog.value?.querySelector<HTMLButtonElement>('[data-choice=recrop]')?.focus()
}
function onCancel(event: Event) {
  if (props.busy) { event.preventDefault(); return }
  if (!fullCrop.value) return
  event.preventDefault()
  void leaveCanvas()
}
const expanded = ref(false), mode = ref<Mode>(props.view ? 'recrop' : 'suggest')
const scope = ref<'location' | 'batch'>('location')
const instruction = ref(''), missing = ref(''), reason = ref(''), fileError = ref('')
const regions = ref<EmendaRegion[]>(props.view?.question.regions.map(region => ({ ...region })) || [])
const suggestion = ref<EmendaSuggestion>(), edits = ref<EmendaRegion[][]>([])
const files = ref<File[]>([])
const thumbnails = ref<string[]>([])
watch(files, (selected, _, cleanup) => {
  const urls = selected.map(file => URL.createObjectURL(file))
  thumbnails.value = urls
  cleanup(() => urls.forEach(url => URL.revokeObjectURL(url)))
})
const canRead = computed(() => !props.reviewer || props.options.canReadOriginals)
const cropChanged = computed(() => JSON.stringify(regions.value) !== JSON.stringify(props.view?.question.regions))
const referenceSource = ref(props.view?.question.regions[0]?.sourceId || props.sources[0]?.id || '')
function onSourceToggle(event: Event) {
  if ((event.currentTarget as HTMLDetailsElement).open && referenceSource.value) emit('load', referenceSource.value)
}
const firstCrop = computed(() => props.view && props.images['crop:' + props.version + ':' + props.view.question.id + ':0']?.url)
const titles: Record<Mode,string> = { recrop:'重新框选题图', suggest:'按说明重新提取', 'request-images':'请补充题图', 'append-images':'追加补充照片', 'not-mistake':'纠正 AI 判定' }
const descriptions: Record<Mode,string> = { recrop:'拖动选框移动位置，拖动四角缩放，在框外拖动可重新画框。', suggest:'让 AI 对照原图提出建议，由你决定是否采用。', 'request-images':'指出看不清或缺失的位置，只请对方补这一题。', 'append-images':'将新照片附在原题下，已有题图会保留。', 'not-mistake':'如果作答本来正确，说明依据即可，无需重新上传。' }
type Group = 'image' | 'supplement' | 'judgment'
const group = computed<Group>(() => mode.value === 'not-mistake' ? 'judgment' : ['request-images','append-images'].includes(mode.value) ? 'supplement' : 'image')
const tabs = computed<{ value: Group; label: string }[]>(() => props.item?.reviewStatus === 1
  ? [{value:'image',label:'题图调整'}, {value:'supplement',label:'补充照片'}, {value:'judgment',label:'判定更正'}] : [{value:'image',label:'题图调整'}])
const choices = computed<{ key:Mode; label:string }[]>(() => group.value === 'image'
  ? [{key:'recrop',label:'手动调框'},{key:'suggest',label:'AI 重提'}]
  : [{key:'request-images',label:'请补图'},{key:'append-images',label:'我来补图'}])
function selectGroup(next: Group) {
  if (next === group.value) return
  mode.value = next === 'image' ? 'recrop' : next === 'judgment' ? 'not-mistake' : props.item?.supplementReason || !props.reviewer ? 'append-images' : 'request-images'
}
function openEditor() {
  if (props.item?.supplementReason && props.item.reviewStatus === 1) mode.value = 'append-images'
  expanded.value = true
  dialog.value?.showModal()
}
watch(() => props.item?.reviewStatus, status => { if (status !== 1 && group.value !== 'image') mode.value = 'recrop' })
watch([expanded, mode], () => {
  files.value = []
  fileError.value = ''
})
const available = computed(() => mode.value === 'suggest' ? props.options.canSuggest
  : mode.value === 'request-images' || mode.value === 'append-images' ? props.options.canSupplement : props.options.canReviseQuestion)
const ready = computed(() => available.value && (mode.value === 'recrop' ? canRead.value && cropChanged.value
  : mode.value === 'suggest' ? suggestion.value ? canRead.value && suggestion.value.changes.length > 0 : !!instruction.value
  : mode.value === 'not-mistake' ? !!reason.value : mode.value === 'request-images' ? !!missing.value : files.value.length > 0))
const actionLabel = computed(() => ({recrop:'保存裁切',suggest:suggestion.value ? '保存并返回' : '生成建议','not-mistake':'提交更正','request-images':'发送补图提示','append-images':'追加到原题'})[mode.value])
const footnote = computed(() => group.value === 'supplement' ? '仅处理这一题，补图后仍待审核。' : mode.value === 'not-mistake' ? '更正判定不会产生补图请求。' : '调整题图不会自动确认错题。')
function submit() {
  if (!ready.value || props.busy) return
  switch (mode.value) {
    case 'recrop': return send({kind:'recrop',regions:regions.value})
    case 'suggest': return suggestion.value ? send({kind:'apply',suggestionId:suggestion.value.id,regions:edits.value}) : generate()
    case 'not-mistake': return send({kind:'not-mistake',reason:reason.value})
    case 'request-images': return send({kind:'request-images',reason:missing.value})
    case 'append-images': return send({kind:'append-images',files:files.value})
  }
}
function send(command: Adjustment) { return props.adjust(props.view?.question.id ?? null, command) }
function clearSuggestion() { suggestion.value = undefined; edits.value = []; refining.value = false }
async function generate() {
  const next = await send({ kind: 'suggest', instruction: instruction.value, scope: props.view ? 'question' : scope.value, previousId: suggestion.value?.id })
  if (next) { lastInstruction.value = instruction.value; refining.value = false; suggestion.value = next; edits.value = next.changes.map(change => change.regions.map(region => ({ ...region }))); instruction.value = '' }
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
.region-entry { width: 100%; margin-bottom: 12px; }
.adjustments { margin-block: 14px; }
.launch, .editor { --tint: color-mix(in srgb, var(--color-brand) 8%, white); }
.launch {
  display: inline-flex; align-items: center; gap: 10px;
  min-height: 44px; padding: 8px 14px; border: 1px solid var(--line); border-radius: 8px;
  color: var(--color-brand); background: white; font: 600 14px/1.45 var(--font-sans); text-align: start; cursor: pointer;
}
.launch:hover { background: var(--tint); border-color: var(--color-brand-lighter); }
.mark { flex: none; width: 16px; text-align: center; font-size: 20px; }
.mark.crop, .tool-icon.image { height: 13px; border: 2px dashed currentColor; border-radius: 2px; }
.arrow { margin-left: auto; font-size: 20px; }
.editor {
  --accent: var(--color-brand);
  position: fixed; inset: 0; margin: auto; padding: 0;
  width: min(1100px, calc(100% - 48px)); max-width: 100%; max-height: min(90dvh, 940px);
  border: 1px solid var(--line); border-radius: 18px; overflow: hidden;
  background: var(--paper-high); color: var(--ink); box-shadow: var(--shadow-elevated);
  font: 15px/1.55 var(--font-sans); overflow-wrap: anywhere;
}
.editor[open] { display: flex; flex-direction: column; }
.editor::backdrop { background: rgb(24 34 28 / 54%); }
.head, footer, footer > div, .section-head, .heading h2, .switcher { display: flex; align-items: center; }
.head, footer { flex: none; justify-content: space-between; gap: 14px; }
.head { padding: 18px 26px; border-bottom: 1px solid var(--line); }
.eyebrow, .overline { color: var(--ink-muted); font-size: 12px; font-weight: 600; }
.heading { min-width: 0; }
.heading h2 { max-height: 3em; overflow-y: auto; gap: 10px; flex-wrap: wrap; font: 600 26px/1.35 var(--font-display); }
.heading small { color: var(--accent); padding: 3px 8px; background: var(--tint); border-radius: 5px; font: 600 12px/1.5 var(--font-sans); }
.editor button, .editor textarea, .editor select { color: inherit; font: inherit; }
.editor button { cursor: pointer; }
.editor button:disabled { opacity: .5; cursor: not-allowed; }
.editor button:focus-visible, .editor summary:focus-visible, .launch:focus-visible { outline: 2px solid var(--color-brand); outline-offset: 2px; }
.close { flex: none; width: 44px; height: 44px; border: 1px solid var(--line); border-radius: 50%; background: transparent; font-size: 24px !important; }
.workbench { display: flex; min-height: 0; }
.tabs { flex: 0 0 144px; display: flex; flex-direction: column; gap: 6px; padding: 18px 10px; border-right: 1px solid var(--line); background: var(--paper); }
.tabs button { display: flex; align-items: center; gap: 10px; min-height: 44px; padding: 8px 12px; border: 1px solid transparent; border-radius: 8px; background: transparent; color: var(--ink-soft); font-size: 14px; }
.tabs button[aria-pressed=true] { background: white; color: var(--accent); border-color: var(--line); font-weight: 650; box-shadow: var(--shadow-rest); }
.tool-icon { position: relative; width: 16px; height: 16px; flex: none; }
.tool-icon.supplement { border: 1.5px solid currentColor; border-radius: 3px; box-shadow: -2px 2px var(--paper), -3px 3px currentColor; }
.tool-icon.supplement::after { content: '+'; position: absolute; inset: 0; text-align: center; font: 15px/14px var(--font-sans); }
.tool-icon.judgment { border: 1.5px solid currentColor; border-radius: 50%; }
.tool-icon.judgment::after { content: ''; position: absolute; inset: 3px 4px 5px; border: solid currentColor; border-width: 0 0 1.5px 1.5px; transform: rotate(-45deg); }
.scroll { flex: 1; min-width: 0; min-height: 0; overflow: auto; overscroll-behavior: contain; background: white; }
.content { display: grid; gap: 18px; min-width: 0; padding: clamp(16px, 2.5vw, 28px); border: 0; margin: 0; }
.gesture-help { display: none; }
.section-head { justify-content: space-between; flex-wrap: wrap; gap: 12px; }
.section-head h3 { font: 600 21px/1.4 var(--font-display); }
.section-head p, .hint, footer p, .picker > span, .reference p, .source-lookup p { color: var(--ink-muted); font-size: 13px; }
.switcher { gap: 2px; padding: 3px; border-radius: 8px; background: var(--paper); }
.switcher button { min-height: 38px; border: 0; border-radius: 6px; background: transparent; padding: 6px 12px; font-size: 14px; }
.switcher button[aria-pressed=true] { background: white; color: var(--accent); font-weight: 600; box-shadow: var(--shadow-active); }
.evidence-layout { display: grid; grid-template: "evidence form" auto / minmax(0, 1fr) minmax(0, 1.15fr); gap: 20px; align-items: start; }
.evidence-layout > .reference { grid-area: evidence; }
.evidence-layout > .form-card { grid-area: form; }
.reference, .source-lookup { min-width: 0; border: 1px solid var(--line); background: var(--paper-high); border-radius: 10px; padding: 14px 16px; }
.reference h4 { font: 600 16px/1.6 var(--font-display); margin-block: 4px; }
.reference img { display: block; max-width: 100%; max-height: 220px; margin-block: 10px; }
.source-lookup summary { cursor: pointer; font-size: 14px; }
.source-lookup[open] label { margin-block: 12px; }
.source-lookup img { display: block; max-width: 100%; max-height: 52dvh; margin-inline: auto; }
.form-card, .form-card label, .candidate { display: grid; gap: 10px; min-width: 0; }
.form-card label { font-size: 14px; font-weight: 600; }
.form-card textarea, .form-card select { width: 100%; min-width: 0; border: 1px solid var(--line); border-radius: 8px; background: white; padding: 10px 12px; }
.form-card textarea { min-height: 118px; resize: vertical; line-height: 1.7; }
.note { background: var(--tint); border-left: 3px solid var(--accent); padding: 10px 14px; }
.note strong { color: var(--accent); font-size: 14px; }
.note p { margin-top: 4px; font-size: 14px; white-space: pre-wrap; }
.change { margin-bottom: 8px; font-size: 14px; }
.editor .text-btn { justify-self: start; color: var(--accent); border: 0; background: transparent; padding: 10px 0; font-weight: 600; }
.form-card .picker { position: relative; place-items: center; gap: 4px; padding: 18px 10px; border: 1px dashed var(--color-brand-lighter); border-radius: 10px; background: var(--tint); color: var(--accent); cursor: pointer; }
.picker:focus-within { outline: 2px solid var(--accent); }
.picker input { position: absolute; inset: 0; width: 100%; height: 100%; opacity: 0; cursor: pointer; }
.picker .upload-icon { color: var(--accent); font-size: 22px; }
.files { display: grid; gap: 6px; list-style: none; }
.files li { display: flex; align-items: center; gap: 12px; padding: 8px; border: 1px solid var(--line); border-radius: 8px; font-size: 14px; }
.files img { width: 64px; height: 48px; object-fit: contain; background: var(--paper); }
.files small { display: block; color: var(--ink-muted); }
.form-card .picker.compact { padding: 10px; }
.message { padding: 10px 14px; background: var(--paper); font-size: 14px; }
.error { color: var(--seal); }
footer { padding: 14px 26px; border-top: 1px solid var(--line); }
footer > div { gap: 8px; flex: none; }
.editor .secondary, .editor .primary { min-height: 44px; padding: 8px 16px; border: 1px solid var(--line); border-radius: 8px; background: white; font-size: 14px; font-weight: 600; }
.editor .primary { color: white; background: var(--accent); border-color: var(--accent); }
@media (max-width: 780px) {
  .editor { width: 100%; height: 100dvh; max-height: 100dvh; border: 0; border-radius: 0; }
  .head { padding: max(10px, env(safe-area-inset-top)) 16px 10px; }
  .heading h2 { font-size: 22px; }
  .workbench { flex: 1; flex-direction: column; }
  .tabs { flex: none; flex-direction: row; padding: 4px 8px; gap: 0; border: 0; border-bottom: 1px solid var(--line); }
  .tabs button { flex: 1; justify-content: center; gap: 7px; padding: 6px 2px; }
  .content { gap: 14px; }
  .section-head { align-items: flex-start; }
  .framing { align-items: center; }
  .framing .mode-description { display: none; }
  .gesture-help { display: block; font-size: 13px; color: var(--ink-soft); }
  .gesture-help summary { padding: 12px 0; cursor: pointer; }
  .gesture-help[open] { flex-basis: 100%; }
  .section-head h3 { font-size: 19px; }
  .switcher button { min-height: 44px; }
  .evidence-layout { grid-template: "form" auto "evidence" auto / minmax(0, 1fr); gap: 14px; }
  .reference img { max-height: 150px; }
  footer { display: grid; grid-template-columns: minmax(0, 1fr); gap: 6px; padding: 9px 16px max(12px, env(safe-area-inset-bottom)); }
  footer .primary { flex: 1; }
}
@media (max-height: 480px) {
  .editor[open] { display: block; overflow-y: auto; }
  .scroll { overflow: visible; }
  .head, footer { padding-block: 8px; }
}
.editor.immersive[open] {
  display: block; width: 100%; max-width: 100%; height: 100dvh; max-height: 100dvh;
  margin: 0; overflow: hidden; border: 0; border-radius: 0; background: #0e1724;
}
</style>
