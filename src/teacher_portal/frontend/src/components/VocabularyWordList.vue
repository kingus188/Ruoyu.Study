<template>
  <section class="word-list" :aria-label="view === 'mastered' ? '已掌握的单词' : '待复习的单词'">
    <label class="word-search">
      <svg width="16" height="16" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true"><circle cx="11" cy="11" r="7"/><path d="m20 20-3.5-3.5"/></svg>
      <span class="sr-only">搜索单词</span>
      <input
        v-model="query"
        type="search"
        placeholder="搜索单词"
        :maxlength="WORD_SEARCH_MAX"
        enterkeyhint="search"
        autocapitalize="none"
        autocomplete="off"
        autocorrect="off"
        spellcheck="false"
        @keydown.enter.prevent="reload()"
      >
      <button v-if="query" type="button" class="word-search-clear" aria-label="清空搜索" @click="query = ''">
        <svg width="14" height="14" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2.2" stroke-linecap="round" aria-hidden="true"><path d="M6 6l12 12M18 6 6 18"/></svg>
      </button>
    </label>

    <p v-if="total !== null" class="word-summary" role="status">
      <template v-if="appliedQuery">包含“{{ appliedQuery }}”的有 {{ total }} {{ unit }}</template>
      <template v-else>共 {{ total }} {{ unit }}<span v-if="view === 'due'">，最早到期的排在前面</span><span v-else>，最近复习的排在前面</span></template>
    </p>

    <div v-if="error" class="word-error" role="alert">
      <span>{{ error }}</span>
      <button type="button" :disabled="loading" @click="retry()">重试</button>
    </div>

    <ul v-if="items.length" class="word-items">
      <li v-for="item in items" :key="itemKey(item)" class="word-item">
        <details>
          <summary>
            <span class="word-main">
              <span class="word-text" lang="en">{{ item.word }}</span>
              <span v-for="meaning in item.meanings" :key="meaning.meaningKey" class="word-meaning" :class="{ 'is-muted': view === 'mastered' && meaning.stage !== 'mastered', 'is-missing': meaning.snapshotIncomplete }">
                {{ meaning.snapshotIncomplete ? '释义未记录' : meaning.meaning }}
                <em v-if="view === 'due' || meaning.stage !== 'mastered'" class="stage-tag" :class="`stage-tag--${meaning.stage}`">{{ STAGE_LABELS[meaning.stage] }}</em>
              </span>
            </span>
            <span class="word-side">
              <b v-if="view === 'due'" :class="{ 'is-late': overdueDays(item.meanings[0]!) > 0 }">{{ dueLabel(item.meanings[0]!) }}</b>
              <b v-else>复习 {{ item.meanings[0]!.reps }} 次</b>
              <svg class="word-chevron" width="14" height="14" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true"><path d="m6 9 6 6 6-6"/></svg>
            </span>
          </summary>
          <div class="word-details">
            <div v-for="meaning in item.meanings" :key="meaning.meaningKey" class="word-facts">
              <p v-if="item.meanings.length > 1" class="word-facts-title">{{ meaning.snapshotIncomplete ? '释义未记录' : meaning.meaning }}</p>
              <dl>
              <div><dt>阶段</dt><dd>{{ STAGE_LABELS[meaning.stage] }}</dd></div>
              <div><dt>首次学习</dt><dd>{{ formatDay(meaning.firstLearnedAt) }}</dd></div>
              <div><dt>最近复习</dt><dd>{{ formatDay(meaning.lastReviewedAt) }}</dd></div>
              <div v-if="meaning.latestLinkedQuestionType"><dt>最近题型</dt><dd>{{ linkedQuestionLabels[meaning.latestLinkedQuestionType] }}</dd></div>
              <div><dt>下次复习</dt><dd>{{ formatDay(meaning.dueAt) }}</dd></div>
              <div><dt>复习次数</dt><dd>{{ meaning.reps }} 次</dd></div>
              <div><dt>遗忘次数</dt><dd>{{ meaning.lapses }} 次</dd></div>
              </dl>
            </div>
          </div>
        </details>
      </li>
    </ul>

    <p v-else-if="loading" class="word-hint" role="status">正在读取…</p>
    <p v-else-if="total === 0" class="word-empty">
      <template v-if="appliedQuery">没有包含“{{ appliedQuery }}”的单词</template>
      <template v-else-if="view === 'mastered'">还没有已掌握的单词</template>
      <template v-else>现在没有待复习的单词</template>
    </p>

    <div v-if="items.length && total !== null" class="word-more">
      <span>已显示 {{ items.length }} / {{ total }}</span>
      <button v-if="hasMore" type="button" :disabled="loading" :aria-busy="loading" @click="loadMore()">{{ loading ? '正在读取…' : '加载更多' }}</button>
    </div>
  </section>
