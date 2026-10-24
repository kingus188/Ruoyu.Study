<template>
  <section class="vocabulary-plans" aria-labelledby="vocabulary-title">
    <div class="heading" :class="{ compact: embedded }"><h2 v-if="!embedded" id="vocabulary-title">学习计划</h2><button v-if="studentId" class="link" :disabled="loading || saving" @click="reload">刷新</button></div>
    <div v-if="!isLoggedIn" class="card empty"><p>登录后选择词书，建立自己的词汇学习计划。</p><button class="primary" @click="showLogin()">登录</button></div>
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
            <div><dt>每日新词</dt><dd>{{ plans.active.dailyNewWords }} 个</dd></div>
            <div><dt>总词数</dt><dd>{{ plans.active.totalWords }}</dd></div>
            <div><dt>开始日期</dt><dd>{{ plans.active.startDate }}</dd></div>
          </dl>
          <p v-if="teacherAdjusted" class="teacher-note">老师在 {{ teacherAdjusted }}调整了这个计划</p>
          <p v-if="teacherControlled" class="hint">老师控制的计划可以追加词书或单元、提高每日新词；删除、换书、调整顺序和结束计划请联系老师。</p>
          <p class="hint">新词学完后计划不会结束，每天继续复习到期词；想学新内容就追加词书或单元。</p>
        </article>
        <form class="card" @submit.prevent="save">
          <h3>{{ plans.active ? '调整计划' : '创建新计划' }}</h3>
          <p v-if="!plans.active" class="hint">还没有进行中计划，选择词书开始创建。</p>
          <div class="segments" aria-label="计划词书">
            <p class="segments-title">学习顺序<small>学完一本再学下一本</small></p>
            <ol>
              <li v-for="(row, index) in segments" :key="index" class="segment" :class="{ active: index === segmentIndex }">
                <button type="button" class="segment-pick" :aria-pressed="index === segmentIndex" :disabled="loading || saving" @click="selectSegment(index)">
                  <span class="order" aria-hidden="true">{{ index + 1 }}</span>
                  <span class="segment-name">{{ rowBook(index) ? bookName(rowBook(index)) : '请选择词书' }}<small>{{ rowScope(index) }}<template v-if="row.locked"> · 老师安排</template></small></span>
                </button>
                <button v-if="!row.locked && segments.length > 1" type="button" class="link" :disabled="loading || saving" :aria-label="`移除第 ${index + 1} 本书`" @click="removeSegment(index)">移除</button>
              </li>
            </ol>
            <button type="button" class="link add-book" :disabled="loading || saving || !bookId || books.length <= segments.length" @click="addSegment">＋ 追加词书</button>
          </div>
          <fieldset :disabled="loading || saving || currentLocked">
            <legend><span class="step">1</span>选择词书</legend>
            <div class="filters">
              <label>分类<select v-model="category"><option value="">全部</option><option v-for="value in values('category')" :key="value">{{ value }}</option></select></label>
              <label>学段<select v-model="educationLevel"><option value="">全部</option><option v-for="value in values('educationLevel')" :key="value">{{ value }}</option></select></label>
              <label>年级<select v-model="grade"><option value="">全部</option><option v-for="value in values('grade')" :key="value">{{ value }}</option></select></label>
            </div>
            <div v-if="bookChoices.length" class="books" role="radiogroup" aria-label="词书">
              <label v-for="book in bookChoices" :key="book.id" class="choice book" :class="{ active: book.id === bookId }">
                <input type="radio" name="vocabulary-book" :value="book.id" :checked="book.id === bookId" :disabled="usedElsewhere(book.id)" @change="selectBook(book.id)" />
                <span class="book-name">{{ book.bookName }}<small v-if="!filteredBooks.some(item => item.id === book.id)">（当前选择）</small><small v-else-if="usedElsewhere(book.id)">（已在计划中）</small></span>
                <span v-if="bookTags(book).length" class="tags"><span v-for="tag in bookTags(book)" :key="tag">{{ tag }}</span></span>
                <span v-if="book.description" class="book-desc">{{ book.description }}</span>
              </label>
            </div>
            <p v-if="!books.length" class="hint">暂无可用词书。</p><p v-else-if="!filteredBooks.length" class="hint">没有符合筛选条件的词书。</p>
          </fieldset>
          <fieldset v-if="bookId" :disabled="loading || saving || wholeBookLocked">
            <legend><span class="step">2</span>选择单元</legend>
            <div class="units-head"><p class="hint">{{ wholeBookLocked ? '老师安排了整本书。' : currentLocked ? '可以在老师安排的单元后追加单元，或改为整本书。' : '不勾选单元表示整书；所选单元按勾选顺序学习。' }}</p><button type="button" class="link" :disabled="!unitIds.length" @click="unitIds = []">{{ currentLocked ? '改为整本书' : '清空，学整书' }}</button></div>
            <p v-if="unitsLoading" class="loading">正在读取单元…</p>
            <p v-else-if="!units.length" class="hint">暂无单元，可选择整书。</p>
            <div class="units">
              <label v-for="unit in units" :key="unit.id" class="choice unit" :class="{ active: unitIds.includes(unit.id) }">
                <input v-model="unitIds" type="checkbox" :value="unit.id" :disabled="unitsLoading || lockedUnit(unit.id)" />
                <span class="order" aria-hidden="true">{{ unitIds.includes(unit.id) ? unitIds.indexOf(unit.id) + 1 : '' }}</span>
                <span class="unit-title">{{ unit.number }} · {{ unit.title || '单元' }}</span>
                <span class="unit-count">{{ unit.wordCount }} 词</span>
              </label>
            </div>
            <p v-if="unitsReady && units.length" class="summary">{{ unitIds.length ? `已选 ${unitIds.length} 个单元` : '整书' }} · 约 {{ selectedWords }} 词</p>
            <p v-if="teacherControlled && !expansionValid" class="hint warn" role="alert">老师安排的单元不能取消或调整顺序，只能在后面追加。</p>
          </fieldset>
          <fieldset :disabled="loading || saving">
            <legend><span class="step">{{ bookId ? 3 : 2 }}</span>每日新词</legend>
            <div class="daily">
              <button type="button" class="stepper" aria-label="减少每日新词" :disabled="dailyNewWords <= dailyMin" @click="adjust(-1)">−</button>
              <input v-model.number="dailyNewWords" type="number" aria-label="每日新词数量" :min="dailyMin" max="200" required />
              <button type="button" class="stepper" aria-label="增加每日新词" :disabled="dailyNewWords >= 200" @click="adjust(1)">＋</button>
              <span class="unit-label">个 / 天</span>
            </div>
            <div class="presets"><button v-for="value in presets" :key="value" type="button" :class="{ active: dailyNewWords === value }" :disabled="value < dailyMin" @click="dailyNewWords = value">{{ value }}</button></div>
            <p v-if="estimateDays" class="hint">按每日 {{ dailyNewWords }} 个，约 {{ estimateDays }} 天学完所选范围的新词</p>
            <p v-if="teacherControlled && plans.active!.dailyNewWords === 200" class="hint">当前已达到每日 200 词上限。</p>
          </fieldset>
          <div class="actions">
            <button type="submit" class="primary" :disabled="!canSave">{{ saving ? '提交中…' : plans.active ? '保存计划' : '创建计划' }}</button>
            <button v-if="plans.active && !teacherControlled" type="button" class="danger" :disabled="saving || loading || unitsLoading" @click="showEndConfirm = true">结束计划</button>
          </div>
        </form>
        <article v-if="plans.latestFinished" class="card plan-summary finished">
          <div class="badges"><span class="badge">最近{{ plans.latestFinished.status === 'Completed' ? '已完成' : '已结束' }}计划</span><span class="badge">{{ plans.latestFinished.controller === 'Teacher' ? '老师控制' : '学生控制' }}</span></div>
          <h3>{{ planSegments(plans.latestFinished).map(segment => bookName(segment.bookId)).join('、') }}</h3>
          <dl class="facts">
            <div><dt>范围</dt><dd>{{ scope(plans.latestFinished) }}</dd></div>
            <div><dt>每日新词</dt><dd>{{ plans.latestFinished.dailyNewWords }} 个</dd></div>
            <div><dt>开始日期</dt><dd>{{ plans.latestFinished.startDate }}</dd></div>
          </dl>
        </article>
      </template>
    </template>
    <ConfirmDialog :visible="showEndConfirm" title="结束词汇计划" description="结束后不能再修改此计划，已有学习记录会保留。" confirm-text="结束计划" @confirm="confirmEnd" @cancel="showEndConfirm = false" />
  </section>
