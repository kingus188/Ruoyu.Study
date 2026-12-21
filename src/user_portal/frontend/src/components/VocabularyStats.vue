<template>
  <section class="statistics" aria-label="我的词汇统计" :aria-busy="overviewLoading || errorProneLoading">
    <header :class="{ compact: embedded }">
      <div v-if="!embedded" class="title"><h2>我的统计</h2><p>系统内的学习记录与记忆阶段</p></div>
      <p v-if="overview?.plan" class="plan"><span class="plan-label">当前计划</span><span v-if="planStatus" class="plan-status">{{ planStatus }}</span><span class="plan-chip">每组 {{ overview.plan.dailyNewWords }} 词</span><span v-if="overview.plan.bookId" class="plan-chip">当前范围共 {{ overview.plan.totalWords }} 词</span><span v-else class="plan-chip">未设置词书</span></p>
      <p v-else-if="overview" class="plan plan--none">没有进行中的计划，仍可查看历史统计。</p>
      <button class="link refresh" :class="{ busy: overviewLoading || errorProneLoading }" :disabled="!studentId || overviewLoading || errorProneLoading" @click="reload"><span class="refresh-icon" aria-hidden="true"></span>刷新</button>
    </header>
    <p v-if="!studentId" class="panel empty">请登录并选择学生后查看统计</p>
    <template v-else>
      <p class="sr-only" role="status">{{ statusText }}</p>
      <p v-if="overviewError" class="ip-alert" role="alert">{{ overviewError }} <button @click="loadOverview">重试概览</button></p>
      <div v-if="overview" class="panel overview" :class="{ stale: overviewLoading }">
        <div class="overview-grid">
          <div class="metrics">
            <div class="metric"><span class="metric-icon metric-icon--words" aria-hidden="true"></span><span class="metric-label">词汇量</span><strong>{{ overview.vocabularySize }}<small>词</small></strong><span class="metric-note">已掌握的词</span></div>
            <div class="metric metric--due" :class="{ 'has-due': overview.dueReviews > 0 }"><span class="metric-icon metric-icon--due" aria-hidden="true"></span><span class="metric-label">全部到期复习</span><strong>{{ overview.dueReviews }}<small>个</small></strong><span class="metric-note">{{ overview.dueReviews > 0 ? '按词义卡计数' : '暂无到期复习' }}</span></div>
          </div>
          <div class="stage-block">
            <p class="block-label">记忆阶段</p>
            <div class="stage-bar" role="img" :aria-label="stageList.map(stage => `${stage.label} ${stage.count}`).join('，')">
              <i v-for="stage in stageList.filter(stage => stage.count > 0)" :key="stage.key" :class="stage.key" :style="{ flexGrow: stage.count }" :title="`${stage.label} ${stage.count}`"></i>
            </div>
            <dl class="stages">
              <div v-for="stage in stageList" :key="stage.key" :class="stage.key"><dt><i></i>{{ stage.label }}</dt><dd>{{ stage.count }}</dd></div>
            </dl>
          </div>
        </div>
        <details>
          <summary>数据说明</summary>
          <p class="note">新词仅统计当前计划范围；其他阶段来自全部学习历史。各阶段之和不代表计划总词数，词汇量也不是真实词汇量估算。到期复习按词义卡计数。</p>
        </details>
      </div>
      <div v-else-if="overviewLoading" class="panel overview skeleton" aria-hidden="true">
        <div class="overview-grid">
          <div class="metrics"><div class="metric"><i class="bone bone--line"></i><i class="bone bone--num"></i></div><div class="metric"><i class="bone bone--line"></i><i class="bone bone--num"></i></div></div>
          <div class="stage-block"><i class="bone bone--line"></i><i class="bone bone--bar"></i><div class="stages"><i v-for="n in 4" :key="n" class="bone bone--stage"></i></div></div>
        </div>
      </div>

      <div ref="listHead" class="section-head"><h3>易错词义</h3><span v-if="errorProne">近 {{ errorProne.thresholds.windowDays }} 天 · 共 {{ errorProne.total }} 个</span></div>
      <p v-if="errorProneError" class="ip-alert" role="alert">{{ errorProneError }} <button @click="loadPage()">重试易错词</button></p>
      <template v-if="errorProne">
        <p v-if="errorProne.historyInsufficient" class="warning-box" role="note">历史数据不足，部分易错词义可能尚未识别。</p>
        <details class="coverage">
          <summary>判定依据与数据覆盖</summary>
          <div class="coverage-body">
            <p>统计区间：{{ vocabularyTime(errorProne.windowStart) }} 至 {{ vocabularyTime(errorProne.windowEnd) }}</p>
            <p>判定依据：作答至少 {{ errorProne.thresholds.minimumAttempts }} 次且错误率 ≥ {{ vocabularyPercent(errorProne.thresholds.errorRateThreshold) }}，或已记录的复习→重新学习至少 {{ errorProne.thresholds.minimumForgetCount }} 次；掌握后自动移出。</p>
            <p :class="{ warning: errorProne.historyInsufficient }"><strong v-if="errorProne.historyInsufficient">历史数据不足 · </strong>状态覆盖起点：{{ vocabularyTime(errorProne.stateCoverageStart) }}</p>
            <p>作答覆盖起点：{{ vocabularyTime(errorProne.answerCoverageStart) }} · 已知状态日志 {{ errorProne.knownStateLogCount }} 条，未知 {{ errorProne.unknownStateLogCount }} 条</p>
            <p class="note">覆盖针对所有已保存记录，包含本页以外及已掌握词义；缺失历史不补算，可能漏掉仅因缺失记录达到阈值的词义。</p>
          </div>
        </details>
        <p v-if="errorProne.items.length === 0" class="empty" :class="{ stale: errorProneLoading }">当前页没有符合条件的易错词义</p>
        <div v-else class="panel meaning-list" :class="{ stale: errorProneLoading }">
          <article v-for="(item, index) in errorProne.items" :key="JSON.stringify([errorProne.page, item.wordKey, item.meaningKey])" class="meaning-card" :style="{ '--i': index }">
            <div class="word">
              <h4 lang="en">{{ item.word }}</h4><p class="meaning">{{ item.meaning }}</p>
              <p v-if="item.snapshotIncomplete" class="note">词义快照不完整，已使用保存的词义键显示</p>
              <div class="reasons"><span v-for="reason in item.reasons" :key="reason" :class="reason">{{ reason === 'high-error-rate' ? '错误率高' : '反复遗忘' }}</span><span v-if="item.historyInsufficient" class="warning">历史数据不足</span></div>
            </div>
            <div class="error-rate" :class="{ 'has-rate': item.errorRate !== null }" :style="item.errorRate === null ? undefined : { '--rate': item.errorRate }"><strong>{{ item.attemptCount ? `错 ${item.errorCount}/${item.attemptCount}` : '—' }}</strong><span>错误率 {{ vocabularyPercent(item.errorRate) }}</span></div>
            <div class="directions"><p class="directions-label">各题型正确率</p><div v-for="{ label, counts } in directions(item)" :key="label" :class="tone(counts.correctRate)" role="group" :aria-label="`${label}：作答 ${counts.attempts} 次，错误 ${counts.errors} 次，正确率 ${vocabularyPercent(counts.correctRate)}`"><span>{{ label }}</span><div class="rate" aria-hidden="true"><i :style="{ width: Math.round((counts.correctRate ?? 0) * 100) + '%' }"></i></div><b>{{ vocabularyPercent(counts.correctRate) }}</b></div></div>
            <details class="more">
              <summary>详细记录</summary>
              <div class="more-body">
                <p>真实作答 {{ item.attemptCount }} 次 · 错误 {{ item.errorCount }} 次 · 正确率按方向：英→中 {{ item.englishToChinese.attempts }} 次作答，中→英 {{ item.chineseToEnglish.attempts }} 次作答，填字母 {{ item.fillLetters.attempts }} 次作答、错误 {{ item.fillLetters.errors }} 次</p>
                <p>复习→重新学习：已记录 {{ item.recordedForgetCount }} 次；窗口总次数 {{ item.forgetCount === null ? '未知（历史数据不足）' : item.forgetCount + ' 次' }}</p>
                <p>入选依据：{{ item.reasons.map(reason => reason === 'high-error-rate' ? '真实作答错误率达到阈值' : '已记录的真实遗忘达到阈值').join('；') }}</p>
                <p :class="{ warning: item.historyInsufficient }"><strong v-if="item.historyInsufficient">历史数据不足 · </strong>状态覆盖起点：{{ vocabularyTime(item.stateCoverageStart) }}</p>
                <p class="note">作答覆盖起点：{{ vocabularyTime(item.answerCoverageStart) }} · 最近作答：{{ item.lastAnsweredAt ? vocabularyTime(item.lastAnsweredAt) : '暂无作答' }}</p>
              </div>
            </details>
          </article>
        </div>
        <nav v-if="errorProne.page > 1 || (errorProne.size > 0 && errorProne.total > errorProne.size)" class="pagination" aria-label="易错词分页">
          <button class="prev" :disabled="errorProneLoading || errorProne.page <= 1" @click="goPage(errorProne.page - 1)">上一页</button>
          <span>第 <b>{{ errorProne.page }}</b> / {{ errorProne.size > 0 ? Math.max(1, Math.ceil(errorProne.total / errorProne.size)) : errorProne.page }} 页 · 共 {{ errorProne.total }} 个词义</span>
          <button class="next" :disabled="errorProneLoading || errorProne.page * errorProne.size >= errorProne.total" @click="goPage(errorProne.page + 1)">下一页</button>
        </nav>
      </template>
      <div v-else-if="errorProneLoading" class="panel meaning-list skeleton" aria-hidden="true">
        <div v-for="n in 3" :key="n" class="meaning-card"><div class="word"><i class="bone bone--word"></i><i class="bone bone--line"></i></div><i class="bone bone--ring"></i><div class="directions"><i v-for="m in 3" :key="m" class="bone bone--line"></i></div></div>
      </div>
    </template>
  </section>
