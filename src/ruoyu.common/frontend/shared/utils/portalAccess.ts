export type PortalRole = 'student' | 'teacher'

interface StudentAdmission {
  success?: boolean
  userInfo?: { userId?: string } | null
  isTeacher?: boolean
  studentPortalEnabled?: boolean
  studentLookupConfirmed?: boolean
  students?: { id?: string }[] | null
}

export function hasDualPortalAccess(data: StudentAdmission | null, accountId: string): boolean {
  return !!accountId && data?.success === true && data.userInfo?.userId === accountId
    && data.isTeacher === true && data.studentPortalEnabled === true && data.studentLookupConfirmed === true
    && Array.isArray(data.students) && data.students.some(student => typeof student?.id === 'string' && !!student.id.trim())
}

export async function readDualPortalAccess(accountId: string, token: string, signal: AbortSignal): Promise<boolean> {
  if (!accountId || !token) return false
  const response = await fetch('/api/auth/me', {
    headers: { Authorization: `Bearer ${token}` }, cache: 'no-store', signal,
  })
  if (!response.ok) return false
  return hasDualPortalAccess(await response.json(), accountId)
}
