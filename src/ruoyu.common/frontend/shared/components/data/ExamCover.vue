<template>
  <span class="cover" ref="tile" aria-hidden="true">
    <img v-if="url" v-image-state :src="url" alt="" />
    <svg v-else width="24" height="30" viewBox="0 0 24 30" fill="none" stroke="currentColor" stroke-width="1.5">
      <path d="M3 2h12l6 6v20H3z M15 2v6h6 M7 13h10 M7 18h10 M7 23h6" />
    </svg>
  </span>
</template>

<script setup lang="ts">
import { onBeforeUnmount, ref, watch } from 'vue'
import { useLazyImage } from '../../composables/useLazyImage'
import { vImageState } from '../../utils/imageState'
import type { EmendaFetcher } from '../../types/emenda'

const props = defineProps<{ path: string; fetcher: EmendaFetcher }>()
const emit = defineEmits<{ unavailable: [status: number] }>()
const tile = ref<HTMLElement | null>(null)
const { state: { shouldLoad } } = useLazyImage(tile)
const url = ref('')
const life = new AbortController()
watch(shouldLoad, async visible => {
  if (!visible) return
  try {
    const response = await props.fetcher(props.path + '/pages/1?size=thumbnail', { signal: life.signal })
    if (!response.ok) {
      if (!life.signal.aborted) emit('unavailable', response.status)
      return
    }
    const blob = await response.blob()
    if (!life.signal.aborted) url.value = URL.createObjectURL(blob)
  } catch { /* Keep the paper icon when the thumbnail is unavailable. */ }
})
onBeforeUnmount(() => {
  life.abort()
  if (url.value) URL.revokeObjectURL(url.value)
})
</script>

<style scoped>
.cover { display: grid; place-items: center; width: 52px; height: 64px; flex: none; overflow: hidden; border: 1px solid var(--line); border-radius: 6px; color: var(--ink-muted); background: var(--paper-deep); }
.cover img { width: 100%; height: 100%; object-fit: cover; object-position: top; }
</style>
