<template>
  <BaseDrawer :visible="visible" max-width="560px" drawer-class="vocab-plan-drawer" @close="handleClose">
    <template #header>
      <CloseButton variant="floating" @click="handleClose" />
    </template>

    <div class="modal-title-section">
      <h2 class="modal-title">背单词计划</h2>
      <p class="modal-subtitle">{{ taskTitle || studentName || '计划详情' }}</p>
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
            <p class="plan-sub">{{ plan.unitIds && plan.unitIds.length > 0 ? unitNames(plan).join(' · ') : '整本书' }}<template v-if="studentName"> · {{ studentName }}</template></p>
          </div>
        </div>

        <p v-if="statsLoading" class="plan-hint" role="status">统计加载中…</p>
        <p v-if="statsError" class="vocab-error-hint" role="alert">{{ statsError }}<span v-if="stats"> · 未刷新，保留上次数据</span> <button type="button" class="secondary-btn" :disabled="statsLoading" @click="refreshStats">重试统计</button></p>
        <p v-if="stats?.missing" class="plan-hint">计划不存在</p>
        <div v-else-if="stats" class="plan-progress">
          <div class="meter-head"><span>学习进度</span><b>{{ stats.learnedWords }} / {{ stats.totalWords }} 词 · {{ percent(stats.learningProgress) }}</b></div>
          <div class="meter-track"><i :style="{ width: `${Math.min(100, stats.learningProgress * 100)}%` }"></i></div>
          <p class="meta-row">打卡 {{ stats.checkInDays }} / {{ stats.elapsedDays }} 天 · 打卡率 {{ percent(stats.checkInRate) }} · 此前计划已学 {{ stats.previouslyLearnedWords }} 词</p>
        </div>

        <dl class="plan-facts">
          <div><dt>每日新词</dt><dd>{{ plan.dailyNewWords }} 词</dd></div>
          <div><dt>计划总词数</dt><dd>{{ plan.totalWords ?? '—' }}</dd></div>
          <div><dt>开始日期</dt><dd>{{ plan.startDate ? dayLabel(plan.startDate) : '—' }}</dd></div>
          <div><dt>控制方</dt><dd>{{ plan.controller === 'Teacher' ? '教师' : '学生' }}</dd></div>
        </dl>
        <p v-if="catalogError" class="vocab-error-hint" role="alert">{{ catalogError }} <button type="button" class="secondary-btn" :disabled="catalogLoading" @click="refreshCatalog">重试词书名称</button></p>
        <p class="controller-note">
          <svg width="14" height="14" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.8" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true"><circle cx="12" cy="12" r="9"/><path d="M12 11v5M12 8h.01"/></svg>
          <span v-if="isStudentControlled">这是学生自己建的计划，调整后仍由学生管理，学生也可以再改。</span>
          <span v-else>这是教师安排的计划。调整参数不会改变控制方；撤销指派会把计划交还学生。</span>
        </p>
        <!-- 学生自建的计划不是教师指派的，没有可撤销的指派 -->
        <p v-if="isActive && !isStudentControlled && !editing" class="revoke-row">
          <button type="button" class="revoke-link" :disabled="actionBusy" @click="showRevokeConfirm = true">撤销指派</button>
          <span>移除作业并将计划控制权归还学生</span>
        </p>
      </div>

      <!-- 修改参数 -->
      <div v-if="isActive && editing" class="form-section edit-section">
        <div class="section-label">
          <span>调整计划</span>
          <span class="section-hint">按学生的学习节奏调整</span>
        </div>

        <template v-if="editing">
          <div class="form-section">
            <div class="section-label">
              <span>选择词书</span>
            </div>
            <select :value="editBookId" class="subject-select" @change="onEditBookChange">
              <option :value="plan.bookId" disabled>{{ bookDisplayName }}</option>
              <option v-for="book in editBooks" :key="book.id" :value="book.id">{{ book.bookName }}</option>
            </select>
          </div>

          <div v-if="editUnitsError" class="form-section vocab-error-hint" role="alert">
            {{ editScopeChanged ? '单元列表加载失败，加载成功后才能保存' : '单元列表加载失败，已保留原单元范围' }}
            <button type="button" class="secondary-btn" @click="retryEditUnits">重试单元</button>
          </div>
          <div v-else-if="editUnits.length > 0" class="form-section">
            <div class="section-label">
              <span>单元范围（可选）</span>
              <span class="section-hint">不选 = 整本书</span>
            </div>
            <button type="button" class="clear-units secondary-btn" @click="editUnitIds = []">清空，学整本书</button>
            <div class="unit-chip-list">
              <label
                v-for="unit in editUnits"
                :key="unit.id"
                class="unit-chip"
                :class="{ checked: editUnitIds.includes(unit.id) }"
              >
                <input
                  type="checkbox"
                  :value="unit.id"
                  :checked="editUnitIds.includes(unit.id)"
                  @change="toggleEditUnit(unit.id)"
                />
                <span class="unit-order">{{ editUnitIds.includes(unit.id) ? editUnitIds.indexOf(unit.id) + 1 : '+' }}</span>
                <span>{{ getVocabUnitDisplayName(unit) }}<small>{{ unit.wordCount }} 词</small></span>
              </label>
            </div>
          </div>

          <p v-if="estimatedWords !== null" class="scope-estimate">所选范围约 {{ estimatedWords }} 词</p>
          <div class="form-section">
            <div class="section-label">
              <span>每日新词数量</span>
              <span class="section-hint">1 - 200</span>
            </div>
            <div class="daily-stepper"><button type="button" class="secondary-btn" aria-label="减少每日新词" :disabled="editDailyNewWords <= 1" @click="setDailyWords(editDailyNewWords - 1)">−</button><input v-model.number="editDailyNewWords" aria-label="每日新词数量" type="number" min="1" max="200" class="text-input" /><button type="button" class="secondary-btn" aria-label="增加每日新词" :disabled="editDailyNewWords >= 200" @click="setDailyWords(editDailyNewWords + 1)">+</button></div>
            <div class="daily-shortcuts"><button v-for="count in [10, 20, 30, 50]" :key="count" type="button" class="secondary-btn" :aria-pressed="editDailyNewWords === count" @click="setDailyWords(count)">{{ count }} 词</button></div>
          </div>

        </template>
      </div>
    </template>

    <!-- Fixed actions: end or adjust an active plan; while editing, cancel or save. -->
    <template v-if="plan && isActive && !loading" #footer>
      <template v-if="editing">
        <button type="button" class="footer-btn secondary" :disabled="saving" @click="cancelEdit">取消</button>
        <button type="button" class="footer-btn primary" :disabled="!canSaveEdit || saving" @click="saveEdit">
          {{ saving ? '保存中...' : '保存修改' }}
        </button>
      </template>
      <template v-else>
        <button type="button" class="footer-btn danger" :disabled="actionBusy" @click="showEndConfirm = true">结束计划</button>
        <button type="button" class="footer-btn primary" :disabled="actionBusy" @click="startEdit">
          <svg width="15" height="15" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.8" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true"><path d="M4 21v-7M4 10V3M12 21v-9M12 8V3M20 21v-5M20 12V3M1 14h6M9 8h6M17 16h6"/></svg>
          调整计划
        </button>
      </template>
    </template>

    <ConfirmDialog
      :visible="showEndConfirm"
      title="结束计划"
      description="结束后学生需要重新创建计划才能继续背单词，是否继续？"
      icon="warning"
      :confirm-disabled="actionBusy"
      :confirm-loading-text="'结束中...'"
      confirm-text="结束计划"
      @confirm="executeEnd"
      @cancel="showEndConfirm = false"
    />

    <ConfirmDialog
      :visible="showRevokeConfirm"
      title="撤销指派"
      description="将删除该学生的背单词作业行，计划控制权回到学生（学生可继续修改或结束）。是否继续？"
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
  getVocabUnitDisplayName,
  type VocabPlan,
  type VocabCatalogUnit,
} from '@/composables/useVocabulary'
import { useToast } from '@shared/composables/useToast'
import BaseDrawer from '@shared/components/data/BaseDrawer.vue'
import CloseButton from '@shared/components/common/CloseButton.vue'
import ConfirmDialog from '@shared/components/common/ConfirmDialog.vue'

