<template>
  <section class="vocabulary-overview" aria-label="学生背单词概览">
    <header><h2>背单词 · {{ selectedStudent?.name || '学生概览' }}</h2><button type="button" @click="$emit('close')">关闭概览</button></header>
    <p v-if="!isLoggedIn">请先登录</p>
    <p v-else-if="!hasEnglish">需英语学科授权才能查看背单词概览</p>
    <p v-else-if="!selectedStudent">请选择学生后查看背单词概览</p>
    <template v-else>
      <div v-if="overviewError" class="read-error" role="alert">
        {{ overviewError }}<span v-if="overview"> · 未刷新，以下为上次成功读取的数据</span>
        <button type="button" :disabled="overviewLoading" @click="loadOverview">重试概览</button>
      </div>
      <p v-if="overviewLoading" role="status">正在读取词汇概览…</p>
      <template v-if="overview">
        <div class="summary-grid">
          <div><span>系统内词汇量</span><strong>{{ overview.vocabularySize }}</strong><small>已掌握的词数，含短语</small></div>
          <div><span>全部到期复习</span><strong>{{ overview.dueReviews }}</strong><small>卡片数，含旧计划与范围外卡</small></div>
        </div>
        <dl class="stages"><div><dt>新词</dt><dd>{{ overview.stages.new }}</dd></div><div><dt>学习中</dt><dd>{{ overview.stages.learning }}</dd></div><div><dt>熟悉</dt><dd>{{ overview.stages.familiar }}</dd></div><div><dt>掌握</dt><dd>{{ overview.stages.mastered }}</dd></div></dl>
        <p class="scope-note">新词仅统计当前计划范围；其他阶段来自全部学习历史。四阶段相加不代表计划总词数。系统内词汇量不是真实词汇量估算。</p>
        <div v-if="overview.plan" class="plan-summary">
          <h3>当前计划 · 进行中</h3>
          <VocabularyPlanStatistics :stats="stats" :error="error" :loading="loading" @retry="refresh" />
          <dl><div><dt>词书</dt><dd>{{ overview.plan.bookId }}</dd></div><div><dt>范围</dt><dd>{{ overview.plan.unitIds?.length ? `${overview.plan.unitIds.length} 个单元` : '整本书' }}</dd></div><div><dt>每日新词</dt><dd>{{ overview.plan.dailyNewWords }}</dd></div><div><dt>计划总词数</dt><dd>{{ overview.plan.totalWords }}</dd></div><div><dt>控制方</dt><dd>{{ overview.plan.controller === 'Teacher' ? '教师' : '学生' }}</dd></div></dl>
          <div class="plan-actions">
            <button type="button" class="primary-action" @click="$emit('adjust-plan', overview.plan.id)">调整计划</button>
            <small v-if="overview.plan.controller === 'Student'">学生自建的计划，调整后仍由学生管理</small>
          </div>
        </div>
        <div v-else class="no-plan">
          <p>没有进行中的计划</p>
          <button type="button" class="primary-action" @click="$emit('create-task')">去新建任务</button>
          <small>在作业本“新建任务 → 背单词”中为学生指派计划</small>
        </div>
        <p v-if="overview.stages.learning + overview.stages.familiar + overview.stages.mastered === 0" class="scope-note">暂无历史记忆卡</p>
        <p class="scope-note">概览日期：{{ overview.localDate }} · 请求快照：{{ overview.requestNow }}</p>
        <button type="button" :disabled="overviewLoading" @click="loadOverview">刷新概览</button>
      </template>
      <div v-if="planError" class="read-error" role="alert">
        最近计划{{ planError }}<span v-if="plans"> · 未刷新，保留上次数据</span>
        <button type="button" :disabled="planLoading" @click="loadPlan">重试计划</button>
      </div>
      <p v-if="planLoading" role="status">正在读取最近计划…</p>
      <div v-if="recentPlan" class="plan-summary">
        <h3>最近结束的计划 · {{ recentPlan.status === 'Completed' ? '已完成' : '已结束' }}</h3>
        <p>{{ recentPlan.bookId }} · {{ recentPlan.unitIds?.length ? `${recentPlan.unitIds.length} 个单元` : '整本书' }} · 每日 {{ recentPlan.dailyNewWords }} 词 · 总词数 {{ recentPlan.totalWords }} · {{ recentPlan.controller === 'Teacher' ? '教师控制' : '学生控制' }}</p>
      </div>
      <p v-else-if="plans && !plans.active && !overview?.plan" class="scope-note">没有历史计划</p>
      <VocabularyErrorProne />
    </template>
  </section>