</template>

<script setup lang="ts">

import { computed, ref, watch } from 'vue'
import ConfirmDialog from '@shared/components/common/ConfirmDialog.vue'
import { useAuth } from '../composables/useAuth'
import { useVocabularyPlans } from '../composables/useVocabularyPlans'
import type { VocabularyBook, VocabularyPlan, VocabularyPlanSegment } from '../types/vocabulary'
import { planSegments, teacherAdjustedDay } from '../types/vocabulary'
withDefaults(defineProps<{ embedded?: boolean }>(), { embedded: false })
const { isLoggedIn, showLogin, openStudentSelector } = useAuth()
const { studentId, books, units, plans, loading, saving, unitsLoading, unitsReady, ready, error, notice,
  bookId, unitIds, dailyNewWords, category, educationLevel, grade, teacherControlled,
  segments, segmentIndex, currentLocked, wholeBookLocked, lockedUnit, usedElsewhere, expansionValid, canSave,
  filteredBooks, values, reload, selectBook, selectSegment, addSegment, removeSegment, save, end } = useVocabularyPlans()
const showEndConfirm = ref(false)
const presets = [10, 20, 30, 50]
watch(studentId, () => { showEndConfirm.value = false }, { flush: 'sync' })
const teacherAdjusted = computed(() => teacherAdjustedDay(plans.value.active?.teacherAdjustedAt))
const bookName = (id: string) => books.value.find(book => book.id === id)?.bookName ?? id
const bookTags = (book: VocabularyBook) => [book.category, book.educationLevel, book.grade].filter((tag): tag is string => !!tag)
// Keep the current selection visible even when the filters hide it.
const bookChoices = computed(() => {
  const selected = books.value.find(book => book.id === bookId.value)
  return selected && !filteredBooks.value.includes(selected) ? [selected, ...filteredBooks.value] : filteredBooks.value
})
const segmentScope = (segment: VocabularyPlanSegment) => segment.unitIds?.length ? segment.unitIds.map(id =>
  segment.bookId === bookId.value ? units.value.find(unit => unit.id === id)?.title ?? id : id).join('、') : '整书'
