<template>
  <div class="practice-panel" :class="{ summary: p.page === 'summary' }">
    <header class="panel-head">
      <button class="back" @click="p.page === 'summary' ? p.open() : p.close()">← {{ p.page === 'summary' ? '选单元' : '背单词' }}</button>
      <span class="dialog-title">单元突击</span>
      <h2 v-if="p.page === 'pick'" class="desktop-title">单元突击</h2>
    </header>
    <div class="scroll">
      <template v-if="p.page === 'pick'">
        <h2>单元突击</h2><p class="lede">选择一个单元和出题方式，全部答完后看小结。</p>
        <button v-if="p.session" class="resume" :class="{ 'is-done': !p.session.nextQuestion }" :disabled="p.busy" @click="p.resume">
          <span class="resume-text">
            <b>{{ p.session.nextQuestion ? '继续上次练习' : '查看最近小结' }}</b>
            <small>{{ scope }} · {{ p.modeLabel(p.session.mode) }}</small>
            <span class="resume-progress"><span class="resume-meter" aria-hidden="true"><i :style="{ width: percent(p.session.roundAnswered, p.session.roundTotal) + '%' }"></i></span>
              <small class="resume-count">{{ p.session.roundAnswered }} / {{ p.session.roundTotal }} 题</small></span>
          </span>
          <span class="resume-go" aria-hidden="true">›</span>
        </button>
        <div v-if="p.books.length" class="cover">
          <label for="practice-book">练习教材</label>
          <select id="practice-book" class="ip-select" :value="p.bookId" :disabled="p.busy || p.confirming" @change="p.selectBook(($event.target as HTMLSelectElement).value)">
            <option v-for="b in p.books" :key="b.id" :value="b.id">{{ b.bookName }}</option>
          </select>
          <small v-if="p.units.length">{{ p.units.length }} 个单元</small>
        </div>
        <div class="section"><h3>选择单元</h3></div>
        <div class="units">
          <label v-for="u in p.units" :key="u.id" class="unit" :class="{selected:p.selectedUnitId === u.id}">
            <input type="radio" name="practice-unit" :checked="p.selectedUnitId === u.id" @change="p.selectUnit(u.id)" :disabled="p.busy || p.confirming" />
            <span class="number"><small>UNIT</small>{{ u.number }}</span>
            <span class="unit-text"><span class="unit-title">{{ u.title || 'Unit ' + u.number }}</span>
              <span class="unit-meta"><small v-if="u.wordCount > 0" class="unit-count">{{ u.wordCount }} 词</small>
                <small v-if="lastUnitId === u.id" class="unit-tag" :class="{ 'is-open': !!p.session?.nextQuestion }">{{ p.session?.nextQuestion ? '未完成' : '上次练习' }}</small></span></span>
          </label>
        </div>
        <p v-if="!p.busy && !p.error && !p.units.length">暂无可选单元。</p>
      </template>
      <template v-else-if="p.session">
        <h2>{{ p.session.round > 1 ? '订正小结' : '本次复习小结' }}</h2><p class="lede">{{ scope }} · {{ p.modeLabel(p.session.mode) }}</p>
        <div class="cover score"><span>首轮答对</span>
          <div class="score-line"><span><strong>{{ p.session.firstPassCorrect }}</strong> / {{ p.session.total }} 题</span>
            <b class="score-rate">{{ percent(p.session.firstPassCorrect, p.session.total) }}<small>%</small></b></div>
          <span class="score-meter" aria-hidden="true"><i :style="{ width: percent(p.session.firstPassCorrect, p.session.total) + '%' }"></i></span>
          <small>已订正 {{ p.session.mistakes.length - p.outstanding }} 题 · 待订正 {{ p.outstanding }} 题</small>
          <small v-if="daily" class="daily-words" role="status">今日已背 {{ daily.done }} / {{ daily.total }} 词{{ daily.checkedIn ? ' · ✓ 今日已打卡' : '' }}</small>
        </div>
        <div class="mistakes">
          <div class="section"><h3>首轮错词</h3><small>{{ p.session.mistakes.length }} 个词义</small></div>
          <p v-if="!p.session.mistakes.length" class="all-correct">本次复习首轮全部答对。</p>
          <div v-for="m in p.session.mistakes" :key="m.target.meaningId" class="miss" :class="{ corrected: m.corrected }">
            <div class="miss-text"><b lang="en">{{ m.target.word }}</b><small><i v-if="m.target.partOfSpeech" class="pos">{{ m.target.partOfSpeech }}</i>{{ m.target.meaning }}</small></div>
            <span class="miss-state">{{ m.corrected ? '已订正' : '待订正' }}</span>
            <button class="add" :class="{ 'is-added': p.added.has(m.target.meaningId) }"
              :disabled="p.busy || !p.membershipReady || p.added.has(m.target.meaningId) || p.unavailable.has(m.target.meaningId)" @click="p.add(m.target)">
              {{ p.added.has(m.target.meaningId) ? '已加入' : p.unavailable.has(m.target.meaningId) ? '释义已下架' : '+ 生词本' }}
            </button>
          </div>
        </div>
      </template>
    </div>
    <footer>
      <p v-if="p.error" class="ip-alert" role="alert">{{ p.error }} <button v-if="p.retryAction" :disabled="p.busy" @click="p.retryAction()">重试</button></p>
      <p v-if="p.busy" class="ip-loading" role="status">正在读取…</p>
      <template v-if="p.page === 'pick'">
        <div v-if="p.confirming" class="confirm" role="group" aria-labelledby="practice-replace-title">
          <p class="confirm-text"><b id="practice-replace-title">{{ p.session?.nextQuestion ? '上次练习还没做完' : '替换上次练习？' }}</b>开始新练习将替换上一次的答题和订正记录。</p>
          <small v-if="p.session" class="confirm-scope">上次：{{ scope }} · {{ p.modeLabel(p.session.mode) }} · {{ p.session.roundAnswered }} / {{ p.session.roundTotal }} 题</small>
          <div class="actions"><button ref="cancelReplace" @click="cancelConfirm">取消</button><button class="primary" @click="p.start(true)">替换并开始</button></div>
        </div>
        <fieldset v-if="!p.confirming" class="modes" :disabled="p.busy">
          <legend>出题方式</legend>
          <label v-for="m in practiceModes" :key="m.value" :class="{selected:p.mode === m.value}">
            <input type="radio" name="practice-mode" :value="m.value" :checked="p.mode === m.value" @change="p.selectMode(m.value)" />
            <b>{{ m.label }} · {{ m.level }}</b><small>{{ m.detail }}</small>
          </label>
        </fieldset>
        <div v-if="!p.confirming" class="actions"><span>{{ p.selectedUnitId ? '本次练习' : '请选择一个单元' }}
            <b v-if="p.selectedUnitId" class="selection-scope">{{ p.unitLabel(p.selectedUnitId,p.bookId) }}</b></span>
          <button ref="startButton" class="primary" :disabled="p.busy || !!p.retryAction || !p.ready || !p.selectedUnitId" @click="p.start()">开始练习 →</button>
        </div>
      </template>
      <div v-else class="actions"><button v-if="p.outstanding" class="primary" :disabled="p.busy" @click="p.retryMisses">重练 {{ p.outstanding }} 道错题</button>
        <button @click="p.open">返回选单元</button></div>
    </footer>
  </div>
