<template>
  <Teleport to="body">
    <Transition name="viewer">
      <div v-if="visible" class="image-viewer" @click="handleOverlayClick">
        <div class="viewer-header">
          <span class="viewer-counter">{{ currentIndex + 1 }} / {{ images.length }}</span>
          <button class="viewer-close" @click.stop="close">
            <svg width="24" height="24" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2">
              <line x1="18" y1="6" x2="6" y2="18"/>
              <line x1="6" y1="6" x2="18" y2="18"/>
            </svg>
          </button>
        </div>

        <div
          class="viewer-body"
          @touchstart.passive="handleTouchStart"
          @touchmove.passive="handleTouchMove"
          @touchend="handleTouchEnd"
          @touchcancel="handleTouchEnd"
        >
          <div
            ref="imageContainerRef"
            class="viewer-image-container"
            :style="containerStyle"
          >
            <img
              :src="images[currentIndex]"
              alt="预览图片"
              class="viewer-image"
              :style="imageStyle"
              @load="handleImageLoad"
              @click.stop
            />
          </div>
        </div>

        <div v-if="images.length > 1" class="viewer-footer">
          <button class="viewer-nav prev" :disabled="currentIndex === 0" @click.stop="prev">
            <svg width="24" height="24" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2">
              <polyline points="15 18 9 12 15 6"/>
            </svg>
          </button>
          <div class="viewer-dots">
            <span
              v-for="(_, idx) in images"
              :key="idx"
              class="viewer-dot"
              :class="{ active: idx === currentIndex }"
              @click.stop="currentIndex = idx"
            />
          </div>
          <button class="viewer-nav next" :disabled="currentIndex === images.length - 1" @click.stop="next">
            <svg width="24" height="24" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2">
              <polyline points="9 18 15 12 9 6"/>
            </svg>
          </button>
        </div>
      </div>
    </Transition>
  </Teleport>
</template>

<script setup lang="ts">
import { ref, computed, watch } from 'vue'

const props = defineProps<{
  visible: boolean
  images: string[]
  initialIndex?: number
}>()

const emit = defineEmits<{
  close: []
}>()

const currentIndex = ref(0)
const imageContainerRef = ref<HTMLElement | null>(null)

const scale = ref(1)
const translateX = ref(0)
const translateY = ref(0)

const isSwiping = ref(false)
const swipeStartX = ref(0)
const swipeStartY = ref(0)
const swipeDeltaX = ref(0)
const isPinching = ref(false)
const lastPinchDistance = ref(0)
const lastTouchX = ref(0)
const lastTouchY = ref(0)

watch(() => props.visible, (val) => {
  if (val) {
    currentIndex.value = props.initialIndex || 0
    resetTransform()
    document.body.style.overflow = 'hidden'
  } else {
    document.body.style.overflow = ''
  }
})

watch(currentIndex, () => {
  resetTransform()
})

const resetTransform = () => {
  scale.value = 1
  translateX.value = 0
  translateY.value = 0
}

const containerStyle = computed(() => ({
  transform: `translate(${swipeDeltaX.value}px, 0)`,
  transition: isSwiping.value ? 'none' : 'transform 0.3s cubic-bezier(0.4, 0, 0.2, 1)',
}))

const imageStyle = computed(() => ({
  transform: `scale(${scale.value}) translate(${translateX.value}px, ${translateY.value}px)`,
  transition: isPinching.value ? 'none' : 'transform 0.2s ease-out',
}))

const handleImageLoad = () => {}

const handleTouchStart = (e: TouchEvent) => {
  if (e.touches.length === 2) {
    isPinching.value = true
    lastPinchDistance.value = getPinchDistance(e.touches)
    return
  }

  if (e.touches.length === 1) {
    if (scale.value > 1) {
      lastTouchX.value = e.touches[0].clientX
      lastTouchY.value = e.touches[0].clientY
      isPinching.value = true
    } else {
      isSwiping.value = true
      swipeStartX.value = e.touches[0].clientX
      swipeStartY.value = e.touches[0].clientY
      swipeDeltaX.value = 0
    }
  }
}

const handleTouchMove = (e: TouchEvent) => {
  if (e.touches.length === 2) {
    const distance = getPinchDistance(e.touches)
    const delta = distance - lastPinchDistance.value
    lastPinchDistance.value = distance
    scale.value = Math.max(1, Math.min(5, scale.value + delta * 0.005))
    if (scale.value <= 1) {
      translateX.value = 0
      translateY.value = 0
    }
    return
  }

  if (e.touches.length === 1) {
    if (scale.value > 1 && isPinching.value) {
      const dx = e.touches[0].clientX - lastTouchX.value
      const dy = e.touches[0].clientY - lastTouchY.value
      lastTouchX.value = e.touches[0].clientX
      lastTouchY.value = e.touches[0].clientY
      translateX.value += dx / scale.value
      translateY.value += dy / scale.value
    } else if (isSwiping.value) {
      const dx = e.touches[0].clientX - swipeStartX.value
      swipeDeltaX.value = dx * 0.4
    }
  }
}