</template>
<script setup lang="ts">
import { computed, ref } from 'vue'
import { useVocabularyStats } from '../composables/useVocabularyStats'
import { vocabularyPercent, vocabularyTime, vocabularyPlanStatus } from '../types/vocabularyStats'
import type { VocabularyErrorProneItem, VocabularyOverview } from '../types/vocabularyStats'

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
const STAGES: { key: keyof VocabularyOverview['stages']; label: string }[] = [
  { key: 'new', label: '新词' }, { key: 'learning', label: '学习中' }, { key: 'familiar', label: '熟悉' }, { key: 'mastered', label: '掌握' },
]
withDefaults(defineProps<{ embedded?: boolean }>(), { embedded: false })
const { studentId, overview, errorProne, overviewLoading, errorProneLoading, overviewError, errorProneError, reload, loadOverview, loadPage } = useVocabularyStats()
const stageList = computed(() => overview.value ? STAGES.map(stage => ({ ...stage, count: overview.value!.stages[stage.key] })) : [])
const planStatus = computed(() => overview.value?.plan ? vocabularyPlanStatus(overview.value.plan.status) : '')
const statusText = computed(() => overviewLoading.value && !overview.value ? '正在读取概览…' : errorProneLoading.value ? '正在读取易错词…' : '')
const listHead = ref<HTMLElement | null>(null)
/** After a page turn, bring the list back into view when its heading has scrolled above the viewport. */
async function goPage(page: number) {
  await loadPage(page)
  const head = listHead.value
  if (!head || errorProne.value?.page !== page || head.getBoundingClientRect().top >= 0) return
  head.scrollIntoView({ block: 'start', behavior: window.matchMedia('(prefers-reduced-motion: reduce)').matches ? 'auto' : 'smooth' })
}
</script>
<style scoped>
.statistics { --stage-new: var(--color-border-hover); --stage-learning: var(--color-accent-blue); --stage-familiar: var(--color-accent-yellow); --stage-mastered: var(--color-accent-green);
  width: 100%; display: flex; flex-direction: column; gap: 14px; color: var(--color-text-primary); }
