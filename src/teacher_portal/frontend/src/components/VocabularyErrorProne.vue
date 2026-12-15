<template>
  <section class="vocabulary-error-prone" aria-label="学生易错词">
    <div class="section-head">
      <h3>易错词义</h3>
      <span v-if="snapshot" class="section-count">近 {{ snapshot.thresholds.windowDays }} 天 · 共 {{ snapshot.total }} 个</span>
      <button type="button" class="section-link" :disabled="loading" @click="load()">
        <svg width="12" height="12" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.8" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true"><path d="M21 12a9 9 0 1 1-2.64-6.36"/><polyline points="21 3 21 9 15 9"/></svg>
        刷新
      </button>
    </div>
    <p v-if="error" class="ip-alert" role="alert">
      <span>{{ error }}<template v-if="snapshot"> · 未刷新，以下为第 {{ snapshot.page }} 页上次成功读取的数据</template></span>
      <button type="button" :disabled="loading" @click="load()">重试易错词</button>
    </p>
    <p v-if="loading" class="hint" role="status">正在读取易错词…</p>
    <template v-if="snapshot">
      <p v-if="snapshot.historyInsufficient" class="history-warning">全局历史数据不足：缺失记录可能漏掉其他易错词。</p>
      <details class="fold"><summary>判定依据与数据覆盖</summary>
        <p>观察窗口：{{ momentLabel(snapshot.windowStart) }} 至 {{ momentLabel(snapshot.windowEnd) }}</p>
        <p>服务端阈值：近 {{ snapshot.thresholds.windowDays }} 天，至少 {{ snapshot.thresholds.minimumAttempts }} 次作答且错误率 ≥ {{ percent(snapshot.thresholds.errorRateThreshold) }}，或已记录真实遗忘 ≥ {{ snapshot.thresholds.minimumForgetCount }} 次。</p>
        <p>全局状态覆盖起点：{{ snapshot.stateCoverageStart ? momentLabel(snapshot.stateCoverageStart) : '无可验证起点' }}<br>全局作答覆盖起点：{{ snapshot.answerCoverageStart ? momentLabel(snapshot.answerCoverageStart) : '无可验证起点' }}</p>
        <p>已知状态日志 {{ snapshot.knownStateLogCount }} · 未知状态日志 {{ snapshot.unknownStateLogCount }}</p>
        <p>请求快照：{{ momentLabel(snapshot.requestNow) }}；全局覆盖来自服务端全集，独立于本页。</p>
      </details>
      <p v-if="snapshot.items.length === 0" class="empty-note">本页暂无易错词义</p>
      <article v-for="item in snapshot.items" :key="JSON.stringify([item.wordKey, item.meaningKey])" class="meaning-card">
        <div class="meaning-head">
          <div class="meaning-word"><h4 lang="en">{{ item.word }}</h4><p>{{ item.meaning }}</p></div>
          <div class="meaning-rate"><b>错 {{ item.errorCount }} / {{ item.attemptCount }}</b><small>错误率 {{ percent(item.errorRate) }}</small></div>
        </div>
        <p v-if="item.snapshotIncomplete" class="history-warning">词义快照不完整，使用词键／词义键回退显示。</p>
        <div class="directions">
          <p class="directions-label">各题型正确率</p>
          <div v-for="direction in directionsOf(item)" :key="direction.label" class="direction" :class="tone(direction.value.correctRate)">
            <span>{{ direction.label }}</span>
            <div class="rate-track" :aria-label="`${direction.label}正确率 ${percent(direction.value.correctRate)}`"><span v-if="direction.value.correctRate !== null" :style="{ width: `${direction.value.correctRate * 100}%` }"></span></div>
            <b>{{ percent(direction.value.correctRate) }}</b>
          </div>
        </div>
        <div class="reason-tags"><span v-for="reason in item.reasons" :key="reason">{{ reason === 'high-error-rate' ? '高错误率' : '已记录真实遗忘' }}</span></div>
        <details class="fold"><summary>详细记录</summary>
          <p>作答 {{ item.attemptCount }} 次 · 错误 {{ item.errorCount }} 次 · 错误率 {{ percent(item.errorRate) }}</p>
          <p v-for="direction in directionsOf(item)" :key="direction.label">{{ direction.label }}：{{ direction.value.attempts }} 次作答，{{ direction.value.errors }} 次错误，正确率 {{ percent(direction.value.correctRate) }}</p>
          <p>最近作答：{{ item.lastAnsweredAt ? momentLabel(item.lastAnsweredAt) : '暂无作答' }}<br>已记录真实遗忘：{{ item.recordedForgetCount }} 次 · 完整遗忘总数：{{ item.forgetCount === null ? '未知' : `${item.forgetCount} 次` }}</p>
          <p v-if="item.historyInsufficient" class="history-warning">本词义历史数据不足</p>
          <p>本词义状态覆盖起点：{{ item.stateCoverageStart ? momentLabel(item.stateCoverageStart) : '无可验证起点' }}<br>本词义作答覆盖起点：{{ item.answerCoverageStart ? momentLabel(item.answerCoverageStart) : '无可验证起点' }}</p>
          <p>已知状态日志 {{ item.knownStateLogCount }} · 未知状态日志 {{ item.unknownStateLogCount }}</p>
        </details>
      </article>
      <nav class="pagination" aria-label="易错词分页">
        <span>第 {{ snapshot.page }} 页 · 共 {{ snapshot.total }} 个词义</span>
        <button type="button" aria-label="上一页易错词" :disabled="loading || snapshot.page <= 1" @click="load(snapshot.page - 1)">上一页</button>
        <button type="button" aria-label="下一页易错词" :disabled="loading || snapshot.page * snapshot.size >= snapshot.total" @click="load(snapshot.page + 1)">下一页</button>
      </nav>
    </template>
  </section>
