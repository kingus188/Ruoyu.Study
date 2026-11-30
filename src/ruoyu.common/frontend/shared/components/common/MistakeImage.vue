<template>
  <img :src="display" :data-image-unavailable="failed || undefined" />
</template>

<script setup lang="ts">
import { computed, watch } from 'vue'
import { useAuth } from '@/composables/useAuth'
import { useStudentContext } from '@shared/composables/useStudentContext'
import { useProtectedMistakeImage } from '@shared/composables/useProtectedMistakeImage'

const props = defineProps<{ src?: string }>()
const emit = defineEmits<{ unavailable: [] }>()
const { apiFetch, authToken } = useAuth()
const { currentStudentId } = useStudentContext()
const source = computed(() => {
  const value = props.src
  const prefix = import.meta.env.BASE_URL
  return value && prefix !== '/' && (value.startsWith(prefix + 'api/mistake/')
    || value.startsWith(prefix + 'api/upload-record/') || value.startsWith(prefix + 'api/emenda/extractions/')) ? '/' + value.slice(prefix.length) : value
})
const { display, failed } = useProtectedMistakeImage(source, authToken, currentStudentId, apiFetch)
watch(failed, unavailable => { if (unavailable) emit('unavailable') })
</script>