const handleTouchEnd = () => {
  if (isPinching.value) {
    isPinching.value = false
    if (scale.value <= 1.05) {
      resetTransform()
    }
    return
  }

  if (isSwiping.value) {
    isSwiping.value = false
    const threshold = 60
    if (swipeDeltaX.value < -threshold && currentIndex.value < props.images.length - 1) {
      swipeDeltaX.value = 0
      currentIndex.value++
    } else if (swipeDeltaX.value > threshold && currentIndex.value > 0) {
      swipeDeltaX.value = 0
      currentIndex.value--
    } else {
      swipeDeltaX.value = 0
    }
  }
}

const getPinchDistance = (touches: TouchList): number => {
  const dx = touches[0].clientX - touches[1].clientX
  const dy = touches[0].clientY - touches[1].clientY
  return Math.sqrt(dx * dx + dy * dy)
}

const prev = () => {
  if (currentIndex.value > 0) {
    currentIndex.value--
  }
}

const next = () => {
  if (currentIndex.value < props.images.length - 1) {
    currentIndex.value++
  }
}

const handleOverlayClick = (e: MouseEvent) => {
  if (e.target === e.currentTarget) {
    close()
  }
}

const close = () => {
  emit('close')
}
</script>

<style scoped>
.image-viewer {
  position: fixed;
  inset: 0;
  background: #000000;
  z-index: 2000;
  display: flex;
  flex-direction: column;
}

.viewer-header {
  position: absolute;
  top: 0;
  left: 0;
  right: 0;
  display: flex;
  align-items: center;
  justify-content: space-between;
  padding: max(12px, env(safe-area-inset-top)) 16px 12px;
  z-index: 10;
  background: linear-gradient(180deg, rgba(0, 0, 0, 0.5) 0%, transparent 100%);
}

.viewer-counter {
  color: #ffffff;
  font-size: 14px;
  font-weight: 500;
  padding: 4px 12px;
  background: rgba(255, 255, 255, 0.15);
  border-radius: 100px;
  backdrop-filter: blur(8px);
}

.viewer-close {
  width: 40px;
  height: 40px;
  border: none;
  background: rgba(255, 255, 255, 0.12);
  backdrop-filter: blur(10px);
  -webkit-backdrop-filter: blur(10px);
  border-radius: 50%;
  color: #ffffff;
  cursor: pointer;
  display: flex;
  align-items: center;
  justify-content: center;
  transition: all 0.25s var(--ease-out-expo);
}

.viewer-close:active {
  transform: scale(0.9);
  background: rgba(255, 255, 255, 0.25);
}

@media (hover: hover) and (pointer: fine) {
  .viewer-close:hover {
    background: rgba(255, 255, 255, 0.25);
  }
}

.viewer-body {
  flex: 1;
  display: flex;
  align-items: center;
  justify-content: center;
  overflow: hidden;
  touch-action: none;
  user-select: none;
  -webkit-user-select: none;
}

.viewer-image-container {
  display: flex;
  align-items: center;
  justify-content: center;
  width: 100%;
  height: 100%;
}

.viewer-image {
  max-width: 100%;
  max-height: 100%;
  object-fit: contain;
  display: block;
  will-change: transform;
}

.viewer-footer {
  position: absolute;
  bottom: 0;
  left: 0;
  right: 0;
  display: flex;
  align-items: center;
  justify-content: space-between;
  padding: 12px 20px max(20px, env(safe-area-inset-bottom));
  background: linear-gradient(0deg, rgba(0, 0, 0, 0.5) 0%, transparent 100%);
}

.viewer-nav {
  width: 44px;
  height: 44px;
  border: none;
  background: rgba(255, 255, 255, 0.12);
  backdrop-filter: blur(10px);
  -webkit-backdrop-filter: blur(10px);
  border-radius: 50%;
  color: #ffffff;
  cursor: pointer;
  display: flex;
  align-items: center;
  justify-content: center;
  transition: all 0.25s var(--ease-out-expo);
}

.viewer-nav:active:not(:disabled) {
  transform: scale(0.9);
  background: rgba(255, 255, 255, 0.3);
}

@media (hover: hover) and (pointer: fine) {
  .viewer-nav:hover:not(:disabled) {
    background: rgba(255, 255, 255, 0.25);
  }
}

.viewer-nav:disabled {
  opacity: 0.25;
  cursor: not-allowed;
}

.viewer-dots {
  display: flex;
  gap: 6px;
  align-items: center;
}

.viewer-dot {
  width: 6px;
  height: 6px;
  border-radius: 50%;
  background: rgba(255, 255, 255, 0.35);
  transition: all 0.3s var(--ease-out-expo);
  cursor: pointer;
}

.viewer-dot:active {
  transform: scale(0.85);
}

.viewer-dot.active {
  background: #ffffff;
  transform: scale(1.3);
}

.viewer-enter-active {
  animation: viewerIn 0.35s var(--ease-out-expo) forwards;
}

.viewer-leave-active {
  animation: viewerOut 0.3s var(--ease-out-expo) forwards;
}

@keyframes viewerIn {
  from {
    opacity: 0;
  }
  to {
    opacity: 1;
  }
}

@keyframes viewerOut {
  from {
    opacity: 1;
  }
  to {
    opacity: 0;
  }
}
</style>
