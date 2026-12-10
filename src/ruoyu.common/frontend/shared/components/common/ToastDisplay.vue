<template>
  <!-- Screen readers hear the message from this persistent region; the visual toast below is decoration. -->
  <p class="global-toast-live" role="status" aria-live="polite" aria-atomic="true">{{ announced }}</p>
  <Transition name="global-toast">
    <div
      v-if="toastVisible"
      :key="toastId"
      class="global-toast"
      :class="toastType"
      aria-hidden="true"
      title="点击关闭"
      @click="dismissToast"
      @mouseenter="pauseToast"
      @mouseleave="resumeToast"
    >
      <span class="global-toast-icon">
        <svg v-if="toastType === 'success'" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2.6" stroke-linecap="round" stroke-linejoin="round">
          <polyline points="20 6 9.5 16.5 4 11"/>
        </svg>
        <svg v-else-if="toastType === 'warning'" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2.6" stroke-linecap="round">
          <line x1="12" y1="6" x2="12" y2="13.5"/>
          <line x1="12" y1="18" x2="12.01" y2="18"/>
        </svg>
        <svg v-else viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2.6" stroke-linecap="round">
          <line x1="12" y1="11" x2="12" y2="18"/>
          <line x1="12" y1="6.5" x2="12.01" y2="6.5"/>
        </svg>
      </span>
      <span class="global-toast-text">{{ toastMessage }}</span>
    </div>
  </Transition>
</template>

<script setup lang="ts">
import { nextTick, ref, watch } from 'vue'
import { useToast } from '@shared/composables/useToast'

const { toastVisible, toastMessage, toastType, toastId, dismissToast, pauseToast, resumeToast } = useToast()

// Clearing first lets the same message be announced again when it is shown twice in a row.
const announced = ref('')
watch(toastId, async () => {
  announced.value = ''
  await nextTick()
  announced.value = toastMessage.value
})
watch(toastVisible, visible => { if (!visible) announced.value = '' })
</script>
