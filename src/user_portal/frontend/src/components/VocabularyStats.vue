<template>
  <section class="statistics" aria-label="我的词汇统计">
    <h2 v-if="!embedded">我的统计</h2>
    <p v-if="!studentId" class="panel empty">请登录并选择学生后查看统计</p>
    <template v-else>
      <p v-if="overviewError" class="ip-alert" role="alert">{{ overviewError }} <button @click="loadOverview">重试概览</button></p>
      <p v-if="overviewLoading && !overview" class="loading" role="status">正在读取概览…</p>
      <div class="overview" :class="{ panel: overview }">
        <button type="button" class="refresh" :class="{ busy }" :disabled="busy" @click="reload">
          <span class="refresh-icon" aria-hidden="true"></span>刷新
        </button>
        <template v-if="overview">
          <div class="metrics">
            <p>已掌握词汇</p>
            <p class="total" :class="{ large: overview.vocabularySize >= 10000 }"><strong>{{ number.format(overview.vocabularySize) }}</strong> 词</p>
            <p class="due" :class="{ 'has-due': overview.dueReviews > 0 }">
              <span class="metric-icon--due" aria-hidden="true"></span>全部到期复习
              <b>{{ number.format(overview.dueReviews) }}</b> 个词义
            </p>
          </div>
          <div class="distribution">
            <h3>记忆阶段</h3>
            <button type="button" class="explain" :aria-expanded="showExplanation" @click="showExplanation = !showExplanation">数据说明</button>
            <p v-show="showExplanation" class="explanation">新词仅统计当前计划范围；其他阶段来自全部学习历史。各阶段之和不代表计划总词数，词汇量也不是真实词汇量估算。到期复习按词义卡计数。</p>
            <div class="stage-bar" aria-hidden="true">
              <template v-for="stage in stages" :key="stage.id">
                <i v-if="overview.stages[stage.id]" :class="stage.id" :style="{ flexGrow: overview.stages[stage.id] }"></i>
              </template>
            </div>
            <dl class="stages">
              <div v-for="stage in stages" :key="stage.id" :class="stage.id">
                <dt>{{ stage.label }}</dt><dd>{{ number.format(overview.stages[stage.id]) }}</dd>
              </div>
            </dl>
            <p v-if="overview.plan" class="plan">
              <span class="plan-status">计划{{ vocabularyPlanStatus(overview.plan.status) }}</span>
              <span>每组 {{ overview.plan.dailyNewWords }} 词</span>
              <span v-if="overview.plan.bookId">当前范围共 {{ number.format(overview.plan.totalWords) }} 词</span>
              <span v-else>未设置词书</span>
            </p>
            <p v-else class="plan">没有进行中的计划，仍可查看历史统计。</p>
          </div>
        </template>
      </div>
      <div ref="listHead" class="section-head" tabindex="-1">
        <h3>易错词义</h3>
        <span v-if="errorProne">近 {{ errorProne.thresholds.windowDays }} 天 · 共 {{ errorProne.total }} 个</span>
        <button v-if="errorProne?.items.length" type="button" class="hide-meanings" @click="toggleMeanings">
          <svg aria-hidden="true" viewBox="0 0 24 24" width="17" height="17" fill="none" stroke="currentColor" stroke-width="1.7" stroke-linecap="round">
            <path d="M2 12q10-16 20 0-10 16-20 0Z"/><circle cx="12" cy="12" r="3"/>
            <path v-if="!hidden" d="M4 4l16 16"/>
          </svg>
          {{ hidden ? '显示释义' : '隐藏释义' }}
        </button>
      </div>
      <p v-if="errorProneError" class="ip-alert" role="alert">{{ errorProneError }} <button @click="changePage(failedPage)">重试易错词</button></p>
      <p v-if="errorProneLoading" class="loading" role="status">正在读取易错词…</p>
      <template v-if="errorProne">
        <p v-if="errorProne.historyInsufficient" class="warning-box" role="note">历史数据不足，部分易错词义可能尚未识别。</p>
        <p v-if="!errorProne.items.length && !errorProneError" class="empty">当前页没有符合条件的易错词义</p>
        <div v-if="errorProne.items.length" class="panel records">
          <div class="columns" aria-hidden="true">
            <span>单词与释义</span><span>错误率</span><span>各题型正确率</span><span>入选原因</span>
          </div>
          <article v-for="item in errorProne.items" :key="JSON.stringify([item.wordKey, item.meaningKey])" class="meaning-card">
            <div class="word">
              <h4 lang="en">{{ item.word }}</h4>
              <button v-if="hidden" type="button" class="reveal"
                :aria-label="item.word + (revealed.has(item) ? ' ' + item.meaning + '，隐藏释义' : ' 查看释义')"
                :aria-expanded="revealed.has(item)" @click="toggle(revealed, item)">
                {{ revealed.has(item) ? item.meaning : '查看释义' }}
              </button>
              <p v-else class="meaning">{{ item.meaning }}</p>
              <p v-if="item.snapshotIncomplete" class="note">词义快照不完整，已使用保存的词义键显示</p>
            </div>
            <div class="error-rate" :class="{ 'has-rate': item.errorRate !== null }" :style="item.errorRate === null ? undefined : { '--rate': item.errorRate }">
              <strong>{{ item.attemptCount ? `错 ${item.errorCount}/${item.attemptCount}` : '—' }}</strong>
              <span><small>错误率 </small>{{ vocabularyPercent(item.errorRate) }}</span>
            </div>
            <div class="directions">
              <div v-for="{ label, counts } in directions(item)" :key="label" :class="tone(counts.correctRate)" role="group" :aria-label="`${label}：作答 ${counts.attempts} 次，错误 ${counts.errors} 次，正确率 ${vocabularyPercent(counts.correctRate)}`">
                <span>{{ label }}</span><div class="rate" aria-hidden="true"><i :style="{ width: Math.round((counts.correctRate ?? 0) * 100) + '%' }"></i></div><b>{{ vocabularyPercent(counts.correctRate) }}</b>
              </div>
            </div>
            <div class="reasons">
              <span v-for="reason in item.reasons" :key="reason" :class="reason">
                {{ reason === 'high-error-rate' ? '错误率高' : '反复遗忘' }}
              </span>
              <span v-if="item.historyInsufficient" class="warning">历史数据不足</span>
            </div>
            <button class="expand" type="button" :aria-label="item.word + ' 详细记录'" :aria-expanded="expanded.has(item)" @click="toggle(expanded, item)">
              <span>详细记录</span>
            </button>
            <div v-show="expanded.has(item)" class="detail">
              <p>真实作答 {{ item.attemptCount }} 次 · 错误 {{ item.errorCount }} 次 · 正确率按方向：英→中 {{ item.englishToChinese.attempts }} 次作答，中→英 {{ item.chineseToEnglish.attempts }} 次作答，填字母 {{ item.fillLetters.attempts }} 次作答、错误 {{ item.fillLetters.errors }} 次</p>
              <p>复习→重新学习：已记录 {{ item.recordedForgetCount }} 次；窗口总次数 {{ item.forgetCount === null ? '未知（历史数据不足）' : item.forgetCount + ' 次' }}</p>
              <p>入选依据：{{ item.reasons.map(reason => reason === 'high-error-rate' ? '真实作答错误率达到阈值' : '已记录的真实遗忘达到阈值').join('；') }}</p>
              <p :class="{ warning: item.historyInsufficient }"><strong v-if="item.historyInsufficient">历史数据不足 · </strong>状态覆盖起点：{{ vocabularyTime(item.stateCoverageStart) }}</p>
              <p class="note">作答覆盖起点：{{ vocabularyTime(item.answerCoverageStart) }} · 最近作答：{{ item.lastAnsweredAt ? vocabularyTime(item.lastAnsweredAt) : '暂无作答' }}</p>
            </div>
          </article>
        </div>
        <details class="coverage">
          <summary>判定依据与数据覆盖</summary>
          <p>统计区间：{{ vocabularyTime(errorProne.windowStart) }} 至 {{ vocabularyTime(errorProne.windowEnd) }}</p>
          <p>判定依据：作答至少 {{ errorProne.thresholds.minimumAttempts }} 次且错误率 ≥ {{ vocabularyPercent(errorProne.thresholds.errorRateThreshold) }}，或已记录的复习→重新学习至少 {{ errorProne.thresholds.minimumForgetCount }} 次；掌握后自动移出。</p>
          <p :class="{ warning: errorProne.historyInsufficient }"><strong v-if="errorProne.historyInsufficient">历史数据不足 · </strong>状态覆盖起点：{{ vocabularyTime(errorProne.stateCoverageStart) }}</p>
          <p>作答覆盖起点：{{ vocabularyTime(errorProne.answerCoverageStart) }} · 已知状态日志 {{ errorProne.knownStateLogCount }} 条，未知 {{ errorProne.unknownStateLogCount }} 条</p>
          <p class="note">覆盖针对所有已保存记录，包含本页以外及已掌握词义；缺失历史不补算，可能漏掉仅因缺失记录达到阈值的词义。</p>
        </details>
        <nav class="pagination" aria-label="易错词分页">
          <button class="prev" :disabled="errorProneLoading || errorProne.page <= 1" @click="changePage(errorProne.page - 1)">上一页</button>
          <span>第 <b>{{ errorProne.page }}</b> 页 · 共 {{ errorProne.total }} 个词义</span>
          <button class="next" :disabled="errorProneLoading || errorProne.page * errorProne.size >= errorProne.total" @click="changePage(errorProne.page + 1)">下一页</button>
        </nav>
      </template>
    </template>
  </section>
