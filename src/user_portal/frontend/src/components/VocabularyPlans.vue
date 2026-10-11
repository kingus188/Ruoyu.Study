<template>
  <section class="vocabulary-plans" aria-labelledby="vocabulary-title">
    <div class="heading"><h2 id="vocabulary-title">背单词 · 学习计划</h2><button v-if="studentId" :disabled="loading || saving" @click="reload">刷新</button></div>
    <p v-if="!isLoggedIn">登录后选择词书，建立自己的词汇学习计划。<button @click="showLogin()">登录</button></p>
    <p v-else-if="!studentId">请先选择关联学生。<button @click="openStudentSelector">选择学生</button></p>
    <template v-else>
      <p v-if="loading" role="status">正在读取计划…</p>
      <p v-if="error" role="alert" class="error">{{ error }} <button :disabled="loading || saving" @click="reload">重试</button></p>
      <p v-if="notice" role="status">{{ notice }}</p>
      <template v-if="ready">
        <article v-if="plans.active" class="plan-summary">
          <h3>进行中计划</h3>
          <p>词书：{{ bookName(plans.active.bookId) }}</p>
          <p>范围：{{ scope(plans.active) }} · 每日 {{ plans.active.dailyNewWords }} 个新词</p>
          <p>控制方：{{ teacherControlled ? '老师' : '学生' }} · 开始日期 {{ plans.active.startDate }}</p>
          <p v-if="teacherControlled">老师控制的计划只能提高每日数量；换书、改范围和结束计划请联系老师。</p>
        </article>
        <p v-else>还没有进行中计划，选择词书开始创建。</p>
        <form @submit.prevent="save">
          <fieldset :disabled="loading || saving || teacherControlled">
            <legend>{{ plans.active ? '调整词书和范围' : '选择词书和范围' }}</legend>
            <div class="filters">
              <label>分类<select v-model="category"><option value="">全部</option><option v-for="value in values('category')" :key="value">{{ value }}</option></select></label>
              <label>学段<select v-model="educationLevel"><option value="">全部</option><option v-for="value in values('educationLevel')" :key="value">{{ value }}</option></select></label>
              <label>年级<select v-model="grade"><option value="">全部</option><option v-for="value in values('grade')" :key="value">{{ value }}</option></select></label>
            </div>
            <label>词书<select aria-label="词书" :value="bookId" @change="selectBook(($event.target as HTMLSelectElement).value)"><option value="">请选择</option><option v-if="bookId && !filteredBooks.some(book => book.id === bookId)" :value="bookId">{{ bookName(bookId) }}（当前选择）</option><option v-for="book in filteredBooks" :key="book.id" :value="book.id">{{ book.bookName }}</option></select></label>
            <p v-if="!books.length">暂无可用词书。</p><p v-else-if="!filteredBooks.length">没有符合筛选条件的词书。</p>
            <p v-if="unitsLoading">正在读取单元…</p>
            <p v-else-if="bookId && !units.length">暂无单元，可选择整书。</p>
            <p>不勾选单元表示整书；所选单元按勾选顺序学习。</p>
            <div class="units"><label v-for="unit in units" :key="unit.id"><input v-model="unitIds" type="checkbox" :value="unit.id" :disabled="unitsLoading" />{{ unit.number }} · {{ unit.title || '单元' }}（{{ unit.wordCount }} 词）</label></div>
          </fieldset>
          <label>每日新词数量<input v-model.number="dailyNewWords" type="number" :min="teacherControlled ? Math.min(201, plans.active!.dailyNewWords + 1) : 1" max="200" required :disabled="loading || saving" /></label>
          <p v-if="teacherControlled && plans.active!.dailyNewWords === 200">当前已达到每日 200 词上限。</p>
          <div class="actions"><button type="submit" :disabled="saving || loading || unitsLoading || !bookId || (!teacherControlled && !unitsReady) || (teacherControlled && dailyNewWords <= plans.active!.dailyNewWords)">{{ saving ? '提交中…' : plans.active ? '保存计划' : '创建计划' }}</button><button v-if="plans.active && !teacherControlled" type="button" :disabled="saving || loading || unitsLoading" @click="showEndConfirm = true">结束计划</button></div>
        </form>
        <article v-if="plans.latestFinished" class="plan-summary">
          <h3>最近{{ plans.latestFinished.status === 'Completed' ? '已完成' : '已结束' }}计划</h3>
          <p>词书：{{ bookName(plans.latestFinished.bookId) }}</p><p>范围：{{ scope(plans.latestFinished) }} · 每日 {{ plans.latestFinished.dailyNewWords }} 个新词</p><p>控制方：{{ plans.latestFinished.controller === 'Teacher' ? '老师' : '学生' }} · 开始日期 {{ plans.latestFinished.startDate }}</p>
        </article>
      </template>
    </template>
    <ConfirmDialog :visible="showEndConfirm" title="结束词汇计划" description="结束后不能再修改此计划，已有学习记录会保留。" confirm-text="结束计划" @confirm="confirmEnd" @cancel="showEndConfirm = false" />
  </section>
