<template>
  <section class="statistics" aria-label="我的词汇统计">
    <header :class="{ compact: embedded }"><div v-if="!embedded"><h2>我的统计</h2><p>系统内的学习记录与记忆阶段</p></div><button class="link refresh" :class="{ busy: overviewLoading || errorProneLoading }" :disabled="!studentId || overviewLoading || errorProneLoading" @click="reload"><span class="refresh-icon" aria-hidden="true"></span>刷新</button></header>
    <p v-if="!studentId" class="panel empty">请登录并选择学生后查看统计</p>
    <template v-else>
      <p v-if="overviewError" class="ip-alert" role="alert">{{ overviewError }} <button @click="loadOverview">重试概览</button></p>
      <p v-if="overviewLoading" class="loading" role="status">正在读取概览…</p>
      <div v-if="overview" class="panel overview">
        <div class="metrics">
          <div class="metric"><span class="metric-icon metric-icon--words" aria-hidden="true"></span><div><strong>{{ overview.vocabularySize }}</strong><span>词汇量 · 已掌握的词</span></div></div>
          <div class="metric metric--due" :class="{ 'has-due': overview.dueReviews > 0 }"><span class="metric-icon metric-icon--due" aria-hidden="true"></span><div><strong>{{ overview.dueReviews }}</strong><span>全部到期复习</span></div></div>
        </div>
        <div class="stage-block">
          <p class="block-label">记忆阶段</p>
          <div class="stage-bar" role="img" :aria-label="`新词 ${overview.stages.new}，学习中 ${overview.stages.learning}，熟悉 ${overview.stages.familiar}，掌握 ${overview.stages.mastered}`">
            <i class="new" :style="{ flexGrow: overview.stages.new }"></i><i class="learning" :style="{ flexGrow: overview.stages.learning }"></i><i class="familiar" :style="{ flexGrow: overview.stages.familiar }"></i><i class="mastered" :style="{ flexGrow: overview.stages.mastered }"></i>
          </div>
          <dl class="stages">
            <div class="new"><dt><i></i>新词</dt><dd>{{ overview.stages.new }}</dd></div>
            <div class="learning"><dt><i></i>学习中</dt><dd>{{ overview.stages.learning }}</dd></div>
            <div class="familiar"><dt><i></i>熟悉</dt><dd>{{ overview.stages.familiar }}</dd></div>
            <div class="mastered"><dt><i></i>掌握</dt><dd>{{ overview.stages.mastered }}</dd></div>
          </dl>
        </div>
        <p v-if="overview.plan" class="plan"><span class="plan-label">当前计划</span><span class="plan-status">{{ vocabularyPlanStatus(overview.plan.status) }}</span><span class="plan-chip">每组 {{ overview.plan.dailyNewWords }} 词</span><span v-if="overview.plan.bookId" class="plan-chip">当前范围共 {{ overview.plan.totalWords }} 词</span><span v-else class="plan-chip">未设置词书</span></p>
        <p v-else class="plan">没有进行中的计划，仍可查看历史统计。</p>
        <details>
          <summary>数据说明</summary>
          <p class="note">新词仅统计当前计划范围；其他阶段来自全部学习历史。各阶段之和不代表计划总词数，词汇量也不是真实词汇量估算。到期复习按词义卡计数。</p>
        </details>
      </div>
      <div class="section-head"><h3>易错词义</h3><span v-if="errorProne">近 {{ errorProne.thresholds.windowDays }} 天 · 共 {{ errorProne.total }} 个</span></div>
      <p v-if="errorProneError" class="ip-alert" role="alert">{{ errorProneError }} <button @click="loadPage()">重试易错词</button></p>
      <p v-if="errorProneLoading" class="loading" role="status">正在读取易错词…</p>
      <template v-if="errorProne">
        <p v-if="errorProne.historyInsufficient" class="warning-box" role="note">历史数据不足，部分易错词义可能尚未识别。</p>
        <details class="panel coverage">
          <summary>判定依据与数据覆盖</summary>
          <p>统计区间：{{ vocabularyTime(errorProne.windowStart) }} 至 {{ vocabularyTime(errorProne.windowEnd) }}</p>
          <p>判定依据：作答至少 {{ errorProne.thresholds.minimumAttempts }} 次且错误率 ≥ {{ vocabularyPercent(errorProne.thresholds.errorRateThreshold) }}，或已记录的复习→重新学习至少 {{ errorProne.thresholds.minimumForgetCount }} 次；掌握后自动移出。</p>
          <p :class="{ warning: errorProne.historyInsufficient }"><strong v-if="errorProne.historyInsufficient">历史数据不足 · </strong>状态覆盖起点：{{ vocabularyTime(errorProne.stateCoverageStart) }}</p>
          <p>作答覆盖起点：{{ vocabularyTime(errorProne.answerCoverageStart) }} · 已知状态日志 {{ errorProne.knownStateLogCount }} 条，未知 {{ errorProne.unknownStateLogCount }} 条</p>
          <p class="note">覆盖针对所有已保存记录，包含本页以外及已掌握词义；缺失历史不补算，可能漏掉仅因缺失记录达到阈值的词义。</p>
        </details>
        <p v-if="errorProne.items.length === 0" class="empty">当前页没有符合条件的易错词义</p>
        <article v-for="item in errorProne.items" :key="JSON.stringify([item.wordKey, item.meaningKey])" class="panel meaning-card">
          <div class="word-row">
            <div class="word"><h4 lang="en">{{ item.word }}</h4><p class="meaning">{{ item.meaning }}</p></div>
            <div class="error-rate" :class="{ 'has-rate': item.errorRate !== null }" :style="item.errorRate === null ? undefined : { '--rate': item.errorRate }"><strong>{{ item.attemptCount ? `错 ${item.errorCount}/${item.attemptCount}` : '—' }}</strong><span>错误率 {{ vocabularyPercent(item.errorRate) }}</span></div>
          </div>
          <p v-if="item.snapshotIncomplete" class="note">词义快照不完整，已使用保存的词义键显示</p>
          <div class="directions">
            <p class="directions-label">各题型正确率</p>
            <div v-for="{ label, counts } in directions(item)" :key="label" :class="tone(counts.correctRate)" role="group" :aria-label="`${label}：作答 ${counts.attempts} 次，错误 ${counts.errors} 次，正确率 ${vocabularyPercent(counts.correctRate)}`">
              <span>{{ label }}</span><div class="rate" aria-hidden="true"><i :style="{ width: Math.round((counts.correctRate ?? 0) * 100) + '%' }"></i></div><b>{{ vocabularyPercent(counts.correctRate) }}</b>
            </div>
          </div>
          <div class="reasons"><span v-for="reason in item.reasons" :key="reason">{{ reason === 'high-error-rate' ? '错误率高' : '反复遗忘' }}</span><span v-if="item.historyInsufficient" class="warning">历史数据不足</span></div>
          <details>
            <summary>详细记录</summary>
            <p>真实作答 {{ item.attemptCount }} 次 · 错误 {{ item.errorCount }} 次 · 正确率按方向：英→中 {{ item.englishToChinese.attempts }} 次作答，中→英 {{ item.chineseToEnglish.attempts }} 次作答，填字母 {{ item.fillLetters.attempts }} 次作答、错误 {{ item.fillLetters.errors }} 次</p>
            <p>复习→重新学习：已记录 {{ item.recordedForgetCount }} 次；窗口总次数 {{ item.forgetCount === null ? '未知（历史数据不足）' : item.forgetCount + ' 次' }}</p>
            <p>入选依据：{{ item.reasons.map(reason => reason === 'high-error-rate' ? '真实作答错误率达到阈值' : '已记录的真实遗忘达到阈值').join('；') }}</p>
            <p :class="{ warning: item.historyInsufficient }"><strong v-if="item.historyInsufficient">历史数据不足 · </strong>状态覆盖起点：{{ vocabularyTime(item.stateCoverageStart) }}</p>
            <p class="note">作答覆盖起点：{{ vocabularyTime(item.answerCoverageStart) }} · 最近作答：{{ item.lastAnsweredAt ? vocabularyTime(item.lastAnsweredAt) : '暂无作答' }}</p>
          </details>
        </article>
        <nav class="pagination" aria-label="易错词分页">
          <button class="prev" :disabled="errorProneLoading || errorProne.page <= 1" @click="loadPage(errorProne.page - 1)">上一页</button>
          <span>第 <b>{{ errorProne.page }}</b> 页 · 共 {{ errorProne.total }} 个词义</span>
          <button class="next" :disabled="errorProneLoading || errorProne.page * errorProne.size >= errorProne.total" @click="loadPage(errorProne.page + 1)">下一页</button>
        </nav>
      </template>
    </template>
  </section>
