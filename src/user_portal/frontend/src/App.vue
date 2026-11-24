<template>
  <PortalShell
    v-slot="{ requestPortalSwitch }"
    role="student"
    role-name="学生"
    role-en="STUDENT"
    :user-name="'学生账号'"
    :user-subtitle="selectedStudent?.name || '我的学习'"
    :account="userInfo?.username || ''"
    :account-id="userInfo?.userId || ''"
    :auth-token="authToken"
    @switch-portal="handlePortalSwitch"
    :tabs="tabs"
    :active-tab="activeTab"
    :is-authenticated="isLoggedIn && studentLanding === 'ready'"
    :student-name="selectedStudent?.name || ''"
    :student-sub="selectedStudent?.gradeName || selectedStudent?.grade || ''"
    :can-switch="students.length > 1"
    :immersive="isLoggedIn && !desktop && (activeTab === 'tutor' || activeTab === 'daily' && vocabularySession)"
    @select="setTab"
    @students="openStudentSelector"
    @logout="handleLogout"
  >
    <LoginLanding
      v-if="!isLoggedIn"
      overline="STUDENT PORTAL · 纸间"
      :title="landingTitle"
      description="登录后上传并核对错题、查看错题本、提交作业，并按计划背单词。"
      :restoring="isRestoringSession"
      @login="showLogin()"
    />

    <div v-else-if="studentLanding !== 'ready'" class="ip-page">
      <section v-if="landingMessage" class="ip-panel access-message" role="status">
        <h2>{{ landingMessage }}</h2>
        <p>{{ studentLanding === 'noAccess' ? '当前账号尚未关联学生，也未开通教师权限。' : '你仍处于登录状态，可以重新检查。' }}</p>
        <button v-if="studentLanding !== 'noAccess'" type="button" @click="retryStudentLanding(!!pendingLink)">重试</button>
        <button type="button" @click="logout(); showLogin()">切换账号</button>
      </section>
    </div>

    <template v-else>
      <div v-if="activeTab === 'mistakes'" class="ip-page">
        <div class="page-overline">
          <span class="cn">错题本</span>
          <span lang="en">MISTAKES</span>
        </div>

        <button v-if="!selectedStudent" class="ip-panel select-for-upload" @click="openStudentSelector">选择学生后上传错题</button>
        <EmendaWorkspace
          :key="`${selectedStudent?.id}:${authToken}`"
          :student-id="selectedStudent?.id || ''"
          :session-key="`${userInfo?.userId || ''}:${authToken || ''}`"
          :fetcher="apiFetch"
          @reupload="startResubmission"
        >
          <template #upload="{ files, busy, percent, admission, error, change, submit }">
            <WorksheetPhotoUpload ref="capture" :files="files" :busy="busy" :percent="percent" :receipt="admission" :error="error" @change="change" @submit="submit" />
          </template>
          <template #records="{ jobs, openJob, listing, listError, refresh, hasMore, loadMore }">
            <section class="workspace-section" aria-labelledby="processing-heading">
              <div class="workspace-section-head">
                <h2 id="processing-heading">处理中</h2>
                <button v-if="jobs?.length || listError" type="button" class="refresh-uploads" :disabled="listing" @click="refresh()">刷新进度</button>
              </div>
              <p v-if="listError" class="compact-empty" role="alert">{{ listError }}</p>
              <RecordList category="pending" embedded compact-empty
                :extraction-jobs="jobs" :extraction-loading="listing" :more-extractions="hasMore"
                @open-extraction="openJob" @more-extractions="loadMore"
                @reupload="startResubmission" @need-select-student="openStudentSelector" />
            </section>
          </template>
        </EmendaWorkspace>

        <section class="workspace-section" aria-labelledby="confirmed-heading">
          <div class="workspace-section-head">
            <div>
              <h2 id="confirmed-heading">已确认错题</h2>
            </div>
          </div>
          <RecordList category="mistake" embedded @need-select-student="openStudentSelector" />
        </section>
      </div>

      <div v-else-if="activeTab === 'homework'" class="ip-page">
        <div class="page-overline">
          <span class="cn">作业与批阅</span>
          <span lang="en">HOMEWORK</span>
        </div>
        <RecordList
          category="homework"
          embedded
          @need-select-student="openStudentSelector"
        />
      </div>

      <div v-else-if="activeTab === 'daily'" ref="vocabPageRef" class="ip-page" :class="{ 'is-session': desktop && dailyModule === 'vocabulary' && vocabularySession }">
        <div v-if="!inNotebook" class="page-overline">
          <span class="cn">每日学习</span>
          <span lang="en">DAILY</span>
        </div>
        <DailyModules v-if="!inNotebook" :active="dailyModule" @select="setDailyModule" />
        <section v-if="dailyModule === 'listening'" class="listening-area" aria-label="听课文">
          <ListeningCalendar :student-id="selectedStudent?.id || ''" :fetcher="apiFetch" />
          <TextbookAudio />
        </section>
        <section v-else class="vocabulary-area" aria-label="背单词">
          <nav v-if="!inNotebook" class="vocabulary-tabs" role="tablist" aria-label="词汇功能">
            <button type="button" role="tab" :aria-selected="vocabularySection === 'learning'" :class="{ active: vocabularySection === 'learning' }" @click="setVocabularySection('learning')">今日</button>
            <button type="button" role="tab" :aria-selected="vocabularySection === 'plans'" :class="{ active: vocabularySection === 'plans' }" @click="setVocabularySection('plans')">学习计划</button>
            <button type="button" role="tab" :aria-selected="vocabularySection === 'statistics'" :class="{ active: vocabularySection === 'statistics' }" @click="setVocabularySection('statistics')">统计</button>
          </nav>
          <VocabularyLearning :key="userInfo?.userId" v-if="vocabularySection === 'learning'" @create-plan="setVocabularySection('plans', true)" @session="vocabularySession = $event" />
          <template v-else-if="vocabularySection === 'plans' || inNotebook" :key="`plan:${userInfo?.userId}:${selectedStudent?.id}`">
            <div v-show="!inNotebook" class="plan-settings">
              <VocabularyPlans :initial-edit="openScopeEditor" />
              <button v-if="selectedStudent" type="button" class="notebook-entry" @click="setVocabularySection('notebook')">
                <strong>生词本</strong><span>查词与加词 ›</span>
              </button>
            </div>
            <StudentNotebook v-if="inNotebook" :student-id="selectedStudent?.id || ''" :fetcher="apiFetch" @back="setVocabularySection('plans')" />
          </template>
          <VocabularyStats v-else embedded />
        </section>
      </div>

      <AiTutor
        v-else-if="activeTab === 'tutor'"
        :key="tutorSessionKey || 'no-student'"
        :session-key="tutorSessionKey"
        :student-name="selectedStudent?.name || ''"
        :student-id="selectedStudent?.id || null"
        @students="openStudentSelector"
        @exit="activeTab = tabBeforeTutor"
      />

      <div v-else-if="activeTab === 'me'" class="ip-page">
        <div class="page-overline">
          <span class="cn">学生账号</span>
          <span lang="en">ACCOUNT</span>
        </div>
        <ProfilePanel
          role="student"
          role-name="学生"
          role-label="学生"
          :user-name="'学生账号'"
          :account="userInfo?.username || ''"
          :auth-method="userInfo?.authMethod || ''"
          :students="students"
          :current-student-id="selectedStudent?.id || null"
          :show-teacher-entry="isTeacher"
          @open-students="openStudentSelector"
          @select-student="selectProfileStudent"
          @change-password="showChangePassword = true"
          @teacher-portal="requestPortalSwitch('teacher')"
          @logout="handleLogout"
        />
      </div>
    </template>

    <Transition name="toast">
      <div v-if="showNoStudentTip && studentLanding === 'ready'" class="no-student-tip">
        <svg width="16" height="16" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.8">
          <circle cx="12" cy="12" r="9"/>
          <path d="M12 8v4M12 16v.1"/>
        </svg>
        <span>未找到关联的学生信息，请联系管理员绑定学生账号</span>
        <button class="tip-close" aria-label="关闭提示" @click="dismissTip">
          <svg width="13" height="13" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2"><path d="M18 6 6 18M6 6l12 12"/></svg>
        </button>
      </div>
    </Transition>

    <LoginDialog role="student" :stay-on-site="!!pendingLink" />
    <ChangePasswordDialog :visible="showChangePassword" @close="showChangePassword = false" />
    <StudentSelector @confirm="handleStudentSelected" />
    <ToastDisplay />
  </PortalShell>
