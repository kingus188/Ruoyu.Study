<template>
  <div class="adjustments">
    <button type="button" class="launch" @click="openEditor">
      <span class="mark" aria-hidden="true">＋</span>
      {{ view ? (item?.supplementReason ? '查看要求并补图' : '调整这道题') : '漏题或识别有误？按说明重新提取' }}
      <span aria-hidden="true">›</span>
    </button>
    <dialog ref="dialog" class="editor" :aria-label="view ? '单题核对' : '重新提取'" @close="expanded = false">
      <template v-if="expanded">
        <header class="head"><div class="heading"><span class="eyebrow">错题本 <b>/</b> {{ view ? '单题核对' : '上传记录' }}</span>
          <h2>{{ view ? (view.question.questionNumber ? '第 ' + view.question.questionNumber + ' 题' : '当前题目') : '重新提取' }}<small v-if="subject">{{ subject }}</small></h2></div>
          <button class="close" type="button" aria-label="关闭调整" @click="dialog?.close()">×</button>
        </header>
        <nav v-if="view" class="tabs" aria-label="调整类型">
          <button v-for="tab in tabs" :key="tab.value" :aria-pressed="group === tab.value" type="button" :disabled="busy" @click="selectGroup(tab.value)">{{ tab.label }}</button>
        </nav>
        <div class="scroll">
          <fieldset :disabled="busy" class="content">
            <div class="section-head"><div><h3>{{ titles[mode] }}</h3><p>{{ descriptions[mode] }}</p></div>
              <div v-if="view && group !== 'judgment'" class="switcher" aria-label="操作方式">
                <button v-for="choice in choices" :key="choice.key" type="button" :aria-pressed="mode === choice.key" @click="mode = choice.key">{{ choice.label }}</button>
              </div>
            </div>
            <template v-if="mode === 'recrop' && view">
              <EmendaCropEditor v-if="canRead" :regions="regions" :originals="view.question.regions" :sources="sources" :images="images" @change="regions = $event" @load="emit('load', $event)" />
              <p v-else class="message">本门户尚未开放原图重框。</p>
            </template>
            <template v-if="mode === 'suggest'">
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
                <label v-if="!view && !reviewer">处理范围<select v-model="scope" @change="clearSuggestion"><option value="location">只处理说明指出的位置</option><option value="batch">重新提取整次上传</option></select></label>
                <label>请描述需要改哪里<textarea v-model.trim="instruction" maxlength="2000" placeholder="例如：补入第 12 题最后一行解答，到第 13 题前为止。" /></label>
                <button v-if="suggestion" class="secondary" type="button" :disabled="!options.canSuggest || !instruction" @click="generate">按补充说明再生成</button>
              </div>
            </template>
            <div v-if="group === 'supplement' || mode === 'not-mistake'" class="evidence-layout">
              <section class="reference"><span class="overline">本题记录</span><h4>{{ view?.question.statement || '已提取的题目' }}</h4>
                <img v-if="firstCrop" :src="firstCrop" alt="本题已保存的第一张题图" />
                <p v-if="view?.question.studentAnswer">原作答：{{ view.question.studentAnswer }}</p>
              </section>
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
            </div>
            <p v-if="!available" class="message" role="status">当前服务尚未开放此操作，修改不会提交。</p>
            <p v-if="error" class="message error" role="alert">{{ error }}</p>
          </fieldset>
        </div>
        <footer><p>{{ footnote }}</p><div>
          <button type="button" class="secondary" :disabled="busy" @click="suggestion && mode === 'suggest' ? clearSuggestion() : dialog?.close()">{{ suggestion && mode === 'suggest' ? '放弃建议' : '关闭' }}</button>
          <button type="button" class="primary" :disabled="busy || !ready" @click="submit">{{ busy ? '处理中…' : actionLabel }}</button>
        </div></footer>
      </template>
    </dialog>
  </div>
