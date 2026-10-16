<template>
  <div class="app-container">
    <div class="top-header-area">
      <Transition name="fade">
        <div v-if="isLoggedIn" class="top-bar">
          <div
            v-if="selectedStudent"
            class="top-bar-student"
            :class="{ clickable: canSwitch }"
            @click="handleStudentBarClick"
          >
            <svg width="14" height="14" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round">
              <path d="M20 21v-2a4 4 0 0 0-4-4H8a4 4 0 0 0-4 4v2"/>
              <circle cx="12" cy="7" r="4"/>
            </svg>
            <span class="top-bar-student-name">{{ selectedStudent?.name }}</span>
            <svg v-if="canSwitch" class="chevron" width="10" height="10" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2.5">
              <polyline points="6 9 12 15 18 9"/>
            </svg>
          </div>
          <div class="top-bar-actions">
            <button
              v-if="isLoggedIn && userInfo?.authMethod === 'Password'"
              class="top-bar-btn top-bar-btn--password"
              aria-label="修改密码"
              @click="showChangePassword = true"
            >
              <svg width="14" height="14" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2">
                <rect x="5" y="10" width="14" height="11" rx="2"/>
                <path d="M8 10V7a4 4 0 0 1 8 0v3"/>
              </svg>
              <span class="btn-label">修改密码</span>
            </button>
            <button
              class="top-bar-btn top-bar-btn--logout"
              @click="handleLogout"
            >
              <svg width="14" height="14" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2">
                <path d="M9 21H5a2 2 0 0 1-2-2V5a2 2 0 0 1 2-2h4"/>
                <polyline points="16 17 21 12 16 7"/>
                <line x1="21" y1="12" x2="9" y2="12"/>
              </svg>
              <span class="btn-label">退出</span>
            </button>
          </div>
        </div>
      </Transition>

      <BrandHeader title="若愚智库 · 教师" />
    </div>

    <RecordList ref="recordListRef" />

    <LoginDialog role="teacher" />
    <ChangePasswordDialog :visible="showChangePassword" @close="showChangePassword = false" />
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

    <ToastDisplay />
  </div>
</template>

<script setup lang="ts">
import { ref, watch, computed, onMounted } from 'vue'
import type { SharedStudent } from '@shared/composables/useStudentContext'
import BrandHeader from '@shared/components/common/BrandHeader.vue'
import LoginDialog from '@shared/components/common/LoginDialog.vue'
import ChangePasswordDialog from '@shared/components/common/ChangePasswordDialog.vue'
import StudentSelector from '@shared/components/data/StudentSelector.vue'
import RecordList from './components/RecordList.vue'
import ToastDisplay from '@shared/components/common/ToastDisplay.vue'
import { useAuth } from './composables/useAuth'
import { useEnumOptions } from './composables/useEnumOptions'

const { isLoggedIn, userInfo, hasStudent, students, selectedStudent, openStudentSelector, showLogin, logout, restoreSession } = useAuth()
const { loadEnumOptions } = useEnumOptions()

const showChangePassword = ref(false)
const showNoStudentTip = ref(false)
const tipDismissed = ref(false)
const recordListRef = ref<InstanceType<typeof RecordList> | null>(null)
const showSsoError = ref(false)
const ssoErrorMessage = ref('')

restoreSession()

onMounted(async () => {
  await loadEnumOptions()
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

const handleLogout = () => {
  logout()
}

const canSwitch = computed(() => {
  return students.value.length > 1
})

const handleStudentBarClick = () => {
  if (canSwitch.value) {
    openStudentSelector()
  }
}

const handleStudentSelected = (_student: SharedStudent) => {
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

.top-bar {
  display: flex;
  align-items: center;
  justify-content: space-between;
  width: 100%;
  max-width: 560px;
  padding: 0 4px;
  margin-top: max(2px, env(safe-area-inset-top));
  margin-bottom: 0;
  gap: 8px;
}

.top-bar-student {
  display: flex;
  align-items: center;
  gap: 6px;
  min-width: 0;
  flex-shrink: 1;
  font-size: 13px;
  color: var(--color-text-secondary);
}

.top-bar-student.clickable {
  cursor: pointer;
  user-select: none;
  border-radius: 100px;
  padding: 4px 10px 4px 6px;
  transition: background 0.2s var(--ease-out-quart);
}

.top-bar-student.clickable:hover {
  background: var(--color-surface-subtle);
}

.top-bar-student.clickable:active {
  opacity: 0.7;
}

.top-bar-student svg {
  flex-shrink: 0;
  color: var(--color-text-muted);
}

.top-bar-student .chevron {
  transition: transform 0.2s var(--ease-out-quart);
}

.top-bar-student.clickable:hover .chevron {
  color: var(--color-text-tertiary);
  transform: translateY(2px);
}

.top-bar-student-name {
  font-weight: 600;
  color: var(--color-text-primary);
  white-space: nowrap;
  overflow: hidden;
  text-overflow: ellipsis;
}

.top-bar-actions {
  display: flex;
  align-items: center;
  gap: 2px;
  flex-shrink: 0;
}

.top-bar-btn {
  display: flex;
  align-items: center;
  gap: 4px;
  padding: 5px 10px;
  border: none;
  background: transparent;
  border-radius: 100px;
  font-size: 12px;
  font-weight: 500;
  cursor: pointer;
  transition: all 0.2s var(--ease-out-quart);
  white-space: nowrap;
  color: var(--color-text-muted);
}

.top-bar-btn svg {
  stroke-linecap: round;
  stroke-linejoin: round;
  flex-shrink: 0;
}

.top-bar-btn:active {
  transform: scale(0.97);
}

.top-bar-btn--password:hover,
.top-bar-btn--logout:hover {
  color: var(--color-text-tertiary);
  background: var(--color-surface-subtle);
}

@media (max-width: 480px) {
  .top-bar-btn--password .btn-label { display: none; }
}

@media (min-width: 768px) {
  .top-bar {
    max-width: 600px;
    padding: 0 8px;
    gap: 12px;
  }

  .top-bar-student {
    font-size: 14px;
  }

  .top-bar-student.clickable {
    padding: 5px 14px 5px 8px;
  }

  .top-bar-btn {
    font-size: 13px;
    padding: 6px 14px;
  }
}

.no-student-tip,
.sso-error-tip {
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
  background: color-mix(in srgb, var(--color-accent-yellow-bg) 95%, transparent);
  border: 1px solid var(--color-accent-yellow-border);
  color: var(--color-accent-yellow);
}

.sso-error-tip {
  background: color-mix(in srgb, var(--color-accent-red-bg) 95%, transparent);
  border: 1px solid var(--color-accent-red-border);
  color: var(--color-accent-red);
}

.sso-error-tip .tip-close {
  color: var(--color-accent-red);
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
  transition: opacity 0.2s var(--ease-out-quart);
}

.tip-close:hover {
  opacity: 1;
}

.fade-enter-active,
.fade-leave-active {
  transition: opacity 0.3s var(--ease-out-quart);
}

.fade-enter-from,
.fade-leave-to {
  opacity: 0;
}

.toast-enter-active {
  animation: toastIn 0.4s var(--ease-out-quart) forwards;
}

.toast-leave-active {
  animation: toastOut 0.3s var(--ease-out-quart) forwards;
}

.fade-slide-enter-active,
.fade-slide-leave-active {
  transition: all 0.3s var(--ease-out-quart);
}

.fade-slide-enter-from {
  opacity: 0;
  transform: translateY(8px);
}

.fade-slide-leave-to {
  opacity: 0;
  transform: translateY(-8px);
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
