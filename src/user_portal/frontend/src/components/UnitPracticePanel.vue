<template>
  <div class="practice-panel" :class="{ summary: p.page === 'summary', 'is-blank': blank, 'is-busy': p.busy }">
    <header class="panel-head">
      <button class="back" @click="p.page === 'summary' ? p.open() : p.close()">
        <svg viewBox="0 0 24 24" aria-hidden="true"><path d="m14.5 6-6 6 6 6" /></svg>{{ p.page === 'summary' ? '选单元' : '背单词' }}
      </button>
      <h2 class="dialog-title">{{ p.page === 'pick' ? '单元突击' : p.session && p.session.round > 1 ? '订正小结' : '本次复习小结' }}</h2>
      <p class="lede">{{ p.page === 'pick' ? '选一个单元和出题方式，全部答完后看小结。' : p.session ? scope + ' · ' + p.modeLabel(p.session.mode) : '' }}</p>
    </header>
    <div ref="scroller" class="scroll">
      <template v-if="p.page === 'pick'">
        <button v-if="p.session && !(p.busy && !p.books.length)" class="resume" :class="{ 'is-done': !p.session.nextQuestion }" :disabled="p.busy" @click="act('resume', p.resume)">
          <span class="resume-text">
            <b>{{ p.session.nextQuestion ? '继续上次练习' : '查看最近小结' }}</b>
            <small>{{ scope }} · {{ p.modeLabel(p.session.mode) }}</small>
            <span class="resume-progress"><span class="resume-meter" aria-hidden="true"><i :style="{ width: percent(p.session.roundAnswered, p.session.roundTotal) + '%' }"></i></span>
              <small class="resume-count">{{ p.session.roundAnswered }} / {{ p.session.roundTotal }} 题</small></span>
          </span>
          <span class="resume-go" :class="{ 'is-pending': pending === 'resume' }" aria-hidden="true"><svg viewBox="0 0 24 24"><path d="m9.5 6 6 6-6 6" /></svg></span>
        </button>
        <!-- The textbook and its units read as one book with its table of contents. -->
        <section v-if="p.books.length || p.units.length || loading" class="book" aria-label="教材与单元">
          <div class="book-head">
            <span class="book-cover" aria-hidden="true"></span>
            <div v-if="p.books.length" class="book-name">
              <label for="practice-book">练习教材</label>
              <select id="practice-book" class="ip-select" :value="p.bookId" :disabled="p.busy || p.confirming" @change="p.selectBook(($event.target as HTMLSelectElement).value)">
                <option v-for="b in p.books" :key="b.id" :value="b.id">{{ b.bookName }}</option>
              </select>
            </div>
            <span v-else class="book-name" aria-hidden="true"><i class="bone bone-label"></i><i class="bone bone-book"></i></span>
            <small v-if="p.units.length" class="book-facts">{{ p.units.length }} 个单元<template v-if="totalWords"> · {{ totalWords }} 词</template></small>
          </div>
          <div v-if="p.units.length" class="units" role="radiogroup" aria-label="选择单元">
            <label v-for="u in p.units" :key="u.id" class="unit" :class="{selected:p.selectedUnitId === u.id}">
              <input type="radio" name="practice-unit" :checked="p.selectedUnitId === u.id" @change="p.selectUnit(u.id)" :disabled="p.busy || p.confirming" />
              <span class="number" :aria-hidden="!u.title || undefined"><span class="sr-only">Unit </span>{{ u.number }}</span>
              <span class="unit-title">{{ u.title || 'Unit ' + u.number }}</span>
              <span class="unit-meta"><small v-if="lastUnitId === u.id" class="unit-tag" :class="{ 'is-open': !!p.session?.nextQuestion }">{{ p.session?.nextQuestion ? '未完成' : '上次练习' }}</small>
                <small v-if="u.wordCount > 0" class="unit-count">{{ u.wordCount }} 词</small></span>
            </label>
          </div>
          <div v-else-if="loading" class="units" aria-hidden="true">
            <span v-for="i in 8" :key="i" class="unit is-bone" :style="{ '--bone-delay': i * 70 + 'ms' }"><i class="bone bone-number"></i><i class="bone bone-title" :class="{ 'is-short': i % 3 === 0 }"></i></span>
          </div>
          <p v-else-if="!p.error" class="book-empty">这本教材暂无可选单元，请换一本试试。</p>
        </section>
        <p v-else-if="!p.error" class="book-empty is-alone">暂无可选单元。</p>
        <p v-if="loading" class="sr-only" role="status">正在读取…</p>
        <p v-if="blank && p.error" class="ip-alert" role="alert">{{ p.error }} <button v-if="p.retryAction" :disabled="p.busy" @click="p.retryAction()">重试</button></p>
      </template>
      <template v-else-if="p.session">
        <div class="cover score">
          <div class="score-text"><span>首轮答对</span>
            <span class="score-line"><strong>{{ p.session.firstPassCorrect }}</strong> / {{ p.session.total }} 题</span>
            <small v-if="p.session.mistakes.length">{{ p.outstanding ? '还有 ' + p.outstanding + ' 个词义待订正' : '错词已全部订正' }}</small></div>
          <span class="score-ring"><svg viewBox="0 0 80 80" aria-hidden="true"><circle cx="40" cy="40" r="35" /><circle v-if="rate" class="score-arc" cx="40" cy="40" r="35" pathLength="100" :stroke-dasharray="rate + ' 100'" /></svg>
            <b class="score-rate">{{ rate }}<small>%</small></b></span>
          <small v-if="daily" class="daily-words" role="status">今日已背 {{ daily.done }} / {{ daily.total }} 词{{ daily.checkedIn ? ' · ✓ 今日已打卡' : '' }}</small>
        </div>
        <p v-if="!p.session.mistakes.length" class="all-correct"><span class="all-correct-mark" aria-hidden="true"><svg viewBox="0 0 24 24"><path d="m5 12.5 4.5 4.5L19 7.5" /></svg></span>本次复习首轮全部答对。</p>
        <div v-else class="mistakes">
          <div class="section"><h3>首轮错词</h3><small>{{ p.session.mistakes.length }} 个词义</small></div>
          <!-- What is still to correct comes first; a corrected word stays listed so it can be saved. -->
          <section v-for="g in missGroups" :key="g.label" class="miss-group" :class="{ corrected: g.corrected }">
            <h4>{{ g.label }}<span>{{ g.items.length }}</span></h4>
            <div v-for="m in g.items" :key="m.target.meaningId" class="miss">
              <div class="miss-text"><b lang="en">{{ m.target.word }}</b><small><i v-if="m.target.partOfSpeech" class="pos">{{ m.target.partOfSpeech }}</i>{{ m.target.meaning }}</small></div>
              <button class="add" :class="{ 'is-added': p.added.has(m.target.meaningId), 'is-pending': pending === m.target.meaningId }"
                :disabled="p.busy || !p.membershipReady || p.added.has(m.target.meaningId) || p.unavailable.has(m.target.meaningId)" @click="act(m.target.meaningId, () => p.add(m.target))">
                {{ p.added.has(m.target.meaningId) ? '已加入' : p.unavailable.has(m.target.meaningId) ? '释义已下架' : '+ 生词本' }}
              </button>
            </div>
          </section>
        </div>
      </template>
    </div>
    <footer>
      <p v-if="p.error && !blank" class="ip-alert" role="alert">{{ p.error }} <button v-if="p.retryAction" :disabled="p.busy" @click="act('again', p.retryAction)">重试</button></p>
      <!-- A retry takes its own button away with the message, so the wait shows in the same place. -->
      <p v-if="p.busy && !loading" :class="pending === 'again' ? 'ip-loading' : 'sr-only'" role="status">正在读取…</p>
      <template v-if="p.page === 'pick'">
        <div v-if="p.confirming" class="confirm" role="group" aria-labelledby="practice-replace-title">
          <p class="confirm-text"><b id="practice-replace-title">{{ p.session?.nextQuestion ? '上次练习还没做完' : '替换上次练习？' }}</b>开始新练习将替换上一次的答题和订正记录。</p>
          <div class="confirm-swap">
            <small v-if="p.session" class="confirm-scope">上次：{{ scope }} · {{ p.modeLabel(p.session.mode) }} · {{ p.session.roundAnswered }} / {{ p.session.roundTotal }} 题</small>
            <small class="confirm-scope is-new">改练：{{ p.unitLabel(p.selectedUnitId, p.bookId) }} · {{ p.modeLabel(p.mode) }}</small>
          </div>
          <div class="actions"><button ref="cancelReplace" @click="cancelConfirm">取消</button><button class="primary" @click="act('start', () => p.start(true))">替换并开始</button></div>
        </div>
        <template v-else>
          <fieldset class="modes" :disabled="p.busy">
            <legend>出题方式</legend>
            <label v-for="m in practiceModes" :key="m.value" :class="{selected:p.mode === m.value}">
              <input type="radio" name="practice-mode" :value="m.value" :checked="p.mode === m.value" @change="p.selectMode(m.value)" />
              <span class="mode-name"><b>{{ m.label }}</b> <i>{{ m.level }}</i></span><small>{{ m.detail }}</small>
              <span class="mode-sample" :data-mode="m.value" aria-hidden="true"><template v-if="m.value === 'choice'"><i></i><i></i><i></i><i></i></template><template v-else-if="m.value === 'mixed'">li<u></u>r<u></u>ry</template><template v-else>library</template></span>
            </label>
          </fieldset>
          <div class="actions start-row">
            <div class="ticket" :class="{ 'is-empty': !selectedUnit }">
              <template v-if="selectedUnit"><b class="selection-scope">{{ p.unitLabel(p.selectedUnitId,p.bookId) }}</b>
                <span v-if="selectedUnit.title" class="ticket-title">{{ selectedUnit.title }}</span>
                <small><template v-if="selectedUnit.wordCount > 0">{{ selectedUnit.wordCount }} 词 · </template>{{ p.modeLabel(p.mode) }}</small></template>
              <span v-else>请选择一个单元</span>
            </div>
            <button ref="startButton" class="primary" :class="{ 'is-pending': pending === 'start' }" :disabled="p.busy || !!p.retryAction || !p.ready || !p.selectedUnitId" @click="act('start', () => p.start())">{{ pending === 'start' ? '正在出题…' : '开始练习' }}<svg v-if="pending !== 'start'" viewBox="0 0 24 24" aria-hidden="true"><path d="M5 12h13m-5-5.5 5.5 5.5-5.5 5.5" /></svg></button>
          </div>
        </template>
      </template>
      <div v-else class="actions"><button @click="p.open">返回选单元</button>
        <button v-if="p.outstanding" class="primary" :class="{ 'is-pending': pending === 'retry' }" :disabled="p.busy" @click="act('retry', p.retryMisses)">重练 {{ p.outstanding }} 道错题</button>
        <button v-else-if="p.nextUnit" class="primary" :disabled="p.busy" @click="p.openNext">练下一单元 · Unit {{ p.nextUnit.number }}</button></div>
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
const selectedUnit = computed(() => p.units.find(u => u.id === p.selectedUnitId))
const totalWords = computed(() => p.units.reduce((sum, u) => sum + (u.wordCount > 0 ? u.wordCount : 0), 0))
// No units to choose from: a skeleton while they are read, otherwise the error or the empty note stands in their place.
const loading = computed(() => p.page === 'pick' && p.busy && !p.units.length)
const blank = computed(() => p.page === 'pick' && !p.busy && !p.units.length)
const rate = computed(() => p.session ? percent(p.session.firstPassCorrect, p.session.total) : 0)
const missGroups = computed(() => [
  { label: '待订正', corrected: false, items: p.session?.mistakes.filter(m => !m.corrected) ?? [] },
  { label: '已订正', corrected: true, items: p.session?.mistakes.filter(m => m.corrected) ?? [] },
].filter(g => g.items.length))
// Every action shares one busy flag; the pressed control alone shows that it is working.
const pending = ref('')
function act(name: string, action: () => void) {
  pending.value = name
  action()
  if (!p.busy) pending.value = ''
}
watch(() => p.busy, busy => { if (!busy) pending.value = '' })
// 练下一单元 opens the picker with a unit already chosen, which may sit below the fold.
const scroller = ref<HTMLElement | null>(null)
watch(() => p.selectedUnitId, id => {
  if (id) scroller.value?.querySelector('.unit.selected')?.scrollIntoView({ block: 'nearest' })
}, { flush: 'post' })
// The confirmation replaces the start button, so focus moves into it and back on cancel.
const cancelReplace = ref<HTMLButtonElement | null>(null), startButton = ref<HTMLButtonElement | null>(null)
watch(() => p.confirming, async open => { if (open) { await nextTick(); cancelReplace.value?.focus() } })
async function cancelConfirm() {
  p.confirming = false
  await nextTick(); startButton.value?.focus()
}
function percent(part: number, whole: number) { return whole > 0 ? Math.min(100, Math.round(part / whole * 100)) : 0 }
</script>
<style scoped>
.practice-panel { flex:1; min-height:0; display:flex; flex-direction:column; }
.panel-head, footer, .scroll { width:100%; max-width:720px; margin-inline:auto; box-sizing:border-box; }
.scroll { min-height:0; flex:1; overflow:auto; padding:14px 16px 20px; display:flex; flex-direction:column; gap:14px; }
.scroll > * { flex:none; }
h2,h3,.miss b { font-family:var(--font-display); }
p { margin:0; }
p,small { color:var(--color-text-secondary); }
svg { flex:none; width:18px; height:18px; fill:none; stroke:currentColor; stroke-width:1.8; stroke-linecap:round; stroke-linejoin:round; }
.sr-only { position:absolute; width:1px; height:1px; margin:-1px; overflow:hidden; clip-path:inset(50%); white-space:nowrap; }

