import { ref, computed, onBeforeUnmount, type Ref, type UnwrapNestedRefs } from 'vue'
import { useAuth } from '@/composables/useAuth'
import { useHomework, type HomeworkView } from '@/composables/useHomework'
import { useToast } from '@shared/composables/useToast'

/**
 * Drafts for the submission panels that expand inside the homework detail drawer.
 * The panels only render; the detail drawer's footer reads the same draft for its
 * summary line and submit button.
 */

export type UploadStatus = 'pending' | 'uploading' | 'done' | 'error'

export interface UploadItem {
  file: File
  previewUrl: string
  partId: string | null
  status: UploadStatus
}

/** What a finished submission contained, for the receipt in the detail drawer. */
export interface SubmissionReceipt {
  images: number
  hasNote: boolean
}

export const MAX_BATCH_COUNT = 9
export const MAX_TOTAL_COUNT = 30
export const MAX_COMMENT_LENGTH = 500
export const COMMENT_WARN_LENGTH = 450

/** Local previews and staged uploads shared by both panels. */
function useUploadList(maxBatchCount: () => number, limitMessage: () => string) {
  const { apiFetch } = useAuth()
  const { showToast } = useToast()
  const images = ref<UploadItem[]>([])

  const reset = () => {
    images.value.forEach(item => URL.revokeObjectURL(item.previewUrl))
    images.value = []
  }

  onBeforeUnmount(reset)

  const isImage = (file: File) => file.type.startsWith('image/')
  const toItem = (file: File): UploadItem => ({ file, previewUrl: URL.createObjectURL(file), partId: null, status: 'pending' })

  /** Adds the image files within the limits and returns how many were added. */
  const addFiles = (selected: File[]): number => {
    const files = selected.filter(isImage)
    if (files.length < selected.length) showToast('只能添加图片文件', 'warning')
    if (files.length === 0) return 0
    const remaining = maxBatchCount() - images.value.length
    if (remaining <= 0) {
      showToast(limitMessage(), 'warning')
      return 0
    }
    const accepted = files.slice(0, remaining)
    if (files.length > remaining) showToast(`仅添加前 ${remaining} 张，已达上限`, 'warning')
    for (const file of accepted) {
      images.value.push(toItem(file))
    }
    return accepted.length
  }

  const removeImage = (idx: number) => {
    const item = images.value[idx]
    if (!item) return
    URL.revokeObjectURL(item.previewUrl)
    images.value.splice(idx, 1)
  }

  /** Pictures are submitted in this order, so the teacher reads them in it. */
  const moveImage = (from: number, to: number): boolean => {
    const count = images.value.length
    if (from === to || from < 0 || to < 0 || from >= count || to >= count) return false
    images.value.splice(to, 0, ...images.value.splice(from, 1))
    return true
  }

  /**
   * Swaps one picture for another and keeps its place; the new one still has to be uploaded.
   * An upload of the old picture that is already running finishes on its own and is never submitted.
   */
  const replaceImage = (idx: number, file: File): boolean => {
    const item = images.value[idx]
    if (!item) return false
    if (!isImage(file)) {
      showToast('只能添加图片文件', 'warning')
      return false
    }
    URL.revokeObjectURL(item.previewUrl)
    images.value[idx] = toItem(file)
    return true
  }

  const uploadOne = async (item: UploadItem, quiet = false): Promise<boolean> => {
    // A picture replaced meanwhile has no failure left to report.
    const report = (message: string) => { if (!quiet && images.value.includes(item)) showToast(message, 'warning') }
    item.status = 'uploading'
    item.partId = null
    try {
      const formData = new FormData()
      formData.append('image', item.file)
      const response = await apiFetch('/api/image/upload-part', { method: 'POST', body: formData })
      const result = response.ok ? await response.json() : null
      if (!result?.partId) {
        item.status = 'error'
        report('图片上传失败')
        return false
      }
      item.partId = result.partId
      item.status = 'done'
      return true
    } catch {
      item.status = 'error'
      report('图片上传失败，请重试')
      return false
    }
  }

  const failedCount = computed(() => images.value.filter(i => i.status === 'error').length)
  const uploadingCount = computed(() => images.value.filter(i => i.status === 'uploading').length)

  return { images, reset, addFiles, removeImage, moveImage, replaceImage, uploadOne, failedCount, uploadingCount, showToast }
}

/**
 * Normal homework: pictures are staged only when the student submits, then the part IDs
 * and optional note are submitted together. Later uploads append to the earlier submission.
 */
