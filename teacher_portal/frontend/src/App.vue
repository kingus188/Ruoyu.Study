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
      <div class="welcome-section">
        <div class="welcome-avatar">
          <svg width="24" height="24" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.5" stroke-linecap="round" stroke-linejoin="round">
            <path d="M20 21v-2a4 4 0 0 0-4-4H8a4 4 0 0 0-4 4v2"/>
            <circle cx="12" cy="7" r="4"/>
          </svg>
        </div>
        <div class="welcome-text">
          <h2 class="welcome-title">{{ greetingText }}，{{ userInfo?.username || '老师' }}</h2>
          <p class="welcome-subtitle">教师工作台 · 管理学生学习进度</p>
        </div>
      </div>

      <div class="action-grid">
        <button class="action-card action-primary" @click="showPendingReview = true">
          <div class="action-icon">
            <svg width="22" height="22" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round">
              <path d="M9 11l3 3L22 4"/>
              <path d="M21 12v7a2 2 0 0 1-2 2H5a2 2 0 0 1-2-2V5a2 2 0 0 1 2-2h11"/>
            </svg>
          </div>
          <div class="action-info">
            <span class="action-name">错题审核</span>
            <span class="action-desc">审核学生提交的错题</span>
          </div>
          <svg class="action-arrow" width="16" height="16" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2">
            <polyline points="9 18 15 12 9 6"/>
          </svg>
        </button>

        <button v-if="selectedStudent" class="action-card action-secondary" @click="showPendingRecords = true">
          <div class="action-icon">
            <svg width="22" height="22" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round">
              <path d="M21 15v4a2 2 0 0 1-2 2H5a2 2 0 0 1-2-2v-4"/>
              <polyline points="17 8 12 3 7 8"/>
              <line x1="12" y1="3" x2="12" y2="15"/>
            </svg>
          </div>
          <div class="action-info">
            <span class="action-name">待处理记录</span>
            <span class="action-desc">将上传记录转为错题</span>
          </div>
          <svg class="action-arrow" width="16" height="16" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2">
            <polyline points="9 18 15 12 9 6"/>
          </svg>
        </button>

        <button v-if="selectedStudent" class="action-card action-tertiary" @click="showMistakeList = true">
          <div class="action-icon">
            <svg width="22" height="22" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round">
              <path d="M14 2H6a2 2 0 0 0-2 2v16a2 2 0 0 0 2 2h12a2 2 0 0 0 2-2V8z"/>
              <polyline points="14 2 14 8 20 8"/>
              <line x1="16" y1="13" x2="8" y2="13"/>
              <line x1="16" y1="17" x2="8" y2="17"/>
              <polyline points="10 9 9 9 8 9"/>
            </svg>
          </div>
          <div class="action-info">
            <span class="action-name">查看错题本</span>
            <span class="action-desc">浏览学生错题记录</span>
          </div>
          <svg class="action-arrow" width="16" height="16" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2">
            <polyline points="9 18 15 12 9 6"/>
          </svg>
        </button>

        <button v-if="selectedStudent" class="action-card action-returned" @click="showReturnedRecords = true">
          <div class="action-icon">
            <svg width="22" height="22" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round">
              <polyline points="1 4 1 10 7 10"/>
              <path d="M3.51 15a9 9 0 1 0 2.13-9.36L1 10"/>
            </svg>
          </div>
          <div class="action-info">
            <span class="action-name">退回记录</span>
            <span class="action-desc">查看被退回的错题</span>
          </div>
          <svg class="action-arrow" width="16" height="16" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2">
            <polyline points="9 18 15 12 9 6"/>
          </svg>
        </button>
      </div>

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
      <div class="prompt-card">
        <div class="prompt-icon">
          <svg width="40" height="40" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.2" stroke-linecap="round" stroke-linejoin="round">
            <rect x="2" y="3" width="20" height="14" rx="2" ry="2"/>
            <line x1="8" y1="21" x2="16" y2="21"/>
            <line x1="12" y1="17" x2="12" y2="21"/>
          </svg>
        </div>
        <h2 class="prompt-title">教师登录</h2>
        <p class="prompt-desc">登录后访问教师专属功能</p>
        <button class="login-prompt-btn" @click="showLogin()">
          <svg width="16" height="16" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round">
            <rect x="3" y="11" width="18" height="11" rx="2" ry="2"/>
            <path d="M7 11V7a5 5 0 0 1 10 0v4"/>
          </svg>
          <span>登录</span>
        </button>
      </div>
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

    <BaseDrawer :visible="showPendingReview" max-width="800px" @close="showPendingReview = false">
      <template #header>
        <CloseButton @click="showPendingReview = false" />
      </template>
      <div class="drawer-header-title">
        <h2 class="drawer-title">错题审核</h2>
      </div>
      <ReviewDetail
        v-if="reviewingUploadId"
        :source-upload-id="reviewingUploadId"
        @back="reviewingUploadId = null"
        @completed="handleReviewCompleted"
      />
      <PendingReviewList
        v-else
        ref="pendingReviewRef"
        @review-upload="handleReviewUpload"
        @view-pending-records="handleViewPendingRecords"
      />
    </BaseDrawer>

    <BaseDrawer :visible="showPendingRecords" max-width="800px" @close="showPendingRecords = false">
      <template #header>
        <CloseButton @click="showPendingRecords = false" />
      </template>
      <div class="drawer-header-title">
        <h2 class="drawer-title">待处理记录</h2>
      </div>
      <PendingRecordList ref="pendingRecordListRef" />
    </BaseDrawer>

    <BaseDrawer :visible="showReturnedRecords" max-width="800px" @close="showReturnedRecords = false">
      <template #header>
        <CloseButton @click="showReturnedRecords = false" />
      </template>
      <div class="drawer-header-title">
        <h2 class="drawer-title">退回记录</h2>
      </div>
      <ReturnedRecordList ref="returnedRecordListRef" />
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
import PendingReviewList from './components/PendingReviewList.vue'
import PendingRecordList from './components/PendingRecordList.vue'
import ReturnedRecordList from './components/ReturnedRecordList.vue'
import ReviewDetail from './components/ReviewDetail.vue'
import { useAuth } from './composables/useAuth'
import { useToast } from './composables/useToast'

