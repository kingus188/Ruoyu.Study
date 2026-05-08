<template>
  <div class="app-container">
    <div class="top-header-area">
      <BrandHeader />

      <Transition name="fade">
        <div v-if="showStudentBar" class="current-student-bar" @click="handleStudentBarClick">
          <div class="student-bar-content">
            <div class="student-bar-info">
              <span class="student-bar-name">{{ selectedStudent?.name }}</span>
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
    </div>

    <div v-if="isLoggedIn" class="teacher-content">
      <div class="welcome-card">
        <div class="welcome-icon">
          <svg width="32" height="32" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.5">
            <path d="M20 21v-2a4 4 0 0 0-4-4H8a4 4 0 0 0-4 4v2"/>
            <circle cx="12" cy="7" r="4"/>
          </svg>
        </div>
        <div class="welcome-text">
          <h2 class="welcome-title">{{ greetingText }}，{{ userInfo?.username || '老师' }}</h2>
          <p class="welcome-subtitle">教师端功能开发中，敬请期待</p>
        </div>
      </div>

      <button v-if="selectedStudent" class="mistake-list-btn" @click="showMistakeList = true">
        <svg width="18" height="18" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round">
          <path d="M14 2H6a2 2 0 0 0-2 2v16a2 2 0 0 0 2 2h12a2 2 0 0 0 2-2V8z"/>
          <polyline points="14 2 14 8 20 8"/>
          <line x1="16" y1="13" x2="8" y2="13"/>
          <line x1="16" y1="17" x2="8" y2="17"/>
          <polyline points="10 9 9 9 8 9"/>
        </svg>
        <span>查看错题本</span>
        <svg class="btn-arrow" width="16" height="16" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2">
          <polyline points="9 18 15 12 9 6"/>
        </svg>
      </button>

      <button class="logout-btn" @click="logout">
        <svg width="16" height="16" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2">
          <path d="M9 21H5a2 2 0 0 1-2-2V5a2 2 0 0 1 2-2h4"/>
          <polyline points="16 17 21 12 16 7"/>
          <line x1="21" y1="12" x2="9" y2="12"/>
        </svg>
        <span>退出登录</span>
      </button>
    </div>

    <div v-else class="login-prompt">
      <div class="prompt-icon">
        <svg width="48" height="48" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.2">
          <path d="M20 21v-2a4 4 0 0 0-4-4H8a4 4 0 0 0-4 4v2"/>
          <circle cx="12" cy="7" r="4"/>
        </svg>
      </div>
      <h2 class="prompt-title">教师登录</h2>
      <p class="prompt-desc">请登录以访问教师功能</p>
      <button class="login-prompt-btn" @click="showLogin()">
        <svg width="16" height="16" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2">
          <rect x="3" y="11" width="18" height="11" rx="2" ry="2"/>
          <path d="M7 11V7a5 5 0 0 1 10 0v4"/>
        </svg>
        <span>登录</span>
      </button>
    </div>

    <LoginDialog />
    <StudentSelector @confirm="handleStudentSelected" />

    <BaseDrawer :visible="showMistakeList" max-width="800px" @close="showMistakeList = false">
      <template #header>
        <CloseButton @click="showMistakeList = false" />
      </template>
      <div class="drawer-header-title">
        <h2 class="drawer-title">错题本</h2>
      </div>
      <RecordList ref="recordListRef" />
    </BaseDrawer>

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

    <Transition name="toast">
      <div v-if="toastVisible" class="toast-message" :class="toastType">
        {{ toastMessage }}
      </div>
    </Transition>

    <Transition name="toast">
      <div v-if="showSsoError" class="sso-error-tip">
        <svg width="18" height="18" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2">
          <circle cx="12" cy="12" r="10"/>
          <line x1="15" y1="9" x2="9" y2="15"/>
          <line x1="9" y1="9" x2="15" y2="15"/>
        </svg>
        <span>{{ ssoErrorMessage }}</span>
        <button class="tip-close" @click="showSsoError = false">
          <svg width="14" height="14" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2">
            <line x1="18" y1="6" x2="6" y2="18"/>
            <line x1="6" y1="6" x2="18" y2="18"/>
          </svg>
        </button>
      </div>
    </Transition>
  </div>
</template>

