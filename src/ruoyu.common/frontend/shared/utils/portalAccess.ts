export type PortalRole = 'parent' | 'teacher' | 'assistant'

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

  if (options.role !== 'parent') {
    // Learner access requires a fresh account mapping, not a cached student list.
    const hasStudent = Array.isArray(self.students) && self.students.some(student => {
      const id = object(student)?.id
      return typeof id === 'string' && id.trim().length > 0
    })
    return hasStudent ? ['parent', options.role] : current
  }

  const [teacher, assistant] = await Promise.all([
    read('/api/auth/check-teacher'),
    read(`/assistant/api/auth/check-assistant?userId=${encodeURIComponent(options.accountId)}`),
  ])
  const isTeacher = teacher?.isTeacher === true
  const isAssistant = assistant?.isAssistant === true
  // Memberships are mutually exclusive; conflicting facts do not expose either.
  if (isTeacher && isAssistant) return current
  if (isTeacher) return ['parent', 'teacher']
  if (isAssistant) return ['parent', 'assistant']
  return current
}
