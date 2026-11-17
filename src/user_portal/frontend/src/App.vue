<template>
  <PortalShell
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
    :is-authenticated="isLoggedIn"
    :student-name="selectedStudent?.name || ''"
    :student-sub="selectedStudent?.gradeName || selectedStudent?.grade || ''"
    :can-switch="students.length > 1"
    :immersive="activeTab === 'tutor' && isLoggedIn && !desktop"
    @select="setTab"
    @students="openStudentSelector"
    @logout="handleLogout"
  >
    <LoginLanding
      v-if="!isLoggedIn"
      overline="STUDENT PORTAL · 纸间"
      :title="landingTitle"
      description="登录后拍错题交老师确认、查看错题本、提交作业，并按计划背单词。"
      :restoring="isRestoringSession"
      @login="showLogin()"
    />

    <template v-else>
      <div v-if="activeTab === 'mistakes'" class="ip-page">
        <div class="page-overline">
          <span class="cn">错题本</span>
          <span lang="en">MISTAKES</span>
        </div>

        <section class="mistake-capture ip-panel">
          <div class="mistake-capture-head">
            <div>
              <span class="mistake-capture-kicker">上传错题</span>
              <h2>拍下错题 · 试卷、作业、错题本都可以</h2>
              <p>自动去重与识别。老师确认后，错题会收进下方错题本。</p>
            </div>
            <span class="mistake-capture-seal">采</span>
          </div>
          <UploadZone
            ref="uploadZoneRef"
            student-selection-mode="selector"
            @upload-success="handleUploadSuccess"
            @need-select-student="openStudentSelector"
            @view-record-list="handleViewProcessing"
          />
        </section>

        <section ref="processingSectionRef" class="workspace-section" aria-labelledby="processing-heading">
          <div class="workspace-section-head">
            <div>
              <h2 id="processing-heading">处理中<span v-if="processingCount" class="workspace-section-count">{{ processingCount }} 条</span></h2>
              <p>识别中、待老师确认和需要补拍的图片。老师确认后会收进下方错题本。</p>
            </div>
          </div>
          <RecordList
            ref="processingListRef"
            category="pending"
            embedded
            compact-empty
            @need-select-student="openStudentSelector"
          />
        </section>

        <section class="workspace-section" aria-labelledby="confirmed-heading">
          <div class="workspace-section-head">
            <div>
              <h2 id="confirmed-heading">已确认错题</h2>
              <p>老师确认后的错题，可以随时回看原图和错因。</p>
            </div>
          </div>
          <RecordList category="mistake" embedded @need-select-student="openStudentSelector" />
        </section>
        <EmendaWorkspace
          :student-id="selectedStudent?.id || ''"
          :session-key="`${userInfo?.userId || ''}:${authToken || ''}`"
          :fetcher="apiFetch"
        />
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

      <div v-else-if="activeTab === 'daily'" ref="vocabPageRef" class="ip-page" :class="{ 'is-session': dailyModule === 'vocabulary' && vocabularySession }">
        <div class="page-overline">
          <span class="cn">每日学习</span>
          <span lang="en">DAILY</span>
        </div>
        <DailyModules :active="dailyModule" @select="setDailyModule" />
        <section v-if="dailyModule === 'listening'" class="listening-area" aria-label="听课文">
          <ListeningCalendar :student-id="selectedStudent?.id || ''" :fetcher="apiFetch" />
          <TextbookAudio />
        </section>
        <section v-else class="vocabulary-area" aria-label="背单词">
          <nav class="vocabulary-tabs" role="tablist" aria-label="词汇功能">
            <button type="button" role="tab" :aria-selected="vocabularySection === 'learning'" :class="{ active: vocabularySection === 'learning' }" @click="setVocabularySection('learning')">今日</button>
            <button type="button" role="tab" :aria-selected="vocabularySection === 'plans'" :class="{ active: vocabularySection === 'plans' }" @click="setVocabularySection('plans')">学习设置</button>
            <button type="button" role="tab" :aria-selected="vocabularySection === 'notebook'" :class="{ active: vocabularySection === 'notebook' }" @click="setVocabularySection('notebook')">生词本</button>
            <button type="button" role="tab" :aria-selected="vocabularySection === 'statistics'" :class="{ active: vocabularySection === 'statistics' }" @click="setVocabularySection('statistics')">统计</button>
          </nav>
          <VocabularyLearning v-if="vocabularySection === 'learning'" @create-plan="setVocabularySection('plans')" @session="vocabularySession = $event" />
          <VocabularyPlans v-else-if="vocabularySection === 'plans'" embedded />
          <VocabularyNotebook v-else-if="vocabularySection === 'notebook'" :key="userInfo?.userId" :student-id="selectedStudent?.id || ''" :fetcher="apiFetch" />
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
          @teacher-portal="handlePortalSwitch('teacher')"
          @logout="handleLogout"
        />
      </div>
    </template>

    <Transition name="toast">
      <div v-if="showNoStudentTip" class="no-student-tip">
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

    <LoginDialog role="student" />
    <ChangePasswordDialog :visible="showChangePassword" @close="showChangePassword = false" />
    <StudentSelector @confirm="handleStudentSelected" />
    <ToastDisplay />
  </PortalShell>
