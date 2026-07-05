import { ref, provide, computed } from 'vue'
import type { Ref } from 'vue'
import type { AssistantUserInfo, Student, LoginCredentials, LoginResponse, JwtPayload } from '@/types'
import { STUDENT_CONTEXT_KEY, type StudentContext, type SharedStudent } from '@shared/composables/useStudentContext'

const isLoggedIn = ref(false)
const showLoginDialog = ref(false)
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
// 助教没有关联学生列表，上传时需手动指定目标学生 ID
const targetStudentId = ref<string | null>(null)

const ASSISTANT_DATA_KEY = 'assistantData'
const LAST_SELECTED_STUDENT_KEY = 'assistantLastSelectedStudentId'
const ASSISTANT_SUBJECTS_KEY = 'assistantSubjects'
const SELECTED_SUBJECT_KEY = 'assistantSelectedSubject'
const TARGET_STUDENT_ID_KEY = 'assistantTargetStudentId'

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

const saveAssistantData = () => {
  const data = {
    userInfo: userInfo.value,
    students: students.value,
    hasStudent: hasStudent.value,
  }
  localStorage.setItem(ASSISTANT_DATA_KEY, JSON.stringify(data))
  localStorage.setItem(ASSISTANT_SUBJECTS_KEY, JSON.stringify(assistantSubjects.value))
  localStorage.setItem(SELECTED_SUBJECT_KEY, JSON.stringify(selectedSubject.value))
  localStorage.setItem(TARGET_STUDENT_ID_KEY, JSON.stringify(targetStudentId.value))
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
    const targetRaw = localStorage.getItem(TARGET_STUDENT_ID_KEY)
    if (targetRaw) {
      targetStudentId.value = JSON.parse(targetRaw)
    }
    return !!data.userInfo
  } catch {
    return false
  }
}

const initSelectedStudent = () => {
  // 助教没有关联学生列表，selectedStudent 始终为 null
  selectedStudent.value = null
  defaultStudentId.value = null
}

const setDefaultStudent = async (_studentId: string | null) => {
  // 助教不绑定学生，此函数保留为空实现以兼容组件引用
  defaultStudentId.value = null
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

    // 助教端登录校验由后端 callback 机制保证，前端不再检查 isTeacher/isAssistant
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
    isLoggedIn.value = false
    userInfo.value = null
    authToken.value = null
    students.value = []
    hasStudent.value = true
    selectedStudent.value = null
    defaultStudentId.value = null
    assistantSubjects.value = []
    selectedSubject.value = null
    targetStudentId.value = null
    localStorage.removeItem(LAST_SELECTED_STUDENT_KEY)
    localStorage.removeItem('assistantAuthToken')
    localStorage.removeItem('assistantRefreshToken')
    localStorage.removeItem(ASSISTANT_DATA_KEY)
    localStorage.removeItem(ASSISTANT_SUBJECTS_KEY)
    localStorage.removeItem(SELECTED_SUBJECT_KEY)
    localStorage.removeItem(TARGET_STUDENT_ID_KEY)
  }

  // action 参数仅为兼容共享组件 (UploadZone) 调用 showLogin('upload') 的签名，
  // assistant_portal 不消费此参数（无 PendingAction 概念），保持空实现。
  const showLogin = (_action?: string) => {
    showLoginDialog.value = true
  }

  const hideLogin = () => {
    showLoginDialog.value = false
  }

  const selectStudent = (_student: Student) => {
    // 助教不绑定学生，此函数保留为空实现以兼容组件引用
  }

  const openStudentSelector = () => {
    showStudentSelector.value = true
  }

  const closeStudentSelector = () => {
    showStudentSelector.value = false
  }

  const setTargetStudentId = (id: string | null) => {
    targetStudentId.value = id
    localStorage.setItem(TARGET_STUDENT_ID_KEY, JSON.stringify(id))
  }

  const apiFetch = async (url: string, options: RequestInit = {}): Promise<Response> => {
    const token = authToken.value || localStorage.getItem('assistantAuthToken')

    if (!token || isTokenExpired(token)) {
      isLoggedIn.value = false
      authToken.value = null
      localStorage.removeItem('assistantAuthToken')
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
      localStorage.removeItem('assistantAuthToken')
      localStorage.removeItem(ASSISTANT_DATA_KEY)
      throw new Error('登录已过期，请重新登录')
    }

    return response
  }

  const restoreSession = async () => {
    const token = localStorage.getItem('assistantAuthToken')
    if (!token) return

    if (isTokenExpired(token)) {
      localStorage.removeItem('assistantAuthToken')
      localStorage.removeItem(ASSISTANT_DATA_KEY)
      localStorage.removeItem(ASSISTANT_SUBJECTS_KEY)
      localStorage.removeItem(SELECTED_SUBJECT_KEY)
      localStorage.removeItem(TARGET_STUDENT_ID_KEY)
      authToken.value = null
      return
    }

    authToken.value = token

    const loaded = loadAssistantData()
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
          saveAssistantData()
        }
      } else if (response.status === 401) {
        localStorage.removeItem('assistantAuthToken')
        localStorage.removeItem(ASSISTANT_DATA_KEY)
        localStorage.removeItem(ASSISTANT_SUBJECTS_KEY)
        localStorage.removeItem(SELECTED_SUBJECT_KEY)
        localStorage.removeItem(TARGET_STUDENT_ID_KEY)
        authToken.value = null
        isLoggedIn.value = false
        userInfo.value = null
        students.value = []
        assistantSubjects.value = []
        selectedSubject.value = null
        targetStudentId.value = null
      }
    } catch {
    }
  }

  // 科目选择相关函数
  const setSelectedSubject = (subjectId: number | null) => {
    selectedSubject.value = subjectId
    saveAssistantData()
  }

  // provide StudentContext for useStudentContext() consumers (StudentSelector / ReviewDetail / AppendImages / RecordDetail)
  // assistant_portal: currentStudentId 取自 targetStudentId（手动输入），currentStudentIsDefault 始终 false
  // students/selectedStudent 始终为空，selectStudent/setDefaultStudent 为空实现，保留以兼容 StudentSelector 引用
  provide(STUDENT_CONTEXT_KEY, {
    currentStudentId: computed(() => targetStudentId.value),
    currentStudentIsDefault: computed(() => false),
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
    assistantSubjects,
    selectedSubject,
    targetStudentId,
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
    setTargetStudentId,
  }
}
