<template>
  <main v-if="mcpPage && isLoggedIn && (studentLanding === 'ready' || studentLanding === 'mcpOnly')">
    <WorkspaceStatus v-if="workspaceState !== 'ready'" :state="workspaceState" />
    <McpAuthorization v-else :key="userInfo?.userId" :account="userInfo?.username"
      :students="studentLanding === 'mcpOnly' ? undefined : students" :fetcher="apiFetch" :current="selectedStudent?.id || ''"
      @teacher="enterTeacherPortal()" @switch="logout(); showLogin()" />
  </main>
  <WorksheetUploadGuide v-else-if="guideVisible && guidePage === 'worksheet-upload'" />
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
    :student-sub="currentGrade"
    :can-switch="students.length > 1"
    :student-menu-open="showStudentSelector"
    :immersive="workspaceState === 'ready' && isLoggedIn && !desktop && (activeTab === 'tutor' || activeTab === 'daily' && vocabularySession)"
    @select="setTab"
    @students="openStudentSelector"
    @logout="handleLogout"
  >
    <LoginLanding
      v-if="!isLoggedIn"
      :overline="LANDING.overline"
      :title="mcpPage ? '授权智能助手' : landingTitle"
      :description="mcpPage ? '登录后输入助手提供的配对码，选择学生并确认只读权限。' : guidePage ? `登录后将打开《${guideTitle}》。` : LANDING.description"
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

    <WorkspaceStatus v-else-if="workspaceState !== 'ready'" :state="workspaceState" />

    <template v-else>
      <AgentQuestions v-if="selectedStudent && activeTab === 'mistakes'"
        :key="[userInfo?.userId, selectedStudent.id, authToken].join(':')"
        :student-id="selectedStudent.id" :name="selectedStudent.name" :fetcher="apiFetch" :launch="agentLaunch" />
      <CollectionHeader v-if="activeTab === 'mistakes'" v-model="collection" />
      <template v-if="activeTab === 'mistakes' && collection === 'reports'">
        <button v-if="!selectedStudent" class="ip-panel" type="button" @click="openStudentSelector">选择学生后查看学情分析</button>
        <AnalysisReports v-else ref="reports" :key="[userInfo?.userId, selectedStudent.id, authToken].join(':')"
          :student-id="selectedStudent.id" :fetcher="apiFetch" />
      </template>
      <ExamArchive v-if="selectedStudent && ((activeTab === 'mistakes' && collection === 'exams') || examDraft)"
        v-show="activeTab === 'mistakes' && collection === 'exams'"
        :key="[userInfo?.userId, selectedStudent.id].join(':')" ref="exams" :student-id="selectedStudent.id" :fetcher="apiFetch"
        @review="openExamReview" @draft="examDraft = $event" />
      <button v-else-if="activeTab === 'mistakes' && collection === 'exams'" class="ip-panel" @click="openStudentSelector">选择学生后查看考试档案</button>
      <MistakeBook ref="mistakes" v-if="workspaceMounted" v-show="activeTab === 'mistakes' && collection === 'book'" :key="userInfo?.userId"
        :student-id="selectedStudent?.id || ''" :session-key="`${userInfo?.userId || ''}:${authToken || ''}`"
        :fetcher="apiFetch" hide-overline @reupload="startResubmission">
        <template #select-student>
          <button v-if="!selectedStudent" class="ip-panel select-for-upload" @click="openStudentSelector">选择学生后上传错题</button>
        </template>
        <template #upload="{ files, busy, percent, uploadStatus, admission, error, change, submit, duplicates, confirmReuse }">
          <WorksheetPhotoUpload :key="selectedStudent?.id" ref="capture" v-model:draft="worksheetDraft" :files="files" :busy="busy" :percent="percent" :upload-status="uploadStatus"
            :duplicates="duplicates" @confirm-reuse="confirmReuse" @open-existing="worksheetArchive?.openById($event)"
            :receipt="admission" :error="error" @change="change" @submit="submitWorksheet(submit)" />
        </template>
        <template #processing="{ openWorksheet, archiveRefresh, options }">
          <WorksheetArchive ref="worksheetArchive" v-if="selectedStudent && options?.enabled && options.worksheetArchives" :key="selectedStudent.id"
            :student-id="selectedStudent.id" :fetcher="apiFetch" :revision="archiveRefresh" @open="openWorksheet" />
          <RecordList v-show="uploads?.totalCount" ref="uploads" category="pending" embedded compact-empty
            :extraction-jobs="[]" @upload-statuses="uploadStatuses = $event"
            @reupload="startResubmission" @need-select-student="openStudentSelector" />
        </template>
        <template #archive="{ revision }">
          <RecordList ref="archive" :key="revision" category="mistake" embedded compact-empty @open-exam="openSourceExam" @need-select-student="openStudentSelector" />
        </template>
      </MistakeBook>

      <PracticeTask v-if="practiceLink && selectedStudent?.id===practiceLink.studentId" :id="practiceLink.id"
        :student-id="practiceLink.studentId" :fetcher="apiFetch" @close="practiceLink=null" />
      <div v-if="activeTab === 'homework'" class="ip-page" :class="{ 'rizhi-page': rizhi }">
        <RizhiPageHead v-if="rizhi" eyebrow="作业与批阅" eyebrow-en="HOMEWORK" title="作业"
          :sub="homeworkHint" />
        <div v-else class="page-overline">
          <h1 class="cn">作业与批阅</h1>
          <span lang="en">HOMEWORK</span>
        </div>
        <RecordList ref="homework"
          category="homework"
          embedded
          @need-select-student="openStudentSelector"
        />
      </div>

      <div v-else-if="activeTab === 'daily'" ref="vocabPageRef" class="ip-page" :class="{ 'is-session': desktop && dailyModule === 'vocabulary' && vocabularySession, 'rizhi-page': rizhi, 'rizhi-daily': rizhiAside }">
        <RizhiPageHead v-if="rizhi" eyebrow="学习手记" eyebrow-en="DAILY JOURNAL" compact sub="学贵有恒，今天也积累一点。">
          {{ greeting }}<template v-if="selectedStudent?.name">，<mark>{{ selectedStudent.name }}</mark></template>
        </RizhiPageHead>
        <div v-else class="page-overline">
          <h1 class="cn">每日学习</h1>
          <span lang="en">DAILY</span>
        </div>
        <DailyModules :active="dailyModule" @select="setDailyModule" />
        <section v-if="dailyModule === 'listening'" class="listening-area" aria-label="听课文">
          <ListeningCalendar :student-id="selectedStudent?.id || ''" :fetcher="apiFetch" />
          <TextbookAudio />
        </section>
        <section v-else class="vocabulary-area" aria-label="背单词">
          <nav v-glide="'line'" class="vocabulary-tabs" role="tablist" aria-label="词汇功能" @keydown="moveVocabularyTab">
            <button type="button" role="tab" :tabindex="vocabularySection === 'learning' ? 0 : -1" :aria-selected="vocabularySection === 'learning'" :class="{ active: vocabularySection === 'learning' }" @click="setVocabularySection('learning')">今日</button>
            <button type="button" role="tab" :tabindex="vocabularySection === 'plans' ? 0 : -1" :aria-selected="vocabularySection === 'plans'" :class="{ active: vocabularySection === 'plans' }" @click="setVocabularySection('plans')">学习计划</button>
            <button type="button" role="tab" :tabindex="vocabularySection === 'statistics' ? 0 : -1" :aria-selected="vocabularySection === 'statistics'" :class="{ active: vocabularySection === 'statistics' }" @click="setVocabularySection('statistics')">统计</button>
          </nav>
          <VocabularyLearning :key="userInfo?.userId" v-if="vocabularySection === 'learning'" @create-plan="setVocabularySection('plans', true)" @session="vocabularySession = $event" />
          <div v-else-if="vocabularySection === 'plans'" :key="`plan:${userInfo?.userId}:${selectedStudent?.id}`" class="plan-settings">
            <VocabularyPlans :initial-edit="openScopeEditor" @learn="setVocabularySection('learning')" />
            <StudentNotebook v-if="selectedStudent" :student-id="selectedStudent.id" :fetcher="apiFetch" @session="vocabularySession = $event" />
          </div>
          <VocabularyStats v-else @learn="setVocabularySection('learning')" />
        </section>
        <RizhiDailyAside v-if="rizhiAside" class="rizhi-daily-aside" :student-id="selectedStudent?.id || ''"
          :student-name="selectedStudent?.name || ''" :student-sub="currentGrade"
          :can-switch="students.length > 1" @students="openStudentSelector" @homework="openHomeworkFromAside" />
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

      <div v-else-if="activeTab === 'me'" class="ip-page" :class="{ 'rizhi-page': rizhi }">
        <RizhiPageHead v-if="rizhi" eyebrow="学生账号" eyebrow-en="ACCOUNT" title="我的" sub="账号、学生与显示偏好" />
        <div v-else class="page-overline">
          <h1 class="cn">我的</h1>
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
        <McpGrants :key="userInfo?.userId" :students="students" :fetcher="apiFetch"
          :current="selectedStudent?.id || ''" />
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

    <LoginDialog role="student" :stay-on-site="mcpPage || !!guidePage || !!pendingLink" :login-copy="mcpLoginCopy" />
    <ChangePasswordDialog :visible="showChangePassword" @close="showChangePassword = false" />
    <StudentSelector />
    <ToastDisplay />
  </PortalShell>
