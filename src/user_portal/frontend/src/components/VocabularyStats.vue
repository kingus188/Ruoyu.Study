<template>
  <section class="statistics" aria-label="我的词汇统计" :aria-busy="overviewLoading || errorProneLoading">
    <EmptyState v-if="!studentId" icon="chart" title="请登录并选择学生后查看统计" />
    <template v-else>
      <p class="sr-only" role="status">{{ statusText }}</p>
      <p v-if="overviewError" class="ip-alert" role="alert">{{ overviewError }} <button aria-label="重试概览" @click="loadOverview">重试</button></p>

      <section v-if="overview" class="panel overview" :class="{ stale: overviewLoading }" aria-labelledby="stats-size">
        <div class="overview-main">
          <div class="size">
            <h2 id="stats-size">词汇量</h2>
            <p class="figure"><strong>{{ number(overview.vocabularySize) }}</strong> 个已掌握的词</p>
          </div>
          <div v-if="started" class="stages">
            <div class="stage-bar" aria-hidden="true"><i v-for="stage in stageList.filter(stage => stage.count > 0)" :key="stage.key" :class="stage.key" :style="{ flexGrow: stage.count }"></i></div>
            <dl><div v-for="stage in stageList" :key="stage.key" :class="stage.key"><dt>{{ stage.label }}</dt><dd>{{ number(stage.count) }}</dd></div></dl>
          </div>
          <p v-else class="hint">学完第一组单词后，这里会显示每个词记到了哪一步。</p>
        </div>
        <div class="due" :class="{ 'has-due': overview.dueReviews > 0 }">
          <h3>{{ overview.dueReviews > 0 ? '该复习了' : started ? '复习都跟上了' : '还没有要复习的词' }}</h3>
          <p v-if="overview.dueReviews > 0" class="figure"><strong>{{ number(overview.dueReviews) }}</strong> 条释义已到复习时间</p>
          <p v-else class="hint">{{ started ? '目前没有到期的复习，记得每天来看看。' : '学过的词会按记忆规律安排复习。' }}</p>
          <button v-if="overview.dueReviews > 0 || !started" type="button" class="primary" @click="emit('learn')">去今日学习
            <svg viewBox="0 0 24 24" aria-hidden="true"><path d="M5 12h13M13 6.5l5.5 5.5-5.5 5.5"/></svg></button>
        </div>
        <footer>
          <p v-if="overview.plan"><b>当前计划</b><span v-if="overview.plan.bookId">每组 {{ overview.plan.dailyNewWords }} 词</span><span v-if="overview.plan.bookId">范围共 {{ number(overview.plan.totalWords) }} 词</span><span v-if="overview.plan.bookId">{{ overview.stages.new > 0 ? `还有 ${number(overview.stages.new)} 个新词没学` : '新词已学完' }}</span><span v-if="!overview.plan.bookId">未设置词书</span></p>
          <p v-else>没有进行中的计划，学过的词仍会保留在这里。</p>
          <button type="button" class="refresh" :class="{ busy: overviewLoading || errorProneLoading }" :disabled="overviewLoading || errorProneLoading" @click="reload"><svg viewBox="0 0 24 24" aria-hidden="true"><path d="M20 11a8 8 0 1 0-2.3 5.7M20 4v7h-7"/></svg>刷新</button>
        </footer>
      </section>
      <div v-else-if="overviewLoading" class="panel overview skeleton" aria-hidden="true">
        <div class="overview-main"><i class="bone bone--line"></i><i class="bone bone--figure"></i><i class="bone bone--bar"></i></div>
        <div class="due"><i class="bone bone--line"></i><i class="bone bone--figure"></i></div>
      </div>

      <section class="mistakes" aria-labelledby="stats-errors">
        <header ref="listHead">
          <h2 id="stats-errors">易错词</h2>
          <p v-if="errorProne">近 {{ errorProne.thresholds.windowDays }} 天 · {{ number(errorProne.total) }} 条释义</p>
        </header>
        <p v-if="errorProneError" class="ip-alert" role="alert">{{ errorProneError }} <button aria-label="重试易错词" @click="loadPage()">重试</button></p>
        <template v-if="errorProne">
          <p v-if="errorProne.historyInsufficient" class="history-note" role="note"><svg viewBox="0 0 24 24" aria-hidden="true"><circle cx="12" cy="12" r="9"/><path d="M12 11v5M12 8h.01"/></svg>历史数据不足，可能还有易错词没有列出来。</p>
          <EmptyState v-if="!errorProne.items.length" compact icon="check" :class="{ stale: errorProneLoading }"
            :title="errorProne.page > 1 ? '当前页没有易错词' : `近 ${errorProne.thresholds.windowDays} 天没有易错词`"
            :description="errorProne.page > 1 ? undefined : '经常答错或反复忘记的词会出现在这里。'" />
          <div v-else class="mistakes-body" :class="{ stale: errorProneLoading }">
            <!-- Where the errors are: each question type is also the filter for the list below it. -->
            <div v-if="types.length" class="types" :class="{ 'is-four': types.length > 3 }" role="group" :aria-label="paged ? '本页易错词在各题型的错误率，点一下只看这类' : '易错词在各题型的错误率，点一下只看这类'" :style="{ '--n': types.length }">
              <button v-for="type in types" :key="type.id" type="button" class="type" :class="{ 'is-worst': type.id === worst }" :aria-pressed="activeType?.id === type.id" @click="pick(type.id)">
                <span class="type-name">{{ type.label }}</span>
                <em v-if="type.id === worst" class="type-flag ip-tag" data-tone="red">最容易错</em>
                <span class="type-hint">{{ type.hint }}</span>
                <span class="type-rate"><span class="sr-only">错误率</span><strong>{{ Math.round(type.rate * 100) }}<small>%</small></strong></span>
                <span class="type-bar" aria-hidden="true"><i :style="{ width: type.rate * 100 + '%' }"></i></span>
                <span class="type-count">{{ type.attempts }} 次错 {{ type.errors }} 次</span>
              </button>
            </div>
            <div class="list-bar">
              <p role="status"><template v-if="activeType"><b>{{ activeType.label }}</b>答错过的 {{ rows.length }} 条，错得多的在前</template><template v-else-if="types.length">点上面的题型，只看这类题答错的词</template></p>
              <button v-if="activeType" type="button" class="link" @click="picked = null">看全部</button>
            </div>
            <div class="panel words" :style="{ '--cols': columns.length }">
              <div class="words-head" aria-hidden="true">
                <span>单词</span><span class="cells"><span v-for="column in columns" :key="column.id" :class="{ on: activeType?.id === column.id }">{{ column.label }}</span></span>
                <span class="total">合计</span><span class="when">最近作答</span>
              </div>
              <details v-for="item in rows.slice(0, limit)" :key="JSON.stringify([errorProne.page, item.wordKey, item.meaningKey])" class="word">
                <summary>
                  <span class="word-text">
                    <b lang="en">{{ item.word }}</b><span class="meaning">{{ item.meaning }}</span>
                    <span v-if="item.reasons.includes('recorded-forgetting') || item.snapshotIncomplete" class="tags"><span v-if="item.reasons.includes('recorded-forgetting')" class="ip-tag" data-tone="blue">反复忘记</span><span v-if="item.snapshotIncomplete" class="ip-tag">释义不完整</span></span>
                  </span>
                  <span class="cells"><span v-for="column in columns" :key="column.id" class="cell" :class="heat(item, column.id)"><span class="sr-only">{{ cellText(item, column) }}</span><span aria-hidden="true"><template v-if="countsOf(item, column.id).attempts"><b>{{ countsOf(item, column.id).errors }}</b>/{{ countsOf(item, column.id).attempts }}</template><template v-else>–</template></span></span></span>
                  <span class="total"><template v-if="item.attemptCount">错 <b>{{ item.errorCount }}</b>/{{ item.attemptCount }}</template><template v-else>暂无作答</template></span>
                  <span class="when">{{ vocabularyDay(item.lastAnsweredAt) || '–' }}</span>
                  <svg class="chevron" viewBox="0 0 24 24" aria-hidden="true"><path d="m6 9 6 6 6-6"/></svg>
                </summary>
                <div class="record">
                  <div class="record-types">
                    <h4>各题型作答</h4>
                    <div v-for="{ label, counts } in directions(item)" :key="label" class="record-type" role="group" :aria-label="`${label}：作答 ${counts.attempts} 次，错误 ${counts.errors} 次，正确率 ${vocabularyPercent(counts.correctRate)}`">
                      <span>{{ label }}</span>
                      <span class="split" aria-hidden="true"><i v-if="counts.errors" class="wrong" :style="{ flexGrow: counts.errors }"></i><i v-if="counts.attempts > counts.errors" class="right" :style="{ flexGrow: counts.attempts - counts.errors }"></i></span>
                      <span class="split-text">{{ counts.attempts ? counts.errors ? `${counts.attempts} 次错 ${counts.errors} 次` : `${counts.attempts} 次全对` : '暂无作答' }}</span>
                    </div>
                  </div>
                  <dl class="facts">
                    <div><dt>入选原因</dt><dd>{{ item.reasons.map(reason => reason === 'high-error-rate' ? '经常答错' : '反复忘记').join('、') || '–' }}</dd></div>
                    <div><dt>错误率</dt><dd>{{ vocabularyPercent(item.errorRate) }}<template v-if="item.attemptCount">（{{ item.attemptCount }} 次错 {{ item.errorCount }} 次）</template></dd></div>
                    <div><dt>复习时忘记</dt><dd>{{ item.forgetCount === null ? `已记录 ${item.recordedForgetCount} 次，总次数未知` : `${item.forgetCount} 次` }}</dd></div>
                    <div><dt>最近作答</dt><dd>{{ item.lastAnsweredAt ? vocabularyTime(item.lastAnsweredAt) : '暂无作答' }}</dd></div>
                    <div><dt>记录起点</dt><dd>作答：{{ vocabularyTime(item.answerCoverageStart) }}<br>记忆状态：{{ vocabularyTime(item.stateCoverageStart) }}</dd></div>
                    <div v-if="item.historyInsufficient"><dt>说明</dt><dd>历史数据不足，这个词早期的记忆记录有缺失。</dd></div>
                    <div v-if="item.snapshotIncomplete"><dt>释义</dt><dd>没有完整保存，这里显示的是记录里留下的文字。</dd></div>
                  </dl>
                </div>
              </details>
              <button v-if="rows.length > limit" type="button" class="more" @click="showMore">再看 {{ Math.min(STEP, rows.length - limit) }} 条<span>已显示 {{ limit }} / {{ rows.length }}</span></button>
            </div>
          </div>
          <nav v-if="paged" class="pagination" aria-label="易错词分页">
            <button type="button" :disabled="errorProneLoading || errorProne.page <= 1" @click="goPage(errorProne.page - 1)">上一页</button>
            <span>第 <b>{{ errorProne.page }}</b> / {{ errorProne.size > 0 ? Math.max(1, Math.ceil(errorProne.total / errorProne.size)) : errorProne.page }} 页</span>
            <button type="button" :disabled="errorProneLoading || errorProne.page * errorProne.size >= errorProne.total" @click="goPage(errorProne.page + 1)">下一页</button>
          </nav>
        </template>
        <div v-else-if="errorProneLoading" class="mistakes-body skeleton" aria-hidden="true">
          <div class="types" style="--n: 3"><div v-for="n in 3" :key="n" class="type"><i class="bone bone--line"></i><i class="bone bone--figure"></i></div></div>
          <div class="panel words"><div v-for="n in 5" :key="n" class="word-bone"><span><i class="bone bone--word"></i><i class="bone bone--line"></i></span><i v-for="m in 3" :key="m" class="bone bone--cell"></i></div></div>
        </div>
      </section>

      <!-- One place for what the figures mean and how far back the records go. -->
      <details v-if="overview || errorProne" class="about">
        <summary class="ip-disclosure">这些数据怎么算</summary>
        <dl>
          <div><dt>词汇量</dt><dd>在这里学过并已掌握的词数，不是对真实词汇量的估算。新词只算当前计划范围，其他阶段来自全部学习历史，所以加起来不等于计划总词数。</dd></div>
          <div><dt>到期复习</dt><dd>按释义计数：一个词有两个释义到期，就算两条。每天的任务会分批安排。</dd></div>
          <template v-if="errorProne">
            <div><dt>易错词</dt><dd>近 {{ errorProne.thresholds.windowDays }} 天作答至少 {{ errorProne.thresholds.minimumAttempts }} 次且错误率达到 {{ vocabularyPercent(errorProne.thresholds.errorRateThreshold) }}，或者复习时忘记至少 {{ errorProne.thresholds.minimumForgetCount }} 次。掌握后自动移出。</dd></div>
            <div><dt>统计时间</dt><dd>{{ vocabularyTime(errorProne.windowStart) }} 至 {{ vocabularyTime(errorProne.windowEnd) }}</dd></div>
            <div><dt>记录起点</dt><dd>作答：{{ vocabularyTime(errorProne.answerCoverageStart) }}；记忆状态：{{ vocabularyTime(errorProne.stateCoverageStart) }}<template v-if="errorProne.unknownStateLogCount">。有 {{ number(errorProne.unknownStateLogCount) }} 条记忆记录不完整，没有计入</template>。</dd></div>
          </template>
        </dl>
      </details>
    </template>
  </section>
