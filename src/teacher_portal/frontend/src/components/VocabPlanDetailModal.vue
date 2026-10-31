<template>
  <BaseDrawer :visible="visible" max-width="560px" drawer-class="vocab-plan-drawer" @close="handleClose">
    <template #header>
      <CloseButton variant="floating" @click="handleClose" />
    </template>

    <div class="modal-title-section">
      <h2 class="modal-title">背单词计划</h2>
      <p class="modal-subtitle">{{ studentName || '学习设置' }}</p>
    </div>

    <div v-if="loading" class="empty-hint">计划加载中...</div>
    <div v-else-if="!plan" class="empty-hint vocab-error-hint">
      {{ loadError || '计划不存在或已失效' }}
      <button v-if="loadError" type="button" class="secondary-btn" @click="loadPlan">重试计划</button>
    </div>

    <template v-else>
      <p v-if="loadError" role="alert">{{ loadError }} · 未刷新，保留上次数据 <button type="button" class="secondary-btn" @click="loadPlan">重试计划</button></p>
      <!-- 概览 -->
      <div class="plan-card">
        <div class="plan-book">
          <span class="book-cover" aria-hidden="true"><small>RUOYU · VOCAB</small><span>{{ coverLabel(bookDisplayName) }}</span></span>
          <div class="plan-book-copy">
            <div class="plan-pills">
              <span class="controller-pill">{{ plan.controller === 'Teacher' ? '教师控制' : '学生自控' }}</span>
              <span class="plan-status-pill" :class="planStatusClass">{{ planStatusLabel }}</span>
            </div>
            <h3>{{ bookDisplayName }}<small v-if="plan && bookNameMissing(plan)">书名暂不可用，显示编号</small></h3>
            <p class="plan-sub">{{ !planSegments(plan).length ? '未设置词书' : plan.unitIds && plan.unitIds.length > 0 ? unitNames(plan).join(' · ') : '整本书' }}<template v-if="studentName"> · {{ studentName }}</template></p>
            <ol v-if="planSegments(plan).length > 1" class="plan-books" aria-label="计划词书（按学习顺序）">
              <li v-for="label in segmentLabels(plan)" :key="label">{{ label }}</li>
            </ol>
          </div>
        </div>

        <p v-if="statsLoading" class="plan-hint" role="status">统计加载中…</p>
        <p v-if="statsError" class="vocab-error-hint" role="alert">{{ statsError }}<span v-if="stats"> · 未刷新，保留上次数据</span> <button type="button" class="secondary-btn" :disabled="statsLoading" @click="refreshStats">重试统计</button></p>
        <p v-if="stats?.missing" class="plan-hint">计划不存在</p>
        <div v-else-if="stats" class="plan-progress">
          <div v-if="planSegments(plan).length" class="meter-head"><span>学习进度</span><b>{{ stats.learnedWords }} / {{ stats.totalWords }} 词 · {{ percent(stats.learningProgress) }}</b></div>
          <div v-if="planSegments(plan).length" class="meter-track"><i :style="{ width: `${Math.min(100, stats.learningProgress * 100)}%` }"></i></div>
          <p class="meta-row">打卡 {{ stats.checkInDays }} / {{ stats.elapsedDays }} 天 · 打卡率 {{ percent(stats.checkInRate) }} · 此前计划已学 {{ stats.previouslyLearnedWords }} 词</p>
        </div>

        <dl class="plan-facts">
          <div><dt>每组词数</dt><dd>{{ plan.dailyNewWords }} 词</dd></div>
          <div><dt>计划总词数</dt><dd>{{ plan.totalWords ?? '—' }}</dd></div>
          <div><dt>开始日期</dt><dd>{{ plan.startDate ? dayLabel(plan.startDate) : '—' }}</dd></div>
          <div><dt>控制方</dt><dd>{{ plan.controller === 'Teacher' ? '教师' : '学生' }}</dd></div>
        </dl>
        <p v-if="catalogError" class="vocab-error-hint" role="alert">{{ catalogError }} <button type="button" class="secondary-btn" :disabled="catalogLoading" @click="refreshCatalog">重试词书名称</button></p>
        <p class="controller-note">
          <svg width="14" height="14" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.8" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true"><circle cx="12" cy="12" r="9"/><path d="M12 11v5M12 8h.01"/></svg>
          <span v-if="isStudentControlled">这是学生自己建的计划。你调整后计划转为由你控制，学生之后只能追加词书或单元、调高每组词数，不能缩小范围。</span>
          <span v-else>这是教师控制的计划。学生只能追加词书或单元、调高每组词数；撤销指派会把计划交还学生。</span>
        </p>
        <!-- 学生自建的计划不是教师指派的，没有可撤销的指派 -->
        <p v-if="isActive && !isStudentControlled && !editing" class="revoke-row">
          <button type="button" class="revoke-link" :disabled="actionBusy" @click="showRevokeConfirm = true">撤销指派</button>
          <span>将学习设置的控制权归还学生</span>
        </p>
      </div>

      <!-- 修改参数 -->
      <div v-if="isActive && editing" class="form-section edit-section">
        <div class="section-label">
          <span>调整计划</span>
          <span class="section-hint">按学生的学习节奏调整</span>
        </div>

        <template v-if="editing">
          <p v-if="isStudentControlled" class="transfer-note" role="note">保存后计划转为由你控制，不会新建作业。</p>
          <VocabScopeEditor
            :key="editEpoch"
            :books="editBooks"
            :books-loading="catalogLoading && !editBooks.length"
            :books-error="editBooks.length ? '' : catalogError"
            :initial-segments="originalSegments"
            :initial-daily="plan?.dailyNewWords ?? null"
            :disabled="saving"
            @change="editScope = $event"
            @retry-books="refreshCatalog"
          />
        </template>
      </div>
    </template>

    <!-- Daily routines remain active; edit their settings or release teacher control. -->
    <template v-if="plan && isActive && !loading" #footer>
      <template v-if="editing">
        <button type="button" class="footer-btn secondary" :disabled="saving" @click="cancelEdit">取消</button>
        <button type="button" class="footer-btn primary" :disabled="!canSaveEdit || saving" @click="saveEdit">
          {{ saving ? '保存中...' : '保存修改' }}
        </button>
      </template>
      <template v-else>
        <button type="button" class="footer-btn primary" :disabled="actionBusy" @click="startEdit">
          <svg width="15" height="15" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.8" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true"><path d="M4 21v-7M4 10V3M12 21v-9M12 8V3M20 21v-5M20 12V3M1 14h6M9 8h6M17 16h6"/></svg>
          调整计划
        </button>
      </template>
    </template>

    <ConfirmDialog
      :visible="showRevokeConfirm"
      title="撤销指派"
      description="将学习设置的控制权交还学生，学习和打卡记录保留。是否继续？"
      icon="warning"
      :confirm-disabled="actionBusy"
      :confirm-loading-text="'撤销中...'"
      confirm-text="撤销指派"
      confirm-btn-class="danger"
      @confirm="executeRevoke"
      @cancel="showRevokeConfirm = false"
    />
  </BaseDrawer>
