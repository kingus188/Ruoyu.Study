import { ref } from 'vue'

/** A homework a teacher reminder link asked to open; the homework page opens it once and clears it. */
const linkedHomeworkId = ref<string | null>(null)

export function useLinkedHomework() {
  return linkedHomeworkId
}
