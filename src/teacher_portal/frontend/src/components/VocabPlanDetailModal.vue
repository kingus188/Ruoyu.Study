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
    </div>

    <template v-else>
      <!-- 概览 -->
      <div class="plan-summary">
        <div class="summary-header">
          <span class="plan-status-pill" :class="planStatusClass">{{ planStatusLabel }}</span>
          <span class="controller-pill">{{ plan.controller === 'Teacher' ? '教师控制' : '学生自控' }}</span>
        </div>
        <div class="summary-grid">
          <div class="summary-item">
            <span class="summary-label">词书</span>
            <span class="summary-value">{{ bookDisplayName }}</span>
          </div>
          <div class="summary-item">
            <span class="summary-label">每日新词</span>
            <span class="summary-value">{{ plan.dailyNewWords }} 词</span>
          </div>
          <div class="summary-item">
            <span class="summary-label">计划总词数</span>
            <span class="summary-value">{{ plan.totalWords ?? '—' }}</span>
          </div>
          <div class="summary-item">
            <span class="summary-label">开始日期</span>
            <span class="summary-value">{{ plan.startDate || '—' }}</span>
          </div>
        </div>
        <div v-if="plan.unitIds && plan.unitIds.length > 0" class="summary-units">
          单元范围：{{ plan.unitIds.length }} 个单元
        </div>
        <div v-else class="summary-units">单元范围：整本书</div>
        <!-- 学习进度与打卡率依赖批量计划统计接口（IKKT4W），合并后在此补充展示。 -->
      </div>

      <!-- 修改参数 -->
      <div v-if="isActive" class="form-section">
        <div class="section-label">
          <span>修改参数</span>
          <span class="section-hint">version 冲突时会提示刷新</span>
        </div>

        <template v-if="editing">
          <div class="form-section">
            <div class="section-label">
              <span>选择词书</span>
            </div>
            <select v-model="editBookId" class="subject-select">
              <option :value="plan.bookId" disabled>{{ bookDisplayName }}</option>
              <option v-for="book in editBooks" :key="book.id" :value="book.id">{{ book.bookName }}</option>
            </select>
          </div>

          <div v-if="editUnits.length > 0" class="form-section">
            <div class="section-label">
              <span>单元范围（可选）</span>
              <span class="section-hint">不选 = 整本书</span>
            </div>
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
                <span>{{ getVocabUnitDisplayName(unit) }}</span>
              </label>
            </div>
          </div>

          <div class="form-section">
            <div class="section-label">
              <span>每日新词数量</span>
              <span class="section-hint">1 - 200</span>
            </div>
            <input v-model.number="editDailyNewWords" type="number" min="1" max="200" class="text-input" />
          </div>

          <div class="edit-actions">
            <button class="secondary-btn" :disabled="saving" @click="cancelEdit">取消</button>
            <button class="primary-btn" :disabled="!canSaveEdit || saving" @click="saveEdit">
              {{ saving ? '保存中...' : '保存修改' }}
            </button>
          </div>
        </template>
        <template v-else>
          <button class="secondary-btn full-width" :disabled="actionBusy" @click="startEdit">修改计划参数</button>
        </template>
      </div>

      <!-- 结束 / 撤销 -->
      <div v-if="isActive" class="form-section action-section">
        <button class="secondary-btn full-width" :disabled="actionBusy" @click="showEndConfirm = true">
          结束计划
        </button>
        <button class="danger-btn full-width" :disabled="actionBusy" @click="showRevokeConfirm = true">
          撤销指派（作业与控制权归还学生）
        </button>
      </div>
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
import { ref, computed, watch } from 'vue'
import {
  useVocabulary,
  getVocabErrorMessage,
  getVocabUnitDisplayName,
  type VocabPlan,
  type VocabCatalogBook,
  type VocabCatalogUnit,
} from '@/composables/useVocabulary'
import { useToast } from '@shared/composables/useToast'
import BaseDrawer from '@shared/components/data/BaseDrawer.vue'
import CloseButton from '@shared/components/common/CloseButton.vue'
import ConfirmDialog from '@shared/components/common/ConfirmDialog.vue'

const props = defineProps<{
  visible: boolean
  planId: string | null
  homeworkId?: string | null
  studentName?: string | null
  taskTitle?: string | null
}>()