</template>
<script setup lang="ts">
import { computed, nextTick, ref, watch, type UnwrapNestedRefs } from 'vue'
import { practiceModes, type useUnitPractice } from '../composables/useUnitPractice'
// daily: today's word count and check-in; null without a plan or before today is read.
const { p, daily = null } = defineProps<{
  p: UnwrapNestedRefs<ReturnType<typeof useUnitPractice>>
  daily?: { done: number; total: number; checkedIn: boolean } | null
}>()
const scope = computed(() => {
  if (!p.session) return ''
  const title = p.books.find(b => b.id === p.session!.bookId)?.bookName
  return [title,p.unitLabel(p.session.unitId,p.session.bookId)].filter(Boolean).join(' · ')
})
// The unit of the latest session in the shown book, marked in the unit list.
const lastUnitId = computed(() => p.session && p.session.bookId === p.bookId ? p.session.unitId : '')
// The confirmation replaces the start button, so focus moves into it and back on cancel.
const cancelReplace = ref<HTMLButtonElement | null>(null), startButton = ref<HTMLButtonElement | null>(null)
watch(() => p.confirming, async open => { if (open) { await nextTick(); cancelReplace.value?.focus() } })
async function cancelConfirm() {
  p.confirming = false
  await nextTick(); startButton.value?.focus()
}
const percent = (part: number, whole: number) => whole > 0 ? Math.min(100, Math.round(part / whole * 100)) : 0
</script>
<style scoped>
.practice-panel { flex: 1; min-height: 0; display: flex; flex-direction: column; }
.panel-head, footer, .scroll { width:100%; max-width:640px; margin-inline:auto; box-sizing:border-box; }
.panel-head, .section, .actions, .miss { display:flex; align-items:center; justify-content:space-between; gap:12px; }
.panel-head, footer { flex:none; padding:8px 20px; }
.panel-head { border-bottom:1px solid var(--color-border); color:var(--color-text-secondary); }
.scroll { min-height:0; flex:1; overflow:auto; padding:16px 20px 20px; }
h2,h3,.miss b { font-family:var(--font-display); }
h2 { font-size:clamp(24px, 6.4vw, 30px); margin:0 0 4px; }
p,small { color:var(--color-text-secondary); }
p { margin:4px 0 12px; }
.lede { margin-bottom:0; font-size:14px; }
.cover,.resume { width:100%; margin-top:14px; padding:14px 18px; border-radius:var(--radius-md); box-sizing:border-box; }
.cover { position:relative; isolation:isolate; overflow:hidden; background:var(--color-brand); color:var(--color-surface-elevated); border-inline-start:5px solid var(--color-brand-light); }
.cover::before { content:""; pointer-events:none; position:absolute; inset:0; z-index:-1; background:repeating-radial-gradient(ellipse at 110% 135%,transparent 0 12px,color-mix(in srgb,var(--color-surface) 24%,transparent) 13px,transparent 14px 19px); mask-image:linear-gradient(90deg,transparent 35%,black); }
.cover::after { content:""; pointer-events:none; position:absolute; right:20px; top:0; width:10px; height:20px; background:var(--color-accent-yellow-border); clip-path:polygon(0 0,100% 0,100% 100%,50% 75%,0 100%); }
.selection-scope { display:block; overflow:hidden; text-overflow:ellipsis; white-space:nowrap; }
.actions > span { min-width:0; }
.cover select { display:block; width:100%; margin-top:4px; font:600 19px var(--font-display); color:inherit; background:transparent; padding:2px 0; border:0; --ip-select-inset: 0px; --ip-select-chevron: url("data:image/svg+xml,%3Csvg xmlns='http://www.w3.org/2000/svg' viewBox='0 0 24 24' fill='none' stroke='%23fbf9f3' stroke-opacity='.8' stroke-width='1.9' stroke-linecap='round' stroke-linejoin='round'%3E%3Cpath d='m7 10 5 5 5-5'/%3E%3C/svg%3E"); }
.cover option { color:var(--color-text-primary); background:var(--color-surface-elevated); }
.cover label,.cover small { color:inherit; font-size:13px; }
.cover .daily-words { display:block; margin-top:6px; font-weight:600; }
.cover strong { font:48px/1 var(--font-display); }
/* Resume: a clear action row with the round's progress. */
.resume { display:flex; align-items:center; gap:14px; text-align:start; border:1px solid color-mix(in srgb,var(--color-brand) 30%,var(--color-border)); background:var(--color-accent-green-bg); transition:border-color .15s var(--ease-out-quart); }
.resume:not(:disabled):hover { border-color:var(--color-brand); }
.resume-text { flex:1; min-width:0; display:grid; gap:2px; }
.resume-text b { font-size:16px; color:var(--color-brand); }
.resume-text small { font-size:12.5px; overflow:hidden; text-overflow:ellipsis; white-space:nowrap; }
.resume-progress { display:flex; align-items:center; gap:10px; margin-top:4px; }
.resume-progress .resume-meter { flex:1; margin:0; }
.resume-text .resume-count { flex:none; overflow:visible; font-variant-numeric:tabular-nums; }
.resume-meter,.score-meter { display:block; height:4px; margin-top:6px; border-radius:999px; overflow:hidden; background:color-mix(in srgb,var(--color-brand) 14%,transparent); }
.resume-meter i,.score-meter i { display:block; height:100%; border-radius:inherit; background:var(--color-brand); }
.resume-go { flex:none; display:grid; place-items:center; width:32px; height:32px; padding-bottom:2px; box-sizing:border-box; border-radius:50%; background:var(--color-brand); color:var(--color-surface-elevated); font-size:22px; line-height:1; }
.section { margin:18px 0 10px; }
.section h3 { margin:0; font-size:18px; }
/* Units: compact tiles, two per row at every width. The radio covers the tile. */
.units { display:grid; grid-template-columns:repeat(2,minmax(0,1fr)); gap:8px; container-type:inline-size; }
.unit { position:relative; display:flex; align-items:center; gap:8px; min-width:0; min-height:58px; padding:8px 30px 8px 8px; box-sizing:border-box; border:1px solid var(--color-border); border-radius:var(--radius-md); background:var(--color-surface-elevated); cursor:pointer; transition:border-color .15s var(--ease-out-quart),background-color .15s var(--ease-out-quart); }
.unit:hover { border-color:var(--color-border-hover); }
.unit input { position:absolute; inset:0; z-index:1; width:100%; height:100%; margin:0; opacity:0; cursor:pointer; }
.unit:has(input:disabled), .unit input:disabled { cursor:default; }
.unit:has(input:focus-visible) { outline:2px solid var(--color-brand); outline-offset:2px; }
.unit::after { content:""; position:absolute; top:9px; right:9px; width:16px; height:16px; box-sizing:border-box; border:1.5px solid var(--color-border-hover); border-radius:50%; }
.unit::before { content:""; position:absolute; top:13px; right:14.5px; z-index:1; width:4px; height:7px; border:solid var(--color-surface-elevated); border-width:0 1.75px 1.75px 0; transform:rotate(45deg); opacity:0; }
.unit.selected { border-color:var(--color-brand); background:var(--color-accent-green-bg); box-shadow:inset 0 0 0 1px var(--color-brand); }
.unit.selected::after { border-color:var(--color-brand); background:var(--color-brand); }
.unit.selected::before { opacity:1; }
.number { flex:none; min-width:30px; text-align:center; font:italic 22px/1.1 var(--font-display); color:var(--color-brand); }
.number small { display:block; font:600 9px var(--font-sans); letter-spacing:.08em; color:var(--color-text-tertiary); }
.unit-text { min-width:0; display:grid; gap:1px; }
.unit-title { font-size:14px; line-height:1.3; overflow-wrap:break-word; }
/* Narrow phones: the number sits above the title so titles keep whole words. */
@container (max-width: 300px) {
  .unit { flex-direction:column; align-items:flex-start; gap:2px; }
  .number { display:flex; align-items:baseline; gap:4px; min-width:0; }
}
.unit-meta { display:flex; flex-wrap:wrap; align-items:center; gap:2px 6px; }
.unit-count { font-size:12px; color:var(--color-text-tertiary); }
.unit-tag { padding:0 6px; border-radius:999px; font-size:11px; font-weight:600; line-height:18px; background:color-mix(in srgb,var(--color-brand) 10%,transparent); color:var(--color-text-secondary); }
.unit-tag.is-open { background:var(--color-accent-orange-bg); color:var(--color-accent-orange); }
/* While a start is confirmed or loading, the other tiles look as unavailable as they are. */
.units:has(input:disabled) .unit:not(.selected) { opacity:.5; }
.confirm { margin-bottom:4px; padding:12px 14px; border:1px solid var(--color-accent-orange-border); border-radius:var(--radius-md); background:var(--color-accent-orange-bg); }
.confirm .confirm-text { margin:0; font-size:13px; color:var(--color-text-secondary); }
.confirm .confirm-text b { display:block; margin-bottom:2px; font-size:15px; color:var(--color-text-primary); }
.confirm-scope { display:block; margin:6px 0 12px; font-size:12.5px; color:var(--color-text-primary); overflow-wrap:anywhere; }
/* Summary: score bar, per-word state and a light add action. */
.score-line { display:flex; align-items:baseline; justify-content:space-between; gap:12px; margin-top:4px; }
.score-rate { font:600 24px var(--font-display); }
.score-rate small { margin-inline-start:1px; font-size:13px; }
.cover .score-meter { height:5px; margin:10px 0 8px; background:color-mix(in srgb,var(--color-surface-elevated) 22%,transparent); }
.cover .score-meter i { background:var(--color-surface-elevated); }
.miss { border-block-start:1px solid var(--color-border); padding:10px 4px; min-height:56px; gap:10px; }
.miss-text { flex:1; min-width:0; }
.miss b { display:block; font-size:19px; line-height:1.25; overflow-wrap:anywhere; }
.miss small { display:block; margin-top:2px; font-size:13px; }
.pos { margin-inline-end:6px; font:italic 13px var(--font-display); color:var(--color-text-tertiary); }
.miss-state { flex:none; padding:2px 8px; border-radius:999px; font-size:12px; font-weight:600; background:var(--color-accent-red-bg); color:var(--color-accent-red); }
.miss.corrected .miss-state { background:var(--color-accent-green-bg); color:var(--color-brand); }
.miss .add { flex:none; min-height:40px; padding:6px 14px; border-radius:999px; font-size:13px; color:var(--color-brand); border-color:color-mix(in srgb,var(--color-brand) 35%,var(--color-border)); }
.miss .add:not(:disabled):hover { border-color:var(--color-brand); background:var(--color-accent-green-bg); }
.miss .add.is-added { position:relative; opacity:1; padding-inline-start:26px; border-color:transparent; background:transparent; }
.miss .add.is-added::before { content:""; position:absolute; left:11px; top:50%; width:4px; height:8px; margin-top:-6px; border:solid currentColor; border-width:0 1.75px 1.75px 0; transform:rotate(45deg); }
.all-correct { padding:12px 14px; border-radius:var(--radius-md); background:var(--color-accent-green-bg); color:var(--color-brand); }
button { font:inherit; border:1px solid var(--color-border); border-radius:var(--radius-md); background:var(--color-surface-elevated); color:var(--color-text-primary); min-height:44px; padding:8px 14px; cursor:pointer; }
button:disabled { opacity:.55; cursor:default; }
button:focus-visible { outline:2px solid var(--color-brand); outline-offset:2px; }
button.back { padding-inline:0; border:0; background:transparent; }
.desktop-title { display: none; }
footer { padding-bottom:calc(12px + env(safe-area-inset-bottom)); border-top:1px solid var(--color-border); background:var(--color-surface-elevated); }
.actions > * { flex:1; }
.actions .primary { color:var(--color-surface-elevated); background:var(--color-brand); font-weight:600; }
.modes { display:grid; grid-template-columns:repeat(3,minmax(0,1fr)); gap:6px; margin:0 0 8px; padding:0; border:0; min-width:0; }
.modes legend { padding:0; margin-bottom:6px; font-size:13px; color:var(--color-text-secondary); }
.modes label { position:relative; display:flex; flex-direction:column; gap:2px; min-height:44px; padding:6px 8px; border:1px solid var(--color-border); border-radius:var(--radius-md); cursor:pointer; text-align:center; }
.modes label.selected { border-color:var(--color-brand); background:var(--color-accent-green-bg); }
.modes input { position:absolute; inset:0; width:100%; height:100%; margin:0; opacity:0; cursor:pointer; }
.modes label:has(input:focus-visible) { outline:2px solid var(--color-brand); outline-offset:2px; }
.modes b { font-size:14px; }
.modes small { font-size:12px; overflow-wrap:anywhere; }
.modes:disabled label { opacity:.55; cursor:default; }
@media (min-width: 1024px) {
  .practice-panel { display: grid; grid-template-columns: minmax(0, 1.65fr) minmax(236px, 1fr); grid-template-rows: auto minmax(0, 1fr); }
  .panel-head, footer, .scroll { max-width: none; margin: 0; }
  .panel-head { grid-column: 1 / -1; padding-inline: var(--desk-pad); }
  .practice-panel:not(.summary) .panel-head { flex-direction: row-reverse; padding-block: 10px; }
  .desktop-title { display: block; margin: 0; font-size: 25px; }
  .practice-panel:not(.summary) .dialog-title, .practice-panel:not(.summary) .scroll > h2 { display: none; }
  .scroll, footer { padding: clamp(16px, 2.5vh, 26px) var(--desk-pad); }
  footer { align-self: start; max-height: 100%; overflow: auto; border: 0; border-inline-start: 1px solid var(--color-border); background: transparent; }
  .cover { padding-block: 14px; }
  .scroll > p { margin-bottom: 0; }
  .units { display: grid; grid-template-columns: repeat(2, minmax(0, 1fr)); gap: 8px; }
  .modes { grid-template-columns: 1fr; gap: 8px; margin-bottom: 18px; }
  .modes legend { font: 600 19px var(--font-display); color: var(--color-text-primary); margin-bottom: 12px; }
  .modes label { display: grid; grid-template-columns: auto 1fr; column-gap: 10px; align-items: center; text-align: left; padding: 10px 12px; }
  .modes input { position: static; opacity: 1; width: 16px; height: 16px; grid-row: span 2; accent-color: var(--color-brand); }
  .modes small { grid-column: 2; }
  .actions { flex-direction: column; align-items: stretch; }
  .actions > span { display: grid; gap: 4px; font-size: 13px; color: var(--color-text-secondary); }
  .selection-scope { white-space: normal; color: var(--color-text-primary); }
  .summary { grid-template-columns: 1fr; grid-template-rows: auto minmax(0, 1fr) auto; }
  .summary .scroll { display: grid; grid-template-columns: minmax(220px, 0.85fr) minmax(0, 1.15fr); grid-template-rows: auto auto 1fr; align-content: start; column-gap: var(--desk-pad); }
  .summary .scroll > h2, .summary .scroll > p, .summary .cover { grid-column: 1; }
  .summary .cover { align-self: start; }
  .summary .mistakes { grid-column: 2; grid-row: 1 / 4; }
  .summary .section { margin-top: 0; }
  .summary footer { padding-block: 14px; border-inline: 0; border-top: 1px solid var(--color-border); }
  .summary .actions { flex-direction: row; justify-content: flex-end; }
  .summary .actions > button { flex: 0 1 auto; }
}
</style>