</template>
<script setup lang="ts">
import { computed, nextTick, ref, watch } from 'vue'
import { useVocabularyStats } from '../composables/useVocabularyStats'
import { vocabularyPercent, vocabularyTime, vocabularyPlanStatus } from '../types/vocabularyStats'
import type { VocabularyErrorProneItem } from '../types/vocabularyStats'

type DirectionCounts = VocabularyErrorProneItem['fillLetters']
/** The three core directions always show; part-of-speech when present; linked directions once attempted. */
const directions = (item: VocabularyErrorProneItem): { label: string; counts: DirectionCounts }[] => [
  { label: '英→中', counts: item.englishToChinese },
  { label: '中→英', counts: item.chineseToEnglish },
  { label: '填字母', counts: item.fillLetters },
  ...(item.partOfSpeechChoice ? [{ label: '词性选择', counts: item.partOfSpeechChoice }] : []),
  ...(item.formChoice?.attempts ? [{ label: '变形选择', counts: item.formChoice }] : []),
  ...(item.relationChoice?.attempts ? [{ label: '关系辨认', counts: item.relationChoice }] : []),
  ...(item.formFill?.attempts ? [{ label: '变形拼写', counts: item.formFill }] : []),
]
/** Correct-rate tone for the bar colour: below 50% low, below 80% mid, otherwise high. */
const tone = (rate: number | null) => rate === null ? 'tone-none' : rate < 0.5 ? 'tone-low' : rate < 0.8 ? 'tone-mid' : 'tone-high'
withDefaults(defineProps<{ embedded?: boolean }>(), { embedded: false })
const { studentId, overview, errorProne, overviewLoading, errorProneLoading, overviewError, errorProneError, failedPage, reload, loadOverview, loadPage } = useVocabularyStats()
const busy = computed(() => overviewLoading.value || errorProneLoading.value)
const number = new Intl.NumberFormat('zh-CN')
const stages = [
  { id: 'new', label: '新词' },
  { id: 'learning', label: '学习中' },
  { id: 'familiar', label: '熟悉' },
  { id: 'mastered', label: '掌握' },
] as const

