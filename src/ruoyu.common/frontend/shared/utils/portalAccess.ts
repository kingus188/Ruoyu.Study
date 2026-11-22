export type PortalRole = 'student' | 'teacher'

interface PortalAccessRequest {
  role: PortalRole
  accountId: string
  token: string
  meUrl: string
  signal: AbortSignal
}

function object(value: unknown): Record<string, unknown> | null {
  return value !== null && typeof value === 'object' && !Array.isArray(value)
    ? value as Record<string, unknown> : null
}

/** Read fresh, account-scoped membership facts. This controls navigation only. */
export async function resolvePortalAccess(
  options: PortalAccessRequest,
  request: typeof fetch = fetch,
): Promise<PortalRole[]> {
  const current: PortalRole[] = [options.role]
  if (!options.accountId || !options.token) return current

  async function read(url: string) {
    try {
      const response = await request(url, {
        cache: 'no-store',
        headers: { Authorization: `Bearer ${options.token}` },
        signal: options.signal,
      })
      if (response.status !== 200) return null
      const data: unknown = await response.json()
      options.signal.throwIfAborted()
      return object(data)
    } catch {
      options.signal.throwIfAborted()
      return null
    }
  }

  const self = await read(options.meUrl)
  if (self?.success !== true || object(self.userInfo)?.userId !== options.accountId) return current

  // Learner access requires a fresh account mapping, not a cached student list.
  const hasStudent = Array.isArray(self.students) && self.students.some(student => {
    const id = object(student)?.id
    return typeof id === 'string' && id.trim().length > 0
  })
  const teacher = options.role === 'student' ? await read('/api/auth/check-teacher') : null
  const allowed: PortalRole[] = []
  if (options.role === 'student' || hasStudent) allowed.push('student')
  if (options.role === 'teacher' || teacher?.isTeacher === true) allowed.push('teacher')
  return allowed
}