</template>

<script setup lang="ts">
import { computed, ref, watch, nextTick } from 'vue'
import type { SharedStudent } from '@shared/composables/useStudentContext'
import ListeningCalendar from '@shared/components/data/ListeningCalendar.vue'
import VocabularyNotebook from '@shared/components/data/VocabularyNotebook.vue'
import EmendaWorkspace from '@shared/components/data/EmendaWorkspace.vue'
import PortalShell from '@shared/components/layout/PortalShell.vue'
import ProfilePanel from '@shared/components/layout/ProfilePanel.vue'
import LoginLanding from '@shared/components/layout/LoginLanding.vue'
import UploadZone from '@shared/components/data/UploadZone.vue'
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
  showLogin, isRestoringSession, restoreSession, navigateToPortal, pendingAction, isTeacher, logout, selectStudent,
} = useAuth()
const { showToast } = useToast()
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
const vocabularySession = ref(false)
const showChangePassword = ref(false)
const showNoStudentTip = ref(false)
const tipDismissed = ref(false)
const processingListRef = ref<InstanceType<typeof RecordList> | null>(null)
const processingCount = computed(() => processingListRef.value?.totalCount ?? 0)
const processingSectionRef = ref<HTMLElement | null>(null)
const uploadZoneRef = ref<InstanceType<typeof UploadZone> | null>(null)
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
  if (!link || !isLoggedIn.value || restoringForLink) return false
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

const setVocabularySection = (section: VocabularySection) => {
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

const handleUploadSuccess = () => {
  showToast('上传成功', 'success', 2000)
  processingListRef.value?.refresh()
}

const handleViewProcessing = () => {
  processingListRef.value?.refresh()
  processingSectionRef.value?.scrollIntoView({ behavior: 'smooth', block: 'start' })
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

watch(isLoggedIn, (newVal) => {
  // Any sign-out (explicit or an expired session) starts the next login on 错题.
  if (!newVal) {
    activeTab.value = 'mistakes'
    tabBeforeTutor.value = 'mistakes'
    return
  }
  if (applyStudentLink()) return
  const action = pendingAction.value
  if (action === 'upload') {
    activeTab.value = 'mistakes'
    nextTick(() => uploadZoneRef.value?.triggerPendingUpload?.())
  } else if (action === 'view-list') {
    activeTab.value = 'mistakes'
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
.mistake-capture {
  position: relative;
  padding: 18px;
  overflow: hidden;
}

.mistake-capture-head {
  display: flex;
  align-items: flex-start;
  justify-content: space-between;
  gap: 18px;
  margin-bottom: 14px;
}

.mistake-capture-kicker {
  font-family: var(--font-mono);
  font-size: 9px;
  letter-spacing: 0.13em;
  color: var(--color-text-muted);
}

.mistake-capture-head h2 {
  margin-top: 5px;
  font-family: var(--font-display);
  font-size: 21px;
  font-weight: 600;
  letter-spacing: 0.03em;
}

.mistake-capture-head p {
  margin-top: 4px;
  font-size: 11.5px;
  line-height: 1.65;
  color: var(--color-text-tertiary);
}

.mistake-capture-seal {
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

.mistake-capture :deep(.upload-zone-wrapper) {
  width: 100%;
  max-width: none;
}

.mistake-capture :deep(.upload-zone) {
  width: 100%;
  height: 156px;
  min-height: 156px;
  border-radius: var(--radius-md);
  background: color-mix(in srgb, var(--color-surface) 65%, transparent);
}

.mistake-capture :deep(.upload-content) {
  flex-direction: row;
  gap: 15px;
  padding: 20px;
}

.mistake-capture :deep(.upload-icon) {
  width: 34px;
  height: 34px;
}

.mistake-capture :deep(.upload-text) {
  display: flex;
  flex-direction: column;
  align-items: flex-start;
  gap: 3px;
  text-align: left;
  font-size: 13px;
  line-height: 1.5;
}

.mistake-capture :deep(.upload-hint) {
  display: block;
  margin: 0;
  font-size: 10.5px;
  line-height: 1.55;
}

.mistake-capture :deep(.upload-hint.desktop-only) {
  display: none;
}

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

.workspace-section-count {
  margin-left: 8px;
  font-family: var(--font-mono);
  font-size: 11px;
  font-weight: 400;
  letter-spacing: 0;
  color: var(--color-text-muted);
}

.workspace-section-head p {
  margin-top: 3px;
  font-size: 11px;
  color: var(--color-text-muted);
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

@media (max-width: 1023px) {
  .mistake-capture {
    padding: 15px;
  }

  .mistake-capture-head h2 {
    font-size: 19px;
  }

  .mistake-capture :deep(.upload-zone) {
    min-height: 108px;
  }
}
</style>
