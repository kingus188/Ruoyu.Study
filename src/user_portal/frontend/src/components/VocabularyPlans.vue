<template>
  <section class="vocabulary-plans" aria-labelledby="vocabulary-title">
    <div class="heading" :class="{ compact: embedded }"><h2 v-if="!embedded" id="vocabulary-title">学习设置</h2><button v-if="studentId" class="link" :disabled="loading || saving" @click="reload">刷新</button></div>
    <div v-if="!isLoggedIn" class="card empty"><p>登录后选择词书，建立自己的词汇学习设置。</p><button class="primary" @click="showLogin()">登录</button></div>
    <div v-else-if="!studentId" class="card empty"><p>请先选择关联学生。</p><button class="primary" @click="openStudentSelector">选择学生</button></div>
    <template v-else>
      <p v-if="loading" class="loading" role="status">正在读取计划…</p>
      <p v-if="error" role="alert" class="message error">{{ error }} <button :disabled="loading || saving" @click="reload">重试</button></p>
      <p v-if="notice" role="status" class="message">{{ notice }}</p>
      <template v-if="ready">
        <article v-if="plans.active" class="card plan-summary">
          <div class="badges"><span class="badge active">进行中</span><span class="badge" :data-teacher="teacherControlled || undefined">{{ teacherControlled ? '老师控制' : '学生控制' }}</span></div>
          <h3>{{ bookName(plans.active.bookId) }}</h3>
          <ol v-if="planSegments(plans.active).length > 1" class="plan-books" aria-label="计划词书（按学习顺序）">
            <li v-for="segment in planSegments(plans.active)" :key="segment.bookId">{{ bookName(segment.bookId) }} · {{ segmentScope(segment) }}</li>
          </ol>
          <dl class="facts">
            <div><dt>范围</dt><dd>{{ scope(plans.active) }}</dd></div>
            <div><dt>每组词数</dt><dd>{{ plans.active.dailyNewWords }} 个</dd></div>
            <div><dt>总词数</dt><dd>{{ plans.active.totalWords }}</dd></div>
            <div><dt>开始日期</dt><dd>{{ plans.active.startDate }}</dd></div>
          </dl>
          <p v-if="teacherAdjusted" class="teacher-note">老师在 {{ teacherAdjusted }}调整了这个计划</p>
          <p v-if="teacherControlled" class="hint">老师控制的计划可以追加词书或单元、提高每组词数；删除、换书和调整顺序请联系老师。</p>
          <p class="hint">背单词每天持续进行。新词学完后用已学词补足，想学新内容就追加词书或单元。</p>
        </article>
        <form class="card" @submit.prevent="save">
          <h3>{{ plans.active ? '调整计划' : '设置日常背单词' }}</h3>
          <p v-if="!plans.active" class="hint">选择词书和每组词数，开始日常背单词。</p>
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
          <fieldset :disabled="loading || saving">
            <legend>每组词数</legend>
            <div class="daily">
              <button type="button" class="stepper" aria-label="减少每组词数" :disabled="dailyNewWords <= dailyMin" @click="adjust(-1)">−</button>
              <input v-model.number="dailyNewWords" type="number" aria-label="每组词数" :min="dailyMin" max="200" required />
              <button type="button" class="stepper" aria-label="增加每组词数" :disabled="dailyNewWords >= 200" @click="adjust(1)">＋</button>
              <span class="unit-label">个 / 组</span>
            </div>
            <div class="presets"><button v-for="value in presets" :key="value" type="button" :class="{ active: dailyNewWords === value }" :disabled="value < dailyMin" @click="dailyNewWords = value">{{ value }}</button></div>
            <p v-if="estimateDays" class="hint">按每日 {{ dailyNewWords }} 个，约 {{ estimateDays }} 天学完所选范围的新词</p>
            <p v-if="teacherControlled && plans.active!.dailyNewWords === 200" class="hint">当前已达到每日 200 词上限。</p>
          </fieldset>
          <div class="actions">
            <button type="submit" class="primary" :disabled="!canSave">{{ saving ? '提交中…' : '保存设置' }}</button>
          </div>
        </form>
      </template>
    </template>
  </section>
