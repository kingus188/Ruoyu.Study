<template>
  <Teleport to="body" :disabled="inline">
    <Transition name="preview">
      <div v-if="visible" ref="overlayRef" class="image-preview-overlay" :role="inline ? undefined : 'dialog'" :aria-modal="inline ? undefined : true"
        :aria-label="inline ? undefined : '图片预览'" :tabindex="inline ? undefined : -1"
        @touchstart="handleTouchStart" @touchmove="handleTouchMove" @touchend="handleTouchEnd" @touchcancel="handleTouchCancel">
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
            :aria-disabled="originalState === 'loading' || undefined" @click.stop="openOriginal">
            {{ originalState === 'loading' ? '正在加载原图' : originalState === 'error' ? '重试查看原图' : '查看原图' }}
          </button>
          <div v-if="$slots.tools" class="preview-tools"><slot name="tools" /></div>
          <div class="toolbar-actions" role="group" aria-label="图片缩放">
            <button type="button" class="toolbar-btn" aria-label="缩小" :aria-disabled="scale <= minScale || undefined" @click.stop="zoomOut">
              <svg width="18" height="18" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2">
                <circle cx="11" cy="11" r="8"/>
                <line x1="21" y1="21" x2="16.65" y2="16.65"/>
                <line x1="8" y1="11" x2="14" y2="11"/>
              </svg>
            </button>
            <span ref="zoomLevelRef" class="zoom-level">{{ Math.round(scale * 100) }}%</span>
            <button type="button" class="toolbar-btn" aria-label="放大" :aria-disabled="scale >= maxScale || undefined" @click.stop="zoomIn">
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
        >
          <!-- The room a picture is fitted into, clear of the controls. Only measured. -->
          <div ref="panAreaRef" class="preview-pan-area" />
          <div class="preview-pages">
            <div ref="trackRef" class="preview-track">
              <ImagePreviewSlide
                v-for="slide in slides"
                :key="keyOf(slide)"
                :ref="el => holdSlide(keyOf(slide), el)"
                :style="slideStyle(slide)"
                :index="slide.index"
                :current="keyOf(slide) === currentKey"
                :preload="currentReady"
                :image-url="imageUrls[slide.index] || ''"
                :thumbnail-url="thumbnailUrls[slide.index] || ''"
                :load="loadImage"
                :scale="keyOf(slide) === currentKey ? scale : 1"
                :gesturing="isGesturing && keyOf(slide) === currentKey"
                :original-src="slide.index === originalIndex ? originalSrc : ''"
                :original-state="slide.index === originalIndex ? originalPhase : 'preview'"
                @settled="currentReady = true"
                @original="arrived => arrived ? originalPhase = 'shown' : originalFailed()"
              >
                <template v-if="$slots.overlay" #default>
                  <slot name="overlay" :index="slide.index" :scale="keyOf(slide) === currentKey ? scale : 1" />
                </template>
              </ImagePreviewSlide>
            </div>
          </div>
        </div>

        <div v-if="imageCount > 1" class="preview-nav"
          :class="{ 'is-zoomed': scale > 1, 'is-gesturing': isGesturing && !isPaging }">
          <button type="button" class="nav-btn" aria-label="上一张" :aria-disabled="currentIndex === 0 || undefined" @click.stop="prevImage">
            <svg width="20" height="20" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2">
              <polyline points="15 18 9 12 15 6"/>
            </svg>
          </button>
          <span class="nav-counter" aria-live="polite">{{ currentIndex + 1 }} / {{ imageCount }}</span>
          <button type="button" class="nav-btn" aria-label="下一张" :aria-disabled="currentIndex >= imageCount - 1 || undefined" @click.stop="nextImage">
            <svg width="20" height="20" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2">
              <polyline points="9 18 15 12 9 6"/>
            </svg>
          </button>
        </div>

        <div v-if="scale <= 1 && !isPinching" class="preview-hint">
          <span v-if="isMobile">{{ imageCount > 1 ? '左右滑动翻页 · ' : '' }}双指或双击缩放 · 轻点空白处关闭</span>
          <span v-else>{{ imageCount > 1 ? '拖动或按 ← → 翻页 · ' : '' }}滚轮缩放 · 点击空白处关闭</span>
        </div>
      </div>
    </Transition>
  </Teleport>
