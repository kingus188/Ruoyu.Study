<template>
  <div ref="board" class="plan-board" :aria-busy="loading">
    <p v-if="notice" role="status" class="message" :class="{ done: saved }">
      <span>{{ notice }}</span>
      <button v-if="saved && created" type="button" class="primary" @click="emit('learn')">开始今日学习</button>
    </p>
    <p v-if="error" role="alert" class="ip-alert">{{ error }} <button :disabled="loading || saving" @click="reload">重试</button></p>
    <div class="plan-columns" :class="{ editing }">
      <VocabularyPlanScope v-if="!studentId || showPlan || loading" :editing="editing" :disabled="saving || loading || editingCount"
        :action="scopeAction" @toggle="toggleEditor">
        <template v-if="plans.active && !editing" #status>
          <span class="badge">进行中</span><span class="badge quiet">{{ teacherControlled ? '老师管理计划' : '自己管理' }}</span>
        </template>
        <div v-if="!isLoggedIn" class="blank"><p>登录后选择词书，建立自己的词汇学习设置。</p><button class="primary" @click="showLogin()">登录</button></div>
        <div v-else-if="!studentId" class="blank"><p>请先选择关联学生。</p><button class="primary" @click="openStudentSelector">选择学生</button></div>
        <template v-else>
          <div v-if="loading && !showPlan" class="loading">
            <p role="status">正在读取计划…</p>
            <span v-for="row in 2" :key="row" aria-hidden="true"><i></i><i></i><i></i></span>
          </div>
          <template v-if="showPlan">
            <div v-if="plans.active && !editing" class="plan-summary">
              <ol v-if="planSegments(plans.active).length" class="plan-books">
                <li v-for="(segment, index) in planSegments(plans.active)" :key="segment.bookId">
                  <span class="ip-book-cover" :data-tone="bookTone(segment.bookId)" aria-hidden="true"><b>{{ index + 1 }}</b></span>
                  <span><strong>{{ bookName(segment.bookId) }}</strong><small :title="segmentScope(segment)">{{ segmentScope(segment) }}</small></span>
                </li>
              </ol>
              <p v-else class="hint">尚未选择词书</p>
              <div v-if="teacherControlled || teacherAdjusted" class="teacher-note">
                <p v-if="teacherAdjusted">老师在 {{ teacherAdjusted }}调整了这个计划</p>
                <p v-if="teacherControlled">可以补充生词、追加词书或单元。要缩小老师安排的范围，请联系老师。</p>
              </div>
              <footer>
                <p class="facts">共 <b>{{ plans.active.totalWords }}</b> 词 · {{ plans.active.startDate }} 开始</p>
                <button type="button" class="link" :disabled="loading || saving" @click="reload">刷新计划</button>
                <p>词书学完后会继续复习已学词，可随时追加词书或单元。</p>
              </footer>
            </div>
            <div v-if="!plans.active && !editing" class="blank first">
              <span class="shelf" aria-hidden="true"><i v-for="tone in [1, 0, 2]" :key="tone" class="ip-book-cover" :data-tone="tone"></i></span>
              <template v-if="books.length">
                <h3>先选一本词书</h3>
                <p>选择词书和单元，开始日常背单词。</p>
                <button type="button" class="primary" :disabled="saving || loading || editingCount" @click="toggleEditor">选择词书</button>
              </template>
              <p v-else>词库暂时没有可用的词书，暂时无法设置背单词计划</p>
            </div>
            <form v-if="editing" @submit.prevent="saveScope">
              <p v-if="teacherControlled" class="hint">老师安排的词书和单元可以追加。</p>
              <VocabularyScopeBooks
                :books="books"
                :rows="rows"
                :current="segmentIndex"
                :units="units"
                :units-loading="unitsLoading"
                :units-ready="unitsReady"
                :units-error="unitsError"
                :disabled="loading || saving"
                @select-row="selectSegment"
                @select-book="selectBook"
                @add-row="addSegment"
                @remove-row="removeSegment"
                @toggle-unit="toggleUnit"
                @whole-book="wholeBook"
                @retry-units="retryUnits"
              />
              <p v-if="teacherControlled && !expansionValid" class="hint warn" role="alert">老师安排的单元不能取消或调整顺序，只能在后面追加。</p>
              <div class="actions">
                <p>{{ saveHint }}</p>
                <button type="submit" class="primary" :disabled="!canSave || editingCount || (!!plans.active && !scopeChanged)">{{ saving ? '提交中…' : '保存教材' }}</button>
              </div>
            </form>
          </template>
        </template>
      </VocabularyPlanScope>
      <VocabularyPlanCount v-if="showPlan" :key="studentId" :value="plans.active?.dailyNewWords ?? dailyNewWords"
        :minimum="dailyMin" :restricted="teacherControlled" :persisted="!!plans.active" :save="saveCount" :words="plans.active?.totalWords"
        :disabled="saving || loading || (!!plans.active && editing)" @editing="editingCount = $event"
        :note="teacherControlled ? '老师安排的词数只能提高。' : !plans.active ? '选好词书并创建计划后生效。' : undefined" />
      <div v-else-if="studentId && loading" class="count-loading" aria-hidden="true"><i></i><i></i><i></i></div>
    </div>
  </div>
