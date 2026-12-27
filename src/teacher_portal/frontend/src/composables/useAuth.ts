import { ref, provide, computed } from 'vue'
import { endBrowserSession, requestLogin } from '@shared/utils/login'
import { rememberAgentSource } from '@shared/utils/portalSwitch'
import type { Ref } from 'vue'
import type { TeacherUserInfo, Student, LoginCredentials, LoginResponse } from '@/types'
import { saveStudentDefault, STUDENT_CONTEXT_KEY, type StudentContext, type SharedStudent } from '@shared/composables/useStudentContext'
import { announceRosterRemoval } from '@shared/utils/studentDisplay'
import { apiUrl } from '@shared/utils/url'
import { sendWithSession, usableAccessToken } from '@shared/utils/sessionRefresh'

const isLoggedIn = ref(false)
const showLoginDialog = ref(false)
// True while restoreSession waits for this Portal's stored credentials to be renewed.
const isRestoringSession = ref(false)
// Bumped by every sign-in and logout, so a late /me answer cannot apply to a newer session.
let sessionGeneration = 0
let studentSelectionRevision = 0
let studentDefaultRevision = 0
const ME_TIMEOUT_MS = 10_000
const userInfo = ref<TeacherUserInfo | null>(null)
const authToken = ref<string | null>(null)
const isTeacher = ref(false)
const teacherProfileConfirmed = ref(false)
const students = ref<Student[]>([])
const hasStudent = ref(true)
const selectedStudent = ref<Student | null>(null)
const showStudentSelector = ref(false)
const defaultStudentId = ref<string | null>(null)
// 科目相关
const teacherSubjects = ref<number[]>([])
const selectedSubject = ref<number | null>(null)

const TEACHER_DATA_KEY = 'teacherData'
const LAST_SELECTED_STUDENT_KEY = 'teacherLastSelectedStudentId'

const TEACHER_SUBJECTS_KEY = 'teacherSubjects'
const SELECTED_SUBJECT_KEY = 'teacherSelectedSubject'

const saveTeacherData = () => {
  const data = {
    userInfo: userInfo.value,
    isTeacher: isTeacher.value,
    students: students.value,
    hasStudent: hasStudent.value,
  }
  localStorage.setItem(TEACHER_DATA_KEY, JSON.stringify(data))
  localStorage.setItem(TEACHER_SUBJECTS_KEY, JSON.stringify(teacherSubjects.value))
  localStorage.setItem(SELECTED_SUBJECT_KEY, JSON.stringify(selectedSubject.value))
}

const loadTeacherData = (): boolean => {
  try {
    const raw = localStorage.getItem(TEACHER_DATA_KEY)
    if (!raw) return false
    const data = JSON.parse(raw)
    if (data.userInfo) userInfo.value = data.userInfo
    if (data.isTeacher !== undefined) isTeacher.value = data.isTeacher
    if (data.students) students.value = data.students
    if (data.hasStudent !== undefined) hasStudent.value = data.hasStudent

    // 加载科目信息
    const subjectsRaw = localStorage.getItem(TEACHER_SUBJECTS_KEY)
    if (subjectsRaw) {
      teacherSubjects.value = JSON.parse(subjectsRaw)
    }
    const selectedRaw = localStorage.getItem(SELECTED_SUBJECT_KEY)
    if (selectedRaw) {
      selectedSubject.value = JSON.parse(selectedRaw)
    }
    return !!data.userInfo
  } catch {
    return false
  }
}