</template>
<script setup lang="ts">
import EmptyState from '@shared/components/data/EmptyState.vue'
import { computed, nextTick, ref, watch } from 'vue'
import { useVocabularyStats } from '../composables/useVocabularyStats'
import { vocabularyDay, vocabularyErrorCounts as countsOf, vocabularyErrorsIn, vocabularyErrorTypes, vocabularyPercent, vocabularyTime } from '../types/vocabularyStats'
import type { VocabularyErrorProneItem, VocabularyErrorType, VocabularyOverview } from '../types/vocabularyStats'

/** 去今日学习: the parent shows the daily study page, where due reviews are arranged. */
const emit = defineEmits<{ learn: [] }>()
const { studentId, overview, errorProne, overviewLoading, errorProneLoading, overviewError, errorProneError, reload, loadOverview, loadPage } = useVocabularyStats()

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
const number = (value: number) => value.toLocaleString('zh-CN')

// New words belong to the plan, not to the learning history, so they stay out of the bar.
const STAGES: { key: keyof VocabularyOverview['stages']; label: string }[] = [
  { key: 'mastered', label: '掌握' }, { key: 'familiar', label: '熟悉' }, { key: 'learning', label: '学习中' },
]
const stageList = computed(() => overview.value ? STAGES.map(stage => ({ ...stage, count: overview.value!.stages[stage.key] })) : [])
const started = computed(() => stageList.value.some(stage => stage.count > 0) || !!overview.value?.vocabularySize)
const statusText = computed(() => overviewLoading.value && !overview.value ? '正在读取概览…' : errorProneLoading.value ? '正在读取易错词…' : '')