</template>
<script setup lang="ts">
import { watch } from 'vue'
import { momentLabel } from '@shared/utils/dateTime'
import { useVocabularyErrorProne } from '@/composables/useVocabularyErrorProne'
import type { VocabularyErrorProneItem } from '@/types/vocabularyErrorProne'
const props = defineProps<{ studentId?: string }>()
const { snapshot, error, loading, load } = useVocabularyErrorProne(() => props.studentId)
const emit = defineEmits<{ total: [total: number] }>()
watch(snapshot, value => { if (value) emit('total', value.total) })
/** Whole percentages drop the trailing .0 so they read like the student portal (50%, 37.5%). */
const percent = (value: number | null) => value === null ? '暂无作答'
  : new Intl.NumberFormat('zh-CN', { style: 'percent', maximumFractionDigits: 1 }).format(value)
/** Correct-rate tone for the bar, as in the student statistics: below 50% low, below 80% mid, otherwise high. */
const tone = (rate: number | null) => rate === null ? 'tone-none' : rate < 0.5 ? 'tone-low' : rate < 0.8 ? 'tone-mid' : 'tone-high'
const directionsOf = (item: VocabularyErrorProneItem) => [
  { label: '英 → 中', value: item.englishToChinese },
  { label: '中 → 英', value: item.chineseToEnglish },
  { label: '填字母', value: item.fillLetters },
  ...(item.partOfSpeechChoice ? [{ label: '词性选择', value: item.partOfSpeechChoice }] : []),
  ...(item.formChoice?.attempts ? [{ label: '变形选择', value: item.formChoice }] : []),
  ...(item.relationChoice?.attempts ? [{ label: '关系辨认', value: item.relationChoice }] : []),
  ...(item.formFill?.attempts ? [{ label: '变形拼写', value: item.formFill }] : []),
]
</script>
<style scoped>
.vocabulary-error-prone { display: flex; flex-direction: column; gap: 10px; margin-top: 8px; }
.section-head { display: flex; align-items: baseline; gap: 10px; }
h3 { margin: 0; font-family: var(--font-display); font-size: 20px; font-weight: 600; letter-spacing: 0.03em; }
.section-count { font-size: 12px; color: var(--color-text-muted); }
.section-link { margin-left: auto; display: inline-flex; align-items: center; gap: 4px; padding: 0; border: 0; background: transparent; color: var(--color-brand); font-size: 12.5px; font-weight: 600; }
.section-link:hover { background: transparent; text-decoration: underline; }
p { margin: 0; font-size: 12px; line-height: 1.7; color: var(--color-text-secondary); overflow-wrap: anywhere; }
.hint, .empty-note { color: var(--color-text-tertiary); }
.empty-note { padding: 18px 0; text-align: center; }
.meaning-card { padding: 14px 16px; border: 1px solid var(--color-border); border-radius: var(--radius-lg); background: var(--color-surface-elevated); box-shadow: var(--shadow-rest); }
.meaning-head { display: flex; align-items: flex-start; gap: 12px; }
.meaning-word { flex: 1; min-width: 0; }
h4 { margin: 0; font-family: var(--font-display); font-size: 19px; font-weight: 600; line-height: 1.25; overflow-wrap: anywhere; }
.meaning-word p { margin-top: 2px; color: var(--color-text-tertiary); }
.meaning-rate { flex: none; text-align: right; }
.meaning-rate b { display: block; font-family: var(--font-mono); font-size: 13px; font-weight: 500; color: var(--seal); }
.meaning-rate small { display: block; margin-top: 2px; font-size: 10.5px; color: var(--color-text-muted); }
.directions { display: flex; flex-direction: column; gap: 6px; margin-top: 12px; }
.direction { display: grid; grid-template-columns: 52px minmax(0, 1fr) 58px; align-items: center; gap: 8px; font-size: 11.5px; color: var(--color-text-tertiary); }
.direction b { font-family: var(--font-mono); font-size: 11px; font-weight: 400; text-align: right; }
.rate-track { height: 5px; overflow: hidden; border-radius: var(--radius-full); background: var(--color-surface-subtle); }
.directions-label { font-size: 11px; line-height: 1.4; letter-spacing: .06em; color: var(--color-text-muted); }
.rate-track span { display: block; height: 100%; border-radius: inherit; background: var(--tone); }
.tone-high { --tone: var(--color-accent-green); } .tone-mid { --tone: var(--gold); } .tone-low { --tone: var(--seal); }
.tone-low b { color: var(--seal); }
.reason-tags { display: flex; flex-wrap: wrap; gap: 5px; margin-top: 10px; }
.reason-tags span { padding: 2px 7px; border-radius: 4px; background: var(--color-accent-red-bg); color: var(--seal); font-size: 11px; }
.fold { padding: 10px 12px; border: 1px solid var(--color-border); border-radius: var(--radius-sm); background: color-mix(in srgb, var(--color-surface-subtle) 60%, transparent); }
.meaning-card .fold { margin-top: 10px; }
.fold[open] summary { margin-bottom: 6px; }
summary { cursor: pointer; color: var(--color-text-secondary); font-size: 12px; }
.history-warning { color: var(--color-accent-orange); }
button { padding: 6px 12px; color: var(--color-text-secondary); background: var(--color-surface-elevated); border: 1px solid var(--color-border); border-radius: var(--radius-sm); font: inherit; font-size: 12px; cursor: pointer; }
button:hover { background: var(--color-surface-subtle); } button:disabled { opacity: .5; cursor: default; }
.pagination { display: flex; flex-wrap: wrap; align-items: center; gap: 8px; font-size: 12px; color: var(--color-text-tertiary); }
.pagination span { margin-right: auto; }
</style>
