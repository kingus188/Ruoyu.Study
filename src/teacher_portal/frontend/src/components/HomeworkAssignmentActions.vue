<template>
  <div v-if="homework.canEdit" ref="actionsRef" class="assignment-actions" @keydown="handleMenuKey" @focusout="handleFocusOut">
    <button ref="triggerRef" type="button" class="task-button task-button--secondary task-button--compact" aria-haspopup="menu" aria-label="作业操作" :aria-expanded="menuOpen" :disabled="disabled || saving || deleting" @click="toggleMenu">
      <svg viewBox="0 0 24 24" aria-hidden="true"><circle cx="5" cy="12" r="1"/><circle cx="12" cy="12" r="1"/><circle cx="19" cy="12" r="1"/></svg>
      <span class="actions-label">作业操作</span>
      <svg class="menu-chevron" viewBox="0 0 24 24" aria-hidden="true"><path d="m8 10 4 4 4-4"/></svg>
    </button>
    <div v-if="menuOpen" ref="menuRef" class="assignment-menu" role="menu" aria-label="作业操作">
      <button type="button" role="menuitem" class="assignment-menu-item" @click="openEdit">
        <svg viewBox="0 0 24 24" aria-hidden="true"><path d="m16 3 5 5-12 12H4v-5zM14 5l5 5"/></svg>
        编辑作业
      </button>
      <div class="assignment-menu-divider"></div>
      <button type="button" role="menuitem" class="assignment-menu-item assignment-menu-item--danger" :disabled="!homework.canDelete" @click="openDelete">
        <svg viewBox="0 0 24 24" aria-hidden="true"><path d="M3 6h18M9 6V3h6v3M5 6l1 15h12l1-15M10 10v7M14 10v7"/></svg>
        删除作业
      </button>
      <p v-if="!homework.canDelete" class="assignment-menu-hint">已有提交或打卡记录，不可删除</p>
    </div>
  </div>
  <BaseDrawer :visible="editing" max-width="620px" drawer-class="teacher-task-drawer homework-form-drawer edit-homework-drawer" :dismissal-locked="saving || attachments.busy || confirmReset" @close="closeEdit">
    <template #header>
      <div class="hw-form-header">
        <h2 class="dialog-title" ref="editTitleRef" tabindex="-1">编辑{{ homework.homeworkType === 'PeriodicCheckIn' ? '打卡任务' : '作业' }}</h2>
        <HomeworkContextTags :homework="editContext" :student-name="studentName" :subject-name="subjectName" class="edit-context" />
      </div>
      <CloseButton variant="quiet" aria-label="关闭编辑作业" :disabled="saving || attachments.busy" @click="closeEdit" />
    </template>
    <div class="hw-field">
      <label for="edit-homework-title" class="hw-label">作业标题</label>
      <input id="edit-homework-title" v-model="title" class="hw-input" maxlength="200" placeholder="请输入作业标题" :disabled="saving" />
    </div>
    <template v-if="homework.homeworkType === 'Normal'">
      <div class="hw-field">
        <div class="hw-label">
          <label for="edit-homework-deadline">截止日期<span class="hw-optional">可选</span></label>
          <button v-if="deadline" type="button" class="hw-clear" :disabled="saving" @click="deadline = ''">清除截止日期</button>
        </div>
        <input id="edit-homework-deadline" v-model="deadline" class="hw-input" name="deadline" type="date" :data-empty="!deadline || undefined" :disabled="saving" aria-describedby="assignment-deadline-hint" />
        <p id="assignment-deadline-hint" class="hw-help">{{ deadline ? '新设或修改日期后，当天 23:59 截止。' : '不限截止日期，选择日期后当天 23:59 截止。' }}</p>
      </div>
    </template>
    <template v-else>
      <div class="hw-row">
        <div class="hw-field">
          <label for="edit-homework-start" class="hw-label">开始日期</label>
          <input id="edit-homework-start" v-model="startDate" class="hw-input" type="date" :data-empty="!startDate || undefined" :disabled="saving || homework.hasSubmissions" />
        </div>
        <div class="hw-field">
          <label for="edit-homework-days" class="hw-label">打卡天数</label>
          <input id="edit-homework-days" v-model.number="periodDays" class="hw-input" type="number" min="1" :disabled="saving || homework.hasSubmissions" />
        </div>
      </div>
      <p v-if="homework.hasSubmissions" class="hw-form-note">已有打卡记录，日期和天数保持不变；仍可修改作业内容。</p>
    </template>
    <div class="hw-field">
      <label for="edit-homework-instructions" class="hw-label"><span>详情及要求<span class="hw-optional">可选</span></span></label>
      <textarea id="edit-homework-instructions" v-model="instructions" class="hw-input" maxlength="2000" rows="3" placeholder="写下练习范围、完成要求，或打卡时需要提交的内容" :disabled="saving" />
      <div class="hw-counter">{{ instructions.length }} / 2000</div>
    </div>
    <AssignmentAttachmentEditor v-if="editing" v-model="attachments" :disabled="saving" />
    <HomeworkGradingFields v-if="canEditGrading" v-model:grading-type="gradingType" v-model:max-score="maxScore" :disabled="saving" />
    <p v-if="error" role="alert" class="hw-alert">{{ error }}</p>
    <template #footer>
      <button type="button" class="task-button task-button--secondary" :disabled="saving || attachments.busy" @click="closeEdit">取消</button>
      <button type="button" class="task-button task-button--primary" :disabled="!canSave" :aria-busy="saving" @click="save">
        <span v-if="saving" class="task-button-spinner" aria-hidden="true"></span>
        <svg v-if="!saving" width="18" height="18" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" aria-hidden="true"><path d="m5 12 4 4L19 6" /></svg>
        {{ saving ? '保存中…' : '保存修改' }}
      </button>
    </template>
  </BaseDrawer>
  <ConfirmDialog
    :visible="confirmReset" title="修改评分并重新批阅？"
    description="这份作业已批阅。修改批阅方式或满分会清除原评分，作业将回到待批阅。学生提交的内容、评语和图片批注都会保留。"
    confirm-text="确认修改" confirm-loading-text="保存中…" :confirm-disabled="saving" :cancel-disabled="saving"
    managed-focus dialog-class="teacher-action-confirm" icon="warning"
    @cancel="confirmReset = false" @confirm="saveConfirmed"
  />
  <ConfirmDialog :visible="confirmDelete" title="删除这份作业？" :description="`“${homework.title || '未命名作业'}”及附带图片将被删除，此操作无法撤销。`" confirm-text="删除作业" confirm-loading-text="删除中…" :confirm-disabled="deleting" :cancel-disabled="deleting" managed-focus dialog-class="teacher-action-confirm" icon="warning" icon-type="warning" @cancel="cancelDelete" @confirm="remove" />
