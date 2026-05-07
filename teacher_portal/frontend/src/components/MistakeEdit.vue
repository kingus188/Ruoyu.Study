<template>
  <div class="mistake-edit">
    <div class="edit-header">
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
        <label class="form-label">退回原因</label>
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
      <button class="btn btn-return" :disabled="returning" @click="handleReturn">
        <span v-if="returning">退回中...</span>
        <span v-else>退回</span>
      </button>
      <button class="btn btn-cancel" @click="handleCancel">取消</button>
      <button class="btn btn-save" :disabled="loading" @click="handleSave">
        <span v-if="loading">保存中...</span>
        <span v-else>保存</span>
      </button>
    </div>
  </div>
</template>

<script setup lang="ts">
import { reactive, ref } from 'vue'
import { useAuth } from '@/composables/useAuth'
import { useToast } from '@/composables/useToast'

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

const subjectOptions = {
  1: '数学', 2: '语文', 3: '英语', 4: '物理',
  5: '化学', 6: '生物', 7: '历史', 8: '地理', 9: '政治',
}

const gradeOptions = {
  1: '一年级', 2: '二年级', 3: '三年级',
  4: '四年级', 5: '五年级', 6: '六年级',
  7: '初一', 8: '初二', 9: '初三',
  10: '高一', 11: '高二', 12: '高三',
}

const errorTypeOptions = {
  1: '计算错误', 2: '概念混淆', 3: '审题不清',
  4: '方法错误', 5: '粗心大意',
}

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
  border-bottom: 1px solid #f0f0ee;
}

.edit-title {
  margin: 0;
  font-size: 18px;
  font-weight: 600;
  color: #44403c;
}

.edit-form {
  flex: 1;
  padding: 20px;
  overflow-y: auto;
}

.form-group {
  margin-bottom: 20px;
}

.form-label {
  display: block;
  margin-bottom: 8px;
  font-size: 14px;
  font-weight: 500;
  color: #57534e;
}

.form-select,
.form-textarea {
  width: 100%;
  padding: 10px 14px;
  font-size: 14px;
  color: #44403c;
  background: #ffffff;
  border: 1px solid #e7e5e4;
  border-radius: 10px;
  transition: all 0.2s ease;
  outline: none;
  box-sizing: border-box;
}

.form-select:focus,
.form-textarea:focus {
  border-color: #a8a29e;
  box-shadow: 0 0 0 3px rgba(168, 162, 158, 0.1);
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
  padding: 6px 14px;
  font-size: 13px;
  color: #57534e;
  background: #f5f5f4;
  border: 1px solid #e7e5e4;
  border-radius: 20px;
  cursor: pointer;
  transition: all 0.2s ease;
  user-select: none;
}

.reason-chip:hover {
  background: #e7e5e4;
  border-color: #d6d3d1;
}

.reason-chip.active {
  color: #ffffff;
  background: #44403c;
  border-color: #44403c;
}

.divider {
  height: 1px;
  background: #f0f0ee;
  margin: 24px 0;
}

.edit-footer {
  display: flex;
  gap: 12px;
  padding: 16px 20px 24px;
  border-top: 1px solid #f0f0ee;
}

.btn {
  flex: 1;
  height: 44px;
  border: none;
  border-radius: 12px;
  font-size: 15px;
  font-weight: 500;
  cursor: pointer;
  transition: all 0.2s ease;
}

.btn-return {
  background: #fee2e2;
  color: #dc2626;
}

.btn-return:hover:not(:disabled) {
  background: #fecaca;
  transform: translateY(-1px);
}

.btn-return:disabled {
  opacity: 0.5;
  cursor: not-allowed;
}

.btn-cancel {
  background: #f5f5f4;
  color: #57534e;
}

.btn-cancel:hover {
  background: #e7e5e4;
}

.btn-save {
  background: #44403c;
  color: #ffffff;
}

.btn-save:hover:not(:disabled) {
  background: #57534e;
  transform: translateY(-1px);
}

.btn-save:disabled {
  opacity: 0.5;
  cursor: not-allowed;
}
</style>