</template>

<script setup lang="ts">

import { computed } from 'vue'
import VocabularyScopeBooks from '@shared/components/data/VocabularyScopeBooks.vue'
import { useAuth } from '../composables/useAuth'
import { useVocabularyPlans } from '../composables/useVocabularyPlans'
import type { VocabularyPlan, VocabularyPlanSegment } from '../types/vocabulary'
import { planSegments, teacherAdjustedDay } from '../types/vocabulary'
withDefaults(defineProps<{ embedded?: boolean }>(), { embedded: false })
const { isLoggedIn, showLogin, openStudentSelector } = useAuth()
const { studentId, books, units, plans, loading, saving, unitsLoading, unitsReady, unitsError, ready, error, notice,
  bookId, unitIds, dailyNewWords, teacherControlled, segments, segmentIndex, expansionValid, canSave,
  reload, selectBook, selectSegment, addSegment, removeSegment, retryUnits, toggleUnit, wholeBook, save } = useVocabularyPlans()
const presets = [10, 20, 30, 50]
const teacherAdjusted = computed(() => teacherAdjustedDay(plans.value.active?.teacherAdjustedAt))
const bookName = (id: string) => books.value.find(book => book.id === id)?.bookName ?? (id || '日常背单词')
const segmentScope = (segment: VocabularyPlanSegment) => segment.unitIds?.length ? segment.unitIds.map(id =>
  segment.bookId === bookId.value ? units.value.find(unit => unit.id === id)?.title ?? (id || '日常背单词') : id).join('、') : '整书'
const scope = (plan: VocabularyPlan) => planSegments(plan).length === 0 ? '未设置词书' : planSegments(plan).length > 1 ? `${planSegments(plan).length} 本书` : segmentScope(planSegments(plan)[0]!)
// The selected row shows its live edits; other rows show their saved drafts.
const rows = computed(() => segments.value.map((row, index) =>
  index === segmentIndex.value ? { ...row, bookId: bookId.value, unitIds: unitIds.value } : row))
// Teacher-controlled plans keep at least the current daily count (equal is allowed while expanding the books).
const dailyMin = computed(() => teacherControlled.value ? plans.value.active!.dailyNewWords : 1)
const adjust = (delta: number) => { dailyNewWords.value = Math.min(200, Math.max(dailyMin.value, (Number(dailyNewWords.value) || 0) + delta)) }
// Unit word counts are an upper bound: the server de-duplicates words shared across units.
const selectedWords = computed(() => units.value.filter(unit => !unitIds.value.length || unitIds.value.includes(unit.id))
  .reduce((sum, unit) => sum + unit.wordCount, 0))
const estimateDays = computed(() => !plans.value.active && unitsReady.value && selectedWords.value > 0 && dailyNewWords.value >= 1
  ? Math.ceil(selectedWords.value / dailyNewWords.value) : 0)
</script>