</template>

<script setup lang="ts">
import { computed, watch } from 'vue'
import { useVocabularyWords, WORD_SEARCH_MAX } from '@/composables/useVocabularyWords'
import type { VocabularyStage, VocabularyWordCounts, VocabularyWordItem, VocabularyWordMeaning, VocabularyWordView } from '@/types/vocabularyWords'

const props = defineProps<{ studentId: string; view: VocabularyWordView }>()
const emit = defineEmits<{ counts: [counts: VocabularyWordCounts] }>()

const { items, total, counts, requestNow, appliedQuery, query, loading, error, hasMore, reload, loadMore, retry } =
  useVocabularyWords(() => props.studentId, () => props.view)
watch(counts, value => { if (value) emit('counts', value) })

const STAGE_LABELS: Record<VocabularyStage, string> = { learning: '学习中', familiar: '熟悉', mastered: '已掌握' }
const unit = computed(() => props.view === 'mastered' ? '个词' : '个词义待复习')
const itemKey = (item: VocabularyWordItem) => `${item.wordKey}\u0000${props.view === 'due' ? item.meanings[0]?.meaningKey ?? '' : ''}`
const linkedQuestionLabels = { FormChoice: '变形选择', RelationChoice: '关系辨认', FormFill: '变形拼写' }

// Learning days follow the server's Beijing calendar (ADR-0025), never the device timezone.
const BEIJING_OFFSET_MS = 8 * 3600_000
const beijing = (iso: string) => new Date(Date.parse(iso) + BEIJING_OFFSET_MS)
const beijingDay = (iso: string) => Math.floor((Date.parse(iso) + BEIJING_OFFSET_MS) / 86400000)
/** Whole Beijing calendar days from the due date to the server's request time; negative means not yet due. */
const overdueDays = (meaning: VocabularyWordMeaning) => requestNow.value ? beijingDay(requestNow.value) - beijingDay(meaning.dueAt) : 0
const dueLabel = (meaning: VocabularyWordMeaning) => {
  const days = overdueDays(meaning)
  return days > 0 ? `逾期 ${days} 天` : '今天到期'
}
const formatDay = (iso: string) => {
  const date = beijing(iso)
  const now = beijing(requestNow.value ?? new Date().toISOString())
  const day = `${date.getUTCMonth() + 1}月${date.getUTCDate()}日`
  return date.getUTCFullYear() === now.getUTCFullYear() ? day : `${date.getUTCFullYear()}年${day}`
}
</script>

<style scoped>
.word-list { display: flex; flex-direction: column; gap: 10px; }
.sr-only { position: absolute; width: 1px; height: 1px; overflow: hidden; clip: rect(0 0 0 0); white-space: nowrap; }

.word-search { position: relative; display: flex; align-items: center; color: var(--color-text-muted); }
.word-search > svg { position: absolute; left: 12px; pointer-events: none; }
.word-search input {
  width: 100%; min-height: 44px; padding: 0 40px 0 36px;
  border: 1px solid var(--color-border); border-radius: var(--radius-md);
  background: var(--color-surface-elevated); color: var(--color-text-primary);
  font: inherit; font-size: 16px; -webkit-appearance: none; appearance: none;
}
.word-search input::-webkit-search-cancel-button { display: none; }
.word-search input:focus-visible { outline: 2px solid var(--color-brand); outline-offset: 1px; }
.word-search-clear {
  position: absolute; right: 2px; display: grid; place-items: center; width: 40px; height: 40px;
  border: 0; background: transparent; color: var(--color-text-tertiary); cursor: pointer;
}

