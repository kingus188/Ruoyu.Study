import { ref } from 'vue'
import { useAuth } from './useAuth'
import { useHomework } from './useHomework'

const homeworkBadge = ref(0)
let badgeGeneration = 0
let badgeController: AbortController | null = null

export function useNavBadges() {
  const { isLoggedIn, selectedStudent, selectedSubject } = useAuth()
  const { fetchTeacherTasks } = useHomework()

  /**
   * Publishes the current student's submitted-homework count read from a task list response.
   * Pass null when the response carries no statusCounts; the badge keeps its value.
   */
  const publishHomeworkSubmittedCount = (count: number | null) => {
    if (count != null && Number.isFinite(count)) homeworkBadge.value = count
  }

  const refreshBadges = async (readHomework = true) => {
    const generation = ++badgeGeneration
    badgeController?.abort()
    const request = new AbortController()
    badgeController = request
    if (!isLoggedIn.value) {
      homeworkBadge.value = 0
      return
    }
    const student = selectedStudent.value?.id
    if (!readHomework) return
    try {
      const result = student ? await fetchTeacherTasks({ studentId: student, subject: selectedSubject.value ?? undefined, status: 2, page: 1, size: 1 }, request.signal) : null
      if (generation === badgeGeneration) homeworkBadge.value = result?.success ? result.totalCount ?? 0 : 0
    } catch {
      if (generation === badgeGeneration) homeworkBadge.value = 0
    }
  }

  return { homeworkBadge, refreshBadges, publishHomeworkSubmittedCount }
}