export function useNormalSubmission(homework: Ref<HomeworkView | null>, onSubmitted: (receipt: SubmissionReceipt) => void) {
  const { submitHomework } = useHomework()
  const existingImageCount = computed(() => new Set(homework.value?.detail?.imagePaths ?? []).size)
  const maxBatchCount = computed(() => Math.min(MAX_BATCH_COUNT, Math.max(0, MAX_TOTAL_COUNT - existingImageCount.value)))
  const list = useUploadList(
    () => maxBatchCount.value,
    () => existingImageCount.value >= MAX_TOTAL_COUNT
      ? `本作业最多累计上传 ${MAX_TOTAL_COUNT} 张图片`
      : `单次最多上传 ${MAX_BATCH_COUNT} 张图片`,
  )
  const { images, failedCount, uploadingCount, showToast } = list
  const comments = ref('')
  const isSubmitting = ref(false)
  const isUploading = ref(false)
  const uploadProgress = ref({ done: 0, total: 0 })

  // Pending homework is submitted for the first time; anything else appends (status and review stay).
  const isAppending = computed(() => (homework.value?.status ?? 1) !== 1)
  const appendNote = computed(() => {
    if (!isAppending.value) return ''
    const kept = homework.value?.status === 3 ? '，批阅结果保持不变' : ''
    return existingImageCount.value > 0
      ? `已提交 ${existingImageCount.value} 张，新图片接在后面${kept}。`
      : `新内容会追加到已有提交${kept}。`
  })
  // New pictures are numbered after the ones already submitted, matching the detail view.
  const pictureNumber = (idx: number) => existingImageCount.value + idx + 1
  const hasDraft = computed(() => images.value.length > 0 || comments.value.trim().length > 0)
  const canSubmit = hasDraft
  // A single failed picture can be re-sent in place; submitting waits until it settles.
  const isRetrying = computed(() => !isSubmitting.value && uploadingCount.value > 0)
  const submitSummary = computed(() => {
    if (isSubmitting.value) return '提交完成前请不要关闭'
    if (failedCount.value > 0) return `${failedCount.value} 张上传失败，重试或移除后再提交`
    if (!canSubmit.value) return '添加图片或写下留言后即可提交'
    const count = images.value.length
    if (count === 0) return '只提交留言'
    return comments.value.trim() ? `本次 ${count} 张图片 · 附留言` : `本次 ${count} 张图片`
  })
  const submitLabel = computed(() => {
    if (!isSubmitting.value) return failedCount.value > 0 ? '重试并提交' : '提交作业'
    if (isUploading.value) return `上传中 ${uploadProgress.value.done}/${uploadProgress.value.total}`
    return '提交中…'
  })
  /** 0–100 while the pictures are being sent, otherwise null. */
  const progress = computed(() => isUploading.value
    ? Math.round(uploadProgress.value.done / uploadProgress.value.total * 100)
    : null)
  const isError = computed(() => failedCount.value > 0 && !isSubmitting.value)
  const canSubmitNow = computed(() => canSubmit.value && !isSubmitting.value && !isRetrying.value)

  const reset = () => {
    list.reset()
    comments.value = ''
  }

  const retryUpload = async (idx: number) => {
    const item = images.value[idx]
    if (!item || isSubmitting.value || item.status === 'uploading') return
    await list.uploadOne(item)
  }

  const removeImage = (idx: number) => {
    if (!isSubmitting.value) list.removeImage(idx)
  }

  const moveImage = (from: number, to: number) => !isSubmitting.value && list.moveImage(from, to)
  const replaceImage = (idx: number, file: File) => !isSubmitting.value && list.replaceImage(idx, file)

  const submit = async () => {
    const current = homework.value
    if (!canSubmit.value || isSubmitting.value || isRetrying.value || !current) return
    isSubmitting.value = true
    try {
      const toUpload = images.value.filter(i => !i.partId && i.status !== 'uploading')
      if (toUpload.length > 0) {
        isUploading.value = true
        uploadProgress.value = { done: 0, total: toUpload.length }
        for (const item of toUpload) {
          // The tile and the message after the loop report a failure; one toast per picture would only repeat it.
          await list.uploadOne(item, true)
          uploadProgress.value.done++
        }
        isUploading.value = false
      }
      if (images.value.some(i => i.status === 'error' || !i.partId)) {
        showToast('有图片上传失败，请重试或移除后再提交', 'warning')
        return
      }
      const result = await submitHomework(current.id, {
        partIds: images.value.map(i => i.partId!),
        comments: comments.value.trim() || undefined,
      })
      if (result.success) {
        const receipt = { images: images.value.length, hasNote: comments.value.trim().length > 0 }
        reset()
        onSubmitted(receipt)
      } else {
        // A failed submission may already have consumed the staged copies; stage them again.
        for (const item of images.value) { item.partId = null; item.status = 'pending' }
        showToast(result.message || '提交失败', 'warning')
      }
    } catch {
      showToast('提交失败，请稍后重试', 'warning')
    } finally {
      isUploading.value = false
      isSubmitting.value = false
    }
  }

  return {
    images, comments, isSubmitting, existingImageCount, maxBatchCount, isAppending, appendNote,
    pictureNumber, hasDraft, canSubmit, canSubmitNow, isRetrying, failedCount, submitSummary, submitLabel, isError, progress,
    addFiles: list.addFiles, removeImage, moveImage, replaceImage, retryUpload, submit, reset,
  }
}

