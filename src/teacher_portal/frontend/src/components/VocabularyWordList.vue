<template>
  <!-- When the section holds focus, native Tab moves between the category and the search field. -->
  <section ref="list" class="word-list" tabindex="-1" :aria-label="view === 'mastered' ? '已掌握的单词' : '待复习的单词'" @keydown.esc="escapeSearch" @keydown.tab.self.stop>
    <div class="word-search">
      <svg width="18" height="18" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" aria-hidden="true"><circle cx="11" cy="11" r="7"/><path d="m20 20-3.5-3.5"/></svg>
      <input
        ref="input"
        v-model="query"
        type="search"
        aria-label="搜索单词"
        :placeholder="view === 'due' ? '搜索待复习的单词' : '搜索已掌握的单词'"
        :maxlength="WORD_SEARCH_MAX"
        enterkeyhint="search"
        autocapitalize="none"
        autocomplete="off"
        autocorrect="off"
        spellcheck="false"
        @keydown.enter="submit"
      >
      <button v-if="query" type="button" class="word-search-clear" aria-label="清空搜索" @click="clearSearch">
        <svg width="16" height="16" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" aria-hidden="true"><path d="M6 6l12 12M18 6 6 18"/></svg>
      </button>
    </div>

    <p v-if="refreshed" class="refresh-note" role="status">词表有变化，已从头更新</p>
    <p class="word-summary" :class="{ 'sr-only': !total }" role="status">
      <template v-if="loading && !items.length">{{ query.trim() ? '正在搜索…' : '正在读取…' }}</template>
      <template v-else-if="total !== null">
        <template v-if="appliedQuery">包含“{{ appliedQuery }}”的有 {{ total }} {{ unit }}</template>
        <template v-else>共 {{ total }} {{ unit }}<span>{{ view === 'due' ? '最早到期优先' : '最近复习优先' }}</span></template>
      </template>
    </p>

    <p v-if="error && !appendError" class="ip-alert" role="alert">{{ error }} <button type="button" @click="retryFirst">重试</button></p>
    <div v-else-if="loading && !items.length" class="word-skeleton" aria-hidden="true">
      <div v-for="n in 5" :key="n"><i class="ip-bone"></i><i class="ip-bone"></i><i class="ip-bone"></i></div>
    </div>

    <ul v-if="items.length" class="word-items">
      <li v-for="item in items" :key="itemKey(item)" class="word-item">
        <details @toggle="showDetails">
          <summary tabindex="0">
            <span class="word-main">
              <span class="word-text" lang="en">{{ item.word }}</span>
              <span v-for="meaning in item.meanings" :key="meaning.meaningKey" class="word-meaning" :class="{ 'is-muted': view === 'mastered' && meaning.stage !== 'mastered' }">
                {{ meaning.snapshotIncomplete ? '释义未记录' : meaning.meaning }}
                <em v-if="view === 'due' || item.meanings.length > 1" class="stage-tag ip-tag" :data-tone="tones[meaning.stage]">{{ STAGE_LABELS[meaning.stage] }}</em>
              </span>
            </span>
            <span class="word-side">
              <b v-if="view === 'due'" :class="{ 'is-late': overdueDays(item.meanings[0]!) > 0 }">{{ dueLabel(item.meanings[0]!) }}</b>
              <b v-else-if="item.meanings.length > 1">{{ item.meanings.length }} 个词义</b>
              <b v-else>复习 {{ item.meanings[0]!.reps }} 次</b>
              <span class="ip-chevron" aria-hidden="true"></span>
            </span>
          </summary>
          <div class="word-details" @click="focusRecord">
            <div v-for="meaning in item.meanings" :key="meaning.meaningKey" class="word-facts">
              <p class="word-facts-title">
                <strong v-if="item.meanings.length > 1">{{ meaning.snapshotIncomplete ? '释义未记录' : meaning.meaning }}</strong>
                <strong v-else>复习记录</strong>
                <span>{{ STAGE_LABELS[meaning.stage] }}</span>
              </p>
              <dl>
                <div><dt>首次学习</dt><dd>{{ formatDay(meaning.firstLearnedAt) }}</dd></div>
                <div><dt>最近复习</dt><dd>{{ formatDay(meaning.lastReviewedAt) }}</dd></div>
                <div><dt>{{ overdueDays(meaning) > 0 ? '应复习日期' : '下次复习' }}</dt><dd>{{ formatDay(meaning.dueAt) }}</dd></div>
                <div><dt>复习次数</dt><dd>{{ meaning.reps }} 次</dd></div>
                <div><dt>遗忘次数</dt><dd>{{ meaning.lapses }} 次</dd></div>
                <div v-if="meaning.latestLinkedQuestionType"><dt>最近题型</dt><dd>{{ linkedQuestionLabels[meaning.latestLinkedQuestionType] }}</dd></div>
              </dl>
            </div>
          </div>
        </details>
      </li>
    </ul>

    <EmptyState v-else-if="!error && total === 0" :compact="shortScreen" :icon="appliedQuery ? 'search' : view === 'mastered' ? 'book' : 'check'"
      :title="appliedQuery ? `没有包含“${appliedQuery}”的单词` : view === 'mastered' ? '还没有已掌握的单词' : '现在没有待复习的单词'"
      :action-text="appliedQuery ? '查看全部单词' : undefined" @action="clearSearch" />

    <div v-if="items.length && total !== null" class="word-more">
      <span role="status">已显示 {{ items.length }} / {{ total }}</span>
      <button v-if="hasMore || items.length > 8" type="button" class="back-search" @click="backToSearch">回到搜索</button>
      <p v-if="appendError" class="ip-alert" role="alert">{{ error }} <button type="button" @click="append(true)">重试</button></p>
      <button v-else-if="hasMore" type="button" class="more-button" :aria-disabled="loading" :aria-busy="loading" @click="append(false)">
        <span :class="{ 'ip-loading ip-loading--center': loading }">{{ loading ? '正在读取…' : '加载更多' }}</span>
      </button>
    </div>
  </section>