</template>

<script setup lang="ts">
import { ref, computed, watch, onUnmounted } from 'vue'
import { useAuth } from '@/composables/useAuth'
import { useVocabularyPlanCatalog } from '@/composables/useVocabularyPlanCatalog'
import { useVocabularyPlanStats } from '@/composables/useVocabularyPlanStats'
import {
  useVocabulary,
  getVocabErrorMessage,
  planSegments,
  vocabPlanStatusLabel,
  type VocabPlan,
  type VocabPlanSegment,
  type VocabScopeValue,
} from '@/composables/useVocabulary'
import { useToast } from '@shared/composables/useToast'
import BaseDrawer from '@shared/components/data/BaseDrawer.vue'
import CloseButton from '@shared/components/common/CloseButton.vue'
import ConfirmDialog from '@shared/components/common/ConfirmDialog.vue'
import VocabScopeEditor from './VocabScopeEditor.vue'

const props = defineProps<{
  visible: boolean
  planId: string | null
  studentId?: string | null
  studentName?: string | null
  /** 打开后计划加载完成即进入编辑（背单词概览“调整计划”入口）。 */
  startEditing?: boolean
}>()

const emit = defineEmits<{
  close: []
  changed: []
}>()

const { showToast } = useToast()
const { fetchPlansByIds, updateVocabPlan, revokeVocabAssignment } =
  useVocabulary()

