<template>
  <PortalShell
    role="teacher"
    role-name="教师"
    role-en="TEACHER"
    :user-name="teacherName"
    :teaching-subjects="subjectNames"
    :account-id="userInfo?.userId || ''"
    :auth-token="authToken"
    :tabs="tabs"
    :active-tab="activeTab"
    :refresh-page="refreshPage"
    :is-authenticated="isLoggedIn"
    :student-name="selectedStudent?.name || ''"
    :student-sub="currentGrade"
    :can-switch="students.length > 1"
    :student-menu-open="showStudentSelector"
    :hide-student-switch="activeTab === 'vocabulary' || students.length === 0"
    @select="setTab"
    @students="openStudentSelector"
    @logout="handleLogout"
  >
    <LoginLanding
      v-if="!isLoggedIn"
      :overline="LANDING.overline"
      :title="landingTitle"
      :description="LANDING.description"
      :restoring="isRestoringSession"
      @login="showLogin()"
    />

    <WorkspaceStatus v-else-if="workspaceState !== 'ready'" :state="workspaceState" />

    <template v-else>
      <AgentQuestions v-if="selectedStudent && activeTab === 'mistakes'"
        :key="[userInfo?.userId, selectedStudent.id, authToken, teacherSubjects.join()].join(':')"
        :student-id="selectedStudent.id" :name="selectedStudent.name" :fetcher="apiFetch" :launch="agentLaunch"
        :subjects="teacherSubjects" :labels="SUBJECT_NAMES" :active-subject="selectedSubject" @subject="setSelectedSubject" />
      <CollectionHeader v-if="activeTab === 'mistakes'" v-model="collection" />
      <div v-if="!selectedStudent && (activeTab === 'mistakes' || activeTab === 'homework')" class="ip-page">
        <div v-if="activeTab === 'homework'" class="page-overline">
          <h1 class="cn">作业与批阅</h1>
          <span lang="en">HOMEWORK</span>
        </div>
        <EmptyState icon="people" title="暂无可选学生" description="请刷新页面重试，或检查账号是否已关联学生。"
          action-text="如何关联" @action="openStudentSelector" />
      </div>
      <template v-else-if="activeTab === 'mistakes' && selectedStudent && collection === 'reports'">
        <p v-if="!teacherSubjects.length" class="ip-page">暂无任教学科</p>
        <AnalysisReports v-else ref="reports" :key="[userInfo?.userId, selectedStudent.id, teacherSubjects.join(), authToken].join(':')"
          :student-id="selectedStudent.id" :fetcher="apiFetch"
          :teacher-subjects="teacherSubjects" :initial-subject="selectedSubject" @subject="setSelectedSubject">
          <template #exercise="{ report, file, busy }">
            <ExerciseAssignment :key="file.id" :file="file" :report="report" :disabled="busy"
              :student-id="selectedStudent.id" :student-name="selectedStudent.name" @assigned="refreshBadges(true)" />
          </template>
        </AnalysisReports>
      </template>
      <template v-else-if="activeTab === 'mistakes' && selectedStudent && collection === 'exams'">
        <p v-if="!teacherSubjects.length" class="ip-page">暂无任教学科</p>
        <!-- A same-account token renewal during autosave must keep the editor mounted. -->
        <ExamBrowser v-else ref="exams" :key="[userInfo?.userId, selectedStudent.id, teacherSubjects.join()].join(':')"
          :student-id="selectedStudent.id" :fetcher="apiFetch" :teacher-subjects="teacherSubjects"
          :initial-subject="selectedSubject" @subject="setSelectedSubject">
          <template #editor="editor"><ExamAnnotationEditor v-bind="editor" /></template>
        </ExamBrowser>
      </template>
      <MistakeBook v-else-if="activeTab === 'mistakes'" :key="userInfo?.userId" reviewer hide-overline
        :student-id="selectedStudent?.id || ''" :session-key="`${userInfo?.userId || ''}:${authToken || ''}`"
        :fetcher="apiFetch">
        <template #archive="{ revision }">
          <RecordList ref="archive" :key="revision" category="mistake" embedded @need-select-student="openStudentSelector" />
        </template>
      </MistakeBook>

      <div v-else-if="activeTab === 'homework'" class="ip-page">
        <div class="page-overline-row">
          <div class="page-overline">
            <h1 class="cn">作业与批阅</h1>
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
        <RecordList ref="homeworkList" category="homework" embedded @need-select-student="openStudentSelector" />
      </div>

      <div v-else-if="activeTab === 'vocabulary'" class="ip-page" :class="{ 'rizhi-page rizhi-board': rizhi }">
        <RizhiPageHead v-if="rizhi" eyebrow="班级日常" eyebrow-en="CLASS JOURNAL" title="班级日常" sub="全班每日学习：昨天谁完成了，谁需要提醒。" tone="dai" />
        <div v-else class="page-overline">
          <h1 class="cn">每日学习 · 全班</h1>
          <span lang="en">DAILY</span>
        </div>
        <DailyBoard ref="daily" />
      </div>

      <div v-else-if="activeTab === 'me'" class="ip-page" :class="{ 'rizhi-page': rizhi }">
        <RizhiPageHead v-if="rizhi" eyebrow="教师账号" eyebrow-en="ACCOUNT" title="我的" sub="账号、学生与显示偏好" tone="dai" />
        <div v-else class="page-overline">
          <h1 class="cn">我的</h1>
          <span lang="en">ACCOUNT</span>
        </div>
        <ProfilePanel
          role-name="教师"
          role-label="教师"
          :user-name="teacherName"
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
    <StudentSelector />
    <NudgeSheet />
    <ToastDisplay />
  </PortalShell>
