<template>
  <div class="mistake-edit">
    <div class="edit-header">
      <div class="edit-header-badge">
        <svg width="14" height="14" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round">
          <path d="M11 4H4a2 2 0 0 0-2 2v14a2 2 0 0 0 2 2h14a2 2 0 0 0 2-2v-7"/>
          <path d="M18.5 2.5a2.121 2.121 0 0 1 3 3L12 15l-4 1 1-4 9.5-9.5z"/>
        </svg>
        <span>教师批改</span>
      </div>
      <h3 class="edit-title">编辑错题</h3>
    </div>

    <div class="edit-form">
      <div class="form-group">
        <label class="form-label">科目</label>
        <select v-model="form.subject" class="form-select">
          <option value="0">请选择科目</option>
          <option v-for="(name, value) in subjectOptions" :key="value" :value="value">
            {{ name }}
          </option>
        </select>
      </div>

      <div class="form-group">
        <label class="form-label">年级</label>
        <select v-model="form.grade" class="form-select">
          <option value="0">请选择年级</option>
          <option v-for="(name, value) in gradeOptions" :key="value" :value="value">
            {{ name }}
          </option>
        </select>
      </div>

      <div class="form-group">
        <label class="form-label">错误类型</label>
        <select v-model="form.type" class="form-select">
          <option value="0">请选择错误类型</option>
          <option v-for="(name, value) in errorTypeOptions" :key="value" :value="value">
            {{ name }}
          </option>
        </select>
      </div>

      <div class="form-group">
        <label class="form-label">备注</label>
        <textarea v-model="form.description" class="form-textarea" placeholder="添加备注信息（可选）" rows="4"></textarea>
      </div>

      <div class="divider"></div>

      <div class="form-group">
        <label class="form-label danger-label">退回错题</label>
        <p class="return-hint">退回后错题将从错题本中移除，学生可在上传记录中查看退回原因</p>
        <div class="return-reason-options">
          <span
            v-for="reason in returnReasonOptions"
            :key="reason"
            class="reason-chip"
            :class="{ active: returnReason === reason }"
            @click="selectReturnReason(reason)"
          >
            {{ reason }}
          </span>
        </div>
        <textarea v-model="returnReason" class="form-textarea" placeholder="输入退回原因（如：图片模糊、拍摄不完整等）" rows="3"></textarea>
      </div>
    </div>

    <div class="edit-footer">
      <div class="footer-main-actions">
        <button class="btn btn-cancel" @click="handleCancel">取消</button>
        <button class="btn btn-save" :disabled="loading" @click="handleSave">
          <span v-if="loading">保存中...</span>
          <span v-else>保存修改</span>
        </button>
      </div>
      <button class="btn btn-return" :disabled="returning || !returnReason.trim()" @click="handleReturn">
        <svg width="16" height="16" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round">
          <polyline points="1 4 1 10 7 10"/>
          <path d="M3.51 15a9 9 0 1 0 2.13-9.36L1 10"/>
        </svg>
        <span v-if="returning">退回中...</span>
        <span v-else>退回此错题</span>
      </button>
    </div>
  </div>
</template>

<script setup lang="ts">
import { reactive, ref, computed } from 'vue'
import { useAuth } from '@/composables/useAuth'
import { useToast } from '@/composables/useToast'
import { useEnumOptions } from '@/composables/useEnumOptions'

interface Props {
  record: {
    id: string
    subject: number
    grade: number
    type: number
    description: string
  }
}

const props = defineProps<Props>()

const emit = defineEmits<{
  save: []
  close: []
}>()

const { selectedStudent, apiFetch } = useAuth()
const { showToast } = useToast()
const { enumOptions } = useEnumOptions()

const loading = ref(false)
const returning = ref(false)
const returnReason = ref('')
const returnReasonOptions = [
  '图片模糊不清',
  '拍摄不完整',
  '光线太暗',
  '字迹潦草',
  '科目分类错误',
  '图片重复',
  '与学习内容无关',
]

