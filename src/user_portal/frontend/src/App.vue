<template>
  <WorksheetUploadGuide v-if="guideVisible && guidePage === 'worksheet-upload'" />
  <BookScreeningGuide v-else-if="guideVisible" />
  <PortalShell
    v-else
    v-slot="{ requestPortalSwitch }"
    role="student"
    role-name="学生"
    role-en="STUDENT"
    :user-name="'学生账号'"
    :account="userInfo?.username || ''"
    :account-id="userInfo?.userId || ''"
    :auth-token="authToken"
    :tabs="tabs"
    :active-tab="activeTab"
    :refresh-page="refreshPage"
    :update-deferred="activeTab === 'tutor' || vocabularySession || examDraft || !!worksheetDraft.length || !!worksheetSubmission"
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
      :description="guidePage ? `登录后将打开《${guideTitle}》。` : '整理错题、完成作业，看见每天的进步。'"
      :restoring="isRestoringSession"
      @login="showLogin()"
    />

    <div v-else-if="studentLanding !== 'ready'" class="ip-page">
      <section v-if="landingMessage" class="ip-panel access-message" role="status">
        <h2>{{ landingMessage }}</h2>
        <p v-if="studentLanding === 'noLinkedLearner'">关联学生档案后即可使用学生功能。</p>
        <p v-else>{{ studentLanding === 'noAccess' ? '当前账号尚未关联学生，也未开通教师权限。' : '你仍处于登录状态，可以重新检查。' }}</p>
        <button v-if="studentLanding === 'noLinkedLearner'" type="button" @click="enterTeacherPortal()">进入教师端</button>
        <button v-if="studentLanding !== 'noAccess'" type="button" @click="retryStudentLanding()">重试</button>
        <button type="button" @click="logout(); showLogin()">切换账号</button>
      </section>
    </div>

    <template v-else>
      <section v-if="activeTab === 'mistakes'" class="ip-page collection-header">
        <div class="page-overline"><span class="cn">收录</span><span lang="en">COLLECTION</span></div>
        <div class="collection-switch" role="group" aria-label="收录分类">
          <button type="button" :aria-pressed="collection === 'book'" @click="collection = 'book'">
            <svg viewBox="0 0 24 24" aria-hidden="true"><path d="M5 19V5a2 2 0 0 1 2-2h12v18H7a2 2 0 1 1 0-4h12M10 3v8l2.5-2 2.5 2V3"/></svg>
            错题本
          </button>
          <button type="button" :aria-pressed="collection === 'exams'" @click="collection = 'exams'">
            <svg viewBox="0 0 24 24" aria-hidden="true"><path d="M3 7V5a2 2 0 0 1 2-2h5l2 3h7a2 2 0 0 1 2 2v10a2 2 0 0 1-2 2H5a2 2 0 0 1-2-2ZM3 10h18"/></svg>
            考试档案
          </button>
        </div>
      </section>
      <ExamArchive v-if="selectedStudent && ((activeTab === 'mistakes' && collection === 'exams') || examDraft)"
        v-show="activeTab === 'mistakes' && collection === 'exams'"
        :key="selectedStudent.id" ref="exams" :student-id="selectedStudent.id" :fetcher="apiFetch"
        @review="openExamReview" @draft="examDraft = $event" />
      <button v-else-if="activeTab === 'mistakes' && collection === 'exams'" class="ip-panel" @click="openStudentSelector">选择学生后查看考试档案</button>
      <MistakeBook ref="mistakes" v-if="workspaceMounted" v-show="activeTab === 'mistakes' && collection === 'book'" :key="userInfo?.userId"
        :student-id="selectedStudent?.id || ''" :session-key="`${userInfo?.userId || ''}:${authToken || ''}`"
        :fetcher="apiFetch" hide-overline @reupload="startResubmission">
        <template #select-student>
          <button v-if="!selectedStudent" class="ip-panel select-for-upload" @click="openStudentSelector">选择学生后上传错题</button>
        </template>
        <template #upload="{ files, busy, percent, uploadStatus, admission, error, change, submit }">
          <WorksheetPhotoUpload :key="selectedStudent?.id" ref="capture" v-model:draft="worksheetDraft" :files="files" :busy="busy" :percent="percent" :upload-status="uploadStatus"
            :receipt="admission" :error="error" @change="change" @submit="submitWorksheet(submit)" />
        </template>
        <template #processing="{ jobs, page, openJob, startJob, startingIds, listing, listError, hasMore, loadMore, options }">
          <RecordList ref="uploads" category="pending" embedded compact-empty
            :can-upload="!!options?.canUpload" :can-start="!!options?.canStart" :starting-extractions="startingIds"
            :extraction-page="page" :extraction-jobs="jobs" :extraction-loading="listing" :extraction-error="!!listError"
            :more-extractions="hasMore" @upload-statuses="uploadStatuses = $event"
            @open-extraction="openJob" @start-extraction="startJob" @more-extractions="loadMore"
            @reupload="startResubmission" @need-select-student="openStudentSelector" />
        </template>
        <template #archive="{ revision, headingId }">
          <RecordList ref="archive" :key="revision" category="mistake" :archive-heading-id="headingId" embedded compact-empty
            @open-exam="openSourceExam" @need-select-student="openStudentSelector" />
        </template>
      </MistakeBook>

      <div v-if="activeTab === 'homework'" class="ip-page">
        <div class="page-overline">
          <span class="cn">作业与批阅</span>
          <span lang="en">HOMEWORK</span>
        </div>
        <RecordList ref="homework"
          category="homework"
          embedded
          @need-select-student="openStudentSelector"
        />
      </div>

      <div v-else-if="activeTab === 'daily'" ref="vocabPageRef" class="ip-page" :class="{ 'is-session': desktop && dailyModule === 'vocabulary' && vocabularySession }">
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
            <button type="button" role="tab" :aria-selected="vocabularySection === 'plans'" :class="{ active: vocabularySection === 'plans' }" @click="setVocabularySection('plans')">学习计划</button>
            <button type="button" role="tab" :aria-selected="vocabularySection === 'statistics'" :class="{ active: vocabularySection === 'statistics' }" @click="setVocabularySection('statistics')">统计</button>
          </nav>
          <VocabularyLearning :key="userInfo?.userId" v-if="vocabularySection === 'learning'" @create-plan="setVocabularySection('plans', true)" @session="vocabularySession = $event" />
          <div v-else-if="vocabularySection === 'plans'" :key="`plan:${userInfo?.userId}:${selectedStudent?.id}`" class="plan-settings">
            <VocabularyPlans :initial-edit="openScopeEditor" />
            <StudentNotebook v-if="selectedStudent" :student-id="selectedStudent.id" :fetcher="apiFetch" @session="vocabularySession = $event" />
          </div>
          <VocabularyStats v-else embedded />
        </section>
      </div>

      <AiTutor
        v-else-if="activeTab === 'tutor'"
        :key="tutorSessionKey || 'no-student'"
        :session-key="tutorSessionKey"
        :tutor="tutor"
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
          role-name="学生"
          role-label="学生"
          :user-name="'学生账号'"
          :account="userInfo?.username || ''"
          :auth-method="userInfo?.authMethod || ''"
          :students="students"
          :current-student-id="selectedStudent?.id || null"
          :show-teacher-entry="dualPortalAccess"
          guide-url="/guides/index.html"
          @teacher-portal="requestPortalSwitch('teacher')"
          @open-students="openStudentSelector"
          @select-student="selectProfileStudent"
          @change-password="showChangePassword = true"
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

    <LoginDialog role="student" :stay-on-site="!!guidePage || !!pendingLink" />
    <ChangePasswordDialog :visible="showChangePassword" @close="showChangePassword = false" />
    <StudentSelector />
    <ToastDisplay />
  </PortalShell>