h2, h3, h4, p { margin: 0; } h2 { font-size: 17px; font-weight: 600; }
p { line-height: 1.6; overflow-wrap: anywhere; }
.title p, .note { font-size: 12px; color: var(--color-text-tertiary); }
.sr-only { position: absolute; width: 1px; height: 1px; padding: 0; margin: -1px; overflow: hidden; clip: rect(0 0 0 0); white-space: nowrap; border: 0; }
.panel { border: 1px solid var(--color-border); background: var(--color-surface-elevated); border-radius: var(--radius-xl); box-shadow: var(--shadow-rest); padding: 22px; display: flex; flex-direction: column; gap: 16px; }
.stale { opacity: .6; transition: opacity .2s var(--ease-out-quart); }

/* Toolbar: the plan summary and the refresh share one line. */
header { display: flex; flex-wrap: wrap; align-items: center; gap: 8px 12px; min-height: 32px; }
.title { flex: 1 1 100%; }
.plan { flex: 1 1 0; min-width: 0; display: flex; flex-wrap: wrap; align-items: center; gap: 6px; font-size: 13px; color: var(--color-text-secondary); }
.plan--none { font-size: 12.5px; color: var(--color-text-tertiary); }
.plan-label { margin-right: 2px; font-size: 12px; color: var(--color-text-tertiary); }
.plan-status, .plan-chip { padding: 2px 10px; border-radius: var(--radius-full); font-size: 12px; line-height: 1.6; font-variant-numeric: tabular-nums; }
.plan-status { display: inline-flex; align-items: center; gap: 6px; font-weight: 600; color: var(--color-brand); background: color-mix(in srgb, var(--color-brand) 9%, transparent); }
.plan-status::before { content: ''; width: 6px; height: 6px; border-radius: 50%; background: currentColor; box-shadow: 0 0 0 3px color-mix(in srgb, var(--color-brand) 16%, transparent); }
.plan-chip { color: var(--color-text-secondary); background: color-mix(in srgb, var(--color-text-primary) 5%, transparent); }
.refresh { flex: none; align-self: flex-start; margin-left: auto; }