<script setup lang="ts">
import { ref, watch, computed, onMounted } from 'vue'
import type { Student } from '@/types'
import BrandHeader from './components/BrandHeader.vue'
import LoginDialog from './components/LoginDialog.vue'
import StudentSelector from './components/StudentSelector.vue'
import BaseDrawer from './components/BaseDrawer.vue'
import CloseButton from './components/CloseButton.vue'
import RecordList from './components/RecordList.vue'
import { useAuth } from './composables/useAuth'
import { useToast } from './composables/useToast'

const { isLoggedIn, userInfo, hasStudent, students, selectedStudent, openStudentSelector, showLogin, logout, restoreSession } = useAuth()
const { toastVisible, toastMessage, toastType } = useToast()

const showNoStudentTip = ref(false)
const tipDismissed = ref(false)
const showMistakeList = ref(false)
const recordListRef = ref<InstanceType<typeof RecordList> | null>(null)
const showSsoError = ref(false)
const ssoErrorMessage = ref('')

restoreSession()

onMounted(() => {
  const params = new URLSearchParams(window.location.search)
  const ssoStatus = params.get('sso')
  if (ssoStatus === 'failed') {
    ssoErrorMessage.value = '登录状态已过期，请重新登录'
    showSsoError.value = true
  } else if (ssoStatus === 'no_permission') {
    ssoErrorMessage.value = '您没有教师权限，请联系管理员'
    showSsoError.value = true
  } else if (ssoStatus === 'error') {
    ssoErrorMessage.value = '登录过程中发生错误，请重试'
    showSsoError.value = true
  }
  if (ssoStatus) {
    const url = new URL(window.location.href)
    url.searchParams.delete('sso')
    window.history.replaceState({}, '', url.toString())
  }
})

const greetingText = computed(() => {
  const hour = new Date().getHours()
  if (hour < 6) return '夜深了'
  if (hour < 12) return '早上好'
  if (hour < 14) return '中午好'
  if (hour < 18) return '下午好'
  return '晚上好'
})

const showStudentBar = computed(() => {
  return isLoggedIn.value && selectedStudent.value
})

const canSwitch = computed(() => {
  return students.value.length > 1
})

const handleStudentBarClick = () => {
  if (canSwitch.value) {
    openStudentSelector()
  }
}

