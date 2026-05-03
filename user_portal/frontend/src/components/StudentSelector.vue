<template>
  <Teleport to="body">
    <Transition name="modal">
      <div v-if="showStudentSelector" class="selector-overlay" @click="handleOverlayClick">
        <div class="selector-drawer" @click.stop>
          <div class="drawer-handle" />
          <button class="close-btn" @click="closeStudentSelector">
            <svg width="16" height="16" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2">
              <line x1="18" y1="6" x2="6" y2="18"/>
              <line x1="6" y1="6" x2="18" y2="18"/>
            </svg>
          </button>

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
        </div>
      </div>
    </Transition>
  </Teleport>
</template>

<script setup>
import { ref, watch, onMounted, onUnmounted, computed } from 'vue'
import { useAuth } from '@/composables/useAuth'

const emit = defineEmits(['confirm', 'cancel'])

const { students, selectedStudent, showStudentSelector, closeStudentSelector, selectStudent, setDefaultStudent } = useAuth()

const selectedId = ref(null)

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
    document.body.style.overflow = 'hidden'
  } else {
    document.body.style.overflow = ''
  }
})

const handleEscapeKey = (e) => {
  if (e.key === 'Escape' && showStudentSelector.value) {
    handleCancel()
  }
}

onMounted(() => {
  document.addEventListener('keydown', handleEscapeKey)
})

onUnmounted(() => {
  document.removeEventListener('keydown', handleEscapeKey)
})

const handleOverlayClick = (e) => {
  if (e.target === e.currentTarget) {
    handleCancel()
  }
}

const handleSelect = (student) => {
  selectedId.value = student.id
}

