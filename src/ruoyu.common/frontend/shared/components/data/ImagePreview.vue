<template>
  <Teleport to="body">
    <Transition name="preview">
      <div v-if="visible" class="image-preview-overlay" @click="handleOverlayClick">
        <div class="preview-backdrop" />

        <div class="preview-toolbar">
          <button class="toolbar-btn close-btn" @click.stop="close">
            <svg width="20" height="20" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2">
              <line x1="18" y1="6" x2="6" y2="18"/>
              <line x1="6" y1="6" x2="18" y2="18"/>
            </svg>
          </button>

          <div class="toolbar-actions">
            <button class="toolbar-btn" :disabled="scale <= minScale" @click.stop="zoomOut">
              <svg width="18" height="18" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2">
                <circle cx="11" cy="11" r="8"/>
                <line x1="21" y1="21" x2="16.65" y2="16.65"/>
                <line x1="8" y1="11" x2="14" y2="11"/>
              </svg>
            </button>
            <span class="zoom-level">{{ Math.round(scale * 100) }}%</span>
            <button class="toolbar-btn" :disabled="scale >= maxScale" @click.stop="zoomIn">
              <svg width="18" height="18" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2">
                <circle cx="11" cy="11" r="8"/>
                <line x1="21" y1="21" x2="16.65" y2="16.65"/>
                <line x1="11" y1="8" x2="11" y2="14"/>
                <line x1="8" y1="11" x2="14" y2="11"/>
              </svg>
            </button>
            <button class="toolbar-btn" @click.stop="resetTransform">
              <svg width="18" height="18" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2">
                <polyline points="1 4 1 10 7 10"/>
                <path d="M3.51 15a9 9 0 1 0 2.13-9.36L1 10"/>
              </svg>
            </button>
          </div>
        </div>

        <div
          ref="imageContainerRef"
          class="preview-image-container"
          @mousedown="handleMouseDown"
          @mousemove="handleMouseMove"
          @mouseup="handleMouseUp"
          @mouseleave="handleMouseUp"
          @wheel="handleWheel"
          @touchstart="handleTouchStart"
          @touchmove="handleTouchMove"
          @touchend="handleTouchEnd"
        >
          <div class="preview-image-wrapper">
            <img
              v-if="thumbnailUrls && thumbnailUrls.length > 0"
              :src="currentThumbnailUrl"
              alt=""
              class="preview-image preview-image-thumb"
              :class="{ 'thumb-hidden': isHighResLoaded }"
              :style="imageStyle"
              draggable="false"
            />
            <img
              ref="imageRef"
              :src="currentImageUrl"
              alt="预览图片"
              class="preview-image preview-image-highres"
              :class="{ 'highres-loaded': isHighResLoaded }"
              :style="imageStyle"
              draggable="false"
              @load="handleImageLoad"
            />
            <!-- Covers the loaded full image box and follows its zoom/pan, e.g. for homework annotations. -->
            <div v-if="$slots.overlay && isHighResLoaded" class="preview-image-overlay" :style="imageStyle">
              <slot name="overlay" :index="currentIndex" :scale="scale" />
            </div>
            <div v-if="isImageLoading" class="image-loading-indicator">
              <div class="loading-spinner"></div>
            </div>
          </div>
        </div>

        <div v-if="imageCount > 1" class="preview-nav">
          <button class="nav-btn" @click.stop="prevImage">
            <svg width="20" height="20" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2">
              <polyline points="15 18 9 12 15 6"/>
            </svg>
          </button>
          <span class="nav-counter">{{ currentIndex + 1 }} / {{ imageCount }}</span>
          <button class="nav-btn" @click.stop="nextImage">
            <svg width="20" height="20" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2">
              <polyline points="9 18 15 12 9 6"/>
            </svg>
          </button>
        </div>

        <div class="preview-hint">
          <span v-if="isMobile">双指缩放 · 单指拖动</span>
          <span v-else>滚轮缩放 · 拖拽移动</span>
        </div>
      </div>
    </Transition>
  </Teleport>
