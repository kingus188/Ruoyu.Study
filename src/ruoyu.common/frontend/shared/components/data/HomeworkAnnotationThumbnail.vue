<template>
  <button
    type="button"
    class="homework-thumbnail"
    :class="{ 'fit-contain': fit === 'contain' }"
    :aria-label="alt"
  >
    <span ref="containerRef" class="thumbnail-image">
      <img v-image-state ref="imageRef" :src="imageUrl" :alt="alt" loading="lazy" draggable="false" @load="redraw" />
      <canvas ref="canvasRef" aria-hidden="true" />
    </span>
    <span v-if="$slots.default" class="thumbnail-caption"><slot /></span>
  </button>
</template>

<script setup lang="ts">
import { vImageState } from '@shared/utils/imageState'
import { nextTick, onBeforeUnmount, onMounted, ref, watch } from 'vue'
import { drawAnnotationMark, parseAnnotationDocument } from '@shared/utils/homeworkAnnotation'

const props = withDefaults(defineProps<{
  imageUrl: string
  documentJson?: string | null
  alt?: string
  fit?: 'cover' | 'contain'
}>(), {
  documentJson: null,
  alt: '学生作业',
  fit: 'contain',
})

const containerRef = ref<HTMLElement | null>(null)
const imageRef = ref<HTMLImageElement | null>(null)
const canvasRef = ref<HTMLCanvasElement | null>(null)
let resizeObserver: ResizeObserver | null = null

const redraw = () => {
  const container = containerRef.value
  const image = imageRef.value
  const canvas = canvasRef.value
  if (!container || !image || !canvas || !image.complete || !image.naturalWidth) return

  const width = Math.max(1, container.clientWidth)
  const height = Math.max(1, container.clientHeight)
  const pixelRatio = Math.min(2, window.devicePixelRatio || 1)
  canvas.width = Math.round(width * pixelRatio)
  canvas.height = Math.round(height * pixelRatio)

  const ctx = canvas.getContext('2d')
  if (!ctx) return
  ctx.setTransform(pixelRatio, 0, 0, pixelRatio, 0, 0)
  ctx.clearRect(0, 0, width, height)
  ctx.beginPath()
  ctx.rect(0, 0, width, height)
  ctx.clip()

  const imageScale = props.fit === 'contain'
    ? Math.min(width / image.naturalWidth, height / image.naturalHeight)
    : Math.max(width / image.naturalWidth, height / image.naturalHeight)
  const renderedWidth = image.naturalWidth * imageScale
  const renderedHeight = image.naturalHeight * imageScale
  const offsetX = (width - renderedWidth) / 2
  const offsetY = (height - renderedHeight) / 2
  const document = parseAnnotationDocument(props.documentJson)
  document.marks.forEach(mark => drawAnnotationMark(ctx, mark, renderedWidth, renderedHeight, {
    offsetX,
    offsetY,
  }))
}

watch(() => props.documentJson, () => nextTick(redraw))
watch(() => props.imageUrl, () => nextTick(redraw))
watch(() => props.fit, () => nextTick(redraw))

onMounted(() => {
  resizeObserver = new ResizeObserver(redraw)
  if (containerRef.value) resizeObserver.observe(containerRef.value)
  redraw()
})

onBeforeUnmount(() => resizeObserver?.disconnect())
</script>

<style scoped>
.homework-thumbnail { position: relative; display: block; width: 100%; padding: 0; overflow: hidden; border: 0; border-radius: var(--radius-sm); background: var(--color-surface); cursor: pointer; }
.thumbnail-image { display: block; position: relative; aspect-ratio: var(--thumbnail-ratio, 1); overflow: hidden; }
.thumbnail-caption { display: flex; align-items: center; justify-content: space-between; padding: 4px 6px; background: var(--color-surface); border-top: 1px solid var(--color-border); }
.homework-thumbnail:focus-visible { outline: 2px solid var(--color-brand); outline-offset: 2px; }
.homework-thumbnail img, .homework-thumbnail canvas { position: absolute; inset: 0; display: block; width: 100%; height: 100%; }
.homework-thumbnail img { object-fit: cover; }
.homework-thumbnail.fit-contain img { object-fit: contain; }
.homework-thumbnail canvas { pointer-events: none; }
</style>