const { isLoggedIn, userInfo, hasStudent, students, selectedStudent, openStudentSelector, showLogin, logout, restoreSession } = useAuth()
const { toastVisible, toastMessage, toastType } = useToast()

const showNoStudentTip = ref(false)
const tipDismissed = ref(false)
const showMistakeList = ref(false)
const recordListRef = ref<InstanceType<typeof RecordList> | null>(null)
const showPendingReview = ref(false)
const reviewingUploadId = ref<string | null>(null)
const pendingReviewRef = ref<InstanceType<typeof PendingReviewList> | null>(null)
const showPendingRecords = ref(false)
const pendingRecordListRef = ref<InstanceType<typeof PendingRecordList> | null>(null)
const showReturnedRecords = ref(false)
const returnedRecordListRef = ref<InstanceType<typeof ReturnedRecordList> | null>(null)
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

const handleReviewUpload = (sourceUploadId: string) => {
  reviewingUploadId.value = sourceUploadId
}

const handleReviewCompleted = () => {
  reviewingUploadId.value = null
  pendingReviewRef.value?.refresh()
}

const handleViewPendingRecords = () => {
  showPendingReview.value = false
  showPendingRecords.value = true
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
  background: var(--color-brand);
  border: 1px solid rgba(255, 255, 255, 0.1);
  border-radius: var(--radius-full);
  box-shadow: 0 2px 12px rgba(15, 23, 42, 0.15);
  pointer-events: auto;
  cursor: default;
  transition: all 0.3s var(--ease-out-expo);
  max-width: min(360px, 85vw);
}

.student-bar-content:active {
  transform: scale(0.97);
}

.student-bar-info {
  display: flex;
  align-items: center;
  min-width: 0;
}

.student-bar-name {
  font-size: 13px;
  font-weight: 600;
  color: #ffffff;
  white-space: nowrap;
}

.student-bar-action {
  display: flex;
  align-items: center;
  gap: 3px;
  margin-left: 4px;
  padding: 3px 10px;
  background: rgba(255, 255, 255, 0.12);
  border-radius: var(--radius-full);
  font-size: 11px;
  color: rgba(255, 255, 255, 0.85);
  font-weight: 500;
  white-space: nowrap;
  transition: all 0.25s var(--ease-out-expo);
}

.student-bar-action svg {
  transition: transform 0.25s var(--ease-out-expo);
}

@media (hover: hover) and (pointer: fine) {
  .student-bar-content:hover .student-bar-action {
    background: rgba(255, 255, 255, 0.2);
    color: #ffffff;
  }

  .student-bar-content:hover .student-bar-action svg {
    transform: translateX(2px);
  }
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
  max-width: 560px;
  padding: 0 20px;
  display: flex;
  flex-direction: column;
  gap: 20px;
}