const showExplanation = ref(false)
const hidden = ref(false)
const revealed = ref(new Set<VocabularyErrorProneItem>())
const expanded = ref(new Set<VocabularyErrorProneItem>())
const listHead = ref<HTMLElement>()
function toggle(items: Set<VocabularyErrorProneItem>, item: VocabularyErrorProneItem) {
  if (items.has(item)) items.delete(item)
  else items.add(item)
}
function toggleMeanings() {
  hidden.value = !hidden.value
  revealed.value.clear()
}
watch(studentId, () => { hidden.value = false })
watch(errorProne, () => {
  revealed.value.clear()
  expanded.value.clear()
})

async function changePage(page?: number) {
  const id = studentId.value
  await loadPage(page)
  await nextTick()
  if (studentId.value !== id || errorProneLoading.value) return
  listHead.value?.focus({ preventScroll: true })
  listHead.value?.scrollIntoView({ block: 'start' })
}
</script>

<style scoped>
.metric-icon--due { --icon: url("data:image/svg+xml,%3Csvg xmlns='http://www.w3.org/2000/svg' viewBox='0 0 24 24' fill='none' stroke='black' stroke-width='1.7' stroke-linecap='round' stroke-linejoin='round'%3E%3Ccircle cx='12' cy='13' r='8'/%3E%3Cpath d='M12 9v4l2.5 2M9.5 2.5h5'/%3E%3C/svg%3E"); }
.refresh-icon { --icon: url("data:image/svg+xml,%3Csvg xmlns='http://www.w3.org/2000/svg' viewBox='0 0 24 24' fill='none' stroke='black' stroke-width='2' stroke-linecap='round' stroke-linejoin='round'%3E%3Cpath d='M20 11a8 8 0 1 0-2.3 5.7M20 4v7h-7'/%3E%3C/svg%3E"); }