const emit = defineEmits<{
  close: []
  changed: []
}>()

const { showToast } = useToast()
const { fetchPlansByIds, updateVocabPlan, endVocabPlan, revokeVocabAssignment, fetchCatalogBooks, fetchCatalogUnits } =
  useVocabulary()

const loading = ref(false)
const loadError = ref('')
const plan = ref<VocabPlan | null>(null)
const actionBusy = ref(false)

const showEndConfirm = ref(false)
const showRevokeConfirm = ref(false)

// Edit state
const editing = ref(false)
const saving = ref(false)
const editBooks = ref<VocabCatalogBook[]>([])
const editUnits = ref<VocabCatalogUnit[]>([])
const editBookId = ref('')
const editUnitIds = ref<string[]>([])
const editDailyNewWords = ref<number>(20)

const isActive = computed(() => plan.value?.status === 'Active')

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

const bookDisplayName = computed(() => {
  if (!plan.value) return ''
  const book = editBooks.value.find(b => b.id === plan.value?.bookId)
  return book?.bookName || plan.value.bookId
})

const canSaveEdit = computed(() => {
  if (!Number.isInteger(editDailyNewWords.value)) return false
  if (editDailyNewWords.value < 1 || editDailyNewWords.value > 200) return false
  return true
})

const loadPlan = async () => {
  if (!props.planId) return
  loading.value = true
  loadError.value = ''
  try {
    const result = await fetchPlansByIds([props.planId])
    if (result.success) {
      plan.value = result.data?.[0] ?? null
      if (!plan.value) loadError.value = '计划不存在（学生可能已被删除）'
    } else {
      loadError.value = result.message || '计划加载失败'
    }
  } finally {
    loading.value = false
  }
}

watch(
  () => [props.visible, props.planId] as const,
  ([visible]) => {
    if (visible) {
      editing.value = false
      showEndConfirm.value = false
      showRevokeConfirm.value = false
      void loadPlan()
    }
  }
)

const startEdit = () => {
  if (!plan.value) return
  editing.value = true
  editBookId.value = plan.value.bookId
  editUnitIds.value = plan.value.unitIds ? [...plan.value.unitIds] : []
  editDailyNewWords.value = plan.value.dailyNewWords

  // 词书列表用于换书与书名显示；加载后按当前书补单元。
  void fetchCatalogBooks().then((result) => {
    if (result.success) editBooks.value = result.data ?? []
  })
  void fetchCatalogUnits(plan.value.bookId).then((result) => {
    if (result.success) editUnits.value = result.data ?? []
  })
}

watch(editBookId, (bookId) => {
  if (!editing.value || !bookId) return
  editUnitIds.value = []
  editUnits.value = []
  void fetchCatalogUnits(bookId).then((result) => {
    if (result.success) editUnits.value = result.data ?? []
  })
})

const toggleEditUnit = (unitId: string) => {
  const idx = editUnitIds.value.indexOf(unitId)
  if (idx >= 0) {
    editUnitIds.value = editUnitIds.value.filter(id => id !== unitId)
  } else {
    editUnitIds.value = [...editUnitIds.value, unitId]
  }
}

const cancelEdit = () => {
  editing.value = false
}

const saveEdit = async () => {
  if (!plan.value || !canSaveEdit.value || saving.value) return
  saving.value = true
  try {
    const scopeChanged = editBookId.value !== plan.value.bookId
    const payload: { version: number; bookId?: string; unitIds?: string[]; dailyNewWords?: number } = {
      version: plan.value.version,
      dailyNewWords: editDailyNewWords.value,
    }
    if (scopeChanged) {
      payload.bookId = editBookId.value
      payload.unitIds = editUnitIds.value.slice()
    } else if (editUnits.value.length > 0) {
      payload.unitIds = editUnitIds.value.slice()
    }

    const result = await updateVocabPlan(plan.value.id, payload)
    if (result.success) {
      plan.value = result.data ?? plan.value
      editing.value = false
      showToast('计划参数已更新', 'success')
      emit('changed')
    } else {
      showToast(result.message || '修改失败，请重试', 'warning')
      if (result.errorCode === 'VOCAB_PLAN_VERSION_CONFLICT') {
        // 计划被并发修改：重新拉取最新版本供教师基于新数据重试。
        await loadPlan()
        editing.value = false
      }
    }
  } finally {
    saving.value = false
  }
}