const { isLoggedIn, selectedStudent } = useAuth()
const { stats, error: statsError, loading: statsLoading, refresh: refreshStats } = useVocabularyPlanStats(computed(() => props.planId), computed(() => props.visible))
let loadController: AbortController | null = null
let loadGeneration = 0
// Refreshing reads does not change which detail context owns an operation lock.
let contextGeneration = 0
let disposed = false
const invalidatePlan = () => { contextGeneration++; loadGeneration++; loadController?.abort(); loadController = null; loading.value = false; plan.value = null; loadError.value = ''; editing.value = false; saving.value = false; actionBusy.value = false; showRevokeConfirm.value = false }
const loading = ref(false)
const loadError = ref('')
const plan = ref<VocabPlan | null>(null)
const actionBusy = ref(false)

const showRevokeConfirm = ref(false)

// Edit state
const editing = ref(false)
const saving = ref(false)
const { books: editBooks, bookNameMissing, unitNames, segmentBookName, segmentLabels, catalogError, catalogLoading, refreshCatalog } = useVocabularyPlanCatalog(
  computed(() => [plan.value]), computed(() => props.visible && isLoggedIn.value ? props.studentId ?? selectedStudent.value?.id ?? null : null))
// The settings form's current content; each edit session starts a new form from the saved plan.
const editScope = ref<VocabScopeValue | null>(null)
const editEpoch = ref(0)

const isActive = computed(() => plan.value?.status === 'Active')
const isStudentControlled = computed(() => plan.value?.controller === 'Student')
// Opening from the overview enters the editor once per opened plan, after the first successful load.
let autoEditPending = false

// Plans never complete on their own; a finished scope reads "新词已学完 · 复习中" (ADR-0019 continuous plans).
const planStatusLabel = computed(() =>
  vocabPlanStatusLabel(plan.value?.status, stats.value && !stats.value.missing ? stats.value.learningProgress : null) || '未知')

const planStatusClass = computed(() => plan.value?.status === 'Active' ? 'active' : '')

const percent = (value: number) => `${Number((value * 100).toFixed(1))}%`
const dayLabel = (value: string) => {
  const [y, m, d] = value.slice(0, 10).split('-').map(Number)
  return y && m && d ? `${y}年${m}月${d}日` : value
}
// Two short lines for the drawn book cover, e.g. "八年级上" / "核心词汇".
const coverLabel = (title: string) => {
  const text = title.replace(/^人教版/, '').replace(/[（(].*?[)）]/g, '').replace(/\s/g, '')
  return text.length > 8 ? `${text.slice(0, 4)}\n${text.slice(4, 8)}` : text.length > 4 ? `${text.slice(0, Math.ceil(text.length / 2))}\n${text.slice(Math.ceil(text.length / 2))}` : text
}

const bookDisplayName = computed(() => {
  if (!plan.value) return ''
  const book = editBooks.value.find(b => b.id === plan.value?.bookId)
  return book?.bookName || plan.value.bookId || '日常背单词'
})

const originalSegments = computed<VocabPlanSegment[]>(() => plan.value ? planSegments(plan.value) : [])
const canSaveEdit = computed(() => !!editScope.value?.ready)

const loadPlan = async () => {
  const id = props.planId
  if (!id || !props.visible || !isLoggedIn.value || disposed) return
  loadController?.abort(); loadController = new AbortController()
  const signal = loadController.signal
  const generation = ++loadGeneration
  const student = props.studentId ?? selectedStudent.value?.id
  const current = () => !disposed && !signal.aborted && generation === loadGeneration && props.visible && props.planId === id && isLoggedIn.value && (props.studentId ?? selectedStudent.value?.id) === student
  loading.value = true
  loadError.value = ''
  try {
    const result = await fetchPlansByIds([id], signal)
    if (!current()) return
    if (result.success) {
      const loaded = result.data?.find(row => row.id.toLowerCase() === id.toLowerCase()) ?? null
      if (loaded && loaded.studentId.toLowerCase() !== student?.toLowerCase()) throw new Error('Invalid plan owner.')
      if (loaded && loaded.status !== 'Active') { plan.value = null; loadError.value = '当前学习设置不可用'; return }
      plan.value = loaded
      if (!loaded) loadError.value = '计划不存在'
      if (loaded && autoEditPending) {
        autoEditPending = false
        if (loaded.status === 'Active' && !editing.value) startEdit()
      }
    } else loadError.value = result.message || '计划加载失败'
  } catch { if (current()) loadError.value = '计划暂不可用，请重试' }
  finally { if (current()) loading.value = false }
}