.statistics {
  width: 100%;
  container-type: inline-size;
  display: grid;
  grid-template-columns: minmax(0, 1fr);
  gap: 12px;
  color: var(--color-text-primary);
  font-variant-numeric: tabular-nums;
  overflow-wrap: anywhere;
}
.panel {
  background: var(--color-surface-elevated);
  border-radius: var(--radius-lg);
  border: 1px solid var(--color-border);
  box-shadow: var(--shadow-rest);
}
h3, h4 { font: 600 18px/1.4 var(--font-display); }
button, summary {
  display: inline-flex;
  align-items: center;
  justify-content: center;
  gap: 6px;
  padding: 0;
  border: 0;
  background: transparent;
  color: var(--color-text-secondary);
  font: 500 13px/1.5 var(--font-sans);
  border-radius: var(--radius-sm);
  cursor: pointer;
  transition: background-color .2s var(--ease-out-quart), color .2s var(--ease-out-quart);
}
button:hover:not(:disabled), summary:hover { color: var(--color-brand); background: var(--color-surface-subtle); }
button:focus-visible, summary:focus-visible { outline: 2px solid var(--color-brand); outline-offset: 2px; }
button:active:not(:disabled) { transform: scale(.97); }
button:disabled { opacity: .55; cursor: default; }
.refresh-icon, .metric-icon--due { width: 16px; height: 16px; background: currentColor; mask: var(--icon) center / contain no-repeat; }
.overview { display: grid; justify-items: end; }
.overview.panel { grid-template-columns: 35% minmax(0, 1fr); justify-items: stretch; }
.refresh { padding: 0 9px; min-height: 36px; color: var(--color-brand); }
.panel .refresh { grid-area: 1 / 2; place-self: start end; z-index: 1; margin: 13px 16px 0 0; }
.refresh.busy .refresh-icon { animation: spin .9s linear infinite; }
.metrics {
  margin: -1px;
  border-radius: var(--radius-lg) 0 0 var(--radius-lg);
  color: var(--paper-high);
  background: url('./vocabulary-book.svg') no-repeat right center / 51% auto,
    linear-gradient(115deg, color-mix(in srgb, var(--ink) 60%, var(--color-brand)), var(--color-brand));
  padding: 24px 7%;
  font-size: 14px;
  display: flex;
  flex-direction: column;
  align-items: flex-start;
  justify-content: center;
}
.total { display: flex; align-items: baseline; gap: 9px; margin: 4px 0 20px; }
.total strong { font: 600 clamp(40px, 5cqi, 54px)/1.2 var(--font-display); letter-spacing: -.025em; }
.total.large strong { font-size: clamp(26px, 3.5cqi, 40px); }
.due { display: flex; flex-wrap: wrap; align-items: center; gap: 4px; font-size: 12px; }
.due b { font-size: 16px; }
.has-due b, .has-due .metric-icon--due { color: color-mix(in srgb, var(--gold) 48%, var(--paper-high)); }
.distribution { grid-area: 1 / 2; padding: 16px 26px; display: grid; grid-template-columns: auto 1fr; align-items: center; gap: 13px; }
.distribution h3 { font-size: 16px; }
details { font-size: 13px; color: var(--color-text-secondary); }
details p { margin: 6px 0; line-height: 1.7; }
summary { min-height: 30px; list-style: none; font-size: 12px; }
summary::-webkit-details-marker { display: none; }
summary::after, .explain::after, .expand::after {
  content: '';
  width: 6px;
  height: 6px;
  margin: 0 3px 3px;
  border-right: 1.5px solid currentColor;
  border-bottom: 1.5px solid currentColor;
  transform: rotate(45deg);
  transition: transform .2s var(--ease-out-quart);
}
details[open] summary::after, .explain[aria-expanded=true]::after, .expand[aria-expanded=true]::after { transform: translateY(3px) rotate(225deg); }
.explain { justify-self: start; margin-right: 65px; font-size: 12px; min-height: 30px; }
.explanation { grid-column: 1/-1; font-size: 13px; line-height: 1.7; color: var(--color-text-secondary); }
.stage-bar, .stages, .plan { grid-column: 1/-1; }
.stage-bar { display: flex; height: 13px; gap: 3px; border-radius: var(--radius-full); overflow: hidden; }
.stage-bar:not(:has(i)) { background: var(--color-surface-subtle); }
.new { --stage: var(--color-border-hover); }
.learning { --stage: var(--color-accent-blue); }
.familiar { --stage: var(--gold); }
.mastered { --stage: var(--color-brand); }
.stage-bar i { background: var(--stage); }
.stages { display: grid; grid-template-columns: repeat(4, minmax(0, 1fr)); }
dt { display: flex; gap: 7px; align-items: center; font-size: 12px; color: var(--color-text-secondary); }
dt::before { content: ''; width: 8px; height: 8px; border-radius: 50%; background: var(--stage); }
dd { font-size: 20px; font-weight: 600; }
.plan { display: flex; align-items: center; flex-wrap: wrap; gap: 4px 12px; padding-top: 12px; border-top: 1px solid var(--color-border-subtle); font-size: 12px; color: var(--color-text-secondary); }
.plan-status { font-weight: 600; color: var(--color-brand); }
.plan span + span { border-left: 1px solid var(--color-border); padding-left: 12px; line-height: 1.1; }

