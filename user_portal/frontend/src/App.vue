<template>
  <div class="app-container">
    <FloatingParticles />
    <BrandHeader />

    <!-- 当前操作学生提示 -->
    <Transition name="fade">
      <div v-if="showStudentBar" class="current-student-bar" @click="handleStudentBarClick">
        <div class="student-bar-content">
          <div class="student-avatar-mini">
            {{ avatarText }}
          </div>
          <div class="student-bar-info">
            <span class="student-bar-label">正在为</span>
            <span class="student-bar-name">{{ selectedStudent.name }}</span>
            <span v-if="studentMeta" class="student-bar-meta">{{ studentMeta }}</span>
          </div>
          <div v-if="canSwitch" class="student-bar-action">
            <span>切换</span>
            <svg width="12" height="12" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2.5">
              <polyline points="9 18 15 12 9 6"/>
            </svg>
          </div>
        </div>
      </div>
    </Transition>

    <UploadZone
      @upload-success="handleUploadSuccess"
      @need-select-student="openStudentSelector"
    />
    <LoginDialog />
    <StudentSelector @confirm="handleStudentSelected" />

    <Transition name="toast">
      <div v-if="showNoStudentTip" class="no-student-tip">
        <svg width="18" height="18" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2">
          <circle cx="12" cy="12" r="10"/>
          <line x1="12" y1="8" x2="12" y2="12"/>
          <line x1="12" y1="16" x2="12.01" y2="16"/>
        </svg>
        <span>未找到关联的学生信息，请联系管理员绑定学生账号</span>
        <button class="tip-close" @click="dismissTip">
          <svg width="14" height="14" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2">
            <line x1="18" y1="6" x2="6" y2="18"/>
            <line x1="6" y1="6" x2="18" y2="18"/>
          </svg>
        </button>
      </div>
    </Transition>
  </div>
</template>

<script setup>
import { ref, watch, computed } from 'vue'
import FloatingParticles from './components/FloatingParticles.vue'
import BrandHeader from './components/BrandHeader.vue'
import UploadZone from './components/UploadZone.vue'
import LoginDialog from './components/LoginDialog.vue'
import StudentSelector from './components/StudentSelector.vue'
import { useAuth } from './composables/useAuth'

const { isLoggedIn, hasStudent, students, selectedStudent, openStudentSelector } = useAuth()
const showNoStudentTip = ref(false)
const tipDismissed = ref(false)

const showStudentBar = computed(() => {
  return isLoggedIn.value && selectedStudent.value
})

const canSwitch = computed(() => {
  return students.value.length > 1
})

const avatarText = computed(() => {
  const name = selectedStudent.value?.name
  if (!name) return '?'
  return name.slice(0, 1)
})

const studentMeta = computed(() => {
  if (!selectedStudent.value) return ''
  const parts = []
  if (selectedStudent.value.grade) parts.push(selectedStudent.value.grade)
  if (selectedStudent.value.school) parts.push(selectedStudent.value.school)
  return parts.join(' · ')
})

const handleStudentBarClick = () => {
  if (canSwitch.value) {
    openStudentSelector()
  }
}

watch([isLoggedIn, hasStudent], ([loggedIn, hasStu]) => {
  if (loggedIn && !hasStu && !tipDismissed.value) {
    showNoStudentTip.value = true
  } else {
    showNoStudentTip.value = false
  }
})

const dismissTip = () => {
  showNoStudentTip.value = false
  tipDismissed.value = true
}

const handleUploadSuccess = (file) => {
  console.log('Upload success:', file)
}

const handleStudentSelected = (student) => {
  console.log('Selected student:', student)
}
</script>

<style>
@import './styles/global.css';
</style>

<style scoped>
.no-student-tip {
  position: fixed;
  top: 20px;
  left: 50%;
  transform: translateX(-50%);
  background: #fffbeb;
  border: 1px solid #fde68a;
  border-radius: 12px;
  padding: 12px 20px;
  display: flex;
  align-items: center;
  gap: 10px;
  font-size: 13px;
  color: #92400e;
  z-index: 100;
  box-shadow: 0 8px 24px -6px rgba(146, 64, 14, 0.12);
  max-width: 90vw;
}

