import { ref } from 'vue'

const isLoggedIn = ref(false)
const showLoginDialog = ref(false)
const userInfo = ref(null)
const authToken = ref(null)
const students = ref([])
const hasStudent = ref(true)
const selectedStudent = ref(null)
const showStudentSelector = ref(false)

const LAST_SELECTED_STUDENT_KEY = 'lastSelectedStudentId'
const USER_DATA_KEY = 'userData'

const saveUserData = () => {
  const data = {
    userInfo: userInfo.value,
    students: students.value,
    hasStudent: hasStudent.value,
  }
  localStorage.setItem(USER_DATA_KEY, JSON.stringify(data))
}

const loadUserData = () => {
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
    return
  }
  if (students.value.length === 1) {
    selectedStudent.value = students.value[0]
    return
  }
  const lastId = localStorage.getItem(LAST_SELECTED_STUDENT_KEY)
  if (lastId) {
    const found = students.value.find(s => s.id === lastId)
    if (found) {
      selectedStudent.value = found
      return
    }
  }
  selectedStudent.value = students.value[0]
}

export function useAuth() {
  const login = async (credentials) => {
    const response = await fetch('/api/auth/sms-login', {
      method: 'POST',
      headers: { 'Content-Type': 'application/json' },
      body: JSON.stringify({
        phone: credentials.phone,
        code: credentials.code
      })
    })

    const data = await response.json()

    if (!data.success) {
      throw new Error(data.message || '登录失败')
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
    saveUserData()

    return data
  }

  const logout = () => {
    isLoggedIn.value = false
    userInfo.value = null
    authToken.value = null
    students.value = []
    hasStudent.value = true
    selectedStudent.value = null
    localStorage.removeItem(LAST_SELECTED_STUDENT_KEY)
    localStorage.removeItem('authToken')
    localStorage.removeItem(USER_DATA_KEY)
  }

  const showLogin = () => {
    showLoginDialog.value = true
  }

  const hideLogin = () => {
    showLoginDialog.value = false
  }

  const selectStudent = (student) => {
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

  const apiFetch = async (url, options = {}) => {
    const token = authToken.value || localStorage.getItem('authToken')
    const headers = {
      ...options.headers,
    }
    if (token) {
      headers['Authorization'] = `Bearer ${token}`
    }
    if (!(options.body instanceof FormData)) {
      headers['Content-Type'] = headers['Content-Type'] || 'application/json'
    }
    return fetch(url, { ...options, headers })
  }

  const restoreSession = async () => {
    const token = localStorage.getItem('authToken')
    if (!token) return

    authToken.value = token

    const loaded = loadUserData()
    if (loaded) {
      initSelectedStudent()
    }

    try {
      const response = await fetch('/api/auth/me', {
        headers: { 'Authorization': `Bearer ${token}` }
      })

      if (response.ok) {
        const data = await response.json()
        if (data.success) {
          isLoggedIn.value = true
          userInfo.value = data.userInfo
          students.value = data.students || []
          hasStudent.value = data.hasStudent !== false
          initSelectedStudent()
          saveUserData()
        } else {
          logout()
        }
      } else if (response.status === 401) {
        logout()
      } else {
        if (loaded) {
          isLoggedIn.value = true
        }
      }
    } catch {
      if (loaded) {
        isLoggedIn.value = true
      }
    }
  }

  return {
    isLoggedIn,
    userInfo,
    authToken,
    students,
    hasStudent,
    selectedStudent,
    showLoginDialog,
    showStudentSelector,
    login,
    logout,
    showLogin,
    hideLogin,
    selectStudent,
    openStudentSelector,
    closeStudentSelector,
    initSelectedStudent,
    apiFetch,
    restoreSession,
  }
}
