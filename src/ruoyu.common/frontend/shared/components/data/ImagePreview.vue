<template>
  <Teleport to="body" :disabled="inline">
    <Transition name="preview">
      <div v-if="visible" ref="overlayRef" class="image-preview-overlay" :role="inline ? undefined : 'dialog'" :aria-modal="inline ? undefined : true"
        :aria-label="inline ? undefined : '图片预览'" :tabindex="inline ? undefined : -1">
        <div class="preview-backdrop" />

        <div ref="toolbarRef" class="preview-toolbar">
          <CloseButton variant="quiet" aria-label="关闭大图" @click.stop="close" />

          <span v-if="originalState === 'shown'" class="original-label" role="status">
            <svg width="16" height="16" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true">
              <path d="m5 12 4 4L19 6"/>
            </svg>
            已显示原图
          </span>
          <button v-else-if="loadOriginal || originalUrls?.[currentIndex]" class="original-action" type="button"
            :disabled="originalState === 'loading'" @click.stop="openOriginal">
            {{ originalState === 'loading' ? '正在加载原图' : originalState === 'error' ? '重试查看原图' : '查看原图' }}
          </button>
          <div v-if="$slots.tools" class="preview-tools"><slot name="tools" /></div>
          <div class="toolbar-actions" role="group" aria-label="图片缩放">
            <button type="button" class="toolbar-btn" aria-label="缩小" :disabled="scale <= minScale" @click.stop="zoomOut">
              <svg width="18" height="18" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2">
                <circle cx="11" cy="11" r="8"/>
                <line x1="21" y1="21" x2="16.65" y2="16.65"/>
                <line x1="8" y1="11" x2="14" y2="11"/>
              </svg>
            </button>
            <span class="zoom-level">{{ Math.round(scale * 100) }}%</span>
            <button type="button" class="toolbar-btn" aria-label="放大" :disabled="scale >= maxScale" @click.stop="zoomIn">
              <svg width="18" height="18" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2">
                <circle cx="11" cy="11" r="8"/>
                <line x1="21" y1="21" x2="16.65" y2="16.65"/>
                <line x1="11" y1="8" x2="11" y2="14"/>
                <line x1="8" y1="11" x2="14" y2="11"/>
              </svg>
            </button>
            <button type="button" class="toolbar-btn" aria-label="重置缩放" @click.stop="resetTransform">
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
          @pointerdown="handlePointerDown"
          @pointermove="handlePointerMove"
          @pointerup="handlePointerUp"
          @lostpointercapture="handleCaptureLost"
          @click="handleContainerClick"
          @wheel="handleWheel"
          @touchstart="handleTouchStart"
          @touchmove="handleTouchMove"
          @touchend="handleTouchEnd"
          @touchcancel="handleTouchCancel"
        >
          <div ref="panAreaRef" class="preview-image-wrapper">
            <!-- One transformed stage carries every layer, so a gesture frame writes a single transform. -->
            <div
              ref="stageRef"
              class="preview-stage"
              :class="{ 'is-gesturing': isGesturing, 'is-zoomed': scale > 1 }"
            >
              <Transition name="preview-thumb">
                <MistakeImage
                  v-if="thumbnailUrls && thumbnailUrls.length > 0 && !isHighResLoaded"
                  :src="currentThumbnailUrl"
                  alt=""
                  class="preview-image preview-image-thumb"
                  draggable="false"
                />
              </Transition>
              <MistakeImage
                v-if="originalState !== 'shown'"
                :src="currentImageUrl"
                alt="预览图片"
                class="preview-image preview-image-highres"
                :class="{ 'highres-loaded': isHighResLoaded }"
                draggable="false"
                @load="handleImageLoad"
              />
              <MistakeImage
                v-if="originalSrc"
                :key="originalSrc"
                :src="originalSrc"
                alt="原图"
                class="preview-image preview-image-highres"
                :class="{ 'original-pending': originalState === 'loading', 'highres-loaded': originalState === 'shown' }"
                draggable="false"
                @load="originalState = 'shown'"
                @error="originalFailed"
                @unavailable="originalFailed"
              />
              <!-- Covers the loaded full image box and follows its zoom/pan, e.g. for homework annotations. -->
              <div v-if="$slots.overlay && isHighResLoaded" class="preview-image-overlay">
                <slot name="overlay" :index="currentIndex" :scale="scale" />
              </div>
            </div>
            <div v-if="originalState === 'loading' || (isImageLoading && originalState !== 'shown')" class="image-loading-indicator" role="status"
              :class="{ 'original-loading': originalState === 'loading' }"
              :aria-label="originalState === 'loading' ? '正在加载原图' : '正在加载图片'">
              <div class="loading-spinner"></div>
            </div>
          </div>
        </div>

        <div v-if="imageCount > 1" class="preview-nav"
          :class="{ 'is-zoomed': scale > 1, 'is-gesturing': isGesturing }">
          <button type="button" class="nav-btn" aria-label="上一张" @click.stop="prevImage">
            <svg width="20" height="20" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2">
              <polyline points="15 18 9 12 15 6"/>
            </svg>
          </button>
          <span class="nav-counter" aria-live="polite">{{ currentIndex + 1 }} / {{ imageCount }}</span>
          <button type="button" class="nav-btn" aria-label="下一张" @click.stop="nextImage">
            <svg width="20" height="20" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2">
              <polyline points="9 18 15 12 9 6"/>
            </svg>
          </button>
        </div>

        <div v-if="scale <= 1" class="preview-hint">
          <span v-if="isMobile">双指缩放 · 单指拖动 · 轻点空白处关闭</span>
          <span v-else>滚轮缩放 · 拖拽移动 · 点击空白处关闭</span>
        </div>
      </div>
    </Transition>
  </Teleport>
