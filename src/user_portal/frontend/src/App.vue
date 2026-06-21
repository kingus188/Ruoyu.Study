<template>
  <div class="app-container">
    <FloatingParticles />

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
              v-if="isTeacher"
              class="top-bar-btn top-bar-btn--teacher"
              @click="navigateToTeacherPortal"
            >
              <svg width="14" height="14" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2">
                <path d="M2 3h6a4 4 0 0 1 4 4v14a3 3 0 0 0-3-3H2z"/>
                <path d="M22 3h-6a4 4 0 0 0-4 4v14a3 3 0 0 1 3-3h7z"/>
              </svg>
              <span class="btn-label">我是老师</span>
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

      <BrandHeader />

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
  background: var(--color-accent-yellow-bg);
  border: 1px solid var(--color-accent-yellow-border);
  border-radius: var(--radius-md);
  padding: 12px 20px;
  display: flex;
  align-items: center;
  gap: 10px;
  font-size: 13px;
  color: var(--color-accent-yellow);
  z-index: 100;
  box-shadow: var(--shadow-elevated);
  max-width: 90vw;
  backdrop-filter: blur(12px);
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
  margin-top: max(12px, env(safe-area-inset-top));
  margin-bottom: 4px;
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

.top-bar-btn--teacher {
  color: var(--color-text-secondary);
}

.top-bar-btn--teacher:hover {
  color: var(--color-text-primary);
  background: var(--color-surface-subtle);
}

.top-bar-btn--logout:hover {
  color: var(--color-text-tertiary);
  background: var(--color-surface-subtle);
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

.page-tabs {
  position: relative;
  display: flex;
  gap: 8px;
  padding: 4px;
  background: color-mix(in srgb, var(--color-surface-elevated) 80%, transparent);
  backdrop-filter: blur(12px);
  -webkit-backdrop-filter: blur(12px);
  border: 1px solid var(--color-border);
  border-radius: 14px;
  box-shadow: var(--shadow-rest);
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
  color: var(--color-text-tertiary);
  cursor: pointer;
  transition: all 0.3s var(--ease-out-quart);
  white-space: nowrap;
}

.tab-btn:hover {
  color: var(--color-text-secondary);
  background: color-mix(in srgb, var(--color-surface-subtle) 60%, transparent);
}

.tab-btn.active {
  background: var(--color-brand);
  color: var(--color-surface-elevated);
  box-shadow: 0 2px 8px color-mix(in srgb, var(--color-brand) 15%, transparent);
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
  animation: toastIn 0.4s var(--ease-out-quart) forwards;
}

.toast-leave-active {
  animation: toastOut 0.3s var(--ease-out-quart) forwards;
}

.fade-enter-active,
.fade-leave-active {
  transition: opacity 0.3s var(--ease-out-quart);
}

.fade-enter-from,
.fade-leave-to {
  opacity: 0;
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