</template>

<script setup lang="ts">
import { computed, defineAsyncComponent, ref, shallowRef, watch, nextTick } from 'vue'
import ListeningCalendar from '@shared/components/data/ListeningCalendar.vue'
import StudentNotebook from './components/StudentNotebook.vue'
import WorksheetPhotoUpload from './components/WorksheetPhotoUpload.vue'
import ExamArchive from './components/ExamArchive.vue'
import MistakeBook from '@shared/components/data/MistakeBook.vue'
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
import { pendingTutorExecution, useAiTutor } from './composables/useAiTutor'
import { currentGuide, useAuth } from './composables/useAuth'
import { useMistakeBadge } from './composables/useMistakeBadge'
import { useHomeworkBadge } from './composables/useHomeworkBadge'
import { useLinkedHomework } from './composables/useLinkedHomework'
import { parseStudentLink, stripStudentLink, type StudentLink } from '@shared/utils/studentLink'
import { fetchLoginQuote, landingTitleLines } from '@shared/utils/loginQuote'
import { useToast } from '@shared/composables/useToast'
import { DESKTOP_QUERY, useMediaQuery } from '@shared/composables/useMediaQuery'

type TabId = 'tutor' | 'mistakes' | 'homework' | 'daily' | 'me'
type VocabularySection = 'learning' | 'plans' | 'statistics'
type DailyModule = 'vocabulary' | 'listening'