.word-summary { margin: 0; font-size: 12.5px; color: var(--color-text-tertiary); }
.word-error { display: flex; align-items: center; gap: 10px; padding: 10px 12px; border-radius: var(--radius-sm); background: var(--color-accent-orange-bg); color: var(--color-accent-orange); font-size: 13px; }
.word-error span { flex: 1; }
.word-error button { min-height: 36px; padding: 0 14px; border: 1px solid var(--color-accent-orange-border); border-radius: var(--radius-sm); background: var(--color-surface-elevated); color: var(--color-accent-orange); font: inherit; font-size: 13px; cursor: pointer; }
.word-hint, .word-empty { margin: 0; padding: 28px 0; text-align: center; font-size: 13px; color: var(--color-text-tertiary); }

.word-items { margin: 0; padding: 0; list-style: none; border: 1px solid var(--color-border); border-radius: var(--radius-lg); background: var(--color-surface-elevated); overflow: hidden; }
.word-item + .word-item { border-top: 1px solid var(--color-border-subtle); }
summary { display: flex; align-items: flex-start; gap: 12px; min-height: 56px; padding: 12px 14px; cursor: pointer; list-style: none; -webkit-tap-highlight-color: transparent; }
summary::-webkit-details-marker { display: none; }
summary:focus-visible { outline: 2px solid var(--color-brand); outline-offset: -2px; }
summary:active { background: var(--color-surface-subtle); }
.word-main { flex: 1; min-width: 0; display: flex; flex-direction: column; gap: 3px; }
.word-text { font-family: var(--font-display); font-size: 18px; font-weight: 600; line-height: 1.25; color: var(--color-text-primary); overflow-wrap: anywhere; }
.word-meaning { font-size: 13.5px; line-height: 1.45; color: var(--color-text-secondary); overflow-wrap: anywhere; }
.word-meaning.is-muted { color: var(--color-text-muted); }
.word-meaning.is-missing { color: var(--color-text-muted); font-style: italic; }
.stage-tag { display: inline-block; margin-left: 4px; padding: 0 6px; border-radius: var(--radius-full); font-size: 11px; font-style: normal; line-height: 18px; vertical-align: 1px; }
.stage-tag--learning { background: var(--color-accent-yellow-bg); color: var(--color-accent-yellow); }
.stage-tag--familiar { background: var(--color-accent-blue-bg); color: var(--color-accent-blue); }
.stage-tag--mastered { background: var(--color-accent-green-bg); color: var(--color-accent-green); }
.word-side { flex: none; display: flex; align-items: center; gap: 6px; padding-top: 3px; }
.word-side b { font-size: 12.5px; font-weight: 500; color: var(--color-text-tertiary); white-space: nowrap; font-variant-numeric: tabular-nums; }
.word-side b.is-late { color: var(--color-accent-red); }
.word-chevron { color: var(--color-text-muted); transition: transform 0.2s var(--ease-out-quart); }
details[open] .word-chevron { transform: rotate(180deg); }

.word-details { display: flex; flex-direction: column; gap: 10px; padding: 0 14px 14px; }
.word-facts { padding: 10px 12px; border-radius: var(--radius-sm); background: var(--color-surface); }
.word-facts dl { display: grid; grid-template-columns: repeat(3, minmax(0, 1fr)); gap: 8px; margin: 0; }
.word-facts dl > div { min-width: 0; }
.word-facts-title { margin: 0 0 6px; font-size: 12.5px; font-weight: 600; color: var(--color-text-secondary); overflow-wrap: anywhere; }
.word-facts dt { font-size: 11px; color: var(--color-text-muted); }
.word-facts dd { margin: 1px 0 0; font-size: 13px; color: var(--color-text-primary); font-variant-numeric: tabular-nums; }

.word-more { display: flex; flex-direction: column; align-items: stretch; gap: 8px; text-align: center; font-size: 12px; color: var(--color-text-muted); }
.word-more button { min-height: 44px; border: 1px solid var(--color-border); border-radius: var(--radius-md); background: var(--color-surface-elevated); color: var(--color-brand); font: inherit; font-size: 14px; font-weight: 500; cursor: pointer; }
.word-more button:disabled { opacity: .6; cursor: default; }

@media (min-width: 768px) {
  .word-facts dl { grid-template-columns: repeat(6, minmax(0, 1fr)); }
  .word-more { flex-direction: row; align-items: center; justify-content: space-between; text-align: left; }
  .word-more button { min-height: 36px; padding: 0 18px; font-size: 13px; }
  summary:hover { background: var(--color-surface); }
}
</style>
