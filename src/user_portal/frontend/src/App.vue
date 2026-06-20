<template>
  <div class="app-container">
    <FloatingParticles />

    <div class="top-header-area">
      <BrandHeader />

      <Transition name="fade">
        <div v-if="isLoggedIn" class="top-bar">
          <div
            v-if="selectedStudent"
            class="top-bar-student"
            :class="{ clickable: canSwitch }"
            @click="handleStudentBarClick"
          >
            <span class="top-bar-student-name">{{ selectedStudent?.name }}</span>
            <svg v-if="canSwitch" width="10" height="10" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2.5">
              <polyline points="6 9 12 15 18 9"/>
            </svg>
          </div>
          <div v-else class="top-bar-student top-bar-student--placeholder"></div>
          <div class="top-bar-actions">
            <button
              v-if="isTeacher"
              class="top-bar-btn top-bar-btn--teacher"
              @click="navigateToTeacherPortal"
            >
              <svg width="14" height="14" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2">
                <path d="M2 3h6a4 4 0 0 1 4 4v14a3 3 0 0 0-3-3H2z"/>
                <path d="M22 3h-6a4 4 0 0 0-4 4v14a3 3 0 0 1 3-3h7z"/>
              </svg>
              <span>我是老师</span>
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
              <span>退出登录</span>
            </button>
          </div>
        </div>
      </Transition>

      <div class="page-tabs">
        <button
          class="tab-btn"
          :class="{ active: currentTab === 'upload' }"
          @click="currentTab = 'upload'"
        >
          <svg width="16" height="16" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2">
            <path d="M21 15v4a2 2 0 0 1-2 2H5a2 2 0 0 1-2-2v-4"/>
            <polyline points="17 8 12 3 7 8"/>
            <line x1="12" y1="3" x2="12" y2="15"/>
          </svg>
          <span>上传</span>
        </button>
        <button
          class="tab-btn"
          :class="{ active: currentTab === 'list' }"
          @click="switchToListTab"
        >
          <svg width="16" height="16" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2">
            <line x1="8" y1="6" x2="21" y2="6"/>
            <line x1="8" y1="12" x2="21" y2="12"/>
            <line x1="8" y1="18" x2="21" y2="18"/>
            <line x1="3" y1="6" x2="3.01" y2="6"/>
            <line x1="3" y1="12" x2="3.01" y2="12"/>
            <line x1="3" y1="18" x2="3.01" y2="18"/>
          </svg>
          <span>我的</span>
        </button>
      </div>
    </div>

    <Transition name="fade-slide" mode="out-in">
      <div v-if="currentTab === 'upload'" key="upload" class="tab-panel tab-panel-upload">
        <UploadZone
          ref="uploadZoneRef"
          @upload-success="handleUploadSuccess"
          @need-select-student="openStudentSelector"
          @view-record-list="switchToListTab"
        />
      </div>
      <div v-else key="list" class="tab-panel tab-panel-list">
        <RecordList ref="recordListRef" />
      </div>
    </Transition>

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

    <ToastDisplay />
  </div>
</template>

<script setup lang="ts">
import { ref, watch, computed } from 'vue'
import type { Student } from '@/types'
import FloatingParticles from './components/FloatingParticles.vue'
import BrandHeader from './components/BrandHeader.vue'
import UploadZone from './components/UploadZone.vue'
import RecordList from './components/RecordList.vue'
import LoginDialog from './components/LoginDialog.vue'
import StudentSelector from './components/StudentSelector.vue'
import ToastDisplay from './components/ToastDisplay.vue'
import { useAuth } from './composables/useAuth'

const { isLoggedIn, hasStudent, students, selectedStudent, openStudentSelector, showLogin, restoreSession, pendingAction, isTeacher, navigateToTeacherPortal, logout } = useAuth()
const showNoStudentTip = ref(false)
const tipDismissed = ref(false)
const currentTab = ref<'upload' | 'list'>('upload')
const uploadZoneRef = ref<InstanceType<typeof UploadZone> | null>(null)
const recordListRef = ref<InstanceType<typeof RecordList> | null>(null)

restoreSession()

const handleLogout = () => {
  logout()
  currentTab.value = 'upload'
}

