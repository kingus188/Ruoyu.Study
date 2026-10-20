import type { PortalRole } from './portalAccess'

export const portalStorageKeys = {
  student: { path: '/', access: 'authToken', refresh: 'userRefreshToken', data: 'userData' },
  teacher: { path: '/teacher/', access: 'teacherAuthToken', refresh: 'teacherRefreshToken', data: 'teacherData' },
  assistant: { path: '/assistant/', access: 'assistantAuthToken', refresh: 'assistantRefreshToken', data: 'assistantData' },
} as const
const pending = new Set<PortalRole>()

/** Use only this Portal's credentials; replace a destination only after a confirmed same-account grant. */
export async function switchPortal(source: PortalRole, target: PortalRole, accountId: string, accessToken: string,
  request: typeof fetch = fetch, storage: Storage = localStorage,
  navigate: (path: string) => void = path => window.location.assign(path)): Promise<boolean> {
  if (source === target) return true
  const from = portalStorageKeys[source], to = portalStorageKeys[target]
  if (!from || !to || pending.has(source)) return true
  const refreshToken = storage.getItem(from.refresh)
  if (!accountId || !accessToken || !refreshToken) return false
  if (storage.getItem(from.access) !== accessToken) throw new Error('账号已变化，请重新打开账号菜单')
  const targetAccess = storage.getItem(to.access), targetRefresh = storage.getItem(to.refresh)
  const current = () => storage.getItem(from.access) === accessToken && storage.getItem(from.refresh) === refreshToken
    && storage.getItem(to.access) === targetAccess && storage.getItem(to.refresh) === targetRefresh
  const controller = new AbortController()
  const timer = setTimeout(() => controller.abort(), 10000)
  pending.add(source)
  try {
    const response = await request(`${to.path}api/auth/sso`, {
      method: 'POST', credentials: 'omit', cache: 'no-store', signal: controller.signal,
      headers: { Authorization: `Bearer ${accessToken}`, 'Content-Type': 'application/json' },
      body: JSON.stringify({ refreshToken }),
    }).catch(() => { throw new Error('切换暂时不可用，请稍后重试') })
    if (!current()) throw new Error('账号已变化，本次切换已取消')
    if (response.status === 401) return false
    if (response.status === 403) throw new Error('当前账号没有目标门户权限，或目标登录方式不可用')
    if (!response.ok) throw new Error('切换暂时不可用，请稍后重试')
    const data = await response.json().catch(() => { throw new Error('切换结果校验失败，请重试') })
    if (!current()) throw new Error('账号已变化，本次切换已取消')
    if (data?.success !== true || data.userInfo?.userId !== accountId
      || typeof data.accessToken !== 'string' || !data.accessToken.trim()
      || typeof data.refreshToken !== 'string' || !data.refreshToken.trim()
      || (target === 'teacher' && data.isTeacher !== true)
      || (target === 'assistant' && data.isAssistant !== true)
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
    pending.delete(source)
  }
}