watch(() => [props.visible, props.planId, props.studentId, props.startEditing, selectedStudent.value?.id, isLoggedIn.value] as const, () => {
  invalidatePlan()
  autoEditPending = !!props.startEditing
  if (props.visible && isLoggedIn.value) void loadPlan()
}, { flush: 'sync', immediate: true })
onUnmounted(() => { disposed = true; invalidatePlan() })

const startEdit = () => {
  if (!plan.value) return
  editScope.value = null
  editEpoch.value++
  editing.value = true
}

const cancelEdit = () => {
  editing.value = false
}

const saveEdit = async () => {
  if (!plan.value || !canSaveEdit.value || saving.value) return
  const generation = loadGeneration
  const operationGeneration = contextGeneration
  saving.value = true
  try {
    const scope = editScope.value!
    const payload: { version: number; bookId?: string; unitIds?: string[]; segments?: VocabPlanSegment[]; dailyNewWords?: number } = {
      version: plan.value.version,
      dailyNewWords: scope.dailyNewWords,
    }
    // 未改动的范围不发送范围字段，Student 保持原范围。
    if (scope.scopeChanged) {
      const [original] = originalSegments.value, [next] = scope.segments
      if (originalSegments.value.length === 1 && scope.segments.length === 1 && original && next) {
        // 单本书沿用兼容字段：换书才发送 bookId；unitIds 为空数组表示教师明确选择整本书。
        if (next.bookId !== original.bookId) payload.bookId = next.bookId
        payload.unitIds = next.unitIds ?? []
      } else {
        // More than one book: send the complete ordered list (null units = whole book).
        payload.segments = scope.segments
      }
    }

    const result = await updateVocabPlan(plan.value.id, payload)
    if (generation !== loadGeneration || disposed || !props.visible || !isLoggedIn.value) return
    if (result.success) {
      plan.value = result.data ?? plan.value
      editing.value = false
      showToast('计划参数已更新', 'success')
      emit('changed')
      await refreshStats()
    } else {
      showToast(result.message || '修改失败，请重试', 'warning')
      if (result.errorCode === 'VOCAB_PLAN_VERSION_CONFLICT') {
        // 计划被并发修改：重新拉取最新版本供教师基于新数据重试。
        await loadPlan()
        if (operationGeneration === contextGeneration && !disposed && props.visible && isLoggedIn.value) editing.value = false
      }
    }
  } catch {
    if (generation === loadGeneration && !disposed && props.visible && isLoggedIn.value) showToast('修改失败，请重试', 'warning')
  } finally {
    if (operationGeneration === contextGeneration) saving.value = false
  }
}


const executeRevoke = async () => {
  if (!plan.value || actionBusy.value) return
  const generation = loadGeneration
  const operationGeneration = contextGeneration
  actionBusy.value = true
  try {
    const result = await revokeVocabAssignment(plan.value.id)
    if (generation !== loadGeneration || disposed || !props.visible || !isLoggedIn.value) return
    if (result.success) {
      showToast('已撤销指派，计划控制权已归还学生', 'success')
      showRevokeConfirm.value = false
      emit('changed')
      emit('close')
    } else {
      showToast(getVocabErrorMessage(result.errorCode, result.message || '撤销失败，请重试'), 'warning')
    }
  } catch {
    if (generation === loadGeneration && !disposed && props.visible && isLoggedIn.value) showToast('操作失败，请重试', 'warning')
  } finally {
    if (operationGeneration === contextGeneration) actionBusy.value = false
  }
}

const handleClose = () => {
  invalidatePlan()
  emit('close')
}
</script>

<style scoped>
:global(.drawer-overlay > .drawer-container.vocab-plan-drawer) {
  width: min(560px, 100%);
  max-height: 90vh;
}

@media (min-width: 768px) {
  /* Specific enough to beat BaseDrawer's desktop width: auto. */
  :global(.drawer-overlay > .drawer-container.vocab-plan-drawer) {
    width: min(560px, calc(100vw - 48px));
  }
}