const handleStudentSelected = (_student: Student) => {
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
</script>

<style>
@import './styles/global.css';
</style>

<style scoped>
.top-header-area {
  display: flex;
  flex-direction: column;
  align-items: center;
  width: 100%;
}

.current-student-bar {
  margin-bottom: 12px;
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

.student-bar-info {
  display: flex;
  align-items: center;
  min-width: 0;
}

.student-bar-name {
  font-size: 13px;
  font-weight: 600;
  color: #44403c;
  white-space: nowrap;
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
  .student-bar-content {
    padding: 10px 20px;
    gap: 12px;
  }

  .student-bar-name {
    font-size: 14px;
  }

  .student-bar-action {
    font-size: 12px;
    padding: 4px 12px;
  }
}

.teacher-content {
  width: 100%;
  max-width: 420px;
  padding: 0 20px;
  display: flex;
  flex-direction: column;
  gap: 16px;
}

.welcome-card {
  background: #ffffff;
  border: 1px solid rgba(231, 229, 228, 0.6);
  border-radius: 16px;
  padding: 20px;
  display: flex;
  align-items: center;
  gap: 16px;
  box-shadow: 0 2px 12px rgba(68, 64, 60, 0.04);
}

.welcome-icon {
  width: 52px;
  height: 52px;
  border-radius: 14px;
  background: #f5f5f4;
  display: flex;
  align-items: center;
  justify-content: center;
  color: #57534e;
  flex-shrink: 0;
}

.welcome-title {
  font-family: 'Noto Serif SC', 'Songti SC', 'STSong', 'SimSun', serif;
  font-size: 16px;
  color: #44403c;
  font-weight: 600;
  margin-bottom: 4px;
}

.welcome-subtitle {
  font-size: 13px;
  color: #a8a29e;
}

.mistake-list-btn {
  display: flex;
  align-items: center;
  justify-content: center;
  gap: 10px;
  width: 100%;
  height: 52px;
  background: #44403c;
  color: #ffffff;
  border: none;
  border-radius: 14px;
  font-size: 15px;
  font-weight: 500;
  cursor: pointer;
  transition: all 0.3s cubic-bezier(0.4, 0, 0.2, 1);
  letter-spacing: 0.05em;
  -webkit-tap-highlight-color: transparent;
}

.mistake-list-btn:active {
  transform: scale(0.97);
  transition-duration: 0.1s;
}

@media (hover: hover) and (pointer: fine) {
  .mistake-list-btn:hover {
    background: #57534e;
    transform: translateY(-2px);
    box-shadow: 0 10px 24px -5px rgba(68, 64, 60, 0.2);
  }
}

.btn-arrow {
  margin-left: auto;
  opacity: 0.6;
}

.logout-btn {
  display: flex;
  align-items: center;
  justify-content: center;
  gap: 8px;
  width: 100%;
  height: 44px;
  background: #ffffff;
  border: 1px solid #e7e5e4;
  border-radius: 12px;
  font-size: 14px;
  color: #78716c;
  cursor: pointer;
  transition: all 0.3s cubic-bezier(0.4, 0, 0.2, 1);
  -webkit-tap-highlight-color: transparent;
}

.logout-btn:active {
  background: #f5f5f4;
  transition-duration: 0.1s;
}

@media (hover: hover) and (pointer: fine) {
  .logout-btn:hover {
    background: #fafaf9;
    border-color: #d6d3d1;
    color: #57534e;
  }
}

.login-prompt {
  display: flex;
  flex-direction: column;
  align-items: center;
  gap: 12px;
  padding: 48px 24px;
  text-align: center;
}

.prompt-icon {
  color: #a8a29e;
  margin-bottom: 8px;
}

.prompt-title {
  font-family: 'Noto Serif SC', 'Songti SC', 'STSong', 'SimSun', serif;
  font-size: 20px;
  color: #44403c;
  font-weight: 600;
}

.prompt-desc {
  font-size: 13px;
  color: #a8a29e;
  margin-bottom: 8px;
}

.login-prompt-btn {
  display: flex;
  align-items: center;
  justify-content: center;
  gap: 8px;
  height: 48px;
  padding: 0 32px;
  background: #44403c;
  color: #ffffff;
  border: none;
  border-radius: 12px;
  font-size: 15px;
  font-weight: 500;
  cursor: pointer;
  transition: all 0.3s cubic-bezier(0.4, 0, 0.2, 1);
  letter-spacing: 0.05em;
  -webkit-tap-highlight-color: transparent;
}

.login-prompt-btn:active {
  transform: scale(0.97);
  transition-duration: 0.1s;
}

@media (hover: hover) and (pointer: fine) {
  .login-prompt-btn:hover {
    background: #57534e;
    transform: translateY(-2px);
    box-shadow: 0 10px 24px -5px rgba(68, 64, 60, 0.2);
  }
}

.no-student-tip,
.toast-message {
  position: fixed;
  top: 20px;
  left: 50%;
  transform: translateX(-50%);
  border-radius: 12px;
  padding: 12px 20px;
  display: flex;
  align-items: center;
  gap: 10px;
  font-size: 13px;
  z-index: 100;
  box-shadow: 0 8px 24px -6px rgba(0, 0, 0, 0.12);
  max-width: 90vw;
}

.no-student-tip {
  background: #fffbeb;
  border: 1px solid #fde68a;
  color: #92400e;
}

.toast-message {
  background: #ffffff;
  border: 1px solid #e7e5e4;
  color: #44403c;
}

.toast-message.success {
  background: #f0fdf4;
  border-color: #bbf7d0;
  color: #15803d;
}

.toast-message.warning {
  background: #fffbeb;
  border-color: #fde68a;
  color: #92400e;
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

.drawer-header-title {
  text-align: center;
  margin-bottom: 16px;
}

.drawer-title {
  font-family: 'Noto Serif SC', 'Songti SC', 'STSong', 'SimSun', serif;
  font-size: 20px;
  color: #44403c;
  font-weight: 600;
}

.sso-error-tip {
  position: fixed;
  top: 20px;
  left: 50%;
  transform: translateX(-50%);
  background: #fef2f2;
  border: 1px solid #fecaca;
  border-radius: 12px;
  padding: 12px 20px;
  display: flex;
  align-items: center;
  gap: 10px;
  font-size: 13px;
  color: #991b1b;
  z-index: 100;
  box-shadow: 0 8px 24px -6px rgba(153, 27, 27, 0.12);
  max-width: 90vw;
}

.sso-error-tip .tip-close {
  color: #991b1b;
}

.sso-error-tip .tip-close:hover {
  color: #7f1d1d;
}

.fade-enter-active,
.fade-leave-active {
  transition: opacity 0.3s cubic-bezier(0.4, 0, 0.2, 1);
}

.fade-enter-from,
.fade-leave-to {
  opacity: 0;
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
