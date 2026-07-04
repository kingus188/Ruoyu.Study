import { ref } from 'vue'

const modalCount = ref(0)

export function useModalManager() {
  const openModal = () => {
    modalCount.value++
    if (modalCount.value === 1) {
      // Save current scroll position so we can restore it after close
      const scrollY = window.scrollY || document.documentElement.scrollTop || 0
      document.body.dataset.scrollLockY = String(scrollY)
      // Use position:fixed to fully remove body from scroll flow.
      // overflow:hidden alone is not enough on all browsers (e.g., iOS Safari,
      // or when the page has overflow:scroll on a child container).
      document.body.style.position = 'fixed'
      document.body.style.top = `-${scrollY}px`
      document.body.style.left = '0'
      document.body.style.right = '0'
      document.body.style.width = '100%'
      document.body.style.overflow = 'hidden'
    }
  }

  const closeModal = () => {
    modalCount.value = Math.max(0, modalCount.value - 1)
    if (modalCount.value === 0) {
      const scrollY = parseInt(document.body.dataset.scrollLockY || '0', 10)
      document.body.style.position = ''
      document.body.style.top = ''
      document.body.style.left = ''
      document.body.style.right = ''
      document.body.style.width = ''
      document.body.style.overflow = ''
      delete document.body.dataset.scrollLockY
      // Restore scroll position
      window.scrollTo(0, scrollY)
    }
  }

  return {
    openModal,
    closeModal,
    modalCount
  }
}