const executeEnd = async () => {
  if (!plan.value || actionBusy.value) return
  actionBusy.value = true
  try {
    const result = await endVocabPlan(plan.value.id)
    if (result.success) {
      showToast('计划已结束', 'success')
      showEndConfirm.value = false
      await loadPlan()
      emit('changed')
    } else {
      showToast(result.message || '结束失败，请重试', 'warning')
      if (result.errorCode === 'VOCAB_PLAN_VERSION_CONFLICT' || result.errorCode === 'VOCAB_PLAN_NOT_ACTIVE') {
        await loadPlan()
      }
    }
  } finally {
    actionBusy.value = false
  }
}

const executeRevoke = async () => {
  if (!plan.value || actionBusy.value) return
  actionBusy.value = true
  try {
    const result = await revokeVocabAssignment(plan.value.id)
    if (result.success) {
      showToast('已撤销指派，计划控制权已归还学生', 'success')
      showRevokeConfirm.value = false
      emit('changed')
      emit('close')
    } else {
      showToast(getVocabErrorMessage(result.errorCode, result.message || '撤销失败，请重试'), 'warning')
    }
  } finally {
    actionBusy.value = false
  }
}

const handleClose = () => {
  emit('close')
}
</script>

<style scoped>
:global(.vocab-plan-drawer) {
  width: min(560px, 100%);
  max-height: 90vh;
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

.plan-summary {
  padding: 14px;
  background: var(--color-surface);
  border: 1px solid var(--color-border);
  border-radius: var(--radius-md);
  margin-bottom: 16px;
}

.summary-header {
  display: flex;
  align-items: center;
  gap: 8px;
  margin-bottom: 12px;
}

.plan-status-pill {
  padding: 3px 10px;
  border-radius: var(--radius-sm);
  font-size: 12px;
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

.controller-pill {
  padding: 3px 10px;
  border-radius: var(--radius-sm);
  font-size: 12px;
  background: var(--color-surface-subtle);
  color: var(--color-text-secondary);
}

.summary-grid {
  display: grid;
  grid-template-columns: repeat(2, minmax(0, 1fr));
  gap: 10px;
}

.summary-item {
  display: flex;
  flex-direction: column;
  gap: 2px;
}

.summary-label {
  font-size: 12px;
  color: var(--color-text-muted);
}

.summary-value {
  font-size: 14px;
  color: var(--color-text-primary);
  font-weight: 500;
  word-break: break-all;
}

.summary-units {
  margin-top: 10px;
  font-size: 12px;
  color: var(--color-text-muted);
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
  display: flex;
  flex-wrap: wrap;
  gap: 8px;
}

.unit-chip {
  display: inline-flex;
  align-items: center;
  gap: 6px;
  padding: 6px 12px;
  background: var(--color-surface);
  border: 1px solid var(--color-border);
  border-radius: var(--radius-full);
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

.unit-chip.checked::before {
  content: '';
  width: 6px;
  height: 6px;
  border-radius: 50%;
  background: var(--color-brand);
}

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

.edit-actions {
  display: flex;
  gap: 10px;
  margin-top: 12px;
}

.primary-btn,
.secondary-btn,
.danger-btn {
  padding: 10px 16px;
  border-radius: var(--radius-sm);
  font-size: 14px;
  font-weight: 500;
  cursor: pointer;
  transition: all 0.2s var(--ease-out-quart);
  border: 1px solid transparent;
}

.primary-btn {
  background: var(--color-brand);
  color: var(--color-surface-elevated);
  flex: 1;
}

.primary-btn:hover:not(:disabled) {
  background: var(--color-brand-light);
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

.danger-btn {
  background: var(--color-accent-red-bg);
  color: var(--color-accent-red);
  border-color: var(--color-accent-red-border);
}

.danger-btn:hover:not(:disabled) {
  background: color-mix(in srgb, var(--color-accent-red) 12%, var(--color-surface-elevated));
}

.primary-btn:disabled,
.secondary-btn:disabled,
.danger-btn:disabled {
  opacity: 0.5;
  cursor: not-allowed;
}

.full-width {
  width: 100%;
}

.action-section {
  display: flex;
  flex-direction: column;
  gap: 10px;
}
</style>