</template>
<script setup lang="ts">
import { computed, ref, watch, nextTick, onBeforeUnmount } from 'vue'
import HomeworkGradingFields from './HomeworkGradingFields.vue'
import { isValidMaxScore, useHomework, type GradingType, type HomeworkListItem } from '@/composables/useHomework'
import { useToast } from '@shared/composables/useToast'
import BaseDrawer from '@shared/components/data/BaseDrawer.vue'
import CloseButton from '@shared/components/common/CloseButton.vue'
import ConfirmDialog from '@shared/components/common/ConfirmDialog.vue'
import AssignmentAttachmentEditor, { type AssignmentDraft } from './AssignmentAttachmentEditor.vue'
import HomeworkContextTags from './HomeworkContextTags.vue'
const props = defineProps<{ homework: HomeworkListItem; disabled?: boolean; studentName?: string | null; subjectName?: string }>()
const emit = defineEmits<{ saved: []; deleted: []; 'active-change': [active: boolean] }>()
const { updateAssignment, deleteAssignment } = useHomework()
const { showToast } = useToast()
const editing = ref(false), saving = ref(false), confirmDelete = ref(false), deleting = ref(false)
const confirmReset = ref(false)
const reviewTimestamp = ref<string>()
const menuOpen = ref(false)
const actionsRef = ref<HTMLElement | null>(null)
const triggerRef = ref<HTMLButtonElement | null>(null)
const menuRef = ref<HTMLElement | null>(null)
const editTitleRef = ref<HTMLElement | null>(null)
const menuButtons = () => Array.from(menuRef.value?.querySelectorAll<HTMLButtonElement>('[role="menuitem"]:not(:disabled)') ?? [])
const closeMenu = (restoreFocus = false) => { menuOpen.value = false; if (restoreFocus) triggerRef.value?.focus() }
const toggleMenu = async () => {
  if (props.disabled || saving.value || deleting.value) return
  if (menuOpen.value) { closeMenu(true); return }
  menuOpen.value = true
  await nextTick()
  menuButtons()[0]?.focus()
}
const handleMenuKey = (event: KeyboardEvent) => {
  if (!menuOpen.value) {
    if (event.key === 'ArrowDown') { event.preventDefault(); void toggleMenu() }
    return
  }
  if (event.key === 'Escape') { event.preventDefault(); event.stopPropagation(); closeMenu(true); return }
  if (event.key === 'Tab') { closeMenu(); return }
  const buttons = menuButtons()
  const index = buttons.indexOf(document.activeElement as HTMLButtonElement)
  const direction = event.key === 'ArrowDown' ? 1 : event.key === 'ArrowUp' ? -1 : 0
  if (direction || event.key === 'Home' || event.key === 'End') {
    event.preventDefault()
    buttons[event.key === 'Home' ? 0 : event.key === 'End' ? buttons.length - 1 : (index + direction + buttons.length) % buttons.length]?.focus()
  }
}
const handleFocusOut = (event: FocusEvent) => {
  if (event.relatedTarget instanceof Node && !actionsRef.value?.contains(event.relatedTarget)) closeMenu()
}
watch(menuOpen, (open, _, cleanup) => {
  if (!open) return
  const outside = (event: PointerEvent) => { if (event.target instanceof Node && !actionsRef.value?.contains(event.target)) closeMenu() }
  document.addEventListener('pointerdown', outside)
  cleanup(() => document.removeEventListener('pointerdown', outside))
})
watch(() => props.disabled, disabled => { if (disabled) closeMenu() })
watch([editing, confirmDelete], ([edit, confirm]) => {
  emit('active-change', edit || confirm)
  // Focus the heading without opening a mobile keyboard or scrolling the form.
  if (edit) void nextTick(() => { if (editing.value) editTitleRef.value?.focus({ preventScroll: true }) })
  if (!edit && !confirm) void nextTick(() => triggerRef.value?.focus())
}, { flush: 'sync' })
const title = ref(''), instructions = ref(''), deadline = ref(''), startDate = ref(''), error = ref('')
const periodDays = ref(1)
const originalDeadlineDate = ref('')
const version = ref<number | undefined>()
const attachments = ref<AssignmentDraft>({ images: [], links: [] })
let disposed = false
onBeforeUnmount(() => { disposed = true; emit('active-change', false) })
const localDate = (value?: string | null) => {
  if (!value) return ''
  const date = new Date(value)
  if (!Number.isFinite(date.getTime())) return ''
  const pad = (n: number) => String(n).padStart(2, '0')
  return `${date.getFullYear()}-${pad(date.getMonth() + 1)}-${pad(date.getDate())}`
}
const gradingType = ref<GradingType>('Points')
const maxScore = ref(100)
const canEditGrading = computed(() => props.homework.canEdit && props.homework.homeworkType === 'Normal')
const editContext = computed(() => canEditGrading.value
  ? { ...props.homework, gradingType: gradingType.value, maxScore: maxScore.value }
  : props.homework)