</template>

<script setup lang="ts">
import { computed, ref, watch, nextTick } from 'vue'
import type { SharedStudent } from '@shared/composables/useStudentContext'
import ListeningCalendar from '@shared/components/data/ListeningCalendar.vue'
import StudentNotebook from './components/StudentNotebook.vue'
import WorksheetPhotoUpload from './components/WorksheetPhotoUpload.vue'
import EmendaWorkspace from '@shared/components/data/EmendaWorkspace.vue'
import PortalShell from '@shared/components/layout/PortalShell.vue'
import ProfilePanel from '@shared/components/layout/ProfilePanel.vue'
import LoginLanding from '@shared/components/layout/LoginLanding.vue'
import LoginDialog from '@shared/components/common/LoginDialog.vue'
import ChangePasswordDialog from '@shared/components/common/ChangePasswordDialog.vue'
import StudentSelector from '@shared/components/data/StudentSelector.vue'
import ToastDisplay from '@shared/components/common/ToastDisplay.vue'
import RecordList from './components/RecordList.vue'
import VocabularyStats from './components/VocabularyStats.vue'
import VocabularyPlans from './components/VocabularyPlans.vue'
import VocabularyLearning from './components/VocabularyLearning.vue'
import TextbookAudio from './components/TextbookAudio.vue'
import { unlockTextbookAudio } from './composables/useTextbookAudio'
import DailyModules from './components/DailyModules.vue'
import AiTutor from './components/AiTutor.vue'
import { useAuth } from './composables/useAuth'
import { useHomeworkBadge } from './composables/useHomeworkBadge'
import { useLinkedHomework } from './composables/useLinkedHomework'
import { parseStudentLink, stripStudentLink, type StudentLink } from '@shared/utils/studentLink'
import { fetchLoginQuote, landingTitleLines } from '@shared/utils/loginQuote'
import { useToast } from '@shared/composables/useToast'
import { DESKTOP_QUERY, useMediaQuery } from '@shared/composables/useMediaQuery'