</template>

<script setup lang="ts">
import { providePractice } from '@shared/components/practice/feed'
import { ref, watch, computed, onMounted } from 'vue'
import { apiUrl } from '@shared/utils/url'
import { fetchLoginQuote, landingTitleLines } from '@shared/utils/loginQuote'
import PortalShell from '@shared/components/layout/PortalShell.vue'
import LoginLanding from '@shared/components/layout/LoginLanding.vue'
import WorkspaceStatus from '@shared/components/layout/WorkspaceStatus.vue'
import { useWorkspace } from '@shared/composables/useWorkspace'
import { LANDING } from './landing'
import LoginDialog from '@shared/components/common/LoginDialog.vue'
import ChangePasswordDialog from '@shared/components/common/ChangePasswordDialog.vue'
import { studentGrades } from '@shared/utils/studentDisplay'
import EmptyState from '@shared/components/data/EmptyState.vue'
import StudentSelector from '@shared/components/data/StudentSelector.vue'
import ToastDisplay from '@shared/components/common/ToastDisplay.vue'
import { useAgentContext } from '@shared/composables/useAgentContext'
import { usePortalSkin } from '@shared/composables/usePortalSkin'
import NudgeSheet from './components/NudgeSheet.vue'
import { useAuth } from './composables/useAuth'
import { useEnumOptions } from './composables/useEnumOptions'
import { useNavBadges } from './composables/useNavBadges'

const { state: workspaceState, start: startWorkspace, startWhenIdle: startWorkspaceWhenIdle, part } = useWorkspace(() => import('./workspace'))
const ProfilePanel = part(m => m.ProfilePanel)
const RecordList = part(m => m.RecordList)
const CollectionHeader = part(m => m.CollectionHeader)
const AgentQuestions = part(m => m.AgentQuestions)
const AnalysisReports = part(m => m.AnalysisReports)
const ExerciseAssignment = part(m => m.ExerciseAssignment)
const ExamAnnotationEditor = part(m => m.ExamAnnotationEditor)
const ExamBrowser = part(m => m.ExamBrowser)
const MistakeBook = part(m => m.MistakeBook)
const DailyBoard = part(m => m.DailyBoard)
const RizhiPageHead = part(m => m.RizhiPageHead)

type TabId = 'mistakes' | 'homework' | 'vocabulary' | 'me'

// The sign-in line comes from this Portal's rotation pool (ADR-0030); the default stays when it is empty or unreachable.
// Empty until the pool answers (at most ~2 s), so the default never flashes before a pooled line.
const landingTitle = ref('')
let landingQuoteRequested = false

const baseTabs = [
  { id: 'mistakes', label: '收录', icon: 'mistakes' },
  { id: 'homework', label: '作业', icon: 'homework' },
  { id: 'vocabulary', label: '日常', icon: 'daily' },
  { id: 'me', label: '我的', icon: 'me' },
]

const {
  isLoggedIn, userInfo, authToken, students, selectedStudent, openStudentSelector, showStudentSelector,
  showLogin, isRestoringSession, logout, selectStudent, restoreSession, teacherSubjects, selectedSubject, setSelectedSubject, apiFetch,
  isTeacher, teacherProfileConfirmed,
} = useAuth()

const agentLaunch = useAgentContext('teacher', () => [
  authToken.value, userInfo.value?.userId, selectedStudent.value?.id, selectedSubject.value, isRestoringSession.value,
])

const practiceBadge = providePractice(() => isLoggedIn.value ? selectedStudent.value?.id : undefined, apiFetch, true)
const { homeworkBadge, refreshBadges } = useNavBadges()

const activeTab = ref<TabId>('mistakes')
// 日知 skin: journal headings on 日常 and 我的.
const { skin } = usePortalSkin()
const rizhi = computed(() => skin.value === 'rizhi')

const canViewDaily = computed(() =>
  isLoggedIn.value && teacherProfileConfirmed.value && isTeacher.value && teacherSubjects.value.includes(3)
)
// The hint is the line under the page title in the 明窗 top bar.
const tabHints: Record<string, string> = {
  mistakes: '错题本、考试档案与学情分析',
  homework: '布置任务、批阅与批注',
  vocabulary: '全班每日学习：昨天谁完成了，谁需要提醒',
  me: '账号、学生与外观',
}
const tabs = computed(() => baseTabs
  .filter(tab => tab.id !== 'vocabulary' || canViewDaily.value)
  .map(tab => ({
    ...tab,
    hint: tabHints[tab.id],
    badge: tab.id === 'homework' ? homeworkBadge.value + practiceBadge.value : undefined,
  })))
