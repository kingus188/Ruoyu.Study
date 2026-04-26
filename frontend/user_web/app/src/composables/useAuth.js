import { ref } from 'vue'

const isLoggedIn = ref(false)
const showLoginDialog = ref(false)
const userInfo = ref(null)
const authToken = ref(null)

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
      throw new Error(data.message || 'Login failed')
    }

    isLoggedIn.value = true
    authToken.value = data.accessToken
    userInfo.value = data.userInfo
    return data
  }

  const logout = () => {
    isLoggedIn.value = false
    userInfo.value = null
    authToken.value = null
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
    showLoginDialog,
    login,
    logout,
    showLogin,
    hideLogin,
  }
}
