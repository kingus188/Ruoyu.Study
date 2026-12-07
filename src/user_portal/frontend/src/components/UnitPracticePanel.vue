<template>
  <div class="practice-panel" :class="{ summary: p.page === 'summary' }">
    <header class="panel-head">
      <button class="back" @click="p.page === 'summary' ? p.open() : p.close()">← {{ p.page === 'summary' ? '选单元' : '背单词' }}</button>
      <span class="dialog-title">单元突击</span>
      <h2 v-if="p.page === 'pick'" class="desktop-title">单元突击</h2>
    </header>
    <div class="scroll">
      <template v-if="p.page === 'pick'">
        <h2>单元突击</h2><p>选择一个单元和出题方式，全部答完后看小结。</p>
        <button v-if="p.session" class="resume" :disabled="p.busy" @click="p.resume">
          {{ p.session.nextQuestion ? '继续上次练习' : '查看最近小结' }}
          <small>{{ scope }} · {{ p.modeLabel(p.session.mode) }} · {{ p.session.roundAnswered }} / {{ p.session.roundTotal }} 题</small>
        </button>
        <div v-if="p.books.length" class="cover">
          <label for="practice-book">练习教材</label>
          <select id="practice-book" :value="p.bookId" :disabled="p.busy || p.confirming" @change="p.selectBook(($event.target as HTMLSelectElement).value)">
            <option v-for="b in p.books" :key="b.id" :value="b.id">{{ b.bookName }}</option>
          </select>
          <small v-if="p.units.length">{{ p.units.length }} 个单元</small>
        </div>
        <div class="section"><h3>选择单元</h3></div>
        <div class="units">
          <label v-for="u in p.units" :key="u.id" class="unit" :class="{selected:p.selectedUnitId === u.id}">
            <span class="number"><small>UNIT</small>{{ u.number }}</span>
            <span>{{ u.title || 'Unit ' + u.number }}</span>
            <input type="radio" name="practice-unit" :checked="p.selectedUnitId === u.id" @change="p.selectUnit(u.id)" :disabled="p.busy || p.confirming" />
          </label>
        </div>
        <p v-if="!p.busy && !p.error && !p.units.length">暂无可选单元。</p>
      </template>
      <template v-else-if="p.session">
        <h2>{{ p.session.round > 1 ? '订正小结' : '本次复习小结' }}</h2><p>{{ scope }} · {{ p.modeLabel(p.session.mode) }}</p>
        <div class="cover"><span>首轮答对</span><div><strong>{{ p.session.firstPassCorrect }}</strong> / {{ p.session.total }} 题</div>
          <small>已订正 {{ p.session.mistakes.length - p.outstanding }} 题 · 待订正 {{ p.outstanding }} 题</small>
          <small v-if="daily" class="daily-words" role="status">今日已背 {{ daily.done }} / {{ daily.total }} 词{{ daily.checkedIn ? ' · ✓ 今日已打卡' : '' }}</small>
        </div>
        <div class="mistakes">
          <div class="section"><h3>首轮错词</h3><small>{{ p.session.mistakes.length }} 个词义</small></div>
          <p v-if="!p.session.mistakes.length">本次复习首轮全部答对。</p>
          <div v-for="m in p.session.mistakes" :key="m.target.meaningId" class="miss">
            <div><b lang="en">{{ m.target.word }}</b><small>{{ m.target.partOfSpeech }} {{ m.target.meaning }}
              {{ m.corrected ? ' · 已订正' : '' }}</small></div>
            <button
              :disabled="p.busy || !p.membershipReady || p.added.has(m.target.meaningId) || p.unavailable.has(m.target.meaningId)" @click="p.add(m.target)">
              {{ p.added.has(m.target.meaningId) ? '已加入' : p.unavailable.has(m.target.meaningId) ? '释义已下架' : '+ 生词本' }}
            </button>
          </div>
        </div>
      </template>
    </div>
    <footer>
      <p v-if="p.error" role="alert">{{ p.error }} <button v-if="p.retryAction" :disabled="p.busy" @click="p.retryAction()">重试</button></p>
      <p v-if="p.busy" role="status">正在读取…</p>
      <template v-if="p.page === 'pick'">
        <div v-if="p.confirming"><p>开始新练习将替换上一次的答题和订正记录。</p>
          <div class="actions"><button @click="p.confirming = false">取消</button><button class="primary" @click="p.start(true)">替换并开始</button></div>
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
          <button class="primary" :disabled="p.busy || !!p.retryAction || !p.ready || !p.selectedUnitId" @click="p.start()">开始练习 →</button>
        </div>
      </template>
      <div v-else class="actions"><button v-if="p.outstanding" class="primary" :disabled="p.busy" @click="p.retryMisses">重练 {{ p.outstanding }} 道错题</button>
        <button @click="p.open">返回选单元</button></div>
    </footer>
  </div>
