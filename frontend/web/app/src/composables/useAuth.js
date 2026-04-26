import { ref } from 'vue'

const isLoggedIn = ref(false)
const showLoginDialog = ref(false)
const userInfo = ref(null)

export function useAuth() {
  const login = async (credentials) => {
    console.log('Login with:', credentials)
    await new Promise((resolve) => setTimeout(resolve, 1500))
    isLoggedIn.value = true
    userInfo.value = { phone: credentials.phone }
    return userInfo.value
  }

  const logout = () => {
    isLoggedIn.value = false
    userInfo.value = null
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
    showLoginDialog,
    login,
    logout,
    showLogin,
    hideLogin,
  }
}