.modal-title-section {
  margin-bottom: 20px;
}

.modal-title {
  font-size: 20px;
  font-weight: 600;
  color: var(--color-text-primary);
  margin: 0 0 4px 0;
}

.modal-subtitle {
  font-size: 13px;
  color: var(--color-text-muted);
  margin: 0;
}

.empty-hint {
  font-size: 13px;
  color: var(--color-text-muted);
  padding: 16px 12px;
  text-align: center;
  background: var(--color-surface);
  border-radius: var(--radius-md);
  border: 1px dashed var(--color-border);
}

.vocab-error-hint {
  color: var(--color-accent-red);
}

.plan-books {
  margin: 6px 0 0;
  padding-left: 18px;
  font-size: 12px;
  color: var(--color-text-secondary);
  overflow-wrap: anywhere;
}

.transfer-note {
  margin: 0 0 12px;
  padding: 8px 10px;
  border-radius: var(--radius-sm);
  background: var(--color-accent-yellow-bg);
  color: var(--color-accent-yellow);
  font-size: 12px;
}







.segment-row.current .segment-select {
  border-color: var(--color-brand);
}







.plan-card {
  display: flex;
  flex-direction: column;
  gap: 14px;
  margin-bottom: 16px;
}

.plan-book {
  display: flex;
  align-items: center;
  gap: 13px;
  min-width: 0;
}

.plan-book-copy {
  flex: 1;
  min-width: 0;
}

.plan-pills {
  display: flex;
  justify-content: flex-end;
  gap: 6px;
}

.plan-book h3 {
  margin: 2px 0 0;
  font-family: var(--font-display);
  font-size: 18px;
  font-weight: 600;
  line-height: 1.4;
  overflow-wrap: anywhere;
}

.plan-book h3 small {
  display: block;
  font-family: var(--font-sans);
  font-size: 11px;
  font-weight: 400;
  color: var(--color-text-muted);
}

.plan-sub {
  margin: 2px 0 0;
  font-size: 12px;
  color: var(--color-text-tertiary);
}

