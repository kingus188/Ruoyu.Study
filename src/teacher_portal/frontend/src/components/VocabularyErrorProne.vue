<template>
  <section class="vocabulary-error-prone" aria-label="学生易错词">
    <div ref="head" class="section-head">
      <h3>易错词义</h3>
      <span v-if="snapshot" class="section-count">近 {{ snapshot.thresholds.windowDays }} 天 · 共 {{ snapshot.total }} 个</span>
      <button type="button" class="section-link" :class="{ busy: loading }" :disabled="loading" @click="load()">
        <svg class="refresh-icon" width="13" height="13" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.8" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true"><path d="M21 12a9 9 0 1 1-2.64-6.36"/><polyline points="21 3 21 9 15 9"/></svg>
        刷新
      </button>
    </div>
    <p class="sr-only" role="status">{{ statusText }}</p>
    <p v-if="error" class="ip-alert" role="alert">
      <span>{{ error }}<template v-if="snapshot"> · 未刷新，以下为第 {{ snapshot.page }} 页上次成功读取的数据</template></span>
      <button type="button" :disabled="loading" @click="load()">重试易错词</button>
    </p>
    <template v-if="snapshot">
      <p v-if="snapshot.historyInsufficient" class="history-warning" role="note">全局历史数据不足：缺失记录可能漏掉其他易错词。</p>
      <details class="basis">
        <summary>
          <svg width="14" height="14" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.8" stroke-linecap="round" aria-hidden="true"><circle cx="12" cy="12" r="9"/><path d="M12 11v5"/><path d="M12 7.5h.01"/></svg>
          <span>判定依据与数据覆盖</span>
          <svg class="chevron" width="14" height="14" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true"><path d="m6 9 6 6 6-6"/></svg>
        </summary>
        <dl class="basis-body">
          <div><dt>观察窗口</dt><dd>{{ momentLabel(snapshot.windowStart) }} 至 {{ momentLabel(snapshot.windowEnd) }}</dd></div>
          <div><dt>入选条件</dt><dd>近 {{ snapshot.thresholds.windowDays }} 天，至少 {{ snapshot.thresholds.minimumAttempts }} 次作答且错误率 ≥ {{ percent(snapshot.thresholds.errorRateThreshold) }}，或已记录真实遗忘 ≥ {{ snapshot.thresholds.minimumForgetCount }} 次。</dd></div>
          <div><dt>全局覆盖</dt><dd>状态覆盖起点：{{ snapshot.stateCoverageStart ? momentLabel(snapshot.stateCoverageStart) : '无可验证起点' }}<br>作答覆盖起点：{{ snapshot.answerCoverageStart ? momentLabel(snapshot.answerCoverageStart) : '无可验证起点' }}</dd></div>
          <div><dt>状态日志</dt><dd>已知 {{ snapshot.knownStateLogCount }} · 未知 {{ snapshot.unknownStateLogCount }}</dd></div>
          <div><dt>请求快照</dt><dd>{{ momentLabel(snapshot.requestNow) }}；全局覆盖来自服务端全集，独立于本页。</dd></div>
        </dl>
      </details>
      <p v-if="snapshot.items.length === 0" class="empty-note" :class="{ stale: loading }">
        <svg width="22" height="22" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.6" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true"><path d="M20 6 9 17l-5-5"/></svg>
        {{ snapshot.total === 0 && snapshot.page === 1 ? `近 ${snapshot.thresholds.windowDays} 天没有易错词义` : '本页暂无易错词义' }}
      </p>
      <div v-else class="meaning-list" :class="{ stale: loading }">
        <article v-for="(item, index) in snapshot.items" :key="JSON.stringify([snapshot.page, item.wordKey, item.meaningKey])" class="meaning-card" :style="{ '--i': index }">
          <div class="meaning-word">
            <h4 lang="en">{{ item.word }}</h4>
            <p class="meaning">{{ item.meaning }}</p>
            <p v-if="item.snapshotIncomplete" class="history-warning">词义快照不完整，使用词键／词义键回退显示。</p>
            <div class="reason-tags">
              <span v-for="reason in item.reasons" :key="reason" :class="reason">{{ reason === 'high-error-rate' ? '高错误率' : '已记录真实遗忘' }}</span>
              <span v-if="item.historyInsufficient" class="warning">历史数据不足</span>
            </div>
          </div>
          <div class="meaning-rate" :class="{ 'has-rate': item.errorRate !== null }" :style="item.errorRate === null ? undefined : { '--rate': item.errorRate }">
            <span class="ring" aria-hidden="true">{{ item.errorRate === null ? '—' : percent(item.errorRate) }}</span>
            <span class="sr-only">错误率 {{ percent(item.errorRate) }}，</span>
            <b>{{ item.attemptCount ? `错 ${item.errorCount}/${item.attemptCount}` : `遗忘 ${item.recordedForgetCount} 次` }}</b>
          </div>
          <div class="directions">
            <p class="directions-label sr-only">各题型正确率</p>
            <div v-for="direction in directionsOf(item)" :key="direction.label" class="direction" :class="tone(direction.value.correctRate)"><span>{{ direction.label }}</span><b>{{ direction.value.correctRate === null ? '—' : percent(direction.value.correctRate) }}</b><div class="rate-track" :aria-label="`${direction.label}正确率 ${percent(direction.value.correctRate)}`"><span v-if="direction.value.correctRate !== null" :style="{ width: `${direction.value.correctRate * 100}%` }"></span></div></div>
          </div>
          <details class="more">
            <summary>详细记录<svg class="chevron" width="12" height="12" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2.2" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true"><path d="m6 9 6 6 6-6"/></svg></summary>
            <div class="more-body">
              <div class="more-group">
                <p class="more-title">作答</p>
                <p>作答 {{ item.attemptCount }} 次 · 错误 {{ item.errorCount }} 次 · 错误率 {{ percent(item.errorRate) }}</p>
                <p v-for="direction in directionsOf(item)" :key="direction.label">{{ direction.label }}：{{ direction.value.attempts }} 次作答，{{ direction.value.errors }} 次错误，正确率 {{ percent(direction.value.correctRate) }}</p>
                <p>最近作答：{{ item.lastAnsweredAt ? momentLabel(item.lastAnsweredAt) : '暂无作答' }}</p>
              </div>
              <div class="more-group">
                <p class="more-title">遗忘与覆盖</p>
                <p>已记录真实遗忘：{{ item.recordedForgetCount }} 次</p>
                <p>完整遗忘总数：{{ item.forgetCount === null ? '未知' : `${item.forgetCount} 次` }}</p>
                <p v-if="item.historyInsufficient" class="history-warning">本词义历史数据不足</p>
                <p>本词义状态覆盖起点：{{ item.stateCoverageStart ? momentLabel(item.stateCoverageStart) : '无可验证起点' }}</p>
                <p>本词义作答覆盖起点：{{ item.answerCoverageStart ? momentLabel(item.answerCoverageStart) : '无可验证起点' }}</p>
                <p>已知状态日志 {{ item.knownStateLogCount }} · 未知状态日志 {{ item.unknownStateLogCount }}</p>
              </div>
            </div>
          </details>
        </article>
      </div>
      <nav v-if="pageCount > 1 || snapshot.page > 1" class="pagination" aria-label="易错词分页">
        <button type="button" class="prev" aria-label="上一页易错词" :disabled="loading || snapshot.page <= 1" @click="goPage(snapshot.page - 1)">上一页</button>
        <span>第 <b>{{ snapshot.page }}</b> / {{ Math.max(pageCount, snapshot.page) }} 页 · 共 {{ snapshot.total }} 个词义</span>
        <button type="button" class="next" aria-label="下一页易错词" :disabled="loading || snapshot.page * snapshot.size >= snapshot.total" @click="goPage(snapshot.page + 1)">下一页</button>
      </nav>
    </template>
    <div v-else-if="loading" class="meaning-list skeleton" aria-hidden="true">
      <div v-for="n in 3" :key="n" class="meaning-card">
        <div class="meaning-word"><i class="bone bone--word"></i><i class="bone bone--line"></i></div>
        <div class="meaning-rate"><i class="bone bone--ring"></i></div>
        <div class="directions"><i v-for="m in 3" :key="m" class="bone bone--cell"></i></div>
      </div>
    </div>
  </section>
