import type { LoginCredentials, LoginOptions, LoginSuccess } from '@shared/types/auth'
import { notifyBrowserChannel } from '@shared/utils/browserChannel'

const capability = 'browser-session-enabled'
const headers = { 'X-Browser-Session': '1' }
let pendingLogout: Promise<void> | undefined

// Browser handoff is optional. Keep logout working in this tab if caching its flag fails.
let browserSessionEnabled = false
function rememberBrowserSession() {
  browserSessionEnabled = true
  try { localStorage.setItem(capability, '1') } catch { /* Optional capability hint. */ }
}

function hasBrowserSession() {
  if (browserSessionEnabled) return true
  try { return localStorage.getItem(capability) === '1' } catch { return false }
}

async function updateBrowserSession(logout: boolean): Promise<void> {
  try {
    await fetch('/oauth2/session/bootstrap' + (logout ? '/logout' : ''), {
      method: 'POST', headers, credentials: 'same-origin', redirect: 'error', cache: 'no-store',
      keepalive: logout, signal: AbortSignal.timeout(5000),
    })
  } catch {
    // A failed handoff leaves the browser in the pending state. Never repeat a grant.
  } finally {
    notifyBrowserChannel('browser-session')
  }
}

export function endBrowserSession(session?: string | null, prefix = '/'): void {
  if (session) {
    // Start the server-side fence before discarding the browser's local handles.
    const revoke = fetch(prefix + 'api/auth/session/logout', {
      method: 'POST', credentials: 'same-origin', keepalive: true, redirect: 'error',
      headers: { 'X-Portal-Session': session }, signal: AbortSignal.timeout(10000),
    })
    for (const key of ['authToken', 'teacherAuthToken', 'teacherRefreshToken', 'userRefreshToken',
      'userData', 'teacherData', 'userPortalSession', 'teacherPortalSession', 'teacherSubjects',
      'lastSelectedStudentId', 'teacherSelectedSubject', 'teacherLastSelectedStudentId']) localStorage.removeItem(key)
    localStorage.setItem('portal-session-ended', String(Date.now()))
    pendingLogout = revoke.then(response => {
      if (!response.ok) throw new Error('Sign-out failed')
    }).catch(() => {
      window.alert('服务器退出未确认，请检查网络并重新登录后退出。')
    }).then(() => updateBrowserSession(true))
  } else if (hasBrowserSession()) pendingLogout = updateBrowserSession(true)
}

const invalidResponse = '服务器响应异常，请稍后重试'

export class SmsLoginDisabledError extends Error {
  readonly code = 'SMS_LOGIN_DISABLED'
  constructor() {
    super('短信登录已停用，请使用账号密码登录')
    this.name = 'SmsLoginDisabledError'
  }
}

function isObject(data: unknown): data is Record<string, unknown> {
  return data !== null && typeof data === 'object' && !Array.isArray(data)
}

function isSmsDisabled(response: Response, data: unknown): boolean {
  return response.status === 403 && isObject(data) && data.success === false
    && data.code === 'SMS_LOGIN_DISABLED' && typeof data.message === 'string'
}

async function readJson(response: Response, signal?: AbortSignal): Promise<unknown> {
  signal?.throwIfAborted()
  try {
    const data: unknown = await response.json()
    signal?.throwIfAborted()
    return data
  } catch {
    signal?.throwIfAborted()
    throw new Error(invalidResponse)
  }
}

export async function requestLoginOptions(
  resolveUrl: (path: string) => string,
  signal: AbortSignal,
): Promise<LoginOptions> {
  signal.throwIfAborted()
  if (pendingLogout) await pendingLogout
  const response = await fetch(resolveUrl('api/auth/login-options'), { cache: 'no-store', headers, signal })
  if (response.headers?.get('X-Browser-Session') === '1') rememberBrowserSession()
  signal.throwIfAborted()
  if (response.status !== 200) throw new Error(invalidResponse)
  const data = await readJson(response, signal)
  if (!isObject(data) || Object.keys(data).length !== 2
    || typeof data.passwordEnabled !== 'boolean' || typeof data.smsLoginEnabled !== 'boolean') {
    throw new Error(invalidResponse)
  }
  return { passwordEnabled: data.passwordEnabled, smsLoginEnabled: data.smsLoginEnabled }
}