.book-cover {
  position: relative;
  flex: none;
  display: flex;
  flex-direction: column;
  justify-content: flex-end;
  width: 48px;
  height: 62px;
  padding: 8px 5px;
  overflow: hidden;
  border-radius: 4px 7px 7px 4px;
  background: linear-gradient(145deg, #2f6350, #20473c);
  color: #f9f4e8;
  box-shadow: 3px 4px 10px -5px rgba(32, 43, 38, 0.6), inset 2px 0 0 rgba(0, 0, 0, 0.15);
}

.book-cover::after {
  content: '';
  position: absolute;
  inset: 4px;
  border: 1px solid rgba(249, 244, 232, 0.22);
  border-radius: 2px 4px 4px 2px;
}

.book-cover span {
  position: relative;
  z-index: 1;
  font-family: var(--font-display);
  font-size: 9px;
  line-height: 1.35;
  text-align: center;
  white-space: pre-line;
}

.book-cover small {
  position: absolute;
  top: 7px;
  left: 0;
  right: 0;
  z-index: 1;
  font-family: var(--font-mono);
  font-size: 5px;
  letter-spacing: 0.1em;
  text-align: center;
  color: rgba(249, 244, 232, 0.45);
}

.plan-hint {
  margin: 0;
  font-size: 12px;
  color: var(--color-text-tertiary);
}

.plan-progress {
  display: flex;
  flex-direction: column;
  gap: 7px;
}

.meter-head {
  display: flex;
  align-items: baseline;
  justify-content: space-between;
  gap: 8px;
  font-size: 12px;
  color: var(--color-text-secondary);
}

.meter-head b {
  font-family: var(--font-mono);
  font-size: 11.5px;
  font-weight: 500;
}

.meter-track {
  height: 6px;
  overflow: hidden;
  border-radius: var(--radius-full);
  background: var(--color-surface-subtle);
}

.meter-track i {
  display: block;
  height: 100%;
  border-radius: inherit;
  background: var(--color-brand);
}

.meta-row {
  margin: 0;
  font-size: 11.5px;
  color: var(--color-text-tertiary);
}

.plan-facts {
  display: grid;
  grid-template-columns: repeat(4, minmax(0, 1fr));
  gap: 10px 14px;
  margin: 0;
  padding-top: 12px;
  border-top: 1px dashed var(--color-border);
}

.plan-facts dt {
  font-size: 11px;
  color: var(--color-text-muted);
}

.plan-facts dd {
  margin: 3px 0 0;
  font-size: 13.5px;
  color: var(--color-text-primary);
}

.revoke-row {
  display: flex;
  align-items: baseline;
  gap: 10px;
  margin: 0;
  font-size: 12px;
  color: var(--color-text-muted);
}

.revoke-link {
  padding: 0;
  border: 0;
  background: transparent;
  color: var(--color-accent-red);
  font: inherit;
  font-size: 13px;
  font-weight: 600;
  cursor: pointer;
}

.revoke-link:hover:not(:disabled) {
  text-decoration: underline;
}

.revoke-link:disabled {
  opacity: 0.5;
  cursor: not-allowed;
}

.edit-section {
  padding-top: 14px;
  border-top: 1px dashed var(--color-border);
}

.footer-btn {
  display: inline-flex;
  align-items: center;
  justify-content: center;
  gap: 6px;
  flex: 1;
  height: 44px;
  border: 1px solid transparent;
  border-radius: var(--radius-sm);
  font: inherit;
  font-size: 14px;
  font-weight: 600;
  cursor: pointer;
}

.footer-btn.primary {
  border-color: var(--color-brand);
  background: var(--color-brand);
  color: var(--paper-high);
}

.footer-btn.primary:hover:not(:disabled) {
  background: var(--color-brand-light);
}

.footer-btn.secondary {
  border-color: var(--color-border-hover);
  background: var(--color-surface-elevated);
  color: var(--color-text-primary);
}

.footer-btn.danger {
  border-color: var(--color-accent-red-border);
  background: var(--color-accent-red-bg);
  color: var(--color-accent-red);
}

.footer-btn:disabled {
  opacity: 0.5;
  cursor: not-allowed;
}

@media (max-width: 600px) {
  .plan-facts { grid-template-columns: repeat(2, minmax(0, 1fr)); }
}

.plan-status-pill {
  padding: 2px 9px;
  border-radius: var(--radius-full);
  font-size: 11px;
  font-weight: 600;
}

.plan-status-pill.active {
  background: var(--color-accent-green-bg);
  color: var(--color-accent-green);
  border: 1px solid var(--color-accent-green-border);
}



.controller-note {
  display: flex;
  gap: 8px;
  margin: 0;
  padding: 10px 12px;
  font-size: 12px;
  line-height: 1.6;
  color: var(--color-text-tertiary);
  background: color-mix(in srgb, var(--color-surface-subtle) 60%, transparent);
  border: 1px solid var(--color-border);
  border-radius: var(--radius-sm);
}

.controller-note svg {
  flex: none;
  margin-top: 3px;
}

.controller-pill {
  padding: 2px 9px;
  border: 1px solid var(--color-accent-blue-border);
  border-radius: var(--radius-full);
  font-size: 11px;
  background: var(--color-accent-blue-bg);
  color: var(--color-accent-blue);
}

.form-section {
  margin-bottom: 16px;
}

.section-label {
  display: flex;
  align-items: center;
  justify-content: space-between;
  font-size: 13px;
  font-weight: 500;
  color: var(--color-text-secondary);
  margin-bottom: 8px;
}

.section-hint {
  font-size: 12px;
  color: var(--color-text-muted);
  font-weight: 400;
}
























@media (max-width: 480px) { .unit-chip-list { grid-template-columns: minmax(0, 1fr); } }





.secondary-btn {
  padding: 10px 16px;
  border-radius: var(--radius-sm);
  font-size: 14px;
  font-weight: 500;
  cursor: pointer;
  transition: all 0.2s var(--ease-out-quart);
  border: 1px solid transparent;
}

.secondary-btn {
  background: var(--color-surface);
  color: var(--color-text-secondary);
  border-color: var(--color-border);
  flex: 1;
}

.secondary-btn:hover:not(:disabled) {
  border-color: var(--color-border-hover);
}

.secondary-btn:disabled {
  opacity: 0.5;
  cursor: not-allowed;
}
</style>