</template>

<script setup lang="ts">
import { ref, computed, watch, onBeforeUnmount } from 'vue'
import { useModalManager } from '@/composables/useModalManager'

const props = withDefaults(defineProps<{
  visible?: boolean
  imageUrls?: string[]
  thumbnailUrls?: string[]
  initialIndex?: number
}>(), {
  visible: false,
  imageUrls: () => [],
  thumbnailUrls: () => [],
  initialIndex: 0,
})

const emit = defineEmits<{
  'update:visible': [value: boolean]
  'update:index': [value: number]
}>()

const { openModal, closeModal } = useModalManager()
const imageContainerRef = ref<HTMLElement | null>(null)
const imageRef = ref<HTMLImageElement | null>(null)

const currentIndex = ref(props.initialIndex)
const scale = ref(1)
const translateX = ref(0)
const translateY = ref(0)

const minScale = 0.5
const maxScale = 5
const zoomStep = 0.25

const isDragging = ref(false)
const dragStartX = ref(0)
const dragStartY = ref(0)
const dragStartTranslateX = ref(0)
const dragStartTranslateY = ref(0)

const lastTouchDistance = ref(0)
const lastTouchCenter = ref<{ x: number; y: number }>({ x: 0, y: 0 })
const isPinching = ref(false)
const isSingleTouch = ref(false)
const touchStartTime = ref(0)

const isMobile = ref(false)
const isImageLoading = ref(false)
const isHighResLoaded = ref(false)

const currentImageUrl = computed(() => {
  if (!props.imageUrls.length) return ''
  return props.imageUrls[Math.max(0, Math.min(currentIndex.value, props.imageUrls.length - 1))]
})

const currentThumbnailUrl = computed(() => {
  if (!props.thumbnailUrls.length) return ''
  return props.thumbnailUrls[Math.max(0, Math.min(currentIndex.value, props.thumbnailUrls.length - 1))]
})

const imageCount = computed(() => props.imageUrls.length)

const imageStyle = computed(() => ({
  transform: `translate(${translateX.value}px, ${translateY.value}px) scale(${scale.value})`,
  transition: isDragging.value || isPinching.value ? 'none' : 'transform 0.3s var(--ease-out-quart)',
  cursor: isDragging.value ? 'grabbing' : scale.value > 1 ? 'grab' : 'zoom-in',
}))

// 只归还本组件持有的滚动锁
let locked = false
const lockScroll = (lock: boolean) => {
  if (lock === locked) return
  locked = lock
  if (lock) openModal()
  else closeModal()
}

watch(() => props.visible, (val) => {
  if (val) {
    currentIndex.value = props.initialIndex
    resetTransform()
    checkMobile()
  }
  lockScroll(val)
})

// 打开状态下被卸载时归还滚动锁
onBeforeUnmount(() => lockScroll(false))

watch(() => props.initialIndex, (val) => {
  currentIndex.value = val
})

watch(currentIndex, (val, oldVal) => {
  emit('update:index', val)
  resetTransform()
  if (val !== oldVal) {
    isImageLoading.value = true
    isHighResLoaded.value = false
  }
})

watch(currentImageUrl, () => {
  isImageLoading.value = true
  isHighResLoaded.value = false
})

const checkMobile = () => {
  isMobile.value = /Android|webOS|iPhone|iPad|iPod|BlackBerry|IEMobile|Opera Mini/i.test(navigator.userAgent)
    || ('ontouchstart' in window && window.innerWidth < 1024)
}

const close = () => {
  emit('update:visible', false)
}

const handleOverlayClick = (e: MouseEvent) => {
  if (e.target === e.currentTarget || (e.target as HTMLElement).classList.contains('preview-backdrop')) {
    close()
  }
}

