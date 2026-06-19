import { ref } from 'vue'

// 全局模态层计数器
const modalCount = ref(0)

export function useModalManager() {
  const openModal = () => {
    modalCount.value++
    if (modalCount.value === 1) {
      document.body.style.overflow = 'hidden'
    }
  }

  const closeModal = () => {
    modalCount.value = Math.max(0, modalCount.value - 1)
    if (modalCount.value === 0) {
      document.body.style.overflow = ''
    }
  }

  return {
    openModal,
    closeModal,
    modalCount
  }
}