/* Header: one title and one way back, in the same place on both pages. */
.panel-head { flex:none; display:grid; grid-template-columns:1fr auto 1fr; align-items:center; gap:0 12px; padding:6px 16px; border-bottom:1px solid var(--color-border-subtle); }
.panel-head h2 { margin:0; font-size:18px; }
.panel-head .lede { display:none; }
.summary .panel-head .lede { display:block; grid-column:1 / -1; padding-bottom:6px; text-align:center; font-size:12.5px; text-wrap:balance; }
button { font:inherit; border:1px solid var(--color-border); border-radius:var(--radius-md); background:var(--color-surface-elevated); color:var(--color-text-primary); min-height:44px; padding:8px 14px; cursor:pointer; transition:border-color .15s var(--ease-out-quart),background-color .15s var(--ease-out-quart),opacity .15s; }
button:disabled { opacity:.5; cursor:default; }
button:focus-visible { outline:2px solid var(--color-brand); outline-offset:2px; }
button.back { justify-self:start; display:inline-flex; align-items:center; gap:2px; margin-inline-start:-8px; padding-inline:4px 10px; border-color:transparent; background:transparent; color:var(--color-text-secondary); font-size:14px; }

/* Resume: an unfinished round is the likeliest next step, so it is the one filled surface on the page. */
.resume { width:100%; display:flex; align-items:center; gap:16px; padding:14px 16px 14px 18px; text-align:start; color:var(--color-on-brand); border-color:transparent; border-radius:var(--radius-lg); background:radial-gradient(120% 160% at 100% 0%,color-mix(in srgb,var(--color-on-brand) 16%,transparent),transparent 60%),var(--color-brand); box-shadow:0 14px 26px -20px var(--color-brand); }
.resume:disabled { opacity:1; }
.resume-text { flex:1; min-width:0; display:grid; gap:3px; }
.resume b { font-size:16px; }
.resume small { color:inherit; font-size:12.5px; opacity:.86; }
.resume-text > small { overflow:hidden; text-overflow:ellipsis; white-space:nowrap; }
.resume-progress { display:flex; align-items:center; gap:12px; margin-top:5px; }
.resume-meter { flex:1; height:4px; border-radius:999px; overflow:hidden; background:color-mix(in srgb,currentColor 24%,transparent); }
.resume-meter i { display:block; height:100%; border-radius:inherit; background:currentColor; }
.resume .resume-count { flex:none; opacity:1; font-variant-numeric:tabular-nums; }
.resume-go { flex:none; display:grid; place-items:center; width:38px; height:38px; border-radius:50%; background:var(--color-on-brand); color:var(--color-brand); transition:transform .2s var(--ease-out-quart); }
.resume.is-done { color:var(--color-text-primary); border-color:var(--color-border); background:var(--color-surface-elevated); box-shadow:none; }
.resume.is-done .resume-progress { display:none; }
.resume.is-done .resume-go { background:var(--tint-brand); }
.resume-go.is-pending svg { display:none; }