.section-head { display: flex; flex-wrap: wrap; align-items: center; gap: 12px; margin-top: 12px; scroll-margin-top: 12px; outline: none; }
.section-head h3 { font-size: 21px; }
.section-head > span, .note { font-size: 12px; color: var(--color-text-secondary); }
.hide-meanings, .pagination button { border: 1px solid var(--color-border); background: var(--color-surface-elevated); border-radius: var(--radius-full); min-height: 36px; }
.hide-meanings { margin-left: auto; padding: 0 14px; color: var(--color-brand); }
.records { overflow: clip; }
.columns, .meaning-card {
  display: grid;
  grid-template-columns: minmax(0, 1.1fr) minmax(114px, .7fr) minmax(0, 2fr) minmax(82px, .85fr) 38px;
  align-items: center;
  gap: 12px 2cqi;
  padding: 16px 2cqi;
}
.columns { font-size: 12px; font-weight: 500; color: var(--color-text-secondary); background: color-mix(in srgb, var(--color-surface-subtle) 56%, transparent); padding-block: 11px; }
.meaning-card { border-top: 1px solid var(--color-border-subtle); }
.meaning-card:has(.expand[aria-expanded=true]) { background: color-mix(in srgb, var(--color-brand) 4%, transparent); }
h4 { font-size: 20px; }
.meaning, .reveal { font-size: 13px; color: var(--color-text-secondary); margin-top: 3px; }
.reveal { color: var(--color-brand); text-align: left; text-decoration: underline; text-underline-offset: 4px; min-height: 28px; }
.error-rate { display: grid; grid-template-columns: auto; align-items: center; justify-content: start; gap: 0 10px; }
.error-rate strong { grid-row: 2; color: var(--color-text-secondary); font-size: 12px; font-weight: 400; }
.error-rate span { grid-row: 1; font-size: 14px; color: var(--color-accent-red); font-weight: 600; }
.error-rate.has-rate::before {
  content: '';
  grid-row: 1/3;
  width: 30px;
  height: 30px;
  border-radius: 50%;
  background: conic-gradient(var(--color-accent-red) calc(var(--rate) * 360deg), var(--color-accent-red-bg) 0);
  mask: radial-gradient(closest-side, transparent 70%, black 74%);
}
.error-rate.has-rate { grid-template-columns: auto 1fr; }
.error-rate:not(.has-rate) span { font-size: 12px; color: var(--color-text-secondary); }
.directions { display: grid; grid-template-columns: repeat(4, minmax(0, 1fr)); gap: 8px 14px; }
.directions > div { display: flex; flex-direction: column; gap: 4px; font-size: 12px; color: var(--color-text-secondary); }
.directions .rate { order: 1; }
.directions b { text-align: left; font-size: 13px; }
.reasons { display: flex; flex-wrap: wrap; gap: 5px; }
.reasons span { font-size: 12px; border-radius: 6px; padding: 3px 7px; background: var(--color-accent-yellow-bg); color: var(--color-accent-yellow); }
.reasons .high-error-rate { background: var(--color-accent-red-bg); color: var(--color-accent-red); }
.expand { border: 1px solid var(--color-border); height: 38px; width: 38px; border-radius: 50%; }
.expand span { display: none; }
.detail { grid-column: 1/-1; padding: 12px 0 0; border-top: 1px dashed var(--color-border); font-size: 13px; color: var(--color-text-secondary); line-height: 1.9; }
.rate { height: 5px; background: color-mix(in srgb, var(--color-text-primary) 7%, transparent); border-radius: var(--radius-full); overflow: hidden; }
.rate i { display: block; height: 100%; background: var(--tone, var(--color-accent-green)); border-radius: inherit; transition: width .5s var(--ease-out-quart); }
.tone-high { --tone: var(--color-accent-green); } .tone-mid { --tone: var(--color-accent-yellow); } .tone-low { --tone: var(--color-accent-red); }
.tone-low b { color: var(--color-accent-red); }
.tone-none b { font-weight: 500; color: var(--color-text-tertiary); }
.warning, .reasons .warning { color: var(--color-accent-orange); }
.warning-box { display: flex; align-items: center; justify-content: space-between; gap: 12px; padding: 10px 14px; font-size: 13px; border-radius: var(--radius-md); }
.warning-box { color: var(--color-accent-orange); border: 1px solid var(--color-accent-orange-border); background: var(--color-accent-orange-bg); }
.loading { display: flex; align-items: center; justify-content: center; gap: 8px; padding: 6px 0; font-size: 12px; color: var(--color-text-tertiary); }
.loading::before { content: ''; width: 12px; height: 12px; border-radius: 50%; border: 2px solid var(--color-border); border-top-color: var(--color-brand); animation: spin .8s linear infinite; }
.empty { padding: 28px 16px; text-align: center; font-size: 13px; color: var(--color-text-tertiary); border: 1px dashed var(--color-border); border-radius: var(--radius-xl); } .panel.empty { padding: 28px; border-style: solid; }
.pagination { display: grid; grid-template-columns: 1fr auto 1fr; align-items: center; gap: 8px; margin-top: 2px; font-size: 12px; color: var(--color-text-tertiary); }
.pagination b { font-weight: 600; color: var(--color-text-primary); }
.pagination button { display: inline-flex; align-items: center; gap: 6px; border-radius: var(--radius-full); padding: 7px 14px; }
.pagination .prev { justify-self: start; } .pagination .next { justify-self: end; }
.pagination .prev::before, .pagination .next::after { content: ''; width: 6px; height: 6px; border-right: 1.5px solid currentColor; border-bottom: 1.5px solid currentColor; }
.pagination .prev::before { transform: rotate(135deg); } .pagination .next::after { transform: rotate(-45deg); }