</template>
<script setup lang="ts">
import { computed, nextTick, ref, watch } from 'vue'
import { momentLabel } from '@shared/utils/dateTime'
import { useVocabularyErrorProne } from '@/composables/useVocabularyErrorProne'
import type { VocabularyErrorProneItem } from '@/types/vocabularyErrorProne'
const props = defineProps<{ studentId?: string }>()
const { snapshot, error, loading, load } = useVocabularyErrorProne(() => props.studentId)
const emit = defineEmits<{ total: [total: number] }>()
watch(snapshot, value => { if (value) emit('total', value.total) })
const head = ref<HTMLElement | null>(null)
const pageCount = computed(() => {
  const value = snapshot.value
  return value && value.size > 0 ? Math.max(1, Math.ceil(value.total / value.size)) : value?.page ?? 1
})
const statusText = computed(() => loading.value ? '正在读取易错词…' : '')
/** A new page starts from its first meaning: bring the heading back into view (it sits under the sticky tabs). */
const goPage = async (page: number) => {
  await load(page)
  // Only the page that was asked for scrolls: a dropped read (newer request, student switch) leaves the drawer alone.
  if (snapshot.value?.page !== page && !error.value) return
  await nextTick()
  const reduce = typeof window !== 'undefined' && window.matchMedia?.('(prefers-reduced-motion: reduce)').matches
  head.value?.scrollIntoView({ block: 'start', behavior: reduce ? 'auto' : 'smooth' })
}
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
.vocabulary-error-prone { container-type: inline-size; display: flex; flex-direction: column; gap: 12px; margin-top: 8px; }
.sr-only { position: absolute; width: 1px; height: 1px; overflow: hidden; clip: rect(0 0 0 0); white-space: nowrap; }
p { margin: 0; font-size: 12px; line-height: 1.7; color: var(--color-text-secondary); overflow-wrap: anywhere; }
.stale { opacity: .55; transition: opacity .2s var(--ease-out-quart); }

