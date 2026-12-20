<template>
  <canvas ref="canvasRef" class="homework-annotation-overlay" aria-hidden="true" />
</template>

<script setup lang="ts">
import { nextTick, onBeforeUnmount, onMounted, ref, watch } from 'vue'
import { drawAnnotationMark, parseAnnotationDocument } from '@shared/utils/homeworkAnnotation'

/**
 * Transparent layer that fills a box exactly covering one displayed image and draws its
 * Annotation Document. `scale` is the CSS zoom applied to the box, so the backing store
 * follows the zoom and marks stay sharp instead of being upscaled.
 */
const props = withDefaults(defineProps<{
  documentJson?: string | null
  scale?: number
  scaleText?: boolean
}>(), {
  documentJson: null,
  scale: 1,
})

// Stay under the smallest browser canvas area limit (iOS Safari, 16,777,216 pixels).
const MAX_CANVAS_PIXELS = 16_000_000

const canvasRef = ref<HTMLCanvasElement | null>(null)
let resizeObserver: ResizeObserver | null = null

const redraw = () => {
  const canvas = canvasRef.value
  if (!canvas) return
  const width = Math.max(1, canvas.clientWidth)
  const height = Math.max(1, canvas.clientHeight)
  const wanted = Math.min(2, window.devicePixelRatio || 1) * Math.max(1, props.scale)
  const pixelRatio = Math.min(wanted, Math.sqrt(MAX_CANVAS_PIXELS / (width * height)))
  canvas.width = Math.max(1, Math.floor(width * pixelRatio))
  canvas.height = Math.max(1, Math.floor(height * pixelRatio))

  const ctx = canvas.getContext('2d')
  if (!ctx) return
  ctx.setTransform(pixelRatio, 0, 0, pixelRatio, 0, 0)
  ctx.clearRect(0, 0, width, height)
  parseAnnotationDocument(props.documentJson).marks.forEach(mark => drawAnnotationMark(ctx, mark, width, height, {
    minimumLineWidth: 2,
    minimumFontSize: props.scaleText ? 0 : 14,
  }))
}

// Pinch and wheel zoom change `scale` every frame. Re-rasterising a canvas of up to 16M pixels
// per frame would stall the gesture, so CSS scales the current bitmap until the zoom settles.
const ZOOM_SETTLE_MS = 150
let zoomTimer: ReturnType<typeof setTimeout> | undefined

watch(() => props.documentJson, () => nextTick(redraw))
watch(() => props.scale, () => {
  clearTimeout(zoomTimer)
  zoomTimer = setTimeout(redraw, ZOOM_SETTLE_MS)
})

onMounted(() => {
  resizeObserver = new ResizeObserver(redraw)
  if (canvasRef.value) resizeObserver.observe(canvasRef.value)
  redraw()
})

onBeforeUnmount(() => {
  resizeObserver?.disconnect()
  clearTimeout(zoomTimer)
})
</script>

<style scoped>
.homework-annotation-overlay { position: absolute; inset: 0; display: block; width: 100%; height: 100%; pointer-events: none; }
</style>