.tip-close {
  background: none;
  border: none;
  cursor: pointer;
  color: #92400e;
  padding: 2px;
  display: flex;
  align-items: center;
  flex-shrink: 0;
}

.tip-close:hover {
  color: #78350f;
}

/* 当前学生提示条 */
.current-student-bar {
  position: absolute;
  top: max(80px, calc(8vh + 48px));
  left: 50%;
  transform: translateX(-50%);
  z-index: 10;
  padding: 0 16px;
  width: 100%;
  display: flex;
  justify-content: center;
  pointer-events: none;
}

.student-bar-content {
  display: flex;
  align-items: center;
  gap: 10px;
  padding: 8px 16px;
  background: rgba(255, 255, 255, 0.85);
  backdrop-filter: blur(12px);
  -webkit-backdrop-filter: blur(12px);
  border: 1px solid rgba(231, 229, 228, 0.6);
  border-radius: 100px;
  box-shadow: 0 2px 12px rgba(68, 64, 60, 0.06);
  pointer-events: auto;
  cursor: default;
  transition: all 0.3s cubic-bezier(0.4, 0, 0.2, 1);
  max-width: min(360px, 85vw);
}

.student-bar-content:active {
  transform: scale(0.98);
}

.student-avatar-mini {
  width: 28px;
  height: 28px;
  border-radius: 50%;
  background: #f5f5f4;
  border: 1.5px solid #e7e5e4;
  display: flex;
  align-items: center;
  justify-content: center;
  font-size: 12px;
  font-weight: 600;
  color: #57534e;
  flex-shrink: 0;
}

.student-bar-info {
  display: flex;
  align-items: center;
  gap: 4px;
  flex-wrap: wrap;
  min-width: 0;
}

.student-bar-label {
  font-size: 12px;
  color: #a8a29e;
  white-space: nowrap;
}

.student-bar-name {
  font-size: 13px;
  font-weight: 600;
  color: #44403c;
  white-space: nowrap;
}

.student-bar-meta {
  font-size: 11px;
  color: #a8a29e;
  white-space: nowrap;
  overflow: hidden;
  text-overflow: ellipsis;
  max-width: 120px;
}

.student-bar-action {
  display: flex;
  align-items: center;
  gap: 2px;
  margin-left: 4px;
  padding: 3px 10px;
  background: #f5f5f4;
  border-radius: 100px;
  font-size: 11px;
  color: #78716c;
  font-weight: 500;
  white-space: nowrap;
  transition: all 0.2s ease;
}

.student-bar-content:hover .student-bar-action {
  background: #e7e5e4;
  color: #57534e;
}

.student-bar-action svg {
  transition: transform 0.2s ease;
}

.student-bar-content:hover .student-bar-action svg {
  transform: translateX(1px);
}

@media (min-width: 768px) {
  .current-student-bar {
    top: max(88px, calc(8vh + 52px));
  }

  .student-bar-content {
    padding: 10px 20px;
    gap: 12px;
  }

  .student-avatar-mini {
    width: 32px;
    height: 32px;
    font-size: 14px;
  }

  .student-bar-label {
    font-size: 13px;
  }

  .student-bar-name {
    font-size: 14px;
  }

  .student-bar-meta {
    font-size: 12px;
    max-width: 160px;
  }

  .student-bar-action {
    font-size: 12px;
    padding: 4px 12px;
  }
}

/* 动画 */
.toast-enter-active {
  animation: toastIn 0.4s cubic-bezier(0.4, 0, 0.2, 1) forwards;
}

.toast-leave-active {
  animation: toastOut 0.3s cubic-bezier(0.4, 0, 0.2, 1) forwards;
}

.fade-enter-active,
.fade-leave-active {
  transition: opacity 0.3s cubic-bezier(0.4, 0, 0.2, 1);
}

.fade-enter-from,
.fade-leave-to {
  opacity: 0;
}

@keyframes toastIn {
  from {
    opacity: 0;
    transform: translateX(-50%) translateY(-20px);
  }
  to {
    opacity: 1;
    transform: translateX(-50%) translateY(0);
  }
}

@keyframes toastOut {
  from {
    opacity: 1;
    transform: translateX(-50%) translateY(0);
  }
  to {
    opacity: 0;
    transform: translateX(-50%) translateY(-20px);
  }
}
</style>