/* Heading: title, window and total, refresh at the line end.
   scroll-margin keeps it clear of the sticky status tabs in VocabularyLearningStatus.vue (about 74px tall): change both together. */
.section-head { display: flex; align-items: baseline; gap: 10px; scroll-margin-top: 84px; }
h3 { margin: 0; font-family: var(--font-display); font-size: 20px; font-weight: 600; letter-spacing: 0.03em; }
.section-count { font-size: 12px; color: var(--color-text-muted); font-variant-numeric: tabular-nums; }
.section-link { margin-left: auto; display: inline-flex; align-items: center; gap: 5px; padding: 4px 2px; border: 0; background: transparent; color: var(--color-brand); font: inherit; font-size: 12.5px; font-weight: 600; cursor: pointer; }
.section-link:disabled { opacity: .6; cursor: default; }
.section-link.busy .refresh-icon { animation: spin .9s linear infinite; }
@media (hover: hover) { .section-link:hover:not(:disabled) { text-decoration: underline; text-underline-offset: 3px; } }

.history-warning { color: var(--color-accent-orange); }
p.history-warning[role="note"] { display: flex; align-items: center; gap: 8px; padding: 8px 12px; border-radius: var(--radius-md); background: var(--color-accent-orange-bg); }
p.history-warning[role="note"]::before { content: '!'; flex: none; display: grid; place-items: center; width: 16px; height: 16px; border-radius: 50%; background: var(--color-accent-orange); color: var(--color-surface-elevated); font-size: 11px; font-weight: 700; line-height: 1; }