/* Icons are CSS masks so the template stays free of static SVG nodes. */
.metric-icon::before, .refresh-icon { flex: none; background: currentColor; -webkit-mask: var(--icon) center / contain no-repeat; mask: var(--icon) center / contain no-repeat; }
.metric-icon--words { --icon: url("data:image/svg+xml,%3Csvg xmlns='http://www.w3.org/2000/svg' viewBox='0 0 24 24' fill='none' stroke='black' stroke-width='1.8' stroke-linecap='round' stroke-linejoin='round'%3E%3Cpath d='M4 5.5A2.5 2.5 0 0 1 6.5 3H20v17H6.5A2.5 2.5 0 0 1 4 17.5z'/%3E%3Cpath d='M4 17.5A2.5 2.5 0 0 1 6.5 15H20M9 8l2 2 4-4'/%3E%3C/svg%3E"); }
.metric-icon--due { --icon: url("data:image/svg+xml,%3Csvg xmlns='http://www.w3.org/2000/svg' viewBox='0 0 24 24' fill='none' stroke='black' stroke-width='1.8' stroke-linecap='round' stroke-linejoin='round'%3E%3Ccircle cx='12' cy='13' r='8'/%3E%3Cpath d='M12 9v4l2.5 2M9.5 2.5h5'/%3E%3C/svg%3E"); }
.refresh-icon { width: 13px; height: 13px; --icon: url("data:image/svg+xml,%3Csvg xmlns='http://www.w3.org/2000/svg' viewBox='0 0 24 24' fill='none' stroke='black' stroke-width='2' stroke-linecap='round' stroke-linejoin='round'%3E%3Cpath d='M20 11a8 8 0 1 0-2.3 5.7M20 4v7h-7'/%3E%3C/svg%3E"); }

/* Overview: two figures beside the stage distribution; they stack in a narrow column. */
.overview { container-type: inline-size; gap: 0; padding: 0; overflow: hidden; }
.overview-grid { display: grid; gap: 18px; padding: 20px; }
.metrics { display: grid; grid-template-columns: repeat(2, minmax(0, 1fr)); gap: 10px; }
.metric { display: grid; grid-template-columns: auto minmax(0, 1fr); grid-template-areas: 'icon label' 'value value' 'note note'; align-items: center; column-gap: 8px; row-gap: 6px; min-width: 0; padding: 14px 16px 12px;
  border-radius: var(--radius-lg); background: color-mix(in srgb, var(--color-brand) 5%, var(--paper-high)); box-shadow: inset 0 0 0 1px color-mix(in srgb, var(--color-brand) 11%, transparent); }