</template>

<script setup lang="ts">
import { request as practiceRequest } from '@shared/components/practice/practice'
import { providePractice } from '@shared/components/practice/feed'
import { computed, defineAsyncComponent, ref, shallowRef, watch, nextTick } from 'vue'
import { useAgentContext } from '@shared/composables/useAgentContext'
import PortalShell from '@shared/components/layout/PortalShell.vue'
import LoginLanding from '@shared/components/layout/LoginLanding.vue'
import WorkspaceStatus from '@shared/components/layout/WorkspaceStatus.vue'
import { useWorkspace } from '@shared/composables/useWorkspace'
import { LANDING } from './landing'
import LoginDialog from '@shared/components/common/LoginDialog.vue'
import ChangePasswordDialog from '@shared/components/common/ChangePasswordDialog.vue'
import { studentGrades } from '@shared/utils/studentDisplay'
import StudentSelector from '@shared/components/data/StudentSelector.vue'
import ToastDisplay from '@shared/components/common/ToastDisplay.vue'
import { unlockTextbookAudio } from './composables/useTextbookAudio'
import { pendingTutorExecution, useAiTutor } from './composables/useAiTutor'
import { currentGuide, isMcpAuthorizationPage, useAuth } from './composables/useAuth'
import { useMistakeBadge } from './composables/useMistakeBadge'
import { useHomeworkBadge } from './composables/useHomeworkBadge'
import { useLinkedHomework } from './composables/useLinkedHomework'
import { parseStudentLink, stripStudentLink, type StudentLink } from '@shared/utils/studentLink'
import { vGlide } from '@shared/utils/glide'
import { fetchLoginQuote, landingTitleLines } from '@shared/utils/loginQuote'
import { useToast } from '@shared/composables/useToast'
import { DESKTOP_QUERY, useMediaQuery } from '@shared/composables/useMediaQuery'
import { usePortalSkin } from '@shared/composables/usePortalSkin'