const subjectOptions = computed(() => {
  const map: Record<number, string> = {}
  for (const opt of enumOptions.value.subjects) {
    map[opt.value] = opt.displayName
  }
  return map
})

const gradeOptions = computed(() => {
  const map: Record<number, string> = {}
  for (const opt of enumOptions.value.grades) {
    map[opt.value] = opt.displayName
  }
  return map
})

const errorTypeOptions = computed(() => {
  const map: Record<number, string> = {}
  for (const opt of enumOptions.value.errorTypes) {
    map[opt.value] = opt.displayName
  }
  return map
})

const form = reactive({
  subject: props.record?.subject || 0,
  grade: props.record?.grade || 0,
  type: props.record?.type || 0,
  description: props.record?.description || '',
})

const handleCancel = () => {
  emit('close')
}

const selectReturnReason = (reason: string) => {
  returnReason.value = returnReason.value === reason ? '' : reason
}

const handleSave = async () => {
  if (!selectedStudent.value?.id) {
    showToast('请先选择学生', 'warning')
    return
  }

  loading.value = true
  try {
    const params = new URLSearchParams({
      studentId: selectedStudent.value.id,
    })

    const response = await apiFetch(`/api/mistake/${props.record.id}?${params}`, {
      method: 'PUT',
      headers: {
        'Content-Type': 'application/json',
      },
      body: JSON.stringify(form),
    })

    const result = await response.json()

    if (result.success) {
      showToast('保存成功', 'success')
      emit('save')
      emit('close')
    } else {
      showToast(result.message || '保存失败', 'warning')
    }
  } catch (error) {
    showToast('保存失败，请重试', 'warning')
  } finally {
    loading.value = false
  }
}

const handleReturn = async () => {
  if (!selectedStudent.value?.id) {
    showToast('请先选择学生', 'warning')
    return
  }

  if (!returnReason.value.trim()) {
    showToast('请输入退回原因', 'warning')
    return
  }

  returning.value = true
  try {
    const params = new URLSearchParams({
      studentId: selectedStudent.value.id,
    })

    const response = await apiFetch(`/api/mistake/${props.record.id}/return?${params}`, {
      method: 'POST',
      headers: {
        'Content-Type': 'application/json',
      },
      body: JSON.stringify({
        returnReason: returnReason.value,
      }),
    })

    const result = await response.json()

    if (result.success) {
      showToast('退回成功', 'success')
      emit('save')
      emit('close')
    } else {
      showToast(result.message || '退回失败', 'warning')
    }
  } catch (error) {
    showToast('退回失败，请重试', 'warning')
  } finally {
    returning.value = false
  }
}
</script>

<style scoped>
.mistake-edit {
  display: flex;
  flex-direction: column;
  height: 100%;
}

.edit-header {
  padding: 0 20px 16px;
  border-bottom: 1px solid var(--color-border-subtle);
}

.edit-header-badge {
  display: inline-flex;
  align-items: center;
  gap: 5px;
  padding: 3px 10px;
  background: var(--color-brand);
  color: #ffffff;
  border-radius: var(--radius-full);
  font-size: 11px;
  font-weight: 600;
  letter-spacing: 0.05em;
  margin-bottom: 8px;
}

.edit-title {
  margin: 0;
  font-size: 18px;
  font-weight: 600;
  color: var(--color-text-primary);
  letter-spacing: -0.01em;
}

.edit-form {
  flex: 1;
  padding: 20px;
  overflow-y: auto;
  -webkit-overflow-scrolling: touch;
  padding-bottom: 24px;
}

.form-group {
  margin-bottom: 20px;
}

.form-label {
  display: block;
  margin-bottom: 8px;
  font-size: 14px;
  font-weight: 500;
  color: var(--color-text-secondary);
}

.danger-label {
  color: var(--color-accent-red);
}

.return-hint {
  font-size: 12px;
  color: var(--color-text-muted);
  margin: 0 0 10px;
  line-height: 1.5;
}

