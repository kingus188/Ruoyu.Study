<template>
  <section class="vocabulary-overview" aria-label="学生背单词概览">
    <header class="overview-header"><h2>背单词 · {{ selectedStudent?.name || '学生概览' }}</h2><button type="button" @click="$emit('close')">关闭概览</button></header>
    <p v-if="!isLoggedIn" class="state-note">请先登录</p>
    <p v-else-if="!hasEnglish" class="state-note">需英语学科授权才能查看背单词概览</p>
    <p v-else-if="!selectedStudent" class="state-note">请选择学生后查看背单词概览</p>
    <div v-else class="overview-layout">
      <div class="overview-main">
        <div v-if="overviewError" class="read-error" role="alert">
          {{ overviewError }}<span v-if="overview"> · 未刷新，以下为上次成功读取的数据</span>
          <button type="button" :disabled="overviewLoading" @click="loadOverview">重试概览</button>
        </div>
        <p v-if="overviewLoading" class="state-note" role="status">正在读取词汇概览…</p>
        <template v-if="overview">
          <div class="card summary-card">
            <div class="metrics">
              <div class="metric"><span class="metric-label">系统内词汇量 · 已掌握</span><strong>{{ overview.vocabularySize }}<small>词</small></strong></div>
              <div class="metric accent"><span class="metric-label">全部到期复习</span><strong>{{ overview.dueReviews }}<small>个</small></strong></div>
            </div>
            <div class="stage-bar" aria-label="记忆阶段分布"><span v-for="stage in stageSegments" :key="stage.key" :class="stage.key" :style="{ width: `${stage.width}%` }" :aria-label="`${stage.label} ${stage.count}`"></span></div>
            <dl class="stages"><div><dt>新词</dt><dd>{{ overview.stages.new }}</dd></div><div><dt>学习中</dt><dd>{{ overview.stages.learning }}</dd></div><div><dt>熟悉</dt><dd>{{ overview.stages.familiar }}</dd></div><div><dt>掌握</dt><dd>{{ overview.stages.mastered }}</dd></div></dl>
            <p v-if="overview.stages.learning + overview.stages.familiar + overview.stages.mastered === 0" class="hint">暂无历史记忆卡</p>
            <p class="note scope-note"><InfoIcon />新词仅统计当前计划范围；其他阶段来自全部学习历史。四阶段相加不代表计划总词数。系统内词汇量不是真实词汇量估算。</p>
            <p v-if="overview.plan" class="hint">当前计划：{{ planBooksLabel(overview.plan) }} · 每日 {{ overview.plan.dailyNewWords }} 词 · 共 {{ overview.plan.totalWords }} 词</p>
            <p v-else class="hint">当前学生没有进行中的计划，历史统计仍保留。</p>
          </div>

          <div v-if="overview.plan" class="card plan-card">
            <div class="plan-book">
              <span class="book-cover" aria-hidden="true"><small>RUOYU · VOCAB</small><span>{{ coverLabel(bookName(overview.plan)) }}</span></span>
              <div class="plan-book-copy">
                <div class="plan-heading">
                  <span class="plan-overline">当前计划</span>
                  <span class="pill accent">{{ overview.plan.controller === 'Teacher' ? '教师安排' : '学生自控' }}</span>
                  <span class="pill ok">{{ vocabPlanStatusLabel('Active', stats && !stats.missing ? stats.learningProgress : null) }}</span>
                </div>
                <h3>{{ bookName(overview.plan) }}<small v-if="bookNameMissing(overview.plan)">（书名暂不可用，显示编号）</small></h3>
                <p class="plan-sub">{{ planScopeNames(overview.plan) }}<template v-if="overview.plan.startDate"> · 开始于 {{ dayLabel(overview.plan.startDate) }}</template></p>
                <ol v-if="planSegments(overview.plan).length > 1" class="plan-books" aria-label="计划词书（按学习顺序）"><li v-for="label in segmentLabels(overview.plan)" :key="label">{{ label }}</li></ol>
              </div>
            </div>
            <p v-if="loading" class="hint" role="status">统计加载中…</p>
            <p v-if="error" class="read-error inline" role="alert">{{ error }}<span v-if="stats"> · 未刷新，保留上次数据</span> <button type="button" :disabled="loading" @click="refresh">重试统计</button></p>
            <p v-if="stats?.missing" class="hint">计划不存在</p>
            <div v-else-if="stats" class="plan-progress">
              <div v-if="planSegments(overview.plan).length" class="meter-head"><span>学习进度</span><b>{{ stats.learnedWords }} / {{ stats.totalWords }} 词 · {{ percent(stats.learningProgress) }}</b></div>
              <div v-if="planSegments(overview.plan).length" class="meter-track"><i :style="{ width: `${Math.min(100, stats.learningProgress * 100)}%` }"></i></div>
              <p class="meta-row">打卡 {{ stats.checkInDays }} / {{ stats.elapsedDays }} 天 · 打卡率 {{ percent(stats.checkInRate) }} · 此前计划已学 {{ stats.previouslyLearnedWords }} 词</p>
            </div>
            <dl class="plan-facts">
              <div><dt>每组词数</dt><dd>{{ overview.plan.dailyNewWords }} 词</dd></div>
              <div><dt>范围</dt><dd>{{ planScopeSummary(overview.plan) }}</dd></div>
              <div><dt>控制方</dt><dd>{{ overview.plan.controller === 'Teacher' ? '教师' : '学生' }}</dd></div>
              <div><dt>计划总词数</dt><dd>{{ overview.plan.totalWords }}</dd></div>
            </dl>
            <button type="button" class="primary-action block" @click="$emit('adjust-plan', overview.plan.id)">
              <svg width="14" height="14" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.8" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true"><path d="M12 20h9"/><path d="M16.5 3.5a2.1 2.1 0 0 1 3 3L7 19l-4 1 1-4Z"/></svg>
              查看 / 调整计划
            </button>
            <small v-if="overview.plan.controller === 'Student'" class="hint">学生自建的计划，调整后转为由你控制，学生之后只能追加范围或调高每组词数</small>
          </div>
          <div v-else class="card no-plan">
            <h3>没有进行中的计划</h3>
            <p class="hint">设置每日词数和可选的新词范围，背单词持续进行</p>
            <button type="button" class="primary-action" @click="$emit('create-task')">设置日常背单词</button>
          </div>
        </template>
        <p v-if="catalogError" class="read-error" role="alert">{{ catalogError }} <button type="button" :disabled="catalogLoading" @click="refreshCatalog">重试词书名称</button></p>
        <VocabularyErrorProne />
      </div>

      <aside class="overview-aside">
        <div v-if="planError" class="read-error" role="alert">
          最近计划{{ planError }}<span v-if="plans"> · 未刷新，保留上次数据</span>
          <button type="button" :disabled="planLoading" @click="loadPlan">重试计划</button>
        </div>
        <p v-if="planLoading" class="state-note" role="status">正在读取最近计划…</p>
        <div v-if="recentPlan" class="card recent-plan">
          <div class="plan-book">
            <span class="book-cover muted" aria-hidden="true"><small>RUOYU · VOCAB</small><span>{{ coverLabel(bookName(recentPlan)) }}</span></span>
            <div class="plan-book-copy">
              <span class="plan-overline">最近结束的计划 · {{ recentPlan.status === 'Completed' ? '已完成' : '已结束' }}</span>
              <h3>{{ bookName(recentPlan) }}<small v-if="bookNameMissing(recentPlan)">（书名暂不可用，显示编号）</small></h3>
              <p class="plan-sub">{{ planBooksLabel(recentPlan) }} · 每日 {{ recentPlan.dailyNewWords }} 词 · 总词数 {{ recentPlan.totalWords }} · {{ recentPlan.controller === 'Teacher' ? '教师控制' : '学生控制' }}</p>
            </div>
          </div>
        </div>
        <p v-else-if="plans && !plans.active && !overview?.plan" class="card hint">没有历史计划</p>
        <div class="card tip-card">
          <span class="plan-overline">教学提示</span>
          <p>背单词每天持续进行。优先复习到期词，不足时用未到期已学词补足；新词范围可以不设置。教师可以调整学习设置或交还管理权，学习和打卡记录保留。</p>
        </div>
        <p class="note"><InfoIcon />系统内词汇量为已掌握的词数（含短语）；到期复习按卡片计数，含旧计划与范围外的卡。统计不写学习记录。</p>
      </aside>
    </div>
  </section>