const { state: workspaceState, start: startWorkspace, startWhenIdle: startWorkspaceWhenIdle, part } = useWorkspace(() => import('./workspace'))
const PracticeTask = part(m => m.PracticeTask)
const ListeningCalendar = part(m => m.ListeningCalendar)
const StudentNotebook = part(m => m.StudentNotebook)
const WorksheetPhotoUpload = part(m => m.WorksheetPhotoUpload)
const WorksheetArchive = part(m => m.WorksheetArchive)
const ExamArchive = part(m => m.ExamArchive)
const CollectionHeader = part(m => m.CollectionHeader)
const AgentQuestions = part(m => m.AgentQuestions)
const AnalysisReports = part(m => m.AnalysisReports)
const MistakeBook = part(m => m.MistakeBook)
const ProfilePanel = part(m => m.ProfilePanel)
const McpGrants = part(m => m.McpGrants)
const McpAuthorization = part(m => m.McpAuthorization)
const RecordList = part(m => m.RecordList)
const VocabularyStats = part(m => m.VocabularyStats)
const VocabularyPlans = part(m => m.VocabularyPlans)
const VocabularyLearning = part(m => m.VocabularyLearning)
const TextbookAudio = part(m => m.TextbookAudio)
const DailyModules = part(m => m.DailyModules)
const AiTutor = part(m => m.AiTutor)
const RizhiPageHead = part(m => m.RizhiPageHead)
const RizhiDailyAside = part(m => m.RizhiDailyAside)

