<template>
  <div v-if="homework.canEdit" class="assignment-actions">
    <button type="button" @click="openEdit">编辑作业</button>
    <button v-if="homework.canDelete" type="button" class="delete" @click="confirmDelete = true">删除作业</button>
    <span v-else class="hint">已有提交或打卡记录，不可删除</span>
  </div>
  <BaseDrawer :visible="editing" max-width="620px" drawer-class="homework-form-drawer edit-homework-drawer" :dismissal-locked="saving || attachments.busy" @close="closeEdit">
    <template #header>
      <div class="hw-form-header">
        <h2>编辑{{ homework.homeworkType === 'PeriodicCheckIn' ? '打卡任务' : '作业' }}</h2>
        <p>保存后，布置时间将更新为今天。</p>
      </div>
      <CloseButton variant="default" aria-label="关闭编辑作业" :disabled="saving || attachments.busy" @click="closeEdit" />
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
        <input id="edit-homework-deadline" v-model="deadline" class="hw-input" name="deadline" type="date" :disabled="saving" aria-describedby="assignment-deadline-hint" />
        <p id="assignment-deadline-hint" class="hw-help">{{ deadline ? '新设或修改日期后，当天 23:59 截止。' : '不限截止日期，选择日期后当天 23:59 截止。' }}</p>
      </div>
    </template>
    <template v-else>
      <div class="hw-row">
        <div class="hw-field">
          <label for="edit-homework-start" class="hw-label">开始日期</label>
          <input id="edit-homework-start" v-model="startDate" class="hw-input" type="date" :disabled="saving || homework.hasSubmissions" />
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
    <p v-if="error" role="alert" class="hw-alert">{{ error }}</p>
    <template #footer>
      <button type="button" class="footer-btn secondary" :disabled="saving || attachments.busy" @click="closeEdit">取消</button>
      <button type="button" class="footer-btn submit-btn" :disabled="!canSave" @click="save">
        <svg v-if="!saving" width="18" height="18" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" aria-hidden="true"><path d="m5 12 4 4L19 6" /></svg>
        {{ saving ? '保存中…' : '保存修改' }}
      </button>
    </template>
  </BaseDrawer>
  <ConfirmDialog :visible="confirmDelete" title="删除作业？" description="作业及附带的图片将被删除。学生已提交或已有打卡记录的作业不能删除。" confirm-text="删除" confirm-loading-text="删除中…" :confirm-disabled="deleting" icon="warning" @cancel="cancelDelete" @confirm="remove" />
</template>
<script setup lang="ts">
import { computed, ref, watch, onBeforeUnmount } from 'vue'
import { useHomework, type HomeworkListItem } from '@/composables/useHomework'
import { useToast } from '@shared/composables/useToast'
import BaseDrawer from '@shared/components/data/BaseDrawer.vue'
import CloseButton from '@shared/components/common/CloseButton.vue'
import ConfirmDialog from '@shared/components/common/ConfirmDialog.vue'
import AssignmentAttachmentEditor, { type AssignmentDraft } from './AssignmentAttachmentEditor.vue'
const props = defineProps<{ homework: HomeworkListItem }>()
const emit = defineEmits<{ saved: []; deleted: [] }>()
const { updateAssignment, deleteAssignment } = useHomework()
const { showToast } = useToast()
const editing = ref(false), saving = ref(false), confirmDelete = ref(false), deleting = ref(false)
const title = ref(''), instructions = ref(''), deadline = ref(''), startDate = ref(''), error = ref('')
const periodDays = ref(1)
const originalDeadlineDate = ref('')
const version = ref<number | undefined>()
const attachments = ref<AssignmentDraft>({ images: [], links: [] })
let disposed = false
onBeforeUnmount(() => { disposed = true })
const localDate = (value?: string | null) => {
  if (!value) return ''
  const date = new Date(value)
  if (!Number.isFinite(date.getTime())) return ''
  const pad = (n: number) => String(n).padStart(2, '0')
  return `${date.getFullYear()}-${pad(date.getMonth() + 1)}-${pad(date.getDate())}`
}
const openEdit = () => {
  if (!props.homework.canEdit || saving.value || deleting.value) return
  const task = props.homework
  title.value = task.title || ''
  instructions.value = task.assignmentInstructions ?? task.detail?.assignmentInstructions ?? ''
  deadline.value = localDate(task.deadline)
  originalDeadlineDate.value = deadline.value
  startDate.value = task.startDate || ''
  periodDays.value = task.periodDays || 1
  version.value = task.assignmentVersion
  attachments.value = {
    images: (task.attachments || []).filter(a => a.kind === 'image' && a.imagePath).map(a => ({ path: a.imagePath! })),
    links: (task.attachments || []).filter(a => a.kind === 'link' && a.url).map(a => a.url!),
  }
  error.value = ''; editing.value = true
}
const canSave = computed(() => props.homework.canEdit && !saving.value && !attachments.value.busy && !!title.value.trim()
  && attachments.value.links.every(link => /^https?:\/\/\S+$/i.test(link.trim()))
  && (props.homework.homeworkType !== 'Normal' || !deadline.value || Number.isFinite(new Date(deadline.value).getTime()))
  && (props.homework.homeworkType !== 'PeriodicCheckIn' || props.homework.hasSubmissions || (!!startDate.value && periodDays.value >= 1)))
const closeEdit = () => { if (!saving.value && !attachments.value.busy) editing.value = false }
const cancelDelete = () => { if (!deleting.value) confirmDelete.value = false }
const save = async () => {
  if (!canSave.value) return
  const id = props.homework.id
  saving.value = true; error.value = ''
  try {
    const date = deadline.value ? new Date(`${deadline.value}T23:59:59.999`).toISOString() : ''
    const result = await updateAssignment(id, {
      title: title.value.trim(), assignmentInstructions: instructions.value.trim(), expectedVersion: version.value,
      ...(props.homework.homeworkType === 'Normal'
        ? (deadline.value !== originalDeadlineDate.value ? { deadline: date } : {})
        : (props.homework.hasSubmissions ? {} : { startDate: startDate.value, periodDays: periodDays.value })),
      assignmentImagePaths: attachments.value.images.flatMap(item => item.path ? [item.path] : []),
      assignmentImagePartIds: attachments.value.images.flatMap(item => item.partId ? [item.partId] : []),
      assignmentLinks: attachments.value.links.map(link => link.trim()),
    })
    if (disposed || id !== props.homework.id) return
    if (result.success) { editing.value = false; showToast('作业已更新', 'success'); emit('saved') }
    else error.value = result.message
  } catch { if (!disposed && id === props.homework.id) error.value = '保存失败，请重试' }
  finally { saving.value = false }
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
watch(() => props.homework.id, () => { editing.value = false; confirmDelete.value = false; error.value = '' })
</script>
<style scoped>
.assignment-actions { display: flex; flex-wrap: wrap; gap: 10px; align-items: center; margin: 16px 0; }
.assignment-actions > button { padding: 9px 14px; border: 1px solid var(--color-border); border-radius: 8px; background: var(--color-surface); color: var(--color-text-primary); cursor: pointer; }
.assignment-actions > button:disabled { opacity: .5; cursor: default; }
.assignment-actions > .delete { color: var(--color-danger, #b42318); }
.hint { color: var(--color-text-muted); font-size: 12px; }
</style>

<style src="../styles/homework-form.css"></style>