const types = computed(() => vocabularyErrorTypes(errorProne.value?.items ?? []))
/** The type with the highest error share: only among types with enough answers to compare, and only when one stands out. */
const worst = computed(() => {
  const [first, second] = types.value.filter(type => type.attempts >= 5).sort((a, b) => b.rate - a.rate)
  return first && second && first.rate > second.rate ? first.id : null
})
const picked = ref<VocabularyErrorType | null>(null)
const activeType = computed(() => types.value.find(type => type.id === picked.value) ?? null)
const rows = computed(() => {
  const items = errorProne.value?.items ?? []
  return activeType.value ? vocabularyErrorsIn(items, activeType.value.id) : items
})
const CORE = [{ id: 'english', label: '英→中' }, { id: 'chinese', label: '中→英' }, { id: 'spelling', label: '填字母' }] as const
const columns = computed<readonly { id: VocabularyErrorType; label: string }[]>(() => activeType.value?.id === 'forms' ? [activeType.value] : CORE)
const cellText = (item: VocabularyErrorProneItem, column: { id: VocabularyErrorType; label: string }) => {
  const { attempts, errors } = countsOf(item, column.id)
  return attempts ? `${column.label} ${attempts} 次错 ${errors} 次，` : `${column.label} 暂无作答，`
}
const heat = (item: VocabularyErrorProneItem, type: VocabularyErrorType) => {
  const { attempts, errors } = countsOf(item, type)
  return !attempts ? 'is-none' : !errors ? 'is-good' : errors / attempts < 0.5 ? 'is-some' : 'is-bad'
}

