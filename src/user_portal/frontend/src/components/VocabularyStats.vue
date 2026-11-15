<template>
  <section class="statistics" aria-label="我的词汇统计">
    <header :class="{ compact: embedded }"><div v-if="!embedded"><h2>我的统计</h2><p>系统内的学习记录与记忆阶段</p></div><button class="link" :disabled="!studentId || overviewLoading || errorProneLoading" @click="reload">刷新</button></header>
    <p v-if="!studentId" class="panel empty">请登录并选择学生后查看统计</p>
    <template v-else>
      <p v-if="overviewError" class="error" role="alert">{{ overviewError }} <button @click="loadOverview">重试概览</button></p>
      <p v-if="overviewLoading" class="loading" role="status">正在读取概览…</p>
      <div v-if="overview" class="panel">
        <div class="metrics">
          <div><strong>{{ overview.vocabularySize }}</strong><span>词汇量 · 已掌握的词</span></div>
          <div><strong>{{ overview.dueReviews }}</strong><span>全部到期复习</span></div>
        </div>
        <div class="stage-bar" role="img" :aria-label="`新词 ${overview.stages.new}，学习中 ${overview.stages.learning}，熟悉 ${overview.stages.familiar}，掌握 ${overview.stages.mastered}`">
          <i class="new" :style="{ flexGrow: overview.stages.new }"></i><i class="learning" :style="{ flexGrow: overview.stages.learning }"></i><i class="familiar" :style="{ flexGrow: overview.stages.familiar }"></i><i class="mastered" :style="{ flexGrow: overview.stages.mastered }"></i>
        </div>
        <dl class="stages">
          <div><dt><i class="new"></i>新词</dt><dd>{{ overview.stages.new }}</dd></div>
          <div><dt><i class="learning"></i>学习中</dt><dd>{{ overview.stages.learning }}</dd></div>
          <div><dt><i class="familiar"></i>熟悉</dt><dd>{{ overview.stages.familiar }}</dd></div>
          <div><dt><i class="mastered"></i>掌握</dt><dd>{{ overview.stages.mastered }}</dd></div>
        </dl>
        <p v-if="overview.plan" class="plan">当前计划：{{ vocabularyPlanStatus(overview.plan.status) }} · 每组 {{ overview.plan.dailyNewWords }} 词<template v-if="overview.plan.bookId"> · 当前范围共 {{ overview.plan.totalWords }} 词</template><template v-else> · 未设置词书</template></p>
        <p v-else class="plan">没有进行中的计划，仍可查看历史统计。</p>
        <details>
          <summary>数据说明</summary>
          <p class="note">新词仅统计当前计划范围；其他阶段来自全部学习历史。各阶段之和不代表计划总词数，词汇量也不是真实词汇量估算。到期复习按词义卡计数。</p>
        </details>
      </div>
      <div class="section-head"><h3>易错词义</h3><span v-if="errorProne">近 {{ errorProne.thresholds.windowDays }} 天 · 共 {{ errorProne.total }} 个</span></div>
      <p v-if="errorProneError" class="error" role="alert">{{ errorProneError }} <button @click="loadPage()">重试易错词</button></p>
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
            <div class="error-rate"><strong>{{ item.attemptCount ? `错 ${item.errorCount}/${item.attemptCount}` : '—' }}</strong><span>错误率 {{ vocabularyPercent(item.errorRate) }}</span></div>
          </div>
          <p v-if="item.snapshotIncomplete" class="note">词义快照不完整，已使用保存的词义键显示</p>
          <div class="directions">
            <div role="group" :aria-label="`英→中：作答 ${item.englishToChinese.attempts} 次，错误 ${item.englishToChinese.errors} 次，正确率 ${vocabularyPercent(item.englishToChinese.correctRate)}`"><span>英→中</span><div class="rate" aria-hidden="true"><i :style="{ width: item.englishToChinese.correctRate === null ? '0%' : Math.round(item.englishToChinese.correctRate * 100) + '%' }"></i></div><b>{{ vocabularyPercent(item.englishToChinese.correctRate) }}</b></div>
            <div role="group" :aria-label="`中→英：作答 ${item.chineseToEnglish.attempts} 次，错误 ${item.chineseToEnglish.errors} 次，正确率 ${vocabularyPercent(item.chineseToEnglish.correctRate)}`"><span>中→英</span><div class="rate" aria-hidden="true"><i :style="{ width: item.chineseToEnglish.correctRate === null ? '0%' : Math.round(item.chineseToEnglish.correctRate * 100) + '%' }"></i></div><b>{{ vocabularyPercent(item.chineseToEnglish.correctRate) }}</b></div>
            <div role="group" :aria-label="`填字母：作答 ${item.fillLetters.attempts} 次，错误 ${item.fillLetters.errors} 次，正确率 ${vocabularyPercent(item.fillLetters.correctRate)}`"><span>填字母</span><div class="rate" aria-hidden="true"><i :style="{ width: item.fillLetters.correctRate === null ? '0%' : Math.round(item.fillLetters.correctRate * 100) + '%' }"></i></div><b>{{ vocabularyPercent(item.fillLetters.correctRate) }}</b></div>
            <div v-if="item.partOfSpeechChoice" role="group" :aria-label="`词性选择：作答 ${item.partOfSpeechChoice.attempts} 次，错误 ${item.partOfSpeechChoice.errors} 次，正确率 ${vocabularyPercent(item.partOfSpeechChoice.correctRate)}`"><span>词性选择</span><div class="rate" aria-hidden="true"><i :style="{ width: item.partOfSpeechChoice.correctRate === null ? '0%' : Math.round(item.partOfSpeechChoice.correctRate * 100) + '%' }"></i></div><b>{{ vocabularyPercent(item.partOfSpeechChoice.correctRate) }}</b></div>
            <div v-for="{ label, counts } in linkedDirections(item)" :key="label" role="group" :aria-label="`${label}：作答 ${counts.attempts} 次，错误 ${counts.errors} 次，正确率 ${vocabularyPercent(counts.correctRate)}`">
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
          <button :disabled="errorProneLoading || errorProne.page <= 1" @click="loadPage(errorProne.page - 1)">上一页</button>
          <span>第 {{ errorProne.page }} 页 · 共 {{ errorProne.total }} 个词义</span>
          <button :disabled="errorProneLoading || errorProne.page * errorProne.size >= errorProne.total" @click="loadPage(errorProne.page + 1)">下一页</button>
        </nav>
      </template>
    </template>
  </section>
