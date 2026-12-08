<template>
  <p v-if="notice" role="status" class="message">{{ notice }}</p>
  <p v-if="error" role="alert" class="message error">{{ error }} <button :disabled="loading || saving" @click="reload">重试</button></p>
  <VocabularyPlanCount v-if="ready || (loading && plans.active)" :key="studentId" :value="plans.active?.dailyNewWords ?? dailyNewWords"
    :minimum="dailyMin" :restricted="teacherControlled" :persisted="!!plans.active" :save="saveCount"
    :disabled="saving || loading || (!!plans.active && editing)" @editing="editingCount = $event"
    :note="teacherControlled ? '老师安排的词数只能提高。' : !plans.active ? '选好词书并创建计划后生效。' : undefined" />
  <VocabularyPlanScope :editing="editing" :disabled="saving || loading || editingCount"
    :action="scopeAction" @toggle="toggleEditor">
    <div v-if="!isLoggedIn" class="card empty"><p>登录后选择词书，建立自己的词汇学习设置。</p><button class="primary" @click="showLogin()">登录</button></div>
    <div v-else-if="!studentId" class="card empty"><p>请先选择关联学生。</p><button class="primary" @click="openStudentSelector">选择学生</button></div>
    <template v-else>
      <p v-if="loading" class="loading" role="status">正在读取计划…</p>
      <template v-if="ready">
        <div v-if="plans.active && !editing" class="plan-summary">
          <p>{{ teacherControlled ? '老师管理计划' : '自己管理' }}</p>
          <ul v-if="planSegments(plans.active).length" class="plan-books">
            <li v-for="segment in planSegments(plans.active)" :key="segment.bookId">
              <strong>{{ bookName(segment.bookId) }}</strong><span>{{ segmentScope(segment) }}</span>
            </li>
          </ul>
          <p v-else class="hint">尚未选择词书</p>
          <p v-if="teacherControlled" class="teacher-note">可以补充生词、追加词书或单元。要缩小老师安排的范围，请联系老师。</p>
          <details><summary>计划详情</summary><p>进行中 · 词书共 {{ plans.active.totalWords }} 词 · {{ plans.active.startDate }} 开始</p>
            <p>词书学完后会继续复习已学词，可随时追加词书或单元。</p>
            <button type="button" class="link" :disabled="loading || saving" @click="reload">刷新计划</button>
          </details>
          <p v-if="teacherAdjusted" class="teacher-note">老师在 {{ teacherAdjusted }}调整了这个计划</p>
        </div>
        <p v-if="!plans.active && !editing" class="hint">{{ books.length ? '选择词书和单元，开始日常背单词。' : '词库暂时没有可用的词书，暂时无法设置背单词计划' }}</p>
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
            <button type="submit" class="primary" :disabled="!canSave || editingCount || (!!plans.active && !scopeChanged)">{{ saving ? '提交中…' : '保存教材' }}</button>
          </div>
        </form>
      </template>
    </template>
  </VocabularyPlanScope>
</template>

<script setup lang="ts">

import { computed, ref, watch } from 'vue'
import VocabularyPlanCount from '@shared/components/data/VocabularyPlanCount.vue'
import VocabularyPlanScope from '@shared/components/data/VocabularyPlanScope.vue'
import VocabularyScopeBooks from '@shared/components/data/VocabularyScopeBooks.vue'
import { useAuth } from '../composables/useAuth'
import { useVocabularyPlans } from '../composables/useVocabularyPlans'
import type { VocabularyPlanSegment } from '../types/vocabulary'
import { planSegments, teacherAdjustedDay } from '../types/vocabulary'
const props = defineProps<{ initialEdit?: boolean }>()
const editingCount = ref(false)
const editing = ref(!!props.initialEdit)
const { isLoggedIn, showLogin, openStudentSelector } = useAuth()
const { studentId, books, units, plans, loading, saving, unitsLoading, unitsReady, unitsError, ready, error, notice,
  bookId, unitIds, dailyNewWords, teacherControlled, segments, segmentIndex, scopeChanged, expansionValid, canSave,
  reload, selectBook, selectSegment, addSegment, removeSegment, retryUnits, toggleUnit, wholeBook, save } = useVocabularyPlans()