</template>

<script setup lang="ts">
import { computed } from 'vue'
import { useVocabularyPlanStats } from '@/composables/useVocabularyPlanStats'
import VocabularyPlanStatistics from './VocabularyPlanStatistics.vue'
import VocabularyErrorProne from '@/components/VocabularyErrorProne.vue'
import { useVocabularyOverview } from '@/composables/useVocabularyOverview'
defineEmits<{ close: []; 'adjust-plan': [planId: string]; 'create-task': [] }>()
const { overview, plans, recentPlan, overviewError, planError, overviewLoading, planLoading,
  hasEnglish, isLoggedIn, selectedStudent, loadOverview, loadPlan, refresh: refreshOverview } = useVocabularyOverview()
const { stats, error, loading, refresh } = useVocabularyPlanStats(computed(() => overview.value?.plan?.id), computed(() => hasEnglish.value))
defineExpose({ refresh: async () => { await refreshOverview(); await refresh() } })
</script>

<style scoped>
.vocabulary-overview { margin: 12px 0; padding: 18px; border: 1px solid var(--color-border); border-radius: var(--radius-lg); background: var(--color-surface-elevated); color: var(--color-text-primary); }
header { display: flex; justify-content: space-between; align-items: center; gap: 12px; }
h2 { font-size: 16px; margin: 0; } h3 { font-size: 14px; }
p { line-height: 1.6; font-size: 13px; overflow-wrap: anywhere; }
button { padding: 7px 10px; border: 1px solid var(--color-border); border-radius: var(--radius-sm); color: var(--color-text-secondary); background: var(--color-surface); cursor: pointer; }
button:hover { background: var(--color-surface-subtle); } button:disabled { opacity: .6; cursor: default; }
.summary-grid { display: grid; grid-template-columns: repeat(2, minmax(0, 1fr)); gap: 12px; margin-top: 16px; }
.summary-grid > div { display: flex; flex-direction: column; gap: 5px; padding: 12px; border-radius: var(--radius-md); background: var(--color-surface-subtle); }
.summary-grid span { font-size: 13px; } strong { font-size: 28px; } small, .scope-note { color: var(--color-text-tertiary); font-size: 12px; }
.stages { display: grid; grid-template-columns: repeat(4, minmax(0, 1fr)); gap: 8px; margin-top: 16px; }
dt { color: var(--color-text-tertiary); font-size: 12px; } dd { margin: 5px 0 0; overflow-wrap: anywhere; }
.plan-summary { border-top: 1px solid var(--color-border); margin-top: 14px; padding-top: 8px; }
.plan-summary dl { display: flex; flex-wrap: wrap; gap: 12px 20px; }
.plan-actions, .no-plan { display: flex; flex-wrap: wrap; align-items: center; gap: 8px 12px; margin-top: 10px; }
.no-plan { border-top: 1px solid var(--color-border); padding-top: 8px; }
.no-plan p { margin: 0; flex-basis: 100%; }
.primary-action { color: var(--color-surface-elevated); background: var(--color-brand); border-color: var(--color-brand); }
.primary-action:hover { background: var(--color-brand-light); }
.read-error { margin-top: 14px; padding: 10px; border-radius: var(--radius-sm); background: var(--color-accent-orange-bg); color: var(--color-accent-orange); font-size: 13px; }
.read-error button { margin-left: 8px; }
@media (max-width: 480px) { .vocabulary-overview { padding: 14px; } .stages { grid-template-columns: repeat(2, minmax(0, 1fr)); } }
</style>