</template>

<script setup lang="ts">
import CloseButton from '../common/CloseButton.vue'
import MistakeImage from '@shared/components/common/MistakeImage.vue'
import { ref, computed, nextTick, watch, onBeforeUnmount } from 'vue'
import { useModalManager } from '@/composables/useModalManager'
import { useFrameTransform, wheelZoomFactor, type ViewTransform } from '@shared/composables/useFrameTransform'

const props = withDefaults(defineProps<{
  inline?: boolean
  galleryGestures?: boolean
  visible?: boolean
  imageUrls?: string[]
  thumbnailUrls?: string[]
  originalUrls?: string[]
  loadOriginal?: (index: number) => Promise<void>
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
const panAreaRef = ref<HTMLElement | null>(null)
const stageRef = ref<HTMLElement | null>(null)

const toolbarRef = ref<HTMLElement | null>(null)
const currentIndex = ref(props.initialIndex)
const originalState = ref<'preview' | 'loading' | 'shown' | 'error'>('preview')
const originalSrc = ref('')
let selection = 0
async function openOriginal() {
  const requested = ++selection
  originalState.value = 'loading'
  try {
    await props.loadOriginal?.(currentIndex.value)
    if (requested !== selection || !props.visible) return
    originalSrc.value = props.originalUrls?.[currentIndex.value] || ''
    if (!originalSrc.value) originalFailed()
  } catch {
    if (requested === selection) originalFailed()
  }
}
function originalFailed() {
  originalSrc.value = ''
  originalState.value = 'error'
}
function resetOriginal() {
  ++selection
  originalSrc.value = ''
  originalState.value = 'preview'
}

const minScale = computed(() => props.galleryGestures ? 1 : 0.5)
const maxScale = 5
const zoomStep = 0.25
const swipeDistance = 64

// Live pan/zoom. Gestures change it on every move and draw it straight onto the stage once per frame;
// the reactive `scale` (toolbar state, overlay sharpness) and the pan reset follow when the gesture ends.
const view: ViewTransform = { x: 0, y: 0, scale: 1 }
const scale = ref(1)
const isGesturing = ref(false)
const stage = useFrameTransform(stageRef)

type Point = { x: number; y: number }
let gesture: 'none' | 'drag' | 'pinch' = 'none'
let capturedPointer: number | null = null
let canSwipe = false
let containerCenter: Point = { x: 0, y: 0 }
let dragStart = { pointerX: 0, pointerY: 0, x: 0, y: 0 }
let pinchStart = { distance: 1, imageX: 0, imageY: 0, scale: 1 }

// Tap outside the picture to close. Only a deliberate tap counts: one finger or the primary mouse
// button, released within `tapSlop` of where it went down, and for touch within `longPressMs`.
// Any drag, pan, swipe or a second finger (pinch) cancels it for the rest of that touch sequence,
// so a pinch whose last finger lifts over the dark area never closes the preview.
const tapSlop = 10
const longPressMs = 500
const imageHitMargin = 12
let tap: { x: number; y: number; at: number; touch: boolean } | null = null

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

// 只归还本组件持有的滚动锁
let locked = false
const lockScroll = (lock: boolean) => {
  if (lock === locked) return
  locked = lock
  if (lock) openModal()
  else closeModal()
}

// Esc closes the picture only. It is caught on window before the drawer or dialog underneath sees it
// (BaseDrawer listens on document, a modal <dialog> cancels on the key's default action).
const handleEscape = (e: KeyboardEvent) => {
  if (e.key === 'Tab') { trapTab(e); return }
  if (e.key !== 'Escape' || !props.visible || toolbarRef.value?.querySelector('dialog[open]')) return
  e.preventDefault()
  e.stopImmediatePropagation()
  close()
}
// The picture covers the page, so the keyboard stays with it and goes back to the control that opened it.
const overlayRef = ref<HTMLElement | null>(null)
const trapTab = (e: KeyboardEvent) => {
  const root = overlayRef.value
  if (!root || !props.visible || document.querySelector('dialog:modal')) return
  e.stopImmediatePropagation()
  const controls = Array.from(root.querySelectorAll<HTMLElement>('button:enabled, a[href], [tabindex="0"]')).filter(el => el.getClientRects().length)
  const index = controls.indexOf(document.activeElement as HTMLElement)
  if (index >= 0 && (e.shiftKey ? index > 0 : index < controls.length - 1)) return
  e.preventDefault()
  ;(controls[e.shiftKey ? controls.length - 1 : 0] ?? root).focus()
}
let opener: HTMLElement | null = null
const holdFocus = async (hold: boolean) => {
  if (props.inline || !globalThis.document?.body) return
  if (hold) {
    opener = document.activeElement instanceof HTMLElement ? document.activeElement : null
    await nextTick()
    if (props.visible) overlayRef.value?.focus({ preventScroll: true })
    return
  }
  const back = opener
  opener = null
  if (back?.isConnected) back.focus({ preventScroll: true })
}
let listening = false
const listenForEscape = (on: boolean) => {
  if (on === listening) return
  listening = on
  if (on) window.addEventListener('keydown', handleEscape, true)
  else window.removeEventListener('keydown', handleEscape, true)
}

watch(() => props.visible, (val) => {
  resetOriginal()
  if (val) {
    currentIndex.value = props.initialIndex
    resetTransform()
    checkMobile()
  }
  lockScroll(val)
  listenForEscape(val && !props.inline)
  void holdFocus(val)
})

// 打开状态下被卸载时归还滚动锁
onBeforeUnmount(() => {
  lockScroll(false)
  listenForEscape(false)
})

watch(() => props.initialIndex, (val) => {
  currentIndex.value = val
})

watch(currentIndex, (val, oldVal) => {
  resetOriginal()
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

/** Whether a point lies on the displayed picture (placeholder or full image), as zoomed and panned. */
const isOnImage = (x: number, y: number) => {
  const images = stageRef.value?.querySelectorAll('.preview-image') ?? []
  return Array.from(images).some(image => {
    const box = image.getBoundingClientRect()
    return box.width > 0 && box.height > 0
      && x >= box.left - imageHitMargin && x <= box.right + imageHitMargin
      && y >= box.top - imageHitMargin && y <= box.bottom + imageHitMargin
  })
}

const handleContainerClick = (e: MouseEvent) => {
  const press = tap
  tap = null
  if (!press || Math.hypot(e.clientX - press.x, e.clientY - press.y) > tapSlop) return
  if (!isOnImage(e.clientX, e.clientY)) close()
}

const clampScale = (value: number) => Math.min(maxScale, Math.max(minScale.value, value))

/** Settles the view: an unzoomed image recentres, and the transform is written at once (animated). */
const commitView = () => {
  if (view.scale <= 1) {
    view.x = 0
    view.y = 0
  }
  scale.value = view.scale
  stage.apply(view)
}

const resetTransform = () => {
  gesture = 'none'
  isGesturing.value = false
  view.x = 0
  view.y = 0
  view.scale = 1
  commitView()
}

/** Zooms to `nextScale` keeping the point at `anchor` (relative to the container centre) still. */
const zoomAround = (nextScale: number, anchorX = 0, anchorY = 0) => {
  if (nextScale === view.scale) return
  const ratio = nextScale / view.scale
  view.x = anchorX - (anchorX - view.x) * ratio
  view.y = anchorY - (anchorY - view.y) * ratio
  view.scale = nextScale
  commitView()
}

const zoomIn = () => zoomAround(clampScale(view.scale + zoomStep))

const zoomOut = () => zoomAround(clampScale(view.scale - zoomStep))

// Measured once per gesture: reading layout on every move would force a synchronous layout per event.
const measureContainer = () => {
  const rect = imageContainerRef.value?.getBoundingClientRect()
  containerCenter = rect
    ? { x: rect.left + rect.width / 2, y: rect.top + rect.height / 2 }
    : { x: 0, y: 0 }
}

const handleWheel = (e: WheelEvent) => {
  e.preventDefault()
  measureContainer()
  const nextScale = clampScale(view.scale * wheelZoomFactor(e))
  zoomAround(nextScale, e.clientX - containerCenter.x, e.clientY - containerCenter.y)
}

const beginDrag = (pointerX: number, pointerY: number, allowSwipe = true) => {
  gesture = 'drag'
  canSwipe = allowSwipe && props.galleryGestures === true
  dragStart = { pointerX, pointerY, x: view.x, y: view.y }
  isGesturing.value = true
}

const dragTo = (pointerX: number, pointerY: number) => {
  if (tap && Math.hypot(pointerX - tap.x, pointerY - tap.y) > tapSlop) tap = null
  view.x = dragStart.x + pointerX - dragStart.pointerX
  view.y = dragStart.y + pointerY - dragStart.pointerY
  stage.schedule(view)
}

const touchPair = (touches: TouchList) => {
  const first = touches[0]
  const second = touches[1]
  return {
    distance: Math.max(1, Math.hypot(second.clientX - first.clientX, second.clientY - first.clientY)),
    x: (first.clientX + second.clientX) / 2 - containerCenter.x,
    y: (first.clientY + second.clientY) / 2 - containerCenter.y,
  }
}

const beginPinch = (touches: TouchList) => {
  const pair = touchPair(touches)
  gesture = 'pinch'
  pinchStart = {
    distance: pair.distance,
    imageX: (pair.x - view.x) / view.scale,
    imageY: (pair.y - view.y) / view.scale,
    scale: view.scale,
  }
  isGesturing.value = true
}

// The image point first under the fingers' midpoint stays under it, so two fingers zoom and pan together.
const pinchTo = (touches: TouchList) => {
  const pair = touchPair(touches)
  const nextScale = clampScale(pinchStart.scale * pair.distance / pinchStart.distance)
  view.scale = nextScale
  view.x = pair.x - pinchStart.imageX * nextScale
  view.y = pair.y - pinchStart.imageY * nextScale
  stage.schedule(view)
}

const endGesture = () => {
  gesture = 'none'
  isGesturing.value = false
  commitView()
}

const finishDrag = (clientX: number, clientY: number) => {
  const dx = clientX - dragStart.pointerX
  const dy = clientY - dragStart.pointerY
  view.x = dragStart.x + dx
  view.y = dragStart.y + dy
  if (canSwipe && imageContainerRef.value && stageRef.value) {
    // Allow the entire zoomed page to pan past the side controls before paging.
    const width = panAreaRef.value?.clientWidth ?? imageContainerRef.value.clientWidth
    const panLimit = Math.max(0, (stageRef.value.offsetWidth * view.scale - width) / 2)
    const boundedX = Math.max(-panLimit, Math.min(panLimit, view.x))
    const overshoot = (view.x - boundedX) * Math.sign(dx)
    const target = currentIndex.value - Math.sign(dx)
    if (Math.abs(dx) >= swipeDistance && Math.abs(dx) > Math.abs(dy) && overshoot >= swipeDistance
      && target >= 0 && target < imageCount.value) {
      currentIndex.value = target
    }
    view.x = boundedX
  }
  endGesture()
}

// Touch events own multi-finger gestures. Capture mouse/pen drags through release outside the image.
const handlePointerDown = (e: PointerEvent) => {
  if (e.pointerType === 'touch' || e.button !== 0 || gesture !== 'none') return
  tap = { x: e.clientX, y: e.clientY, at: e.timeStamp, touch: false }
  capturedPointer = e.pointerId
  imageContainerRef.value?.setPointerCapture(e.pointerId)
  beginDrag(e.clientX, e.clientY)
}

const handlePointerMove = (e: PointerEvent) => {
  if (e.pointerId !== capturedPointer || gesture !== 'drag') return
  e.preventDefault()
  dragTo(e.clientX, e.clientY)
}

const handlePointerUp = (e: PointerEvent) => {
  if (e.pointerId !== capturedPointer) return
  capturedPointer = null
  if (gesture === 'drag') finishDrag(e.clientX, e.clientY)
}

const handleCaptureLost = (e: PointerEvent) => {
  if (e.pointerId !== capturedPointer) return
  capturedPointer = null
  endGesture()
}

const handleTouchStart = (e: TouchEvent) => {
  measureContainer()
  tap = e.touches.length === 1
    ? { x: e.touches[0].clientX, y: e.touches[0].clientY, at: e.timeStamp, touch: true }
    : null
  if (e.touches.length >= 2) beginPinch(e.touches)
  else if (e.touches.length === 1) beginDrag(e.touches[0].clientX, e.touches[0].clientY)
}

const handleTouchMove = (e: TouchEvent) => {
  e.preventDefault()
  if (gesture === 'pinch' && e.touches.length >= 2) pinchTo(e.touches)
  else if (gesture === 'drag' && e.touches.length === 1) dragTo(e.touches[0].clientX, e.touches[0].clientY)
}

// Lifting a finger hands the gesture over to the fingers still down instead of freezing the image.
const handleTouchEnd = (e: TouchEvent) => {
  if (tap?.touch && e.timeStamp - tap.at > longPressMs) tap = null
  if (gesture === 'none') return
  if (e.touches.length >= 2) beginPinch(e.touches)
  else if (e.touches.length === 1) beginDrag(e.touches[0].clientX, e.touches[0].clientY, false)
  else if (gesture === 'drag' && e.changedTouches.length) finishDrag(e.changedTouches[0].clientX, e.changedTouches[0].clientY)
  else endGesture()
}

const handleTouchCancel = () => {
  tap = null
  endGesture()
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
  --edge-x: max(16px, env(safe-area-inset-left), env(safe-area-inset-right));
  --edge-y: max(12px, env(safe-area-inset-top), env(safe-area-inset-bottom));
  --fit-width: calc(100vw - 2 * var(--edge-x));
  --control-space: 56px;
  --fit-height: calc(100dvh - 2 * (var(--edge-y) + var(--control-space)));
  --control: rgb(39 40 40 / 96%);
  --rim: inset 0 0 0 1px rgb(255 255 255 / 13%);
  position: fixed;
  inset: 0;
  z-index: 100;
  color: #faf9f6;
}

.preview-backdrop {
  position: absolute;
  inset: 0;
  background: #111212;
}

.preview-toolbar {
  position: absolute;
  inset: var(--edge-y) var(--edge-x) auto;
  display: flex;
  align-items: center;
  gap: 12px;
  z-index: 2;
}

.close-btn {
  --dialog-close-color: #faf9f6;
  --dialog-close-backdrop: radial-gradient(circle, var(--control) 70%, transparent 71%);
  margin-right: auto;
  border-radius: 50%;
  box-shadow: var(--rim);
}

.close-btn :deep(svg) { width: 20px; height: 20px; }

.toolbar-actions,
.preview-nav,
.original-action,
.original-label {
  display: flex;
  align-items: center;
  justify-content: center;
  color: inherit;
  background: var(--control);
  box-shadow: var(--rim);
  border-radius: 24px;
}

.original-action,
.original-label {
  border: 0;
  padding: 0 16px;
  height: 44px;
  font: inherit;
  font-size: 13px;
  white-space: nowrap;
}

.original-label {
  gap: 4px;
  color: #bce1cb;
  box-shadow: none;
}

.toolbar-btn,
.nav-btn {
  display: grid;
  place-items: center;
  width: 44px;
  height: 44px;
  padding: 0;
  border: 0;
  border-radius: 50%;
  background: transparent;
  color: inherit;
}

.toolbar-btn:last-child { position: relative; }
.toolbar-btn:last-child::before {
  content: '';
  position: absolute;
  left: 0;
  width: 1px;
  height: 16px;
  background: rgb(255 255 255 / 18%);
}

.image-preview-overlay button:enabled {
  cursor: pointer;
  transition: background-color .16s var(--ease-out-quart);
}

.image-preview-overlay button:focus-visible {
  outline: 2px solid currentColor;
  outline-offset: -4px;
}

.toolbar-btn:disabled { color: #858686; cursor: default; }
.original-action:disabled { color: #ccc; cursor: wait; }

@media (hover: hover) {
  .image-preview-overlay button:hover:enabled {
    background: #414242;
  }
}

.image-preview-overlay button:active:enabled { background: #505151; }

.zoom-level,
.nav-counter {
  font-size: 13px;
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
  /* Clicking the dark area around the picture closes the preview. */
  cursor: zoom-out;
}

.preview-image-wrapper {
  position: relative;
  display: flex;
  align-items: center;
  justify-content: center;
  width: 100%;
  max-height: var(--fit-height);
}

/* Gestures write `transform` here directly; the transition only animates discrete changes. */
.preview-stage {
  position: relative;
  display: flex;
  align-items: center;
  justify-content: center;
  transition: transform 0.3s var(--ease-out-quart);
  will-change: transform;
  cursor: default;
}

.preview-stage.is-zoomed {
  cursor: grab;
}

.preview-stage.is-gesturing {
  transition: none;
  cursor: grabbing;
}

.preview-image {
  max-width: var(--fit-width);
  max-height: var(--fit-height);
  object-fit: contain;
  user-select: none;
  -webkit-user-drag: none;
}

/* The blurred placeholder leaves the DOM once the full image shows, so its filter is never composited during gestures. */
.preview-image-thumb {
  position: absolute;
  inset: 0;
  margin: auto;
  filter: blur(8px) brightness(0.7);
}

.preview-thumb-leave-active {
  transition: opacity 0.4s var(--ease-out-quart);
}

.preview-thumb-leave-to {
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

.preview-image-highres.original-pending {
  position: absolute;
  pointer-events: none;
}

.preview-image-overlay {
  position: absolute;
  inset: 0;
  pointer-events: none;
}

.image-loading-indicator {
  position: absolute;
  inset: 0;
  display: flex;
  align-items: center;
  justify-content: center;
  pointer-events: none;
}

.original-loading::before {
  content: '';
  position: absolute;
  width: 48px;
  height: 48px;
  border-radius: 50%;
  background: rgb(0 0 0 / 65%);
}

.loading-spinner {
  position: relative;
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
  bottom: var(--edge-y);
  inset-inline: 0;
  margin: auto;
  width: fit-content;
  gap: 8px;
  z-index: 2;
  transition: opacity .14s ease-out;
}

.preview-nav.is-zoomed {
  background: rgb(0 0 0 / 57%);
  color: white;
  text-shadow: 0 1px 3px rgb(0 0 0 / 65%);
}

.preview-nav.is-zoomed .nav-counter { font-weight: 600; }

/* A brief tap should not flash the controls. A sustained press reveals the whole picture. */
.preview-nav.is-gesturing:not(:has(:focus-visible)) {
  opacity: 0;
  pointer-events: none;
  transition-delay: .08s;
}

.preview-hint {
  position: absolute;
  inset-inline: var(--edge-x);
  text-align: center;
  bottom: calc(var(--edge-y) + 12px);
  font-size: 12px;
  line-height: 20px;
  color: #a5aaa7;
  z-index: 2;
  pointer-events: none;
}

@media (min-width: 721px) {
  .preview-nav + .preview-hint { right: auto; }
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

@media (max-width: 720px) {
  .image-preview-overlay {
    --edge-x: max(10px, env(safe-area-inset-left), env(safe-area-inset-right));
  }
  .preview-toolbar { gap: 6px; }
  .preview-hint { bottom: var(--edge-y); }
  .original-action, .original-label { padding: 0 10px; font-size: 12px; }
}

@media (max-width: 720px) and (min-height: 641px) {
  .image-preview-overlay { --control-space: 80px; }
  .preview-nav { bottom: calc(var(--edge-y) + 24px); }
}

@media (max-width: 360px) {
  .toolbar-btn { width: 40px; }
  .zoom-level { min-width: 40px; font-size: 12px; }
  .original-label svg { display: none; }
  .original-action, .original-label { padding: 0 6px; }
}

@media (max-width: 720px) and (max-height: 640px) {
  .preview-hint { display: none; }
}

/* On short landscape screens keep the full height of the paper between the two rails. */
@media (orientation: landscape) and (min-width: 480px) and (min-height: 260px) and (max-height: 500px) {
  .image-preview-overlay {
    --fit-width: calc(100vw - 2 * (var(--edge-x) + 110px));
    --control-space: 0px;
  }
  .preview-image-wrapper { width: var(--fit-width); }
  .preview-toolbar { bottom: var(--edge-y); align-items: flex-start; pointer-events: none; }
  .preview-toolbar > * { pointer-events: auto; }
  .preview-tools { position: absolute; right: 0; bottom: 0; }
  .toolbar-actions, .preview-nav { flex-direction: column; }
  .zoom-level { min-width: 44px; }
  .toolbar-btn:last-child::before { top: 0; left: auto; width: 16px; height: 1px; }
  .preview-nav { left: var(--edge-x); right: auto; bottom: var(--edge-y); gap: 4px; }
  .nav-counter { min-width: 44px; }
  .original-action, .original-label { position: absolute; right: 0; bottom: 0; padding: 0 10px; }
  .preview-hint { display: none; }
}

@media (prefers-reduced-motion: reduce) {
  .image-preview-overlay.preview-enter-active,
  .image-preview-overlay.preview-leave-active,
  .image-preview-overlay * { transition: none; }
}
</style>