</template>

<script setup lang="ts">
import CloseButton from '../common/CloseButton.vue'
import ImagePreviewSlide from './ImagePreviewSlide.vue'
import { ref, computed, nextTick, shallowReactive, toRef, watch, onBeforeUnmount } from 'vue'
import { useModalManager } from '@/composables/useModalManager'
import { useFrameTransform, wheelZoomFactor, type ViewTransform } from '@shared/composables/useFrameTransform'
import { createSpeedometer, keyOf, resist, slideMs, useSwipeTrack } from '@shared/composables/useSwipeTrack'
import { useBackClose } from '@shared/composables/useBackClose'
import { retryFailedImages } from '@shared/utils/imageState'

const props = withDefaults(defineProps<{
  inline?: boolean
  visible?: boolean
  imageUrls?: string[]
  thumbnailUrls?: string[]
  originalUrls?: string[]
  /** Reads a picture on demand into `imageUrls`; one that stays empty after this has failed. `again`: replace what is there, it cannot be shown. */
  loadImage?: (index: number, again?: boolean) => Promise<void>
  loadOriginal?: (index: number) => Promise<void>
  initialIndex?: number
  /** The control that stands for a picture in the page: closing goes there, so the page is where the viewer was. */
  returnTo?: (index: number) => HTMLElement | null | undefined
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

const toolbarRef = ref<HTMLElement | null>(null)
const currentIndex = ref(props.initialIndex)
const imageCount = computed(() => props.imageUrls.length)

// Taking out a picture brings the next one into the same place, which on its own looks as if nothing happened.
// (When the last one goes, the row moves back a page by itself.)
watch(imageCount, (count, before) => {
  if (!props.visible || count >= before || currentIndex.value >= count) return
  if (window.matchMedia?.('(prefers-reduced-motion: reduce)').matches) return
  trackRef.value?.parentElement?.animate?.([{ transform: 'translateX(96px)', opacity: 0 }, {}], { duration: 260, easing: 'cubic-bezier(.25, 1, .5, 1)' })
})

/** The picture in view has loaded or failed, so the ones beside it may. */
const currentReady = ref(false)
const { trackRef, slides, current: currentKey, slideStyle, ...track } = useSwipeTrack(currentIndex, () => imageCount.value, {
  gap: 24,
  settled: () => settleSlides(),
})
const stages = shallowReactive(new Map<string, HTMLElement>())
const holdSlide = (key: string, slide: unknown) => {
  const element = (slide as { stage?: HTMLElement | null } | null)?.stage
  if (!element) stages.delete(key)
  else if (stages.get(key) !== element) stages.set(key, element)
}
const stageRef = computed(() => stages.get(currentKey.value) ?? null)

// The original belongs to one picture and goes when that has left the view.
const originalIndex = ref(-1)
const originalPhase = ref<'preview' | 'loading' | 'shown' | 'error'>('preview')
const originalSrc = ref('')
const originalState = computed(() => currentIndex.value === originalIndex.value ? originalPhase.value : 'preview')
let selection = 0
async function openOriginal() {
  if (originalState.value === 'loading') return
  const requested = ++selection
  const index = originalIndex.value = currentIndex.value
  originalSrc.value = ''
  originalPhase.value = 'loading'
  try {
    await props.loadOriginal?.(index)
    if (requested !== selection || !props.visible) return
    originalSrc.value = props.originalUrls?.[index] || ''
    if (!originalSrc.value) originalFailed()
  } catch {
    if (requested === selection) originalFailed()
  }
}
// 查看原图 goes once the original is there; the keyboard stays in the viewer.
watch(originalState, async state => {
  if (state !== 'shown' || !overlayRef.value?.querySelector('.original-action:focus')) return
  await nextTick()
  const root = overlayRef.value
  ;(root?.hasAttribute('tabindex') ? root : root?.querySelector('button'))?.focus({ preventScroll: true })
})
function originalFailed() {
  originalSrc.value = ''
  originalPhase.value = 'error'
}
function resetOriginal() {
  ++selection
  originalIndex.value = -1
  originalSrc.value = ''
  originalPhase.value = 'preview'
}

/** A picture that has left the view goes back to its fitted size, out of sight. An original still on its way may arrive. */
function settleSlides() {
  if (originalIndex.value !== currentIndex.value && originalPhase.value !== 'loading') resetOriginal()
  for (const [key, element] of stages) if (key !== currentKey.value) element.style.transform = ''
}

/** The fitted size: anything smaller only adds dark around the picture. */
const minScale = 1
/** A long, narrow picture fits as a thin strip; it can still be read at the full width of the view, or 800px of it. */
const fillScale = ref(1)
const maxScale = computed(() => Math.max(5, Math.ceil(fillScale.value) * 2))
/** A pinch may go a little under the fitted size, and springs back to it. */
const pinchFloor = 0.7
const zoomStep = 0.25
const doubleTapScale = 2.5
/** A drag has a direction once it has gone this far. */
const axisSlop = 6
/** How far a zoomed picture that is let go in motion glides on, as time at that speed. */
const glideMs = 120

// Live pan/zoom. Gestures change it on every move and draw it straight onto the stage once per frame;
// the reactive `scale` (toolbar state, overlay sharpness) and the pan reset follow when the gesture ends.
const view: ViewTransform = { x: 0, y: 0, scale: 1 }
const scale = ref(1)
const isGesturing = ref(false)
const isPinching = ref(false)
/** The row is moving with the finger, so the page number is worth seeing. */
const isPaging = ref(false)
const zoomLevelRef = ref<HTMLElement | null>(null)
/** Two fingers change the figure as they go, without a re-render. */
const showZoom = () => {
  const text = `${Math.round(view.scale * 100)}%`
  if (zoomLevelRef.value && zoomLevelRef.value.textContent !== text) zoomLevelRef.value.textContent = text
}
const stage = useFrameTransform(stageRef)

type Point = { x: number; y: number }
let gesture: 'none' | 'drag' | 'pinch' = 'none'
let capturedPointer: number | null = null
/** Fixed by the first few pixels of a drag. Only one that sets off sideways turns pages. */
let axis: 'none' | 'x' | 'y' = 'none'
let mayPage = false
/** How far the zoomed picture can be panned each way before its edge is in view. */
let panLimit: Point = { x: 0, y: 0 }
/** Size of the unzoomed picture when it was last measured. */
let fitted: Point = { x: 0, y: 0 }
let containerCenter: Point = { x: 0, y: 0 }
let dragStart = { pointerX: 0, pointerY: 0, x: 0, y: 0 }
const speedometer = createSpeedometer()
/** Until then the stage may still be moving to where it was last sent. */
let settlingUntil = 0
let pinchStart = { distance: 1, imageX: 0, imageY: 0, scale: 1 }

// Tap outside the picture to close. Only a deliberate tap counts: one finger or the primary mouse
// button, released within `tapSlop` of where it went down, and for touch within `longPressMs`.
// Any drag, pan, swipe or a second finger (pinch) cancels it for the rest of that touch sequence,
// so a pinch whose last finger lifts over the dark area never closes the preview.
const tapSlop = 10
const longPressMs = 500
/** A crop can be a narrow strip; a finger that just misses it did not mean to leave. */
const imageHitMargin = 28
/** A tap while the row still has this far to go only stops it. */
const movingRow = 24
let tap: { x: number; y: number; at: number; touch: boolean } | null = null

// A second tap on the picture soon after the first, close to it, zooms in there or back out.
const doubleTapMs = 300
const doubleTapSlop = 30
let lastTap: { x: number; y: number; at: number } | null = null

const isMobile = ref(false)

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
const handleKey = (e: KeyboardEvent) => {
  if (!props.visible) return
  const act = keyActions[e.key]
  // Up and down have nothing to do at the fitted size.
  if (act && (view.scale > 1 || !/Up|Down/.test(e.key))) { runKey(e, act); return }
  // Inside a parent's <dialog> that dialog handles these.
  if (props.inline) return
  if (e.key === 'Tab') { trapTab(e); return }
  if (e.key !== 'Escape' || openNote()) return
  e.preventDefault()
  e.stopImmediatePropagation()
  close()
}
/** A dialog the parent opened from the toolbar, on top of the picture. */
const openNote = () => toolbarRef.value?.querySelector<HTMLDialogElement>('dialog[open]')
const keyActions: Record<string, () => void> = {
  ArrowLeft: () => { if (!pan(1, 0)) track.turn(-1) },
  ArrowRight: () => { if (!pan(-1, 0)) track.turn(1) },
  ArrowUp: () => { pan(0, 1) },
  ArrowDown: () => { pan(0, -1) },
  Home: () => { currentIndex.value = 0 },
  End: () => { currentIndex.value = Math.max(0, imageCount.value - 1) },
  '+': () => zoomIn(),
  '=': () => zoomIn(),
  '-': () => zoomOut(),
  '0': () => resetTransform(),
}
const runKey = (e: KeyboardEvent, act: () => void) => {
  if (e.altKey || e.ctrlKey || e.metaKey || (e.shiftKey && e.key !== '+') || openNote()) return
  if (!props.inline && document.querySelector('dialog:modal')) return
  if (e.target instanceof HTMLElement && e.target.closest('input, textarea, select, [contenteditable]')) return
  e.preventDefault()
  e.stopImmediatePropagation()
  if (gesture === 'none') act()
}
useBackClose(toRef(props, 'visible'), () => {
  const note = openNote()
  if (note) note.close()
  else close()
})
// The picture covers the page, so the keyboard stays with it and goes back to the control that opened it.
const overlayRef = ref<HTMLElement | null>(null)
const trapTab = (e: KeyboardEvent) => {
  const root = overlayRef.value
  if (!root || document.querySelector('dialog:modal')) return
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
  retryFailedImages()
  const own = props.returnTo?.(currentIndex.value)
  const back = own ?? opener
  opener = null
  if (!back?.isConnected) return
  back.focus({ preventScroll: true })
  if (own) own.scrollIntoView({ block: 'nearest' })
}
let listening = false
const listenForKeys = (on: boolean) => {
  if (on === listening) return
  listening = on
  if (on) {
    window.addEventListener('keydown', handleKey, true)
    window.addEventListener('resize', handleResize)
  } else {
    window.removeEventListener('keydown', handleKey, true)
    window.removeEventListener('resize', handleResize)
  }
}
/** A phone that is turned keeps the part of the picture being looked at in the middle. */
const handleResize = () => {
  checkMobile()
  const picture = stageRef.value
  if (!picture || view.scale <= 1) return
  view.x *= fitted.x ? picture.offsetWidth / fitted.x : 1
  view.y *= fitted.y ? picture.offsetHeight / fitted.y : 1
  endGesture()
}

watch(() => props.visible, (val) => {
  resetOriginal()
  if (val) {
    currentIndex.value = Math.max(0, Math.min(props.initialIndex, imageCount.value - 1))
    currentReady.value = false
    resetTransform()
    // The picture asked for is there from the start; nothing slides in.
    track.place()
    checkMobile()
  }
  lockScroll(val)
  listenForKeys(val)
  void holdFocus(val)
})

// 打开状态下被卸载时归还滚动锁
onBeforeUnmount(() => {
  lockScroll(false)
  listenForKeys(false)
})

watch(() => props.initialIndex, (val) => {
  currentIndex.value = val
})

// The next picture starts at its fitted size; the one on its way out keeps its zoom until it is out of view.
watch(currentIndex, (val) => {
  currentReady.value = false
  lastTap = null
  resetTransform()
  emit('update:index', val)
})

// A picture that was replaced, or took the place of one that was removed, is a new one to look at.
watch([currentIndex, () => props.imageUrls[currentIndex.value]], ([index, url], [indexBefore, urlBefore]) => {
  if (index === indexBefore && url && urlBefore && view.scale !== 1) resetTransform()
})

const checkMobile = () => {
  // By what it is pointed at with, not by name: an iPad calls itself a Mac.
  isMobile.value = !!window.matchMedia?.('(pointer: coarse)').matches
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
  if (!isOnImage(e.clientX, e.clientY)) return close()
  const previous = lastTap
  lastTap = { x: e.clientX, y: e.clientY, at: e.timeStamp }
  if (!previous || e.timeStamp - previous.at > doubleTapMs
    || Math.hypot(e.clientX - previous.x, e.clientY - previous.y) > doubleTapSlop) return
  lastTap = null
  if (view.scale > 1) return resetTransform()
  measureContainer()
  measurePan()
  zoomAround(Math.max(doubleTapScale, fillScale.value), e.clientX - containerCenter.x, e.clientY - containerCenter.y)
}

const clampScale = (value: number) => {
  measurePan()
  return Math.min(maxScale.value, Math.max(minScale, value))
}

const measurePan = () => {
  const picture = stageRef.value
  const area = panAreaRef.value
  if (picture) fitted = { x: picture.offsetWidth, y: picture.offsetHeight }
  fillScale.value = picture?.offsetWidth && area ? Math.min(area.clientWidth, 800) / picture.offsetWidth : 1
  panLimit = picture && area && view.scale > 1
    ? { x: Math.max(0, (picture.offsetWidth * view.scale - area.clientWidth) / 2),
        y: Math.max(0, (picture.offsetHeight * view.scale - area.clientHeight) / 2) }
    : { x: 0, y: 0 }
}
const within = (value: number, limit: number) => Math.max(-limit, Math.min(limit, value))

/** The arrow keys look around an enlarged picture; false once its edge on that side is in view. */
const pan = (x: number, y: number) => {
  measurePan()
  const area = panAreaRef.value
  if (!area || view.scale <= 1) return false
  const to = { x: within(view.x + x * area.clientWidth / 3, panLimit.x), y: within(view.y + y * area.clientHeight / 3, panLimit.y) }
  if (Math.hypot(to.x - view.x, to.y - view.y) < 1) return false
  Object.assign(view, to)
  commitView()
  return true
}

/** Settles the view: the picture comes back to where it fills the room, and the transform is written at once (animated). */
const commitView = () => {
  measurePan()
  view.x = within(view.x, panLimit.x)
  view.y = within(view.y, panLimit.y)
  scale.value = view.scale
  showZoom()
  settlingUntil = performance.now() + slideMs
  stage.apply(view)
}

const stopGesture = () => {
  gesture = 'none'
  isGesturing.value = false
  isPinching.value = false
  isPaging.value = false
}

const resetTransform = () => {
  stopGesture()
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

/** A press on a picture that is still gliding stops it where it is. */
const catchStage = () => {
  if (performance.now() >= settlingUntil || !stageRef.value) return
  const now = new DOMMatrixReadOnly(getComputedStyle(stageRef.value).transform)
  view.x = now.m41
  view.y = now.m42
  view.scale = now.a
  stage.apply(view)
}

const beginDrag = (e: { clientX: number; clientY: number }, at: number, allowPaging = true) => {
  if (gesture === 'none') catchStage()
  isGesturing.value = true
  gesture = 'drag'
  axis = 'none'
  mayPage = allowPaging
  measurePan()
  if (allowPaging && track.begin() > movingRow) tap = null
  speedometer.reset()
  speedometer.add(e.clientX, e.clientY, at)
  dragStart = { pointerX: e.clientX, pointerY: e.clientY, x: view.x, y: view.y }
}

/** How far a drag has gone past where the picture itself can follow; sideways, that part moves the row of pictures. */
let overshoot = 0
const dragTo = (pointerX: number, pointerY: number, at: number) => {
  if (tap && Math.hypot(pointerX - tap.x, pointerY - tap.y) > tapSlop) tap = null
  const dx = pointerX - dragStart.pointerX
  const dy = pointerY - dragStart.pointerY
  speedometer.add(pointerX, pointerY, at)
  if (axis === 'none') {
    if (Math.hypot(dx, dy) < axisSlop) return
    axis = Math.abs(dx) > Math.abs(dy) ? 'x' : 'y'
    overshoot = 0
  }
  const x = dragStart.x + dx
  const y = dragStart.y + dy
  view.x = within(x, panLimit.x)
  view.y = within(y, panLimit.y)
  // At the fitted size a sideways drag leaves the height alone.
  // Up and down leads nowhere there, and hardly gives, so that it does not feel like a way out.
  if (view.scale > 1 || axis === 'y') view.y += resist(y - view.y, panAreaRef.value?.clientHeight ?? 1) * (view.scale > 1 ? 1 : 0.3)
  if (mayPage && axis === 'x') {
    // An enlarged picture that was dragged as far as it goes stops there. The next drag, from its edge, turns the page.
    const fromEdge = panLimit.x < 1 || (Math.abs(dragStart.x) >= panLimit.x - 1 && dragStart.x * (x - view.x) >= 0)
    overshoot = fromEdge ? x - view.x : 0
    if (overshoot && view.scale > 1) isPaging.value = true
    track.drag(overshoot)
  }
  if (view.scale > 1 && !overshoot) view.x += resist(x - view.x, panAreaRef.value?.clientWidth ?? 1)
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
  if (gesture === 'drag') track.release(0, false)
  else if (gesture === 'none') catchStage()
  measurePan()
  const pair = touchPair(touches)
  gesture = 'pinch'
  pinchStart = {
    distance: pair.distance,
    imageX: (pair.x - view.x) / view.scale,
    imageY: (pair.y - view.y) / view.scale,
    scale: view.scale,
  }
  isGesturing.value = true
  isPinching.value = true
}

// The image point first under the fingers' midpoint stays under it, so two fingers zoom and pan together.
const pinchTo = (touches: TouchList) => {
  const pair = touchPair(touches)
  const nextScale = Math.min(maxScale.value, Math.max(Math.min(pinchFloor, pinchStart.scale), pinchStart.scale * pair.distance / pinchStart.distance))
  view.scale = nextScale
  view.x = pair.x - pinchStart.imageX * nextScale
  view.y = pair.y - pinchStart.imageY * nextScale
  stage.schedule(view)
  showZoom()
}

const endGesture = () => {
  if (gesture === 'drag' && mayPage) track.release(0, false)
  if (isPinching.value && view.scale < 1) return resetTransform()
  stopGesture()
  commitView()
}

const finishDrag = (clientX: number, clientY: number, at: number) => {
  dragTo(clientX, clientY, at)
  if (axis === 'none') return endGesture()
  const speed = speedometer.read(clientX, clientY, at)
  if (mayPage && axis === 'x') {
    mayPage = false
    if (track.release(speed.x)) return stopGesture()
  }
  if (view.scale > 1) {
    view.x += speed.x * glideMs
    view.y += speed.y * glideMs
  }
  endGesture()
}

// Touch events own multi-finger gestures. Capture mouse/pen drags through release outside the image.
const handlePointerDown = (e: PointerEvent) => {
  if (e.pointerType === 'touch' || e.button !== 0 || gesture !== 'none') return
  tap = { x: e.clientX, y: e.clientY, at: e.timeStamp, touch: false }
  capturedPointer = e.pointerId
  imageContainerRef.value?.setPointerCapture(e.pointerId)
  measureContainer()
  beginDrag(e, e.timeStamp)
}

const handlePointerMove = (e: PointerEvent) => {
  if (e.pointerId !== capturedPointer || gesture !== 'drag') return
  e.preventDefault()
  dragTo(e.clientX, e.clientY, e.timeStamp)
}

const handlePointerUp = (e: PointerEvent) => {
  if (e.pointerId !== capturedPointer) return
  capturedPointer = null
  if (gesture === 'drag') finishDrag(e.clientX, e.clientY, e.timeStamp)
}

const handleCaptureLost = (e: PointerEvent) => {
  if (e.pointerId !== capturedPointer) return
  capturedPointer = null
  endGesture()
}

// The controls lie where a thumb swipes, so a drag that sets off from one of them moves the pictures too.
// A press that stays put is left to the button. A dialog opened from the toolbar keeps its own touches.
let controlPress: { clientX: number; clientY: number } | null = null
const inNote = (e: TouchEvent) => !!openNote()?.contains(e.target as Node)

const handleTouchStart = (e: TouchEvent) => {
  if (inNote(e)) return
  controlPress = null
  if (e.touches.length === 1 && (e.target as Element | null)?.closest?.('.preview-toolbar, .preview-nav')) {
    tap = null
    controlPress = { clientX: e.touches[0].clientX, clientY: e.touches[0].clientY }
    return
  }
  measureContainer()
  tap = e.touches.length === 1
    ? { x: e.touches[0].clientX, y: e.touches[0].clientY, at: e.timeStamp, touch: true }
    : null
  if (e.touches.length >= 2) beginPinch(e.touches)
  else if (e.touches.length === 1) beginDrag(e.touches[0], e.timeStamp)
}

const handleTouchMove = (e: TouchEvent) => {
  if (inNote(e)) return
  if (controlPress && e.touches.length === 1) {
    if (Math.hypot(e.touches[0].clientX - controlPress.clientX, e.touches[0].clientY - controlPress.clientY) < axisSlop) return
    measureContainer()
    beginDrag(controlPress, e.timeStamp)
    controlPress = null
  }
  e.preventDefault()
  if (gesture === 'pinch' && e.touches.length >= 2) pinchTo(e.touches)
  else if (gesture === 'drag' && e.touches.length === 1) dragTo(e.touches[0].clientX, e.touches[0].clientY, e.timeStamp)
}

// Lifting a finger hands the gesture over to the fingers still down instead of freezing the image.
const handleTouchEnd = (e: TouchEvent) => {
  controlPress = null
  if (tap?.touch && e.timeStamp - tap.at > longPressMs) tap = null
  if (gesture === 'none') return
  if (e.touches.length >= 2) beginPinch(e.touches)
  else if (e.touches.length === 1) beginDrag(e.touches[0], e.timeStamp, false)
  else if (gesture === 'drag' && e.changedTouches.length) finishDrag(e.changedTouches[0].clientX, e.changedTouches[0].clientY, e.timeStamp)
  else endGesture()
}

const handleTouchCancel = () => {
  controlPress = null
  tap = null
  endGesture()
}

const prevImage = () => track.turn(-1)
const nextImage = () => track.turn(1)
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

.toolbar-btn[aria-disabled], .nav-btn[aria-disabled] { color: #858686; cursor: default; }
.original-action[aria-disabled] { color: #ccc; cursor: wait; }

@media (hover: hover) {
  .image-preview-overlay button:hover:enabled:not([aria-disabled]) {
    background: #414242;
  }
}

.image-preview-overlay button:active:enabled:not([aria-disabled]) { background: #505151; }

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
  display: grid;
  place-items: center;
  overflow: hidden;
  z-index: 1;
  touch-action: none;
  /* Clicking the dark area around the picture closes the preview. */
  cursor: zoom-out;
}

.preview-pan-area {
  width: 100%;
  height: var(--fit-height);
  visibility: hidden;
  pointer-events: none;
}

.preview-pages,
.preview-track {
  position: absolute;
  inset: 0;
}

/* Moves with the finger, then arrives in `slideMs`. */
.preview-track {
  transition: transform 0.32s var(--ease-out-quart);
  will-change: transform;
}

.toolbar-actions, .original-action, .preview-nav { touch-action: none; }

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

/* On a zoomed picture a brief tap does not flash the controls, and a sustained press reveals the whole picture.
   While paging they stay, so the number can be seen to change. */
.preview-nav.is-zoomed.is-gesturing:not(:has(:focus-visible)) {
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

.preview-enter-from .preview-pages,
.preview-leave-to .preview-pages {
  opacity: 0;
  transform: scale(0.85);
}

.preview-enter-from :is(.preview-toolbar, .preview-nav, .preview-hint) {
  opacity: 0;
  transform: translateY(-10px);
}
.preview-leave-to :is(.preview-toolbar, .preview-nav, .preview-hint) { opacity: 0; }

.preview-enter-active .preview-backdrop,
.preview-leave-active .preview-backdrop {
  transition: opacity 0.35s var(--ease-out-quart);
}

.preview-enter-active .preview-pages,
.preview-leave-active .preview-pages {
  transition: all 0.35s var(--ease-out-quart);
}

.preview-enter-active :is(.preview-toolbar, .preview-nav, .preview-hint) {
  transition: all 0.3s var(--ease-out-quart) 0.1s;
}
/* Gone before the page shows through, so they never lie on its own controls. */
.preview-leave-active :is(.preview-toolbar, .preview-nav, .preview-hint) { transition: opacity 0.1s linear; }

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
  .preview-pan-area { width: var(--fit-width); }
  .preview-toolbar { bottom: var(--edge-y); align-items: flex-start; pointer-events: none; }
  .preview-toolbar > * { pointer-events: auto; }
  .preview-tools { position: absolute; right: 0; bottom: 0; }
  .toolbar-actions, .preview-nav { flex-direction: column; }
  .zoom-level { min-width: 44px; font-size: 12px; }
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
