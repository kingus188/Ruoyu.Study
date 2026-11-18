<template>
  <PortalShell
    role="assistant"
    role-name="助教"
    role-en="ASSISTANT"
    :user-name="'助教账号'"
    :user-subtitle="subjectLabel || '协学账号'"
    :account="userInfo?.username || userInfo?.phone || ''"
    :account-id="userInfo?.userId || ''"
    :auth-token="authToken"
    @switch-portal="handlePortalSwitch"
    :tabs="tabs"
    :active-tab="activeTab"
    :is-authenticated="isLoggedIn"
    :student-name="selectedStudent?.name || ''"
    :student-sub="selectedStudent?.gradeName || selectedStudent?.grade || ''"
    :can-switch="students.length > 1"
    @select="setTab"
    @students="openStudentSelector"
    @logout="handleLogout"
  >
    <LoginLanding
      v-if="!isLoggedIn"
      overline="ASSISTANT PORTAL · 纸间"
      :title="landingTitle"
      description="登录后代学生上传错题、维护退回记录，并逐条审核数学与物理错题。"
      :restoring="isRestoringSession"
      @login="showLogin()"
    />

    <template v-else>
      <div v-if="activeTab === 'upload'" class="ip-page">
        <div class="page-overline">
          <span class="cn">代传错题</span>
          <span lang="en">UPLOAD</span>
        </div>
        <section class="assistant-upload ip-panel">
          <div class="assistant-upload-head">
            <div>
              <span class="assistant-upload-kicker">代学生上传</span>
              <h2>替学生，收好每一道错题</h2>
              <p>先选学生，再拍照上传。图片会先做指纹去重，再进入该学生的错题流水线。</p>
            </div>
            <span class="assistant-upload-seal">代</span>
          </div>
          <RecordList category="upload" embedded @need-select-student="openStudentSelector" @view-records="activeTab = 'records'" />
        </section>
        <div class="assistant-flow" aria-label="代传流程">
          <span><b>1</b>选择学生</span><i></i>
          <span><b>2</b>指纹去重</span><i></i>
          <span><b>3</b>AI 识别</span><i></i>
          <span><b>4</b>老师审核</span>
        </div>
      </div>

      <div v-else-if="activeTab === 'records'" class="ip-page">
        <div class="page-overline">
          <span class="cn">上传记录</span>
          <span lang="en">RECORDS</span>
        </div>
        <RecordList category="uploads" embedded @need-select-student="openStudentSelector" />
      </div>

      <div v-else-if="activeTab === 'review'" class="ip-page">
        <div class="page-overline">
          <span class="cn">错题审核</span>
          <span lang="en">REVIEW</span>
        </div>
        <EmendaWorkspace
          :student-id="selectedStudent?.id || ''"
          :session-key="`${userInfo?.userId || ''}:${authToken || ''}`"
          :fetcher="apiFetch"
          reviewer
        />
        <RecordList category="pending" embedded @need-select-student="openStudentSelector" />
      </div>

      <div v-else-if="activeTab === 'mistakes'" class="ip-page">
        <div class="page-overline">
          <span class="cn">错题归档</span>
          <span lang="en">MISTAKES</span>
        </div>
        <RecordList category="mistake" embedded @need-select-student="openStudentSelector" />
      </div>

      <div v-else-if="activeTab === 'me'" class="ip-page">
        <div class="page-overline">
          <span class="cn">助教账号</span>
          <span lang="en">ACCOUNT</span>
        </div>
        <ProfilePanel
          role="assistant"
          role-name="助教"
          role-label="助教"
          :user-name="'助教账号'"
          :account="userInfo?.phone || ''"
          :auth-method="userInfo?.authMethod || ''"
          :students="students"
          :subjects="subjectNames"
          :current-student-id="selectedStudent?.id || null"
          @open-students="openStudentSelector"
          @select-student="selectProfileStudent"
          @change-password="showChangePassword = true"
          @logout="handleLogout"
        />
      </div>
    </template>

    <Transition name="toast">
      <div v-if="showNoStudentTip" class="app-tip">
        <svg width="16" height="16" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.8">
          <circle cx="12" cy="12" r="9"/><path d="M12 8v4M12 16v.1"/>
        </svg>
        <span>未找到关联的学生信息，请联系管理员绑定学生账号</span>
        <button class="tip-close" aria-label="关闭提示" @click="dismissTip">
          <svg width="13" height="13" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2"><path d="M18 6 6 18M6 6l12 12"/></svg>
        </button>
      </div>
    </Transition>

    <LoginDialog role="assistant" />
    <ChangePasswordDialog :visible="showChangePassword" @close="showChangePassword = false" />
    <StudentSelector @confirm="handleStudentSelected" />
    <ToastDisplay />
  </PortalShell>