/* The book and its table of contents. */
.book { border:1px solid var(--color-border); border-radius:var(--radius-lg); background:var(--color-surface-elevated); container-type:inline-size; }
.book-head { position:relative; display:flex; align-items:center; gap:14px; padding:12px 16px 12px 18px; border-bottom:1px solid var(--color-border-subtle); }
.book-cover { position:relative; flex:none; width:30px; height:38px; border-radius:3px 5px 5px 3px; background:linear-gradient(90deg,color-mix(in srgb,var(--color-on-brand) 26%,transparent) 0 1px,transparent 1px) 5px 0 / 100% 100% no-repeat,var(--color-brand); box-shadow:2px 3px 8px -3px color-mix(in srgb,var(--color-text-primary) 45%,transparent); }
.book-cover::before { content:""; position:absolute; left:11px; right:6px; top:10px; height:5px; border-block:1px solid color-mix(in srgb,var(--color-on-brand) 75%,transparent); }
.book-cover::after { content:""; position:absolute; right:5px; bottom:-4px; width:5px; height:11px; background:var(--color-accent-yellow-border); clip-path:polygon(0 0,100% 0,100% 100%,50% 74%,0 100%); }
.book-name { flex:1; min-width:0; }
.book-name label { display:block; font-size:12px; color:var(--color-text-tertiary); }
.book-name select { max-width:100%; min-height:28px; border:0; border-radius:6px; padding:0; background-color:transparent; color:var(--color-text-primary); font:600 17px var(--font-display); --ip-select-inset:0px; }
.book-name select:disabled { opacity:1; }
.book-name select:focus-visible { outline:2px solid var(--color-brand); outline-offset:3px; }
.book-name option { color:var(--color-text-primary); background:var(--color-surface-elevated); font:15px var(--font-sans); }
/* On a phone the facts share the label's line, so the textbook name keeps the full width. */
.book-facts { position:absolute; top:13px; right:16px; font-size:12px; color:var(--color-text-tertiary); font-variant-numeric:tabular-nums; }
.units { display:grid; gap:2px; padding:6px; }
.unit { position:relative; display:flex; align-items:center; gap:12px; min-width:0; min-height:48px; padding:6px 12px 6px 6px; box-sizing:border-box; border-radius:var(--radius-md); cursor:pointer; transition:background-color .15s var(--ease-out-quart),box-shadow .15s var(--ease-out-quart),opacity .15s; }
.unit input { position:absolute; inset:0; z-index:1; width:100%; height:100%; margin:0; opacity:0; cursor:inherit; }
.unit:has(input:disabled) { cursor:default; }
.unit:has(input:focus-visible) { outline:2px solid var(--color-brand); outline-offset:-1px; }
.number { flex:none; display:grid; place-items:center; width:36px; height:36px; border-radius:var(--radius-sm); font:500 18px/1 var(--font-display); font-variant-numeric:lining-nums; color:var(--color-brand); background:color-mix(in srgb,var(--color-surface-subtle) 65%,transparent); transition:background-color .15s var(--ease-out-quart),color .15s var(--ease-out-quart); }
.unit-title { flex:1; min-width:0; font-size:14.5px; line-height:1.35; overflow-wrap:break-word; }
.unit-meta { flex:none; display:flex; align-items:center; gap:8px; }
.unit-count { font-size:12.5px; color:var(--color-text-tertiary); font-variant-numeric:tabular-nums; }
.unit-tag { padding:0 7px; border-radius:999px; font-size:11px; font-weight:600; line-height:19px; background:var(--color-surface-subtle); color:var(--color-text-secondary); }
.unit-tag.is-open { background:var(--color-accent-orange-bg); color:var(--color-accent-orange); }
.unit.selected { background:var(--tint-brand); box-shadow:inset 0 0 0 1.5px var(--color-brand); }
.unit.selected .number { background:var(--color-brand); color:var(--color-on-brand); }
/* While a start is confirmed or loading, the other units look as unavailable as they are. */
.units:has(input:disabled) .unit:not(.selected) { opacity:.45; }
@container (min-width: 560px) {
  .units { grid-template-columns:repeat(2,minmax(0,1fr)); gap:4px 6px; padding:8px; }
  .unit { min-height:52px; }
  .book-facts { position:static; flex:none; font-size:12.5px; }
}
.book-empty { padding:36px 20px; text-align:center; font-size:14px; }
.book-empty.is-alone { border:1px dashed var(--color-border); border-radius:var(--radius-lg); }
.bone { display:block; border-radius:6px; background:linear-gradient(100deg,transparent 30%,color-mix(in srgb,var(--color-surface-elevated) 70%,transparent) 50%,transparent 70%) 160% 0 / 220% 100% no-repeat,var(--color-surface-subtle); animation:practice-shimmer 1.6s var(--ease-in-out-quart) var(--bone-delay,0ms) infinite; }
.bone-label { width:52px; height:10px; margin-bottom:8px; }
.bone-book { width:min(200px,70%); height:17px; }
.bone-number { width:36px; height:36px; border-radius:var(--radius-sm); }
.bone-title { width:62%; height:13px; }
.bone-title.is-short { width:42%; }
.unit.is-bone { cursor:default; }
@keyframes practice-shimmer { to { background-position:-60% 0,0 0; } }