const resetTransform = () => {
  scale.value = 1
  translateX.value = 0
  translateY.value = 0
}

const zoomIn = () => {
  scale.value = Math.min(maxScale, scale.value + zoomStep)
}

const zoomOut = () => {
  scale.value = Math.max(minScale, scale.value - zoomStep)
  if (scale.value <= 1) {
    translateX.value = 0
    translateY.value = 0
  }
}

const handleWheel = (e: WheelEvent) => {
  e.preventDefault()
  const delta = e.deltaY > 0 ? -zoomStep : zoomStep
  const newScale = Math.min(maxScale, Math.max(minScale, scale.value + delta))

  if (newScale !== scale.value) {
    const rect = imageContainerRef.value!.getBoundingClientRect()
    const mouseX = e.clientX - rect.left - rect.width / 2
    const mouseY = e.clientY - rect.top - rect.height / 2

    const scaleRatio = newScale / scale.value
    translateX.value = mouseX - (mouseX - translateX.value) * scaleRatio
    translateY.value = mouseY - (mouseY - translateY.value) * scaleRatio
    scale.value = newScale

    if (scale.value <= 1) {
      translateX.value = 0
      translateY.value = 0
    }
  }
}

const handleMouseDown = (e: MouseEvent) => {
  if (e.button !== 0) return
  isDragging.value = true
  dragStartX.value = e.clientX
  dragStartY.value = e.clientY
  dragStartTranslateX.value = translateX.value
  dragStartTranslateY.value = translateY.value
}

const handleMouseMove = (e: MouseEvent) => {
  if (!isDragging.value) return
  e.preventDefault()
  const dx = e.clientX - dragStartX.value
  const dy = e.clientY - dragStartY.value
  translateX.value = dragStartTranslateX.value + dx
  translateY.value = dragStartTranslateY.value + dy
}

const handleMouseUp = () => {
  isDragging.value = false
}

const getTouchDistance = (touches: TouchList): number => {
  const dx = touches[0].clientX - touches[1].clientX
  const dy = touches[0].clientY - touches[1].clientY
  return Math.sqrt(dx * dx + dy * dy)
}

const getTouchCenter = (touches: TouchList): { x: number; y: number } => {
  return {
    x: (touches[0].clientX + touches[1].clientX) / 2,
    y: (touches[0].clientY + touches[1].clientY) / 2,
  }
}

const handleTouchStart = (e: TouchEvent) => {
  if (e.touches.length === 2) {
    isPinching.value = true
    isSingleTouch.value = false
    lastTouchDistance.value = getTouchDistance(e.touches)
    lastTouchCenter.value = getTouchCenter(e.touches)
  } else if (e.touches.length === 1) {
    isSingleTouch.value = true
    isPinching.value = false
    touchStartTime.value = Date.now()
    dragStartX.value = e.touches[0].clientX
    dragStartY.value = e.touches[0].clientY
    dragStartTranslateX.value = translateX.value
    dragStartTranslateY.value = translateY.value
  }
}

const handleTouchMove = (e: TouchEvent) => {
  e.preventDefault()

  if (e.touches.length === 2 && isPinching.value) {
    const distance = getTouchDistance(e.touches)
    const center = getTouchCenter(e.touches)
    const scaleRatio = distance / lastTouchDistance.value
    const newScale = Math.min(maxScale, Math.max(minScale, scale.value * scaleRatio))

    if (newScale !== scale.value && imageContainerRef.value) {
      const rect = imageContainerRef.value.getBoundingClientRect()
      const centerX = center.x - rect.left - rect.width / 2
      const centerY = center.y - rect.top - rect.height / 2

      const zoomRatio = newScale / scale.value
      translateX.value = centerX - (centerX - translateX.value) * zoomRatio
      translateY.value = centerY - (centerY - translateY.value) * zoomRatio
      scale.value = newScale
    }

    lastTouchDistance.value = distance
    lastTouchCenter.value = center
  } else if (e.touches.length === 1 && isSingleTouch.value) {
    const dx = e.touches[0].clientX - dragStartX.value
    const dy = e.touches[0].clientY - dragStartY.value
    translateX.value = dragStartTranslateX.value + dx
    translateY.value = dragStartTranslateY.value + dy
  }
}