.metric-icon { grid-area: icon; position: relative; width: 24px; height: 24px; border-radius: 8px; color: var(--paper-high); background: var(--color-brand); }
.metric-icon::before { content: ''; position: absolute; inset: 5px; }
.metric-label { grid-area: label; min-width: 0; font-size: 12px; color: var(--color-text-secondary); white-space: nowrap; overflow: hidden; text-overflow: ellipsis; }
.metric strong { grid-area: value; display: flex; align-items: baseline; gap: 4px; font-family: var(--font-display); font-size: 40px; font-weight: 600; line-height: 1; letter-spacing: -.01em; color: var(--color-brand); font-variant-numeric: tabular-nums; }
.metric-note { grid-area: note; margin-top: -2px; font-size: 11.5px; color: var(--color-text-tertiary); white-space: nowrap; overflow: hidden; text-overflow: ellipsis; }
.metric small { font-family: var(--font-sans); font-size: 13px; font-weight: 500; letter-spacing: 0; color: var(--color-text-tertiary); }
.metric--due { background: color-mix(in srgb, var(--color-text-primary) 3%, var(--paper-high)); box-shadow: inset 0 0 0 1px var(--color-border-subtle); }
.metric--due .metric-icon { color: var(--color-text-secondary); background: var(--color-surface-subtle); }
.metric--due strong { color: var(--color-text-primary); }
.metric--due.has-due { background: var(--color-accent-yellow-bg); box-shadow: inset 0 0 0 1px var(--color-accent-yellow-border); }
.metric--due.has-due .metric-icon { color: var(--paper-high); background: var(--color-accent-yellow); }
.metric--due.has-due strong { color: var(--color-accent-yellow); }
.metric--due.has-due .metric-note { color: color-mix(in srgb, var(--color-accent-yellow) 75%, var(--color-text-tertiary)); }

.stage-block { display: flex; flex-direction: column; gap: 12px; min-width: 0; }
.block-label { font-size: 12px; font-weight: 600; letter-spacing: .08em; color: var(--color-text-tertiary); }
.stage-bar { display: flex; height: 14px; gap: 3px; background: var(--color-surface-subtle); border-radius: var(--radius-full); overflow: hidden; transform-origin: left center; animation: bar-in .7s var(--ease-out-quart) both; }
.stage-bar i { flex-basis: 0; min-width: 4px; background: var(--stage); transition: flex-grow .35s var(--ease-out-quart), opacity .2s var(--ease-out-quart); }
.new { --stage: var(--stage-new); } .learning { --stage: var(--stage-learning); } .familiar { --stage: var(--stage-familiar); } .mastered { --stage: var(--stage-mastered); }
.stages { display: grid; grid-template-columns: repeat(4, minmax(0, 1fr)); margin: 0; }
.stages > div { min-width: 0; padding: 2px 12px; border-left: 1px solid var(--color-border-subtle); transition: opacity .2s var(--ease-out-quart); }
.stages > div:first-child { padding-left: 0; border-left: 0; }
dt { display: flex; align-items: center; gap: 6px; font-size: 12px; color: var(--color-text-secondary); white-space: nowrap; }
dt i { flex: none; width: 8px; height: 8px; border-radius: 3px; background: var(--stage); }
dd { margin: 4px 0 0; font-family: var(--font-display); font-size: 24px; font-weight: 600; line-height: 1.15; font-variant-numeric: tabular-nums; }
/* Pointing at a stage, in the legend or the bar, brings it forward (pointer devices only, so a tap never leaves it stuck). */
@media (hover: hover) {
.stage-block:has(.stages > div:hover) .stage-bar i,
.stage-bar:has(i:hover) i { opacity: .28; }
.stage-block:has(.stages > .new:hover) .stage-bar .new, .stage-block:has(.stages > .learning:hover) .stage-bar .learning,
.stage-block:has(.stages > .familiar:hover) .stage-bar .familiar, .stage-block:has(.stages > .mastered:hover) .stage-bar .mastered,
.stage-bar i:hover { opacity: 1; }
.stage-block:has(.stage-bar .new:hover) .stages > div:not(.new), .stage-block:has(.stage-bar .learning:hover) .stages > div:not(.learning),
.stage-block:has(.stage-bar .familiar:hover) .stages > div:not(.familiar), .stage-block:has(.stage-bar .mastered:hover) .stages > div:not(.mastered),
.stages:has(> div:hover) > div:not(:hover) { opacity: .45; }
}
.overview > details { padding: 11px 20px; border-top: 1px solid var(--color-border-subtle); background: color-mix(in srgb, var(--color-text-primary) 2%, transparent); }