</template>

<script setup lang="ts">
import EmptyState from '@shared/components/data/EmptyState.vue'
import { useMediaQuery } from '@shared/composables/useMediaQuery'
import { computed, nextTick, ref, watch } from 'vue'
import { useVocabularyWords, WORD_SEARCH_MAX } from '@/composables/useVocabularyWords'
import { firstVisibleWord } from '@/utils/vocabularyTabs'
import type { VocabularyStage, VocabularyWordCounts, VocabularyWordItem, VocabularyWordMeaning, VocabularyWordView } from '@/types/vocabularyWords'

const props = defineProps<{ studentId: string; view: VocabularyWordView; revision?: number }>()
const emit = defineEmits<{ counts: [counts: VocabularyWordCounts]; denied: []; restart: [] }>()

const { items, total, counts, requestNow, appliedQuery, query, loading, error, refreshed, appendError, hasMore, reload, revalidate, loadMore, retry } =
  useVocabularyWords(() => props.studentId, () => props.view, () => emit('denied'))
watch(counts, value => { if (value) emit('counts', value) })
watch(() => props.revision, () => revalidate())
// Keep focus inside the search before a page reset removes a focused result or footer.
watch(items, (rows, previous) => {
  if (!previous.length || rows.length) return
  if (list.value?.querySelector('.word-items:focus-within, .word-more:focus-within')) {
    list.value.focus({ preventScroll: true })
  }
  emit('restart')
})
watch(query, () => emit('restart'))

const STAGE_LABELS: Record<VocabularyStage, string> = { learning: '学习中', familiar: '熟悉', mastered: '已掌握' }
const tones = { learning: 'yellow', familiar: 'blue', mastered: 'green' }
const list = ref<HTMLElement>()
const input = ref<HTMLInputElement>()
const shortScreen = useMediaQuery('(max-height: 560px)')

