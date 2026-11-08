import { ref } from 'vue'
import { useAuth } from './useAuth'
import { useHomework } from './useHomework'

// Navigation badge counts shared by App.vue and the list pages. Each badge is fed by the query
// round trip that already carries its number: the pending-items list response publishes the
// whole review-queue total and the homework task list response publishes the submitted count
// (statusCounts), so loading or refreshing a page also refreshes its badge without a second
// request. App.vue still runs a dedicated count query for a badge whose page is not mounted.
const reviewBadge = ref(0)
const homeworkBadge = ref(0)
let badgeGeneration = 0
let badgeController: AbortController | null = null

export function useNavBadges() {
  const { apiFetch, isLoggedIn, selectedStudent } = useAuth()
  const { fetchTeacherTasks } = useHomework()

  /**
   * Publishes the whole review queue total (across students and authorized subjects) read from a
   * pending-items page response. Pass null when that response cannot prove the queue total
   * (for example a subject-filtered page without allSubjectsTotal); the badge keeps its value.
   */
  const publishReviewTotal = (total: number | null) => {
    if (total != null && Number.isFinite(total)) reviewBadge.value = total
  }

  /**
   * Publishes the current student's submitted-homework count read from a task list response.
   * Pass null when the response carries no statusCounts; the badge keeps its value.
   */
  const publishHomeworkSubmittedCount = (count: number | null) => {
    if (count != null && Number.isFinite(count)) homeworkBadge.value = count
  }

  /**
   * Reads the requested badge counts directly. A failed read hides the badge rather than showing
   * a stale or invented number; a scope that is not requested keeps its current value.
   */
  const refreshBadges = async (scopes: { review?: boolean; homework?: boolean } = {}) => {
    const wantReview = scopes.review ?? true
    const wantHomework = scopes.homework ?? true
    const generation = ++badgeGeneration
    badgeController?.abort()
    const request = new AbortController()
    badgeController = request
    if (!isLoggedIn.value) {
      reviewBadge.value = 0
      homeworkBadge.value = 0
      return
    }
    const student = selectedStudent.value?.id
    const [review, homework] = await Promise.allSettled([
      wantReview
        ? apiFetch('/api/mistake/pending-items?page=1&pageSize=1', { signal: request.signal }).then(response => response.json())
        : Promise.resolve(null),
      wantHomework && student
        ? fetchTeacherTasks({ studentId: student, status: 2, page: 1, size: 1 }, request.signal)
        : Promise.resolve(null),
    ])
    if (request.signal.aborted || generation !== badgeGeneration) return
    if (wantReview) {
      reviewBadge.value = review.status === 'fulfilled' && review.value?.success ? Number(review.value.total) || 0 : 0
    }
    if (wantHomework) {
      // Without a selected student there is no homework to grade, matching the hidden badge.
      homeworkBadge.value = student && homework.status === 'fulfilled' && homework.value?.success
        ? homework.value.totalCount ?? 0
        : 0
    }
  }

  return { reviewBadge, homeworkBadge, refreshBadges, publishReviewTotal, publishHomeworkSubmittedCount }
}