@container (min-width: 680px) {
  .overview-grid { grid-template-columns: minmax(0, 5fr) minmax(0, 7fr); gap: 0; padding: 22px 24px; }
  .metrics { padding-right: 24px; }
  .stage-block { justify-content: center; padding-left: 24px; border-left: 1px solid var(--color-border-subtle); }
  .overview > details { padding: 11px 24px; }
}
@container (max-width: 400px) {
  .overview-grid { padding: 16px; gap: 16px; }
  .metric { padding: 12px; }
  .metric strong { font-size: 32px; }
  .stages > div { padding: 2px 8px; } .stages > div:first-child { padding-left: 0; }
  dt { gap: 4px; font-size: 11px; } dd { font-size: 20px; }
  .overview > details { padding: 10px 16px; }
}
@container (max-width: 330px) { .metric-icon, dt i { display: none; } .metric { grid-template-areas: 'label label' 'value value' 'note note'; } }

/* Disclosures */
details { font-size: 13px; color: var(--color-text-secondary); }
details p + p { margin-top: 6px; }
summary { display: inline-flex; align-items: center; gap: 6px; cursor: pointer; font-size: 12px; color: var(--color-text-tertiary); user-select: none; list-style: none; border-radius: var(--radius-sm); transition: color .2s var(--ease-out-quart); }
summary::-webkit-details-marker { display: none; }
summary::before { content: ''; width: 6px; height: 6px; margin: 0 2px; border-right: 1.5px solid currentColor; border-bottom: 1.5px solid currentColor; transform: rotate(-45deg); transition: transform .25s var(--ease-out-quart); }
details[open] > summary::before { transform: translateY(-2px) rotate(45deg); }
summary:hover, details[open] > summary { color: var(--color-text-primary); }
summary:focus-visible { outline: 2px solid var(--color-brand); outline-offset: 2px; }
details[open] > :not(summary) { animation: fade-in .25s var(--ease-out-quart); }
details > p { margin-top: 6px; }
.coverage { align-self: flex-start; max-width: 100%; }
.coverage-body { margin-top: 8px; padding: 12px 16px; font-size: 12.5px; border-radius: var(--radius-md); background: color-mix(in srgb, var(--color-text-primary) 4%, transparent); }

/* Error-prone list: one panel, a row per meaning. */
.section-head { display: flex; align-items: baseline; justify-content: space-between; gap: 8px; margin-top: 14px; scroll-margin-top: 80px; }
.section-head h3 { display: flex; align-items: center; gap: 10px; font-family: var(--font-display); font-size: 19px; font-weight: 600; letter-spacing: .04em; }
.section-head h3::before { content: ''; width: 4px; height: 18px; border-radius: var(--radius-full); background: var(--color-accent-red); }
.section-head span { font-size: 12px; color: var(--color-text-tertiary); font-variant-numeric: tabular-nums; }
.meaning-list { container-type: inline-size; gap: 0; padding: 0; overflow: hidden; }
.meaning-card { display: grid; grid-template-columns: minmax(0, 1fr) auto; grid-template-areas: 'word rate' 'dirs dirs' 'more more'; gap: 14px 16px; padding: 18px 20px; position: relative;
  animation: rise .4s var(--ease-out-quart) both; animation-delay: calc(min(var(--i, 0), 10) * 35ms); transition: background-color .2s var(--ease-out-quart); }
.meaning-card + .meaning-card { border-top: 1px solid var(--color-border-subtle); }
.meaning-card:hover { background: color-mix(in srgb, var(--color-brand) 3%, transparent); }
.word { grid-area: word; min-width: 0; display: flex; flex-direction: column; gap: 2px; }
h4 { font-family: var(--font-display); font-size: 24px; font-weight: 600; line-height: 1.2; letter-spacing: .01em; overflow-wrap: anywhere; }
.meaning { font-size: 14px; color: var(--color-text-secondary); }
.word .note { margin-top: 2px; }
.reasons { display: flex; flex-wrap: wrap; gap: 6px; margin-top: 8px; }
.reasons:empty { display: none; }
.reasons span { display: inline-flex; align-items: center; gap: 5px; padding: 1px 9px; font-size: 11.5px; font-weight: 500; line-height: 1.7; color: var(--color-accent-red); background: var(--color-accent-red-bg); border-radius: var(--radius-full); }
.reasons span::before { content: ''; width: 5px; height: 5px; border-radius: 50%; background: currentColor; }
.reasons span.recorded-forgetting { color: var(--color-accent-blue); background: var(--color-accent-blue-bg); }
.reasons span.warning { color: var(--color-accent-orange); background: var(--color-accent-orange-bg); }

