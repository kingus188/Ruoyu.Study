import type { EmendaRequestInit } from '@shared/types/emenda'
import { switchPortal, switchToDefaultPortal } from '@shared/utils/portalSwitch'
import type { PortalRole } from '@shared/utils/portalAccess'
import { ref, provide, computed } from 'vue'
import { requestLogin } from '@shared/utils/login'
import type { Ref } from 'vue'
import type { Student, UserInfo, LoginCredentials, LoginResponse, JwtPayload, PendingAction } from '@/types'
import { STUDENT_CONTEXT_KEY, type StudentContext, type SharedStudent } from '@shared/composables/useStudentContext'
import { sendWithSession, usableAccessToken } from '@shared/utils/sessionRefresh'

const isLoggedIn = ref(false)
const showLoginDialog = ref(false)
// True while restoreSession waits for this Portal's stored credentials to be renewed.
const isRestoringSession = ref(false)
// Bumped by every sign-in and logout, so a late /me answer cannot apply to a newer session.
let sessionGeneration = 0
const ME_TIMEOUT_MS = 10_000
const userInfo = ref<UserInfo | null>(null)
const authToken = ref<string | null>(null)
const students = ref<Student[]>([])
const hasStudent = ref(true)
const selectedStudent = ref<Student | null>(null)
const showStudentSelector = ref(false)
const pendingAction = ref<PendingAction>(null)
const isTeacher = ref(false)
type StudentLanding = 'ready' | 'checking' | 'noAccess' | 'lookupFailed' | 'switchFailed'
let loginHadPendingAction = false
const studentLanding = ref<StudentLanding>('ready')

const LAST_SELECTED_STUDENT_KEY = 'lastSelectedStudentId'
const USER_DATA_KEY = 'userData'
const defaultStudentId = ref<string | null>(null)

const decodeJwtPayload = (token: string): JwtPayload | null => {
  try {
    const parts = token.split('.')
    if (parts.length < 2) return null
    const base64 = parts[1].replace(/-/g, '+').replace(/_/g, '/')
    const decoded = atob(base64)
    return JSON.parse(decoded)
  } catch {
    return null
  }
}

const isTokenExpired = (token: string): boolean => {
  const payload = decodeJwtPayload(token)
  if (!payload || !payload.exp) return false
  return Date.now() >= payload.exp * 1000
}

const saveUserData = () => {
  const data = {
    userInfo: userInfo.value,
    students: students.value,
    hasStudent: hasStudent.value,
  }
  localStorage.setItem(USER_DATA_KEY, JSON.stringify(data))
}

const loadUserData = (): boolean => {
  try {
    const raw = localStorage.getItem(USER_DATA_KEY)
    if (!raw) return false
    const data = JSON.parse(raw)
    if (data.userInfo) userInfo.value = data.userInfo
    if (data.students) students.value = data.students
    if (data.hasStudent !== undefined) hasStudent.value = data.hasStudent
    return !!data.userInfo
  } catch {
    return false
  }
}