</template>

<script setup lang="ts">

import { computed, nextTick, ref, watch } from 'vue'
import VocabularyPlanCount from '@shared/components/data/VocabularyPlanCount.vue'
import VocabularyPlanScope from '@shared/components/data/VocabularyPlanScope.vue'
import VocabularyScopeBooks from '@shared/components/data/VocabularyScopeBooks.vue'
import { useAuth } from '../composables/useAuth'
import { useVocabularyPlans } from '../composables/useVocabularyPlans'
import type { VocabularyPlanSegment } from '../types/vocabulary'
import { planSegments, teacherAdjustedDay } from '../types/vocabulary'
const props = defineProps<{ initialEdit?: boolean }>()
const emit = defineEmits<{ learn: [] }>()
const editingCount = ref(false)
const editing = ref(!!props.initialEdit)
const { isLoggedIn, showLogin, openStudentSelector } = useAuth()
const { studentId, books, units, plans, loading, saving, unitsLoading, unitsReady, unitsError, ready, error, notice,
  bookId, unitIds, dailyNewWords, teacherControlled, segments, segmentIndex, scopeChanged, expansionValid, canSave,
  reload, selectBook, selectSegment, addSegment, removeSegment, retryUnits, toggleUnit, wholeBook, save } = useVocabularyPlans()
// A saved plan stays on screen while it is read again; the first read and a failed one have nothing to show.
const showPlan = computed(() => ready.value || (loading.value && !!plans.value.active))
// saved marks the notice as a finished save (not a version conflict); created offers the first session.
const board = ref<HTMLElement | null>(null)
const saved = ref(false)
const created = ref(false)
watch([ready, loading], ([available, pending]) => { if (!available && !pending) editingCount.value = false })
async function toggleEditor() {
  editing.value = !editing.value
  if (!editing.value) {
    const count = dailyNewWords.value
    await reload()
    if (!plans.value.active) dailyNewWords.value = count
  }
}
async function store(field: 'scope' | 'count', count?: number) {
  const first = !plans.value.active
  saved.value = false
  saved.value = !!await save(field, count)
  created.value = saved.value && first
  if (!saved.value) {
    // The reason shows at the top of the page, which a long form or a phone has scrolled away.
    await nextTick()
    board.value?.querySelector('.message, .ip-alert')?.scrollIntoView({ block: 'nearest', behavior: 'smooth' })
  }
  return saved.value
}
async function saveScope() {
  if (!await store('scope')) return
  editing.value = false
  // The form was long and its button sat at the end: bring the result and the next step back into view.
  await nextTick()
  board.value?.scrollIntoView({ block: 'nearest', behavior: 'smooth' })
}
const saveCount = (count: number) => store('count', count)
const scopeAction = computed(() => {
  if (!ready.value) return
  if (editing.value) return '取消调整'
  if (teacherControlled.value) return '追加范围'
  if (plans.value.active) return '调整范围'
})
const teacherAdjusted = computed(() => teacherAdjustedDay(plans.value.active?.teacherAdjustedAt))
const saveHint = computed(() => {
  if (editingCount.value) return '先保存或取消词数调整。'
  if (!rows.value.some(row => row.bookId)) return '先选一本词书。'
  if (!plans.value.active) return '默认学整本书，也可以只选几个单元。'
  return scopeChanged.value ? '有未保存的更改。' : '还没有更改。'
})
// Same rule as VocabularyScopeBooks: the catalog position picks the cover.
const bookTone = (id: string) => Math.max(0, books.value.findIndex(book => book.id === id)) % 5
const bookName = (id: string) => books.value.find(book => book.id === id)?.bookName ?? (id || '日常背单词')
function segmentScope(segment: VocabularyPlanSegment) {
  if (!segment.unitIds?.length) return '整本书'
  if (segment.bookId === bookId.value) {
    const titles = segment.unitIds.map(id => units.value.find(unit => unit.id === id)?.title)
    if (titles.every(Boolean)) return titles.join('、')
  }
  return `${segment.unitIds.length} 个单元`
}
// The selected row shows its live edits; other rows show their saved drafts.
const rows = computed(() => segments.value.map((row, index) =>
  index === segmentIndex.value ? { ...row, bookId: bookId.value, unitIds: unitIds.value } : row))