</template>
<script setup lang="ts">
import { computed, type UnwrapNestedRefs } from 'vue'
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
</script>
<style scoped>
.practice-panel { flex: 1; min-height: 0; display: flex; flex-direction: column; }
.panel-head, footer, .scroll { width:100%; max-width:640px; margin-inline:auto; box-sizing:border-box; }
.panel-head, .section, .actions, .unit, .miss { display:flex; align-items:center; justify-content:space-between; gap:12px; }
.panel-head, footer { flex:none; padding:8px 20px; }
.panel-head { border-bottom:1px solid var(--color-border); color:var(--color-text-secondary); }
.scroll { min-height:0; flex:1; overflow:auto; padding:20px; }
h2,h3,.miss b { font-family:var(--font-display); }
h2 { font-size:30px; margin:0 0 6px; }
p,small { color:var(--color-text-secondary); }
p { margin:4px 0 12px; }
.cover,.resume { width:100%; margin-top:14px; padding:16px 20px; border-radius:var(--radius-md); }
.cover { position:relative; isolation:isolate; overflow:hidden; background:var(--color-brand); color:var(--color-surface-elevated); border-inline-start:5px solid var(--color-brand-light); }
.cover::before { content:""; pointer-events:none; position:absolute; inset:0; z-index:-1; background:repeating-radial-gradient(ellipse at 110% 135%,transparent 0 12px,color-mix(in srgb,var(--color-surface) 24%,transparent) 13px,transparent 14px 19px); mask-image:linear-gradient(90deg,transparent 35%,black); }
.cover::after { content:""; pointer-events:none; position:absolute; right:20px; top:0; width:10px; height:20px; background:var(--color-accent-yellow-border); clip-path:polygon(0 0,100% 0,100% 100%,50% 75%,0 100%); }
.selection-scope { display:block; overflow:hidden; text-overflow:ellipsis; white-space:nowrap; }
.actions > span { min-width:0; }
.cover select { display:block; width:100%; margin-top:6px; font:600 20px var(--font-display); color:inherit; background:transparent; padding:4px 0; border:0; }
.cover option { color:var(--color-text-primary); background:var(--color-surface-elevated); }
.cover label,.cover small { color:inherit; font-size:13px; }
.cover .daily-words { display:block; margin-top:6px; font-weight:600; }
.cover strong { font:48px var(--font-display); }
.section { margin:20px 0 10px; }
.section h3 { margin:0; }
.unit,.miss { border-block-start:1px solid var(--color-border); padding:12px 8px; min-height:54px; }
.unit { cursor:pointer; justify-content:flex-start; }
.unit input { margin-inline-start:auto; width:20px; height:20px; accent-color:var(--color-brand); flex:none; }
.selected,.resume { background:var(--color-accent-green-bg); }
.number { min-width:38px; text-align:center; font:italic 22px var(--font-display); }
.number small,.resume small,.miss small { display:block; }
.number small { font:10px var(--font-sans); }
.miss b { font-size:21px; overflow-wrap:anywhere; }
.miss button { flex:none; }
button { font:inherit; border:1px solid var(--color-border); border-radius:var(--radius-md); background:var(--color-surface-elevated); color:var(--color-text-primary); min-height:44px; padding:8px 14px; cursor:pointer; }
button:disabled { opacity:.55; cursor:default; }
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
  .unit { min-width: 0; border: 1px solid var(--color-border); border-radius: var(--radius-md); padding: 8px 10px; gap: 8px; overflow-wrap: anywhere; }
  .unit.selected { border-color: var(--color-brand); }
  .unit input { width: 16px; height: 16px; }
  .number { font-size: 21px; min-width: 30px; }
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