watch([ready, loading], ([available, pending]) => { if (!available && !pending) editingCount.value = false })
async function toggleEditor() {
  editing.value = !editing.value
  if (!editing.value) {
    const count = dailyNewWords.value
    await reload()
    if (!plans.value.active) dailyNewWords.value = count
  }
}
async function saveScope() {
  if (await save('scope')) editing.value = false
}
const saveCount = async (count: number) => !!await save('count', count)
const scopeAction = computed(() => {
  if (!ready.value) return
  if (editing.value) return '取消调整'
  if (teacherControlled.value) return '追加范围'
  if (plans.value.active) return '调整范围'
  if (books.value.length) return '选择词书'
})
const teacherAdjusted = computed(() => teacherAdjustedDay(plans.value.active?.teacherAdjustedAt))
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
form, .plan-summary { display: grid; gap: 12px; margin-top: 14px; }
.plan-summary > p:first-child { justify-self: start; padding: 2px 10px; font-size: 12px; font-weight: 600; color: var(--color-brand); background: color-mix(in srgb, var(--color-brand) 9%, transparent); border-radius: var(--radius-full); }
.plan-books { display: grid; gap: 8px; margin: 0; padding: 0; list-style: none; }
.plan-books li { position: relative; display: flex; flex-wrap: wrap; align-items: center; gap: 4px 12px; min-height: 42px; padding: 10px 14px 10px 56px; overflow-wrap: anywhere; border: 1px solid var(--color-border-subtle); border-radius: var(--radius-lg); background: var(--paper-high); }
.plan-books li::before { content: ''; position: absolute; left: 14px; top: 50%; width: 28px; height: 34px; margin-top: -17px; border-radius: 3px 7px 7px 3px; background: var(--color-brand); box-shadow: inset 3px 0 0 rgba(0, 0, 0, .18); }
.plan-books strong { font-size: 15px; font-weight: 600; }
.plan-books span { font-size: 12px; color: var(--color-text-tertiary); }
details { font-size: 13px; color: var(--color-text-secondary); }
details > p { margin-top: 6px; font-size: 13px; }
summary { display: inline-flex; align-items: center; gap: 6px; padding: 4px 0; cursor: pointer; font-size: 12px; color: var(--color-text-tertiary); list-style: none; user-select: none; }
summary::-webkit-details-marker { display: none; }
summary::before { content: ''; width: 6px; height: 6px; margin: 0 2px; border-right: 1.5px solid currentColor; border-bottom: 1.5px solid currentColor; transform: rotate(-45deg); transition: transform .25s var(--ease-out-quart); }
details[open] > summary::before { transform: translateY(-2px) rotate(45deg); }
summary:hover { color: var(--color-text-primary); }
summary:focus-visible { outline: 2px solid var(--color-brand); outline-offset: 2px; border-radius: var(--radius-sm); }
p { margin: 0; line-height: 1.6; color: var(--color-text-secondary); font-size: 14px; }
.card { display: flex; flex-direction: column; gap: 14px; margin-top: 14px; padding: 18px; background: var(--color-surface-subtle); border: 1px dashed var(--color-border); border-radius: var(--radius-lg); }
.empty { align-items: flex-start; }
.hint { font-size: 12px; color: var(--color-text-tertiary); }
.plan-scope > .hint, .plan-summary > .hint { margin-top: 10px; }
.plan-scope > .hint { margin-top: 2px; padding-left: 58px; }
.loading { display: flex; align-items: center; justify-content: center; gap: 8px; margin-top: 12px; font-size: 12px; color: var(--color-text-tertiary); }
.loading::before { content: ''; width: 12px; height: 12px; border-radius: 50%; border: 2px solid var(--color-border); border-top-color: var(--color-brand); animation: spin .8s linear infinite; }
.message { display: flex; align-items: center; justify-content: space-between; gap: 12px; padding: 10px 14px; font-size: 13px; color: var(--color-accent-blue); background: var(--color-accent-blue-bg); border: 1px solid var(--color-accent-blue-border); border-radius: var(--radius-md); }
.message.error { color: var(--color-accent-red); background: var(--color-accent-red-bg); border-color: var(--color-accent-red-border); }
.message button { padding: 6px 12px; font-size: 12px; }
.teacher-note { padding: 8px 12px; font-size: 13px; color: var(--color-accent-blue); background: var(--color-accent-blue-bg); border-radius: var(--radius-md); }
.hint.warn { color: var(--color-accent-red); }
button { font: inherit; font-size: 14px; border: 1px solid var(--color-border); border-radius: var(--radius-md); background: var(--color-surface-elevated); color: var(--color-text-primary); padding: 10px 16px; cursor: pointer; transition: border-color .2s var(--ease-out-quart), background-color .2s var(--ease-out-quart), transform .15s var(--ease-out-quart); }
button:hover:not(:disabled) { border-color: var(--color-border-hover); }
button:active:not(:disabled) { transform: scale(.98); }
button:focus-visible { outline: 2px solid var(--color-brand); outline-offset: 2px; }
button:disabled { opacity: .5; cursor: default; }
button.stepper { width: 40px; height: 40px; padding: 0; font-size: 18px; }
button.primary { background: var(--color-brand); border-color: var(--color-brand); color: var(--color-surface-elevated); font-weight: 600; }
button.primary:hover:not(:disabled) { background: var(--color-brand-light); }
button.primary:disabled { opacity: .45; }
button.danger { color: var(--color-accent-red); border-color: var(--color-accent-red-border); background: var(--color-surface-elevated); }
button.danger:hover:not(:disabled) { background: var(--color-accent-red-bg); border-color: var(--color-accent-red-border); }
button.link { padding: 4px 8px; border: none; background: transparent; font-size: 12px; color: var(--color-text-tertiary); }
button.link:hover:not(:disabled) { color: var(--color-text-primary); }
.actions { display: flex; flex-wrap: wrap; gap: 10px; margin-top: 4px; }
.actions .primary { flex: 1; min-height: 46px; border-radius: var(--radius-md); }
@keyframes spin { to { transform: rotate(360deg); } }
@media (max-width: 480px) { .card { padding: 16px; } .plan-scope > .hint { padding-left: 52px; } }
@media (max-width: 360px) { .plan-scope > .hint { padding-left: 0; } }
@media (prefers-reduced-motion: reduce) { .loading::before { animation: none; } }
</style>