</template>
<script setup lang="ts">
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
const { studentId, overview, errorProne, overviewLoading, errorProneLoading, overviewError, errorProneError, reload, loadOverview, loadPage } = useVocabularyStats()
</script>
<style scoped>
.statistics { --stage-new: var(--color-border-hover); --stage-learning: var(--color-accent-blue); --stage-familiar: var(--color-accent-yellow); --stage-mastered: var(--color-accent-green);
  width: 100%; display: flex; flex-direction: column; gap: 14px; color: var(--color-text-primary); }
header { display: flex; align-items: center; justify-content: space-between; gap: 12px; }
header.compact { justify-content: flex-end; margin-bottom: -4px; }
h2, h3, h4, p { margin: 0; } h2 { font-size: 17px; font-weight: 600; }
p { line-height: 1.6; overflow-wrap: anywhere; }
header p, .note { font-size: 12px; color: var(--color-text-tertiary); }
.panel { border: 1px solid var(--color-border); background: var(--color-surface-elevated); border-radius: var(--radius-xl); box-shadow: var(--shadow-rest); padding: 22px; display: flex; flex-direction: column; gap: 16px; }

/* Icons are CSS masks so the template stays free of static SVG nodes. */
.metric-icon, .refresh-icon { flex: none; background: currentColor; -webkit-mask: var(--icon) center / contain no-repeat; mask: var(--icon) center / contain no-repeat; }
.metric-icon--words { --icon: url("data:image/svg+xml,%3Csvg xmlns='http://www.w3.org/2000/svg' viewBox='0 0 24 24' fill='none' stroke='black' stroke-width='1.7' stroke-linecap='round' stroke-linejoin='round'%3E%3Cpath d='M4 5.5A2.5 2.5 0 0 1 6.5 3H20v17H6.5A2.5 2.5 0 0 1 4 17.5z'/%3E%3Cpath d='M4 17.5A2.5 2.5 0 0 1 6.5 15H20M9 8l2 2 4-4'/%3E%3C/svg%3E"); }
.metric-icon--due { --icon: url("data:image/svg+xml,%3Csvg xmlns='http://www.w3.org/2000/svg' viewBox='0 0 24 24' fill='none' stroke='black' stroke-width='1.7' stroke-linecap='round' stroke-linejoin='round'%3E%3Ccircle cx='12' cy='13' r='8'/%3E%3Cpath d='M12 9v4l2.5 2M9.5 2.5h5'/%3E%3C/svg%3E"); }
.refresh-icon { width: 13px; height: 13px; --icon: url("data:image/svg+xml,%3Csvg xmlns='http://www.w3.org/2000/svg' viewBox='0 0 24 24' fill='none' stroke='black' stroke-width='2' stroke-linecap='round' stroke-linejoin='round'%3E%3Cpath d='M20 11a8 8 0 1 0-2.3 5.7M20 4v7h-7'/%3E%3C/svg%3E"); }

