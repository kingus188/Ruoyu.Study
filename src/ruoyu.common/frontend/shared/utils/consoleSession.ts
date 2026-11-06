// Administration console client (ADR-0030). The console signs in through SignaCore hosted login
// and keeps a server-side session behind an HttpOnly cookie, so this module never sees a token:
// it reads the session status, starts sign-in by navigation, attaches the antiforgery token to
// writes and runs the prepared logout. It is framework-free so it can be tested in Node.

export type FetchLike = (input: string, init?: RequestInit) => Promise<Response>

export interface ConsoleSession {
  authenticated: boolean
  displayName: string | null
  requiresReauthentication: boolean
}

export const CONSOLE_CSRF_HEADER = 'X-SignaCore-CSRF'

const authErrorMessages: Record<string, string> = {
  denied: '该账号没有管理员权限，请换用管理员账号登录。',
  canceled: '已取消登录。',
  identity_unavailable: '认证服务暂时不可用，请稍后再试。',
  unavailable: '管理端尚未配置登录，请联系运维人员。',
  logout_failed: '退出确认未完成，本机已退出登录。',
  sign_in_failed: '登录未完成，请重试。',
}

/** The page message for a bounded `authError` value; unknown values read as a generic failure. */
export function consoleAuthErrorMessage(code: string | null): string | null {
  if (!code) return null
  return authErrorMessages[code] ?? authErrorMessages.sign_in_failed
}

/**
 * Reads `authError` from the landing URL and removes it, so a reload does not show it again.
 * Other query parameters and the hash are kept.
 */
export function takeConsoleAuthError(
  location: { pathname: string; search: string; hash: string },
  replace: (url: string) => void,
): string | null {
  const params = new URLSearchParams(location.search)
  const code = params.get('authError')
  if (code === null) return null
  params.delete('authError')
  const query = params.toString()
  replace(location.pathname + (query ? '?' + query : '') + location.hash)
  return code
}

/** The navigation target that starts sign-in and lands back on the console page. */
export function consoleSignInUrl(apiBase: string, landingPath: string): string {
  return `${apiBase}/api/console/auth/start?returnUrl=${encodeURIComponent(landingPath)}`
}

async function readData<T>(response: Response): Promise<T> {
  const body = await response.json() as { success?: boolean; data?: T }
  if (!response.ok || body.success !== true || body.data === undefined) throw new Error('console.unexpected_response')
  return body.data
}

/** The session status. A network or server failure throws; an anonymous browser is not a failure. */
export async function readConsoleSession(request: FetchLike, apiBase = ''): Promise<ConsoleSession> {
  const response = await request(`${apiBase}/api/console/auth/session`, { credentials: 'same-origin', cache: 'no-store' })
  const data = await readData<Partial<ConsoleSession>>(response)
  return {
    authenticated: data.authenticated === true,
    displayName: typeof data.displayName === 'string' && data.displayName ? data.displayName : null,
    requiresReauthentication: data.requiresReauthentication === true,
  }
}

const isUnsafe = (method: string | undefined) => !['GET', 'HEAD', 'OPTIONS', 'TRACE'].includes((method ?? 'GET').toUpperCase())

/**
 * A same-origin client for console routes. Writes carry the antiforgery token, fetched once and
 * fetched again once if the server rejects it as stale. Credentials are the session cookie only.
 */
export function createConsoleClient(request: FetchLike, apiBase = '') {
  let token: string | null = null

  async function csrfToken(refresh: boolean): Promise<string> {
    if (token && !refresh) return token
    const response = await request(`${apiBase}/api/console/auth/csrf`, { credentials: 'same-origin', cache: 'no-store' })
    const body = await response.json() as { token?: unknown }
    if (!response.ok || typeof body.token !== 'string' || !body.token) throw new Error('console.csrf_unavailable')
    token = body.token
    return token
  }

  async function send(path: string, init: RequestInit, refresh: boolean): Promise<Response> {
    const headers = new Headers(init.headers)
    if (isUnsafe(init.method)) headers.set(CONSOLE_CSRF_HEADER, await csrfToken(refresh))
    return request(`${apiBase}${path}`, { ...init, headers, credentials: 'same-origin', cache: 'no-store' })
  }

  async function fetchConsole(path: string, init: RequestInit = {}): Promise<Response> {
    const response = await send(path, init, false)
    if (!isUnsafe(init.method)) return response
    if (response.status !== 403 && response.status !== 400) return response
    // A stale token reads as 403 csrf_invalid on console routes and as the package's fixed
    // 400 csrf_rejected on its own logout endpoint.
    const body = await response.clone().json().catch(() => null) as { errorCode?: string; outcome?: string } | null
    const stale = (response.status === 403 && body?.errorCode === 'csrf_invalid')
      || (response.status === 400 && body?.outcome === 'csrf_rejected')
    return stale ? send(path, init, true) : response
  }

  /**
   * Ends the console session. Returns the SignaCore sign-out page to navigate to, or null when
   * only the local session ended (the upstream sign-out could not be prepared).
   */
  async function logout(): Promise<string | null> {
    const response = await fetchConsole('/api/console/auth/logout', { method: 'POST' })
    const data = await readData<{ logoutUrl?: unknown }>(response)
    return typeof data.logoutUrl === 'string' && data.logoutUrl ? data.logoutUrl : null
  }

  return { fetch: fetchConsole, logout }
}