// Teacher-controlled plans keep at least the current daily count (equal is allowed while expanding the books).
const dailyMin = computed(() => teacherControlled.value ? plans.value.active!.dailyNewWords : 1)
</script>

<style scoped>
.plan-board { scroll-margin-block: 16px; container-type: inline-size; display: grid; gap: 14px; min-width: 0; }
.plan-columns { display: grid; gap: 14px; min-width: 0; }
/* Books on the left, the daily amount beside them; stacked where the column would get cramped. */
@container (min-width: 760px) { .plan-columns { grid-template-columns: minmax(0, 1fr) 300px; }
  .plan-columns.editing { align-items: start; }
  .plan-columns.editing > :last-child { position: sticky; top: 0; } }
.message, .ip-alert { scroll-margin-block: 16px; }
p { margin: 0; line-height: 1.6; color: var(--color-text-secondary); font-size: 14px; }
form, .plan-summary { display: grid; gap: 16px; margin-top: 14px; }

.badge { flex: none; display: inline-flex; align-items: center; gap: 6px; padding: 2px 10px; font-size: 12px; font-weight: 600; line-height: 1.6; color: var(--color-brand); background: color-mix(in srgb, var(--color-brand) 10%, transparent); border-radius: var(--radius-full); }
.badge:not(.quiet)::before { content: ''; width: 6px; height: 6px; border-radius: 50%; background: currentColor; }
.badge.quiet { padding-inline: 0; font-weight: 400; color: var(--color-text-tertiary); background: none; }

.plan-books { display: grid; margin: 0; padding: 0; list-style: none; }
.plan-books li { display: flex; align-items: center; gap: 16px; padding: 14px 0; }
.plan-books li:first-child { padding-top: 4px; }
.plan-books li + li { border-top: 1px solid var(--color-border-subtle); }
.plan-books li > span:last-child { flex: 1; min-width: 0; display: grid; gap: 4px; }
.plan-books strong { font-size: 16px; font-weight: 600; line-height: 1.45; overflow-wrap: anywhere; }
.plan-books small { display: -webkit-box; overflow: hidden; -webkit-box-orient: vertical; -webkit-line-clamp: 2; font-size: 13px; line-height: 1.55; color: var(--color-text-tertiary); overflow-wrap: anywhere; }
.teacher-note { display: grid; gap: 2px; padding: 10px 14px; background: var(--color-accent-blue-bg); border-radius: var(--radius-md); }
.teacher-note p { font-size: 13px; color: var(--color-accent-blue); }
.teacher-note p:first-child:not(:last-child) { font-weight: 600; }
.plan-summary { align-content: space-between; }
footer { display: grid; grid-template-columns: minmax(0, 1fr) auto; align-items: center; gap: 2px 20px; padding-top: 12px; border-top: 1px solid var(--color-border-subtle); }
footer p { grid-column: 1 / -1; font-size: 13px; color: var(--color-text-tertiary); text-wrap: pretty; }
footer .facts { grid-column: 1; color: var(--color-text-secondary); }
footer b { font-weight: 600; color: var(--color-text-primary); font-variant-numeric: tabular-nums; }
footer .link { margin-right: -8px; }