// The sign-in line comes from the rotation pool (ADR-0030); the default stays when the pool is empty or unreachable.
const DEFAULT_LANDING_TITLE = '把每一次订正，\n都变成下一次的底气。'
// Empty until the pool answers (at most ~2 s), so the default never flashes before a pooled line.
const landingTitle = ref('')
let landingQuoteRequested = false

// 答疑 leads the navigation; sign-in still lands on 错题.
const baseTabs = [
  { id: 'tutor', label: '答疑', icon: 'tutor' },
  { id: 'mistakes', label: '收录', icon: 'mistakes' },
  { id: 'homework', label: '作业', icon: 'homework' },
  { id: 'daily', label: '日常', icon: 'daily' },
  { id: 'me', label: '我的', icon: 'me' },
]

const {
  apiFetch, isLoggedIn, userInfo, authToken, hasStudent, students, selectedStudent, openStudentSelector,
  showLogin, isRestoringSession, restoreSession, studentLanding, dualPortalAccess, retryStudentLanding, enterTeacherPortal, pendingAction, logout, selectStudent,
} = useAuth()
const landingMessage = computed(() => ({
  ready: '', checking: '',
  noAccess: '当前账号暂无可用站点',
  noLinkedLearner: '学生端已开通，尚未关联学生',
  lookupFailed: '暂时无法确认站点权限',
  switchFailed: '暂时无法进入教师站',
})[studentLanding.value])
const { showToast } = useToast()
const capture = ref<InstanceType<typeof WorksheetPhotoUpload> | null>(null)
const worksheetDraft = shallowRef<File[]>([])
const collection = ref<'book' | 'exams'>('book')
const exams = ref<InstanceType<typeof ExamArchive> | null>(null)
const examDraft = ref(false)
const worksheetSubmission = shallowRef<Promise<void>>()
watch([isLoggedIn, () => userInfo.value?.userId, () => selectedStudent.value?.id], () => {
  worksheetDraft.value = []
  collection.value = 'book'
  examDraft.value = false
  worksheetSubmission.value = undefined
}, { flush: 'sync' })
// A task created in 考试档案 waits for its start in 上传记录, so read that list again when the learner returns to it.
watch(collection, section => { if (section === 'book') void mistakes.value?.refreshUploads() })

async function submitWorksheet(submit: () => Promise<void>) {
  if (worksheetSubmission.value) return
  // Keep the workspace alive across tab navigation until it receives the admission result.
  const submission = submit()
  worksheetSubmission.value = submission
  try { await submission }
  finally { if (worksheetSubmission.value === submission) worksheetSubmission.value = undefined }
}

function startResubmission(status: string) {
  if (capture.value) capture.value.startResubmission(status)
  else showToast('错题分析服务暂不可用，请稍后再试。', 'warning')
}
const desktop = useMediaQuery(DESKTOP_QUERY)

// 作业 badge: tasks waiting for the student to submit. The mounted homework page publishes it
// from its list response, so only login/student changes away from that page need a count query.
const { pendingCount: homeworkBadge, refreshHomeworkBadge } = useHomeworkBadge()

const activeTab = ref<TabId>('mistakes')

const mistakes = ref<InstanceType<typeof MistakeBook> | null>(null)
const uploads = ref<InstanceType<typeof RecordList> | null>(null)
const archive = ref<InstanceType<typeof RecordList> | null>(null)
const homework = ref<InstanceType<typeof RecordList> | null>(null)
async function refreshMistakes() {
  if (collection.value === 'exams') { await exams.value?.refresh(); return }
  await Promise.all([mistakes.value?.refreshUploads(), uploads.value?.refreshPage(), archive.value?.refreshPage()])
}
const refreshPage = computed(() => activeTab.value === 'mistakes' ? refreshMistakes
  : activeTab.value === 'homework' ? homework.value?.refreshPage : undefined)

const workspaceMounted = computed(() => activeTab.value === 'mistakes' || !!worksheetSubmission.value)
const { count: mistakeBadge, uploadStatuses } = useMistakeBadge(
  () => isLoggedIn.value && studentLanding.value === 'ready' ? selectedStudent.value?.id : undefined,
  () => userInfo.value?.userId, workspaceMounted, apiFetch,
)