/* Overview */
.metrics { display: grid; grid-template-columns: repeat(2, minmax(0, 1fr)); gap: 12px; }
.metric { display: flex; align-items: center; gap: 14px; min-width: 0; padding: 14px 16px; border-radius: var(--radius-lg); background: color-mix(in srgb, var(--color-brand) 6%, var(--paper-high)); box-shadow: inset 0 0 0 1px color-mix(in srgb, var(--color-brand) 12%, transparent); }
.metric > div { display: flex; flex-direction: column; min-width: 0; }
.metric .metric-icon { width: 22px; height: 22px; padding: 10px; box-sizing: content-box; border-radius: 13px; color: var(--paper-high); background-color: var(--color-brand); -webkit-mask: none; mask: none; position: relative; }
.metric .metric-icon::before { content: ''; position: absolute; inset: 10px; background: currentColor; -webkit-mask: var(--icon) center / contain no-repeat; mask: var(--icon) center / contain no-repeat; }
.metric strong { font-family: var(--font-display); font-size: 34px; font-weight: 600; line-height: 1.1; color: var(--color-brand); font-variant-numeric: tabular-nums; }
.metric span { font-size: 12px; color: var(--color-text-secondary); word-break: keep-all; overflow-wrap: anywhere; }
.metric--due { background: var(--color-surface-subtle); box-shadow: inset 0 0 0 1px var(--color-border-subtle); }
.metric--due .metric-icon { color: var(--color-text-secondary); background-color: var(--paper-high); box-shadow: inset 0 0 0 1px var(--color-border); }
.metric--due strong { color: var(--color-text-primary); }
.metric--due.has-due { background: var(--color-accent-yellow-bg); box-shadow: inset 0 0 0 1px var(--color-accent-yellow-border); }
.metric--due.has-due .metric-icon { color: var(--paper-high); background-color: var(--color-accent-yellow); box-shadow: none; }
.metric--due.has-due strong { color: var(--color-accent-yellow); }

