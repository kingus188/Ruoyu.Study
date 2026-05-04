import { ref } from 'vue'

const isLoggedIn = ref(false)
const showLoginDialog = ref(false)
const userInfo = ref(null)
const authToken = ref(null)
const isTeacher = ref(false)

const TEACHER_DATA_KEY = 'teacherData'

const decodeJwtPayload = (token) => {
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

const isTokenExpired = (token) => {
  const payload = decodeJwtPayload(token)
  if (!payload || !payload.exp) return false
  return Date.now() >= payload.exp * 1000
}

const saveTeacherData = () => {
  const data = {
    userInfo: userInfo.value,
    isTeacher: isTeacher.value,
  }
  localStorage.setItem(TEACHER_DATA_KEY, JSON.stringify(data))
}

const loadTeacherData = () => {
  try {
    const raw = localStorage.getItem(TEACHER_DATA_KEY)
    if (!raw) return false
    const data = JSON.parse(raw)
    if (data.userInfo) userInfo.value = data.userInfo
    if (data.isTeacher !== undefined) isTeacher.value = data.isTeacher
    return !!data.userInfo
  } catch {
    return false
  }
}

export function useAuth() {
  const login = async (credentials) => {
    let response
    try {
      response = await fetch('/api/auth/sms-login', {
        method: 'POST',
        headers: { 'Content-Type': 'application/json' },
        body: JSON.stringify({
          phone: credentials.phone,
          code: credentials.code
        })
      })
    } catch (networkError) {
      throw new Error('网络连接异常，请检查网络后重试')
    }

    let data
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

    if (data.accessToken) {
      localStorage.setItem('teacherAuthToken', data.accessToken)
    }
    saveTeacherData()

    return data
  }

  const logout = () => {
    isLoggedIn.value = false
    userInfo.value = null
    authToken.value = null
    isTeacher.value = false
    localStorage.removeItem('teacherAuthToken')
    localStorage.removeItem(TEACHER_DATA_KEY)
  }

  const showLogin = () => {
    showLoginDialog.value = true
  }

  const hideLogin = () => {
    showLoginDialog.value = false
  }

  const restoreSession = async () => {
    const token = localStorage.getItem('teacherAuthToken')
    if (!token) return

    if (isTokenExpired(token)) {
      localStorage.removeItem('teacherAuthToken')
      localStorage.removeItem(TEACHER_DATA_KEY)
      authToken.value = null
      return
    }

    authToken.value = token

    const loaded = loadTeacherData()
    if (loaded) {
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
          isTeacher.value = data.isTeacher
          saveTeacherData()
        }
      }
    } catch {
    }
  }

  return {
    isLoggedIn,
    userInfo,
    authToken,
    isTeacher,
    showLoginDialog,
    login,
    logout,
    showLogin,
    hideLogin,
    restoreSession,
  }
}