</template>

<script setup lang="ts">
import { computed, h } from 'vue'
import { useVocabularyPlanStats } from '@/composables/useVocabularyPlanStats'
import VocabularyErrorProne from '@/components/VocabularyErrorProne.vue'
import { useVocabularyPlanCatalog } from '@/composables/useVocabularyPlanCatalog'
import { useVocabularyOverview } from '@/composables/useVocabularyOverview'
import { planSegments, vocabPlanStatusLabel, type VocabPlan } from '@/composables/useVocabulary'
defineEmits<{ close: []; 'adjust-plan': [planId: string]; 'create-task': [] }>()
const { overview, plans, recentPlan, overviewError, planError, overviewLoading, planLoading,
  hasEnglish, isLoggedIn, selectedStudent, loadOverview, loadPlan, refresh: refreshOverview } = useVocabularyOverview()
const { stats, error, loading, refresh } = useVocabularyPlanStats(computed(() => overview.value?.plan?.id), computed(() => hasEnglish.value))
const { bookName, bookNameMissing, unitNames, segmentLabels, catalogError, catalogLoading, refreshCatalog } = useVocabularyPlanCatalog(
  computed(() => [overview.value?.plan ?? null, recentPlan.value]),
  computed(() => isLoggedIn.value && hasEnglish.value ? selectedStudent.value?.id ?? null : null))