</template>
<script setup lang="ts">
import { useVocabularyStats } from '../composables/useVocabularyStats'
import { vocabularyPercent, vocabularyTime, vocabularyPlanStatus } from '../types/vocabularyStats'
import type { VocabularyErrorProneItem } from '../types/vocabularyStats'

const linkedDirections = (item: VocabularyErrorProneItem) => [
  ...(item.formChoice?.attempts ? [{ label: '变形选择', counts: item.formChoice }] : []),
  ...(item.relationChoice?.attempts ? [{ label: '关系辨认', counts: item.relationChoice }] : []),
  ...(item.formFill?.attempts ? [{ label: '变形拼写', counts: item.formFill }] : []),
]
withDefaults(defineProps<{ embedded?: boolean }>(), { embedded: false })
const { studentId, overview, errorProne, overviewLoading, errorProneLoading, overviewError, errorProneError, reload, loadOverview, loadPage } = useVocabularyStats()
</script>
<style scoped>
.statistics { width: 100%; display: flex; flex-direction: column; gap: 12px; color: var(--color-text-primary); }
header { display: flex; align-items: center; justify-content: space-between; gap: 12px; }
header.compact { justify-content: flex-end; }
h2, h3, h4, p { margin: 0; } h2 { font-size: 17px; font-weight: 600; } h3 { font-size: 16px; font-weight: 600; } h4 { font-size: 20px; overflow-wrap: anywhere; }
p { line-height: 1.6; overflow-wrap: anywhere; }
header p, .note { font-size: 12px; color: var(--color-text-tertiary); }
.panel { border: 1px solid var(--color-border); background: var(--color-surface-elevated); border-radius: var(--radius-lg); box-shadow: var(--shadow-rest); padding: 20px; display: flex; flex-direction: column; gap: 12px; }
.metrics { display: grid; grid-template-columns: repeat(2, minmax(0, 1fr)); gap: 14px; }
.metrics div { display: flex; flex-direction: column; gap: 2px; } .metrics strong { font-size: 32px; line-height: 1.2; font-variant-numeric: tabular-nums; } .metrics span { font-size: 12px; color: var(--color-text-secondary); }
.stage-bar { display: flex; height: 10px; gap: 2px; background: var(--color-surface-subtle); border-radius: var(--radius-full); overflow: hidden; }
.stage-bar i { flex-basis: 0; min-width: 0; transition: flex-grow 0.35s var(--ease-out-quart); }
.new { background: var(--color-border-hover); } .learning { background: var(--color-accent-blue); } .familiar { background: var(--color-accent-yellow); } .mastered { background: var(--color-accent-green); }
.stages { display: grid; grid-template-columns: repeat(4, minmax(0, 1fr)); gap: 6px; }
dt { display: flex; align-items: center; gap: 4px; font-size: 12px; color: var(--color-text-secondary); } dt i { width: 8px; height: 8px; border-radius: var(--radius-full); }
dd { margin: 2px 0 0; font-size: 16px; font-weight: 600; font-variant-numeric: tabular-nums; }
.plan { font-size: 13px; color: var(--color-text-secondary); padding-top: 10px; border-top: 1px solid var(--color-border-subtle); }
details { font-size: 13px; color: var(--color-text-secondary); } details > p { margin-top: 6px; }
summary { cursor: pointer; font-size: 12px; color: var(--color-text-tertiary); user-select: none; } summary:hover { color: var(--color-text-secondary); }
.coverage { padding: 12px 16px; gap: 0; box-shadow: none; background: var(--color-surface-subtle); }
.section-head { display: flex; align-items: baseline; justify-content: space-between; gap: 8px; margin-top: 8px; } .section-head span { font-size: 12px; color: var(--color-text-tertiary); }
.meaning-card { gap: 10px; }
.word-row { display: flex; align-items: flex-start; justify-content: space-between; gap: 12px; }
.word { min-width: 0; } .meaning { font-size: 15px; color: var(--color-text-secondary); }
.error-rate { flex-shrink: 0; display: flex; flex-direction: column; align-items: flex-end; } .error-rate strong { font-size: 18px; color: var(--color-accent-red); font-variant-numeric: tabular-nums; } .error-rate span { font-size: 11px; color: var(--color-text-tertiary); }
.directions { display: flex; flex-direction: column; gap: 6px; }
.directions > div { display: grid; grid-template-columns: 48px 1fr 64px; align-items: center; gap: 8px; font-size: 12px; color: var(--color-text-tertiary); }
.directions b { font-weight: 500; text-align: right; color: var(--color-text-secondary); }
.rate { height: 6px; background: var(--color-surface-subtle); border-radius: var(--radius-full); overflow: hidden; } .rate i { display: block; height: 100%; background: var(--color-accent-green); border-radius: inherit; }
.reasons { display: flex; flex-wrap: wrap; gap: 6px; } .reasons span { padding: 2px 10px; font-size: 12px; color: var(--color-accent-red); background: var(--color-accent-red-bg); border-radius: var(--radius-full); }
.reasons span.warning { color: var(--color-accent-orange); background: var(--color-accent-orange-bg); }
button { font: inherit; border: 1px solid var(--color-border); background: var(--color-surface-elevated); color: var(--color-text-secondary); border-radius: var(--radius-md); padding: 8px 12px; cursor: pointer; transition: border-color 0.2s var(--ease-out-quart); }
button:hover:not(:disabled) { border-color: var(--color-border-hover); } button:disabled { opacity: .5; cursor: default; }
button.link { padding: 4px 8px; border: none; background: transparent; font-size: 12px; color: var(--color-text-tertiary); }
.warning { color: var(--color-accent-orange); }
.error, .warning-box { display: flex; align-items: center; justify-content: space-between; gap: 12px; padding: 10px 14px; font-size: 13px; border-radius: var(--radius-md); }
.error { color: var(--color-accent-red); border: 1px solid var(--color-accent-red-border); background: var(--color-accent-red-bg); }
.warning-box { color: var(--color-accent-orange); border: 1px solid var(--color-accent-orange-border); background: var(--color-accent-orange-bg); }
.loading { font-size: 12px; color: var(--color-text-tertiary); text-align: center; }
.empty { padding: 24px 0; text-align: center; font-size: 13px; color: var(--color-text-tertiary); } .panel.empty { padding: 24px; }
.pagination { display: flex; justify-content: space-between; align-items: center; gap: 8px; font-size: 12px; color: var(--color-text-tertiary); }
@media (max-width: 480px) { .panel { padding: 16px; } }
</style>