const scope = (plan: VocabularyPlan) => planSegments(plan).length > 1 ? `${planSegments(plan).length} 本书` : segmentScope(planSegments(plan)[0]!)
// The selected row shows its live edits; other rows show their saved drafts.
const rowBook = (index: number) => index === segmentIndex.value ? bookId.value : segments.value[index]?.bookId ?? ''
const rowScope = (index: number) => {
  const ids = index === segmentIndex.value ? unitIds.value : segments.value[index]?.unitIds ?? []
  return ids.length ? `${ids.length} 个单元` : '整书'
}
// Teacher-controlled plans keep at least the current daily count (equal is allowed while expanding the books).
const dailyMin = computed(() => teacherControlled.value ? plans.value.active!.dailyNewWords : 1)
const adjust = (delta: number) => { dailyNewWords.value = Math.min(200, Math.max(dailyMin.value, (Number(dailyNewWords.value) || 0) + delta)) }
// Unit word counts are an upper bound: the server de-duplicates words shared across units.
const selectedWords = computed(() => units.value.filter(unit => !unitIds.value.length || unitIds.value.includes(unit.id))
  .reduce((sum, unit) => sum + unit.wordCount, 0))
const estimateDays = computed(() => !plans.value.active && unitsReady.value && selectedWords.value > 0 && dailyNewWords.value >= 1
  ? Math.ceil(selectedWords.value / dailyNewWords.value) : 0)
