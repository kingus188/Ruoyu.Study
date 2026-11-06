import { ref } from 'vue'
import {
  consoleAuthErrorMessage, consoleSignInUrl, createConsoleClient, readConsoleSession, takeConsoleAuthError,
} from '@shared/utils/consoleSession'

export type ConsoleState = 'loading' | 'anonymous' | 'expired' | 'authenticated' | 'error'

/** Console page state over the framework-free client in `utils/consoleSession`. */
export function useConsoleSession(options: { landingPath: string; apiBase?: string }) {
  const apiBase = options.apiBase ?? ''
  const client = createConsoleClient((input, init) => fetch(input, init), apiBase)
  const state = ref<ConsoleState>('loading')
  const displayName = ref<string | null>(null)
  const notice = ref<string | null>(consoleAuthErrorMessage(
    takeConsoleAuthError(window.location, url => window.history.replaceState(window.history.state, '', url))))
  const busy = ref(false)

  async function refresh() {
    state.value = 'loading'
    try {
      const session = await readConsoleSession((input, init) => fetch(input, init), apiBase)
      displayName.value = session.displayName
      state.value = session.authenticated ? 'authenticated' : session.requiresReauthentication ? 'expired' : 'anonymous'
    } catch {
      state.value = 'error'
    }
  }

  function signIn() {
    busy.value = true
    window.location.assign(consoleSignInUrl(apiBase, options.landingPath))
  }

  async function logout() {
    if (busy.value) return
    busy.value = true
    try {
      const signOutPage = await client.logout()
      if (signOutPage) {
        window.location.assign(signOutPage)
        return
      }
      displayName.value = null
      state.value = 'anonymous'
      notice.value = '已退出登录。'
    } catch {
      notice.value = '退出失败，请重试。'
    } finally {
      busy.value = false
    }
  }

  /** Marks the session as expired after a console API answered 401. */
  function expire() {
    displayName.value = null
    state.value = 'expired'
  }

  return { state, displayName, notice, busy, refresh, signIn, logout, expire, fetch: client.fetch }
}