/* Basis: a quiet disclosure; its body is a label/value list. */
.basis { border: 1px solid var(--color-border-subtle, var(--color-border)); border-radius: var(--radius-md); background: color-mix(in srgb, var(--color-text-primary) 2.5%, transparent); }
.basis > summary { display: flex; align-items: center; gap: 8px; min-height: 38px; padding: 0 12px; color: var(--color-text-tertiary); font-size: 12.5px; cursor: pointer; list-style: none; -webkit-tap-highlight-color: transparent; }
.basis > summary::-webkit-details-marker, .more > summary::-webkit-details-marker { display: none; }
.basis > summary .chevron { margin-left: auto; }
.basis > summary:focus-visible, .more > summary:focus-visible { outline: 2px solid var(--color-brand); outline-offset: 2px; border-radius: var(--radius-sm); }
.chevron { flex: none; color: var(--color-text-muted); transition: transform .2s var(--ease-out-quart); }
details[open] > summary .chevron { transform: rotate(180deg); }
.basis-body { display: flex; flex-direction: column; gap: 8px; margin: 0; padding: 2px 12px 12px 34px; }
.basis-body > div { display: grid; grid-template-columns: 64px minmax(0, 1fr); gap: 12px; }
.basis-body dt { font-size: 11.5px; line-height: 1.75; color: var(--color-text-muted); }
.basis-body dd { margin: 0; font-size: 12px; line-height: 1.75; color: var(--color-text-secondary); overflow-wrap: anywhere; font-variant-numeric: tabular-nums; }

.empty-note { display: flex; flex-direction: column; align-items: center; gap: 8px; padding: 28px 12px; border: 1px dashed var(--color-border); border-radius: var(--radius-lg); text-align: center; font-size: 13px; color: var(--color-text-tertiary); }
.empty-note svg { color: var(--color-accent-green); }

/* One panel, a row per meaning: word, error rate and per-direction bars, then the record on demand. */
.meaning-list { display: flex; flex-direction: column; border: 1px solid var(--color-border); border-radius: var(--radius-lg); background: var(--color-surface-elevated); box-shadow: var(--shadow-rest); overflow: hidden; }
.meaning-card {
  position: relative; display: grid; grid-template-columns: minmax(0, 1fr) auto; grid-template-areas: 'word rate' 'dirs dirs' 'more more';
  gap: 12px 16px; padding: 14px 16px;
  animation: row-in .45s var(--ease-out-quart) both; animation-delay: calc(min(var(--i, 0), 10) * 30ms);
}
.meaning-card + .meaning-card { border-top: 1px solid var(--color-border-subtle, var(--color-border)); }
@media (hover: hover) { .meaning-list:not(.skeleton) .meaning-card:hover { background: color-mix(in srgb, var(--color-brand) 3%, transparent); } }

.meaning-word { grid-area: word; min-width: 0; display: flex; flex-direction: column; gap: 1px; }
h4 { margin: 0; font-family: var(--font-display); font-size: 19px; font-weight: 600; line-height: 1.25; color: var(--color-text-primary); overflow-wrap: anywhere; }
.meaning { font-size: 13px; line-height: 1.5; color: var(--color-text-secondary); }
.reason-tags { display: flex; flex-wrap: wrap; gap: 5px; margin-top: 6px; }
.reason-tags:empty { display: none; }
.reason-tags span { display: inline-flex; align-items: center; gap: 5px; padding: 0 8px; border-radius: var(--radius-full); background: var(--color-accent-red-bg); color: var(--color-accent-red); font-size: 11px; font-weight: 500; line-height: 20px; }
.reason-tags span::before { content: ''; width: 5px; height: 5px; border-radius: 50%; background: currentColor; }
.reason-tags span.recorded-forgetting { background: var(--color-accent-blue-bg); color: var(--color-accent-blue); }
.reason-tags span.warning { background: var(--color-accent-orange-bg); color: var(--color-accent-orange); }