const InfoIcon = () => h('svg', { width: 14, height: 14, viewBox: '0 0 24 24', fill: 'none', stroke: 'currentColor', 'stroke-width': 1.8, 'stroke-linecap': 'round', 'stroke-linejoin': 'round', 'aria-hidden': 'true' }, [h('circle', { cx: 12, cy: 12, r: 9 }), h('path', { d: 'M12 11v5M12 8h.01' })])
const percent = (value: number) => `${Number((value * 100).toFixed(1))}%`
const planScopeNames = (plan: VocabPlan) => !planSegments(plan).length ? '只复习已学词' : plan.unitIds?.length ? unitNames(plan).join(' · ') : '整本书'
const planBooksLabel = (plan: VocabPlan) => planSegments(plan).length > 1 ? segmentLabels(plan).join('；') : `${bookName(plan)} · ${planScopeNames(plan)}`
const planScopeSummary = (plan: VocabPlan) => {
  const segments = planSegments(plan)
  if (!segments.length) return '只复习已学词'
  if (segments.length > 1) return `${segments.length} 本书`
  return plan.unitIds?.length ? `${plan.unitIds.length} 个单元` : '整本书'
}
const dayLabel = (value: string) => {
  const [y, m, d] = value.slice(0, 10).split('-').map(Number)
  return y && m && d ? `${y}年${m}月${d}日` : value
}
// Two short lines for the drawn book cover, e.g. "八年级上" / "核心词汇".
const coverLabel = (title: string) => {
  const text = title.replace(/^人教版/, '').replace(/[（(].*?[)）]/g, '').replace(/\s/g, '')
  return text.length > 8 ? `${text.slice(0, 4)}\n${text.slice(4, 8)}` : text.length > 4 ? `${text.slice(0, Math.ceil(text.length / 2))}\n${text.slice(Math.ceil(text.length / 2))}` : text
}
const stageSegments = computed(() => {
  const stages = overview.value?.stages
  if (!stages) return []
  const total = stages.new + stages.learning + stages.familiar + stages.mastered
  return [{ key: 'new', label: '新词', count: stages.new }, { key: 'learning', label: '学习中', count: stages.learning },
    { key: 'familiar', label: '熟悉', count: stages.familiar }, { key: 'mastered', label: '掌握', count: stages.mastered }]
    .map(stage => ({ ...stage, width: total ? stage.count / total * 100 : 0 }))
})
defineExpose({ refresh: async () => { await refreshOverview(); await refresh() } })
</script>