type TabId = 'tutor' | 'mistakes' | 'homework' | 'daily' | 'me'
type VocabularySection = 'learning' | 'plans' | 'notebook' | 'statistics'
type DailyModule = 'vocabulary' | 'listening'

// The sign-in line comes from the rotation pool (ADR-0030); the default stays when the pool is empty or unreachable.
const DEFAULT_LANDING_TITLE = '把每一次订正，\n都变成下一次的底气。'
// Empty until the pool answers (at most ~2 s), so the default never flashes before a pooled line.
const landingTitle = ref('')
let landingQuoteRequested = false

// 答疑 leads the navigation; sign-in still lands on 错题.
const baseTabs = [
  { id: 'tutor', label: '答疑', icon: 'tutor' },
  { id: 'mistakes', label: '错题', icon: 'mistakes' },
  { id: 'homework', label: '作业', icon: 'homework' },
  { id: 'daily', label: '日常', icon: 'daily' },
  { id: 'me', label: '我的', icon: 'me' },
]

const {
  apiFetch, isLoggedIn, userInfo, authToken, hasStudent, students, selectedStudent, openStudentSelector,
  showLogin, isRestoringSession, restoreSession, navigateToPortal, studentLanding, retryStudentLanding, pendingAction, isTeacher, logout, selectStudent,
} = useAuth()
const landingMessage = computed(() => ({
  ready: '', checking: '',
  noAccess: '当前账号暂无可用站点',
  lookupFailed: '暂时无法确认站点权限',
  switchFailed: '暂时无法进入教师站',
})[studentLanding.value])
const { showToast } = useToast()
const capture = ref<InstanceType<typeof WorksheetPhotoUpload> | null>(null)
function startResubmission(status: string) {
  if (capture.value) capture.value.startResubmission(status)
  else showToast('错题分析服务暂不可用，请稍后再试。', 'warning')
}
const desktop = useMediaQuery(DESKTOP_QUERY)

// 作业 badge: tasks waiting for the student to submit. The mounted homework page publishes it
// from its list response, so only login/student changes away from that page need a count query.
const { pendingCount: homeworkBadge, refreshHomeworkBadge } = useHomeworkBadge()