</template>
<script setup lang="ts">
import { computed, ref, watch } from 'vue'
import EmendaCropEditor from './EmendaCropEditor.vue'
import type { Adjustment } from '../../composables/useEmendaWorkspace'
import type { EmendaOptions, EmendaSource, EmendaQuestionView, EmendaSuggestion, EmendaImageState, EmendaRegion, EmendaItem } from '../../types/emenda'
const props = defineProps<{
  view?: EmendaQuestionView; item?: EmendaItem; questions: EmendaQuestionView[]; sources: EmendaSource[]
  version: number; subject?: string; error?: string; images: Record<string, EmendaImageState>; options: EmendaOptions; reviewer?: boolean; busy: boolean
  adjust: (questionId: string | null, command: Adjustment) => Promise<EmendaSuggestion | undefined>
}>()
const emit = defineEmits<{ load: [id: string] }>()
type Mode = Exclude<Adjustment['kind'], 'apply'>
const dialog = ref<HTMLDialogElement>(), refining = ref(false), lastInstruction = ref('')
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
const firstCrop = computed(() => props.view && props.images['crop:' + props.version + ':' + props.view.question.id + ':0']?.url)
const titles: Record<Mode,string> = { recrop:'重新框选题图', suggest:'按说明重新提取', 'request-images':'请补充题图', 'append-images':'追加补充照片', 'not-mistake':'纠正 AI 判定' }
const descriptions: Record<Mode,string> = { recrop:'拖动选框可移动，拖动四角可缩放。框外拖动可重画。', suggest:'让 AI 对照原图提出建议，由你决定是否采用。', 'request-images':'指出看不清或缺失的位置，只请对方补这一题。', 'append-images':'将新照片附在原题下，已有题图会保留。', 'not-mistake':'如果作答本来正确，说明依据即可，无需重新上传。' }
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
const actionLabel = computed(() => ({recrop:'保存裁切',suggest:suggestion.value ? '采纳建议' : '生成建议','not-mistake':'提交更正','request-images':'发送补图提示','append-images':'追加到原题'})[mode.value])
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
.adjustments { margin-block:14px; }
.launch,.editor button,.editor select,.editor textarea { font:inherit }
.launch { display:inline-flex; align-items:center; gap:10px; background:var(--paper-high); border:1px solid var(--line); color:var(--color-brand); font-weight:600; border-radius:9px; padding:8px 12px; cursor:pointer }
.mark { font-size:17px }
.editor { --accent:var(--color-brand); position:fixed; inset:0; margin:auto; width:min(940px,calc(100vw - 40px)); max-width:100%; max-height:min(90dvh,920px); padding:0; border:1px solid var(--line); border-radius:18px; color:var(--ink); background:#fffefa; box-shadow:var(--shadow-elevated); overflow:hidden; font:15px/1.55 var(--font-sans) }
.editor[open] { display:flex; flex-direction:column }
.editor::backdrop { background:rgb(27 36 36 / .51) }
.head,.section-head,footer,footer>div,.heading h2,.switcher,.tabs { display:flex; align-items:center }
.head { flex:none; justify-content:space-between; padding:21px 28px 15px }
.eyebrow,.overline { display:block; font-size:12px; font-weight:600; letter-spacing:.08em; color:var(--ink-muted) }.eyebrow b { padding-inline:5px; color:var(--line) }
.heading h2 { gap:10px; font:600 24px/1.4 var(--font-display); margin:4px 0 0 }
.heading small { color:var(--accent); font:600 12px/1.4 var(--font-sans); padding:3px 9px; border-radius:20px; background:color-mix(in srgb,var(--accent) 10%,white) }
.editor button { cursor:pointer; color:var(--ink-soft) }
.close { border:1px solid var(--line); border-radius:50%; width:34px; height:34px; background:transparent; font-size:21px!important; line-height:1!important }
.tabs { flex:none; gap:22px; padding:0 28px; border-bottom:1px solid var(--line) }
.tabs button { border:0; background:transparent; padding:9px 2px; border-bottom:3px solid transparent; font-weight:600 }
.tabs button[aria-pressed=true] { color:var(--accent); border-color:var(--accent) }
.scroll { overflow:auto; overscroll-behavior:contain; min-height:0 }
.content { display:grid; gap:17px; min-width:0; border:0; padding:24px 28px; margin:0 }
.section-head { justify-content:space-between; gap:12px; flex-wrap:wrap }
.section-head h3 { font:600 20px/1.4 var(--font-display); margin:0 0 5px }
.section-head p,.hint,footer p,.picker>span:not(.upload-icon),.reference p { color:var(--ink-muted); font-size:13px; line-height:1.6; margin:0 }
.switcher { gap:2px; border-radius:9px; background:#efeee9; padding:3px }
.switcher button { background:transparent; border:0; border-radius:7px; font-size:13px; padding:6px 12px }
.switcher button[aria-pressed=true] { background:#fff; color:var(--accent); font-weight:650; box-shadow:0 1px 4px #27352d25 }
.evidence-layout { display:grid; grid-template-columns:minmax(0,.85fr) minmax(0,1.15fr); align-items:start; gap:20px }
.reference { background:var(--paper-high); border:1px solid var(--line); padding:16px; border-radius:12px; min-width:0 }
.reference h4 { margin:8px 0 12px; font-size:15px; font-weight:550; overflow-wrap:anywhere }
.reference img { display:block; max-width:100%; max-height:135px; border:1px solid var(--line); border-radius:5px; margin-bottom:10px }
.form-card,.form-card label,.candidate { display:grid; gap:10px; min-width:0 }
.form-card label { font-size:14px; font-weight:600 }
.form-card textarea,.form-card select { min-width:0; width:100%; border:1px solid var(--line); border-radius:9px; background:#fff; color:var(--ink); padding:10px 12px; font-size:14px; font-weight:400 }
.form-card textarea { resize:vertical; min-height:110px; line-height:1.7 }
.editor :focus-visible,.launch:focus-visible { outline:2px solid var(--accent,var(--color-brand)); outline-offset:2px }
.note { background:color-mix(in srgb,var(--accent) 7%,white); border-left:3px solid var(--accent); padding:10px 14px; border-radius:0 8px 8px 0 }
.note strong { color:var(--accent); font-size:14px }.note p { margin-top:4px; font-size:14px; white-space:pre-wrap; overflow-wrap:anywhere }
.change { margin:0 0 10px; font-size:14px }
.editor .text-btn { color:var(--accent); font-weight:600; border:0; background:transparent; justify-self:start; padding:5px 0 }
.form-card .picker { position:relative; place-items:center; text-align:center; gap:3px; padding:18px 10px; border:1.5px dashed var(--color-brand-lighter); border-radius:12px; color:var(--accent); background:color-mix(in srgb,var(--accent) 4%,white); cursor:pointer; overflow:hidden }
.picker:focus-within { outline:2px solid var(--accent) }.picker input {position:absolute; inset:0; opacity:0; width:100%; height:100%; cursor:pointer}
.upload-icon { display:grid; place-items:center; width:32px; height:32px; border-radius:9px; color:white; background:var(--accent); font-size:21px }
.files { display:grid; gap:6px; list-style:none; font-size:13px; overflow-wrap:anywhere }
.files li { display:flex; align-items:center; gap:12px; padding:8px; background:white; border:1px solid var(--line); border-radius:9px }
.files img { width:62px; height:48px; object-fit:contain; border-radius:5px; background:var(--paper-high) }
.files strong,.files small { display:block }.files small { color:var(--ink-muted) }
.form-card .picker.compact { justify-self:start; border:0; background:transparent; padding:3px 0; font-size:13px }
.message { font-size:13px; margin:0; color:var(--ink-muted) }.error { color:var(--color-accent-red) }
footer { flex:none; justify-content:space-between; gap:12px; padding:15px 28px; background:var(--paper-high); border-top:1px solid var(--line) }
footer>div { gap:9px; flex-shrink:0 }
.editor .secondary,.editor .primary { border:1px solid var(--line); border-radius:8px; padding:8px 17px; font-weight:600; font-size:14px; min-height:40px; background:white }
.editor .primary { border-color:var(--accent); background:var(--accent); color:#fff }
.editor button:disabled { opacity:.46; cursor:not-allowed }
@media(max-width:650px) {
  .editor {width:100vw; max-width:100vw; margin:auto 0 0; max-height:94dvh; border-radius:18px 18px 0 0 }
  .head {padding:14px 18px 10px}.heading h2{font-size:21px}
  .tabs {padding:0 18px; gap:20px}.section-head {align-items:flex-start}.section-head h3 {font-size:18px}
  .content {padding:16px; gap:14px}.evidence-layout {grid-template-columns:1fr; gap:12px}
  .reference {padding:12px}.reference h4 {margin:4px 0}.reference img,.reference p {display:none}
  footer {display:grid; padding:10px 16px max(14px,env(safe-area-inset-bottom)); gap:7px}footer>div {justify-content:flex-end}.primary {flex:1}
}
</style>
