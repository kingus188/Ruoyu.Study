import { ref } from 'vue'

const isLoggedIn = ref(false)
const showLoginDialog = ref(false)
const userInfo = ref(null)
const authToken = ref(null)
const students = ref([])
const hasStudent = ref(true)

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
    return data
  }

  const logout = () => {
    isLoggedIn.value = false
    userInfo.value = null
    authToken.value = null
    students.value = []
    hasStudent.value = true
  }

  const showLogin = () => {
    showLoginDialog.value = true
  }

  const hideLogin = () => {
    showLoginDialog.value = false
  }

  return {
    isLoggedIn,
    userInfo,
    authToken,
    students,
    hasStudent,
    showLoginDialog,
    login,
    logout,
    showLogin,
    hideLogin,
  }
}