<style scoped>
.vocabulary-overview { color: var(--color-text-primary); }
.overview-header { display: flex; justify-content: space-between; align-items: center; gap: 12px; margin-bottom: 12px; }
.overview-header h2 { margin: 0; font-family: var(--font-display); font-size: 18px; font-weight: 600; }
button { padding: 7px 10px; border: 1px solid var(--color-border); border-radius: var(--radius-sm); color: var(--color-text-secondary); background: var(--color-surface); font: inherit; font-size: 12.5px; cursor: pointer; }
button:hover { background: var(--color-surface-subtle); } button:disabled { opacity: .6; cursor: default; }

.overview-layout { display: grid; grid-template-columns: minmax(0, 1fr); gap: 12px; align-items: start; }
.overview-main, .overview-aside { display: flex; flex-direction: column; gap: 12px; min-width: 0; }
@media (min-width: 1024px) {
  .overview-layout { grid-template-columns: minmax(0, 1.7fr) minmax(260px, 1fr); gap: 20px; }
}

.card { padding: 18px; border: 1px solid var(--color-border); border-radius: var(--radius-lg); background: var(--color-surface-elevated); box-shadow: var(--shadow-rest); }
p { margin: 0; line-height: 1.6; font-size: 13px; overflow-wrap: anywhere; }
.hint { color: var(--color-text-tertiary); font-size: 12px; }
.state-note { color: var(--color-text-tertiary); font-size: 13px; }
.note { display: flex; gap: 8px; padding: 11px 13px; border: 1px solid var(--color-border); border-radius: var(--radius-sm); background: color-mix(in srgb, var(--color-surface-subtle) 60%, transparent); color: var(--color-text-tertiary); font-size: 12px; line-height: 1.65; }
.note :deep(svg) { flex: none; margin-top: 3px; }