/* Error rate: the rate inside a ring filled to it, the wrong/attempted count below. */
.meaning-rate { grid-area: rate; align-self: start; display: flex; flex-direction: column; align-items: center; gap: 4px; min-width: 56px; }
.meaning-rate b { font-size: 12px; font-weight: 600; line-height: 1.3; color: var(--color-accent-red); white-space: nowrap; font-variant-numeric: tabular-nums; }
.meaning-rate:not(.has-rate) b { color: var(--color-text-tertiary); font-weight: 500; }
.ring { display: grid; place-items: center; width: 48px; height: 48px; border-radius: 50%; font-size: 12px; font-weight: 700; letter-spacing: -.02em; color: var(--color-text-muted); font-variant-numeric: tabular-nums;
  background: radial-gradient(closest-side, var(--color-surface-elevated) 74%, transparent 76%), color-mix(in srgb, var(--color-text-primary) 8%, transparent); }
.has-rate .ring { color: var(--color-accent-red); background: radial-gradient(closest-side, var(--color-surface-elevated) 74%, transparent 76%), conic-gradient(var(--color-accent-red) calc(var(--rate) * 360deg), var(--color-accent-red-bg) 0); animation: ring-in .7s var(--ease-out-quart) both; animation-delay: calc(min(var(--i, 0), 10) * 30ms + 100ms); }

/* Direction cells: label and rate over a thin bar; wrap when a meaning has linked directions. */
.directions { grid-area: dirs; min-width: 0; display: grid; grid-template-columns: repeat(3, minmax(0, 1fr)); gap: 10px 14px; padding: 10px 12px; border-radius: var(--radius-md); background: color-mix(in srgb, var(--color-text-primary) 3%, transparent); }
.direction { display: grid; grid-template-columns: minmax(0, 1fr) auto; align-items: baseline; gap: 5px 6px; min-width: 0; font-size: 11.5px; color: var(--color-text-tertiary); }
.direction > span { white-space: nowrap; overflow: hidden; text-overflow: ellipsis; }
.direction b { font-size: 12px; font-weight: 600; color: var(--color-text-primary); white-space: nowrap; font-variant-numeric: tabular-nums; }
.rate-track { grid-column: 1 / -1; height: 5px; overflow: hidden; border-radius: var(--radius-full); background: color-mix(in srgb, var(--color-text-primary) 8%, transparent); }
.rate-track span { display: block; height: 100%; border-radius: inherit; background: var(--tone); transform-origin: left center; animation: grow .7s var(--ease-out-quart) both; animation-delay: calc(min(var(--i, 0), 10) * 30ms + 120ms); }
.tone-high { --tone: var(--color-accent-green); } .tone-mid { --tone: var(--gold); } .tone-low { --tone: var(--seal); }
.tone-low b { color: var(--seal); }
.tone-none b { color: var(--color-text-muted); font-weight: 400; }

/* Record: a small link that opens two groups of facts. */
.more { grid-area: more; margin-top: -4px; }
.more > summary { display: inline-flex; align-items: center; gap: 4px; padding: 2px 0; color: var(--color-text-tertiary); font-size: 12px; cursor: pointer; list-style: none; -webkit-tap-highlight-color: transparent; }
@media (hover: hover) { .more > summary:hover { color: var(--color-brand); } }
.more-body { display: grid; grid-template-columns: minmax(0, 1fr); gap: 10px; margin-top: 8px; padding: 10px 12px; border-left: 2px solid var(--color-border); }
.more-title { margin-bottom: 2px; font-size: 11px; font-weight: 600; letter-spacing: .06em; color: var(--color-text-muted); }
.more-body p:not(.more-title) { font-variant-numeric: tabular-nums; }
details[open] > .more-body, details[open] > .basis-body { animation: reveal .25s var(--ease-out-quart) both; }