const props = defineProps<{
  visible: boolean
  planId: string | null
  studentId?: string | null
  homeworkId?: string | null
  studentName?: string | null
  taskTitle?: string | null
  /** 打开后计划加载完成即进入编辑（背单词概览“调整计划”入口）。 */
  startEditing?: boolean
}>()

const emit = defineEmits<{
  close: []
  changed: []
}>()

const { showToast } = useToast()
const { fetchPlansByIds, updateVocabPlan, endVocabPlan, revokeVocabAssignment, fetchCatalogUnits } =
  useVocabulary()

const { isLoggedIn, selectedStudent } = useAuth()
const { stats, error: statsError, loading: statsLoading, refresh: refreshStats } = useVocabularyPlanStats(computed(() => props.planId), computed(() => props.visible))
let loadController: AbortController | null = null
let loadGeneration = 0
// Refreshing reads does not change which detail context owns an operation lock.
let contextGeneration = 0
// Unit catalog requests belong to one edit session and one selected book.
let unitsGeneration = 0
let disposed = false
const invalidatePlan = () => { contextGeneration++; unitsGeneration++; editUnitsController?.abort(); loadGeneration++; loadController?.abort(); loadController = null; loading.value = false; plan.value = null; loadError.value = ''; editing.value = false; saving.value = false; actionBusy.value = false; showEndConfirm.value = false; showRevokeConfirm.value = false }
const loading = ref(false)
const loadError = ref('')
const plan = ref<VocabPlan | null>(null)
const actionBusy = ref(false)