.stage-block { display: flex; flex-direction: column; gap: 10px; }
.block-label { font-size: 12px; font-weight: 600; letter-spacing: .08em; color: var(--color-text-tertiary); }
.stage-bar { display: flex; height: 12px; gap: 3px; background: var(--color-surface-subtle); border-radius: var(--radius-full); overflow: hidden; transform-origin: left center; animation: bar-in .7s var(--ease-out-quart) both; }
.stage-bar i { flex-basis: 0; min-width: 0; transition: flex-grow .35s var(--ease-out-quart); }
.stage-bar i:first-child { border-radius: var(--radius-full) 0 0 var(--radius-full); } .stage-bar i:last-child { border-radius: 0 var(--radius-full) var(--radius-full) 0; }
.stage-bar .new, .stages .new { --stage: var(--stage-new); } .stage-bar .learning, .stages .learning { --stage: var(--stage-learning); }
.stage-bar .familiar, .stages .familiar { --stage: var(--stage-familiar); } .stage-bar .mastered, .stages .mastered { --stage: var(--stage-mastered); }
.stage-bar i { background: var(--stage); }
.stages { display: grid; grid-template-columns: repeat(4, minmax(0, 1fr)); gap: 8px; margin: 0; }
.stages > div { position: relative; padding: 10px 12px 10px 15px; border-radius: var(--radius-md); background: var(--color-surface-subtle); overflow: hidden; }
.stages > div::before { content: ''; position: absolute; left: 0; top: 10px; bottom: 10px; width: 3px; border-radius: 0 3px 3px 0; background: var(--stage); }
dt { display: flex; align-items: center; gap: 6px; font-size: 12px; color: var(--color-text-secondary); } dt i { width: 7px; height: 7px; border-radius: var(--radius-full); background: var(--stage); }
dd { margin: 2px 0 0; font-family: var(--font-display); font-size: 22px; font-weight: 600; line-height: 1.3; font-variant-numeric: tabular-nums; }