const STEP = 20
const limit = ref(STEP)
const pick = (type: VocabularyErrorType) => { picked.value = picked.value === type ? null : type }
watch(picked, () => { limit.value = STEP })
watch(() => errorProne.value?.page, page => { limit.value = STEP; if (!page) picked.value = null })
const listHead = ref<HTMLElement | null>(null)
/** The button may leave with the last rows, so focus moves on to the first row it added. */
async function showMore() {
  const first = limit.value
  limit.value += STEP
  await nextTick()
  listHead.value?.parentElement?.querySelectorAll<HTMLElement>('.word > summary')[first]?.focus({ preventScroll: true })
}

const paged = computed(() => !!errorProne.value && (errorProne.value.page > 1 || (errorProne.value.size > 0 && errorProne.value.total > errorProne.value.size)))
/** After a page turn, bring the list back into view when its heading has scrolled above the viewport. */
async function goPage(page: number) {
  await loadPage(page)
  const head = listHead.value
  if (!head || errorProne.value?.page !== page || head.getBoundingClientRect().top >= 0) return
  head.scrollIntoView({ block: 'start', behavior: window.matchMedia('(prefers-reduced-motion: reduce)').matches ? 'auto' : 'smooth' })
}
</script>
<style scoped>
/* Positioned, so the screen-reader texts far down the list stay inside the page's own scroll area. */
.statistics { --bad-ink: color-mix(in srgb, var(--color-accent-red) 84%, var(--color-text-primary)); --some-ink: color-mix(in srgb, var(--color-accent-yellow) 74%, var(--color-text-primary)); position: relative; width: 100%; display: flex; flex-direction: column; gap: 28px; color: var(--color-text-primary); container-type: inline-size; }
h2, h3, h4, p, dl, dd { margin: 0; }
h2 { font: 600 19px/1.4 var(--font-display); }
p { line-height: 1.6; overflow-wrap: anywhere; }
b { font-weight: 600; }
svg { flex: none; width: 16px; height: 16px; fill: none; stroke: currentColor; stroke-width: 1.8; stroke-linecap: round; stroke-linejoin: round; }
.sr-only { position: absolute; width: 1px; height: 1px; margin: -1px; overflow: hidden; clip-path: inset(50%); white-space: nowrap; }
.sr-only:empty { display: none; }
.panel { border: 1px solid var(--color-border); border-radius: var(--radius-xl); background: var(--color-surface-elevated); box-shadow: var(--shadow-rest); }
.stale { opacity: .6; transition: opacity .2s var(--ease-out-quart); }
.hint { max-width: 34em; font-size: 13.5px; color: var(--color-text-secondary); }
.figure { font-size: 14px; color: var(--color-text-secondary); }
.figure strong { margin-inline-end: 4px; font: 600 48px/1.1 var(--font-display); font-variant-numeric: lining-nums tabular-nums; color: var(--color-text-primary); }