</template>

<script setup lang="ts">
import { ref, watch, computed, onMounted } from 'vue'
import { apiUrl } from '@shared/utils/url'
import { fetchLoginQuote, landingTitleLines } from '@shared/utils/loginQuote'
import type { SharedStudent } from '@shared/composables/useStudentContext'
import PortalShell from '@shared/components/layout/PortalShell.vue'
import ProfilePanel from '@shared/components/layout/ProfilePanel.vue'
import LoginLanding from '@shared/components/layout/LoginLanding.vue'
import LoginDialog from '@shared/components/common/LoginDialog.vue'
import ChangePasswordDialog from '@shared/components/common/ChangePasswordDialog.vue'
import StudentSelector from '@shared/components/data/StudentSelector.vue'
import ToastDisplay from '@shared/components/common/ToastDisplay.vue'
import RecordList from './components/RecordList.vue'
import EmendaWorkspace from '@shared/components/data/EmendaWorkspace.vue'
import { useAuth } from './composables/useAuth'
import { useToast } from '@shared/composables/useToast'
import { useEnumOptions } from './composables/useEnumOptions'

type TabId = 'upload' | 'records' | 'review' | 'mistakes' | 'me'

// The sign-in line comes from this Portal's rotation pool (ADR-0030); the default stays when it is empty or unreachable.
const DEFAULT_LANDING_TITLE = '替学生，收好\n每一道错题。'
// Empty until the pool answers (at most ~2 s), so the default never flashes before a pooled line.
const landingTitle = ref('')
let landingQuoteRequested = false

const tabs = [
  { id: 'upload', label: '上传', icon: 'upload' },
  { id: 'records', label: '记录', icon: 'records' },
  { id: 'review', label: '审核', icon: 'review' },
  { id: 'mistakes', label: '错题', icon: 'mistakes' },
  { id: 'me', label: '我的', icon: 'me' },
]

const {
  isLoggedIn, userInfo, authToken, hasStudent, students, selectedStudent, openStudentSelector,
  showLogin, isRestoringSession, logout, selectStudent, restoreSession, navigateToPortal, assistantSubjects, apiFetch,
} = useAuth()
const { loadEnumOptions } = useEnumOptions()
const { showToast } = useToast()

const activeTab = ref<TabId>('upload')
const showChangePassword = ref(false)
const showNoStudentTip = ref(false)
const tipDismissed = ref(false)

const SUBJECT_NAMES: Record<number, string> = { 1: '语文', 2: '数学', 3: '英语', 4: '物理', 5: '化学', 6: '生物', 7: '历史', 8: '地理', 9: '政治' }
const subjectNames = computed(() => {
  const label = userInfo.value?.subjectsName
  if (typeof label === 'string' && label.trim()) return label.split(/[/、,，]/).map(item => item.trim()).filter(Boolean)
  return assistantSubjects.value.map(id => SUBJECT_NAMES[id]).filter(Boolean)
})
const subjectLabel = computed(() => subjectNames.value.join(' / ') || userInfo.value?.subjectsName || '协学账号')

restoreSession()

onMounted(async () => {
  await loadEnumOptions()
})

const setTab = (tab: string) => {
  if (!isLoggedIn.value) {
    showLogin()
    return
  }
  activeTab.value = tab as TabId
}

const handleLogout = () => {
  logout()
  activeTab.value = 'upload'
}

const handleStudentSelected = (_student: SharedStudent) => {
}

watch(isLoggedIn, loggedIn => {
  if (loggedIn) void loadEnumOptions()
})

const selectProfileStudent = (student: { id: string }) => {
  const target = students.value.find(item => item.id === student.id)
  if (target) selectStudent(target)
}

// Only a signed-out visitor sees the sign-in page, so only then is a line requested.
watch(isLoggedIn, (signedIn) => {
  if (signedIn || landingQuoteRequested) return
  landingQuoteRequested = true
  void fetchLoginQuote(apiUrl('api/auth/login-quote')).then((text) => {
    landingTitle.value = text ? landingTitleLines(text) : DEFAULT_LANDING_TITLE
  })
}, { immediate: true })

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
async function handlePortalSwitch(target: 'student' | 'teacher' | 'assistant') {
  try { await navigateToPortal(target) }
  catch (error) { showToast(error instanceof Error ? error.message : '切换暂时不可用，请稍后重试', 'warning') }
}
</script>

<style scoped>
.page-overline {
  display: flex;
  align-items: center;
  gap: 8px;
  padding-top: 4px;
  font-family: var(--font-mono);
  font-size: 9px;
  line-height: 1.2;
  letter-spacing: 0.14em;
  text-transform: uppercase;
  color: var(--color-text-muted);
}

