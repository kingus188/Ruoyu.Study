/**
 * Links that open one place in the student portal, used by teacher reminders.
 *
 * The student portal is served at `/` on the same origin as the teacher portal (`/teacher/`),
 * the same convention `portalSwitch` relies on, so a link is `<origin>/?go=...`.
 * A link only chooses where to land: signing in and every permission check stay unchanged.
 */
export type StudentLinkTarget = 'vocabulary' | 'listening' | 'homework'

export interface StudentLink {
  go: StudentLinkTarget
  /** The student the reminder is about; an account linked to several students switches to it. */
  student?: string
  /** A homework id, only for `go=homework`. */
  id?: string
}

export const STUDENT_LINK_PARAMS = ['go', 'student', 'id'] as const
const TARGETS: readonly string[] = ['vocabulary', 'listening', 'homework']
const ID_PATTERN = /^[A-Za-z0-9-]{1,64}$/

export function buildStudentLink(origin: string, link: StudentLink): string {
  const params = new URLSearchParams({ go: link.go })
  if (link.student) params.set('student', link.student)
  if (link.go === 'homework' && link.id) params.set('id', link.id)
  return `${origin.replace(/\/+$/, '')}/?${params.toString()}`
}

/** Reads a link from a query string; anything unknown or malformed is ignored rather than guessed. */
export function parseStudentLink(search: string): StudentLink | null {
  const params = new URLSearchParams(search)
  const go = params.get('go')
  if (!go || !TARGETS.includes(go)) return null
  const id = (key: string) => {
    const value = params.get(key)?.trim()
    return value && ID_PATTERN.test(value) ? value : undefined
  }
  const link: StudentLink = { go: go as StudentLinkTarget }
  const student = id('student')
  if (student) link.student = student
  const homework = go === 'homework' ? id('id') : undefined
  if (homework) link.id = homework
  return link
}

/** The query string without the link parameters, so a reload does not land again. */
export function stripStudentLink(search: string): string {
  const params = new URLSearchParams(search)
  for (const key of STUDENT_LINK_PARAMS) params.delete(key)
  const rest = params.toString()
  return rest ? `?${rest}` : ''
}