.plan { display: flex; flex-wrap: wrap; align-items: center; gap: 6px; font-size: 13px; color: var(--color-text-secondary); padding-top: 14px; border-top: 1px dashed var(--color-border); }
.plan-label { margin-right: 4px; font-size: 12px; color: var(--color-text-tertiary); }
.plan-status, .plan-chip { padding: 2px 10px; border-radius: var(--radius-full); font-size: 12px; line-height: 1.6; font-variant-numeric: tabular-nums; }
.plan-status { font-weight: 600; color: var(--color-brand); background: color-mix(in srgb, var(--color-brand) 9%, transparent); }
.plan-chip { color: var(--color-text-secondary); background: var(--color-surface-subtle); }

/* Disclosures */
details { font-size: 13px; color: var(--color-text-secondary); } details > p { margin-top: 6px; }
summary { display: inline-flex; align-items: center; gap: 6px; cursor: pointer; font-size: 12px; color: var(--color-text-tertiary); user-select: none; list-style: none; border-radius: var(--radius-sm); transition: color .2s var(--ease-out-quart); }
summary::-webkit-details-marker { display: none; }
summary::before { content: ''; width: 6px; height: 6px; margin: 0 2px; border-right: 1.5px solid currentColor; border-bottom: 1.5px solid currentColor; transform: rotate(-45deg); transition: transform .25s var(--ease-out-quart); }
details[open] > summary::before { transform: translateY(-2px) rotate(45deg); }
summary:hover { color: var(--color-text-primary); }
summary:focus-visible { outline: 2px solid var(--color-brand); outline-offset: 2px; }
details[open] > p { animation: fade-in .25s var(--ease-out-quart); }
.coverage { display: block; padding: 12px 16px; gap: 0; box-shadow: none; border-style: dashed; border-radius: var(--radius-lg); background: transparent; }
.coverage[open] { background: var(--color-surface-subtle); }
.coverage > p { font-size: 12.5px; }

/* Error-prone list */
.section-head { display: flex; align-items: baseline; justify-content: space-between; gap: 8px; margin-top: 12px; }
.section-head h3 { display: flex; align-items: center; gap: 10px; font-family: var(--font-display); font-size: 19px; font-weight: 600; letter-spacing: .04em; }
.section-head h3::before { content: ''; width: 4px; height: 18px; border-radius: var(--radius-full); background: var(--color-accent-red); }
.section-head span { font-size: 12px; color: var(--color-text-tertiary); font-variant-numeric: tabular-nums; }
.meaning-card { gap: 14px; animation: rise .4s var(--ease-out-quart) both; }
.word-row { display: flex; align-items: center; justify-content: space-between; gap: 16px; }
.word { min-width: 0; display: grid; gap: 2px; }
h4 { font-family: var(--font-display); font-size: 26px; font-weight: 600; line-height: 1.2; letter-spacing: .01em; overflow-wrap: anywhere; }
.meaning { font-size: 15px; color: var(--color-text-secondary); }
.error-rate { flex-shrink: 0; display: grid; justify-items: end; align-content: center; gap: 2px; min-height: 52px; }
.error-rate strong { font-size: 18px; font-weight: 700; color: var(--color-accent-red); font-variant-numeric: tabular-nums; }
.error-rate span { font-size: 11px; color: var(--color-text-tertiary); }
.error-rate.has-rate { grid-template-columns: auto 52px; grid-template-rows: auto auto; column-gap: 12px; }
.error-rate.has-rate::after { content: ''; grid-column: 2; grid-row: 1 / span 2; width: 52px; height: 52px; border-radius: 50%;
  background: radial-gradient(closest-side, var(--color-surface-elevated) 72%, transparent 74%), conic-gradient(var(--color-accent-red) calc(var(--rate) * 360deg), var(--color-accent-red-bg) 0); }
