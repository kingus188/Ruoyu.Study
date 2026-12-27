<template>
  <span class="mistake-photo" :data-image-state="state">
    <!-- The small picture stands in, at full size, until the large one is there. -->
    <MistakeImage v-if="placeholder && placeholder !== src && !loaded" :src="placeholder" alt="" draggable="false"
      :class="{ 'is-shown': covered }" @load="covered = true" />
    <MistakeImage v-bind="$attrs" :src="src" :alt="alt" draggable="false"
      :class="{ 'is-shown': loaded }" @load="arrive" @error="fail" @unavailable="fail" />
  </span>
</template>

<script setup lang="ts">
// A mistake's picture as it stands in the page: never the browser's broken-image icon or raw alt text.
import { computed, ref, watch } from 'vue'
import MistakeImage from './MistakeImage.vue'

defineOptions({ inheritAttrs: false })
const props = defineProps<{ src: string; alt: string; placeholder?: string }>()
const emit = defineEmits<{
  loaded: []
  /** `covered`: the small picture is in view, so there is something to read behind the notice. */
  failed: [covered: boolean]
}>()

const loaded = ref(false)
const failed = ref(false)
const covered = ref(false)
/** `ink-paper.css` draws the failed tile. */
const state = computed(() => loaded.value || covered.value ? 'loaded' : failed.value ? 'failed' : 'loading')
function arrive() {
  loaded.value = true
  failed.value = false
  emit('loaded')
}
function fail() {
  failed.value = true
  emit('failed', covered.value)
}
watch(() => props.src, () => { loaded.value = false; failed.value = false })
watch(() => props.placeholder, () => { covered.value = false })
// The small picture may arrive after the large one has failed.
watch(covered, now => { if (now && failed.value) emit('failed', true) })
</script>

<style scoped>
.mistake-photo { position: absolute; inset: 0; display: block; }
.mistake-photo > img {
  position: absolute;
  inset: 0;
  display: block;
  width: 100%;
  height: 100%;
  object-fit: var(--photo-fit, contain);
  object-position: var(--photo-position, center);
  opacity: 0;
}
.mistake-photo > img.is-shown { opacity: 1; }
.mistake-photo[data-image-state="loading"] {
  background: linear-gradient(100deg, transparent 30%, color-mix(in srgb, var(--paper-high) 70%, transparent) 50%, transparent 70%) 160% 0 / 220% 100% no-repeat;
  animation: imageTileShimmer 1.6s var(--ease-in-out-quart) infinite;
}
@media (prefers-reduced-motion: reduce) {
  .mistake-photo[data-image-state="loading"] { animation: none; background: none; }
}
</style>