.summary-card { display: flex; flex-direction: column; gap: 12px; }
.metrics { display: grid; grid-template-columns: repeat(2, minmax(0, 1fr)); gap: 12px; }
.metric { display: flex; flex-direction: column; gap: 6px; min-width: 0; }
.metric-label { font-size: 12px; color: var(--color-text-tertiary); }
.metric strong { font-family: var(--font-display); font-size: 34px; font-weight: 500; line-height: 1; color: var(--color-text-primary); }
.metric.accent strong { color: var(--color-brand); }
.metric strong small { margin-left: 4px; font-family: var(--font-sans); font-size: 12px; color: var(--color-text-tertiary); }
.stage-bar { display: flex; gap: 2px; height: 9px; overflow: hidden; border-radius: var(--radius-full); background: var(--color-surface-subtle); }
.stage-bar span { display: block; height: 100%; }
.stage-bar .new { background: #d9c9ad; }
.stage-bar .learning { background: #b48b57; }
.stage-bar .familiar { background: #6d927e; }
.stage-bar .mastered { background: var(--color-brand); }
.stages { display: grid; grid-template-columns: repeat(4, minmax(0, 1fr)); gap: 8px; margin: 0; }
.stages dt { display: flex; align-items: center; gap: 5px; color: var(--color-text-tertiary); font-size: 11.5px; }
.stages dt::before { content: ''; width: 7px; height: 7px; border-radius: 50%; background: #d9c9ad; }
.stages > div:nth-child(2) dt::before { background: #b48b57; }
.stages > div:nth-child(3) dt::before { background: #6d927e; }
.stages > div:nth-child(4) dt::before { background: var(--color-brand); }
.stages dd { margin: 3px 0 0; font-family: var(--font-mono); font-size: 14px; }

.plan-card, .no-plan { display: flex; flex-direction: column; gap: 12px; }
.plan-book { display: flex; align-items: center; gap: 13px; min-width: 0; }
.plan-book-copy { flex: 1; min-width: 0; }
.plan-heading { display: flex; flex-wrap: wrap; align-items: center; gap: 6px; }
.plan-overline { font-size: 11px; letter-spacing: 0.04em; color: var(--color-text-muted); }
.plan-heading .plan-overline { margin-right: auto; }
.plan-book h3 { margin: 4px 0 0; font-family: var(--font-display); font-size: 17px; font-weight: 600; line-height: 1.4; overflow-wrap: anywhere; }
.plan-book h3 small { display: block; font-family: var(--font-sans); font-size: 11px; font-weight: 400; color: var(--color-text-muted); }
.plan-sub { margin-top: 2px; font-size: 12px; color: var(--color-text-tertiary); }
.plan-books { margin: 6px 0 0; padding-left: 18px; font-size: 12px; color: var(--color-text-secondary); overflow-wrap: anywhere; }
.pill { display: inline-flex; align-items: center; height: 21px; padding: 0 8px; border: 1px solid var(--color-border); border-radius: var(--radius-full); font-size: 11px; white-space: nowrap; color: var(--color-text-secondary); background: var(--color-surface); }
.pill.accent { border-color: var(--color-accent-blue-border); background: var(--color-accent-blue-bg); color: var(--color-accent-blue); }
.pill.ok { border-color: var(--color-accent-green-border); background: var(--color-accent-green-bg); color: var(--color-accent-green); }

.book-cover { position: relative; flex: none; display: flex; flex-direction: column; justify-content: flex-end; width: 48px; height: 62px; padding: 8px 5px; overflow: hidden; border-radius: 4px 7px 7px 4px; background: linear-gradient(145deg, #2f6350, #20473c); color: #f9f4e8; box-shadow: 3px 4px 10px -5px rgba(32, 43, 38, 0.6), inset 2px 0 0 rgba(0, 0, 0, 0.15); }
.book-cover.muted { background: linear-gradient(145deg, #5b5478, #3e3a57); }
.book-cover::after { content: ''; position: absolute; inset: 4px; border: 1px solid rgba(249, 244, 232, 0.22); border-radius: 2px 4px 4px 2px; }
.book-cover span { position: relative; z-index: 1; font-family: var(--font-display); font-size: 9px; line-height: 1.35; text-align: center; letter-spacing: 0.04em; white-space: pre-line; }
.book-cover small { position: absolute; top: 7px; left: 0; right: 0; z-index: 1; font-family: var(--font-mono); font-size: 5px; letter-spacing: 0.1em; text-align: center; color: rgba(249, 244, 232, 0.45); }

.plan-progress { display: flex; flex-direction: column; gap: 7px; }
.meter-head { display: flex; align-items: baseline; justify-content: space-between; gap: 8px; font-size: 12px; color: var(--color-text-secondary); }
.meter-head b { font-family: var(--font-mono); font-size: 11.5px; font-weight: 500; }
.meter-track { height: 6px; overflow: hidden; border-radius: var(--radius-full); background: var(--color-surface-subtle); }
.meter-track i { display: block; height: 100%; border-radius: inherit; background: var(--color-brand); }
.meta-row { font-size: 11.5px; color: var(--color-text-tertiary); }
.plan-facts { display: grid; grid-template-columns: repeat(4, minmax(0, 1fr)); gap: 10px 14px; margin: 0; padding-top: 12px; border-top: 1px dashed var(--color-border); }
.plan-facts dt { font-size: 11px; color: var(--color-text-muted); }
.plan-facts dd { margin: 3px 0 0; font-size: 13.5px; }
.primary-action { color: var(--paper-high); background: var(--color-brand); border-color: var(--color-brand); font-weight: 600; }
.primary-action:hover { background: var(--color-brand-light); }
.primary-action.block { display: flex; align-items: center; justify-content: center; gap: 6px; width: 100%; height: 42px; font-size: 14px; }
.no-plan { align-items: flex-start; }
.no-plan h3 { margin: 0; font-family: var(--font-display); font-size: 17px; font-weight: 600; }

.recent-plan .plan-book h3 { font-size: 15px; }
.tip-card { display: flex; flex-direction: column; gap: 8px; }
.tip-card p { font-size: 12.5px; line-height: 1.75; color: var(--color-text-secondary); }

.read-error { padding: 10px 12px; border-radius: var(--radius-sm); background: var(--color-accent-orange-bg); color: var(--color-accent-orange); font-size: 13px; }
.read-error button { margin-left: 8px; }
.read-error.inline { padding: 8px 10px; font-size: 12px; }

@media (max-width: 1023px) {
  .plan-facts { grid-template-columns: repeat(2, minmax(0, 1fr)); }
}
@media (max-width: 480px) {
  .card { padding: 15px; }
  .stages { grid-template-columns: repeat(2, minmax(0, 1fr)); }
  .metric strong { font-size: 30px; }
}
</style>