.page-overline::before {
  content: "";
  width: 18px;
  height: 1px;
  background: var(--color-brand);
  opacity: 0.7;
}

.page-overline .cn {
  color: var(--color-text-tertiary);
  letter-spacing: 0.08em;
}

.assistant-upload {
  position: relative;
  padding: 18px;
  overflow: hidden;
}

.assistant-upload-head {
  display: flex;
  align-items: flex-start;
  justify-content: space-between;
  gap: 18px;
  margin-bottom: 14px;
}

.assistant-upload-kicker {
  font-family: var(--font-mono);
  font-size: 9px;
  letter-spacing: 0.13em;
  color: var(--color-text-muted);
}

.assistant-upload-head h2 {
  margin-top: 5px;
  font-family: var(--font-display);
  font-size: 21px;
  font-weight: 600;
  letter-spacing: 0.03em;
}

.assistant-upload-head p {
  margin-top: 4px;
  font-size: 11.5px;
  line-height: 1.65;
  color: var(--color-text-tertiary);
  max-width: 58ch;
  text-wrap: pretty;
}

.assistant-upload-seal {
  flex: none;
  width: 38px;
  height: 38px;
  display: grid;
  place-items: center;
  border: 1px solid color-mix(in srgb, var(--seal) 45%, transparent);
  border-radius: 7px;
  color: var(--seal);
  font-family: var(--font-display);
  font-size: 18px;
  transform: rotate(4deg);
  opacity: 0.74;
}

.assistant-upload :deep(.upload-tab-section) {
  width: 100%;
}

.assistant-upload :deep(.upload-zone-wrapper) {
  width: 100%;
  max-width: none;
}

.assistant-upload :deep(.upload-zone) {
  width: 100%;
  height: 156px;
  min-height: 156px;
  border-radius: var(--radius-md);
  background: color-mix(in srgb, var(--color-surface) 65%, transparent);
}

.assistant-upload :deep(.upload-content) {
  flex-direction: row;
  gap: 15px;
  padding: 20px;
}

.assistant-upload :deep(.upload-icon) {
  width: 34px;
  height: 34px;
}

.assistant-upload :deep(.upload-text) {
  display: flex;
  flex-direction: column;
  align-items: flex-start;
  gap: 3px;
  text-align: left;
  font-size: 13px;
  line-height: 1.5;
}

.assistant-upload :deep(.upload-hint) {
  display: block;
  margin: 0;
  font-size: 10.5px;
  line-height: 1.55;
}

.assistant-upload :deep(.upload-hint.desktop-only) {
  display: none;
}

.assistant-flow {
  display: flex;
  align-items: center;
  gap: 8px;
  padding: 2px 4px;
  color: var(--color-text-muted);
  font-size: 10px;
}

.assistant-flow span {
  display: inline-flex;
  align-items: center;
  gap: 4px;
  white-space: nowrap;
}

.assistant-flow b {
  width: 15px;
  height: 15px;
  display: inline-grid;
  place-items: center;
  border: 1px solid var(--color-border);
  border-radius: 50%;
  font-family: var(--font-mono);
  font-size: 7px;
  font-weight: 500;
  color: var(--color-text-tertiary);
}

.assistant-flow i {
  flex: 1;
  height: 1px;
  background: var(--color-border);
  min-width: 6px;
}

.app-tip {
  position: fixed;
  top: 16px;
  left: 50%;
  transform: translateX(-50%);
  z-index: 100;
  max-width: 90vw;
  display: flex;
  align-items: center;
  gap: 8px;
  padding: 10px 13px;
  border: 1px solid var(--color-accent-yellow-border);
  border-radius: var(--radius-md);
  background: color-mix(in srgb, var(--color-accent-yellow-bg) 96%, transparent);
  color: var(--color-accent-yellow);
  font-size: 12px;
  line-height: 1.5;
  box-shadow: var(--shadow-elevated);
  backdrop-filter: blur(12px);
}

.tip-close {
  flex: none;
  border: 0;
  background: transparent;
  color: currentColor;
  padding: 2px;
  cursor: pointer;
  display: grid;
  place-items: center;
  opacity: 0.65;
}

.toast-enter-active { animation: toastIn 0.35s var(--ease-out-quart) forwards; }
.toast-leave-active { animation: toastOut 0.25s var(--ease-out-quart) forwards; }

@keyframes toastIn {
  from { opacity: 0; transform: translateX(-50%) translateY(-12px); }
  to { opacity: 1; transform: translateX(-50%) translateY(0); }
}

@keyframes toastOut {
  from { opacity: 1; transform: translateX(-50%) translateY(0); }
  to { opacity: 0; transform: translateX(-50%) translateY(-10px); }
}
</style>