button { display: inline-flex; align-items: center; justify-content: center; gap: 8px; min-height: 40px; padding: 8px 16px; border: 1px solid var(--color-border); border-radius: var(--radius-md); background: var(--color-surface-elevated); color: var(--color-text-secondary); font: inherit; font-size: 14px; cursor: pointer; transition: border-color .2s var(--ease-out-quart), color .2s var(--ease-out-quart), background-color .2s var(--ease-out-quart); }
button:disabled { opacity: .5; cursor: default; }
:is(button, summary):focus-visible { outline: 2px solid var(--color-brand); outline-offset: 2px; }
.primary { min-height: 44px; padding-inline: 20px; border-color: transparent; background: var(--color-brand); color: var(--color-on-brand); font-weight: 600; }

/* Overview: what has been learned, beside what to do next. */
.overview { display: grid; overflow: hidden; }
.overview-main { display: grid; align-content: space-between; gap: 20px; min-width: 0; padding: 22px 24px 24px; }
.size .figure strong { color: var(--color-brand); }
.stages { display: grid; gap: 12px; }
.stage-bar { display: flex; gap: 3px; height: 12px; overflow: hidden; border-radius: var(--radius-full); }
.stage-bar i { flex-basis: 0; min-width: 4px; background: var(--stage); }
.mastered { --stage: var(--color-brand); }
.familiar { --stage: color-mix(in srgb, var(--color-brand) 52%, var(--color-surface-elevated)); }
.learning { --stage: color-mix(in srgb, var(--color-brand) 24%, var(--color-surface-elevated)); }
.stages dl { display: flex; flex-wrap: wrap; gap: 6px 28px; }
.stages dl > div { display: flex; align-items: baseline; gap: 7px; font-size: 13px; }
.stages dl > div::before { content: ''; align-self: center; width: 9px; height: 9px; border-radius: 3px; background: var(--stage); }
.stages dt { color: var(--color-text-secondary); }
.stages dd { font-size: 15px; font-weight: 600; font-variant-numeric: tabular-nums; }
.due { display: grid; align-content: center; justify-items: start; gap: 6px; padding: 20px 24px; border-top: 1px solid var(--color-border-subtle); background: color-mix(in srgb, var(--color-text-primary) 2.5%, transparent); }
.due.has-due { background: var(--color-accent-yellow-bg); border-color: var(--color-accent-yellow-border); }
.due h3 { font: 600 16px/1.5 var(--font-display); }
.due.has-due h3 { color: var(--some-ink); }
.due .primary { margin-top: 10px; }
.overview footer { display: flex; align-items: center; justify-content: space-between; gap: 12px; padding: 6px 12px 6px 24px; border-top: 1px solid var(--color-border-subtle); }
.overview footer p { display: flex; flex-wrap: wrap; gap: 0 6px; padding-block: 6px; font-size: 13px; color: var(--color-text-secondary); font-variant-numeric: tabular-nums; }
.overview footer b { margin-inline-end: 6px; color: var(--color-text-primary); }
.overview footer span:not(:last-child)::after { content: '·'; margin-inline-start: 6px; color: var(--color-text-muted); }
.refresh { flex: none; gap: 6px; padding-inline: 12px; border-color: transparent; background: none; font-size: 13px; }
.refresh svg { width: 14px; height: 14px; }
.refresh.busy svg { animation: stats-spin .9s linear infinite; }