type TabId = 'tutor' | 'mistakes' | 'homework' | 'daily' | 'me'
type VocabularySection = 'learning' | 'plans' | 'statistics'
type DailyModule = 'vocabulary' | 'listening'

// The sign-in line comes from the rotation pool (ADR-0030); the default stays when the pool is empty or unreachable.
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
  apiFetch, isLoggedIn, userInfo, authToken, hasStudent, students, selectedStudent, openStudentSelector, showStudentSelector,
  showLogin, isRestoringSession, restoreSession, studentLanding, dualPortalAccess, retryStudentLanding, enterTeacherPortal, pendingAction, logout, selectStudent,
} = useAuth()

const agentLaunch = useAgentContext('student', () => [
  authToken.value, userInfo.value?.userId, selectedStudent.value?.id, null, isRestoringSession.value,
])
const landingMessage = computed(() => ({
  ready: '', checking: '', mcpOnly: '',
  noAccess: '当前账号暂无可用站点',
  noLinkedLearner: '学生端已开通，尚未关联学生',
  lookupFailed: '暂时无法确认站点权限',
  switchFailed: '暂时无法进入教师站',
})[studentLanding.value])
const { showToast } = useToast()
const capture = ref<InstanceType<typeof WorksheetPhotoUpload> | null>(null)
const worksheetArchive = ref<InstanceType<typeof WorksheetArchive> | null>(null)
const worksheetDraft = shallowRef<File[]>([])
const collection = ref<'book' | 'exams' | 'reports'>('book')
const reports = ref<InstanceType<typeof AnalysisReports> | null>(null)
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
// 日知 skin: journal headings on the main pages and, on a wide desktop, a context column beside 日常.
const { skin } = usePortalSkin()
const rizhi = computed(() => skin.value === 'rizhi')
const wideDesktop = useMediaQuery('(min-width: 1280px)')
const rizhiAside = computed(() => rizhi.value && wideDesktop.value && !vocabularySession.value)
const greeting = computed(() => {
  const hour = new Date().getHours()
  return hour < 5 ? '夜深了' : hour < 11 ? '早上好' : hour < 13 ? '中午好' : hour < 18 ? '下午好' : '晚上好'
})

// 作业 badge: tasks waiting for the student to submit. The mounted homework page publishes it
// from its list response, so only login/student changes away from that page need a count query.
const practiceBadge = providePractice(() => isLoggedIn.value ? selectedStudent.value?.id : undefined, apiFetch, false)
const { pendingCount: homeworkBadge, refreshHomeworkBadge } = useHomeworkBadge()

const activeTab = ref<TabId>('mistakes')