.error-rate { grid-area: rate; align-self: start; display: grid; justify-items: end; align-content: center; gap: 1px; min-height: 48px; text-align: right; }
.error-rate strong { font-size: 17px; font-weight: 700; line-height: 1.3; color: var(--color-accent-red); font-variant-numeric: tabular-nums; white-space: nowrap; }
.error-rate span { font-size: 11.5px; color: var(--color-text-tertiary); white-space: nowrap; font-variant-numeric: tabular-nums; }
.error-rate:not(.has-rate) strong { color: var(--color-text-tertiary); }
.error-rate.has-rate { grid-template-columns: auto 48px; column-gap: 12px; }
.error-rate.has-rate::after { content: ''; grid-column: 2; grid-row: 1 / span 2; width: 48px; height: 48px; border-radius: 50%;
  background: radial-gradient(closest-side, var(--color-surface-elevated) 70%, transparent 72%), conic-gradient(var(--color-accent-red) calc(var(--rate) * 360deg), var(--color-accent-red-bg) 0);
  animation: ring-in .6s var(--ease-out-quart) both; }
.error-rate.has-rate strong, .error-rate.has-rate span { grid-column: 1; }

.directions { grid-area: dirs; min-width: 0; display: flex; flex-direction: column; gap: 7px; padding: 12px 14px; border-radius: var(--radius-md); background: color-mix(in srgb, var(--color-text-primary) 3.5%, transparent); }
.directions-label { font-size: 11px; font-weight: 600; letter-spacing: .08em; color: var(--color-text-tertiary); }
.directions > div { display: grid; grid-template-columns: 52px minmax(0, 1fr) 64px; align-items: center; gap: 10px; font-size: 12px; color: var(--color-text-secondary); }
.directions span { white-space: nowrap; }
.directions b { font-weight: 600; text-align: right; color: var(--color-text-primary); font-variant-numeric: tabular-nums; white-space: nowrap; }
.rate { height: 6px; background: color-mix(in srgb, var(--color-text-primary) 8%, transparent); border-radius: var(--radius-full); overflow: hidden; }
.rate i { display: block; height: 100%; background: var(--tone, var(--color-accent-green)); border-radius: inherit; transform-origin: left center; transition: width .5s var(--ease-out-quart); animation: grow .7s var(--ease-out-quart) both; animation-delay: calc(min(var(--i, 0), 10) * 35ms + 120ms); }
.tone-high { --tone: var(--color-accent-green); } .tone-mid { --tone: var(--color-accent-yellow); } .tone-low { --tone: var(--color-accent-red); }
.tone-low b { color: var(--color-accent-red); }
.tone-none b { font-weight: 500; color: var(--color-text-tertiary); }
.more { grid-area: more; }
.more-body { margin-top: 8px; padding: 12px 14px; font-size: 12.5px; border-radius: var(--radius-md); background: color-mix(in srgb, var(--color-text-primary) 3.5%, transparent); }

/* Wide list: word, error ratio and per-type bars on one line; the record sits under the word. */
@container (min-width: 640px) {
  .meaning-card { grid-template-columns: minmax(0, 1fr) 150px minmax(0, 1.25fr); grid-template-rows: auto 1fr; grid-template-areas: 'word rate dirs' 'more more dirs'; gap: 8px 28px; padding: 20px 24px; }
  .error-rate { align-self: center; justify-items: start; text-align: left; }
  .error-rate:not(.has-rate) { padding-left: 60px; }
  .error-rate.has-rate { grid-template-columns: 48px auto; }
  .error-rate.has-rate::after { grid-column: 1; }
  .error-rate.has-rate strong, .error-rate.has-rate span { grid-column: 2; }
  .directions { align-self: start; padding: 0; background: none; }
  .more { align-self: end; }
}