/* Error-prone meanings. */
.mistakes, .mistakes-body { display: grid; grid-template-columns: minmax(0, 1fr); gap: 14px; }
.mistakes > header { display: flex; align-items: baseline; gap: 12px; scroll-margin-top: 24px; }
.mistakes > header p { font-size: 13px; color: var(--color-text-secondary); font-variant-numeric: tabular-nums; }
.history-note { display: flex; align-items: flex-start; gap: 8px; font-size: 13px; color: var(--color-text-secondary); }
.history-note svg { margin-top: 2px; color: var(--color-text-secondary); }
.types { display: grid; grid-template-columns: repeat(var(--n), minmax(0, 1fr)); gap: 10px; }
.type { display: grid; grid-template-columns: auto minmax(0, 1fr) auto; grid-template-areas: 'name flag rate' 'hint hint rate' 'bar bar bar' 'count count count'; justify-items: stretch; align-items: center; gap: 0 10px; min-width: 0; padding: 14px 16px 12px; border-radius: var(--radius-lg); text-align: start; }
.type-name { grid-area: name; font-size: 15px; font-weight: 600; color: var(--color-text-primary); }
.type-flag { grid-area: flag; justify-self: start; }
.type-hint { grid-area: hint; font-size: 12.5px; color: var(--color-text-secondary); }
.type-rate { grid-area: rate; }
.type-rate strong { font: 600 28px/1 var(--font-display); font-variant-numeric: lining-nums tabular-nums; color: var(--color-text-primary); }
.is-worst .type-rate strong { color: var(--bad-ink); }
.type-rate small { margin-inline-start: 1px; font-size: 14px; }
.type-bar { grid-area: bar; height: 6px; margin-top: 12px; overflow: hidden; border-radius: var(--radius-full); background: color-mix(in srgb, var(--color-text-primary) 8%, transparent); }
.type-bar i { display: block; height: 100%; border-radius: inherit; background: var(--color-accent-red); }
.type-count { grid-area: count; margin-top: 7px; font-size: 12.5px; color: var(--color-text-secondary); font-variant-numeric: tabular-nums; }
.type[aria-pressed='true'] { border-color: var(--color-brand); background: color-mix(in srgb, var(--color-brand) 7%, var(--color-surface-elevated)); box-shadow: inset 0 0 0 .5px var(--color-brand); }
.list-bar { display: flex; align-items: center; justify-content: space-between; gap: 12px; min-height: 32px; font-size: 13px; color: var(--color-text-secondary); }
.list-bar b { margin-inline-end: 4px; color: var(--color-text-primary); }
.link { min-height: 32px; margin-block: -4px; padding: 4px 10px; border-color: transparent; background: none; color: var(--color-brand); font-size: 13px; font-weight: 600; }