.blank { display: grid; justify-items: start; gap: 14px; margin-top: 14px; }
.blank.first { justify-items: center; gap: 6px; padding: 18px 0 14px; text-align: center; }
.blank h3 { margin-top: 16px; font-size: 17px; font-weight: 600; }
.blank.first .primary { margin-top: 14px; min-width: 168px; }
.blank .shelf + p { margin-top: 14px; }
.shelf { display: flex; align-items: flex-end; padding: 0 14px 0; border-bottom: 2px solid var(--color-border); }
.shelf i { width: 50px; height: 66px; padding-bottom: 12px; border-bottom-left-radius: 1px; border-bottom-right-radius: 2px; }
.shelf i + i { margin-left: 6px; }
.shelf i:nth-child(2) { height: 76px; }
.shelf i:nth-child(3) { transform: rotate(9deg); transform-origin: left bottom; margin-left: 14px; margin-right: 6px; }

.loading > p { position: absolute; width: 1px; height: 1px; overflow: hidden; clip-path: inset(50%); }
.loading > span { display: grid; grid-template-columns: 44px 1fr; gap: 10px 16px; align-items: center; padding: 16px 0; }
.loading > span + span { border-top: 1px solid var(--color-border-subtle); }
.loading i, .count-loading i { height: 14px; border-radius: 6px; background: var(--color-surface-subtle); animation: breathe 1.4s ease-in-out infinite alternate; }
.loading i:first-child { grid-row: 1 / 3; height: 58px; }
.loading i:nth-child(2) { width: 46%; align-self: end; }
.loading i:nth-child(3) { width: 72%; align-self: start; }
.count-loading { display: grid; gap: 18px; padding: 26px 24px; border: 1px solid var(--color-border); border-radius: var(--radius-xl); background: var(--color-surface-elevated); }
.count-loading i:nth-child(1) { width: 50%; }
.count-loading i:nth-child(2) { width: 66%; height: 46px; }

.message { display: flex; flex-wrap: wrap; align-items: center; justify-content: space-between; gap: 8px 12px; min-height: 48px; padding: 8px 8px 8px 16px; font-size: 14px; color: var(--color-accent-blue); background: var(--color-accent-blue-bg); border: 1px solid var(--color-accent-blue-border); border-radius: var(--radius-lg); }
.message.done { font-weight: 600; color: var(--color-accent-green); background: var(--color-accent-green-bg); border-color: var(--color-accent-green-border); }
.message .primary { min-height: 36px; padding: 6px 16px; font-size: 13px; }
.hint { font-size: 13px; color: var(--color-text-tertiary); }
.hint.warn { color: var(--color-accent-red); }

button { font: inherit; font-size: 14px; border: 1px solid var(--color-border); border-radius: var(--radius-md); background: var(--color-surface-elevated); color: var(--color-text-primary); padding: 10px 16px; cursor: pointer; transition: border-color .2s var(--ease-out-quart), background-color .2s var(--ease-out-quart), color .2s var(--ease-out-quart), transform .15s var(--ease-out-quart); }
button:active:not(:disabled) { transform: scale(.98); }
button:focus-visible { outline: 2px solid var(--color-brand); outline-offset: 2px; }
button:disabled { opacity: .5; cursor: default; }
button.primary { min-height: 44px; background: var(--color-brand); border-color: var(--color-brand); color: var(--color-on-brand); font-weight: 600; }
button.primary:hover:not(:disabled) { background: var(--color-brand-light); }
button.primary:disabled { opacity: 1; color: var(--color-text-muted); border-color: transparent; background: var(--color-surface-subtle); }
button.link { min-height: 32px; padding: 4px 8px; border: none; background: transparent; font-size: 13px; color: var(--color-text-secondary); }
button.link:hover:not(:disabled) { color: var(--color-brand); }
.actions { display: flex; align-items: center; justify-content: space-between; gap: 10px 16px; padding-top: 16px; border-top: 1px solid var(--color-border-subtle); }
.actions p { min-width: 0; font-size: 13px; color: var(--color-text-tertiary); }
.actions .primary { flex: none; min-width: 148px; }
@keyframes breathe { to { opacity: .45; } }
@media (max-width: 480px) {
  .actions { flex-direction: column; align-items: stretch; }
  .actions p { text-align: center; }
}
@media (hover: none), (pointer: coarse) { button.link { min-height: 40px; } }
@media (prefers-reduced-motion: reduce) { .loading i, .count-loading i { animation: none; } }
</style>
