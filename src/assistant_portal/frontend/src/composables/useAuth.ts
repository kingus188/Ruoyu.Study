import { switchPortal } from '@shared/utils/portalSwitch'
import type { PortalRole } from '@shared/utils/portalAccess'
import { ref, provide, computed } from 'vue'
import { requestLogin } from '@shared/utils/login'
import type { Ref } from 'vue'
import type { AssistantUserInfo, Student, LoginCredentials, LoginResponse } from '@/types'
import { STUDENT_CONTEXT_KEY, type StudentContext, type SharedStudent } from '@shared/composables/useStudentContext'
import { apiUrl } from '@shared/utils/url'
import { sendWithSession, usableAccessToken } from '@shared/utils/sessionRefresh'

const isLoggedIn = ref(false)
const showLoginDialog = ref(false)
// True while restoreSession waits for this Portal's stored credentials to be renewed.
const isRestoringSession = ref(false)
// Bumped by every sign-in and logout, so a late /me answer cannot apply to a newer session.
let sessionGeneration = 0
const ME_TIMEOUT_MS = 10_000
const userInfo = ref<AssistantUserInfo | null>(null)
const authToken = ref<string | null>(null)
const students = ref<Student[]>([])
const hasStudent = ref(true)
const selectedStudent = ref<Student | null>(null)
const showStudentSelector = ref(false)
const defaultStudentId = ref<string | null>(null)
// 助教授权科目，从 /api/auth/me 的 userInfo.subjects 获取（与教师端 teacherSubjects 一致）
const assistantSubjects = ref<number[]>([])
const selectedSubject = ref<number | null>(null)

const ASSISTANT_DATA_KEY = 'assistantData'
const LAST_SELECTED_STUDENT_KEY = 'assistantLastSelectedStudentId'
const ASSISTANT_SUBJECTS_KEY = 'assistantSubjects'
const SELECTED_SUBJECT_KEY = 'assistantSelectedSubject'

const saveAssistantData = () => {
  const data = {
    userInfo: userInfo.value,
    students: students.value,
    hasStudent: hasStudent.value,
  }
  localStorage.setItem(ASSISTANT_DATA_KEY, JSON.stringify(data))
  localStorage.setItem(ASSISTANT_SUBJECTS_KEY, JSON.stringify(assistantSubjects.value))
  localStorage.setItem(SELECTED_SUBJECT_KEY, JSON.stringify(selectedSubject.value))
}