/* Action area. */
footer { flex:none; display:flex; flex-direction:column; gap:10px; padding:12px 16px calc(12px + env(safe-area-inset-bottom)); border-top:1px solid var(--color-border-subtle); background:var(--color-surface-elevated); }
.is-blank footer { display:none; }
.actions { display:flex; align-items:center; gap:10px; }
.actions > * { flex:1; min-width:0; }
.primary { display:inline-flex; align-items:center; justify-content:center; gap:8px; border-color:transparent; background:var(--color-brand); color:var(--color-on-brand); font-weight:600; }
.is-pending.primary:disabled { opacity:.8; }
.is-pending.primary::before, .add.is-pending::before, .resume-go.is-pending::before { content:""; box-sizing:border-box; flex:none; width:14px; height:14px; border:2px solid color-mix(in srgb,currentColor 35%,transparent); border-top-color:currentColor; border-radius:50%; animation:practice-spin .8s linear infinite; }
@keyframes practice-spin { to { transform:rotate(1turn); } }
.modes { display:grid; grid-template-columns:repeat(3,minmax(0,1fr)); gap:8px; min-width:0; margin:0; padding:0; border:0; }
.modes legend { position:absolute; width:1px; height:1px; overflow:hidden; clip-path:inset(50%); }
.modes label { position:relative; display:grid; align-content:center; gap:2px; min-height:52px; padding:6px 10px; box-sizing:border-box; border:1px solid var(--color-border); border-radius:var(--radius-md); cursor:pointer; transition:border-color .15s var(--ease-out-quart),background-color .15s var(--ease-out-quart); }
.modes label.selected { border-color:var(--color-brand); background:var(--tint-brand); box-shadow:inset 0 0 0 .5px var(--color-brand); }
.modes input { position:absolute; inset:0; width:100%; height:100%; margin:0; opacity:0; cursor:inherit; }
.modes label:has(input:focus-visible) { outline:2px solid var(--color-brand); outline-offset:2px; }
.modes:disabled label { opacity:.55; cursor:default; }
.mode-name { display:flex; align-items:baseline; gap:6px; }
.mode-name b { font-size:14.5px; }
.mode-name i { font-style:normal; font-size:11.5px; color:var(--color-text-tertiary); }
.selected .mode-name :is(b,i) { color:var(--color-brand); }
.modes small { font-size:12px; line-height:1.35; }
.mode-sample { display:none; }
.ticket { display:grid; gap:1px; font-size:13px; color:var(--color-text-secondary); }
.ticket .selection-scope { font-size:15px; color:var(--color-text-primary); }
.ticket-title { display:none; }
.ticket small { font-size:12.5px; }
.confirm { display:grid; gap:12px; }
.confirm-text { font-size:13px; }
.confirm-text b { display:block; margin-bottom:3px; font:600 17px var(--font-display); color:var(--color-text-primary); }
.confirm-swap { display:grid; gap:6px; padding:10px 14px; border-radius:var(--radius-md); background:color-mix(in srgb,var(--color-surface-subtle) 60%,transparent); }
.confirm-scope { font-size:12.5px; line-height:1.45; overflow-wrap:anywhere; }
.confirm-scope.is-new { color:var(--color-brand); font-weight:600; }

