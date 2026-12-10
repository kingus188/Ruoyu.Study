import { ref } from 'vue'

type ToastType = 'info' | 'warning' | 'success'

const toastVisible = ref(false)
const toastMessage = ref('')
const toastType = ref<ToastType>('info')
// Bumped for every toast so a repeated message replays its entrance instead of silently swapping text.
const toastId = ref(0)
let toastTimer: ReturnType<typeof setTimeout> | null = null
let remaining = 0
let startedAt = 0
let paused = false

// Long messages stay up long enough to read (~8 Chinese characters per second), never beyond 8s.
function readableDuration(message: string, requested: number) {
  return Math.max(requested, Math.min(8000, 1600 + [...message].length * 120))
}

function clearTimer() {
  if (toastTimer) clearTimeout(toastTimer)
  toastTimer = null
}

function startTimer(duration: number) {
  clearTimer()
  remaining = duration
  startedAt = Date.now()
  toastTimer = setTimeout(dismissToast, duration)
}

function dismissToast() {
  clearTimer()
  paused = false
  toastVisible.value = false
}

// Hovering the toast holds it so the reader can finish; leaving resumes the rest of the time.
function pauseToast() {
  if (!toastVisible.value || paused) return
  paused = true
  clearTimer()
  remaining = Math.max(0, remaining - (Date.now() - startedAt))
}

function resumeToast() {
  if (!toastVisible.value || !paused) return
  paused = false
  startTimer(Math.max(remaining, 1200))
}

export function useToast() {
  const showToast = (message: string, type: ToastType = 'info', duration = 3000) => {
    toastMessage.value = message
    toastType.value = type
    toastId.value++
    toastVisible.value = true
    paused = false
    startTimer(readableDuration(message, duration))
  }

  return {
    toastVisible,
    toastMessage,
    toastType,
    toastId,
    showToast,
    dismissToast,
    pauseToast,
    resumeToast,
  }
}