const handleTouchEnd = (e: TouchEvent) => {
  if (e.touches.length < 2) {
    isPinching.value = false
  }
  if (e.touches.length === 0) {
    isSingleTouch.value = false
    if (scale.value <= 1) {
      translateX.value = 0
      translateY.value = 0
    }
  }
}

const prevImage = () => {
  if (imageCount.value <= 1) return
  currentIndex.value = (currentIndex.value - 1 + imageCount.value) % imageCount.value
}

const nextImage = () => {
  if (imageCount.value <= 1) return
  currentIndex.value = (currentIndex.value + 1) % imageCount.value
}

const handleImageLoad = () => {
  isImageLoading.value = false
  isHighResLoaded.value = true
}
</script>

<style scoped>
.image-preview-overlay {
  position: fixed;
  inset: 0;
  z-index: 100;
  display: flex;
  flex-direction: column;
  align-items: center;
  justify-content: center;
}

.preview-backdrop {
  position: absolute;
  inset: 0;
  background: rgba(12, 12, 12, 0.92);
  backdrop-filter: blur(8px);
}

.preview-toolbar {
  position: absolute;
  top: 0;
  left: 0;
  right: 0;
  display: flex;
  align-items: center;
  justify-content: space-between;
  padding: 12px 16px;
  z-index: 2;
  background: linear-gradient(to bottom, rgba(0,0,0,0.4), transparent);
}

.toolbar-actions {
  display: flex;
  align-items: center;
  gap: 8px;
}

.toolbar-btn {
  width: 40px;
  height: 40px;
  border: none;
  background: color-mix(in srgb, var(--color-surface-elevated) 12%, transparent);
  border-radius: 10px;
  cursor: pointer;
  display: flex;
  align-items: center;
  justify-content: center;
  color: var(--color-surface-elevated);
  transition: all 0.2s var(--ease-out-quart);
  backdrop-filter: blur(8px);
}

.toolbar-btn:hover:not(:disabled) {
  background: color-mix(in srgb, var(--color-surface-elevated) 25%, transparent);
}

.toolbar-btn:disabled {
  opacity: 0.35;
  cursor: not-allowed;
}

.close-btn {
  width: 40px;
  height: 40px;
}

.zoom-level {
  font-size: 13px;
  color: color-mix(in srgb, var(--color-surface-elevated) 80%, transparent);
  font-weight: 500;
  min-width: 48px;
  text-align: center;
  font-variant-numeric: tabular-nums;
}

.preview-image-container {
  position: relative;
  width: 100%;
  height: 100%;
  display: flex;
  align-items: center;
  justify-content: center;
  overflow: hidden;
  z-index: 1;
  touch-action: none;
}

.preview-image-wrapper {
  position: relative;
  display: flex;
  align-items: center;
  justify-content: center;
  max-width: 90vw;
  max-height: 80vh;
}

.preview-image {
  max-width: 90vw;
  max-height: 80vh;
  object-fit: contain;
  user-select: none;
  -webkit-user-drag: none;
  will-change: transform, opacity;
}

.preview-image-thumb {
  position: absolute;
  inset: 0;
  margin: auto;
  filter: blur(8px) brightness(0.7);
  opacity: 1;
  transition: opacity 0.4s var(--ease-out-quart);
}

.preview-image-thumb.thumb-hidden {
  opacity: 0;
}

.preview-image-highres {
  position: relative;
  opacity: 0;
  transition: opacity 0.4s var(--ease-out-quart);
}

.preview-image-highres.highres-loaded {
  opacity: 1;
}

