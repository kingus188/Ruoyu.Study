import type { PortalRole } from './portalAccess'

export const portalStorageKeys = {
  student: { session: 'userPortalSession', path: '/', access: 'authToken', refresh: 'userRefreshToken', data: 'userData' },
  teacher: { session: 'teacherPortalSession', path: '/teacher/', access: 'teacherAuthToken', refresh: 'teacherRefreshToken', data: 'teacherData' },
} as const

// This per-tab preference is optional, even after a successful portal handoff.
export function rememberAgentSource(portal: PortalRole) {
  try {
    sessionStorage.setItem('agent-source', portal)
  } catch {
    // A missing, blocked or full store must not interrupt sign-in or navigation.
  }
}

export function consumeAgentSource(portal: PortalRole): boolean {
  try {
    if (sessionStorage.getItem('agent-source') !== portal) return false
    sessionStorage.removeItem('agent-source')
    return true
  } catch {
    return false
  }
}

const pending = new Map<PortalRole, string>()
// A portal handoff that does not answer within this budget is aborted and retried by the caller.
const SWITCH_REQUEST_TIMEOUT_MS = 10_000
const preferenceKey = (accountId: string) => `defaultPortal:${accountId}`

export function preferredPortal(accountId: string, storage: Storage = localStorage): PortalRole | null {
  const value = storage.getItem(preferenceKey(accountId))
  return value === 'student' || value === 'teacher' ? value : null
}

interface SwitchOptions {
  remember?: boolean
  request?: typeof fetch
  storage?: Storage
  navigate?: (path: string) => void
}

/** Use only this Portal's credentials; replace a destination only after a confirmed same-account grant. */
export async function switchPortal(source: PortalRole, target: PortalRole, accountId: string, accessToken: string,
  { request = fetch, storage = localStorage, remember = false,
    navigate = path => window.location.replace(path) }: SwitchOptions = {}): Promise<boolean> {
  if (source === target) return true
  const from = portalStorageKeys[source], to = portalStorageKeys[target]
  if (!from || !to || pending.get(source) === accessToken) return true
  const refreshToken = storage.getItem(from.refresh)
  const session = storage.getItem(from.session)
  if (!accountId || !accessToken || (!refreshToken && !session)) return false
  if (storage.getItem(from.access) !== accessToken) throw new Error('账号已变化，请重新登录')
  const targetAccess = storage.getItem(to.access), targetRefresh = storage.getItem(to.refresh)
  const current = () => storage.getItem(from.session) === session && storage.getItem(from.access) === accessToken && storage.getItem(from.refresh) === refreshToken
    && storage.getItem(to.access) === targetAccess && storage.getItem(to.refresh) === targetRefresh
  const controller = new AbortController()
  const timer = setTimeout(() => controller.abort(), SWITCH_REQUEST_TIMEOUT_MS)
  pending.set(source, accessToken)
  try {
    const response = await request(`${to.path}api/auth/sso`, {
      method: 'POST', credentials: session ? 'same-origin' : 'omit', cache: 'no-store', signal: controller.signal,
      headers: { ...(session ? { 'X-Portal-Session': session } : {}), Authorization: `Bearer ${accessToken}`, 'Content-Type': 'application/json' },
      body: JSON.stringify({ refreshToken: session ? '' : refreshToken }),
    }).catch(() => { throw new Error('切换暂时不可用，请稍后重试') })
    if (!current()) throw new Error('账号已变化，本次切换已取消')
    if (response.status === 401) return false
    if (response.status === 403) {
      throw new Error('当前账号没有目标门户权限，或目标登录方式不可用')
    }
    if (!response.ok) throw new Error('切换暂时不可用，请稍后重试')
    const data = await response.json().catch(() => { throw new Error('切换结果校验失败，请重试') })
    if (!current()) throw new Error('账号已变化，本次切换已取消')
    const nextSession = response.headers?.get('X-Portal-Session')
    if (data?.success !== true || data.userInfo?.userId !== accountId
      || typeof data.accessToken !== 'string' || !data.accessToken.trim()
      || (session ? !nextSession || !/^[a-f0-9]{32}$/.test(nextSession) : typeof data.refreshToken !== 'string' || !data.refreshToken.trim())
      || data.isTeacher !== true
      || (target === 'student' && (data.studentPortalEnabled !== true || data.studentLookupConfirmed !== true
        || !Array.isArray(data.students) || !data.students.some((student: { id?: string }) => typeof student?.id === 'string' && student.id.trim()))))
      throw new Error('切换结果校验失败，请重新登录')
    const writes = new Map<string, string | null>([
      [to.data, JSON.stringify({ userInfo: data.userInfo, students: data.students || [], hasStudent: data.hasStudent !== false, isTeacher: data.isTeacher })],
      [to.refresh, session ? null : data.refreshToken], [to.session, nextSession || null],
    ])
    if (target === 'teacher') {
      writes.set('teacherSubjects', JSON.stringify(data.userInfo.subjects || []))
      writes.set('teacherSelectedSubject', null)
      writes.set('teacherLastSelectedStudentId', null)
    } else {
      writes.set('lastSelectedStudentId', null)
    }
    writes.set(to.access, data.accessToken)
    if (remember) writes.set(preferenceKey(accountId), target)
    // A completed handoff must not silently sign the teacher back in after teacher-site logout.
    for (const key of [from.access, from.refresh, from.session, from.data, 'lastSelectedStudentId']) writes.set(key, null)
    const previous = new Map([...writes.keys()].map(key => [key, storage.getItem(key)]))
    try {
      for (const [key, value] of writes) value === null ? storage.removeItem(key) : storage.setItem(key, value)
    } catch {
      for (const [key, value] of previous) {
        try { value === null ? storage.removeItem(key) : storage.setItem(key, value) } catch { /* Storage can be unavailable. */ }
      }
      throw new Error('无法保存登录状态，本次切换已取消')
    }
    rememberAgentSource(target)
    navigate(to.path)
    return true
  } finally {
    clearTimeout(timer)
    if (pending.get(source) === accessToken) pending.delete(source)
  }
}