/* Summary: the result, then the words that still need work. */
.cover { position:relative; isolation:isolate; overflow:hidden; display:grid; grid-template-columns:minmax(0,1fr) auto; align-items:center; gap:14px 16px; padding:20px 22px; border-radius:var(--radius-lg); background:var(--color-brand); color:var(--color-on-brand); }
.cover::before { content:""; pointer-events:none; position:absolute; inset:0; z-index:-1; background:repeating-radial-gradient(ellipse at 110% 135%,transparent 0 12px,color-mix(in srgb,var(--color-on-brand) 20%,transparent) 13px,transparent 14px 19px); mask-image:linear-gradient(90deg,transparent 35%,black); }
.cover small { color:inherit; }
.score-line { white-space:nowrap; }
.score-text { display:grid; gap:4px; font-size:14px; }
.score-text small { font-size:13px; opacity:.88; }
.cover strong { font:52px/1.05 var(--font-display); }
.score-ring { position:relative; display:grid; place-items:center; width:104px; height:104px; }
.score-ring svg { position:absolute; inset:0; width:100%; height:100%; transform:rotate(-90deg); stroke-width:6; }
.score-ring circle { stroke:color-mix(in srgb,var(--color-on-brand) 22%,transparent); }
.score-ring .score-arc { stroke:var(--color-on-brand); animation:practice-arc .9s var(--ease-out-quart) both; }
@keyframes practice-arc { from { stroke-dashoffset:100; } to { stroke-dashoffset:0; } }
.score-rate { font:600 28px/1 var(--font-display); }
.score-rate small { margin-inline-start:1px; font-size:14px; }
.cover .daily-words { grid-column:1 / -1; padding-top:12px; border-top:1px solid color-mix(in srgb,var(--color-on-brand) 22%,transparent); font-size:13px; font-weight:600; }
.section { display:flex; align-items:baseline; justify-content:space-between; gap:12px; margin-bottom:8px; }
.section h3 { margin:0; font-size:18px; }
.miss-group { border:1px solid var(--color-border); border-radius:var(--radius-lg); background:var(--color-surface-elevated); overflow:hidden; }
.miss-group + .miss-group { margin-top:12px; }
h4 { display:flex; align-items:center; gap:8px; margin:0; padding:9px 16px; font-size:13px; font-weight:600; color:var(--color-accent-red); background:color-mix(in srgb,var(--color-accent-red-bg) 60%,transparent); }
h4::before { content:""; width:7px; height:7px; border-radius:50%; background:currentColor; }
h4 span { font-variant-numeric:tabular-nums; opacity:.8; }
.corrected h4 { color:var(--color-accent-green); background:color-mix(in srgb,var(--color-accent-green-bg) 60%,transparent); }
.miss { display:flex; align-items:center; gap:12px; min-height:60px; padding:9px 12px 9px 16px; box-sizing:border-box; }
.miss + .miss { border-top:1px solid var(--color-border-subtle); }
.miss-text { flex:1; min-width:0; }
.miss b { display:block; font-size:18px; line-height:1.25; overflow-wrap:anywhere; }
.miss small { display:block; margin-top:2px; font-size:13px; }
.pos { margin-inline-end:6px; font:italic 13px var(--font-display); color:var(--color-text-tertiary); }
.add { flex:none; display:inline-flex; align-items:center; justify-content:center; gap:6px; min-width:88px; min-height:40px; padding:6px 14px; border-radius:999px; font-size:13px; color:var(--color-brand); border-color:color-mix(in srgb,var(--color-brand) 35%,var(--color-border)); }
.is-busy .add:disabled { opacity:1; }
.add.is-added { opacity:1; border-color:transparent; background:transparent; color:var(--color-text-secondary); }
.add.is-added::before { content:""; width:4px; height:8px; margin-top:-3px; border:solid var(--color-brand); border-width:0 1.75px 1.75px 0; transform:rotate(45deg); }
.all-correct { display:grid; justify-items:center; gap:14px; padding:36px 20px; font:600 18px var(--font-display); color:var(--color-text-primary); }
.all-correct-mark { display:grid; place-items:center; width:56px; height:56px; border-radius:50%; background:var(--color-accent-green-bg); color:var(--color-accent-green); }
.all-correct-mark svg { width:28px; height:28px; stroke-width:2.2; }

