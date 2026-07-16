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
            <span v-if="student.isDefault" class="default-tag">默认</span>
          </div>
          <div class="student-meta">
            {{ formatMeta(student) }}
          </div>
        </div>
        <div class="card-actions">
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
import { useStudentContext, type SharedStudent } from '@shared/composables/useStudentContext'
import BaseDrawer from '@shared/components/data/BaseDrawer.vue'
import CloseButton from '@shared/components/common/CloseButton.vue'

const emit = defineEmits<{
  confirm: [student: SharedStudent]
  cancel: []
}>()

const { students, selectedStudent, defaultStudentId, showStudentSelector, closeStudentSelector, selectStudent, setDefaultStudent } = useStudentContext()

const selectedId = ref<string | null>(null)

// 统一三端判断：当前选中 ≠ default OR 当前选中非 isDefault（合并 user_portal 与 teacher/assistant 逻辑）
const showSetDefaultAction = computed(() => {
  if (!selectedId.value) return false
  return selectedId.value !== defaultStudentId.value
    || !selectedStudent.value?.isDefault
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

const handleSelect = (student: SharedStudent) => {
  selectedId.value = student.id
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

const formatMeta = (student: SharedStudent): string => {
  const parts = []
  // 兼容各 Portal Student 扩展字段（gradeName/grade/school），通过 as any 访问
  const ext = student as unknown as { gradeName?: string; grade?: string; school?: string }
  if (ext.gradeName) parts.push(ext.gradeName)
  else if (ext.grade) parts.push(ext.grade)
  if (ext.school) parts.push(ext.school)
  return parts.join(' · ') || '暂无信息'
}
</script>

<style scoped>
.selector-header {
  text-align: center;
  margin-bottom: 28px;
}

.selector-title {
  font-family: 'Noto Serif SC', 'Songti SC', 'STSong', 'SimSun', serif;
  font-size: 22px;
  color: var(--color-text-primary);
  margin-bottom: 8px;
  font-weight: 600;
}

.student-list {
  display: flex;
  flex-direction: column;
  gap: 12px;
  margin-bottom: 24px;
  max-height: 320px;
  overflow-y: auto;
  scrollbar-width: thin;
  scrollbar-color: color-mix(in srgb, var(--color-border) 60%, transparent) transparent;
  -webkit-overflow-scrolling: touch;
}

.student-list::-webkit-scrollbar {
  width: 6px;
}

.student-list::-webkit-scrollbar-track {
  background: transparent;
}

.student-list::-webkit-scrollbar-thumb {
  background: color-mix(in srgb, var(--color-border) 60%, transparent);
  border-radius: 3px;
}

.student-card {
  display: flex;
  align-items: center;
  gap: 14px;
  padding: 16px;
  background: var(--color-surface);
  border: 1.5px solid var(--color-border);
  border-radius: var(--radius-lg);
  cursor: pointer;
  transition: all 0.3s var(--ease-out-quart);
  position: relative;
}

.student-card:hover {
  border-color: var(--color-border-hover);
  box-shadow: 0 8px 20px -6px color-mix(in srgb, var(--color-brand) 6%, transparent);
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
  background: var(--color-border);
  display: flex;
  align-items: center;
  justify-content: center;
  font-size: 16px;
  font-weight: 600;
  color: var(--color-text-secondary);
  flex-shrink: 0;
  transition: all 0.3s var(--ease-out-quart);
}

.student-card.active .student-avatar {
  background: var(--color-brand);
  color: var(--color-surface-elevated);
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
  background: var(--color-border);
  padding: 2px 8px;
  border-radius: 6px;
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

.check-icon {
  width: 28px;
  height: 28px;
  border-radius: 50%;
  background: var(--color-brand);
  color: var(--color-surface-elevated);
  display: flex;
  align-items: center;
  justify-content: center;
  flex-shrink: 0;
  opacity: 0;
  transform: scale(0.6);
  transition: all 0.3s var(--ease-out-quart);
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
  color: var(--color-surface-elevated);
  border: none;
  border-radius: var(--radius-md);
  font-size: 15px;
  font-weight: 500;
  cursor: pointer;
  transition: all 0.3s var(--ease-out-quart);
  letter-spacing: 0.05em;
}

.confirm-btn:hover:not(:disabled) {
  background: var(--color-brand-light);
  transform: translateY(-2px);
  box-shadow: 0 10px 24px -5px color-mix(in srgb, var(--color-brand) 20%, transparent);
}

.confirm-btn:active:not(:disabled) {
  transform: translateY(0);
}

.confirm-btn:disabled {
  opacity: 0.4;
  cursor: not-allowed;
}

.secondary-btn {
  height: 48px;
  padding: 0 20px;
  background: var(--color-surface);
  color: var(--color-text-secondary);
  border: 1.5px solid var(--color-border-hover);
  border-radius: var(--radius-md);
  font-size: 15px;
  font-weight: 500;
  cursor: pointer;
  transition: all 0.3s var(--ease-out-quart);
  letter-spacing: 0.05em;
  white-space: nowrap;
}

.secondary-btn:hover {
  border-color: var(--color-brand-lighter);
  background: var(--color-surface-subtle);
  color: var(--color-text-primary);
}

.secondary-btn:active {
  transform: translateY(0);
}
</style>
