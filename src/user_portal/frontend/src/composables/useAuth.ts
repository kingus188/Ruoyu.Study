import { ref, provide, computed } from 'vue'
import type { Ref } from 'vue'
import type { Student, UserInfo, LoginCredentials, LoginResponse, JwtPayload, PendingAction } from '@/types'
import { STUDENT_CONTEXT_KEY, type StudentContext, type SharedStudent } from '@shared/composables/useStudentContext'

const isLoggedIn = ref(false)
const showLoginDialog = ref(false)
const userInfo = ref<UserInfo | null>(null)
const authToken = ref<string | null>(null)
const students = ref<Student[]>([])
const hasStudent = ref(true)
const selectedStudent = ref<Student | null>(null)
const showStudentSelector = ref(false)
const pendingAction = ref<PendingAction>(null)
const isTeacher = ref(false)
const teacherPortalUrl = ref<string | null>(null)
const teacherPortalSsoPath = ref<string>('/api/auth/sso')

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

export function useAuth() {
  const login = async (credentials: LoginCredentials): Promise<LoginResponse> => {
    let response: Response
    try {
      response = await fetch('/api/auth/sms-login', {
        method: 'POST',
        headers: { 'Content-Type': 'application/json' },
        body: JSON.stringify({
          phone: credentials.phone,
          code: credentials.code
        })
      })
    } catch {
      throw new Error('网络连接异常，请检查网络后重试')
    }

    let data: LoginResponse
    try {
      data = await response.json()
    } catch {
      throw new Error('服务器响应异常，请稍后重试')
    }

    if (!data.success) {
      throw new Error(data.message || '登录失败，请检查验证码后重试')
    }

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
      localStorage.setItem('refreshToken', data.refreshToken)
    }
    saveUserData()

    checkTeacherPermission()

    return data
  }

  const logout = () => {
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
    localStorage.removeItem('refreshToken')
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

  const apiFetch = async (url: string, options: RequestInit = {}): Promise<Response> => {
    const token = authToken.value || localStorage.getItem('authToken')

    if (!token || isTokenExpired(token)) {
      isLoggedIn.value = false
      authToken.value = null
      localStorage.removeItem('authToken')
      throw new Error('登录已过期，请重新登录')
    }

    const headers: Record<string, string> = {
      ...(options.headers as Record<string, string> || {}),
    }
    if (token) {
      headers['Authorization'] = `Bearer ${token}`
    }
    if (!(options.body instanceof FormData)) {
      headers['Content-Type'] = headers['Content-Type'] || 'application/json'
    }

    const response = await fetch(url, { ...options, headers })

    if (response.status === 401) {
      isLoggedIn.value = false
      authToken.value = null
      localStorage.removeItem('authToken')
      localStorage.removeItem(USER_DATA_KEY)
      throw new Error('登录已过期，请重新登录')
    }

    return response
  }

  const checkTeacherPermission = async () => {
    const token = authToken.value || localStorage.getItem('authToken')
    if (!token || isTokenExpired(token)) {
      isTeacher.value = false
      return
    }

    try {
      const response = await fetch('/api/auth/check-teacher', {
        headers: { 'Authorization': `Bearer ${token}` }
      })

      if (response.ok) {
        const data = await response.json()
        isTeacher.value = !!data.isTeacher
      } else {
        isTeacher.value = false
      }
    } catch {
      isTeacher.value = false
    }
  }

  const fetchTeacherPortalConfig = async () => {
    if (teacherPortalUrl.value) return
    try {
      const response = await fetch('/api/auth/teacher-portal-config')
      if (response.ok) {
        const data = await response.json()
        if (data.url) {
          teacherPortalUrl.value = data.url
          teacherPortalSsoPath.value = data.ssoPath || '/api/auth/sso'
        }
      }
    } catch {
    }
  }

  const navigateToTeacherPortal = async () => {
    const refreshToken = localStorage.getItem('refreshToken')
    if (!refreshToken) {
      showLogin()
      return
    }

    await fetchTeacherPortalConfig()

    const baseUrl = teacherPortalUrl.value
    const ssoPath = teacherPortalSsoPath.value
    // Path prefix of teacher_portal under the shared domain. Used to build both the
    // form action URL (same-origin mode) and the redirectUrl field below.
    const pathPrefix = '/teacher'
    const teacherPortalSsoUrl = baseUrl
      ? `${baseUrl.replace(/\/$/, '')}${ssoPath}`
      : `${pathPrefix}${ssoPath}`

    // redirectUrl tells the SSO endpoint where the browser should navigate after
    // localStorage is populated. Same-origin mode → target portal's sub-path
    // (/teacher/); cross-origin mode → target portal's root (/). Passing this in the
    // form eliminates the need for the reverse proxy to set X-Forwarded-Prefix, which
    // is unreliable under multi-layer proxies (outer host nginx may bypass the inner
    // container nginx where the header would be set).
    const redirectUrl = baseUrl ? '/' : `${pathPrefix}/`

    const form = document.createElement('form')
    form.method = 'POST'
    form.action = teacherPortalSsoUrl
    form.style.display = 'none'

    const tokenInput = document.createElement('input')
    tokenInput.type = 'hidden'
    tokenInput.name = 'refreshToken'
    tokenInput.value = refreshToken
    form.appendChild(tokenInput)

    const redirectInput = document.createElement('input')
    redirectInput.type = 'hidden'
    redirectInput.name = 'redirectUrl'
    redirectInput.value = redirectUrl
    form.appendChild(redirectInput)

    document.body.appendChild(form)
    form.submit()
  }

  const restoreSession = async () => {
    const token = localStorage.getItem('authToken')
    if (!token) return

    if (isTokenExpired(token)) {
      localStorage.removeItem('authToken')
      localStorage.removeItem(USER_DATA_KEY)
      authToken.value = null
      return
    }

    authToken.value = token

    const loaded = loadUserData()
    if (loaded) {
      initSelectedStudent()
      isLoggedIn.value = true
    }

    try {
      const response = await fetch('/api/auth/me', {
        headers: { 'Authorization': `Bearer ${token}` }
      })

      if (response.ok) {
          const data = await response.json()
          if (data.success) {
            userInfo.value = data.userInfo
            students.value = data.students || []
            hasStudent.value = data.hasStudent !== false
            initSelectedStudent()
            saveUserData()
          }

          checkTeacherPermission()
      } else if (response.status === 401) {
        localStorage.removeItem('authToken')
        localStorage.removeItem(USER_DATA_KEY)
        authToken.value = null
        isLoggedIn.value = false
        userInfo.value = null
        students.value = []
        isTeacher.value = false
      }
      } catch {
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
    navigateToTeacherPortal,
    restoreSession,
  }
}