.error-rate.has-rate strong, .error-rate.has-rate span { grid-column: 1; }
.directions { display: flex; flex-direction: column; gap: 8px; padding: 14px 16px; border-radius: var(--radius-lg); background: var(--color-surface-subtle); }
.directions-label { font-size: 11.5px; font-weight: 600; letter-spacing: .08em; color: var(--color-text-tertiary); }
.directions > div { display: grid; grid-template-columns: 56px 1fr 68px; align-items: center; gap: 10px; font-size: 12px; color: var(--color-text-secondary); }
.directions b { font-weight: 600; text-align: right; color: var(--color-text-primary); font-variant-numeric: tabular-nums; }
.rate { height: 8px; background: color-mix(in srgb, var(--color-text-primary) 7%, transparent); border-radius: var(--radius-full); overflow: hidden; }
.rate i { display: block; height: 100%; background: var(--tone, var(--color-accent-green)); border-radius: inherit; transition: width .5s var(--ease-out-quart); }
.tone-high { --tone: var(--color-accent-green); } .tone-mid { --tone: var(--color-accent-yellow); } .tone-low { --tone: var(--color-accent-red); }
.tone-low b { color: var(--color-accent-red); }
.tone-none b { font-weight: 500; color: var(--color-text-tertiary); }
.reasons { display: flex; flex-wrap: wrap; gap: 6px; }
.reasons span { display: inline-flex; align-items: center; gap: 6px; padding: 3px 10px; font-size: 12px; font-weight: 500; color: var(--color-accent-red); background: var(--color-accent-red-bg); border-radius: var(--radius-full); }
.reasons span::before { content: ''; width: 5px; height: 5px; border-radius: 50%; background: currentColor; }
.reasons span.warning { color: var(--color-accent-orange); background: var(--color-accent-orange-bg); }
.meaning-card > details { padding-top: 12px; border-top: 1px dashed var(--color-border); }

/* Controls and states */
button { font: inherit; border: 1px solid var(--color-border); background: var(--color-surface-elevated); color: var(--color-text-secondary); border-radius: var(--radius-md); padding: 8px 12px; cursor: pointer; transition: border-color .2s var(--ease-out-quart), color .2s var(--ease-out-quart), background-color .2s var(--ease-out-quart), transform .15s var(--ease-out-quart); }
button:hover:not(:disabled) { border-color: var(--color-border-hover); color: var(--color-text-primary); }
button:active:not(:disabled) { transform: scale(.97); }
button:focus-visible { outline: 2px solid var(--color-brand); outline-offset: 2px; }
button:disabled { opacity: .5; cursor: default; }
button.link { display: inline-flex; align-items: center; gap: 6px; padding: 6px 12px; border: 1px solid transparent; border-radius: var(--radius-full); background: transparent; font-size: 12px; color: var(--color-text-tertiary); }
button.link:hover:not(:disabled) { border-color: var(--color-border); background: var(--color-surface-elevated); }
button.link.busy { opacity: .7; } button.link.busy .refresh-icon { animation: spin .9s linear infinite; }
.warning { color: var(--color-accent-orange); }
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

@keyframes bar-in { from { transform: scaleX(.15); opacity: 0; } }
@keyframes rise { from { opacity: 0; transform: translateY(6px); } }
@keyframes fade-in { from { opacity: 0; } }
@keyframes spin { to { transform: rotate(360deg); } }
@media (max-width: 480px) {
  .panel { padding: 16px; gap: 14px; }
  .metrics { gap: 8px; }
  .metric { gap: 10px; padding: 12px; }
  .metric .metric-icon { width: 16px; height: 16px; padding: 8px; border-radius: 10px; } .metric .metric-icon::before { inset: 8px; }
  .metric strong { font-size: 28px; } .metric span { font-size: 11px; }
  .stages { gap: 6px; } .stages > div { padding: 8px 6px 8px 11px; } dt { gap: 4px; font-size: 11px; } dd { font-size: 18px; }
  h4 { font-size: 23px; }
  .directions { padding: 12px; } .directions > div { grid-template-columns: 52px 1fr 60px; gap: 8px; }
  .pagination { grid-template-columns: auto 1fr auto; text-align: center; }
}
@media (max-width: 360px) { .metric .metric-icon, dt i { display: none; } dt { white-space: nowrap; } }
@media (prefers-reduced-motion: reduce) { .stage-bar, .meaning-card, details[open] > p, .loading::before, button.link.busy .refresh-icon { animation: none; } .rate i, .stage-bar i { transition: none; } }
</style>
