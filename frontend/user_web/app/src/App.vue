<template>
  <div class="app-container">
    <FloatingParticles />
    <BrandHeader />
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
import { ref, watch } from 'vue'
import FloatingParticles from './components/FloatingParticles.vue'
import BrandHeader from './components/BrandHeader.vue'
import UploadZone from './components/UploadZone.vue'
import LoginDialog from './components/LoginDialog.vue'
import StudentSelector from './components/StudentSelector.vue'
import { useAuth } from './composables/useAuth'

const { isLoggedIn, hasStudent, openStudentSelector } = useAuth()
const showNoStudentTip = ref(false)
const tipDismissed = ref(false)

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

.toast-enter-active {
  animation: toastIn 0.4s cubic-bezier(0.4, 0, 0.2, 1) forwards;
}

.toast-leave-active {
  animation: toastOut 0.3s cubic-bezier(0.4, 0, 0.2, 1) forwards;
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
