<template>
  <div class="preview-slide" :class="{ 'is-current': current }" :inert="!current || undefined" :aria-hidden="!current || undefined">
    <!-- One transformed stage carries every layer, so a gesture frame writes a single transform. -->
    <div ref="stage" class="preview-stage" :class="{ 'is-gesturing': gesturing, 'is-zoomed': scale > 1, 'is-roomy': roomy }" :style="{ '--ratio': shape || 1 }">
      <!-- The smaller picture already on the page stands in, at full size, until the large one covers it. -->
      <Transition name="preview-under">
        <MistakeImage
          v-if="thumbnailUrl && !loaded && originalState !== 'shown'"
          :src="thumbnailUrl"
          alt=""
          class="preview-image preview-image-thumb"
          :class="{ 'is-ready': ratio }"
          draggable="false"
          @load="fitThumbnail"
        />
      </Transition>
      <Transition name="preview-under">
        <MistakeImage
          v-if="imageUrl && wanted && originalState !== 'shown'"
          :key="attempt"
          :src="imageUrl"
          :alt="`第 ${index + 1} 张图片`"
          class="preview-image preview-image-highres"
          :class="{ 'highres-loaded': loaded }"
          draggable="false"
          @load="arrive"
          @error="fail"
          @unavailable="fail"
        />
      </Transition>
      <MistakeImage
        v-if="originalSrc"
        :key="originalSrc"
        :src="originalSrc"
        alt="原图"
        class="preview-image preview-image-highres"
        :class="{ 'original-pending': originalState === 'loading', 'highres-loaded': originalState === 'shown' }"
        draggable="false"
        @load="emit('original', true)"
        @error="emit('original', false)"
        @unavailable="emit('original', false)"
      />
      <!-- Covers the displayed picture and follows its zoom/pan, e.g. for homework annotations. -->
      <div v-if="$slots.default && visible" class="preview-image-overlay"><slot /></div>
    </div>
    <div v-if="failed && originalState !== 'shown'" class="slide-error" :class="{ 'over-picture': ratio }" role="alert" @click.stop @pointerdown.stop>
      <svg width="20" height="20" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" aria-hidden="true">
        <circle cx="12" cy="12" r="9" /><path d="M12 7.5v5.5M12 16.5v.01" />
      </svg>
      <span>{{ ratio ? '大图没有加载出来' : '图片没有加载出来' }}</span>
      <button v-if="imageUrl || load" type="button" @click="retryByHand">重新加载</button>
    </div>
    <div v-else-if="loading" class="image-loading-indicator" :class="{ 'over-picture': visible }" role="status" :aria-label="originalState === 'loading' ? '正在加载原图' : '正在加载图片'">
      <div class="loading-spinner"></div>
    </div>
  </div>
</template>

<script setup lang="ts">
import { computed, nextTick, ref, watch } from 'vue'
import MistakeImage from '@shared/components/common/MistakeImage.vue'

const props = defineProps<{
  index: number
  /** The slide in view; the ones beside it wait, out of reach of the keyboard and screen readers. */
  current: boolean
  /** Fetch the large picture before this slide comes into view. */
  preload: boolean
  imageUrl: string
  thumbnailUrl: string
  /** Provides `imageUrl` when the parent reads its pictures itself. */
  load?: (index: number, again?: boolean) => Promise<void>
  scale: number
  gesturing: boolean
  originalSrc: string
  originalState: 'preview' | 'loading' | 'shown' | 'error'
}>()
const emit = defineEmits<{
  /** The picture in view is there, or has failed: the ones beside it may load. */
  settled: []
  original: [loaded: boolean]
}>()

const stage = ref<HTMLElement | null>(null)
defineExpose({ stage })

const wanted = ref(false)
const loaded = ref(false)
const failed = ref(false)
const attempt = ref(0)
/** Shape of the thumbnail once it has arrived; 0 before that. */
const ratio = ref(0)
/** Shape of the picture, from whichever of its files came first. */
const shape = ref(0)
/** The small file is the common 800px version, so a larger one follows: the picture takes all the room it is going to have. */
const roomy = ref(false)
const visible = computed(() => loaded.value || ratio.value > 0 || props.originalState === 'shown')
const loading = computed(() => props.originalState === 'loading' || (!loaded.value && props.originalState !== 'shown'))

function fitThumbnail(event: Event) {
  const image = event.target as HTMLImageElement
  if (!image.naturalWidth || !image.naturalHeight) return
  shape.value = ratio.value = image.naturalWidth / image.naturalHeight
  roomy.value = image.naturalWidth >= 800 && props.imageUrl !== props.thumbnailUrl
}
function arrive(event: Event) {
  const image = event.target as HTMLImageElement
  if (image.naturalWidth && image.naturalHeight) shape.value = image.naturalWidth / image.naturalHeight
  loaded.value = true
}
function fail() {
  loaded.value = false
  failed.value = true
}