</template>

<script setup lang="ts">
import { ref, watch } from 'vue'
import ConfirmDialog from '@shared/components/common/ConfirmDialog.vue'
import { useAuth } from '../composables/useAuth'
import { useVocabularyPlans } from '../composables/useVocabularyPlans'
import type { VocabularyPlan } from '../types/vocabulary'
const { isLoggedIn, showLogin, openStudentSelector } = useAuth()
const { studentId, books, units, plans, loading, saving, unitsLoading, unitsReady, ready, error, notice,
  bookId, unitIds, dailyNewWords, category, educationLevel, grade, teacherControlled,
  filteredBooks, values, reload, selectBook, save, end } = useVocabularyPlans()
const showEndConfirm = ref(false)
watch(studentId, () => { showEndConfirm.value = false }, { flush: 'sync' })
const bookName = (id: string) => books.value.find(book => book.id === id)?.bookName ?? id
const scope = (plan: VocabularyPlan) => plan.unitIds?.length ? plan.unitIds.map(id =>
  plan.bookId === bookId.value ? units.value.find(unit => unit.id === id)?.title ?? id : id).join('、') : '整书'
const confirmEnd = () => { showEndConfirm.value = false; void end() }
</script>

<style scoped>
.vocabulary-plans { width: 100%; max-width: 600px; padding: 20px; background: var(--color-surface-elevated); border: 1px solid var(--color-border); border-radius: var(--radius-lg); color: var(--color-text-primary); box-shadow: var(--shadow-rest); }
.heading, .actions { display: flex; align-items: center; justify-content: space-between; gap: 12px; }
h2 { font-size: 20px; } h3 { font-size: 16px; } p { line-height: 1.6; color: var(--color-text-secondary); } .error { color: var(--color-accent-red); }
.plan-summary { margin-block: 16px; padding: 16px; background: var(--color-surface-subtle); border-radius: var(--radius-md); }
fieldset { border: 1px solid var(--color-border); border-radius: var(--radius-md); margin-block: 16px; min-width: 0; }
label { display: flex; flex-direction: column; gap: 6px; margin-block: 12px; font-size: 14px; }
.filters { display: grid; grid-template-columns: repeat(3, minmax(0, 1fr)); gap: 8px; }
input, select { padding: 10px; background: var(--color-surface); color: var(--color-text-primary); border: 1px solid var(--color-border); border-radius: var(--radius-sm); min-width: 0; }
.units label { flex-direction: row; align-items: center; }
button { background: var(--color-brand); color: var(--color-surface-elevated); border: 0; padding: 10px 14px; border-radius: var(--radius-sm); cursor: pointer; transition: background 0.2s var(--ease-out-quart); }
button:hover { background: var(--color-brand-light); } button:disabled { opacity: 0.55; cursor: default; } .actions { justify-content: flex-start; flex-wrap: wrap; }
</style>