// On a short landscape screen the two tab rows can push the search outcome below the fold.
watch([loading, shortScreen], () => {
  if (loading.value || !shortScreen.value || !list.value?.offsetWidth) return
  const body = list.value?.closest('.drawer-body')
  if (!body || body.scrollTop || body.querySelector('nav[role="tablist"]:focus-within')) return
  const result = items.value.length
    ? (input.value === document.activeElement && appliedQuery.value ? list.value.querySelector('summary') : null)
    : list.value.querySelector('.ip-alert, .empty-state')
  if (result && result.getBoundingClientRect().bottom > body.getBoundingClientRect().bottom) {
    // Align the categories, keeping the input visible even when a long query wraps.
    body.querySelector('.status-tabs')?.scrollIntoView({ block: 'start' })
  }
}, { flush: 'post' })

function submit(event: KeyboardEvent) {
  if (event.isComposing) return
  event.preventDefault()
  emit('restart')
  reload()
}

function escapeSearch(event: KeyboardEvent) {
  if (!query.value && !event.isComposing) return
  event.stopPropagation()
  if (!event.isComposing) {
    event.preventDefault()
    clearSearch()
  }
}

function backToSearch() {
  list.value?.closest('.drawer-body')?.scrollTo({ top: 0 })
  input.value?.focus({ preventScroll: true })
}

function clearSearch() {
  query.value = ''
  backToSearch()
}

async function retryFirst() {
  const field = input.value
  if (!field) return
  // A touch retry should not open the on-screen keyboard over the result.
  const anchor = window.matchMedia('(pointer: fine)').matches ? field : list.value
  anchor?.focus({ preventScroll: true })
  await retry()
  await nextTick()
  if (!field.offsetWidth || document.activeElement !== anchor) return
  if (error.value) {
    list.value?.querySelector<HTMLButtonElement>('.ip-alert button')?.focus()
  } else if (anchor !== field) {
    const target = list.value?.querySelector<HTMLElement>('summary, .empty-action-btn')
      ?? list.value?.closest('.learning-status')?.querySelector<HTMLElement>('[aria-selected="true"]')
    target?.focus()
  }
}

async function append(retrying: boolean) {
  if (loading.value) return
  const previous = items.value.length
  const footer = list.value?.querySelector<HTMLElement>('.word-more')
  const body = footer?.closest('.drawer-body')
  let start = body?.scrollTop ?? 0
  // Keep the focus anchor through replacement of the retry button. Never pull focus from another tab.
  let action = footer?.querySelector<HTMLButtonElement>('.more-button, .ip-alert button')
  action?.focus({ preventScroll: true })
  const pending = retrying ? retry() : loadMore()
  if (retrying) {
    await nextTick()
    // Replacing the full-width alert with a shorter loading row can clamp scrollTop.
    start = body?.scrollTop ?? 0
    if (document.activeElement === document.body && footer?.offsetWidth) {
      action = footer.querySelector<HTMLButtonElement>('.more-button')
      action?.focus({ preventScroll: true })
    }
  }
  await pending
  await nextTick()
  if (!footer || !list.value?.offsetWidth) return
  const focused = document.activeElement
  if (!footer.isConnected) {
    if (focused !== list.value && focused !== document.body) return
    const next = list.value.querySelector<HTMLElement>('.ip-alert button, summary, .empty-action-btn')
    next?.focus({ preventScroll: true })
    if (next && body && next.getBoundingClientRect().top >= body.getBoundingClientRect().bottom) {
      next.scrollIntoView({ block: 'nearest' })
    }
    return
  }
  const readingBack = body && body.scrollTop < start - 44
  if (focused !== action && focused !== document.body) {
    if (!readingBack && focused?.matches('.back-search:focus-visible') && footer.contains(focused)) {
      focused.scrollIntoView({ block: 'nearest' })
    }
    return
  }
  // Scrolling back through earlier words leaves the button focused. Respect that reading position.
  if (readingBack) {
    // The last page or an error removes the button. Keep Escape inside this search.
    const anchor = firstVisibleWord(list.value, body) ?? list.value
    anchor.focus({ preventScroll: true })
    return
  }
  const target = error.value
    ? list.value.querySelector<HTMLButtonElement>('.ip-alert button')
    : list.value.querySelectorAll('summary')[previous]
  target?.focus({ preventScroll: true })
  if (appendError.value) footer.scrollIntoView({ block: 'end' })
  else target?.scrollIntoView({ block: 'start' })
}

