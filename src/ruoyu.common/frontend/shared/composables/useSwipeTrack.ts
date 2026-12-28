import { computed, onScopeDispose, ref, shallowRef, watch, type Ref } from 'vue'
import { useFrameTransform } from './useFrameTransform'

/** One picture on the track: where it lies, and which picture of the gallery it shows. */
export interface TrackSlide {
  position: number
  index: number
}

/** How long a page takes to arrive; the components' `transition` on the track uses the same figure. */
export const slideMs = 320
/** Dragged at least this far, a page turns on release. */
const turnDistance = 64
/** A quick flick turns it sooner. */
const flickDistance = 12
const flickSpeed = 0.25
/** Slides further from the current one than this are out of view even in the middle of a move. */
const keptAround = 2

/** Follows the finger less and less, so a drag that leads nowhere is felt as an end rather than a freeze. */
export const resist = (distance: number, span: number) =>
  Math.sign(distance) * (1 - 1 / (Math.abs(distance) * 0.55 / Math.max(1, span) + 1)) * Math.max(1, span)

/** Speed of a pointer in CSS pixels per millisecond over its last moments; one that has stopped has none. */
export function createSpeedometer(windowMs = 90) {
  let samples: { x: number; y: number; at: number }[] = []
  return {
    reset() { samples = [] },
    add(x: number, y: number, at: number) {
      samples = [...samples.filter(sample => at - sample.at <= windowMs), { x, y, at }]
    },
    read(x: number, y: number, at: number) {
      const first = samples.find(sample => at - sample.at <= windowMs)
      const ms = first ? at - first.at : 0
      return first && ms > 0 ? { x: (x - first.x) / ms, y: (y - first.y) / ms } : { x: 0, y: 0 }
    },
  }
}

/**
 * A row of pictures that moves with the finger and glides to the next one.
 *
 * Slides lie side by side at whole positions and the track is shifted so the current one is in view. Every change of
 * `index`, whether from a swipe, a button, a key or the parent, moves the track one position in that direction, and the
 * slide left behind stays until the move ends. So the picture always leaves the way it is pushed, and a page never
 * changes in place. A finger that lands during a move takes the track over where it is.
 *
 * Gesture moves are written straight to the track (see `useFrameTransform`), never through a re-render.
 */
export function useSwipeTrack(index: Ref<number>, count: () => number, options: {
  gap: number
  /** Whether the pictures on either side are mounted while the track is at rest. */
  neighbours?: () => boolean
  settled?: () => void
}) {
  const trackRef = ref<HTMLElement | null>(null)
  const position = ref(0)
  const slides = shallowRef<TrackSlide[]>([])
  const current = computed(() => keyOf({ position: position.value, index: index.value }))
  const track = useFrameTransform(trackRef, ({ x }) =>
    `translate3d(calc(${-position.value} * (100% + ${options.gap}px) + ${x}px), 0, 0)`)

  let timer: ReturnType<typeof setTimeout> | undefined
  /** Direction asked for by a swipe or a button; other changes go by whether the number rises or falls. */
  let direction = 0
  let grabbed = 0
  let dragged = 0

  const width = () => trackRef.value?.clientWidth ?? 0
  const apply = (x: number) => track.apply({ x, y: 0, scale: 1 })
  const beside = (step: number): TrackSlide | null => {
    const target = index.value + step
    return target >= 0 && target < count() ? { position: position.value + step, index: target } : null
  }
  const atRest = () => {
    const sides = options.neighbours?.() === false ? [] : [beside(-1), beside(1)]
    return [{ position: position.value, index: index.value }, ...sides.filter(slide => slide !== null)]
  }
  const show = (list: TrackSlide[]) => { slides.value = list.sort((a, b) => a.position - b.position) }

  /** Drops what has left the view and lays out the neighbours, without moving anything. */
  const place = () => {
    clearTimeout(timer)
    timer = undefined
    show(atRest())
    options.settled?.()
  }
  const settleLater = () => {
    clearTimeout(timer)
    timer = setTimeout(place, slideMs + 40)
  }

  watch(index, (to, from) => {
    const step = direction || Math.sign(to - from)
    direction = 0
    position.value += step
    const kept = new Map([{ position: position.value, index: to }].map(slide => [slide.position, slide]))
    for (const slide of [...slides.value, ...atRest()]) {
      if (!kept.has(slide.position) && slide.index < count() && Math.abs(slide.position - position.value) <= keptAround) kept.set(slide.position, slide)
    }
    show([...kept.values()])
    apply(0)
    settleLater()
  }, { flush: 'sync' })

  watch(count, total => {
    if (total > 0 && index.value >= total) index.value = total - 1
    else place()
  })

  /** Where the track is on screen, relative to where it is heading. */
  const underway = () => {
    if (timer === undefined || !trackRef.value) return 0
    const x = new DOMMatrixReadOnly(getComputedStyle(trackRef.value).transform).m41
    return x + position.value * (width() + options.gap)
  }

  /** A finger or button goes down: the track stops where it is and follows from there. Returns how far it still had to go. */
  const begin = () => {
    grabbed = underway()
    dragged = 0
    if (trackRef.value) trackRef.value.style.transition = 'none'
    if (!grabbed) return 0
    clearTimeout(timer)
    apply(grabbed)
    return Math.abs(grabbed)
  }

  const drag = (dx: number) => {
    dragged = dx
    const x = grabbed + dx
    // Nothing lies that way: only the part past where the track already was is held back.
    const free = Math.sign(grabbed) === Math.sign(x) ? grabbed : 0
    const blocked = x !== 0 && !beside(-Math.sign(x)) && Math.abs(x) > Math.abs(free)
    track.schedule({ x: blocked ? free + resist(x - free, width()) : x, y: 0, scale: 1 })
  }

  /** Lets go. Turns a page when it was dragged or flicked far enough and there is one, and says whether it did. */
  const release = (speed = 0, mayTurn = true) => {
    if (trackRef.value) trackRef.value.style.transition = ''
    const ahead = speed * Math.sign(dragged)
    const flicked = Math.abs(dragged) >= flickDistance && ahead >= flickSpeed
    // Far enough counts only while it is not on its way back.
    const held = Math.abs(dragged) >= turnDistance && ahead > -0.1
    const step = mayTurn && (flicked || held) ? -Math.sign(dragged) : 0
    const target = step ? beside(step) : null
    grabbed = 0
    dragged = 0
    apply(0)
    settleLater()
    if (!target) return false
    direction = step
    index.value = target.index
    return true
  }

  /** One page on or back, from the last to the first and the other way round. */
  const turn = (step: 1 | -1) => {
    const total = count()
    if (total <= 1) return
    direction = step
    index.value = (index.value + step + total) % total
  }

  const slideStyle = (slide: TrackSlide) => ({ left: `calc(${slide.position} * (100% + ${options.gap}px))` })

  onScopeDispose(() => clearTimeout(timer))
  show(atRest())

  return { trackRef, slides, current, place, begin, drag, release, turn, slideStyle }
}