const tabs = computed(() => baseTabs.map(tab => ({
  ...tab,
  badgeDescription: tab.id === 'mistakes' && mistakeBadge.value ? `${mistakeBadge.value} 条上传记录处理失败` : undefined,
  badge: tab.id === 'mistakes' ? mistakeBadge.value : tab.id === 'homework' ? homeworkBadge.value : undefined,
})))
const tabBeforeTutor = ref<TabId>('mistakes')
const tutorSessionKey = computed(() => isLoggedIn.value && studentLanding.value === 'ready' && selectedStudent.value && userInfo.value
  ? `${userInfo.value.userId}:${selectedStudent.value.id}` : null)
const tutor = useAiTutor(tutorSessionKey, apiFetch, computed(() => selectedStudent.value?.id || null))
watch([activeTab, tutorSessionKey], ([tab, session], [previous]) => {
  if (tab !== 'tutor' && previous !== 'tutor') return
  if (tab !== 'tutor') tutor.leavePage()
  // Track which page was visible independently of turns still running in the background.
  window.history?.replaceState({ ...window.history.state, tutorSession: tab === 'tutor' ? session : null }, '')
}, { flush: 'sync' })
const dailyModule = ref<DailyModule>('vocabulary')
const vocabularySection = ref<VocabularySection>('learning')
const vocabularySession = ref(false)
const guidePage = currentGuide()
const guideTitle = guidePage === 'worksheet-upload' ? '上传错题并收录到错题本' : '用单词筛查整理生词本'
const WorksheetUploadGuide = defineAsyncComponent(() => import('./components/WorksheetUploadGuide.vue'))
const guideVisible = computed(() => guidePage && isLoggedIn.value && ['ready', 'noAccess', 'noLinkedLearner'].includes(studentLanding.value))
const BookScreeningGuide = defineAsyncComponent(() => import('./components/BookScreeningGuide.vue'))
const showChangePassword = ref(false)
const showNoStudentTip = ref(false)
const tipDismissed = ref(false)
const vocabPageRef = ref<HTMLElement | null>(null)

// A student link (?go=...) lands once, after signing in when needed. The parameters are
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
  if (link.go === 'worksheet-upload') {
    collection.value = 'book'
    activeTab.value = 'mistakes'
    return true
  }
  if (link.go === 'homework') {
    linkedHomeworkId.value = link.id ?? null
    activeTab.value = 'homework'
    return true
  }
  vocabularySession.value = false
  activeTab.value = 'daily'
  if (link.go === 'book-screening') {
    dailyModule.value = 'vocabulary'
    vocabularySection.value = 'plans'
    void nextTick(() => {
      const card = document.getElementById('book-screening')
      card?.focus({ preventScroll: true })
      card?.scrollIntoView({ block: 'center' })
    })
  } else {
    dailyModule.value = link.go
  }
  return true
}

void restoreSession().finally(() => {
  restoringForLink = false
  if (applyStudentLink() || !tutorSessionKey.value || activeTab.value !== 'mistakes') return
  const session = window.history?.state?.tutorSession
  const student = students.value.find(item => `${userInfo.value?.userId}:${item.id}` === session)
  if (student && pendingTutorExecution(session)) {
    if (student.id !== selectedStudent.value?.id) selectStudent(student)
    activeTab.value = 'tutor'
  }
})

const setTab = (tab: string) => {
  if (!isLoggedIn.value) {
    showLogin()
    return
  }
  if (tab === 'tutor' && activeTab.value !== 'tutor') tabBeforeTutor.value = activeTab.value
  if (tab === 'mistakes' && activeTab.value !== 'mistakes') collection.value = 'book'
  // 听课文 resumes the remembered lesson on mount; unlock audio inside this tap so phones allow it.
  if (tab === 'daily' && dailyModule.value === 'listening') unlockTextbookAudio()
  activeTab.value = tab as TabId
}

async function openSourceExam(id: string) {
  collection.value = 'exams'
  await nextTick()
  await exams.value?.openById(id)
}

async function openExamReview(job: string) {
  collection.value = 'book'
  await nextTick()
  // The exam card read its own status, so read the upload list again: a stale active row would otherwise refuse to open a finished task.
  await mistakes.value?.refreshUploads()
  mistakes.value?.openUpload(job)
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
watch(() => [isLoggedIn.value, studentLanding.value, selectedStudent.value?.id] as const, () => {
  if (!guidePage && (!isLoggedIn.value || (studentLanding.value === 'ready' && activeTab.value !== 'homework'))) void refreshHomeworkBadge()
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
    collection.value = 'book'
    activeTab.value = 'mistakes'
  }
})