.preview-image-overlay {
  position: absolute;
  inset: 0;
  pointer-events: none;
  will-change: transform;
}

.image-loading-indicator {
  position: absolute;
  inset: 0;
  display: flex;
  align-items: center;
  justify-content: center;
  pointer-events: none;
}

.loading-spinner {
  width: 36px;
  height: 36px;
  border: 3px solid color-mix(in srgb, var(--color-surface-elevated) 15%, transparent);
  border-top-color: color-mix(in srgb, var(--color-surface-elevated) 80%, transparent);
  border-radius: 50%;
  animation: globalSpin 0.8s linear infinite;
}

@keyframes globalSpin {
  to { transform: rotate(360deg); }
}

.preview-nav {
  position: absolute;
  bottom: 24px;
  left: 50%;
  transform: translateX(-50%);
  display: flex;
  align-items: center;
  gap: 12px;
  padding: 8px 16px;
  background: color-mix(in srgb, var(--color-surface-elevated) 12%, transparent);
  backdrop-filter: blur(12px);
  border-radius: 100px;
  z-index: 2;
}

.nav-btn {
  width: 36px;
  height: 36px;
  border: none;
  background: color-mix(in srgb, var(--color-surface-elevated) 15%, transparent);
  border-radius: 50%;
  cursor: pointer;
  display: flex;
  align-items: center;
  justify-content: center;
  color: var(--color-surface-elevated);
  transition: all 0.2s var(--ease-out-quart);
}

.nav-btn:hover {
  background: color-mix(in srgb, var(--color-surface-elevated) 30%, transparent);
}

.nav-counter {
  font-size: 13px;
  color: color-mix(in srgb, var(--color-surface-elevated) 85%, transparent);
  font-weight: 500;
  min-width: 48px;
  text-align: center;
  font-variant-numeric: tabular-nums;
}

.preview-hint {
  position: absolute;
  bottom: 72px;
  left: 50%;
  transform: translateX(-50%);
  font-size: 12px;
  color: color-mix(in srgb, var(--color-surface-elevated) 40%, transparent);
  z-index: 2;
  pointer-events: none;
}

/* 动画 */
.preview-enter-active,
.preview-leave-active {
  transition: all 0.35s var(--ease-out-quart);
}

.preview-enter-from .preview-backdrop,
.preview-leave-to .preview-backdrop {
  opacity: 0;
}

.preview-enter-from .preview-image-wrapper,
.preview-leave-to .preview-image-wrapper {
  opacity: 0;
  transform: scale(0.85);
}

.preview-enter-from .preview-toolbar,
.preview-leave-to .preview-toolbar,
.preview-enter-from .preview-nav,
.preview-leave-to .preview-nav,
.preview-enter-from .preview-hint,
.preview-leave-to .preview-hint {
  opacity: 0;
  transform: translateY(-10px);
}

.preview-enter-active .preview-backdrop,
.preview-leave-active .preview-backdrop {
  transition: opacity 0.35s var(--ease-out-quart);
}

.preview-enter-active .preview-image-wrapper,
.preview-leave-active .preview-image-wrapper {
  transition: all 0.35s var(--ease-out-quart);
}

.preview-enter-active .preview-toolbar,
.preview-leave-active .preview-toolbar,
.preview-enter-active .preview-nav,
.preview-leave-active .preview-nav,
.preview-enter-active .preview-hint,
.preview-leave-active .preview-hint {
  transition: all 0.3s var(--ease-out-quart) 0.1s;
}

@media (max-width: 640px) {
  .toolbar-actions .zoom-level {
    display: none;
  }

  .preview-hint {
    bottom: 68px;
  }

  .preview-nav {
    bottom: 16px;
    padding: 6px 12px;
    gap: 8px;
  }

  .nav-btn {
    width: 32px;
    height: 32px;
  }

  .nav-counter {
    font-size: 12px;
    min-width: 36px;
  }
}
</style>