/* Pagination: page of pages between the two buttons. */
.pagination { display: grid; grid-template-columns: 1fr auto 1fr; align-items: center; gap: 8px; font-size: 12px; color: var(--color-text-tertiary); font-variant-numeric: tabular-nums; }
.pagination b { font-weight: 600; color: var(--color-text-primary); }
.pagination button { display: inline-flex; align-items: center; gap: 6px; padding: 7px 14px; border: 1px solid var(--color-border); border-radius: var(--radius-full); background: var(--color-surface-elevated); color: var(--color-text-secondary); font: inherit; font-size: 12.5px; cursor: pointer; }
.pagination button:disabled { opacity: .45; cursor: default; }
@media (hover: hover) { .pagination button:hover:not(:disabled) { border-color: var(--color-border-hover); color: var(--color-brand); } }
.pagination .prev { justify-self: start; } .pagination .next { justify-self: end; }
.pagination .prev::before, .pagination .next::after { content: ''; width: 6px; height: 6px; border-right: 1.5px solid currentColor; border-bottom: 1.5px solid currentColor; }
.pagination .prev::before { transform: rotate(135deg); } .pagination .next::after { transform: rotate(-45deg); }

/* First read: skeleton rows in the list's shape. */
.bone { display: block; border-radius: var(--radius-sm); background: color-mix(in srgb, var(--color-text-primary) 7%, transparent) linear-gradient(100deg, transparent 30%, color-mix(in srgb, var(--paper-high) 70%, transparent) 50%, transparent 70%) no-repeat; background-size: 200% 100%; animation: shimmer 1.4s linear infinite; }
.bone--word { width: 42%; height: 20px; margin-bottom: 8px; } .bone--line { width: 30%; height: 10px; }
.bone--ring { width: 48px; height: 48px; border-radius: 50%; }
.bone--cell { height: 22px; }
.skeleton .meaning-card { animation: none; }

/* Wide drawers: word, bars and rate share one line; the record spans below. */
@container (min-width: 560px) {
  .meaning-card { grid-template-columns: minmax(130px, 1fr) minmax(0, 1.9fr) auto; grid-template-areas: 'word dirs rate' 'more more more'; gap: 6px 22px; padding: 16px 18px; }
  .directions { align-self: center; padding: 0; background: none; }
  .meaning-rate { align-self: center; }
  .more { margin-top: 0; }
  .more-body { grid-template-columns: repeat(2, minmax(0, 1fr)); gap: 10px 24px; }
}
@container (max-width: 360px) {
  .meaning-card { padding: 14px; }
  .directions { gap: 10px 8px; padding: 10px; }
  .basis-body { padding-left: 12px; }
  .basis-body > div { grid-template-columns: minmax(0, 1fr); gap: 0; }
  .pagination { grid-template-columns: auto 1fr auto; text-align: center; }
  .pagination button { padding: 7px 11px; }
}

@keyframes row-in { from { opacity: 0; transform: translateY(6px); } }
@keyframes grow { from { transform: scaleX(0); } }
@keyframes ring-in { from { opacity: 0; transform: scale(.85); } }
@keyframes reveal { from { opacity: 0; transform: translateY(-4px); } }
@keyframes shimmer { from { background-position: 150% 0; } to { background-position: -50% 0; } }
@keyframes spin { to { transform: rotate(360deg); } }
@media (prefers-reduced-motion: reduce) {
  .meaning-card, .rate-track span, .has-rate .ring, details[open] > .more-body, details[open] > .basis-body, .bone, .section-link.busy .refresh-icon { animation: none; }
  .stale, .chevron { transition: none; }
}
</style>