watch(canViewDaily, allowed => {
  if (!allowed && activeTab.value === 'vocabulary') activeTab.value = 'mistakes'
})
const { loadEnumOptions } = useEnumOptions()

const homeworkList = ref<InstanceType<typeof RecordList> | null>(null)
const collection = ref<'book' | 'exams' | 'reports'>('book')
const reports = ref<InstanceType<typeof AnalysisReports> | null>(null)
const exams = ref<InstanceType<typeof ExamBrowser> | null>(null)
const archive = ref<InstanceType<typeof RecordList> | null>(null)
const daily = ref<InstanceType<typeof DailyBoard> | null>(null)
const refreshPage = computed(() => ({
  mistakes: reports.value?.refresh ?? exams.value?.refresh ?? archive.value?.refresh, homework: homeworkList.value?.refresh, vocabulary: daily.value?.refresh, me: undefined,
})[activeTab.value])
const showChangePassword = ref(false)
const showSsoError = ref(false)
const ssoErrorMessage = ref('')

const teacherName = computed(() => {
  const info = userInfo.value
  const phoneNumber = /^(?:\+?86)?1\d{10}$/
  const candidates = [info?.displayName, info?.username, info?.phone]
    .map(value => value?.trim()).filter((value): value is string => !!value)
  const name = candidates.find(value => !phoneNumber.test(value.replace(/[\s()-]/g, '')))
  if (name) return name
  const digits = candidates[0]?.replace(/\D/g, '')
  return digits ? `教师 · ${digits.slice(-4)}` : '教师账号'
})

const SUBJECT_NAMES: Record<number, string> = { 1: '语文', 2: '数学', 3: '英语', 4: '物理', 5: '化学', 6: '生物', 7: '历史', 8: '地理', 9: '政治' }
const subjectNames = computed(() => {
  const label = userInfo.value?.subjectsName
  if (typeof label === 'string' && label.trim()) return label.split(/[/、,，]/).map(item => item.trim()).filter(Boolean)
  return teacherSubjects.value.map(id => SUBJECT_NAMES[id]).filter(Boolean)
})

restoreSession()

// A returning visitor needs the signed-in pages at once; behind the sign-in page they load when it is idle.
if (isRestoringSession.value || isLoggedIn.value) void startWorkspace()
else startWorkspaceWhenIdle()
watch(isLoggedIn, signedIn => { if (signedIn) void startWorkspace() })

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
  if (tabs.value.some(item => item.id === tab)) activeTab.value = tab as TabId
}

const handleLogout = () => {
  collection.value = 'book'
  logout()
  activeTab.value = 'mistakes'
}



watch(isLoggedIn, loggedIn => {
  if (loggedIn) void loadEnumOptions()
})

watch(() => [isLoggedIn.value, selectedStudent.value?.id, selectedSubject.value] as const, () => { void refreshBadges(activeTab.value !== 'homework') }, { immediate: true })

const currentGrade = computed(() => selectedStudent.value ? studentGrades(students.value).get(selectedStudent.value.id) ?? '' : '')

const selectProfileStudent = (student: { id: string }) => {
  const target = students.value.find(item => item.id === student.id)
  if (target) selectStudent(target)
}

// Only a signed-out visitor sees the sign-in page, so only then is a line requested.
watch(isLoggedIn, (signedIn) => {
  if (signedIn || landingQuoteRequested) return
  landingQuoteRequested = true
  void fetchLoginQuote(apiUrl('api/auth/login-quote')).then((text) => {
    landingTitle.value = text ? landingTitleLines(text) : LANDING.title
  })
}, { immediate: true })


</script>

<style scoped>
/* 日知 skin: the class board takes a context column on a wide desktop, so its page runs wider. */
:global(.portal-shell:has(.rizhi-board)) { --portal-column: 1320px; }
.ip-page.rizhi-board { max-width: 1320px; }
/* DailyBoard supplies the reporting date from the service. A local date could disagree across time zones. */
.rizhi-board :deep(.rizhi-head-date) { display: none; }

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

/* 34px to the eye, 44px to a finger. */
@media (pointer: coarse) {
  .head-action { position: relative; }
  .head-action::after { content: ""; position: absolute; inset: -5px 0; }
}
.head-action:hover {
  background: var(--color-brand-light);
  transform: translateY(-1px);
}

.head-action:focus-visible {
  outline: 2px solid var(--color-brand);
  outline-offset: 2px;
}

/* A narrow phone keeps 新建任务 on the heading's line by dropping the decorative label. */
@media (max-width: 389px) {
  .page-overline-row .page-overline::before,
  .page-overline-row .page-overline [lang="en"] { display: none; }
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
