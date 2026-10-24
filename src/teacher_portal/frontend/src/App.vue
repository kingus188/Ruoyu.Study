<template>
  <PortalShell
    role="teacher"
    role-name="教师"
    role-en="TEACHER"
    :user-name="'教师账号'"
    :user-subtitle="subjectLabel || '教学账号'"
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
      overline="TEACHER PORTAL · 纸间"
      :title="landingTitle"
      description="登录后逐条审核错题、批阅作业、查看打卡进度，并为学生安排背单词计划。"
      :restoring="isRestoringSession"
      @login="showLogin()"
    />

    <template v-else>
      <div v-if="activeTab === 'review'" class="ip-page">
        <PageHead
          title="待审核"
          overline="错题审核"
          overline-en="REVIEW"
          subtitle="逐条核对 AI 的学科、年级与错因；确认后进入学生错题本。"
          note="队列包含全部学生"
        />
        <RecordList category="pending" embedded @need-select-student="openStudentSelector" />
      </div>

      <div v-else-if="activeTab === 'mistakes'" class="ip-page">
        <PageHead
          title="错题"
          overline="错题归档"
          overline-en="MISTAKES"
          subtitle="已确认的错题与 AI 错因；可查看原图并重新分析根因。"
          :note="selectedStudent?.name || ''"
        />
        <RecordList category="mistake" embedded @need-select-student="openStudentSelector" />
      </div>

      <div v-else-if="activeTab === 'homework'" class="ip-page">
        <PageHead
          title="作业"
          overline="作业与批阅"
          overline-en="HOMEWORK"
          subtitle="当前学生的作业、打卡与背单词计划；批阅结果会同步给学生。"
          :note="selectedStudent?.name || ''"
        />
        <RecordList category="homework" embedded @need-select-student="openStudentSelector" />
      </div>

      <div v-else-if="activeTab === 'vocabulary'" class="ip-page">
        <PageHead
          title="单词"
          overline="词汇学习"
          overline-en="VOCABULARY"
          subtitle="查看学习进度、计划与易错词；调整参数不改变控制方。"
          :note="selectedStudent?.name || ''"
        />
        <RecordList
          category="homework"
          embedded
          view-mode="vocabulary"
          @need-select-student="openStudentSelector"
        />
      </div>

      <div v-else-if="activeTab === 'me'" class="ip-page">
        <PageHead
          title="我的"
          overline="教师账号"
          overline-en="ACCOUNT"
          subtitle="账号、任教科目与关联学生；切换学生会同步更新教学数据。"
          note="账号由管理员维护"
        />
        <ProfilePanel
          role="teacher"
          role-name="教师"
          role-label="教师"
          :user-name="'教师账号'"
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
      <div v-if="showNoStudentTip" class="app-tip app-tip--warn">
        <svg width="16" height="16" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.8">
          <circle cx="12" cy="12" r="9"/><path d="M12 8v4M12 16v.1"/>
        </svg>
        <span>未找到关联的学生信息，请联系管理员绑定学生账号</span>
        <button class="tip-close" aria-label="关闭提示" @click="dismissTip">
          <svg width="13" height="13" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2"><path d="M18 6 6 18M6 6l12 12"/></svg>
        </button>
      </div>
    </Transition>

    <Transition name="toast">
      <div v-if="showSsoError" class="app-tip app-tip--bad">
        <svg width="16" height="16" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.8">
          <circle cx="12" cy="12" r="9"/><path d="M12 8v4M12 16v.1"/>
        </svg>
        <span>{{ ssoErrorMessage }}</span>
        <button class="tip-close" aria-label="关闭提示" @click="showSsoError = false">
          <svg width="13" height="13" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2"><path d="M18 6 6 18M6 6l12 12"/></svg>
        </button>
      </div>
    </Transition>

    <LoginDialog role="teacher" />
    <ChangePasswordDialog :visible="showChangePassword" @close="showChangePassword = false" />
    <StudentSelector @confirm="handleStudentSelected" />
    <ToastDisplay />
  </PortalShell>
</template>