const showEndConfirm = ref(false)
const showRevokeConfirm = ref(false)

// Edit state
const editing = ref(false)
const saving = ref(false)
const { books: editBooks, bookNameMissing, unitNames, catalogError, catalogLoading, refreshCatalog } = useVocabularyPlanCatalog(
  computed(() => [plan.value]), computed(() => props.visible && isLoggedIn.value ? props.studentId ?? selectedStudent.value?.id ?? null : null))
const editUnits = ref<VocabCatalogUnit[]>([])
const editBookId = ref('')
const editUnitIds = ref<string[]>([])
const editUnitsBookId = ref('')
const editUnitsError = ref('')
const editDailyNewWords = ref<number>(20)
const estimatedWords = computed(() => {
  if (editUnitsBookId.value !== editBookId.value) return null
  const selected = editUnitIds.value.length ? editUnits.value.filter(unit => editUnitIds.value.includes(unit.id)) : editUnits.value
  if (editUnitIds.value.length && selected.length !== editUnitIds.value.length) return null
  return selected.reduce((total, unit) => total + unit.wordCount, 0)
})
const setDailyWords = (count: number) => { editDailyNewWords.value = Math.max(1, Math.min(200, count)) }
let editUnitsController: AbortController | null = null

const isActive = computed(() => plan.value?.status === 'Active')
const isStudentControlled = computed(() => plan.value?.controller === 'Student')
// Opening from the overview enters the editor once per opened plan, after the first successful load.
let autoEditPending = false

const planStatusLabel = computed(() => {
  switch (plan.value?.status) {
    case 'Active':
      return '进行中'
    case 'Completed':
      return '已完成'
    case 'Ended':
      return '已结束'
    default:
      return '未知'
  }
})

const planStatusClass = computed(() => {
  switch (plan.value?.status) {
    case 'Active':
      return 'active'
    case 'Completed':
      return 'completed'
    default:
      return 'ended'
  }
})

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
  return book?.bookName || plan.value.bookId
})

const sameUnitIds = (left: readonly string[], right: readonly string[]) =>
  left.length === right.length && left.every((id, index) => id === right[index])

