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
        <div class="page-overline">
          <span class="cn">错题审核</span>
          <span lang="en">REVIEW</span>
        </div>
        <RecordList category="pending" embedded @need-select-student="openStudentSelector" @reviewed="refreshBadges" />
      </div>

      <div v-else-if="activeTab === 'mistakes'" class="ip-page">
        <div class="page-overline">
          <span class="cn">错题归档</span>
          <span lang="en">MISTAKES</span>
        </div>
        <RecordList category="mistake" embedded @need-select-student="openStudentSelector" @reviewed="refreshBadges" />
      </div>

      <div v-else-if="activeTab === 'homework'" class="ip-page">
        <div class="page-overline-row">
          <div class="page-overline">
            <span class="cn">作业与批阅</span>
            <span lang="en">HOMEWORK</span>
          </div>
          <button type="button" class="head-action" @click="homeworkList?.openCreateTask()">
            <svg width="14" height="14" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2.2" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true">
              <line x1="12" y1="5" x2="12" y2="19"/>
              <line x1="5" y1="12" x2="19" y2="12"/>
            </svg>
            新建任务
          </button>
        </div>
        <RecordList ref="homeworkList" category="homework" embedded @need-select-student="openStudentSelector" @reviewed="refreshBadges" />
      </div>

      <div v-else-if="activeTab === 'vocabulary'" class="ip-page">
        <div class="page-overline">
          <span class="cn">每日学习</span>
          <span lang="en">DAILY</span>
        </div>
        <nav class="daily-switch" role="tablist" aria-label="每日学习模块">
          <button type="button" role="tab" :aria-selected="dailyModule === 'vocabulary'" @click="dailyModule = 'vocabulary'">背单词</button>
          <button type="button" role="tab" :aria-selected="dailyModule === 'listening'" @click="dailyModule = 'listening'">听课文</button>
        </nav>
        <RecordList
          v-if="dailyModule === 'vocabulary'"
          category="homework"
          embedded
          view-mode="vocabulary"
          @need-select-student="openStudentSelector"
        />
        <ListeningCalendar v-else :student-id="selectedStudent?.id || ''" :fetcher="apiFetch" teacher />
      </div>

      <div v-else-if="activeTab === 'me'" class="ip-page">
        <div class="page-overline">
          <span class="cn">教师账号</span>
          <span lang="en">ACCOUNT</span>
        </div>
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
import ListeningCalendar from '@shared/components/data/ListeningCalendar.vue'
import PortalShell from '@shared/components/layout/PortalShell.vue'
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
import { useHomework } from './composables/useHomework'

type TabId = 'review' | 'mistakes' | 'homework' | 'vocabulary' | 'me'

const dailyModule = ref<'vocabulary' | 'listening'>('vocabulary')

const landingTitle = '把每一次审核，\n都变成学生的底气。'

const baseTabs = [
  { id: 'review', label: '审核', icon: 'review' },
  { id: 'mistakes', label: '错题', icon: 'mistakes' },
  { id: 'homework', label: '作业', icon: 'homework' },
  { id: 'vocabulary', label: '日常', icon: 'vocabulary' },
  { id: 'me', label: '我的', icon: 'me' },
]

const {
  isLoggedIn, userInfo, authToken, hasStudent, students, selectedStudent, openStudentSelector,
  showLogin, isRestoringSession, logout, selectStudent, restoreSession, navigateToPortal, teacherSubjects, apiFetch,
} = useAuth()
const { fetchTeacherTasks } = useHomework()

// Navigation counts: the whole review queue, and the current student's homework waiting to be graded.
const reviewBadge = ref(0)
const homeworkBadge = ref(0)
let badgeGeneration = 0
const refreshBadges = async () => {
  const generation = ++badgeGeneration
  const student = selectedStudent.value?.id
  if (!isLoggedIn.value) { reviewBadge.value = 0; homeworkBadge.value = 0; return }
  const [review, homework] = await Promise.allSettled([
    apiFetch('/api/mistake/pending-items?page=1&pageSize=1').then(response => response.json()),
    student ? fetchTeacherTasks({ studentId: student, status: 2, page: 1, size: 1 }) : Promise.resolve(null),
  ])
  if (generation !== badgeGeneration) return
  // A failed read hides the badge rather than showing a stale or invented number.
  reviewBadge.value = review.status === 'fulfilled' && review.value?.success ? Number(review.value.total) || 0 : 0
  homeworkBadge.value = homework.status === 'fulfilled' && homework.value?.success ? homework.value.totalCount ?? 0 : 0
}
const tabs = computed(() => baseTabs.map(tab => ({
  ...tab,
  badge: tab.id === 'review' ? reviewBadge.value : tab.id === 'homework' ? homeworkBadge.value : undefined,
})))
const { loadEnumOptions } = useEnumOptions()
const { showToast } = useToast()

const activeTab = ref<TabId>('review')
const homeworkList = ref<{ openCreateTask: () => void } | null>(null)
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

watch(() => [isLoggedIn.value, selectedStudent.value?.id, activeTab.value] as const, () => { void refreshBadges() }, { immediate: true })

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

.page-overline-row { display: flex; align-items: center; justify-content: space-between; gap: 16px; }

.head-action {
  display: inline-flex;
  align-items: center;
  gap: 5px;
  height: 34px;
  padding: 0 14px;
  border: 1px solid var(--color-brand);
  border-radius: var(--radius-sm);
  background: var(--color-brand);
  color: var(--paper-high);
  font-size: 13px;
  font-weight: 600;
  white-space: nowrap;
  cursor: pointer;
  transition: background 0.2s var(--ease-out-quart), transform 0.2s var(--ease-out-quart);
}

.head-action:hover {
  background: var(--color-brand-light);
  transform: translateY(-1px);
}

.head-action:focus-visible {
  outline: 2px solid var(--color-brand);
  outline-offset: 2px;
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
.daily-switch { display: flex; gap: 8px; margin: 16px 0; }
.daily-switch button { min-height: 42px; padding: 8px 20px; border: 1px solid var(--color-border); border-radius: var(--radius-md); background: var(--color-surface-elevated); color: var(--color-text-primary); font: inherit; cursor: pointer; }
.daily-switch button[aria-selected="true"] { border-color: var(--color-brand); color: var(--color-brand); }
.daily-switch button:focus-visible { outline: 2px solid var(--color-brand); outline-offset: 2px; }
</style>
