import { ref } from 'vue'

const toastVisible = ref(false)
const toastMessage = ref('')
const toastType = ref<'info' | 'warning' | 'success'>('info')
let toastTimer: ReturnType<typeof setTimeout> | null = null

export function useToast() {
  const showToast = (message: string, type: 'info' | 'warning' | 'success' = 'info', duration = 3000) => {
    toastMessage.value = message
    toastType.value = type
    toastVisible.value = true
    if (toastTimer) clearTimeout(toastTimer)
    toastTimer = setTimeout(() => {
      toastVisible.value = false
    }, duration)
  }

  return {
    toastVisible,
    toastMessage,
    toastType,
    showToast,
  }
}