.welcome-section {
  display: flex;
  align-items: center;
  gap: 14px;
  padding: 0 4px;
}

.welcome-avatar {
  width: 48px;
  height: 48px;
  border-radius: var(--radius-lg);
  background: linear-gradient(135deg, var(--color-brand) 0%, var(--color-brand-light) 100%);
  display: flex;
  align-items: center;
  justify-content: center;
  color: #ffffff;
  flex-shrink: 0;
  box-shadow: 0 2px 8px rgba(15, 23, 42, 0.12);
}

.welcome-title {
  font-size: 17px;
  color: var(--color-text-primary);
  font-weight: 600;
  margin-bottom: 4px;
  letter-spacing: -0.01em;
  line-height: 1.3;
}

.welcome-subtitle {
  font-size: 13px;
  color: var(--color-text-muted);
  line-height: 1.4;
}

.action-grid {
  display: grid;
  grid-template-columns: 1fr;
  gap: 12px;
}

@media (min-width: 480px) {
  .action-grid {
    grid-template-columns: 1fr 1fr;
  }
}

.action-card {
  display: flex;
  align-items: center;
  gap: 14px;
  padding: 20px;
  border: 1px solid var(--color-border-subtle);
  border-radius: var(--radius-lg);
  background: var(--color-surface-elevated);
  cursor: pointer;
  transition: all 0.35s var(--ease-out-expo);
  text-align: left;
  -webkit-tap-highlight-color: transparent;
  box-shadow: var(--shadow-rest);
}

.action-card:active {
  transform: scale(0.98);
  transition-duration: 0.1s;
}

@media (hover: hover) and (pointer: fine) {
  .action-card:hover {
    border-color: var(--color-border-hover);
    transform: translateY(-2px);
    box-shadow: var(--shadow-hover);
  }
}

.action-icon {
  width: 44px;
  height: 44px;
  border-radius: var(--radius-md);
  display: flex;
  align-items: center;
  justify-content: center;
  flex-shrink: 0;
}

.action-primary .action-icon {
  background: var(--color-accent-orange-bg);
  color: var(--color-accent-orange);
}

.action-secondary .action-icon {
  background: var(--color-accent-blue-bg);
  color: var(--color-accent-blue);
}

.action-tertiary .action-icon {
  background: var(--color-accent-green-bg);
  color: var(--color-accent-green);
}

.action-returned .action-icon {
  background: rgba(99, 102, 241, 0.1);
  color: #6366f1;
}

.action-info {
  flex: 1;
  min-width: 0;
  display: flex;
  flex-direction: column;
  gap: 3px;
}

.action-name {
  font-size: 15px;
  font-weight: 600;
  color: var(--color-text-primary);
  letter-spacing: -0.01em;
}

.action-desc {
  font-size: 12px;
  color: var(--color-text-muted);
  line-height: 1.4;
}

.action-arrow {
  color: var(--color-text-muted);
  flex-shrink: 0;
  transition: transform 0.25s var(--ease-out-expo);
}

.action-card:active .action-arrow {
  transform: translateX(3px);
}

.logout-btn {
  display: flex;
  align-items: center;
  justify-content: center;
  gap: 8px;
  width: 100%;
  height: 48px;
  background: var(--color-surface-elevated);
  border: 1px solid var(--color-border-subtle);
  border-radius: var(--radius-lg);
  font-size: 14px;
  color: var(--color-text-tertiary);
  cursor: pointer;
  transition: all 0.3s var(--ease-out-expo);
  -webkit-tap-highlight-color: transparent;
  margin-top: 4px;
}

.logout-btn:active {
  background: var(--color-surface-subtle);
  border-color: var(--color-border);
  color: var(--color-text-secondary);
  transition-duration: 0.1s;
}

@media (hover: hover) and (pointer: fine) {
  .logout-btn:hover {
    background: var(--color-surface);
    border-color: var(--color-border);
    color: var(--color-text-secondary);
  }
}

.login-prompt {
  display: flex;
  flex-direction: column;
  align-items: center;
  justify-content: center;
  padding: 20px;
  width: 100%;
  flex: 1;
}

.prompt-card {
  display: flex;
  flex-direction: column;
  align-items: center;
  gap: 12px;
  padding: 40px 32px;
  text-align: center;
  background: var(--color-surface-elevated);
  border: 1px solid var(--color-border-subtle);
  border-radius: var(--radius-xl);
  box-shadow: var(--shadow-rest);
  width: 100%;
  max-width: 360px;
}

