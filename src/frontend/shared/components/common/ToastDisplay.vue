<template>
  <Transition name="global-toast">
    <div v-if="toastVisible" class="global-toast" :class="toastType">
      <svg v-if="toastType === 'warning'" width="18" height="18" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2">
        <circle cx="12" cy="12" r="10"/>
        <line x1="12" y1="8" x2="12" y2="12"/>
        <line x1="12" y1="16" x2="12.01" y2="16"/>
      </svg>
      <svg v-else-if="toastType === 'success'" width="18" height="18" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2">
        <polyline points="20 6 9 17 4 12"/>
      </svg>
      <span>{{ toastMessage }}</span>
    </div>
  </Transition>
</template>

<script setup lang="ts">
import { useToast } from '@shared/composables/useToast'

const { toastVisible, toastMessage, toastType } = useToast()
</script>