const mistakes = ref<InstanceType<typeof MistakeBook> | null>(null)
const uploads = ref<InstanceType<typeof RecordList> | null>(null)
const archive = ref<InstanceType<typeof RecordList> | null>(null)
const homework = ref<InstanceType<typeof RecordList> | null>(null)
async function refreshMistakes() {
  if (collection.value === 'reports') { await reports.value?.refresh(); return }
  if (collection.value === 'exams') { await exams.value?.refresh(); return }
  await Promise.all([mistakes.value?.refreshUploads(), uploads.value?.refreshPage(), archive.value?.refreshPage()])
}
const refreshPage = computed(() => activeTab.value === 'mistakes' ? refreshMistakes
  : activeTab.value === 'homework' ? homework.value?.refreshPage : undefined)

// Keep the admission UUID, duplicate confirmations and page receipts with an unsaved selection.
const workspaceMounted = computed(() => activeTab.value === 'mistakes' || worksheetDraft.value.length > 0 || !!worksheetSubmission.value)
const { count: mistakeBadge, uploadStatuses } = useMistakeBadge(
  () => isLoggedIn.value && studentLanding.value === 'ready' ? selectedStudent.value?.id : undefined,
  () => userInfo.value?.userId, workspaceMounted, apiFetch,
)

// The hint is the line under the page title in the 明窗 top bar.
const tabHints: Record<string, string> = {
  tutor: '拍题或打字，老师一步步讲解',
  mistakes: '错题本、考试档案与学情分析',
  homework: '布置、提交与批阅',
  daily: '背单词、每日知识点与听课文',
  me: '账号、关联学生与外观',
}
const homeworkHint = computed(() => {
  const pending = homework.value?.pendingHomework
  return pending ? `当前范围内 ${pending} 项待提交` : tabHints.homework
})
const tabs = computed(() => baseTabs.map(tab => ({
  ...tab,
  hint: tab.id === 'homework' ? homeworkHint.value : tabHints[tab.id],
  badgeDescription: tab.id === 'mistakes' && mistakeBadge.value ? `${mistakeBadge.value} 条上传记录处理失败` : undefined,
  badge: tab.id === 'mistakes' ? mistakeBadge.value : tab.id === 'homework' ? homeworkBadge.value + practiceBadge.value : undefined,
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
const mcpPage = isMcpAuthorizationPage()
const mcpLoginCopy = mcpPage ? {
  subtitle: '登录后继续授权智能助手',
  contextTip: '请使用已关联学生的账号登录，教师账号也可以授权。',
} : undefined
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
const practiceLink = ref<{id:string;studentId:string}|null>(null)
const practiceUrl = new URLSearchParams(window.location.search)
let locator = practiceUrl.get('practice')
if (locator) {
  practiceUrl.delete('practice')
  window.history.replaceState(window.history.state,'',window.location.pathname+(practiceUrl.size?'?'+practiceUrl:'')+window.location.hash)
}
watch(() => [isLoggedIn.value, selectedStudent.value?.id], () => { practiceLink.value = null }, {flush:'sync'})
async function resolvePractice(token:string) {
  const owner = userInfo.value?.userId
  for (const student of students.value) {
    try {
      const task = await practiceRequest<{id:string}>({studentId:student.id,fetcher:apiFetch},'resolve',{token})
      if (!isLoggedIn.value || owner!==userInfo.value?.userId) return
      selectStudent(student)
      activeTab.value='homework'
      practiceLink.value={id:task.id,studentId:student.id}
      return
    } catch { /* A locator only resolves for the student who owns the paper. */ }
  }
  window.alert('无法打开此试卷，请检查登录账号或重新扫码。')
}
// A reload during a study session keeps the layer's own history entry (useBackToClose) without the layer.
// Step off it, or the first Back would seem to do nothing.
if (window.history?.state?.studyLayer) window.history.back()
// A failed chunk requires a reload. Keep the unopened destination on this history entry only.
function clearWorkspaceLink() {
  if (!window.history?.state?.workspaceLink) return
  const state = { ...window.history.state }
  delete state.workspaceLink
  window.history.replaceState(state, '')
}

watch(isLoggedIn, signedIn => {
  if (signedIn) return
  clearWorkspaceLink()
  pendingLink.value = null
  locator = null
})

let restoringForLink = true
const applyStudentLink = (): boolean => {
  if (!isLoggedIn.value || studentLanding.value !== 'ready' || restoringForLink) return false
  const link = pendingLink.value
  if (!locator && !link) return false
  if (workspaceState.value !== 'ready') {
    const workspaceLink = { owner: userInfo.value?.userId, link: link && { ...link }, locator }
    window.history.replaceState({ ...window.history.state, workspaceLink }, '')
    return true
  }
  clearWorkspaceLink()
  pendingLink.value = null
  if (locator) {
    const token=locator
    locator=null
    void resolvePractice(token)
    return true
  }
  if (!link) return false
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
  const saved = window.history?.state?.workspaceLink
  if (saved) {
    clearWorkspaceLink()
    if (!pendingLink.value && !locator && isLoggedIn.value && saved.owner === userInfo.value?.userId) {
      pendingLink.value = saved.link
      locator = saved.locator
    }
  }
  if (applyStudentLink() || !tutorSessionKey.value || activeTab.value !== 'mistakes') return
  const session = window.history?.state?.tutorSession
  const student = students.value.find(item => `${userInfo.value?.userId}:${item.id}` === session)
  if (student && pendingTutorExecution(session)) {
    if (student.id !== selectedStudent.value?.id) selectStudent(student)
    activeTab.value = 'tutor'
  }
})

// A returning visitor needs the signed-in pages at once; behind the sign-in page they load when it is idle.
if (isRestoringSession.value || isLoggedIn.value) void startWorkspace()
else startWorkspaceWhenIdle()
watch(isLoggedIn, signedIn => { if (signedIn) void startWorkspace() })
watch(workspaceState, state => { if (state === 'ready') applyStudentLink() })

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

// 日知 aside on 日常: 全部 opens the homework page, a task opens that task there.
const openHomeworkFromAside = (id: string | null) => {
  if (id) linkedHomeworkId.value = id
  setTab('homework')
}

async function openSourceExam(id: string) {
  collection.value = 'exams'
  await nextTick()
  await exams.value?.openById(id)
}

async function openExamReview(job: string) {
  collection.value = 'book'
  await nextTick()
  await mistakes.value?.refreshUploads()
  mistakes.value?.openUpload(job)
}

const openScopeEditor = ref(false)
const setVocabularySection = (section: VocabularySection, editScope = false) => {
  openScopeEditor.value = editScope
  vocabularySection.value = section
  nextTick(() => vocabPageRef.value?.scrollIntoView({ behavior: 'smooth', block: 'start' }))
}

// Arrow keys, Home and End move between the tabs, as their role promises; Tab leaves the row.
const moveVocabularyTab = (event: KeyboardEvent) => {
  // With a modifier the key belongs to the browser, such as Alt+Left for Back.
  if (event.ctrlKey || event.altKey || event.metaKey || event.shiftKey) return
  const tabs = Array.from((event.currentTarget as HTMLElement).querySelectorAll<HTMLElement>('[role="tab"]')), from = tabs.indexOf(event.target as HTMLElement)
  const to = ({ ArrowLeft: from - 1, ArrowRight: from + 1, Home: 0, End: tabs.length - 1 } as Record<string, number>)[event.key]
  if (from < 0 || to === undefined) return
  event.preventDefault()
  const tab = tabs[(to + tabs.length) % tabs.length]!
  tab.click(); tab.focus({ preventScroll: true })
}

const setDailyModule = (module: DailyModule) => {
  if (module === 'listening') unlockTextbookAudio()
  if (module !== 'vocabulary') vocabularySession.value = false
  dailyModule.value = module
}

const handleLogout = () => {
  logout()
}



const currentGrade = computed(() => selectedStudent.value ? studentGrades(students.value).get(selectedStudent.value.id) ?? '' : '')

const selectProfileStudent = (student: { id: string }) => {
  const target = students.value.find(item => item.id === student.id)
  if (target) selectStudent(target)
}

// Only a signed-out visitor sees the sign-in page, so only then is a line requested.
watch(isLoggedIn, (signedIn) => {
  if (signedIn || landingQuoteRequested) return
  landingQuoteRequested = true
  void fetchLoginQuote('/api/auth/login-quote').then((text) => {
    landingTitle.value = text ? landingTitleLines(text) : LANDING.title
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
  if (!mcpPage && !guidePage && (!isLoggedIn.value || (studentLanding.value === 'ready' && activeTab.value !== 'homework'))) void refreshHomeworkBadge()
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
:global(.portal-view:has(.mistake-book > .extraction-dialog[open]) .collection-header) { display: none; }
/* Switching a section scrolls the page to its start: keep the view's own top padding, not just the heading. */
.ip-page:has(> .vocabulary-area) { scroll-margin-top: 32px; }
.plan-settings { display: grid; gap: 14px; }

.access-message { width: 100%; max-width: 32rem; margin-inline: auto; padding: 24px; }
.access-message h2 { font-size: 20px; }
.access-message p { margin: 12px 0 20px; color: var(--color-text-secondary); }
.access-message button { padding: 10px 16px; margin: 0 10px 10px 0; border: 1px solid var(--color-border); border-radius: var(--radius-md); background: var(--color-surface-elevated); color: var(--color-text-primary); cursor: pointer; }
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
  .listening-area :deep(.checkin-strip) { padding-block: 9px; }
  .listening-area :deep(.checkin-copy) { flex-direction: row; flex-wrap: wrap; align-items: center; gap: 4px 18px; }
  /* Only the foot gives way on a short window: the heading stays where every other page has it. */
  :global(.portal-view:has(.vocabulary-area)) { padding-bottom: clamp(14px, 2.5vh, 28px); }
  :global(.portal-view:has(.is-session)) { padding-top: clamp(14px, 2.5vh, 28px); }
  /* The conversation keeps the shell's side gutter, so 对话历史 and the composer line up with the top bar above. */
  :global(.portal-view:has(.ai-tutor.is-inline)) { padding: 8px var(--portal-gutter) 16px; }
}

/* With the history docked at the left edge the conversation is full-bleed, and so is the top bar above it. */
:global(.portal-shell:has(.ai-tutor.is-docked)) { --portal-column: 100vw; }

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

/* 日知 skin, wide desktop: 日常 takes a context column on the right; the session view keeps its own layout. */
:global(.portal-shell:has(.rizhi-daily:not(.is-session))) { --portal-column: 1280px; }
.ip-page.rizhi-daily:not(.is-session) {
  max-width: 1280px;
  display: grid;
  grid-template-columns: minmax(0, 1fr) 320px;
  grid-template-rows: auto auto auto 1fr;
  column-gap: 28px;
  align-items: start;
}
.ip-page.rizhi-daily:not(.is-session) > :not(.rizhi-daily-aside) { grid-column: 1; }
.ip-page.rizhi-daily:not(.is-session) > .rizhi-daily-aside { grid-column: 2; grid-row: 1 / -1; position: sticky; top: 0; }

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

@media (forced-colors: active) { .vocabulary-tabs button.active { border-bottom: 3px solid Highlight; } }
/* A phone held sideways gives its height to today's task. */
@media (min-width: 640px) and (max-width: 1023px) and (max-height: 480px) {
  .rizhi-page > .rizhi-head, .ip-page:has(> .daily-modules) { gap: 10px; }
  .ip-page:has(> .daily-modules) > .page-overline { min-height: 0; }
  .ip-page:has(> .daily-modules) > .page-overline .cn { font-size: 18px; }
  .vocabulary-tabs button { height: 34px; padding-bottom: 6px; }
}

.vocabulary-tabs:not([data-glide]) button.active::after {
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