const activeTab = ref<TabId>('mistakes')
const tabs = computed(() => baseTabs.map(tab => ({
  ...tab,
  badge: tab.id === 'homework' ? homeworkBadge.value : undefined,
})))
const tabBeforeTutor = ref<TabId>('mistakes')
const tutorSessionKey = computed(() => selectedStudent.value && userInfo.value ? `${userInfo.value.userId}:${selectedStudent.value.id}` : null)
const dailyModule = ref<DailyModule>('vocabulary')
const vocabularySection = ref<VocabularySection>('learning')
const inNotebook = computed(() => dailyModule.value === 'vocabulary' && vocabularySection.value === 'notebook')
const vocabularySession = ref(false)
const showChangePassword = ref(false)
const showNoStudentTip = ref(false)
const tipDismissed = ref(false)
const vocabPageRef = ref<HTMLElement | null>(null)

// A teacher reminder link (?go=...) lands once, after signing in when needed. The parameters are
// removed from the address at once so a reload or a shared screenshot does not repeat them.
const pendingLink = ref<StudentLink | null>(parseStudentLink(window.location.search))
if (pendingLink.value) {
  window.history.replaceState(window.history.state, '', `${window.location.pathname}${stripStudentLink(window.location.search)}${window.location.hash}`)
}
const linkedHomeworkId = useLinkedHomework()

// A restored session signs in from saved data first and re-reads the account with /me, which picks
// the default student again; the link waits for that so its student choice is not overwritten.
let restoringForLink = true
const applyStudentLink = (): boolean => {
  const link = pendingLink.value
  if (!link || !isLoggedIn.value || studentLanding.value !== 'ready' || restoringForLink) return false
  pendingLink.value = null
  // An account linked to several students switches to the one the reminder is about.
  const target = link.student ? students.value.find(student => student.id === link.student) : undefined
  if (target && target.id !== selectedStudent.value?.id) selectStudent(target)
  if (link.go === 'homework') {
    linkedHomeworkId.value = link.id ?? null
    activeTab.value = 'homework'
    return true
  }
  vocabularySession.value = false
  dailyModule.value = link.go
  activeTab.value = 'daily'
  return true
}

void restoreSession().finally(() => {
  restoringForLink = false
  applyStudentLink()
})

const setTab = (tab: string) => {
  if (!isLoggedIn.value) {
    showLogin()
    return
  }
  if (tab === 'tutor' && activeTab.value !== 'tutor') tabBeforeTutor.value = activeTab.value
  // 听课文 resumes the remembered lesson on mount; unlock audio inside this tap so phones allow it.
  if (tab === 'daily' && dailyModule.value === 'listening') unlockTextbookAudio()
  activeTab.value = tab as TabId
}

const openScopeEditor = ref(false)
const setVocabularySection = (section: VocabularySection, editScope = false) => {
  openScopeEditor.value = editScope
  vocabularySection.value = section
  nextTick(() => vocabPageRef.value?.scrollIntoView({ behavior: 'smooth', block: 'start' }))
}

const setDailyModule = (module: DailyModule) => {
  if (module === 'listening') unlockTextbookAudio()
  if (module !== 'vocabulary') vocabularySession.value = false
  dailyModule.value = module
}

const handleLogout = () => {
  logout()
}

const handleStudentSelected = (_student: SharedStudent) => {
}

const selectProfileStudent = (student: { id: string }) => {
  const target = students.value.find(item => item.id === student.id)
  if (target) selectStudent(target)
}

