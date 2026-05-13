<template>
  <BaseDrawer :visible="visible" max-width="480px" @close="handleClose">
    <template #header>
      <CloseButton @click="handleClose" />
    </template>

    <div class="convert-dialog">
      <h2 class="dialog-title">转为错题</h2>
      <p class="dialog-desc">将此上传记录转为错题，请选择科目和年级</p>

      <div v-if="record" class="record-preview">
        <div class="preview-image" v-if="record.thumbnailUrls.length > 0">
          <img :src="record.thumbnailUrls[0]" alt="预览" />
          <span v-if="record.imageCount > 1" class="preview-count">{{ record.imageCount }}张</span>
        </div>
        <div class="preview-info">
          <span class="preview-status">{{ record.statusName }}</span>
          <span class="preview-time">{{ formatTime(record.createdAt) }}</span>
        </div>
      </div>

      <div class="form-section">
        <div class="form-group">
          <label class="form-label">科目 <span class="required">*</span></label>
          <div class="option-grid">
            <button
              v-for="opt in subjectOptions"
              :key="opt.value"
              class="option-btn"
              :class="{ active: selectedSubject === opt.value, [getSubjectClass(opt.label)]: selectedSubject === opt.value }"
              @click="selectedSubject = opt.value"
            >
              {{ opt.label }}
            </button>
          </div>
        </div>

        <div class="form-group">
          <label class="form-label">年级 <span class="required">*</span></label>
          <div class="option-grid grade-grid">
            <button
              v-for="opt in gradeOptions"
              :key="opt.value"
              class="option-btn"
              :class="{ active: selectedGrade === opt.value }"
              @click="selectedGrade = opt.value"
            >
              {{ opt.label }}
            </button>
          </div>
        </div>
      </div>

      <div class="form-actions">
        <button class="cancel-btn" @click="handleClose">取消</button>
        <button
          class="submit-btn"
          :disabled="!canSubmit || isSubmitting"
          @click="handleSubmit"
        >
          <div v-if="isSubmitting" class="btn-spinner"></div>
          <span v-else>确认转错题</span>
        </button>
      </div>

      <Transition name="toast">
        <div v-if="errorMessage" class="error-message">
          <svg width="16" height="16" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2">
            <circle cx="12" cy="12" r="10"/>
            <line x1="15" y1="9" x2="9" y2="15"/>
            <line x1="9" y1="9" x2="15" y2="15"/>
          </svg>
          {{ errorMessage }}
        </div>
      </Transition>
    </div>
  </BaseDrawer>
</template>

<script setup lang="ts">
import { ref, computed, watch } from 'vue'
import { useAuth } from '@/composables/useAuth'
import type { PendingRecordItem } from '@/types'
import { SUBJECT_OPTIONS, GRADE_OPTIONS } from '@/types'
import { formatTime, getSubjectClass } from '@/utils/record'
import BaseDrawer from './BaseDrawer.vue'
import CloseButton from './CloseButton.vue'

const props = defineProps<{
  visible: boolean
  record: PendingRecordItem | null
}>()

const emit = defineEmits<{
  close: []
  converted: []
}>()

const { apiFetch, userInfo } = useAuth()

const selectedSubject = ref(0)
const selectedGrade = ref(0)
const isSubmitting = ref(false)
const errorMessage = ref('')

const subjectOptions = computed(() => {
  const teacherSubjects = (userInfo.value?.subjects as number[]) || []
  if (teacherSubjects.length === 0) return SUBJECT_OPTIONS
  return SUBJECT_OPTIONS.filter(opt => teacherSubjects.includes(opt.value))
})
const gradeOptions = GRADE_OPTIONS

const canSubmit = computed(() => {
  return selectedSubject.value > 0 && selectedGrade.value > 0
})

watch(() => props.visible, (newVal) => {
  if (newVal) {
    selectedSubject.value = 0
    selectedGrade.value = 0
    isSubmitting.value = false
    errorMessage.value = ''
  }
})

const handleClose = () => {
  emit('close')
}

const handleSubmit = async () => {
  if (!props.record || !canSubmit.value) return

  isSubmitting.value = true
  errorMessage.value = ''

  try {
    const response = await apiFetch(`/api/upload-record/${props.record.id}/convert-to-mistake`, {
      method: 'POST',
      headers: { 'Content-Type': 'application/json' },
      body: JSON.stringify({
        studentId: props.record.studentId,
        subject: selectedSubject.value,
        grade: selectedGrade.value,
      }),
    })

    const result = await response.json()

    if (result.Success || result.success) {
      emit('converted')
    } else {
      errorMessage.value = result.Message || result.message || '转错题失败，请重试'
    }
  } catch (err: any) {
    errorMessage.value = err.message || '网络错误，请重试'
  } finally {
    isSubmitting.value = false
  }
}
</script>

<style scoped>
.convert-dialog {
  display: flex;
  flex-direction: column;
  gap: 20px;
}

.dialog-title {
  font-size: 20px;
  color: var(--color-text-primary);
  font-weight: 600;
  letter-spacing: -0.02em;
  text-align: center;
}

.dialog-desc {
  font-size: 13px;
  color: var(--color-text-muted);
  text-align: center;
  margin-top: -12px;
}

.record-preview {
  display: flex;
  align-items: center;
  gap: 12px;
  padding: 12px;
  background: var(--color-surface-subtle);
  border-radius: var(--radius-md);
  border: 1px solid var(--color-border-subtle);
}

