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
  }
}
