import { ref } from 'vue'
import { useAuth } from './useAuth'
import { useHomework } from './useHomework'
import { homeworkDateBounds, recentHomeworkRange } from '../utils/homeworkDates'

// Homework tab badge: the number of tasks waiting for the student to submit, the same 待提交
// count the homework page shows for its queried window. The homework list response already
// carries it (statusCounts), so useHomeworkList publishes it after every successful load and the
// badge rides along for free. The explicit query below only serves login/student changes while
// the homework page is not mounted; it mirrors the teacher badge's shape with status=1.
const pendingCount = ref(0)
let badgeGeneration = 0
let badgeController: AbortController | null = null

export function useHomeworkBadge() {
  const { isLoggedIn, selectedStudent } = useAuth()
  const { fetchHomeworkList } = useHomework()

  /**
   * Publishes the pending count read from a homework list response. A null statusCounts (old
   * service) publishes nothing so the badge keeps its value instead of inventing a number.
   */
  const publishPendingCount = (statusCounts: Record<number, number> | null | undefined) => {
    if (!statusCounts) return
    pendingCount.value = Number(statusCounts[1]) || 0
  }

  const refreshHomeworkBadge = async () => {
    const generation = ++badgeGeneration
    badgeController?.abort()
    const request = new AbortController()
    badgeController = request
    const studentId = selectedStudent.value?.id
    if (!isLoggedIn.value || !studentId) {
      pendingCount.value = 0
      return
    }
    try {
      const result = await fetchHomeworkList(
        { status: 1, page: 1, size: 1, ...homeworkDateBounds(recentHomeworkRange()) },
        request.signal)
      if (request.signal.aborted || generation !== badgeGeneration) return
      // A failed read hides the badge rather than showing a stale or invented number.
      pendingCount.value = result.success ? result.data?.pageMeta.totalCount ?? 0 : 0
    } catch (error) {
      if (request.signal.aborted || generation !== badgeGeneration) return
      pendingCount.value = 0
    }
  }

  return { pendingCount, publishPendingCount, refreshHomeworkBadge }
}
