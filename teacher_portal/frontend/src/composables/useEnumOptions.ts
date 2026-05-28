import { ref, computed } from 'vue'
import { useAuth } from './useAuth'

export interface EnumOption {
  value: number
  name: string
  displayName: string
}

export interface EnumOptionsData {
  uploadStatuses: EnumOption[]
  grades: EnumOption[]
  subjects: EnumOption[]
  reviewStatuses: EnumOption[]
  errorTypes: EnumOption[]
}

const enumOptions = ref<EnumOptionsData>({
  uploadStatuses: [],
  grades: [],
  subjects: [],
  reviewStatuses: [],
  errorTypes: [],
})

const loaded = ref(false)

const enumMap = computed(() => {
  const toMap = (options: EnumOption[]) => new Map(options.map(o => [o.value, o.displayName]))
  return {
    uploadStatus: toMap(enumOptions.value.uploadStatuses),
    grade: toMap(enumOptions.value.grades),
    subject: toMap(enumOptions.value.subjects),
    reviewStatus: toMap(enumOptions.value.reviewStatuses),
    errorType: toMap(enumOptions.value.errorTypes),
  }
})

export function useEnumOptions() {
  const { apiFetch } = useAuth()

  async function loadEnumOptions() {
    if (loaded.value) return
    try {
      const response = await apiFetch('api/enum-options')
      if (response.ok) {
        enumOptions.value = await response.json()
        loaded.value = true
      }
    } catch {
      console.warn('Failed to load enum options from backend')
    }
  }

  function getSubjectName(value: number): string {
    return enumMap.value.subject.get(value) ?? '其他'
  }

  function getGradeName(value: number): string {
    return enumMap.value.grade.get(value) ?? '其他'
  }

  function getUploadStatusName(value: number): string {
    return enumMap.value.uploadStatus.get(value) ?? '未知'
  }

  function getReviewStatusName(value: number): string {
    return enumMap.value.reviewStatus.get(value) ?? '未知'
  }

  function getErrorTypeName(value: number): string {
    return enumMap.value.errorType.get(value) ?? '其他'
  }

  return {
    enumOptions,
    enumMap,
    loadEnumOptions,
    getSubjectName,
    getGradeName,
    getUploadStatusName,
    getReviewStatusName,
    getErrorTypeName,
  }
}