/* One line per meaning; the coloured cells show in which type it goes wrong. */
.words { --cell: 48px; --row: minmax(0, 1fr) auto 14px; overflow: hidden; overflow: clip; }
.words-head, .word > summary { display: grid; grid-template-columns: var(--row); align-items: center; gap: 0 12px; padding: 0 16px; }
.words-head { position: sticky; top: calc(-1 * var(--portal-pad-top, 0px)); z-index: 1; min-height: 36px; border-bottom: 1px solid var(--color-border-subtle); background: color-mix(in srgb, var(--color-text-primary) 3%, var(--color-surface-elevated)); font-size: 12px; color: var(--color-text-secondary); }
.words-head .on { color: var(--color-brand); font-weight: 600; }
.cells { display: grid; grid-template-columns: repeat(var(--cols), var(--cell)); gap: 4px; text-align: center; white-space: nowrap; }
.total, .when { display: none; }
.word + .word { border-top: 1px solid var(--color-border-subtle); }
.word > summary { min-height: 64px; padding-block: 10px; list-style: none; cursor: pointer; -webkit-tap-highlight-color: transparent; transition: background-color .2s var(--ease-out-quart); }
.word > summary::-webkit-details-marker { display: none; }
.word > summary:focus-visible { outline-offset: -3px; border-radius: var(--radius-md); }
.word-text { display: grid; justify-items: start; gap: 1px; min-width: 0; }
.word-text > b { max-width: 100%; font: 600 18px/1.35 var(--font-display); overflow-wrap: anywhere; }
.meaning { font-size: 13px; line-height: 1.5; color: var(--color-text-secondary); overflow-wrap: anywhere; }
.tags { display: flex; flex-wrap: wrap; gap: 4px; margin-top: 3px; }
.cell { display: grid; place-items: center; min-height: 34px; border-radius: var(--radius-sm); font-size: 12.5px; font-variant-numeric: tabular-nums; color: var(--color-text-secondary); }
.cell b { font-size: 14px; }
.is-bad { background: var(--color-accent-red-bg); color: var(--bad-ink); }
.is-some { background: var(--color-accent-yellow-bg); color: var(--some-ink); }
.is-good { color: var(--color-text-secondary); }
.chevron { width: 14px; height: 14px; color: var(--color-text-muted); transition: transform .25s var(--ease-out-quart); }
details[open] > summary > .chevron { transform: rotate(180deg); }

.record { display: grid; gap: 18px; padding: 4px 16px 18px; animation: stats-in .25s var(--ease-out-quart); }
.record h4 { margin-bottom: 8px; font-size: 13px; font-weight: 600; }
.record-type { display: grid; grid-template-columns: 56px minmax(0, 1fr) 92px; align-items: center; gap: 10px; min-height: 26px; font-size: 13px; color: var(--color-text-secondary); }
.split { display: flex; gap: 2px; height: 8px; overflow: hidden; border-radius: var(--radius-full); background: color-mix(in srgb, var(--color-text-primary) 7%, transparent); }
.split i { flex-basis: 0; }
.wrong { background: var(--color-accent-red); } .right { background: color-mix(in srgb, var(--color-brand) 45%, var(--color-surface-elevated)); }
.split-text { font-size: 12.5px; text-align: end; font-variant-numeric: tabular-nums; white-space: nowrap; }
.facts { display: grid; align-content: start; gap: 6px; font-size: 13px; line-height: 1.6; }
.facts > div, .about dl > div { display: grid; grid-template-columns: 76px minmax(0, 1fr); gap: 12px; }
.facts dt, .about dt { color: var(--color-text-secondary); }
.facts dd { color: var(--color-text-primary); }

.more { width: 100%; min-height: 52px; border: 0; border-top: 1px solid var(--color-border-subtle); border-radius: 0; background: none; color: var(--color-brand); font-weight: 600; }
.more span { font-size: 12.5px; font-weight: 400; color: var(--color-text-secondary); font-variant-numeric: tabular-nums; }
.more:focus-visible { outline-offset: -3px; }
.pagination { display: flex; align-items: center; justify-content: center; gap: 16px; font-size: 13px; color: var(--color-text-secondary); font-variant-numeric: tabular-nums; }
.pagination b { color: var(--color-text-primary); }

.about { font-size: 13px; line-height: 1.65; color: var(--color-text-secondary); }
.about dl { display: grid; gap: 8px; max-width: 760px; padding-top: 4px; animation: stats-in .25s var(--ease-out-quart); }

@media (hover: hover) {
  button:not(:disabled, .primary):hover { border-color: var(--color-border-hover); color: var(--color-text-primary); }
  .primary:hover { background: var(--color-brand-light); }
  :is(.refresh, .link):not(:disabled):hover { border-color: transparent; background: color-mix(in srgb, var(--color-text-primary) 5%, transparent); }
  .more:hover { background: color-mix(in srgb, var(--color-brand) 4%, transparent); }
  .word > summary:hover { background: color-mix(in srgb, var(--color-brand) 3.5%, transparent); }
}

