<template>
  <section class="statistics" aria-label="我的词汇统计">
    <header><div><h2>我的统计</h2><p>系统内的学习记录与记忆阶段</p></div><button :disabled="!studentId || overviewLoading || errorProneLoading" @click="reload">刷新</button></header>
    <p v-if="!studentId">请登录并选择学生后查看统计</p>
    <template v-else>
      <p v-if="overviewError" class="error" role="alert">{{ overviewError }} <button @click="loadOverview">重试概览</button></p>
      <p v-if="overviewLoading" role="status">正在读取概览…</p>
      <div v-if="overview" class="panel">
        <div class="metrics">
          <div><strong>{{ overview.vocabularySize }}</strong><span>词汇量 · 已掌握的词</span></div>
          <div><strong>{{ overview.dueReviews }}</strong><span>全部到期复习 · 词义卡</span></div>
        </div>
        <dl class="stages"><div><dt>新词</dt><dd>{{ overview.stages.new }}</dd></div><div><dt>学习中</dt><dd>{{ overview.stages.learning }}</dd></div><div><dt>熟悉</dt><dd>{{ overview.stages.familiar }}</dd></div><div><dt>掌握</dt><dd>{{ overview.stages.mastered }}</dd></div></dl>
        <p class="note">新词仅统计当前计划范围；其他阶段来自全部学习历史。各阶段之和不代表计划总词数，词汇量也不是真实词汇量估算。</p>
        <p v-if="overview.plan">当前计划：{{ vocabularyPlanStatus(overview.plan.status) }} · 每日 {{ overview.plan.dailyNewWords }} 新词 · 总词数快照 {{ overview.plan.totalWords }}</p>
        <p v-else>没有进行中的计划，仍可查看历史统计。</p>
      </div>
      <h3>易错词义</h3>
      <p v-if="errorProneError" class="error" role="alert">{{ errorProneError }} <button @click="loadPage()">重试易错词</button></p>
      <p v-if="errorProneLoading" role="status">正在读取易错词…</p>
      <template v-if="errorProne">
        <div class="panel coverage">
          <p>近 {{ errorProne.thresholds.windowDays }} 天：{{ vocabularyTime(errorProne.windowStart) }} 至 {{ vocabularyTime(errorProne.windowEnd) }}</p>
          <p>判定依据：作答至少 {{ errorProne.thresholds.minimumAttempts }} 次且错误率 ≥ {{ vocabularyPercent(errorProne.thresholds.errorRateThreshold) }}，或已记录的复习→重新学习至少 {{ errorProne.thresholds.minimumForgetCount }} 次；掌握后自动移出。</p>
          <p :class="{ warning: errorProne.historyInsufficient }"><strong v-if="errorProne.historyInsufficient">历史数据不足 · </strong>状态覆盖起点：{{ vocabularyTime(errorProne.stateCoverageStart) }}</p>
          <p>作答覆盖起点：{{ vocabularyTime(errorProne.answerCoverageStart) }} · 已知状态日志 {{ errorProne.knownStateLogCount }} 条，未知 {{ errorProne.unknownStateLogCount }} 条</p>
          <p class="note">覆盖针对所有已保存记录，包含本页以外及已掌握词义；缺失历史不补算，可能漏掉仅因缺失记录达到阈值的词义。</p>
        </div>
        <p v-if="errorProne.items.length === 0" class="empty">当前页没有符合条件的易错词义</p>
        <article v-for="item in errorProne.items" :key="JSON.stringify([item.wordKey, item.meaningKey])" class="panel meaning-card">
          <h4>{{ item.word }}</h4><p class="meaning">{{ item.meaning }}</p>
          <p v-if="item.snapshotIncomplete" class="note">词义快照不完整，已使用保存的词义键显示</p>
          <p>真实作答 {{ item.attemptCount }} 次 · 错误 {{ item.errorCount }} 次 · 错误率 {{ vocabularyPercent(item.errorRate) }}</p>
          <p>英→中正确率 {{ vocabularyPercent(item.englishToChinese.correctRate) }}（{{ item.englishToChinese.attempts }} 次作答）</p>
          <p>中→英正确率 {{ vocabularyPercent(item.chineseToEnglish.correctRate) }}（{{ item.chineseToEnglish.attempts }} 次作答）</p>
          <p>复习→重新学习：已记录 {{ item.recordedForgetCount }} 次；窗口总次数 {{ item.forgetCount === null ? '未知（历史数据不足）' : item.forgetCount + ' 次' }}</p>
          <p>入选依据：{{ item.reasons.map(reason => reason === 'high-error-rate' ? '真实作答错误率达到阈值' : '已记录的真实遗忘达到阈值').join('；') }}</p>
          <p :class="{ warning: item.historyInsufficient }"><strong v-if="item.historyInsufficient">历史数据不足 · </strong>状态覆盖起点：{{ vocabularyTime(item.stateCoverageStart) }}</p>
          <p class="note">作答覆盖起点：{{ vocabularyTime(item.answerCoverageStart) }} · 最近作答：{{ item.lastAnsweredAt ? vocabularyTime(item.lastAnsweredAt) : '暂无作答' }}</p>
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
const { studentId, overview, errorProne, overviewLoading, errorProneLoading, overviewError, errorProneError, reload, loadOverview, loadPage } = useVocabularyStats()
</script>
<style scoped>
.statistics { width: min(720px, 92vw); display: flex; flex-direction: column; gap: 14px; color: var(--color-text-primary); }
header { display: flex; align-items: center; justify-content: space-between; gap: 12px; }
h2, h3, h4, p { margin: 0; } h4 { font-size: 20px; } p { line-height: 1.65; overflow-wrap: anywhere; }
header p, .note { font-size: 12px; color: var(--color-text-tertiary); }
.panel { border: 1px solid var(--color-border); background: var(--color-surface-elevated); border-radius: var(--radius-lg); padding: 18px; display: flex; flex-direction: column; gap: 8px; }
.metrics { display: grid; grid-template-columns: repeat(2, minmax(0, 1fr)); gap: 14px; }
.metrics div { display: flex; flex-direction: column; gap: 4px; } .metrics strong { font-size: 30px; color: var(--color-brand); } .metrics span { font-size: 12px; color: var(--color-text-secondary); }
.stages { display: grid; grid-template-columns: repeat(4, minmax(0, 1fr)); gap: 6px; margin: 8px 0; text-align: center; } dt { font-size: 12px; color: var(--color-text-secondary); } dd { margin: 4px 0 0; font-weight: 600; }
button { border: 1px solid var(--color-border); background: var(--color-surface-elevated); color: var(--color-text-secondary); border-radius: var(--radius-md); padding: 8px 12px; cursor: pointer; }
button:hover:not(:disabled) { border-color: var(--color-brand); } button:disabled { opacity: .5; cursor: default; }
.error, .warning { color: var(--color-accent-orange); } .error { padding: 12px; border: 1px solid var(--color-accent-orange-border); border-radius: var(--radius-md); background: var(--color-accent-orange-bg); }
.coverage, .meaning-card { font-size: 13px; } .meaning { font-size: 16px; } .empty { padding: 24px 0; color: var(--color-text-tertiary); }
.pagination { display: flex; justify-content: space-between; align-items: center; gap: 8px; font-size: 12px; }
</style>