@media (max-width: 359px) {
  .modes { gap:6px; }
  .modes label { padding-inline:7px; }
  .modes small { font-size:11px; letter-spacing:-.02em; }
  .mode-name { gap:4px; }
}
@media (hover: hover) {
  .unit:not(.selected):not(:has(input:disabled)):hover { background:color-mix(in srgb,var(--color-surface-subtle) 55%,transparent); }
  .modes:not(:disabled) label:not(.selected):hover, button:not(:disabled):not(.back, .primary, .resume):hover { border-color:var(--color-border-hover); }
  .add:not(:disabled):hover { border-color:var(--color-brand); background:var(--tint-brand); }
  .primary:not(:disabled):hover { background:var(--color-brand-light); }
  .back:hover { color:var(--color-brand); }
  .resume:not(:disabled):hover .resume-go { transform:translateX(3px); }
}
@media (min-width: 1024px) {
  .practice-panel { display:grid; grid-template-columns:minmax(0,1fr) clamp(280px,31%,360px); grid-template-rows:auto minmax(0,1fr); }
  .panel-head, footer, .scroll { max-width:none; margin:0; }
  .panel-head { grid-column:1 / -1; grid-template-columns:auto auto minmax(0,1fr); gap:0 14px; padding:12px var(--desk-pad); }
  .panel-head h2 { padding-inline-start:16px; border-inline-start:1px solid var(--color-border); font-size:22px; line-height:1.3; }
  .panel-head .lede, .summary .panel-head .lede { display:block; grid-column:auto; padding:0; text-align:end; font-size:13px; color:var(--color-text-tertiary); overflow:hidden; text-overflow:ellipsis; white-space:nowrap; }
  .scroll { padding:clamp(16px,2.5vh,24px) var(--desk-pad); }
  /* Setting up: the mode, then the chosen unit and the start button, on one tinted column. */
  footer { gap:18px; min-height:0; overflow:auto; padding:clamp(16px,2.5vh,24px) clamp(18px,2vw,28px); border:0; border-inline-start:1px solid var(--color-border-subtle); background:color-mix(in srgb,var(--color-surface-subtle) 32%,transparent); }
  .is-blank footer { display:flex; }
  .modes { grid-template-columns:1fr; }
  .modes legend { position:static; width:auto; height:auto; clip-path:none; margin-bottom:12px; padding:0; font:600 17px var(--font-display); color:var(--color-text-primary); }
  .modes label { grid-template-columns:minmax(0,1fr) auto; column-gap:12px; min-height:64px; padding:10px 14px; background-color:var(--color-surface-elevated); }
  .modes label > small { grid-column:1; }
  .mode-sample { grid-column:2; grid-row:1 / 3; align-self:center; display:flex; align-items:center; font:500 14px var(--font-mono); color:var(--color-text-tertiary); }
  .mode-sample[data-mode="choice"] { display:grid; grid-template-columns:repeat(2,20px); gap:4px; }
  .mode-sample[data-mode="choice"] i { height:8px; border-radius:3px; background:color-mix(in srgb,currentColor 30%,transparent); }
  .mode-sample[data-mode="choice"] i:nth-child(2) { background:var(--color-brand); }
  .mode-sample u { width:8px; height:14px; margin-inline:1px; border-bottom:2px solid var(--color-brand); }
  .mode-sample[data-mode="spelling"]::after { content:""; width:1.5px; height:15px; margin-inline-start:2px; background:var(--color-brand); }
  .start-row { flex-direction:column; align-items:stretch; gap:14px; }
  .start-row > * { flex:none; }
  .ticket { gap:3px; padding:14px 16px; border:1px solid var(--color-border); border-radius:var(--radius-md); background:var(--color-surface-elevated); }
  .ticket.is-empty { border-style:dashed; background:transparent; text-align:center; }
  .ticket .selection-scope { font:600 18px var(--font-display); }
  .ticket-title { display:block; font-size:14px; line-height:1.4; color:var(--color-text-primary); }
  .start-row .primary { min-height:48px; }
  .summary { grid-template-columns:1fr; grid-template-rows:auto minmax(0,1fr) auto; }
  .summary .scroll { display:grid; grid-template-columns:minmax(280px,.8fr) minmax(0,1.2fr); align-content:start; align-items:start; gap:var(--desk-pad); }
  .summary .cover { position:sticky; top:0; padding:clamp(20px,2vw,28px); }
  .score-ring { width:clamp(84px,8vw,112px); height:clamp(84px,8vw,112px); }
  .score-rate { font-size:clamp(23px,2vw,28px); }
  .cover strong { font-size:clamp(42px,3.8vw,52px); }
  .summary .scroll:has(.all-correct) { grid-template-columns:minmax(0,520px); justify-content:center; align-content:center; gap:8px; }
  .summary .scroll:has(.all-correct) .cover { position:relative; }
  .summary footer { padding:14px var(--desk-pad); border-inline:0; border-top:1px solid var(--color-border-subtle); overflow:visible; }
  .summary .actions { justify-content:flex-end; }
  .summary .actions > button { flex:0 1 auto; padding-inline:20px; }
}
@media (prefers-reduced-motion: reduce) {
  .score-arc, .bone { animation:none !important; }
  .resume-go { transition:none; }
}
</style>