const loadAssistantData = (): boolean => {
  try {
    const raw = localStorage.getItem(ASSISTANT_DATA_KEY)
    if (!raw) return false
    const data = JSON.parse(raw)
    if (data.userInfo) userInfo.value = data.userInfo
    if (data.students) students.value = data.students
    if (data.hasStudent !== undefined) hasStudent.value = data.hasStudent

    // 加载科目信息（从 localStorage 恢复，登录后由 /api/auth/me 刷新）
    const subjectsRaw = localStorage.getItem(ASSISTANT_SUBJECTS_KEY)
    if (subjectsRaw) {
      assistantSubjects.value = JSON.parse(subjectsRaw)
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

const initSelectedStudent = () => {
  // 与 user_portal 一致的 4 分支逻辑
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
  if (defaultStu) {
    selectedStudent.value = defaultStu
    defaultStudentId.value = defaultStu.id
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

const setDefaultStudent = async (studentId: string | null) => {
  if (studentId) {
    const prevId = defaultStudentId.value
    defaultStudentId.value = studentId

    const student = students.value.find(s => s.id === studentId)
    if (student) {
      students.value.forEach(s => { s.isDefault = s.id === studentId })
    }

    try {
      const token = authToken.value || localStorage.getItem('assistantAuthToken')
      const response = await fetch(apiUrl('api/student/set-default'), {
        method: 'POST',
        headers: {
          'Content-Type': 'application/json',
          'Authorization': `Bearer ${token}`
        },
        body: JSON.stringify({ studentId })
      })

      const data = await response.json()

      if (!data.success) {
        defaultStudentId.value = prevId
        students.value.forEach(s => { s.isDefault = s.id === prevId })
      }
    } catch {
      defaultStudentId.value = prevId
      students.value.forEach(s => { s.isDefault = s.id === prevId })
    }
  } else {
    defaultStudentId.value = null
  }
}

export function useAuth() {
  const login = async (credentials: LoginCredentials, signal?: AbortSignal): Promise<LoginResponse> => {
    const data = await requestLogin<LoginResponse>(credentials, apiUrl, signal)
    signal?.throwIfAborted()

    sessionGeneration++
    isLoggedIn.value = true
    authToken.value = data.accessToken
    userInfo.value = data.userInfo
    students.value = data.students || []
    hasStudent.value = data.hasStudent !== false

    // 初始化科目信息（从后端 userInfo.subjects 获取，与教师端一致）
    assistantSubjects.value = data.userInfo?.subjects || []
    // 若先前选中的科目已不在助教授权列表内，重置为 null（"全部"）。
    // 否则保留用户先前选择（包括 null = "全部"），不强制默认到第一个科目。
    if (selectedSubject.value && !assistantSubjects.value.includes(selectedSubject.value)) {
      selectedSubject.value = null
    }
    // 仅 1 个授权科目时不显示科目筛选条（见 RecordList.vue 的 v-if 条件），
    // 此时自动选中该唯一科目，查询时携带 subject 参数（与学生端单科目行为一致）。
    if (assistantSubjects.value.length === 1 && selectedSubject.value == null) {
      selectedSubject.value = assistantSubjects.value[0]
    }

    initSelectedStudent()

    if (data.accessToken) {
      localStorage.setItem('assistantAuthToken', data.accessToken)
    }
    if (data.refreshToken) {
      localStorage.setItem('assistantRefreshToken', data.refreshToken)
    }
    saveAssistantData()

    return data
  }

  const logout = () => {
    sessionGeneration++
    isLoggedIn.value = false
    userInfo.value = null
    authToken.value = null
    students.value = []
    hasStudent.value = true
    selectedStudent.value = null
    defaultStudentId.value = null
    assistantSubjects.value = []
    selectedSubject.value = null
    localStorage.removeItem(LAST_SELECTED_STUDENT_KEY)
    localStorage.removeItem('assistantAuthToken')
    localStorage.removeItem('assistantRefreshToken')
    localStorage.removeItem(ASSISTANT_DATA_KEY)
    localStorage.removeItem(ASSISTANT_SUBJECTS_KEY)
    localStorage.removeItem(SELECTED_SUBJECT_KEY)
  }

  // action 参数仅为兼容共享组件 (UploadZone) 调用 showLogin('upload') 的签名，
  // assistant_portal 不消费此参数（无 PendingAction 概念），保持空实现。
  const showLogin = (_action?: string) => {
    showLoginDialog.value = true
  }

  const hideLogin = () => {
    showLoginDialog.value = false
  }

  const selectStudent = (student: Student) => {
    selectedStudent.value = student
    if (student && student.id) {
      localStorage.setItem(LAST_SELECTED_STUDENT_KEY, student.id)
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
    portal: 'assistant',
    refreshUrl: apiUrl('api/auth/refresh'),
    token: authToken.value || localStorage.getItem('assistantAuthToken'),
    renewed: token => { authToken.value = token },
    expired: () => {
      isLoggedIn.value = false
      authToken.value = null
      localStorage.removeItem('assistantAuthToken')
      localStorage.removeItem('assistantRefreshToken')
      localStorage.removeItem(ASSISTANT_DATA_KEY)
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

  const navigateToPortal = async (target: PortalRole) => {
    if (!await switchPortal('assistant', target, userInfo.value?.userId || '', authToken.value || '')) showLogin()
  }

  const restoreSession = async () => {
    const stored = localStorage.getItem('assistantAuthToken')
    if (!stored && !localStorage.getItem('assistantRefreshToken')) return

    const session = {
      portal: 'assistant' as const,
      refreshUrl: apiUrl('api/auth/refresh'),
      token: stored,
      renewed: (token: string) => { authToken.value = token },
      expired: () => {
        localStorage.removeItem('assistantAuthToken')
        localStorage.removeItem('assistantRefreshToken')
        localStorage.removeItem(ASSISTANT_DATA_KEY)
        localStorage.removeItem(ASSISTANT_SUBJECTS_KEY)
        localStorage.removeItem(SELECTED_SUBJECT_KEY)
        authToken.value = null
        isLoggedIn.value = false
        userInfo.value = null
        students.value = []
        assistantSubjects.value = []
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

    const loaded = loadAssistantData()
    if (loaded) {
      initSelectedStudent()
      isLoggedIn.value = true
    }

    const generation = sessionGeneration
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
          userInfo.value = data.userInfo
          students.value = data.students || []
          hasStudent.value = data.hasStudent !== false

          // 更新科目信息（从后端 userInfo.subjects 获取，与教师端一致）
          assistantSubjects.value = data.userInfo?.subjects || []
          // 若先前选中的科目已不在助教授权列表内，重置为 null（"全部"）。
          if (selectedSubject.value && !assistantSubjects.value.includes(selectedSubject.value)) {
            selectedSubject.value = null
          }
          // 仅 1 个授权科目时自动选中（不显示科目筛选条，查询需携带 subject 参数）
          if (assistantSubjects.value.length === 1 && selectedSubject.value == null) {
            selectedSubject.value = assistantSubjects.value[0]
          }

          initSelectedStudent()
          isLoggedIn.value = true
          saveAssistantData()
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
    saveAssistantData()
  }

  // provide StudentContext for useStudentContext() consumers (StudentSelector / ReviewDetail / AppendImages / RecordDetail / UploadRecordDetail)
  // assistant_portal: 已统一为学生选择器模式，与 user_portal 一致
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
    students,
    hasStudent,
    selectedStudent,
    showLoginDialog,
    showStudentSelector,
    defaultStudentId,
    assistantSubjects,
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
    navigateToPortal,
    setSelectedSubject,
  }
}