const editBookChanged = computed(() => !!plan.value && editBookId.value !== plan.value.bookId)
const editScopeChanged = computed(() =>
  !!plan.value && (editBookChanged.value || !sameUnitIds(editUnitIds.value, plan.value.unitIds ?? []))
)

const canSaveEdit = computed(() => {
  if (!Number.isInteger(editDailyNewWords.value)) return false
  if (editDailyNewWords.value < 1 || editDailyNewWords.value > 200) return false
  // A changed scope is submitted only after the selected book's unit list has loaded.
  if (editScopeChanged.value && editUnitsBookId.value !== editBookId.value) return false
  return true
})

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

const loadEditUnits = (bookId: string) => {
  editUnitsController?.abort(); editUnitsController = new AbortController()
  const signal = editUnitsController.signal
  const generation = ++unitsGeneration
  const context = contextGeneration
  const current = () => !disposed && !signal.aborted && generation === unitsGeneration && context === contextGeneration && editing.value && editBookId.value === bookId
  editUnitsError.value = ''
  void fetchCatalogUnits(bookId, signal).then((result) => {
    if (!current()) return
    if (result.success) {
      editUnits.value = result.data ?? []
      editUnitsBookId.value = bookId
    } else editUnitsError.value = result.message || '单元列表加载失败'
  }).catch(() => {
    if (current()) editUnitsError.value = '单元列表加载失败'
  })
}

const startEdit = () => {
  if (!plan.value) return
  editing.value = true
  editBookId.value = plan.value.bookId
  editUnitIds.value = plan.value.unitIds ? [...plan.value.unitIds] : []
  editUnits.value = []
  editUnitsBookId.value = ''
  editDailyNewWords.value = plan.value.dailyNewWords

  // Preserve the stored scope until the teacher explicitly changes it.
  loadEditUnits(plan.value.bookId)
}

// 只有教师主动换书才清空单元并加载新书单元。
const changeEditBook = (bookId: string) => {
  if (!editing.value || !bookId || bookId === editBookId.value) return
  editBookId.value = bookId
  editUnitIds.value = []
  editUnits.value = []
  editUnitsBookId.value = ''
  loadEditUnits(bookId)
}

const onEditBookChange = (event: Event) => {
  changeEditBook((event.target as HTMLSelectElement).value)
}

const retryEditUnits = () => {
  if (editing.value && editBookId.value) loadEditUnits(editBookId.value)
}

const toggleEditUnit = (unitId: string) => {
  const idx = editUnitIds.value.indexOf(unitId)
  if (idx >= 0) {
    editUnitIds.value = editUnitIds.value.filter(id => id !== unitId)
  } else {
    editUnitIds.value = [...editUnitIds.value, unitId]
  }
}

const cancelEdit = () => {
  unitsGeneration++
  editUnitsController?.abort()
  editing.value = false
}