const initSelectedStudent = (chosen?: string | null) => {
  if (students.value.length === 0) {
    selectedStudent.value = null
    defaultStudentId.value = null
    return
  }
  if (students.value.length === 1) {
    selectedStudent.value = students.value[0]
    defaultStudentId.value = students.value[0].id
    students.value[0].isDefault = true
    return
  }
  const defaultStu = students.value.find(s => s.isDefault)
  const preferred = chosen && students.value.find(s => s.id === chosen)
  if (preferred || defaultStu) {
    selectedStudent.value = preferred || defaultStu || null
    defaultStudentId.value = defaultStu?.id ?? null
    return
  }
  const lastId = localStorage.getItem(LAST_SELECTED_STUDENT_KEY)
  if (lastId) {
    const found = students.value.find(s => s.id === lastId)
    if (found) {
      selectedStudent.value = found
      defaultStudentId.value = null
      return
    }
  }
  selectedStudent.value = students.value[0]
  defaultStudentId.value = null
}

function clearStudentContext() {
  showStudentSelector.value = false
  students.value = []
  selectedStudent.value = null
  defaultStudentId.value = null
}

export function useAuth() {
  const login = async (credentials: LoginCredentials, signal?: AbortSignal): Promise<LoginResponse> => {
    const data = await requestLogin<LoginResponse>(credentials, apiUrl, signal)
    signal?.throwIfAborted()
    if (!data.isTeacher) {
      throw new Error('该账号暂无教师权限')
    }

    rememberAgentSource('teacher')
    sessionGeneration++
    isLoggedIn.value = true
    authToken.value = data.accessToken
    userInfo.value = data.userInfo
    isTeacher.value = data.isTeacher
    teacherProfileConfirmed.value = true
    students.value = data.students || []
    hasStudent.value = data.hasStudent !== false

    // 初始化科目信息
    teacherSubjects.value = data.userInfo?.subjects || []
    // 若先前选中的科目已不在教师授权列表内，重置为 null（"全部"）。
    // 否则保留用户先前选择（包括 null = "全部"），不强制默认到第一个科目。
    if (selectedSubject.value && !teacherSubjects.value.includes(selectedSubject.value)) {
      selectedSubject.value = null
    }
    // 仅 1 个授权科目时不显示科目筛选条（见 RecordList.vue 的 v-if 条件），
    // 此时自动选中该唯一科目，查询时携带 subject 参数（与学生端单科目行为一致）。
    if (teacherSubjects.value.length > 0 && selectedSubject.value == null) {
      selectedSubject.value = Math.min(...teacherSubjects.value)
    }

    initSelectedStudent()

    if (data.accessToken) {
      localStorage.setItem('teacherAuthToken', data.accessToken)
    }
    if (data.portalSession) {
      localStorage.setItem('teacherPortalSession', data.portalSession)
      localStorage.removeItem('teacherRefreshToken')
    } else if (data.refreshToken) {
      localStorage.removeItem('teacherPortalSession')
      localStorage.setItem('teacherRefreshToken', data.refreshToken)
    } else {
      localStorage.removeItem('teacherRefreshToken')
      localStorage.removeItem('teacherPortalSession')
    }
    saveTeacherData()

    return data
  }

  const logout = () => {
    const session = localStorage.getItem('teacherPortalSession')
    endBrowserSession(session, '/teacher/')
    // Managed logout already removes both bindings. A second call could race the revoked bearer.
    if (!session && authToken.value) void fetch(apiUrl('api/agent-questions/forget'), {
      method: 'POST', keepalive: true, headers: { Authorization: 'Bearer ' + authToken.value },
    }).catch(() => undefined)
    sessionGeneration++
    isLoggedIn.value = false
    userInfo.value = null
    authToken.value = null
    isTeacher.value = false
    teacherProfileConfirmed.value = false
    clearStudentContext()
    hasStudent.value = true
    teacherSubjects.value = []
    selectedSubject.value = null
    localStorage.removeItem(LAST_SELECTED_STUDENT_KEY)
    localStorage.removeItem('teacherAuthToken')
    localStorage.removeItem('teacherRefreshToken')
    localStorage.removeItem('teacherPortalSession')
    localStorage.removeItem(TEACHER_DATA_KEY)
    localStorage.removeItem(TEACHER_SUBJECTS_KEY)
    localStorage.removeItem(SELECTED_SUBJECT_KEY)
  }

  const showLogin = () => {
    showLoginDialog.value = true
  }

  const hideLogin = () => {
    showLoginDialog.value = false
  }

  const selectStudent = (student: Student) => {
    studentSelectionRevision++
    selectedStudent.value = student
    if (student && student.id) {
      try {
        localStorage.setItem(LAST_SELECTED_STUDENT_KEY, student.id)
      } catch { /* Storage can be unavailable even when the selection is valid. */ }
    }
  }

  const openStudentSelector = () => {
    showStudentSelector.value = true
  }

  const closeStudentSelector = () => {
    showStudentSelector.value = false
  }

  // Renews through this Portal's refresh token when needed (ADR-0020).
  const apiFetch = async (url: string, options: RequestInit = {}): Promise<Response> => sendWithSession({
    portal: 'teacher',
    refreshUrl: apiUrl('api/auth/refresh'),
    token: authToken.value || localStorage.getItem('teacherAuthToken'),
    renewed: token => { authToken.value = token },
    expired: () => {
      isLoggedIn.value = false
      clearStudentContext()
      authToken.value = null
      localStorage.removeItem('teacherAuthToken')
      localStorage.removeItem('teacherRefreshToken')
      localStorage.removeItem('teacherPortalSession')
      localStorage.removeItem(TEACHER_DATA_KEY)
    },
    signal: options.signal ?? undefined,
  }, token => {
    const headers: Record<string, string> = {
      ...(options.headers as Record<string, string> || {}),
    }
    headers['Authorization'] = `Bearer ${token}`
    if (!(options.body instanceof FormData)) {
      headers['Content-Type'] = headers['Content-Type'] || 'application/json'
    }
    return fetch(apiUrl(url), { ...options, headers })
  })



  const restoreSession = async () => {
    teacherProfileConfirmed.value = false
    const stored = localStorage.getItem('teacherAuthToken')
    if (!stored && !localStorage.getItem('teacherRefreshToken') && !localStorage.getItem('teacherPortalSession')) return

    const session = {
      portal: 'teacher' as const,
      refreshUrl: apiUrl('api/auth/refresh'),
      token: stored,
      renewed: (token: string) => { authToken.value = token },
      expired: () => {
        localStorage.removeItem('teacherAuthToken')
        localStorage.removeItem('teacherRefreshToken')
        localStorage.removeItem('teacherPortalSession')
        localStorage.removeItem(TEACHER_DATA_KEY)
        localStorage.removeItem(TEACHER_SUBJECTS_KEY)
        localStorage.removeItem(SELECTED_SUBJECT_KEY)
        authToken.value = null
        isLoggedIn.value = false
        userInfo.value = null
        clearStudentContext()
        isTeacher.value = false
        teacherSubjects.value = []
        selectedSubject.value = null
      },
    }
    let token: string
    isRestoringSession.value = true
    try {
      token = await usableAccessToken(session)
    } catch {
      // A refused credential is already cleared; a transient failure keeps it for the next visit.
      return
    } finally {
      isRestoringSession.value = false
    }

    authToken.value = token

    const loaded = loadTeacherData()
    if (loaded) {
      initSelectedStudent()
      isLoggedIn.value = true
    }

    const generation = sessionGeneration
    const initialRevision = studentSelectionRevision
    const initialDefaultRevision = studentDefaultRevision
    const controller = new AbortController()
    const timer = setTimeout(() => controller.abort(), ME_TIMEOUT_MS)
    try {
      const response = await sendWithSession({ ...session, token }, accessToken => fetch(apiUrl('api/auth/me'), {
        headers: { 'Authorization': `Bearer ${accessToken}` },
        signal: controller.signal,
      }))

      if (response.ok) {
        const data = await response.json()
        // A logout or another sign-in while /me was in flight discards its answer.
        if (data.success && authToken.value && generation === sessionGeneration) {
          // The teacher can use the cached roster before /me completes. Keep newer
          // actions only for the same account and students still in the fresh roster.
          const sameAccount = loaded && userInfo.value?.userId === data.userInfo?.userId
          const chosen = sameAccount && studentSelectionRevision !== initialRevision ? selectedStudent.value?.id : null
          const saved = sameAccount && studentDefaultRevision !== initialDefaultRevision ? defaultStudentId.value : null
          if (!sameAccount) showStudentSelector.value = false
          userInfo.value = data.userInfo
          teacherProfileConfirmed.value = true
          isTeacher.value = data.isTeacher
          students.value = data.students || []
          hasStudent.value = data.hasStudent !== false

          // 更新科目信息
          teacherSubjects.value = data.userInfo?.subjects || []
          // 若先前选中的科目已不在教师授权列表内，重置为 null（"全部"）。
          if (selectedSubject.value && !teacherSubjects.value.includes(selectedSubject.value)) {
            selectedSubject.value = null
          }
          // 仅 1 个授权科目时自动选中（不显示科目筛选条，查询需携带 subject 参数）
          if (teacherSubjects.value.length > 0 && selectedSubject.value == null) {
            selectedSubject.value = Math.min(...teacherSubjects.value)
          }

          if (saved && students.value.some(s => s.id === saved)) {
            students.value.forEach(s => { s.isDefault = s.id === saved })
          }
          initSelectedStudent(chosen)
          if (chosen && chosen !== selectedStudent.value?.id) {
            announceRosterRemoval(selectedStudent.value, students.value)
          }
          isLoggedIn.value = true
          saveTeacherData()
        }
      }
    } catch {
    } finally {
      clearTimeout(timer)
    }
  }

  // 科目选择相关函数
  const setSelectedSubject = (subjectId: number | null) => {
    selectedSubject.value = subjectId
    saveTeacherData()
  }

  const setDefaultStudent = async (studentId: string | null) => {
    const generation = sessionGeneration
    const account = userInfo.value?.userId
    const isCurrent = () => isLoggedIn.value && generation === sessionGeneration && account === userInfo.value?.userId
    if (!isCurrent()) return false
    const saved = await saveStudentDefault(studentId, students, defaultStudentId, isCurrent, apiFetch)
    if (saved && isCurrent()) {
      studentDefaultRevision++
      try { saveTeacherData() } catch { /* An unavailable cache does not undo the server update. */ }
    }
    return saved
  }

  // provide StudentContext for StudentSelector and RecordDetail
  // 本地 Student 类型含 SharedStudent 全部字段（id/name/isDefault），通过 as unknown as 适配 Ref 不变性
  provide(STUDENT_CONTEXT_KEY, {
    currentStudentId: computed(() => selectedStudent.value?.id ?? null),
    currentStudentIsDefault: computed(() => !!selectedStudent.value?.isDefault),
    students: students as unknown as Ref<SharedStudent[]>,
    selectedStudent: selectedStudent as unknown as Ref<SharedStudent | null>,
    defaultStudentId,
    showStudentSelector,
    closeStudentSelector,
    selectStudent: selectStudent as unknown as (s: SharedStudent) => void,
    setDefaultStudent,
  } satisfies StudentContext)

  return {
    isLoggedIn,
    isRestoringSession,
    userInfo,
    authToken,
    isTeacher,
    teacherProfileConfirmed,
    students,
    hasStudent,
    selectedStudent,
    showLoginDialog,
    showStudentSelector,
    defaultStudentId,
    teacherSubjects,
    selectedSubject,
    login,
    logout,
    showLogin,
    hideLogin,
    selectStudent,
    setDefaultStudent,
    openStudentSelector,
    closeStudentSelector,
    initSelectedStudent,
    apiFetch,
    restoreSession,
    setSelectedSubject,
  }
}
