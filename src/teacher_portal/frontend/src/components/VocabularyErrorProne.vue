<template>
  <section class="vocabulary-error-prone" aria-label="学生易错词">
    <h3>易错词义</h3>
    <div v-if="error" class="read-error" role="alert">
      {{ error }}<span v-if="snapshot"> · 未刷新，以下为第 {{ snapshot.page }} 页上次成功读取的数据</span>
      <button type="button" :disabled="loading" @click="load()">重试易错词</button>
    </div>
    <p v-if="loading" role="status">正在读取易错词…</p>
    <template v-if="snapshot">
      <p>观察窗口：{{ snapshot.windowStart }} 至 {{ snapshot.windowEnd }}</p>
      <p>服务端阈值：近 {{ snapshot.thresholds.windowDays }} 天，至少 {{ snapshot.thresholds.minimumAttempts }} 次作答且错误率 ≥ {{ percent(snapshot.thresholds.errorRateThreshold) }}，或已记录真实遗忘 ≥ {{ snapshot.thresholds.minimumForgetCount }} 次。</p>
      <div class="coverage">
        <p v-if="snapshot.historyInsufficient" class="history-warning">全局历史数据不足：缺失记录可能漏掉其他易错词。</p>
        <p>全局状态覆盖起点：{{ snapshot.stateCoverageStart ?? '无可验证起点' }}<br>全局作答覆盖起点：{{ snapshot.answerCoverageStart ?? '无可验证起点' }}</p>
        <p>已知状态日志 {{ snapshot.knownStateLogCount }} · 未知状态日志 {{ snapshot.unknownStateLogCount }}</p>
      </div>
      <p v-if="snapshot.items.length === 0">本页暂无易错词义</p>
      <article v-for="item in snapshot.items" :key="JSON.stringify([item.wordKey, item.meaningKey])" class="meaning-card">
        <h4>{{ item.word }}</h4><p>{{ item.meaning }}</p>
        <p v-if="item.snapshotIncomplete" class="history-warning">词义快照不完整，使用词键／词义键回退显示。</p>
        <p>判定依据：{{ item.reasons.map(reason => reason === 'high-error-rate' ? '高错误率' : '已记录真实遗忘').join('、') }}</p>
        <p>作答 {{ item.attemptCount }} 次 · 错误 {{ item.errorCount }} 次 · 错误率 {{ percent(item.errorRate) }}</p>
        <p>英 → 中：{{ item.englishToChinese.attempts }} 次作答，{{ item.englishToChinese.errors }} 次错误，正确率 {{ percent(item.englishToChinese.correctRate) }}<br>中 → 英：{{ item.chineseToEnglish.attempts }} 次作答，{{ item.chineseToEnglish.errors }} 次错误，正确率 {{ percent(item.chineseToEnglish.correctRate) }}</p>
        <p>最近作答：{{ item.lastAnsweredAt ?? '暂无作答' }}<br>已记录真实遗忘：{{ item.recordedForgetCount }} 次 · 完整遗忘总数：{{ item.forgetCount === null ? '未知' : `${item.forgetCount} 次` }}</p>
        <p v-if="item.historyInsufficient" class="history-warning">本词义历史数据不足</p>
        <p>本词义状态覆盖起点：{{ item.stateCoverageStart ?? '无可验证起点' }}<br>本词义作答覆盖起点：{{ item.answerCoverageStart ?? '无可验证起点' }}</p>
        <p>已知状态日志 {{ item.knownStateLogCount }} · 未知状态日志 {{ item.unknownStateLogCount }}</p>
      </article>
      <nav class="pagination" aria-label="易错词分页">
        <button type="button" :disabled="loading || snapshot.page <= 1" @click="load(snapshot.page - 1)">上一页易错词</button>
        <span>第 {{ snapshot.page }} 页 · 共 {{ snapshot.total }} 个词义</span>
        <button type="button" :disabled="loading || snapshot.page * snapshot.size >= snapshot.total" @click="load(snapshot.page + 1)">下一页易错词</button>
      </nav>
      <p>请求快照：{{ snapshot.requestNow }}；全局覆盖来自服务端全集，独立于本页。</p>
      <button type="button" :disabled="loading" @click="load()">刷新易错词</button>
    </template>
  </section>
</template>
<script setup lang="ts">
import { useVocabularyErrorProne } from '@/composables/useVocabularyErrorProne'
const { snapshot, error, loading, load } = useVocabularyErrorProne()
const percent = (value: number | null) => value === null ? '暂无作答' : `${(value * 100).toFixed(1)}%`
</script>
<style scoped>
.vocabulary-error-prone { border-top: 1px solid var(--color-border); margin-top: 18px; padding-top: 8px; }
h3 { font-size: 14px; } h4 { margin: 0; font-size: 15px; overflow-wrap: anywhere; }
p { font-size: 12px; line-height: 1.7; color: var(--color-text-secondary); overflow-wrap: anywhere; }
.meaning-card { margin-top: 12px; padding: 12px; border: 1px solid var(--color-border); border-radius: var(--radius-md); background: var(--color-surface); }
.history-warning { color: var(--color-accent-orange); }
.read-error { padding: 10px; color: var(--color-accent-orange); background: var(--color-accent-orange-bg); border-radius: var(--radius-sm); font-size: 13px; }
button { padding: 7px 10px; color: var(--color-text-secondary); background: var(--color-surface); border: 1px solid var(--color-border); border-radius: var(--radius-sm); cursor: pointer; }
button:hover { background: var(--color-surface-subtle); } button:disabled { opacity: .6; cursor: default; }
.pagination { display: flex; flex-wrap: wrap; align-items: center; gap: 8px; margin: 14px 0; font-size: 12px; }
</style>
