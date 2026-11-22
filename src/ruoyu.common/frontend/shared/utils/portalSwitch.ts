import type { PortalRole } from './portalAccess'

export const portalStorageKeys = {
  student: { path: '/', access: 'authToken', refresh: 'userRefreshToken', data: 'userData' },
  teacher: { path: '/teacher/', access: 'teacherAuthToken', refresh: 'teacherRefreshToken', data: 'teacherData' },
} as const
const pending = new Map<PortalRole, string>()
const preferenceKey = (accountId: string) => `defaultPortal:${accountId}`

export function preferredPortal(accountId: string, storage: Storage = localStorage): PortalRole | null {
  const role = storage.getItem(preferenceKey(accountId))
  return role === 'student' || role === 'teacher' ? role : null
}

export async function switchToDefaultPortal(source: PortalRole, accountId: string, token: string): Promise<boolean> {
  const target = preferredPortal(accountId)
  return !target || target === source || switchPortal(source, target, accountId, token)
}

interface SwitchOptions {
  preserveDefaultOnDenial?: boolean
  remember?: boolean
  request?: typeof fetch
  storage?: Storage
  navigate?: (path: string) => void
}

/** Use only this Portal's credentials; replace a destination only after a confirmed same-account grant. */
export async function switchPortal(source: PortalRole, target: PortalRole, accountId: string, accessToken: string,
  { remember = false, preserveDefaultOnDenial = false, request = fetch, storage = localStorage,
    navigate = path => window.location.assign(path) }: SwitchOptions = {}): Promise<boolean> {
  if (source === target) return true
  const from = portalStorageKeys[source], to = portalStorageKeys[target]
  if (!from || !to || pending.get(source) === accessToken) return true
  const refreshToken = storage.getItem(from.refresh)
  if (!accountId || !accessToken || !refreshToken) return false
  if (storage.getItem(from.access) !== accessToken) throw new Error('账号已变化，请重新打开账号菜单')
  const targetAccess = storage.getItem(to.access), targetRefresh = storage.getItem(to.refresh)
  const current = () => storage.getItem(from.access) === accessToken && storage.getItem(from.refresh) === refreshToken
    && storage.getItem(to.access) === targetAccess && storage.getItem(to.refresh) === targetRefresh
  const controller = new AbortController()
  const timer = setTimeout(() => controller.abort(), 10000)
  pending.set(source, accessToken)
  try {
    const response = await request(`${to.path}api/auth/sso`, {
      method: 'POST', credentials: 'omit', cache: 'no-store', signal: controller.signal,
      headers: { Authorization: `Bearer ${accessToken}`, 'Content-Type': 'application/json' },
      body: JSON.stringify({ refreshToken }),
    }).catch(() => { throw new Error('切换暂时不可用，请稍后重试') })
    if (!current()) throw new Error('账号已变化，本次切换已取消')
    if (response.status === 401) return false
    if (response.status === 403) {
      if (!preserveDefaultOnDenial && preferredPortal(accountId, storage) === target) storage.removeItem(preferenceKey(accountId))
      throw new Error('当前账号没有目标门户权限，或目标登录方式不可用')
    }
    if (!response.ok) throw new Error('切换暂时不可用，请稍后重试')
    const data = await response.json().catch(() => { throw new Error('切换结果校验失败，请重试') })
    if (!current()) throw new Error('账号已变化，本次切换已取消')
    if (data?.success !== true || data.userInfo?.userId !== accountId
      || typeof data.accessToken !== 'string' || !data.accessToken.trim()
      || typeof data.refreshToken !== 'string' || !data.refreshToken.trim()
      || (target === 'teacher' && data.isTeacher !== true)
      || (target === 'student' && (!Array.isArray(data.students) || !data.students.some((s: { id?: string }) => typeof s?.id === 'string' && s.id.trim()))))
      throw new Error('切换结果校验失败，请重新登录')
    const writes = new Map<string, string | null>([
      [to.data, JSON.stringify({ userInfo: data.userInfo, students: data.students || [], hasStudent: data.hasStudent !== false, isTeacher: data.isTeacher })],
      [to.refresh, data.refreshToken],
    ])
    if (target !== 'student') {
      writes.set(`${target}Subjects`, JSON.stringify(data.userInfo.subjects || []))
      writes.set(`${target}SelectedSubject`, null)
    }
    writes.set(target === 'student' ? 'lastSelectedStudentId' : `${target}LastSelectedStudentId`, null)
    writes.set(to.access, data.accessToken)
    if (remember) writes.set(preferenceKey(accountId), target)
    const previous = new Map([...writes.keys()].map(key => [key, storage.getItem(key)]))
    try {
      for (const [key, value] of writes) value === null ? storage.removeItem(key) : storage.setItem(key, value)
    } catch {
      for (const [key, value] of previous) {
        try { value === null ? storage.removeItem(key) : storage.setItem(key, value) } catch { /* Storage can be unavailable. */ }
      }
      throw new Error('无法保存登录状态，本次切换已取消')
    }
    navigate(to.path)
    return true
  } finally {
    clearTimeout(timer)
    if (pending.get(source) === accessToken) pending.delete(source)
  }
}