export async function requestSmsCode(
  phone: string,
  resolveUrl: (path: string) => string,
  signal: AbortSignal,
): Promise<void> {
  const failureMessage = '验证码发送失败，请稍后重试'
  signal.throwIfAborted()
  try {
    const response = await fetch(resolveUrl('api/auth/send-sms-code'), {
      method: 'POST', headers: { 'Content-Type': 'application/json' },
      body: JSON.stringify({ phone }), signal,
    })
    signal.throwIfAborted()
    const data = await readJson(response, signal)
    if (isSmsDisabled(response, data)) throw new SmsLoginDisabledError()
    if (response.status !== 200 || !isObject(data) || data.success !== true) throw new Error(failureMessage)
  } catch (error: unknown) {
    signal.throwIfAborted()
    if (error instanceof SmsLoginDisabledError) throw error
    throw new Error(failureMessage)
  }
}

export async function requestLogin<T>(
  credentials: LoginCredentials,
  resolveUrl: (path: string) => string,
  signal?: AbortSignal,
): Promise<LoginSuccess<T>> {
  signal?.throwIfAborted()
  const passwordMode = credentials.method === 'password'
  const failureMessage = passwordMode
    ? '登录失败，请检查账号密码及账号权限后重试'
    : '登录失败，请检查手机号、验证码及账号权限后重试'
  const body = passwordMode
    ? { username: credentials.username, password: credentials.password }
    : { phone: credentials.phone, code: credentials.code }
  if (Object.values(body).some(value => !value.trim())) {
    throw new Error(passwordMode ? '请输入账号和密码' : '请输入手机号和验证码')
  }

  if (pendingLogout) await pendingLogout
  let response: Response
  try {
    response = await fetch(resolveUrl(`api/auth/${passwordMode ? 'password' : 'sms'}-login`), {
      method: 'POST',
      headers: { 'Content-Type': 'application/json', ...headers, 'X-Portal-Session': 'managed' },
      body: JSON.stringify(body),
      signal,
    })
  } catch {
    signal?.throwIfAborted()
    throw new Error('网络连接异常，请检查网络后重试')
  }
  signal?.throwIfAborted()
  if (!passwordMode && response.status === 403) {
    const data = await readJson(response, signal)
    if (isSmsDisabled(response, data)) throw new SmsLoginDisabledError()
    throw new Error(invalidResponse)
  }
  if (!response.ok) {
    throw new Error(response.status === 400 ? failureMessage : invalidResponse)
  }

  let data: unknown
  try {
    data = await response.json()
  } catch {
    signal?.throwIfAborted()
    throw new Error(invalidResponse)
  }
  signal?.throwIfAborted()
  if (!data || typeof data !== 'object' || !('success' in data)) {
    throw new Error(invalidResponse)
  }
  if (data.success !== true) {
    // Do not display raw downstream messages, which may echo credentials.
    throw new Error(failureMessage)
  }
  const result = data as Record<string, unknown>
  const info = result.userInfo as { userId?: unknown } | null | undefined
  if (typeof result.accessToken !== 'string' || !result.accessToken.trim()
    || !info || typeof info.userId !== 'string' || !info.userId.trim()) {
    throw new Error(invalidResponse)
  }
  const students = result.students
  if (students != null && (!Array.isArray(students) || students.some(student =>
    !student || typeof student.id !== 'string' || typeof student.name !== 'string'))) {
    throw new Error(invalidResponse)
  }
  const subjects = (info as { subjects?: unknown }).subjects
  if (subjects != null && (!Array.isArray(subjects) || subjects.some(subject => typeof subject !== 'number'))) {
    throw new Error(invalidResponse)
  }
  const managed = response.headers?.get('X-Portal-Session')
  if (managed && /^[a-f0-9]{32}$/.test(managed)) {
    result.portalSession = managed
    const previous = localStorage.getItem('portal-session-account')
    if (previous && previous !== info.userId) {
      for (const key of ['authToken', 'teacherAuthToken', 'teacherRefreshToken', 'userRefreshToken',
        'userData', 'teacherData', 'userPortalSession', 'teacherPortalSession', 'teacherSubjects',
        'lastSelectedStudentId', 'teacherSelectedSubject', 'teacherLastSelectedStudentId']) localStorage.removeItem(key)
      localStorage.setItem('portal-session-ended', String(Date.now()))
    }
    localStorage.setItem('portal-session-account', info.userId)
  }
  const handoff = response.headers?.get('X-Browser-Session')
  if (handoff === '1' || handoff === 'unavailable') {
    rememberBrowserSession()
    await updateBrowserSession(handoff === 'unavailable')
    signal?.throwIfAborted()
  }
  return data as LoginSuccess<T>
}