@keyframes spin { to { transform: rotate(360deg); } }
@container (max-width: 890px) {
  .overview.panel { grid-template-columns: 36% minmax(0, 1fr); }
  .total strong { font-size: 33px; }
  .distribution { padding-inline: 18px; }
  .metrics { background-size: 39% auto, cover; background-position: right 38%, center; }
}
@container (min-width: 761px) {
  .error-rate small { position: absolute; width: 1px; height: 1px; overflow: hidden; clip-path: inset(50%); }
}
@container (max-width: 760px) {
  .columns { display: none; }
  .error-rate small { font-size: 12px; }
  .directions::before { content: '正确率'; align-self: center; color: var(--color-text-secondary); font-size: 12px; }
  .directions { grid-template-columns: auto repeat(4, minmax(0, 1fr)); }
  .directions > :nth-child(5) { grid-column: 2; }
  .meaning-card { grid-template-columns: 1fr auto; gap: 10px; padding: 16px; }
  .meaning-card:first-of-type { border-top: none; }
  .directions { grid-column: 1/-1; }
  .expand { border: none; gap: 8px; justify-self: end; width: auto; font-size: 12px; border-radius: var(--radius-sm); }
  .expand span { display: inline; }
  .directions > div { gap: 2px; }
  .error-rate { font-size: 12px; }
  .directions b { font-size: 12px; }
}
@container (max-width: 660px) {
  .overview.panel { grid-template-columns: minmax(0, 1fr); }
  .metrics { padding: 15px 18px; background-size: min(42%, 144px) auto, cover; background-position: right 5% center, center; border-radius: var(--radius-lg) var(--radius-lg) 0 0; }
  .total { margin: 0 0 4px; }
  .total strong { font-size: 34px; }
  .panel .refresh { grid-area: 2 / 1; margin: 6px 7px 0 0; }
  .distribution { grid-area: 2 / 1; padding: 10px 16px 13px; gap: 8px 12px; }
  .stage-bar { height: 9px; }
  .plan { gap: 6px; padding-top: 10px; }
  .plan span + span { padding-left: 6px; }
  dd { font-size: 16px; }
  .section-head { margin-top: 4px; gap: 8px; }
  .section-head h3 { font-size: 18px; }
  .hide-meanings { padding: 0 10px; font-size: 12px; }
  .pagination { grid-template-columns: auto 1fr auto; text-align: center; }
  .pagination button { padding-inline: 10px; }
}
@container (max-width: 340px) {
  .hide-meanings svg { display: none; }
  .metrics { background-size: 40% auto, cover; }
  .meaning-card { padding: 12px; }
  .directions { gap: 6px; }
  .plan { font-size: 11px; }
  .metrics:has(.large) { background-size: 30% auto, cover; }
  .section-head { gap: 5px; }
}
@media (prefers-reduced-motion: reduce) {
  .refresh.busy .refresh-icon, .loading::before { animation: none; }
  .rate i, summary::after, .explain::after, .expand::after { transition: none; }
}
</style>