const saveEdit = async () => {
  if (!plan.value || !canSaveEdit.value || saving.value) return
  const generation = loadGeneration
  const operationGeneration = contextGeneration
  saving.value = true
  try {
    const payload: { version: number; bookId?: string; unitIds?: string[]; dailyNewWords?: number } = {
      version: plan.value.version,
      dailyNewWords: editDailyNewWords.value,
    }
    // 未改动的范围不发送 unitIds，Student 保持原范围；空数组只表示教师明确选择整本书。
    if (editBookChanged.value) payload.bookId = editBookId.value
    if (editScopeChanged.value) payload.unitIds = editUnitIds.value.slice()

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

const executeEnd = async () => {
  if (!plan.value || actionBusy.value) return
  const generation = loadGeneration
  const operationGeneration = contextGeneration
  actionBusy.value = true
  try {
    const result = await endVocabPlan(plan.value.id)
    if (generation !== loadGeneration || disposed || !props.visible || !isLoggedIn.value) return
    if (result.success) {
      showToast('计划已结束', 'success')
      showEndConfirm.value = false
      await loadPlan()
      if (operationGeneration !== contextGeneration || disposed || !props.visible || !isLoggedIn.value) return
      await refreshStats()
      if (operationGeneration === contextGeneration && !disposed && props.visible && isLoggedIn.value) emit('changed')
    } else {
      showToast(result.message || '结束失败，请重试', 'warning')
      if (result.errorCode === 'VOCAB_PLAN_VERSION_CONFLICT' || result.errorCode === 'VOCAB_PLAN_NOT_ACTIVE') {
        await loadPlan()
      }
    }
  } catch {
    if (generation === loadGeneration && !disposed && props.visible && isLoggedIn.value) showToast('操作失败，请重试', 'warning')
  } finally {
    if (operationGeneration === contextGeneration) actionBusy.value = false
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

.plan-status-pill.completed {
  background: var(--color-accent-blue-bg);
  color: var(--color-accent-blue);
  border: 1px solid var(--color-accent-blue-border);
}

.plan-status-pill.ended {
  background: var(--color-surface-subtle);
  color: var(--color-text-secondary);
  border: 1px solid var(--color-border);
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

.unit-chip-list {
  display: grid;
  grid-template-columns: repeat(2, minmax(0, 1fr));
  gap: 8px;
}

.unit-chip {
  display: inline-flex;
  align-items: center;
  gap: 6px;
  padding: 6px 12px;
  background: var(--color-surface);
  border: 1px solid var(--color-border);
  border-radius: var(--radius-md);
  font-size: 13px;
  color: var(--color-text-secondary);
  cursor: pointer;
  transition: all 0.2s var(--ease-out-quart);
}

.unit-chip:hover {
  border-color: var(--color-border-hover);
}

.unit-chip.checked {
  border-color: var(--color-brand);
  background: color-mix(in srgb, var(--color-brand) 7%, var(--color-surface-elevated));
  color: var(--color-text-primary);
  font-weight: 600;
}

.unit-chip input {
  position: absolute;
  opacity: 0;
  pointer-events: none;
}

.unit-order { display: grid; place-items: center; flex: 0 0 24px; height: 24px; border-radius: var(--radius-full); background: var(--color-surface-subtle); }
.unit-chip.checked .unit-order { color: var(--color-surface-elevated); background: var(--color-brand); }
.unit-chip:focus-within { outline: 2px solid var(--color-brand); outline-offset: 2px; }
.unit-chip small { display: block; font-weight: 400; color: var(--color-text-tertiary); margin-top: 4px; }
.unit-chip > span { min-width: 0; overflow-wrap: anywhere; }
.clear-units { margin-bottom: 10px; }
.scope-estimate { font-size: 13px; color: var(--color-text-secondary); margin: 10px 0 18px; }
.daily-stepper { display: flex; gap: 8px; }
.daily-stepper input { min-width: 0; text-align: center; }
.daily-stepper button { flex: 0 0 42px; padding: 8px; }
.daily-shortcuts { display: flex; flex-wrap: wrap; gap: 8px; margin-top: 10px; }
.daily-shortcuts button { padding: 6px 10px; }
.daily-shortcuts [aria-pressed="true"] { border-color: var(--color-brand); background: var(--color-surface-subtle); }
@media (max-width: 480px) { .unit-chip-list { grid-template-columns: minmax(0, 1fr); } }

.subject-select {
  width: 100%;
  padding: 10px 12px;
  border: 1px solid var(--color-border);
  border-radius: var(--radius-sm);
  background: var(--color-surface);
  color: var(--color-text-primary);
  font-size: 14px;
  cursor: pointer;
  appearance: none;
  background-image: url("data:image/svg+xml,%3Csvg xmlns='http://www.w3.org/2000/svg' width='12' height='12' viewBox='0 0 24 24' fill='none' stroke='%2364748b' stroke-width='2'%3E%3Cpolyline points='6 9 12 15 18 9'/%3E%3C/svg%3E");
  background-repeat: no-repeat;
  background-position: right 12px center;
  padding-right: 36px;
}

.text-input {
  width: 100%;
  padding: 10px 12px;
  border: 1px solid var(--color-border);
  border-radius: var(--radius-sm);
  background: var(--color-surface);
  color: var(--color-text-primary);
  font-size: 14px;
}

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