const confirmEnd = () => { showEndConfirm.value = false; void end() }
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
.finished { opacity: 0.8; box-shadow: none; background: var(--color-surface-subtle); }
fieldset { display: flex; flex-direction: column; gap: 12px; min-width: 0; padding: 0; border: none; border-top: 1px solid var(--color-border-subtle); padding-top: 14px; }
legend { display: flex; align-items: center; gap: 8px; padding: 0; margin-bottom: 4px; font-size: 14px; font-weight: 600; float: left; width: 100%; }
legend + * { clear: both; }
.step { display: inline-flex; align-items: center; justify-content: center; width: 20px; height: 20px; font-size: 12px; color: var(--color-surface-elevated); background: var(--color-brand); border-radius: var(--radius-full); }
.filters { display: grid; grid-template-columns: repeat(3, minmax(0, 1fr)); gap: 8px; }
.filters label { display: flex; flex-direction: column; gap: 4px; font-size: 12px; color: var(--color-text-tertiary); }
select, input[type="number"] { font: inherit; font-size: 14px; padding: 8px 10px; min-width: 0; background: var(--color-surface); color: var(--color-text-primary); border: 1px solid var(--color-border); border-radius: var(--radius-sm); }
.books { display: grid; grid-template-columns: repeat(auto-fill, minmax(200px, 1fr)); gap: 8px; max-height: 360px; overflow-y: auto; }
.choice { position: relative; display: flex; cursor: pointer; border: 1px solid var(--color-border); border-radius: var(--radius-md); background: var(--color-surface-elevated); transition: border-color 0.2s var(--ease-out-quart), background 0.2s var(--ease-out-quart); }
.choice:hover { border-color: var(--color-border-hover); }
.choice.active { border-color: var(--color-brand); background: var(--color-surface-subtle); box-shadow: 0 0 0 1px var(--color-brand); }
.choice input { position: absolute; opacity: 0; pointer-events: none; }
.choice:has(input:focus-visible) { outline: 2px solid var(--color-brand); outline-offset: 2px; }
fieldset:disabled .choice { cursor: default; opacity: 0.6; }
.book { flex-direction: column; gap: 6px; padding: 12px 14px; }
.book-name { font-size: 14px; font-weight: 600; } .book-name small { font-weight: 400; color: var(--color-text-tertiary); }
.tags { display: flex; flex-wrap: wrap; gap: 4px; } .tags span { padding: 1px 8px; font-size: 11px; color: var(--color-text-secondary); background: var(--color-surface-subtle); border-radius: var(--radius-full); }
.book-desc { font-size: 12px; color: var(--color-text-tertiary); line-height: 1.5; }
.units-head { display: flex; align-items: center; justify-content: space-between; gap: 8px; }
.units-head button { flex-shrink: 0; white-space: nowrap; }
.units { display: grid; grid-template-columns: repeat(auto-fill, minmax(160px, 1fr)); gap: 8px; max-height: 320px; overflow-y: auto; }
.unit { align-items: center; gap: 8px; padding: 10px 12px; font-size: 13px; }
.order { flex-shrink: 0; display: inline-flex; align-items: center; justify-content: center; width: 20px; height: 20px; font-size: 11px; font-weight: 600; border: 1px solid var(--color-border-hover); border-radius: var(--radius-full); color: var(--color-surface-elevated); }
.unit.active .order { background: var(--color-brand); border-color: var(--color-brand); }
.unit-title { flex: 1; min-width: 0; overflow-wrap: anywhere; } .unit-count { flex-shrink: 0; font-size: 12px; color: var(--color-text-tertiary); }
.summary { font-size: 13px; font-weight: 500; color: var(--color-text-primary); }
.hint.warn { color: var(--color-accent-red); }
.plan-books { margin: 0; padding-left: 20px; font-size: 13px; color: var(--color-text-secondary); overflow-wrap: anywhere; }
.segments { display: flex; flex-direction: column; gap: 8px; }
.segments-title { display: flex; align-items: baseline; gap: 8px; font-size: 14px; font-weight: 600; color: var(--color-text-primary); }
.segments-title small { font-size: 12px; font-weight: 400; color: var(--color-text-tertiary); }
.segments ol { list-style: none; margin: 0; padding: 0; display: flex; flex-direction: column; gap: 6px; }
.segment { display: flex; align-items: center; gap: 8px; min-width: 0; }
.segment-pick { flex: 1; min-width: 0; display: flex; align-items: center; gap: 10px; padding: 8px 12px; text-align: left; }
.segment.active .segment-pick { border-color: var(--color-brand); box-shadow: 0 0 0 1px var(--color-brand); }
.segment .order { color: var(--color-surface-elevated); background: var(--color-brand); border-color: var(--color-brand); }
.segment-name { flex: 1; min-width: 0; font-size: 14px; font-weight: 500; overflow-wrap: anywhere; }
.segment-name small { display: block; font-size: 12px; font-weight: 400; color: var(--color-text-tertiary); }
.add-book { align-self: flex-start; }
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
@media (max-width: 480px) { .card { padding: 16px; } .filters { grid-template-columns: 1fr 1fr 1fr; gap: 6px; } .books { grid-template-columns: 1fr; } }
</style>