.preview-image {
  position: relative;
  width: 56px;
  height: 56px;
  border-radius: var(--radius-sm);
  overflow: hidden;
  flex-shrink: 0;
}

.preview-image img {
  width: 100%;
  height: 100%;
  object-fit: cover;
}

.preview-count {
  position: absolute;
  bottom: 2px;
  right: 2px;
  padding: 1px 5px;
  background: rgba(0, 0, 0, 0.6);
  border-radius: 4px;
  color: #fff;
  font-size: 10px;
  font-weight: 500;
}

.preview-info {
  display: flex;
  flex-direction: column;
  gap: 4px;
}

.preview-status {
  font-size: 13px;
  font-weight: 500;
  color: var(--color-text-primary);
}

.preview-time {
  font-size: 12px;
  color: var(--color-text-muted);
}

.form-section {
  display: flex;
  flex-direction: column;
  gap: 20px;
}

.form-group {
  display: flex;
  flex-direction: column;
  gap: 10px;
}

.form-label {
  font-size: 14px;
  font-weight: 600;
  color: var(--color-text-primary);
}

.required {
  color: #ef4444;
}

.option-grid {
  display: grid;
  grid-template-columns: repeat(3, 1fr);
  gap: 8px;
}

.grade-grid {
  grid-template-columns: repeat(4, 1fr);
}

.option-btn {
  padding: 10px 8px;
  border: 1.5px solid var(--color-border);
  background: var(--color-surface-elevated);
  border-radius: var(--radius-md);
  font-size: 13px;
  font-weight: 500;
  color: var(--color-text-secondary);
  cursor: pointer;
  transition: all 0.25s var(--ease-out-expo);
  -webkit-tap-highlight-color: transparent;
  text-align: center;
}

.option-btn:active {
  transform: scale(0.95);
}

.option-btn.active {
  border-color: var(--color-brand);
  color: var(--color-brand);
  background: var(--color-surface-subtle);
  font-weight: 600;
}

.option-btn.active.math { border-color: #1d4ed8; color: #1d4ed8; background: #eff6ff; }
.option-btn.active.chinese { border-color: #a16207; color: #a16207; background: #fefce8; }
.option-btn.active.english { border-color: #15803d; color: #15803d; background: #f0fdf4; }
.option-btn.active.physics { border-color: #c2410c; color: #c2410c; background: #fff7ed; }
.option-btn.active.chemistry { border-color: #a21caf; color: #a21caf; background: #fdf4ff; }
.option-btn.active.biology { border-color: #047857; color: #047857; background: #ecfdf5; }
.option-btn.active.history { border-color: #be123c; color: #be123c; background: #fff1f2; }
.option-btn.active.geography { border-color: #0369a1; color: #0369a1; background: #f0f9ff; }
.option-btn.active.politics { border-color: #7c3aed; color: #7c3aed; background: #faf5ff; }

@media (hover: hover) and (pointer: fine) {
  .option-btn:hover:not(.active) {
    border-color: var(--color-border-hover);
    background: var(--color-surface-subtle);
  }
}

.form-actions {
  display: flex;
  gap: 12px;
  margin-top: 4px;
}

.cancel-btn {
  flex: 1;
  height: 48px;
  background: var(--color-surface-elevated);
  border: 1px solid var(--color-border);
  border-radius: var(--radius-md);
  font-size: 15px;
  font-weight: 500;
  color: var(--color-text-secondary);
  cursor: pointer;
  transition: all 0.25s var(--ease-out-expo);
  -webkit-tap-highlight-color: transparent;
}

.cancel-btn:active {
  transform: scale(0.97);
  background: var(--color-surface-subtle);
}

.submit-btn {
  flex: 2;
  height: 48px;
  background: var(--color-brand);
  color: #ffffff;
  border: none;
  border-radius: var(--radius-md);
  font-size: 15px;
  font-weight: 500;
  cursor: pointer;
  transition: all 0.35s var(--ease-out-expo);
  -webkit-tap-highlight-color: transparent;
  display: flex;
  align-items: center;
  justify-content: center;
  gap: 8px;
}

.submit-btn:active:not(:disabled) {
  transform: scale(0.97);
}

.submit-btn:disabled {
  opacity: 0.5;
  cursor: not-allowed;
}

@media (hover: hover) and (pointer: fine) {
  .submit-btn:hover:not(:disabled) {
    opacity: 0.9;
    transform: translateY(-1px);
  }
}

.btn-spinner {
  width: 18px;
  height: 18px;
  border: 2px solid rgba(255, 255, 255, 0.3);
  border-top-color: #ffffff;
  border-radius: 50%;
  animation: spin 0.6s linear infinite;
}

@keyframes spin {
  to { transform: rotate(360deg); }
}

.error-message {
  display: flex;
  align-items: center;
  gap: 8px;
  padding: 10px 14px;
  background: rgba(254, 242, 242, 0.95);
  border: 1px solid #fecaca;
  border-radius: var(--radius-md);
  font-size: 13px;
  color: #991b1b;
}

.toast-enter-active {
  animation: toastIn 0.3s var(--ease-out-expo) forwards;
}

.toast-leave-active {
  animation: toastOut 0.2s var(--ease-out-expo) forwards;
}

@keyframes toastIn {
  from { opacity: 0; transform: translateY(-8px); }
  to { opacity: 1; transform: translateY(0); }
}

@keyframes toastOut {
  from { opacity: 1; transform: translateY(0); }
  to { opacity: 0; transform: translateY(-8px); }
}
</style>