/**
 * The same track inside the page, moved by a sideways finger on its frame. A vertical one keeps scrolling the page, and the
 * mouse is left to the controls. The pictures on either side are mounted, and so fetched, once somebody touches the frame.
 */
export function useSwipeFrame(index: Ref<number>, count: () => number, options: {
  gap: number
  /** The frame was touched for the first time. */
  approach?: () => void
}) {
  const armed = ref(false)
  const { place, begin, drag, release, ...track } = useSwipeTrack(index, count, { gap: options.gap, neighbours: () => armed.value })
  const speedometer = createSpeedometer()
  const swipeSlop = 6
  // A click that follows a swipe never acts on the viewer; the guard only covers the gesture that produced it.
  const swipeGuardMs = 300
  const swiped = ref(false)
  let swipe: { id: number; x: number; y: number; moving: boolean } | null = null
  let swipeGuard: ReturnType<typeof setTimeout> | undefined
  function swipeStart(e: PointerEvent) {
    swiped.value = false
    if (count() < 2 || !e.isPrimary || e.pointerType === 'mouse') return swipeCancel()
    if (!armed.value) {
      armed.value = true
      place()
      options.approach?.()
    }
    swipe = { id: e.pointerId, x: e.clientX, y: e.clientY, moving: false }
    speedometer.reset()
    speedometer.add(e.clientX, e.clientY, e.timeStamp)
  }
  function swipeMove(e: PointerEvent) {
    if (!swipe || e.pointerId !== swipe.id) return
    const dx = e.clientX - swipe.x
    const dy = e.clientY - swipe.y
    speedometer.add(e.clientX, e.clientY, e.timeStamp)
    if (!swipe.moving) {
      if (Math.hypot(dx, dy) < swipeSlop) return
      if (Math.abs(dx) <= Math.abs(dy)) { swipe = null; return }
      swipe.moving = true
      // The photo under the finger may be replaced on the way; the frame stays.
      if (e.type === 'pointermove') (e.currentTarget as HTMLElement).setPointerCapture?.(e.pointerId)
      begin()
    }
    drag(dx)
  }
  function swipeEnd(e: PointerEvent) {
    if (!swipe || e.pointerId !== swipe.id) return
    swipeMove(e)
    const moving = swipe?.moving
    swipe = null
    if (!moving) return
    release(speedometer.read(e.clientX, e.clientY, e.timeStamp).x)
    swiped.value = true
    clearTimeout(swipeGuard)
    swipeGuard = setTimeout(() => { swiped.value = false }, swipeGuardMs)
  }
  function swipeCancel() {
    if (swipe?.moving) release(0, false)
    swipe = null
  }
  function swallowSwipeClick(e: MouseEvent) {
    if (!swiped.value) return
    swiped.value = false
    clearTimeout(swipeGuard)
    e.stopPropagation()
  }
  onScopeDispose(() => clearTimeout(swipeGuard))

  return { ...track, swipeStart, swipeMove, swipeEnd, swipeCancel, swallowSwipeClick }
}

export const keyOf = (slide: TrackSlide) => `${slide.position}:${slide.index}`