.prompt-icon {
  color: var(--color-text-muted);
  margin-bottom: 4px;
}

.prompt-title {
  font-size: 20px;
  color: var(--color-text-primary);
  font-weight: 600;
  letter-spacing: -0.02em;
}

.prompt-desc {
  font-size: 13px;
  color: var(--color-text-muted);
  margin-bottom: 8px;
  line-height: 1.5;
}

.login-prompt-btn {
  display: flex;
  align-items: center;
  justify-content: center;
  gap: 8px;
  height: 48px;
  padding: 0 40px;
  background: var(--color-brand);
  color: #ffffff;
  border: none;
  border-radius: var(--radius-md);
  font-size: 15px;
  font-weight: 500;
  cursor: pointer;
  transition: all 0.35s var(--ease-out-expo);
  letter-spacing: 0.02em;
  -webkit-tap-highlight-color: transparent;
  box-shadow: 0 1px 2px rgba(41, 37, 36, 0.08);
  margin-top: 4px;
}

.login-prompt-btn:active {
  transform: scale(0.97);
  box-shadow: var(--shadow-active);
  transition-duration: 0.1s;
}

@media (hover: hover) and (pointer: fine) {
  .login-prompt-btn:hover {
    background: var(--color-brand-light);
    transform: translateY(-2px);
    box-shadow: var(--shadow-hover);
  }
}

.no-student-tip,
.toast-message {
  position: fixed;
  top: 20px;
  left: 50%;
  transform: translateX(-50%);
  border-radius: var(--radius-md);
  padding: 12px 20px;
  display: flex;
  align-items: center;
  gap: 10px;
  font-size: 13px;
  z-index: 100;
  box-shadow: var(--shadow-elevated);
  max-width: 90vw;
  backdrop-filter: blur(12px);
}

.no-student-tip {
  background: rgba(255, 251, 235, 0.95);
  border: 1px solid #fde68a;
  color: #92400e;
}

.toast-message {
  background: rgba(255, 255, 255, 0.95);
  border: 1px solid var(--color-border);
  color: var(--color-text-primary);
}

.toast-message.success {
  background: rgba(240, 253, 244, 0.95);
  border-color: #bbf7d0;
  color: #15803d;
}

.toast-message.warning {
  background: rgba(255, 251, 235, 0.95);
  border-color: #fde68a;
  color: #92400e;
}

.tip-close {
  background: none;
  border: none;
  cursor: pointer;
  color: currentColor;
  padding: 2px;
  display: flex;
  align-items: center;
  flex-shrink: 0;
  opacity: 0.6;
  transition: opacity 0.2s ease;
}

.tip-close:hover {
  opacity: 1;
}

.drawer-header-title {
  text-align: center;
  margin-bottom: 16px;
}

.drawer-title {
  font-size: 20px;
  color: var(--color-text-primary);
  font-weight: 600;
  letter-spacing: -0.02em;
}

.sso-error-tip {
  position: fixed;
  top: 20px;
  left: 50%;
  transform: translateX(-50%);
  background: rgba(254, 242, 242, 0.95);
  border: 1px solid #fecaca;
  border-radius: var(--radius-md);
  padding: 12px 20px;
  display: flex;
  align-items: center;
  gap: 10px;
  font-size: 13px;
  color: #991b1b;
  z-index: 100;
  box-shadow: 0 8px 24px -6px rgba(153, 27, 27, 0.1);
  max-width: 90vw;
  backdrop-filter: blur(12px);
}

.sso-error-tip .tip-close {
  color: #991b1b;
}

.fade-enter-active,
.fade-leave-active {
  transition: opacity 0.3s var(--ease-out-expo);
}

.fade-enter-from,
.fade-leave-to {
  opacity: 0;
}

.toast-enter-active {
  animation: toastIn 0.45s var(--ease-out-expo) forwards;
}

.toast-leave-active {
  animation: toastOut 0.3s var(--ease-out-expo) forwards;
}

@keyframes toastIn {
  from {
    opacity: 0;
    transform: translateX(-50%) translateY(-16px) scale(0.96);
  }
  to {
    opacity: 1;
    transform: translateX(-50%) translateY(0) scale(1);
  }
}

@keyframes toastOut {
  from {
    opacity: 1;
    transform: translateX(-50%) translateY(0) scale(1);
  }
  to {
    opacity: 0;
    transform: translateX(-50%) translateY(-12px) scale(0.98);
  }
}
</style>
