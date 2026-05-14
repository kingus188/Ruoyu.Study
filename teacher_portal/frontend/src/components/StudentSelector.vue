<template>
  <BaseDrawer :visible="showStudentSelector" @close="handleCancel">
    <template #header>
      <CloseButton @click="closeStudentSelector" />
    </template>

    <div class="selector-header">
      <h2 class="selector-title">选择学生</h2>
    </div>

    <div class="student-list">
      <div
        v-for="student in sortedStudents"
        :key="student.id"
        class="student-card"
        :class="{ active: selectedId === student.id }"
        @click="handleSelect(student)"
      >
        <div class="student-avatar">
          {{ getAvatarText(student.name) }}
        </div>
        <div class="student-info">
          <div class="student-name-row">
            <span class="student-name">{{ student.name }}</span>
            <span v-if="isDefault(student)" class="default-tag">默认</span>
          </div>
          <div class="student-meta">
            {{ formatMeta(student) }}
          </div>
        </div>
        <div class="card-actions">
          <button
            v-if="!isDefault(student)"
            class="set-default-btn"
            @click.stop="handleSetDefault(student)"
          >
            设为默认
          </button>
          <div class="check-icon" :class="{ visible: selectedId === student.id }">
            <svg width="20" height="20" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2.5">
              <polyline points="20 6 9 17 4 12"/>
            </svg>
          </div>
        </div>
      </div>
    </div>

    <div class="bottom-actions">
      <button
        v-if="showSetDefaultAction"
        class="secondary-btn"
        @click="handleSetDefaultAndConfirm"
      >
        设为默认
      </button>
      <button class="confirm-btn" :disabled="!selectedId" @click="handleConfirm">
        确认选择
      </button>
    </div>
  </BaseDrawer>
</template>

<script setup lang="ts">
import { ref, watch, computed } from 'vue'
import { useAuth } from '@/composables/useAuth'
import type { Student } from '@/types'
import BaseDrawer from './BaseDrawer.vue'
import CloseButton from './CloseButton.vue'

const emit = defineEmits<{
  confirm: [student: Student]
  cancel: []
}>()

const { students, selectedStudent, showStudentSelector, closeStudentSelector, selectStudent, setDefaultStudent } = useAuth()

const selectedId = ref<string | null>(null)

const showSetDefaultAction = computed(() => {
  if (!selectedId.value) return false
  const student = students.value.find(s => s.id === selectedId.value)
  return student && !student.isDefault
})

const sortedStudents = computed(() => {
  const list = [...students.value]
  list.sort((a, b) => {
    const aDefault = a.isDefault ? 1 : 0
    const bDefault = b.isDefault ? 1 : 0
    return bDefault - aDefault
  })
  return list
})

watch(showStudentSelector, (newVal) => {
  if (newVal) {
    selectedId.value = selectedStudent.value?.id || null
  }
})

const handleSelect = (student: Student) => {
  selectedId.value = student.id
}

const handleSetDefault = (student: Student) => {
  setDefaultStudent(student.id)
}

const handleSetDefaultAndConfirm = () => {
  if (!selectedId.value) return
  setDefaultStudent(selectedId.value)
  handleConfirm()
}

const handleConfirm = () => {
  const student = students.value.find(s => s.id === selectedId.value)
  if (student) {
    selectStudent(student)
    closeStudentSelector()
    emit('confirm', student)
  }
}

const handleCancel = () => {
  closeStudentSelector()
  emit('cancel')
}

const getAvatarText = (name: string): string => {
  if (!name) return '?'
  return name.slice(0, 1)
}

const isDefault = (student: Student): boolean => {
  return student.isDefault
}

const formatMeta = (student: Student): string => {
  const parts = []
  if (student.gradeName) parts.push(student.gradeName)
  else if (student.grade) parts.push(student.grade)
  return parts.join(' · ') || '暂无信息'
}
</script>

<style scoped>
.selector-header {
  text-align: center;
  margin-bottom: 28px;
}

.selector-title {
  font-size: 20px;
  color: var(--color-text-primary);
  margin-bottom: 8px;
  font-weight: 600;
  letter-spacing: -0.02em;
}

.student-list {
  display: flex;
  flex-direction: column;
  gap: 12px;
  margin-bottom: 24px;
  max-height: 320px;
  overflow-y: auto;
  -webkit-overflow-scrolling: touch;
}

.student-card {
  display: flex;
  align-items: center;
  gap: 14px;
  padding: 16px;
  background: var(--color-surface-elevated);
  border: 1.5px solid var(--color-border-subtle);
  border-radius: var(--radius-lg);
  cursor: pointer;
  transition: all 0.3s var(--ease-out-expo);
  position: relative;
}