const initSelectedStudent = () => {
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
      const token = authToken.value || localStorage.getItem('authToken')
      const response = await fetch('/api/student/set-default', {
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

// Fetch does not expose upload progress. This transport is used only for worksheet admission.
function sendWorksheetPhotos(body: FormData, headers: Record<string, string>,
  signal: AbortSignal | null | undefined, progress: (percent: number) => void): Promise<Response> {
  return new Promise((resolve, reject) => {
    signal?.throwIfAborted()
    const xhr = new XMLHttpRequest()
    xhr.open('POST', '/api/emenda/extractions')
    for (const [name, value] of Object.entries(headers)) xhr.setRequestHeader(name, value)
    const abort = () => xhr.abort()
    xhr.upload.onprogress = event => {
      if (event.lengthComputable && event.total > 0) progress(Math.floor(100 * event.loaded / event.total))
    }
    xhr.onload = () => resolve(new Response(xhr.responseText || null, {
      status: xhr.status,
      headers: { 'Content-Type': xhr.getResponseHeader('Content-Type') || 'application/json' },
    }))
    xhr.onabort = () => reject(new DOMException('Upload cancelled', 'AbortError'))
    xhr.onerror = () => reject(new TypeError('Worksheet upload failed'))
    xhr.onloadend = () => signal?.removeEventListener('abort', abort)
    signal?.addEventListener('abort', abort, { once: true })
    xhr.send(body)
  })
}

export function useAuth() {
  const login = async (credentials: LoginCredentials, signal?: AbortSignal): Promise<LoginResponse> => {
    const data = await requestLogin<LoginResponse>(credentials, path => `/${path}`, signal)
    signal?.throwIfAborted()

    sessionGeneration++
    loginHadPendingAction = !!pendingAction.value
    isTeacher.value = false
    studentLanding.value = data.students?.length ? 'ready' : 'checking'
    isLoggedIn.value = true
    authToken.value = data.accessToken
    userInfo.value = data.userInfo
    students.value = data.students || []
    hasStudent.value = data.hasStudent !== false
    initSelectedStudent()

    if (data.accessToken) {
      localStorage.setItem('authToken', data.accessToken)
    }
    if (data.refreshToken) {
      localStorage.setItem('userRefreshToken', data.refreshToken)
    } else {
      localStorage.removeItem('userRefreshToken')
    }
    saveUserData()

    if (students.value.length) void checkTeacherPermission()
    else await routeWithoutStudents(data)

    return data
  }

  const logout = () => {
    sessionGeneration++
    studentLanding.value = 'ready'
    isLoggedIn.value = false
    userInfo.value = null
    authToken.value = null
    students.value = []
    hasStudent.value = true
    selectedStudent.value = null
    defaultStudentId.value = null
    isTeacher.value = false
    localStorage.removeItem(LAST_SELECTED_STUDENT_KEY)
    localStorage.removeItem('authToken')
    localStorage.removeItem('userRefreshToken')
    localStorage.removeItem(USER_DATA_KEY)
  }

  const showLogin = (action: PendingAction = null) => {
    pendingAction.value = action
    showLoginDialog.value = true
  }

  const hideLogin = () => {
    showLoginDialog.value = false
    pendingAction.value = null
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
  const apiFetch = async (url: string, options: EmendaRequestInit = {}): Promise<Response> => sendWithSession({
    portal: 'student',
    refreshUrl: '/api/auth/refresh',
    token: authToken.value || localStorage.getItem('authToken'),
    renewed: token => { authToken.value = token },
    expired: () => {
      isLoggedIn.value = false
      authToken.value = null
      localStorage.removeItem('authToken')
      localStorage.removeItem('userRefreshToken')
      localStorage.removeItem(USER_DATA_KEY)
    },
    signal: options.signal ?? undefined,
  }, token => {
    const headers: Record<string, string> = {
      ...(options.headers as Record<string, string> || {}),
    }
    headers['Authorization'] = `Bearer ${token}`
    if (url === '/api/emenda/extractions' && options.method === 'POST' && options.body instanceof FormData && options.onUploadProgress) {
      return sendWorksheetPhotos(options.body, headers, options.signal, options.onUploadProgress)
    }
    if (!(options.body instanceof FormData)) {
      headers['Content-Type'] = headers['Content-Type'] || 'application/json'
    }
    return fetch(url, { ...options, headers })
  })

  const checkTeacherPermission = async (): Promise<boolean | null> => {
    const token = authToken.value || localStorage.getItem('authToken')
    if (!token || isTokenExpired(token)) {
      isTeacher.value = false
      return null
    }

    const generation = sessionGeneration
    let allowed: boolean | null = null
    try {
      const response = await fetch('/api/auth/check-teacher', {
        headers: { 'Authorization': `Bearer ${token}` },
        cache: 'no-store',
        signal: AbortSignal.timeout(ME_TIMEOUT_MS),
      })
      if (response.ok) {
        const result = await response.json()
        if (typeof result?.isTeacher === 'boolean') allowed = result.isTeacher
      }
    } catch { /* An unavailable permission check keeps the shortcut hidden. */ }
    if (generation !== sessionGeneration || authToken.value !== token) return null
    isTeacher.value = allowed === true
    return allowed
  }

  async function routeWithoutStudents(data: LoginResponse) {
    if (data.studentLookupConfirmed !== true || data.hasStudent !== false || data.students?.length !== 0) {
      studentLanding.value = 'lookupFailed'
      return
    }

    const generation = sessionGeneration
    const accountId = userInfo.value?.userId
    const token = authToken.value
    const current = () => isLoggedIn.value && sessionGeneration === generation && userInfo.value?.userId === accountId
    const teacher = await checkTeacherPermission()
    if (!current() || !accountId || !token) return
    if (teacher !== true) {
      studentLanding.value = teacher === false ? 'noAccess' : 'lookupFailed'
      return
    }
    try {
      if (await switchPortal('student', 'teacher', accountId, token, { preserveDefaultOnDenial: true })) return
    } catch { /* Keep the source session and offer a fresh access check. */ }
    if (current()) studentLanding.value = 'switchFailed'
  }

  async function retryStudentLanding(stayOnSite = false) {
    if (!isLoggedIn.value || studentLanding.value === 'checking') return
    const generation = sessionGeneration
    const accountId = userInfo.value?.userId
    studentLanding.value = 'checking'
    try {
      const response = await apiFetch('/api/auth/me', { cache: 'no-store', signal: AbortSignal.timeout(ME_TIMEOUT_MS) })
      if (!response.ok) throw new Error()
      const data: LoginResponse = await response.json()
      if (sessionGeneration !== generation || !isLoggedIn.value) return
      if (!data.success || data.userInfo?.userId !== accountId || data.studentLookupConfirmed !== true || !Array.isArray(data.students)) {
        studentLanding.value = 'lookupFailed'
        return
      }
      students.value = data.students
      hasStudent.value = data.students.length > 0
      initSelectedStudent()
      saveUserData()
      if (hasStudent.value) {
        void checkTeacherPermission()
        if (!stayOnSite && !loginHadPendingAction && accountId && authToken.value) {
          try {
            await switchToDefaultPortal('student', accountId, authToken.value)
          } catch { /* Student access was confirmed, so this site is available. */ }
        }
        if (sessionGeneration === generation) studentLanding.value = 'ready'
      } else {
        await routeWithoutStudents(data)
      }
    } catch {
      if (sessionGeneration === generation && isLoggedIn.value) studentLanding.value = 'lookupFailed'
    }
  }

  const navigateToPortal = async (target: PortalRole, remember: boolean) => {
    if (!await switchPortal('student', target, userInfo.value?.userId || '', authToken.value || '', { remember })) showLogin()
  }

  const restoreSession = async () => {
    const stored = localStorage.getItem('authToken')
    if (!stored && !localStorage.getItem('userRefreshToken')) return

    const session = {
      portal: 'student' as const,
      refreshUrl: '/api/auth/refresh',
      token: stored,
      renewed: (token: string) => { authToken.value = token },
      expired: () => {
        localStorage.removeItem('authToken')
        localStorage.removeItem('userRefreshToken')
        localStorage.removeItem(USER_DATA_KEY)
        authToken.value = null
        isLoggedIn.value = false
        userInfo.value = null
        students.value = []
        isTeacher.value = false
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

    const loaded = loadUserData()
    if (loaded) {
      if (!students.value.length) studentLanding.value = 'checking'
      initSelectedStudent()
      isLoggedIn.value = true
    }

    const generation = sessionGeneration
    const controller = new AbortController()
    const timer = setTimeout(() => controller.abort(), ME_TIMEOUT_MS)
    try {
      const response = await sendWithSession({ ...session, token }, accessToken => fetch('/api/auth/me', {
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
            studentLanding.value = !hasStudent.value && data.studentLookupConfirmed !== true ? 'lookupFailed' : 'ready'
            initSelectedStudent()
            isLoggedIn.value = true
            saveUserData()
          }

          checkTeacherPermission()
      }
      } catch {
      } finally {
        clearTimeout(timer)
        if (generation === sessionGeneration && isLoggedIn.value && studentLanding.value === 'checking')
          studentLanding.value = 'lookupFailed'
      }
  }

  // provide StudentContext for useStudentContext() consumers (StudentSelector / ReviewDetail / AppendImages / RecordDetail)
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
    students,
    hasStudent,
    selectedStudent,
    showLoginDialog,
    showStudentSelector,
    defaultStudentId,
    pendingAction,
    isTeacher,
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
    checkTeacherPermission,
    restoreSession,
    navigateToPortal,
    studentLanding,
    retryStudentLanding,
  }
}