const handleSetDefault = (student) => {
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

const getAvatarText = (name) => {
  if (!name) return '?'
  return name.slice(0, 1)
}

const isDefault = (student) => {
  return student.isDefault
}

const formatMeta = (student) => {
  const parts = []
  if (student.gradeName) parts.push(student.gradeName)
  else if (student.grade) parts.push(student.grade)
  if (student.school) parts.push(student.school)
  return parts.join(' · ') || '暂无信息'
}
</script>

<style scoped>
.selector-overlay {
  position: fixed;
  inset: 0;
  background: rgba(68, 64, 60, 0.35);
  backdrop-filter: blur(12px);
  -webkit-backdrop-filter: blur(12px);
  z-index: 50;
  display: flex;
  align-items: flex-end;
  justify-content: center;
}

@media (min-width: 768px) {
  .selector-overlay {
    align-items: center;
  }
}

.selector-drawer {
  width: 100%;
  max-width: 420px;
  background: #ffffff;
  border-radius: 24px 24px 0 0;
  padding: 24px 24px 40px;
  position: relative;
  box-shadow: 0 -8px 32px rgba(68, 64, 60, 0.08);
}

@media (min-width: 768px) {
  .selector-drawer {
    border-radius: 24px;
    box-shadow: 0 20px 48px -10px rgba(68, 64, 60, 0.1);
  }
}

.modal-enter-active .selector-overlay {
  animation: overlayFadeIn 0.4s cubic-bezier(0.4, 0, 0.2, 1) forwards;
}

.modal-leave-active .selector-overlay {
  animation: overlayFadeOut 0.4s cubic-bezier(0.4, 0, 0.2, 1) forwards;
}

.modal-enter-active .selector-drawer {
  animation: drawerSlideIn 0.5s cubic-bezier(0.4, 0, 0.2, 1) forwards;
}

.modal-leave-active .selector-drawer {
  animation: drawerSlideOut 0.4s cubic-bezier(0.4, 0, 0.2, 1) forwards;
}

@media (min-width: 768px) {
  .modal-enter-active .selector-drawer {
    animation: drawerScaleIn 0.5s cubic-bezier(0.4, 0, 0.2, 1) forwards;
  }
  .modal-leave-active .selector-drawer {
    animation: drawerScaleOut 0.4s cubic-bezier(0.4, 0, 0.2, 1) forwards;
  }
}

@keyframes overlayFadeIn {
  from {
    opacity: 0;
    visibility: hidden;
  }
  to {
    opacity: 1;
    visibility: visible;
  }
}

@keyframes overlayFadeOut {
  from {
    opacity: 1;
    visibility: visible;
  }
  to {
    opacity: 0;
    visibility: hidden;
  }
}

@keyframes drawerSlideIn {
  from {
    transform: translateY(100%);
  }
  to {
    transform: translateY(0);
  }
}

@keyframes drawerSlideOut {
  from {
    transform: translateY(0);
  }
  to {
    transform: translateY(100%);
  }
}

@keyframes drawerScaleIn {
  from {
    transform: scale(0.9) translateY(20px);
    opacity: 0;
  }
  to {
    transform: scale(1) translateY(0);
    opacity: 1;
  }
}

@keyframes drawerScaleOut {
  from {
    transform: scale(1) translateY(0);
    opacity: 1;
  }
  to {
    transform: scale(0.9) translateY(20px);
    opacity: 0;
  }
}

.drawer-handle {
  width: 40px;
  height: 4px;
  background: #e7e5e4;
  border-radius: 2px;
  margin: 0 auto 24px;
}

@media (min-width: 768px) {
  .drawer-handle {
    display: none;
  }
}

.close-btn {
  position: absolute;
  top: 20px;
  right: 20px;
  width: 32px;
  height: 32px;
  border: none;
  background: #f5f5f4;
  border-radius: 50%;
  cursor: pointer;
  display: flex;
  align-items: center;
  justify-content: center;
  transition: all 0.3s cubic-bezier(0.4, 0, 0.2, 1);
  color: #78716c;
}

.close-btn:hover {
  background: #e7e5e4;
  transform: rotate(90deg) scale(1.1);
}

.selector-header {
  text-align: center;
  margin-bottom: 28px;
}

.selector-title {
  font-family: 'Noto Serif SC', 'Songti SC', 'STSong', 'SimSun', serif;
  font-size: 22px;
  color: #44403c;
  margin-bottom: 8px;
  font-weight: 600;
}

.selector-subtitle {
  font-size: 13px;
  color: #a8a29e;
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
  background: #fafaf9;
  border: 1.5px solid #e7e5e4;
  border-radius: 16px;
  cursor: pointer;
  transition: all 0.3s cubic-bezier(0.4, 0, 0.2, 1);
  position: relative;
}

.student-card:hover {
  border-color: #d6d3d1;
  box-shadow: 0 8px 20px -6px rgba(68, 64, 60, 0.06);
}

.student-card.active {
  border-color: #44403c;
  background: #f5f5f4;
}

.student-card.active::before {
  content: '';
  position: absolute;
  left: 0;
  top: 12px;
  bottom: 12px;
  width: 3px;
  background: #44403c;
  border-radius: 0 2px 2px 0;
}

.student-avatar {
  width: 44px;
  height: 44px;
  border-radius: 50%;
  background: #e7e5e4;
  display: flex;
  align-items: center;
  justify-content: center;
  font-size: 16px;
  font-weight: 600;
  color: #57534e;
  flex-shrink: 0;
  transition: all 0.3s ease;
}

.student-card.active .student-avatar {
  background: #44403c;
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
  color: #44403c;
}

.student-card.active .student-name {
  font-weight: 600;
}

.default-tag {
  font-size: 11px;
  color: #78716c;
  background: #e7e5e4;
  padding: 2px 8px;
  border-radius: 6px;
  font-weight: 500;
}

.student-meta {
  font-size: 13px;
  color: #a8a29e;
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
  color: #78716c;
  background: transparent;
  border: 1px solid #d6d3d1;
  border-radius: 8px;
  padding: 4px 10px;
  cursor: pointer;
  transition: all 0.3s cubic-bezier(0.4, 0, 0.2, 1);
  opacity: 0;
  transform: translateX(4px);
  white-space: nowrap;
}

.student-card:hover .set-default-btn {
  opacity: 1;
  transform: translateX(0);
}

.set-default-btn:hover {
  color: #44403c;
  border-color: #44403c;
  background: #f5f5f4;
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
  background: #44403c;
  color: #ffffff;
  display: flex;
  align-items: center;
  justify-content: center;
  flex-shrink: 0;
  opacity: 0;
  transform: scale(0.6);
  transition: all 0.3s cubic-bezier(0.4, 0, 0.2, 1);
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
  background: #44403c;
  color: #ffffff;
  border: none;
  border-radius: 12px;
  font-size: 15px;
  font-weight: 500;
  cursor: pointer;
  transition: all 0.3s cubic-bezier(0.4, 0, 0.2, 1);
  letter-spacing: 0.05em;
}

.confirm-btn:hover:not(:disabled) {
  background: #57534e;
  transform: translateY(-2px);
  box-shadow: 0 10px 24px -5px rgba(68, 64, 60, 0.2);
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
  background: #fafaf9;
  color: #57534e;
  border: 1.5px solid #d6d3d1;
  border-radius: 12px;
  font-size: 15px;
  font-weight: 500;
  cursor: pointer;
  transition: all 0.3s cubic-bezier(0.4, 0, 0.2, 1);
  letter-spacing: 0.05em;
  white-space: nowrap;
}

.secondary-btn:hover {
  border-color: #a8a29e;
  background: #f5f5f4;
  color: #44403c;
}

.secondary-btn:active {
  transform: translateY(0);
}
</style>