const gradingChanged = computed(() => canEditGrading.value && (
  gradingType.value !== (props.homework.gradingType ?? 'Points')
  || (gradingType.value === 'Points' && maxScore.value !== (props.homework.maxScore ?? 100))
))
const openEdit = () => {
  if (!props.homework.canEdit || props.disabled || saving.value || deleting.value) return
  closeMenu()
  const task = props.homework
  title.value = task.title || ''
  instructions.value = task.assignmentInstructions ?? task.detail?.assignmentInstructions ?? ''
  deadline.value = localDate(task.deadline)
  originalDeadlineDate.value = deadline.value
  startDate.value = task.startDate || ''
  periodDays.value = task.periodDays || 1
  gradingType.value = task.gradingType ?? 'Points'
  maxScore.value = task.maxScore ?? 100
  version.value = task.assignmentVersion
  reviewTimestamp.value = task.updatedAt ?? task.createdAt
  attachments.value = {
    images: (task.attachments || []).filter(a => a.kind === 'image' && a.imagePath).map(a => ({ path: a.imagePath! })),
    links: (task.attachments || []).filter(a => a.kind === 'link' && a.url).map(a => a.url!),
    exercise: task.attachments?.find(a => a.kind === 'link' && a.url?.includes('/analysis-reports/') &&
      a.url.endsWith('&exercise=1'))?.url ?? undefined,
  }
  error.value = ''; editing.value = true
}
const canSave = computed(() => props.homework.canEdit && !saving.value && !attachments.value.busy && !!title.value.trim()
  && (!canEditGrading.value || gradingType.value !== 'Points' || isValidMaxScore(maxScore.value))
  && attachments.value.links.every(link => /^https?:\/\/\S+$/i.test(link.trim()))
  && (props.homework.homeworkType !== 'Normal' || !deadline.value || Number.isFinite(new Date(deadline.value).getTime()))
  && (props.homework.homeworkType !== 'PeriodicCheckIn' || props.homework.hasSubmissions || (!!startDate.value && periodDays.value >= 1)))
