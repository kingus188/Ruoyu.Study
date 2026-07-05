import { ref, provide, computed } from 'vue'
import type { Ref } from 'vue'
import type { TeacherUserInfo, Student, LoginCredentials, LoginResponse, JwtPayload } from '@/types'
import { STUDENT_CONTEXT_KEY, type StudentContext, type SharedStudent } from '@shared/composables/useStudentContext'

const isLoggedIn = ref(false)
const showLoginDialog = ref(false)
const userInfo = ref<TeacherUserInfo | null>(null)
const authToken = ref<string | null>(null)
const isTeacher = ref(false)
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

function apiUrl(path: string): string {
  const base = import.meta.env.BASE_URL
  return `${base}${path}`.replace(/\/\//g, '/')
}

function resolveImageUrl(url: string | undefined | null): string | undefined {
  if (!url) return undefined
  if (url.startsWith('/api/')) {
    return apiUrl(url.slice(1))
  }
  return url
}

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
      const token = authToken.value || localStorage.getItem('teacherAuthToken')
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
  const login = async (credentials: LoginCredentials): Promise<LoginResponse> => {
    let response: Response
    try {
      response = await fetch(apiUrl('api/auth/sms-login'), {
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
      throw new Error(data.message || '登录失败')
    }

    if (!data.isTeacher) {
      throw new Error(data.message || '该账号暂无教师权限')
    }

    isLoggedIn.value = true
    authToken.value = data.accessToken
    userInfo.value = data.userInfo
    isTeacher.value = data.isTeacher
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
    if (teacherSubjects.value.length === 1 && selectedSubject.value == null) {
      selectedSubject.value = teacherSubjects.value[0]
    }

    initSelectedStudent()

    if (data.accessToken) {
      localStorage.setItem('teacherAuthToken', data.accessToken)
    }
    if (data.refreshToken) {
      localStorage.setItem('teacherRefreshToken', data.refreshToken)
    }
    saveTeacherData()

    return data
  }

  const logout = () => {
    isLoggedIn.value = false
    userInfo.value = null
    authToken.value = null
    isTeacher.value = false
    students.value = []
    hasStudent.value = true
    selectedStudent.value = null
    defaultStudentId.value = null
    teacherSubjects.value = []
    selectedSubject.value = null
    localStorage.removeItem(LAST_SELECTED_STUDENT_KEY)
    localStorage.removeItem('teacherAuthToken')
    localStorage.removeItem('teacherRefreshToken')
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
    const token = authToken.value || localStorage.getItem('teacherAuthToken')

    if (!token || isTokenExpired(token)) {
      isLoggedIn.value = false
      authToken.value = null
      localStorage.removeItem('teacherAuthToken')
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

    const response = await fetch(apiUrl(url), { ...options, headers })

    if (response.status === 401) {
      isLoggedIn.value = false
      authToken.value = null
      localStorage.removeItem('teacherAuthToken')
      localStorage.removeItem(TEACHER_DATA_KEY)
      throw new Error('登录已过期，请重新登录')
    }

    return response
  }

  const restoreSession = async () => {
    const token = localStorage.getItem('teacherAuthToken')
    if (!token) return

    if (isTokenExpired(token)) {
      localStorage.removeItem('teacherAuthToken')
      localStorage.removeItem(TEACHER_DATA_KEY)
      localStorage.removeItem(TEACHER_SUBJECTS_KEY)
      localStorage.removeItem(SELECTED_SUBJECT_KEY)
      authToken.value = null
      return
    }

    authToken.value = token

    const loaded = loadTeacherData()
    if (loaded) {
      initSelectedStudent()
      isLoggedIn.value = true
    }

    try {
      const response = await fetch(apiUrl('api/auth/me'), {
        headers: { 'Authorization': `Bearer ${token}` }
      })

      if (response.ok) {
        const data = await response.json()
        if (data.success) {
          userInfo.value = data.userInfo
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
          if (teacherSubjects.value.length === 1 && selectedSubject.value == null) {
            selectedSubject.value = teacherSubjects.value[0]
          }

          initSelectedStudent()
          saveTeacherData()
        }
      } else if (response.status === 401) {
        localStorage.removeItem('teacherAuthToken')
        localStorage.removeItem(TEACHER_DATA_KEY)
        localStorage.removeItem(TEACHER_SUBJECTS_KEY)
        localStorage.removeItem(SELECTED_SUBJECT_KEY)
        authToken.value = null
        isLoggedIn.value = false
        userInfo.value = null
        students.value = []
        isTeacher.value = false
        teacherSubjects.value = []
        selectedSubject.value = null
      }
    } catch {
    }
  }

  // 科目选择相关函数
  const setSelectedSubject = (subjectId: number | null) => {
    selectedSubject.value = subjectId
    saveTeacherData()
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
    isTeacher,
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
    resolveImageUrl,
    setSelectedSubject,
  }
}