.form-select,
.form-textarea {
  width: 100%;
  padding: 10px 14px;
  font-size: 16px;
  color: var(--color-text-primary);
  background: var(--color-surface-elevated);
  border: 1px solid var(--color-border);
  border-radius: var(--radius-md);
  transition: all 0.25s var(--ease-out-expo);
  outline: none;
  box-sizing: border-box;
}

.form-select:focus,
.form-textarea:focus {
  border-color: var(--color-border-hover);
  box-shadow: 0 0 0 3px rgba(168, 162, 158, 0.08);
}

.form-textarea {
  resize: vertical;
  min-height: 80px;
}

.return-reason-options {
  display: flex;
  flex-wrap: wrap;
  gap: 8px;
  margin-bottom: 10px;
}

.reason-chip {
  display: inline-flex;
  align-items: center;
  padding: 8px 14px;
  font-size: 13px;
  color: var(--color-text-secondary);
  background: var(--color-surface-subtle);
  border: 1px solid var(--color-border);
  border-radius: var(--radius-full);
  cursor: pointer;
  transition: all 0.25s var(--ease-out-expo);
  user-select: none;
  -webkit-user-select: none;
}

.reason-chip:active {
  transform: scale(0.96);
}

@media (hover: hover) and (pointer: fine) {
  .reason-chip:hover {
    background: var(--color-border);
    border-color: var(--color-border-hover);
  }
}

.reason-chip.active {
  color: #ffffff;
  background: var(--color-brand);
  border-color: var(--color-brand);
}

.divider {
  height: 1px;
  background: var(--color-border-subtle);
  margin: 24px 0;
}

.edit-footer {
  flex-shrink: 0;
  padding: 16px 20px;
  padding-bottom: max(20px, env(safe-area-inset-bottom));
  border-top: 1px solid var(--color-border-subtle);
  background: var(--color-surface-elevated);
  display: flex;
  flex-direction: column;
  gap: 10px;
}

.footer-main-actions {
  display: flex;
  gap: 12px;
}

.btn {
  height: 48px;
  border: none;
  border-radius: var(--radius-md);
  font-size: 15px;
  font-weight: 500;
  cursor: pointer;
  transition: all 0.25s var(--ease-out-expo);
  display: flex;
  align-items: center;
  justify-content: center;
  gap: 6px;
  -webkit-tap-highlight-color: transparent;
}

.btn-cancel {
  flex: 0 0 auto;
  padding: 0 24px;
  background: var(--color-surface-subtle);
  color: var(--color-text-secondary);
}

.btn-cancel:active {
  background: var(--color-border);
}

@media (hover: hover) and (pointer: fine) {
  .btn-cancel:hover {
    background: var(--color-border);
  }
}

.btn-save {
  flex: 1;
  background: var(--color-brand);
  color: #ffffff;
  box-shadow: 0 1px 2px rgba(41, 37, 36, 0.08);
}

.btn-save:active:not(:disabled) {
  transform: scale(0.97);
  box-shadow: var(--shadow-active);
}

@media (hover: hover) and (pointer: fine) {
  .btn-save:hover:not(:disabled) {
    background: var(--color-brand-light);
    transform: translateY(-1px);
    box-shadow: var(--shadow-hover);
  }
}

.btn-save:disabled {
  opacity: 0.5;
  cursor: not-allowed;
}

.btn-return {
  width: 100%;
  background: var(--color-surface-elevated);
  color: var(--color-accent-red);
  border: 1.5px solid #fecaca;
}

.btn-return:active:not(:disabled) {
  transform: scale(0.97);
  background: var(--color-accent-red-bg);
  border-color: #fca5a5;
}

@media (hover: hover) and (pointer: fine) {
  .btn-return:hover:not(:disabled) {
    background: var(--color-accent-red-bg);
    border-color: #fca5a5;
  }
}

.btn-return:disabled {
  opacity: 0.4;
  cursor: not-allowed;
}

@media (min-width: 768px) {
  .edit-footer {
    flex-direction: row;
    align-items: center;
  }

  .footer-main-actions {
    flex: 1;
  }

  .btn-return {
    width: auto;
    flex-shrink: 0;
  }
}
</style>