<script setup lang="ts">
import { ref, watch, computed, onMounted } from 'vue'
import type { SharedStudent } from '@shared/composables/useStudentContext'
import PortalShell from '@shared/components/layout/PortalShell.vue'
import PageHead from '@shared/components/layout/PageHead.vue'
import ProfilePanel from '@shared/components/layout/ProfilePanel.vue'
import LoginLanding from '@shared/components/layout/LoginLanding.vue'
import LoginDialog from '@shared/components/common/LoginDialog.vue'
import ChangePasswordDialog from '@shared/components/common/ChangePasswordDialog.vue'
import StudentSelector from '@shared/components/data/StudentSelector.vue'
import ToastDisplay from '@shared/components/common/ToastDisplay.vue'
import RecordList from './components/RecordList.vue'
import { useAuth } from './composables/useAuth'
import { useToast } from '@shared/composables/useToast'
import { useEnumOptions } from './composables/useEnumOptions'

type TabId = 'review' | 'mistakes' | 'homework' | 'vocabulary' | 'me'

const landingTitle = '把每一次审核，\n都变成学生的底气。'

const tabs = [
  { id: 'review', label: '审核', icon: 'review' },
  { id: 'mistakes', label: '错题', icon: 'mistakes' },
  { id: 'homework', label: '作业', icon: 'homework' },
  { id: 'vocabulary', label: '单词', icon: 'vocabulary' },
  { id: 'me', label: '我的', icon: 'me' },
]

const {
  isLoggedIn, userInfo, authToken, hasStudent, students, selectedStudent, openStudentSelector,
  showLogin, isRestoringSession, logout, selectStudent, restoreSession, navigateToPortal, teacherSubjects,
} = useAuth()
const { loadEnumOptions } = useEnumOptions()
const { showToast } = useToast()

const activeTab = ref<TabId>('review')
const showChangePassword = ref(false)
const showNoStudentTip = ref(false)
const tipDismissed = ref(false)
const showSsoError = ref(false)
const ssoErrorMessage = ref('')

const SUBJECT_NAMES: Record<number, string> = { 1: '语文', 2: '数学', 3: '英语', 4: '物理', 5: '化学', 6: '生物', 7: '历史', 8: '地理', 9: '政治' }
const subjectNames = computed(() => {
  const label = userInfo.value?.subjectsName
  if (typeof label === 'string' && label.trim()) return label.split(/[/、,，]/).map(item => item.trim()).filter(Boolean)
  return teacherSubjects.value.map(id => SUBJECT_NAMES[id]).filter(Boolean)
})
const subjectLabel = computed(() => subjectNames.value.join(' / ') || userInfo.value?.subjectsName || '教学账号')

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

const setTab = (tab: string) => {
  if (!isLoggedIn.value) {
    showLogin()
    return
  }
  activeTab.value = tab as TabId
}

const handleLogout = () => {
  logout()
  activeTab.value = 'review'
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
.ip-page :deep(.vocabulary-overview) {
  margin: 0;
  padding: 22px;
  border-radius: var(--radius-lg);
  background: var(--color-surface-elevated);
}

.ip-page :deep(.vocabulary-overview h2) {
  font-family: var(--font-display);
  font-size: 20px;
  font-weight: 600;
  letter-spacing: 0.03em;
}

.ip-page :deep(.vocabulary-overview h3) {
  font-family: var(--font-display);
  font-size: 16px;
  font-weight: 600;
}

.ip-page :deep(.vocabulary-overview .summary-grid strong) {
  font-family: var(--font-display);
  font-size: 30px;
}

.ip-page :deep(.vocabulary-overview .primary-action) {
  background: var(--color-brand);
  border-color: var(--color-brand);
  color: var(--paper-high);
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
  border-radius: var(--radius-md);
  font-size: 12px;
  line-height: 1.5;
  box-shadow: var(--shadow-elevated);
  backdrop-filter: blur(12px);
}

.app-tip--warn {
  border: 1px solid var(--color-accent-yellow-border);
  background: color-mix(in srgb, var(--color-accent-yellow-bg) 96%, transparent);
  color: var(--color-accent-yellow);
}

.app-tip--bad {
  border: 1px solid var(--color-accent-red-border);
  background: color-mix(in srgb, var(--color-accent-red-bg) 96%, transparent);
  color: var(--color-accent-red);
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