<style scoped>
.vocabulary-plans { width: 100%; display: flex; flex-direction: column; gap: 12px; color: var(--color-text-primary); }
.heading.compact { justify-content: flex-end; }
.heading { display: flex; align-items: center; justify-content: space-between; gap: 12px; }
h2 { font-size: 17px; font-weight: 600; } h3 { font-size: 16px; font-weight: 600; }
p { line-height: 1.6; color: var(--color-text-secondary); font-size: 14px; }
.card { display: flex; flex-direction: column; gap: 14px; padding: 20px; background: var(--color-surface-elevated); border: 1px solid var(--color-border); border-radius: var(--radius-lg); box-shadow: var(--shadow-rest); }
.empty { align-items: flex-start; }
.hint { font-size: 12px; color: var(--color-text-tertiary); }
.loading { font-size: 12px; color: var(--color-text-tertiary); text-align: center; }
.message { display: flex; align-items: center; justify-content: space-between; gap: 12px; padding: 10px 14px; font-size: 13px; color: var(--color-accent-blue); background: var(--color-accent-blue-bg); border: 1px solid var(--color-accent-blue-border); border-radius: var(--radius-md); }
.message.error { color: var(--color-accent-red); background: var(--color-accent-red-bg); border-color: var(--color-accent-red-border); }
.message button { padding: 6px 12px; font-size: 12px; }
.badges { display: flex; flex-wrap: wrap; gap: 6px; }
.badge { padding: 2px 10px; font-size: 12px; font-weight: 500; color: var(--color-text-secondary); background: var(--color-surface-subtle); border-radius: var(--radius-full); }
.badge.active { color: var(--color-accent-green); background: var(--color-accent-green-bg); }
.badge[data-teacher] { color: var(--color-accent-blue); background: var(--color-accent-blue-bg); }
.plan-summary h3 { font-size: 20px; }
.teacher-note { font-size: 13px; color: var(--color-accent-blue); }
.facts { display: grid; grid-template-columns: repeat(auto-fit, minmax(120px, 1fr)); gap: 12px; }
.facts dt { font-size: 12px; color: var(--color-text-tertiary); } .facts dd { margin-top: 2px; font-size: 14px; font-weight: 500; overflow-wrap: anywhere; }
fieldset { display: flex; flex-direction: column; gap: 12px; min-width: 0; padding: 0; border: none; border-top: 1px solid var(--color-border-subtle); padding-top: 14px; }
legend { padding: 0; margin-bottom: 4px; font-size: 14px; font-weight: 600; float: left; width: 100%; }
input[type="number"] { font: inherit; font-size: 14px; padding: 8px 10px; min-width: 0; background: var(--color-surface); color: var(--color-text-primary); border: 1px solid var(--color-border); border-radius: var(--radius-sm); }
legend + * { clear: both; }
.hint.warn { color: var(--color-accent-red); }
.plan-books { margin: 0; padding-left: 20px; font-size: 13px; color: var(--color-text-secondary); overflow-wrap: anywhere; }
.daily { display: flex; align-items: center; gap: 8px; }
.daily input { width: 88px; text-align: center; font-size: 18px; font-weight: 600; }
.unit-label { font-size: 13px; color: var(--color-text-tertiary); }
.presets { display: flex; flex-wrap: wrap; gap: 6px; }
.presets button { padding: 6px 14px; border-radius: var(--radius-full); font-size: 13px; }
.presets button.active { background: var(--color-brand); border-color: var(--color-brand); color: var(--color-surface-elevated); }
button { font: inherit; font-size: 14px; border: 1px solid var(--color-border); border-radius: var(--radius-md); background: var(--color-surface-elevated); color: var(--color-text-primary); padding: 10px 16px; cursor: pointer; transition: border-color 0.2s var(--ease-out-quart), background 0.2s var(--ease-out-quart); }
button:hover:not(:disabled) { border-color: var(--color-border-hover); } button:disabled { opacity: 0.5; cursor: default; }
button.stepper { width: 40px; height: 40px; padding: 0; font-size: 18px; }
button.primary { background: var(--color-brand); border-color: var(--color-brand); color: var(--color-surface-elevated); font-weight: 600; }
button.primary:hover:not(:disabled) { background: var(--color-brand-light); }
button.danger { color: var(--color-accent-red); border-color: var(--color-accent-red-border); background: var(--color-surface-elevated); }
button.danger:hover:not(:disabled) { background: var(--color-accent-red-bg); border-color: var(--color-accent-red-border); }
button.link { padding: 4px 8px; border: none; background: transparent; font-size: 12px; color: var(--color-text-tertiary); }
button.link:hover:not(:disabled) { color: var(--color-text-primary); }
.actions { display: flex; flex-wrap: wrap; gap: 10px; }
.actions .primary { flex: 1; min-height: 46px; }
@media (max-width: 480px) { .card { padding: 16px; } }
</style>