@container (min-width: 700px) {
  .overview { grid-template-columns: minmax(0, 1fr) minmax(250px, 300px); }
  .due { border-top: 0; border-inline-start: 1px solid var(--color-border-subtle); }
  .overview footer { grid-column: 1 / -1; }
  .words { --cell: 68px; --row: minmax(0, 1fr) auto 76px 76px 14px; }
  .words-head, .word > summary { gap: 0 20px; padding-inline: 24px; }
  .word > summary { min-height: 60px; }
  .total, .when { display: block; font-size: 13px; font-variant-numeric: tabular-nums; white-space: nowrap; color: var(--color-text-secondary); }
  .words-head :is(.total, .when) { font-size: 12px; color: inherit; }
  .record { grid-template-columns: minmax(0, 1fr) minmax(0, 1fr); gap: 40px; padding: 6px 24px 24px; }
}
@container (min-width: 960px) {
  .word-text { grid-template-columns: 168px auto minmax(0, 1fr); align-items: baseline; gap: 0 12px; }
  .word-text .tags { margin-top: 0; }
}
@container (max-width: 900px) {
  /* No room for the flag beside the name: it takes the hint's line. */
  .is-four .type { grid-template-columns: minmax(0, 1fr) auto; grid-template-areas: 'name rate' 'hint rate' 'bar bar' 'count count'; }
  .is-four .type-flag { grid-area: hint; }
  .is-four .is-worst .type-hint { display: none; }
  .is-four .type { gap: 0 6px; padding-inline: 14px; }
  .type-hint { font-size: 12px; }
}
@container (max-width: 560px) {
  .overview-main, .due { padding-inline: 18px; }
  .overview footer { padding-inline: 18px 6px; }
  .figure strong { font-size: 42px; }
  .due .primary { width: 100%; }
  .due { justify-items: stretch; }
  .types { gap: 8px; }
  .types.is-four { --n: 2 !important; }
  .type { padding: 12px 12px 10px; border-radius: var(--radius-md); }
  .type-rate strong { font-size: 26px; }
  .type-bar { margin-top: 8px; }
  .type-count { margin-top: 5px; font-size: 12px; }
  /* Three in a row leave no room beside the name, so each tile stacks. */
  .types:not(.is-four) .type { grid-template-columns: minmax(0, 1fr); grid-template-areas: 'name' 'rate' 'bar' 'count' 'flag'; align-content: start; }
  .types:not(.is-four) .type-hint { display: none; }
  .types:not(.is-four) .type-flag { margin-top: 6px; }
}
@container (max-width: 330px) {
  .words { --cell: 38px; --row: minmax(0, 1fr) auto; }
  .words-head, .word > summary { gap: 0 8px; padding-inline: 12px; }
  .word > summary > .chevron { display: none; }
  .word-text > b { font-size: 17px; }
}

/* First-load shapes keep the layout steady until data arrives. */
.bone { display: block; border-radius: var(--radius-sm); background: color-mix(in srgb, var(--color-text-primary) 7%, transparent); animation: stats-breathe 1.4s ease-in-out infinite alternate; }
.bone--line { width: 72px; max-width: 70%; height: 12px; } .bone--figure { width: 120px; max-width: 80%; height: 38px; margin-top: 8px; } .bone--bar { height: 12px; border-radius: var(--radius-full); }
.skeleton .type { display: block; border: 1px solid var(--color-border-subtle); }
.word-bone { display: flex; align-items: center; gap: 8px; min-height: 64px; padding: 0 16px; }
.word-bone + .word-bone { border-top: 1px solid var(--color-border-subtle); }
.word-bone > span { flex: 1; display: grid; gap: 8px; }
.bone--word { width: 104px; height: 18px; } .bone--cell { width: 44px; height: 32px; }

@keyframes stats-in { from { opacity: 0; transform: translateY(-4px); } }
@keyframes stats-spin { to { transform: rotate(1turn); } }
@keyframes stats-breathe { to { opacity: .5; } }
@media (prefers-reduced-motion: reduce) {
  .record, .about dl, .bone, .refresh.busy svg { animation: none; }
  .stale, .chevron, button, .word > summary { transition: none; }
}
</style>