// Clicking non-interactive details focuses the section in Chromium. Continue Tab from this word.
function focusRecord(event: MouseEvent) {
  if (document.activeElement !== list.value) return
  const details = (event.currentTarget as HTMLElement).closest('details')
  details?.querySelector('summary')?.focus({ preventScroll: true })
}

function showDetails(event: Event) {
  const details = event.currentTarget as HTMLDetailsElement
  // A queued toggle can fire after Escape has already returned the teacher to search.
  if (!details.open || document.activeElement === input.value) return
  const body = details.closest('.drawer-body')
  if (!body) return
  const rect = details.getBoundingClientRect()
  const viewport = body.getBoundingClientRect()
  if (rect.bottom > viewport.bottom || rect.top < viewport.top + 60) {
    details.scrollIntoView({ block: 'start' })
  }
}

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
.word-list { display: flex; flex-direction: column; gap: 12px; container-type: inline-size; overflow-wrap: anywhere; }
@media (max-height: 400px) {
  .word-list { gap: 8px; }
}
.sr-only { position: absolute; width: 1px; height: 1px; overflow: hidden; clip-path: inset(50%); white-space: nowrap; }
.word-search { position: relative; display: flex; align-items: center; color: var(--color-text-tertiary); }
.word-search > svg { position: absolute; left: 13px; pointer-events: none; }
.word-search input {
  width: 100%; min-width: 0; min-height: 44px; padding: 0 44px 0 40px;
  border: 1px solid var(--color-border); border-radius: var(--radius-md);
  background: var(--color-surface-elevated); color: var(--color-text-primary);
  font: inherit; font-size: 16px; -webkit-appearance: none; appearance: none;
}
.word-search input::placeholder { color: var(--color-text-tertiary); opacity: 1; }
.word-search input::-webkit-search-cancel-button { display: none; }
.word-search input:focus-visible { outline: 2px solid var(--color-brand); outline-offset: 1px; }
.word-search-clear {
  position: absolute; right: 0; display: grid; place-items: center; width: 44px; height: 44px;
  border: 0; border-radius: var(--radius-md); background: transparent; color: var(--color-text-secondary); cursor: pointer;
}
.word-summary { display: flex; flex-wrap: wrap; justify-content: space-between; gap: 4px; margin: 0; font-size: 13px; color: var(--color-text-secondary); }
.word-summary span { color: var(--color-text-tertiary); }
.refresh-note { margin: 0; font-size: 14px; color: var(--color-brand); scroll-margin-top: 70px; }