/**
 * Daily check-in: each photo is staged as soon as it is chosen, so the student can sign in
 * once every photo is ready.
 */
export function useCheckInSubmission(homeworkId: Readonly<Ref<string>>, date: Readonly<Ref<string>>, onSubmitted: (receipt: SubmissionReceipt) => void) {
  const { dailySubmit } = useHomework()
  const list = useUploadList(() => MAX_BATCH_COUNT, () => `最多只能上传 ${MAX_BATCH_COUNT} 张图片`)
  const { images, failedCount, uploadingCount, showToast } = list
  const isSubmitting = ref(false)
  let uploading: Promise<void> | null = null

  const uploadPending = () => {
    if (uploading) return uploading
    uploading = (async () => {
      try {
        let next
        while ((next = images.value.find(i => i.status === 'pending'))) await list.uploadOne(next)
      } finally {
        uploading = null
      }
    })()
    return uploading
  }

  const hasDraft = computed(() => images.value.length > 0)
  const canSubmit = computed(() => images.value.length > 0 && images.value.every(i => i.status === 'done'))
  const submitSummary = computed(() => {
    if (isSubmitting.value) return '签到完成前请不要关闭'
    if (uploadingCount.value > 0 || images.value.some(i => i.status === 'pending')) return '照片上传中…'
    if (failedCount.value > 0) return `${failedCount.value} 张上传失败，重试或移除后再签到`
    if (images.value.length === 0) return '拍照或从相册选择今天的照片'
    return `${images.value.length} 张照片已就绪`
  })
  const submitLabel = computed(() => isSubmitting.value ? '签到中…' : '签到')
  /** 0–100 while chosen photos are being sent, otherwise null. */
  const progress = computed(() => {
    const total = images.value.length
    const waiting = images.value.filter(i => i.status === 'uploading' || i.status === 'pending').length
    return waiting ? Math.round((total - waiting) / total * 100) : null
  })
  const isError = computed(() => failedCount.value > 0 && !isSubmitting.value)
  const canSubmitNow = computed(() => canSubmit.value && !isSubmitting.value)

  const addFiles = (files: File[]) => {
    if (isSubmitting.value) return 0
    const added = list.addFiles(files)
    if (added > 0) uploadPending()
    return added
  }

  const retryUpload = (idx: number) => {
    const item = images.value[idx]
    if (!item || isSubmitting.value || item.status !== 'error') return
    item.status = 'pending'
    return uploadPending()
  }

  const removeImage = (idx: number) => {
    const item = images.value[idx]
    if (!item || isSubmitting.value || item.status === 'uploading') return
    list.removeImage(idx)
  }

  const moveImage = (from: number, to: number) => !isSubmitting.value && list.moveImage(from, to)

  const replaceImage = (idx: number, file: File) => {
    if (isSubmitting.value || !list.replaceImage(idx, file)) return false
    uploadPending()
    return true
  }

  const timezoneOffsetMinutes = () => -new Date().getTimezoneOffset()

  const submit = async () => {
    if (!canSubmit.value || isSubmitting.value) return
    isSubmitting.value = true
    try {
      const result = await dailySubmit(homeworkId.value, {
        date: date.value,
        partIds: images.value.map(i => i.partId!),
        timezoneOffsetMinutes: timezoneOffsetMinutes(),
      })
      if (result.success) {
        const receipt = { images: images.value.length, hasNote: false }
        list.reset()
        onSubmitted(receipt)
      } else {
        // A failed submission may already have consumed the staged copies; stage them again.
        for (const item of images.value) { item.partId = null; item.status = 'pending' }
        uploadPending()
        showToast(result.message || '签到失败', 'warning')
      }
    } catch {
      showToast('签到失败，请稍后重试', 'warning')
    } finally {
      isSubmitting.value = false
    }
  }

  return {
    images, isSubmitting, hasDraft, canSubmit, canSubmitNow, failedCount, submitSummary, submitLabel, isError, progress,
    addFiles, removeImage, moveImage, replaceImage, retryUpload, submit, reset: list.reset,
  }
}

/** The drafts are wrapped in `reactive()` by the detail drawer, so panels read plain values. */
export type NormalDraft = UnwrapNestedRefs<ReturnType<typeof useNormalSubmission>>
export type CheckInDraft = UnwrapNestedRefs<ReturnType<typeof useCheckInSubmission>>