const canSwitch = computed(() => {
  return students.value.length > 1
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

const handleUploadSuccess = (file: File) => {
  if (currentTab.value === 'list' && recordListRef.value) {
    recordListRef.value.refresh?.()
  }
}

const handleStudentSelected = (_student: Student) => {
}

const switchToListTab = () => {
  if (!isLoggedIn.value) {
    showLogin('view-list')
    return
  }
  currentTab.value = 'list'
}

watch(isLoggedIn, (newVal) => {
  if (!newVal) return
  const action = pendingAction.value
  if (!action) return

  if (action === 'view-list') {
    currentTab.value = 'list'
  } else if (action === 'upload') {
    currentTab.value = 'upload'
    setTimeout(() => {
      uploadZoneRef.value?.triggerPendingUpload?.()
    }, 100)
  }
})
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
  width: calc(100% - 32px);
  max-width: 480px;
  padding: 6px 6px 6px 18px;
  background: rgba(255, 255, 255, 0.85);
  backdrop-filter: blur(12px);
  -webkit-backdrop-filter: blur(12px);
  border: 1px solid rgba(231, 229, 228, 0.6);
  border-radius: 100px;
  box-shadow: 0 2px 8px rgba(68, 64, 60, 0.04);
  margin-bottom: 8px;
  gap: 8px;
  transition: all 0.3s cubic-bezier(0.4, 0, 0.2, 1);
}

.top-bar:hover {
  background: rgba(255, 255, 255, 0.95);
  box-shadow: 0 4px 12px rgba(68, 64, 60, 0.08);
}

.top-bar-student {
  display: flex;
  align-items: center;
  gap: 4px;
  min-width: 0;
  flex-shrink: 1;
}

.top-bar-student.clickable {
  cursor: pointer;
  user-select: none;
}

.top-bar-student.clickable:active {
  opacity: 0.7;
}

.top-bar-student--placeholder {
  flex: 1;
}

.top-bar-student-name {
  font-size: 13px;
  font-weight: 600;
  color: #44403c;
  white-space: nowrap;
  overflow: hidden;
  text-overflow: ellipsis;
}

.top-bar-student svg {
  flex-shrink: 0;
  color: #a8a29e;
  transition: transform 0.2s ease;
}

.top-bar-student.clickable:hover svg {
  color: #78716c;
  transform: translateY(2px);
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
  padding: 5px 12px;
  border: none;
  background: transparent;
  border-radius: 100px;
  font-size: 12px;
  font-weight: 500;
  cursor: pointer;
  transition: all 0.2s ease;
  white-space: nowrap;
}

.top-bar-btn svg {
  stroke-linecap: round;
  stroke-linejoin: round;
  flex-shrink: 0;
}

.top-bar-btn:active {
  transform: scale(0.97);
}

.top-bar-btn--teacher {
  color: #57534e;
}

.top-bar-btn--teacher:hover {
  color: #44403c;
  background: rgba(245, 245, 244, 0.6);
}

.top-bar-btn--logout {
  color: #a8a29e;
}

.top-bar-btn--logout:hover {
  color: #78716c;
  background: rgba(245, 245, 244, 0.6);
}

@media (min-width: 768px) {
  .top-bar {
    padding: 8px 8px 8px 24px;
    max-width: 520px;
    gap: 12px;
  }

  .top-bar-student-name {
    font-size: 14px;
  }

  .top-bar-btn {
    font-size: 13px;
    padding: 6px 14px;
  }
}

.page-tabs {
  position: relative;
  display: flex;
  gap: 8px;
  padding: 4px;
  background: rgba(255, 255, 255, 0.8);
  backdrop-filter: blur(12px);
  -webkit-backdrop-filter: blur(12px);
  border: 1px solid rgba(231, 229, 228, 0.6);
  border-radius: 14px;
  box-shadow: 0 2px 12px rgba(68, 64, 60, 0.04);
  z-index: 10;
}

.tab-btn {
  display: flex;
  align-items: center;
  justify-content: center;
  gap: 6px;
  padding: 8px 0;
  width: 96px;
  border: none;
  background: transparent;
  border-radius: 10px;
  font-size: 13px;
  font-weight: 500;
  color: #78716c;
  cursor: pointer;
  transition: all 0.3s cubic-bezier(0.4, 0, 0.2, 1);
  white-space: nowrap;
}

.tab-btn:hover {
  color: #57534e;
  background: rgba(245, 245, 244, 0.6);
}

.tab-btn.active {
  background: #44403c;
  color: #ffffff;
  box-shadow: 0 2px 8px rgba(68, 64, 60, 0.15);
}

.tab-btn svg {
  stroke-linecap: round;
  stroke-linejoin: round;
}

.tab-panel {
  display: flex;
  flex-direction: column;
  align-items: center;
  width: 100%;
  padding: 0 16px;
}

.tab-panel-upload {
  margin-top: 32px;
  padding-top: 8px;
}

.tab-panel-list {
  margin-top: 24px;
}

@media (min-width: 768px) {
  .tab-panel-list {
    margin-top: 0;
  }

  .tab-panel-upload {
    margin-top: 16px;
  }
}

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

.fade-slide-enter-active,
.fade-slide-leave-active {
  transition: all 0.3s cubic-bezier(0.4, 0, 0.2, 1);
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