const closeEdit = () => { if (!saving.value && !attachments.value.busy && !confirmReset.value) editing.value = false }
const cancelDelete = () => { if (!deleting.value) confirmDelete.value = false }
const openDelete = () => {
  if (!props.homework.canDelete || props.disabled || saving.value || deleting.value) return
  closeMenu(); confirmDelete.value = true
}
const save = async () => {
  if (!canSave.value || confirmReset.value) return
  if (gradingChanged.value && props.homework.status === 3) {
    confirmReset.value = true
    return
  }
  await persistEdit()
}
const saveConfirmed = async () => {
  if (!confirmReset.value || !canSave.value) return
  await persistEdit(reviewTimestamp.value)
}
const persistEdit = async (confirmResetForUpdatedAt?: string) => {
  const id = props.homework.id
  saving.value = true; error.value = ''
  try {
    const date = deadline.value ? new Date(`${deadline.value}T23:59:59.999`).toISOString() : ''
    const result = await updateAssignment(id, {
      title: title.value.trim(), assignmentInstructions: instructions.value.trim(), expectedVersion: version.value,
      ...(props.homework.homeworkType === 'Normal'
        ? (deadline.value !== originalDeadlineDate.value ? { deadline: date } : {})
        : (props.homework.hasSubmissions ? {} : { startDate: startDate.value, periodDays: periodDays.value })),
      ...(gradingChanged.value ? {
        gradingType: gradingType.value,
        confirmResetForUpdatedAt,
        maxScore: gradingType.value === 'Points' ? maxScore.value : undefined,
      } : {}),
      assignmentImagePaths: attachments.value.images.flatMap(item => item.path ? [item.path] : []),
      assignmentImagePartIds: attachments.value.images.flatMap(item => item.partId ? [item.partId] : []),
      assignmentLinks: attachments.value.links.map(link => link.trim()),
    })
    if (disposed || id !== props.homework.id) return
    if (result.success) { editing.value = false; showToast('作业已更新', 'success'); emit('saved') }
    else error.value = result.message
  } catch { if (!disposed && id === props.homework.id) error.value = '保存失败，请重试' }
  finally { confirmReset.value = false; saving.value = false }
}
const remove = async () => {
  if (!props.homework.canDelete || deleting.value) return
  const id = props.homework.id
  deleting.value = true
  try {
    const result = await deleteAssignment(id)
    if (disposed || id !== props.homework.id) return
    if (result.success) {
      confirmDelete.value = false
      showToast(result.cleanupPending ? '作业已删除，图片清理将自动重试' : '作业及附带的图片已删除', result.cleanupPending ? 'warning' : 'success')
      emit('deleted')
    } else { confirmDelete.value = false; showToast(result.message, 'warning'); emit('saved') }
  } catch { if (!disposed && id === props.homework.id) showToast('删除结果未确认，请刷新后查看', 'warning') }
  finally { deleting.value = false }
}
watch(() => props.homework.id, () => { closeMenu(); editing.value = false; confirmDelete.value = false; confirmReset.value = false; error.value = '' })
</script>
<style scoped>
.edit-context { margin-top: 8px; }
.assignment-actions { position: relative; flex: none; }
/* On a phone the assignment's name needs the row, so the trigger folds to its three dots. */
@media (max-width: 767px) {
  .assignment-actions .task-button.task-button { width: 44px; padding: 0; border-color: transparent; background: transparent; color: var(--color-text-primary); }
  .assignment-actions .task-button svg { width: 20px; height: 20px; stroke-width: 2.2; }
  .assignment-actions :is(.actions-label, .task-button .menu-chevron) { display: none; }
}
.menu-chevron { width: 14px; height: 14px; color: var(--color-text-muted); }
.assignment-menu { position: absolute; top: calc(100% + 8px); right: 0; z-index: 5; width: 224px; max-width: calc(100vw - 64px); padding: 6px; border: 1px solid var(--color-border); border-radius: var(--radius-md); background: var(--color-surface-elevated); box-shadow: var(--shadow-elevated); }
.assignment-menu-item { display: flex; align-items: center; gap: 10px; width: 100%; min-height: 44px; padding: 10px 12px; border: 0; border-radius: var(--radius-sm); background: transparent; color: var(--color-text-primary); font: inherit; font-size: 14px; text-align: left; cursor: pointer; }
.assignment-menu-item svg { width: 17px; height: 17px; fill: none; stroke: currentColor; stroke-width: 1.7; stroke-linecap: round; stroke-linejoin: round; }
.assignment-menu-item:hover:not(:disabled), .assignment-menu-item:focus-visible { background: var(--color-surface-subtle); outline: 2px solid var(--color-border-hover); outline-offset: -2px; }
.assignment-menu-item--danger { color: var(--color-accent-red); }
.assignment-menu-item--danger:hover:not(:disabled) { background: var(--color-accent-red-bg); }
.assignment-menu-item:disabled { color: var(--color-text-muted); cursor: not-allowed; }
.assignment-menu-divider { height: 1px; margin: 5px 8px; background: var(--color-border-subtle); }
.assignment-menu-hint { margin: 0; padding: 0 12px 9px; color: var(--color-text-tertiary); font-size: 12px; line-height: 1.6; }
</style>

<style src="../styles/homework-form.css"></style>