/* Controls and states */
button { font: inherit; border: 1px solid var(--color-border); background: var(--color-surface-elevated); color: var(--color-text-secondary); border-radius: var(--radius-md); padding: 8px 12px; cursor: pointer; transition: border-color .2s var(--ease-out-quart), color .2s var(--ease-out-quart), background-color .2s var(--ease-out-quart), transform .15s var(--ease-out-quart); }
button:hover:not(:disabled) { border-color: var(--color-border-hover); color: var(--color-text-primary); }
button:active:not(:disabled) { transform: scale(.97); }
button:focus-visible { outline: 2px solid var(--color-brand); outline-offset: 2px; }
button:disabled { opacity: .5; cursor: default; }
button.link { display: inline-flex; align-items: center; gap: 6px; padding: 6px 12px; border: 1px solid var(--color-border); border-radius: var(--radius-full); background: var(--color-surface-elevated); font-size: 12px; color: var(--color-text-secondary); box-shadow: var(--shadow-rest); }
button.link:hover:not(:disabled) { border-color: var(--color-border-hover); }
button.link.busy { opacity: .75; } button.link.busy .refresh-icon { animation: spin .9s linear infinite; }
.warning { color: var(--color-accent-orange); }
.warning-box { display: flex; align-items: center; justify-content: space-between; gap: 12px; padding: 10px 14px; font-size: 13px; border-radius: var(--radius-md); color: var(--color-accent-orange); border: 1px solid var(--color-accent-orange-border); background: var(--color-accent-orange-bg); }
.empty { padding: 28px 16px; text-align: center; font-size: 13px; color: var(--color-text-tertiary); border: 1px dashed var(--color-border); border-radius: var(--radius-xl); } .panel.empty { padding: 28px; border-style: solid; }
.pagination { display: grid; grid-template-columns: 1fr auto 1fr; align-items: center; gap: 8px; margin-top: 2px; font-size: 12px; color: var(--color-text-tertiary); font-variant-numeric: tabular-nums; }
.pagination b { font-weight: 600; color: var(--color-text-primary); }
.pagination button { display: inline-flex; align-items: center; gap: 6px; border-radius: var(--radius-full); padding: 7px 14px; font-size: 12.5px; }
.pagination .prev { justify-self: start; } .pagination .next { justify-self: end; }
.pagination .prev::before, .pagination .next::after { content: ''; width: 6px; height: 6px; border-right: 1.5px solid currentColor; border-bottom: 1.5px solid currentColor; }
.pagination .prev::before { transform: rotate(135deg); } .pagination .next::after { transform: rotate(-45deg); }

/* First-load skeletons keep the layout steady until data arrives. */
.bone { display: block; border-radius: var(--radius-sm); background: color-mix(in srgb, var(--color-text-primary) 7%, transparent) linear-gradient(100deg, transparent 30%, color-mix(in srgb, var(--paper-high) 70%, transparent) 50%, transparent 70%) no-repeat;
  background-size: 220% 100%; animation: shimmer 1.6s var(--ease-in-out-quart) infinite; }
.bone--line { width: 60%; height: 10px; } .bone--num { width: 38%; height: 34px; margin: 12px 0 14px; }
.bone--bar { height: 14px; border-radius: var(--radius-full); } .bone--stage { height: 38px; margin-right: 12px; }
.bone--word { width: 46%; height: 22px; margin-bottom: 8px; } .bone--ring { grid-area: rate; width: 48px; height: 48px; border-radius: 50%; }
.skeleton .metric { display: block; } .skeleton .stages { display: grid; } .skeleton .directions { gap: 10px; padding: 12px 14px; } .skeleton .directions .bone { width: 100%; height: 8px; }
.skeleton .meaning-card { animation: none; } .skeleton .meaning-card:hover { background: none; }

@keyframes bar-in { from { transform: scaleX(.15); opacity: 0; } }
@keyframes grow { from { transform: scaleX(0); } }
@keyframes ring-in { from { opacity: 0; transform: rotate(-60deg) scale(.85); } }
@keyframes rise { from { opacity: 0; transform: translateY(6px); } }
@keyframes fade-in { from { opacity: 0; } }
@keyframes spin { to { transform: rotate(360deg); } }
@keyframes shimmer { 0% { background-position: 160% 0; } 100% { background-position: -60% 0; } }
@media (max-width: 480px) {
  .panel:not(.overview):not(.meaning-list) { padding: 16px; gap: 14px; }
  .meaning-card { padding: 16px; }
  h4 { font-size: 22px; }
  .directions { padding: 10px 12px; } .directions > div { grid-template-columns: 48px minmax(0, 1fr) 60px; gap: 8px; }
  .pagination { grid-template-columns: auto 1fr auto; text-align: center; }
}
@media (prefers-reduced-motion: reduce) {
  .stage-bar, .meaning-card, .rate i, .error-rate.has-rate::after, details[open] > :not(summary), .bone, button.link.busy .refresh-icon { animation: none; }
  .rate i, .stage-bar i, .stages > div, .stale { transition: none; }
}
</style>