// Only a signed-out visitor sees the sign-in page, so only then is a line requested.
watch(isLoggedIn, (signedIn) => {
  if (signedIn || landingQuoteRequested) return
  landingQuoteRequested = true
  void fetchLoginQuote('/api/auth/login-quote').then((text) => {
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

// The mounted homework page publishes its badge from the list response it loads anyway, so the
// count query only serves login/student changes made away from that page. Sign-out always runs
// so the badge resets instead of surviving into the next session.
watch(() => [isLoggedIn.value, selectedStudent.value?.id] as const, () => {
  if (!isLoggedIn.value || activeTab.value !== 'homework') void refreshHomeworkBadge()
}, { immediate: true })

watch([isLoggedIn, studentLanding], ([newVal]) => {
  // Any sign-out (explicit or an expired session) starts the next login on 错题.
  if (!newVal) {
    activeTab.value = 'mistakes'
    tabBeforeTutor.value = 'mistakes'
    return
  }
  if (applyStudentLink()) return
  const action = pendingAction.value
  if (action === 'upload' || action === 'view-list') {
    activeTab.value = 'mistakes'
  }
})

const dismissTip = () => {
  showNoStudentTip.value = false
  tipDismissed.value = true
}
async function handlePortalSwitch(target: 'student' | 'teacher', remember: boolean) {
  try { await navigateToPortal(target, remember) }
  catch (error) { showToast(error instanceof Error ? error.message : '切换暂时不可用，请稍后重试', 'warning') }
}
</script>

<style scoped>
.plan-settings { display: grid; gap: 14px; }
.notebook-entry { display: flex; align-items: center; justify-content: space-between; gap: 12px; width: 100%; padding: 15px 18px; background: var(--role-accent-soft); color: var(--color-brand); border: 1px solid var(--color-accent-green-border); border-radius: var(--radius-md); font: inherit; cursor: pointer; }
.notebook-entry span { font-size: 13px; }

.access-message { width: 100%; max-width: 32rem; margin-inline: auto; padding: 24px; }
.access-message h2 { font-size: 20px; }
.access-message p { margin: 12px 0 20px; color: var(--color-text-secondary); }
.access-message button { padding: 10px 16px; margin-right: 10px; border: 1px solid var(--color-border); border-radius: var(--radius-md); background: var(--color-surface-elevated); color: var(--color-text-primary); cursor: pointer; }
.access-message button:first-of-type { background: var(--color-brand); color: var(--color-surface-elevated); }


.refresh-uploads { margin-left: auto; background: transparent; border: 0; color: var(--color-brand); font: inherit; font-size: 13px; cursor: pointer; padding: 6px 10px; }
.workspace-section {
  display: flex;
  flex-direction: column;
  gap: 12px;
  scroll-margin-top: 16px;
}

.workspace-section-head {
  display: flex;
  align-items: flex-end;
  justify-content: space-between;
  gap: 16px;
  padding: 4px 2px 0;
}

.workspace-section-head h2 {
  font-family: var(--font-display);
  font-size: 19px;
  font-weight: 600;
  letter-spacing: 0.03em;
}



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

.vocabulary-area,
.listening-area {
  width: 100%;
  display: flex;
  flex-direction: column;
  gap: 14px;
}

@media (min-width: 1024px) {
  .ip-page:has(.vocabulary-area) > .daily-modules { max-width: none; }
  :global(.portal-view:has(.vocabulary-area)) { padding-block: clamp(14px, 2.5vh, 28px); }
}

/* Desktop study session: the card fills the content area; the heading and section tabs step aside. */
.ip-page.is-session { height: 100%; }
.ip-page.is-session > :not(.vocabulary-area),
.ip-page.is-session .vocabulary-tabs { display: none; }
.ip-page.is-session .vocabulary-area { flex: 1; min-height: 0; }
.ip-page.is-session .vocabulary-area > .learning { display: flex; flex: 1; min-height: 0; flex-direction: column; }

.vocabulary-tabs {
  display: flex;
  align-items: center;
  gap: 24px;
  margin: 0;
  padding: 0 2px;
  border-bottom: 1px solid var(--color-border);
}

.vocabulary-tabs button {
  position: relative;
  height: 43px;
  padding: 0 0 10px;
  border: 0;
  border-radius: 0;
  background: transparent;
  color: var(--color-text-tertiary);
  font-family: var(--font-display);
  font-size: 15px;
  font-weight: 500;
  letter-spacing: 0.03em;
  cursor: pointer;
  transition: color 0.2s var(--ease-out-quart);
}

.vocabulary-tabs button:hover {
  color: var(--color-text-primary);
}

.vocabulary-tabs button.active {
  color: var(--color-text-primary);
  font-weight: 600;
}

.vocabulary-tabs button.active::after {
  content: "";
  position: absolute;
  left: 0;
  right: 0;
  bottom: -1px;
  height: 2px;
  background: var(--color-brand);
}

@media (max-width: 1023px) {
  .vocabulary-tabs {
    gap: 20px;
  }

  .vocabulary-tabs button {
    height: 40px;
    font-size: 14px;
  }
}

.no-student-tip {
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