let request = 0
async function read(again = false) {
  if (props.imageUrl && !again) return
  const ticket = ++request
  try { await props.load?.(props.index, again) } catch { /* A picture that did not arrive is reported below. */ }
  await nextTick()
  if (ticket === request && !props.imageUrl) fail()
}
function retry() {
  failed.value = false
  attempt.value++
  // A picture its parent reads may have arrived damaged; it has to be fetched anew.
  void read(!!props.load)
}
/** The button goes with its notice, and the keyboard stays in the viewer. */
function retryByHand(event: Event) {
  const viewer = (event.currentTarget as HTMLElement).closest<HTMLElement>('.image-preview-overlay')
  ;(viewer?.hasAttribute('tabindex') ? viewer : viewer?.querySelector('button'))?.focus({ preventScroll: true })
  retry()
}

watch(() => props.current || props.preload, want => {
  if (!want || wanted.value) return
  wanted.value = true
  void read()
}, { immediate: true })
// Another picture in the same place, e.g. a retaken photo: start over.
watch(() => props.imageUrl, () => {
  loaded.value = false
  failed.value = false
  if (wanted.value) void read()
})
watch(() => props.thumbnailUrl, () => { ratio.value = 0 })
watch([() => props.current, () => loaded.value || failed.value], ([current, done], [before]) => {
  // One that failed out of view gets another try when it comes into view.
  if (current && before === false && failed.value) retry()
  else if (current && done) emit('settled')
}, { immediate: true })
</script>

<style scoped>
.preview-slide {
  position: absolute;
  top: 0;
  bottom: 0;
  width: 100%;
  display: grid;
  place-items: center;
}

/* Gestures write `transform` here directly; the transition only animates discrete changes. */
.preview-stage {
  position: relative;
  display: grid;
  place-items: center;
  transition: transform 0.3s var(--ease-out-quart);
  cursor: default;
}
.is-current > .preview-stage { will-change: transform; }
.preview-stage.is-zoomed { cursor: grab; }
.preview-stage.is-gesturing {
  transition: none;
  cursor: grabbing;
}

/* Every layer shares one cell, so the box is the picture whichever of them has arrived. */
.preview-image {
  grid-area: 1 / 1;
  max-width: var(--fit-width);
  max-height: var(--fit-height);
  object-fit: contain;
  user-select: none;
  -webkit-user-drag: none;
}

/* Every file of a picture is drawn at one size, so none of them makes it jump; a small crop fills the screen too. */
.preview-image-thumb, .preview-image-highres { min-width: min(var(--fit-width), var(--fit-height) * var(--ratio), 800px); }
.is-roomy > .preview-image { min-width: min(var(--fit-width), var(--fit-height) * var(--ratio)); }
.preview-image-thumb {
  opacity: 0;
}
.preview-image-thumb.is-ready { opacity: 1; }

.preview-image-highres {
  position: relative;
  opacity: 0;
  transition: opacity 0.2s ease-out;
}
.preview-image-highres.highres-loaded { opacity: 1; }
.preview-image-highres.original-pending { position: absolute; pointer-events: none; }
/* The layer underneath stays opaque until the one above has faded in. */
.preview-under-leave-active { transition: opacity 0s linear 0.25s; }
.preview-image.preview-under-leave-to { opacity: 0; }

.preview-image-overlay {
  position: absolute;
  inset: 0;
  pointer-events: none;
}

.image-loading-indicator {
  position: absolute;
  width: 48px;
  height: 48px;
  display: grid;
  place-items: center;
  border-radius: 50%;
  background: var(--control);
  box-shadow: var(--rim);
  pointer-events: none;
  /* A picture that is almost there does not flash a spinner. */
  animation: indicator-in 0.2s ease-out 0.3s backwards;
}
.loading-spinner {
  width: 24px;
  height: 24px;
  border: 3px solid rgb(255 255 255 / 20%);
  border-top-color: #faf9f6;
  border-radius: 50%;
  animation: spinner-turn 0.8s linear infinite;
}
@keyframes indicator-in { from { opacity: 0; } }
@keyframes spinner-turn { to { transform: rotate(360deg); } }

.slide-error {
  position: absolute;
  display: flex;
  align-items: center;
  gap: 8px;
  max-width: calc(100% - 32px);
  min-height: 48px;
  padding: 2px 6px 2px 16px;
  border-radius: 24px;
  background: var(--control);
  box-shadow: var(--rim);
  font-size: 14px;
  cursor: default;
}
.slide-error svg { flex: none; color: #f2b8a6; }
.slide-error span { margin-right: 8px; }
/* The small picture stays readable: word of the large one rests on its lower edge. */
.over-picture { bottom: calc((100% - var(--fit-height)) / 2 + 12px); }
.slide-error button {
  flex: none;
  min-height: 44px;
  padding: 0 14px;
  border: 0;
  border-radius: 22px;
  background: rgb(255 255 255 / 14%);
  color: inherit;
  font: inherit;
  font-weight: 600;
}

@media (prefers-reduced-motion: reduce) {
  .preview-stage, .preview-image, .preview-under-leave-active { transition: none; }
}
</style>
