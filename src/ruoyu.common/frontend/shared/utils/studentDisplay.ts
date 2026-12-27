import { useToast } from '@shared/composables/useToast'
import type { SharedStudent } from '@shared/composables/useStudentContext'

// Derive labels from the complete roster, before filtering or moving the default to the top.
export function studentGrades(roster: SharedStudent[]) {
  const groups = new Map<string, string[]>()
  const grades = new Map<string, string>()
  for (const student of roster) {
    const grade = String(student.gradeName || student.grade || '年级未设置')
    grades.set(student.id, grade)
    const key = JSON.stringify([(student.name || '').trim().toLowerCase(), grade])
    const ids = groups.get(key) ?? []
    ids.push(student.id)
    groups.set(key, ids)
  }
  for (const ids of groups.values()) {
    if (ids.length < 2) continue
    // Use the shortest distinct suffix, never the full identifier. Stable ordering
    // distinguishes short IDs or colliding suffixes without disclosing more.
    let length = 4
    while (length < 8 && new Set(ids.map(id => id.slice(-length))).size !== ids.length) length++
    const useSuffix = ids.every(id => id.length > length)
      && new Set(ids.map(id => id.slice(-length))).size === ids.length
    ids.sort().forEach((id, i) => {
      const label = useSuffix ? 'ID …' + id.slice(-length) : '同名 ' + (i + 1)
      grades.set(id, grades.get(id) + ' · ' + label)
    })
  }
  return grades
}

let feedbackId: number | undefined

export function announceRosterRemoval(student: SharedStudent | null, roster: SharedStudent[]) {
  const message = student
    ? '所选学生已不在名单中，当前为 ' + student.name + ' · ' + studentGrades(roster).get(student.id)
    : '暂未获取到学生名单，请刷新页面重试'
  const { showToast, toastId } = useToast()
  showToast(message, 'warning')
  feedbackId = toastId.value
}

export function announceStudent(action: string, name: string, grade: string) {
  const { showToast, toastId } = useToast()
  showToast(`${action} ${name} · ${grade}`, 'success')
  feedbackId = toastId.value
}

export function dismissStudentFeedback() {
  const { toastId, dismissToast } = useToast()
  if (feedbackId !== undefined && toastId.value === feedbackId) dismissToast()
}