.word-items, .word-skeleton { margin: 0; padding: 0; list-style: none; border: 1px solid var(--color-border); border-radius: var(--radius-lg); background: var(--color-surface-elevated); overflow: clip; }
.word-item + .word-item, .word-skeleton > div + div { border-top: 1px solid var(--color-border); }
.word-skeleton > div { display: grid; grid-template-columns: 1fr auto; padding: 16px; gap: 10px; }
.word-skeleton i { --w: 46%; --h: 17px; }
.word-skeleton i:nth-child(2) { --w: 72px; --h: 14px; }
.word-skeleton i:last-child { --w: 64%; --h: 14px; }
details, summary, .word-search input, .word-search-clear, .word-list button { scroll-margin-block: 70px 12px; }
@media (max-height: 400px) {
  /* The compact category bar is 51px high. Leave the same 8px gap as the list. */
  details, summary, .word-search input, .word-search-clear, .word-list button { scroll-margin-block-start: 59px; }
}
summary { display: flex; flex-wrap: wrap; align-items: flex-start; gap: 4px 10px; padding: 13px 15px; cursor: pointer; list-style: none; -webkit-tap-highlight-color: transparent; }
summary::-webkit-details-marker { display: none; }
summary:focus-visible { outline: 2px solid var(--color-brand); outline-offset: -2px; }
summary:active { background: var(--color-surface-subtle); }
/* Let the word's natural width move the metadata down before breaking a word across lines. */
.word-main { flex: 1 1 min-content; min-width: 0; display: flex; flex-direction: column; gap: 5px; }
.word-text { font-family: var(--font-display); font-size: 19px; font-weight: 600; line-height: 1.3; color: var(--color-text-primary); overflow-wrap: break-word; text-wrap: balance; }
.word-meaning { font-size: 14px; line-height: 1.5; color: var(--color-text-secondary); }
.word-meaning.is-muted { color: var(--color-text-tertiary); }
.stage-tag { margin-left: 5px; vertical-align: 1px; }
.word-side { display: flex; align-items: center; gap: 6px; min-height: 25px; margin-left: auto; max-width: 100%; }
.word-side b { font-size: 13px; font-weight: 500; color: var(--color-text-secondary); font-variant-numeric: tabular-nums; }
.word-side b.is-late { color: var(--color-accent-red); }
.word-side .ip-chevron { color: var(--color-text-tertiary); }
details[open] .ip-chevron { transform: rotate(180deg); }
details[open] .word-text { color: var(--color-brand); }
.word-details { display: grid; gap: 8px; padding: 0 12px 12px; }
.word-facts { min-width: 0; padding: 12px 14px; border-radius: var(--radius-md); background: var(--color-surface-subtle); }
.word-facts-title { display: flex; align-items: baseline; justify-content: space-between; gap: 8px; border-bottom: 1px solid var(--color-border); margin: 0 0 10px; padding-bottom: 8px; font-size: 14px; color: var(--color-text-primary); }
.word-facts-title span { flex: none; font-size: 13px; color: var(--color-brand); font-weight: 600; }
.word-facts dl { display: grid; grid-template-columns: repeat(3, minmax(0, 1fr)); gap: 10px 6px; margin: 0; }
.word-facts dt { font-size: 12px; color: var(--color-text-secondary); }
.word-facts dd { margin: 2px 0 0; font-size: 14px; font-weight: 500; color: var(--color-text-primary); font-variant-numeric: tabular-nums; text-wrap: balance; }
.word-more { display: grid; grid-template-columns: 1fr auto; align-items: center; gap: 4px 12px; font-size: 13px; color: var(--color-text-secondary); font-variant-numeric: tabular-nums; }
.word-more > button { min-height: 44px; padding: 0 10px; border: 0; border-radius: var(--radius-md); color: var(--color-brand); background: transparent; font: inherit; font-size: 14px; font-weight: 600; cursor: pointer; }
.word-more .more-button { grid-column: 1 / -1; background: var(--color-surface-subtle); border: 1px solid var(--color-border); }
.word-more .ip-alert { grid-column: 1 / -1; }
.word-more { scroll-margin-bottom: 20px; }
.word-list .ip-alert button, .word-list :deep(.empty-action-btn) { min-height: 44px; }
.word-list :deep(.empty-title) { overflow-wrap: anywhere; }
@container (min-width: 540px) {
  .word-facts dl { grid-template-columns: repeat(5, minmax(0, 1fr)); }
  .word-facts dl:has(> :nth-child(6)) { grid-template-columns: repeat(6, minmax(0, 1fr)); }
  .word-more { grid-template-columns: 1fr auto auto; }
  .word-more .more-button { grid-column: 3; padding: 0 24px; }
}
@container (max-width: 319px) {
  summary { padding-inline: 11px; }
  .word-details { padding-inline: 8px; }
  .word-facts { padding: 10px; }
  .word-facts dl { grid-template-columns: repeat(2, minmax(0, 1fr)); }
}
@media (hover: hover) {
  summary:hover, .word-more > button:hover, .word-search-clear:hover { background: var(--color-surface); }
}
</style>