const dismissTip = () => {
  showNoStudentTip.value = false
  tipDismissed.value = true
}

</script>

<style scoped>
/* The switch shares a row with the page label and fills the row on phones. */
.collection-header { flex-direction: row; align-items: center; justify-content: space-between; margin-bottom: 18px; }
.collection-switch {
  display: grid;
  grid-template-columns: repeat(2, minmax(0, 1fr));
  gap: 4px;
  width: 100%;
  max-width: 258px;
  padding: 4px;
  border: 1px solid var(--color-border-subtle);
  border-radius: var(--radius-full);
  background: var(--color-surface-subtle);
}
.collection-switch button {
  display: flex;
  align-items: center;
  justify-content: center;
  gap: 7px;
  min-height: 38px;
  padding: 0 8px;
  border: 0;
  border-radius: var(--radius-full);
  background: transparent;
  color: var(--color-text-tertiary);
  font: 500 14px/1 var(--font-sans);
  letter-spacing: 0.04em;
  cursor: pointer;
  transition: color 0.2s var(--ease-out-quart), background-color 0.2s var(--ease-out-quart), box-shadow 0.2s var(--ease-out-quart);
}
.collection-switch svg {
  width: 17px;
  height: 17px;
  fill: none;
  stroke: currentColor;
  stroke-width: 1.7;
  stroke-linejoin: round;
  stroke-linecap: round;
}
.collection-switch button:hover { color: var(--color-text-primary); }
.collection-switch button[aria-pressed=true] {
  color: var(--color-brand);
  background: var(--color-surface-elevated);
  font-weight: 600;
  box-shadow: 0 1px 2px rgba(32, 43, 38, 0.08), 0 0 0 1px var(--color-border-subtle);
}
.collection-switch button:focus-visible { outline: 2px solid var(--color-brand); outline-offset: 1px; }
@media (max-width: 500px) {
  .collection-header { margin-bottom: 14px; }
  .collection-header .page-overline { display: none; }
  .collection-switch { max-width: none; }
}
@media (prefers-reduced-motion: reduce) { .collection-switch button { transition: none; } }
:global(.portal-view:has(.mistake-book > .extraction-dialog[open]) .collection-header) { display: none; }
.plan-settings { display: grid; gap: 14px; }

.access-message { width: 100%; max-width: 32rem; margin-inline: auto; padding: 24px; }
.access-message h2 { font-size: 20px; }
.access-message p { margin: 12px 0 20px; color: var(--color-text-secondary); }
.access-message button { padding: 10px 16px; margin-right: 10px; border: 1px solid var(--color-border); border-radius: var(--radius-md); background: var(--color-surface-elevated); color: var(--color-text-primary); cursor: pointer; }
.access-message button:first-of-type { background: var(--color-brand); color: var(--color-surface-elevated); }



.vocabulary-area,
.listening-area {
  width: 100%;
  display: flex;
  flex-direction: column;
  gap: 14px;
}
/* The area's own gap spaces the check-in strip from the textbook picker, as on 背单词. */
.listening-area > .listening-calendar { margin-bottom: 6px; }

@media (min-width: 1024px) {
  .ip-page:has(.vocabulary-area) > .daily-modules { max-width: none; }
  :global(.portal-view:has(.vocabulary-area)) { padding-block: clamp(14px, 2.5vh, 28px); }
  :global(.portal-view:has(.ai-tutor.is-inline)) { padding: 8px clamp(20px, 2vw, 32px) 16px; }
}

/* Desktop study session: the card fills the content area; the heading and section tabs step aside. */
.ip-page.is-session { height: 100%; }
.ip-page.is-session > :not(.vocabulary-area),
.ip-page.is-session .vocabulary-tabs { display: none; }
.ip-page.is-session .plan-settings > :deep(:not(.notebook-page)),
.ip-page.is-session :deep(.notebook-page > :not(.screening)) { display: none; }
.ip-page.is-session .vocabulary-area { flex: 1; min-height: 0; }
.ip-page.is-session .plan-settings,
.ip-page.is-session :deep(.notebook-page),
.ip-page.is-session :deep(.screening),
.ip-page.is-session :deep(.screening > .learning),
.ip-page.is-session .vocabulary-area > .learning { display: flex; flex: 1; min-height: 0; flex-direction: column; }

.ip-page.is-session :deep(.screening),
.ip-page.is-session :deep(.notebook-page) { padding: 0; margin: 0; border: 0; background: transparent; }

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