.student-card:active {
  transform: scale(0.985);
}

@media (hover: hover) and (pointer: fine) {
  .student-card:hover {
    border-color: var(--color-border-hover);
    box-shadow: var(--shadow-rest);
  }
}

.student-card.active {
  border-color: var(--color-brand);
  background: var(--color-surface-subtle);
}

.student-card.active::before {
  content: '';
  position: absolute;
  left: 0;
  top: 12px;
  bottom: 12px;
  width: 3px;
  background: var(--color-brand);
  border-radius: 0 2px 2px 0;
}

.student-avatar {
  width: 44px;
  height: 44px;
  border-radius: 50%;
  background: var(--color-surface-subtle);
  display: flex;
  align-items: center;
  justify-content: center;
  font-size: 16px;
  font-weight: 600;
  color: var(--color-text-secondary);
  flex-shrink: 0;
  transition: all 0.3s ease;
}

.student-card.active .student-avatar {
  background: var(--color-brand);
  color: #ffffff;
}

.student-info {
  flex: 1;
  min-width: 0;
}

.student-name-row {
  display: flex;
  align-items: center;
  gap: 8px;
  margin-bottom: 4px;
}

.student-name {
  font-size: 15px;
  font-weight: 500;
  color: var(--color-text-primary);
}

.student-card.active .student-name {
  font-weight: 600;
}

.default-tag {
  font-size: 11px;
  color: var(--color-text-muted);
  background: var(--color-surface-subtle);
  padding: 2px 8px;
  border-radius: var(--radius-sm);
  font-weight: 500;
}

.student-meta {
  font-size: 13px;
  color: var(--color-text-muted);
  white-space: nowrap;
  overflow: hidden;
  text-overflow: ellipsis;
}

.card-actions {
  display: flex;
  align-items: center;
  gap: 8px;
  flex-shrink: 0;
}

.set-default-btn {
  font-size: 12px;
  color: var(--color-text-tertiary);
  background: transparent;
  border: 1px solid var(--color-border);
  border-radius: var(--radius-sm);
  padding: 4px 10px;
  cursor: pointer;
  transition: all 0.3s var(--ease-out-expo);
  opacity: 0;
  transform: translateX(4px);
  white-space: nowrap;
}

.student-card:hover .set-default-btn {
  opacity: 1;
  transform: translateX(0);
}

.set-default-btn:hover {
  color: var(--color-text-primary);
  border-color: var(--color-brand);
  background: var(--color-surface-subtle);
}

@media (max-width: 767px) {
  .set-default-btn {
    display: none;
  }
}

.check-icon {
  width: 28px;
  height: 28px;
  border-radius: 50%;
  background: var(--color-brand);
  color: #ffffff;
  display: flex;
  align-items: center;
  justify-content: center;
  flex-shrink: 0;
  opacity: 0;
  transform: scale(0.6);
  transition: all 0.3s var(--ease-out-expo);
}

.check-icon.visible {
  opacity: 1;
  transform: scale(1);
}

.bottom-actions {
  display: flex;
  gap: 12px;
}

.confirm-btn {
  flex: 1;
  height: 48px;
  background: var(--color-brand);
  color: #ffffff;
  border: none;
  border-radius: var(--radius-md);
  font-size: 15px;
  font-weight: 500;
  cursor: pointer;
  transition: all 0.35s var(--ease-out-expo);
  letter-spacing: 0.02em;
}

.confirm-btn:active:not(:disabled) {
  transform: scale(0.97);
  box-shadow: var(--shadow-active);
}

@media (hover: hover) and (pointer: fine) {
  .confirm-btn:hover:not(:disabled) {
    background: var(--color-brand-light);
    transform: translateY(-1px);
    box-shadow: var(--shadow-hover);
  }
}

.confirm-btn:disabled {
  opacity: 0.4;
  cursor: not-allowed;
}

.secondary-btn {
  height: 48px;
  padding: 0 20px;
  background: var(--color-surface-elevated);
  color: var(--color-text-secondary);
  border: 1.5px solid var(--color-border);
  border-radius: var(--radius-md);
  font-size: 15px;
  font-weight: 500;
  cursor: pointer;
  transition: all 0.3s var(--ease-out-expo);
  letter-spacing: 0.02em;
  white-space: nowrap;
}

.secondary-btn:active {
  transform: scale(0.97);
  background: var(--color-surface-subtle);
}

@media (hover: hover) and (pointer: fine) {
  .secondary-btn:hover {
    border-color: var(--color-border-hover);
    background: var(--color-surface-subtle);
    color: var(--color-text-primary);
  }
}
</style>
