<template>
  <section id="walkthrough" ref="root" class="walkthrough" aria-label="操作演示" @keydown.left.exact.prevent="move(-1)" @keydown.right.exact.prevent="move(1)">
    <div class="stage">
      <div class="phone">
        <!-- Swiping, the buttons and the highlighted spot all scroll the same strip of screens. -->
        <div ref="strip" class="strip" tabindex="-1" @scroll.passive="onScroll" @pointerdown="takeOver" @wheel.passive="takeOver">
          <div v-for="(frame, index) in frames" :key="frame.image" class="screen" :inert="index !== current">
            <img :src="frame.image" :alt="`第 ${index + 1} 张图示：${frame.title}`" width="780" height="1360" :loading="index > 1 ? 'lazy' : 'eager'" decoding="async" draggable="false">
            <component :is="index < frames.length - 1 ? 'button' : 'span'" class="spot" :type="index < frames.length - 1 ? 'button' : undefined"
              :style="spotStyle(frame)" :aria-label="index < frames.length - 1 ? `${frame.title}，看下一张` : undefined" @click="move(1)" />
          </div>
        </div>
      </div>
    </div>

    <div class="panel">
      <div class="segments" role="group" aria-label="选择图示">
        <button v-for="(frame, index) in frames" :key="frame.image" type="button" :class="{ done: index < current, running: playing && index === current }"
          :aria-current="index === current ? 'step' : undefined" :aria-label="`第 ${index + 1} 张：${frame.title}`" @click="show(index)"><i></i></button>
      </div>
      <div class="caption" :aria-live="playing ? 'off' : 'polite'">
        <p class="caption-title"><span class="count">{{ current + 1 }}/{{ frames.length }}</span>{{ frames[current]!.title }}</p>
        <p class="caption-text">{{ frames[current]!.text }}</p>
      </div>
      <div class="controls">
        <button type="button" class="round" aria-label="上一张" :aria-disabled="current === 0" @click="move(-1)">
          <svg viewBox="0 0 24 24" aria-hidden="true"><path d="m15 5-7 7 7 7"/></svg>
        </button>
        <button type="button" class="play" @click="toggle">
          <svg viewBox="0 0 24 24" class="solid" aria-hidden="true"><path v-if="playing" d="M7 5h3.5v14H7zM13.5 5H17v14h-3.5z"/><path v-else d="M8 5.2v13.6a.8.8 0 0 0 1.2.7l11-6.8a.8.8 0 0 0 0-1.4l-11-6.8a.8.8 0 0 0-1.2.7z"/></svg>
          {{ playing ? '暂停' : finished ? '重新播放' : '自动播放' }}
        </button>
        <button type="button" class="round" aria-label="下一张" :aria-disabled="finished" @click="move(1)">
          <svg viewBox="0 0 24 24" aria-hidden="true"><path d="m9 5 7 7-7 7"/></svg>
        </button>
      </div>
      <p class="hint">点画面里的橙色框也能往下走 · <a :href="gif" download>保存 GIF</a></p>
    </div>
  </section>
</template>

<script setup lang="ts">
import { computed, onBeforeUnmount, onMounted, ref } from 'vue'
import type { GuideFrame } from '../../utils/guides'

const props = defineProps<{ frames: GuideFrame[]; gif: string }>()
const current = defineModel<number>({ required: true })

/** Time per screen while playing; the running segment fills over the same time. */
const FRAME_MS = 3200
const root = ref<HTMLElement>()
const strip = ref<HTMLElement>()
const playing = ref(false)
const finished = computed(() => current.value === props.frames.length - 1)
// The screen a button asked for. Until the strip arrives there, passing screens must not take over the caption.
let target: number | null = null
let timer: ReturnType<typeof setTimeout> | undefined
let resize: ResizeObserver | undefined

const spotStyle = ({ spot: [left, top, width, height] }: GuideFrame) => ({ left: left + '%', top: top + '%', width: width + '%', height: height + '%' })
const calm = () => window.matchMedia('(prefers-reduced-motion: reduce)').matches

function slide(index: number) {
  const next = Math.min(props.frames.length - 1, Math.max(0, index))
  const element = strip.value
  // The screen being left becomes inert; keep the focus, and with it the arrow keys, inside the demo.
  if (next !== current.value && element?.contains(document.activeElement)) element.focus({ preventScroll: true })
  current.value = next
  if (!element) return
  target = Math.abs(element.scrollLeft - next * element.clientWidth) < 2 ? null : next
  element.scrollTo({ left: next * element.clientWidth, behavior: calm() ? 'auto' : 'smooth' })
}

function show(index: number) {
  stop()
  slide(index)
}
const move = (by: number) => show(current.value + by)

function onScroll() {
  const element = strip.value
  if (!element || !element.clientWidth) return
  if (target !== null) {
    if (Math.abs(element.scrollLeft - target * element.clientWidth) < 2) target = null
    return
  }
  current.value = Math.min(props.frames.length - 1, Math.max(0, Math.round(element.scrollLeft / element.clientWidth)))
}

// A finger or wheel on the strip ends playback and any scroll a button started.
function takeOver() {
  target = null
  stop()
}

function stop() {
  clearTimeout(timer)
  playing.value = false
}

function wait() {
  timer = setTimeout(() => {
    slide(current.value + 1)
    if (finished.value) stop()
    else wait()
  }, FRAME_MS)
}

function toggle() {
  if (playing.value) return stop()
  if (finished.value) slide(0)
  playing.value = true
  wait()
}

/** Opened from a step of the article: bring the demo on screen where it is not beside the text. */
function open(index: number) {
  show(index)
  const box = root.value?.getBoundingClientRect()
  if (box && (box.top < 0 || (box.top > 40 && box.bottom > window.innerHeight))) root.value?.scrollIntoView({ block: 'start', behavior: calm() ? 'auto' : 'smooth' })
}
defineExpose({ open })

onMounted(() => {
  // Turning the phone changes the strip's width; keep the same screen in view.
  resize = new ResizeObserver(() => {
    const element = strip.value
    target = null
    if (element) element.scrollLeft = current.value * element.clientWidth
  })
  if (strip.value) resize.observe(strip.value)
})
onBeforeUnmount(() => {
  clearTimeout(timer)
  resize?.disconnect()
})
</script>

<style scoped>
.walkthrough {
  --spot: #e0742c;
  overflow: hidden;
  border: 1px solid var(--color-border);
  border-radius: var(--radius-xl);
  background: var(--color-surface-elevated);
  box-shadow: var(--shadow-hover);
  scroll-margin-top: 12px;
}
.stage {
  display: grid;
  justify-items: center;
  padding: 26px 20px 0;
  overflow: hidden;
  background:
    radial-gradient(circle at 50% 112%, color-mix(in srgb, var(--color-brand) 24%, transparent), transparent 64%),
    color-mix(in srgb, var(--color-brand) 8%, var(--color-surface-elevated));
}
/* The phone stands on the panel, so its lower rounding is left out. On a short screen it shrinks, so the
   picture and its buttons are seen together. */
.phone { width: min(100%, clamp(230px, (100dvh - 278px) * 0.573, 298px)); padding: 7px 7px 0; border-radius: 36px 36px 0 0; background: var(--ink); box-shadow: 0 26px 54px -26px color-mix(in srgb, var(--ink) 70%, transparent); }
.strip { display: flex; overflow: auto hidden; border-radius: 29px 29px 0 0; scroll-snap-type: x mandatory; scrollbar-width: none; overscroll-behavior-x: contain; outline: none; }
.strip::-webkit-scrollbar { display: none; }
.screen { position: relative; flex: 0 0 100%; scroll-snap-align: start; scroll-snap-stop: always; }
.screen img { display: block; width: 100%; height: auto; background: #f3efe6; user-select: none; }

.spot { position: absolute; padding: 0; border: 2.5px solid var(--spot); border-radius: 13px; background: transparent; box-shadow: 0 0 0 4px color-mix(in srgb, var(--spot) 20%, transparent); }
button.spot { cursor: pointer; }
.spot::after { content: ""; position: absolute; inset: -2.5px; border: 2.5px solid var(--spot); border-radius: inherit; opacity: 0; animation: spot-pulse 2.2s var(--ease-out-quart) infinite; }
.spot:focus-visible { outline: 2px solid var(--ink); outline-offset: 4px; }
@keyframes spot-pulse { 0% { opacity: 0.75; transform: scale(1); } 70%, 100% { opacity: 0; transform: scale(1.06, 1.28); } }

.panel { position: relative; padding: 6px 20px 16px; border-top: 1px solid var(--color-border); background: var(--color-surface-elevated); }
.segments { display: grid; grid-auto-flow: column; grid-auto-columns: 1fr; gap: 6px; }
.segments button { display: grid; align-items: center; min-width: 0; height: 28px; padding: 0; border: 0; background: none; cursor: pointer; }
.segments i { position: relative; display: block; height: 4px; overflow: hidden; border-radius: 2px; background: color-mix(in srgb, var(--color-brand) 18%, var(--color-surface-elevated)); }
.segments i::after { content: ""; position: absolute; inset: 0; border-radius: inherit; background: var(--color-brand); transform: scaleX(0); transform-origin: left; }
.segments .done i::after, .segments [aria-current] i::after { transform: none; }
.segments .running i::after { animation: segment-fill 3.2s linear both; }
@keyframes segment-fill { from { transform: scaleX(0); } }
.segments button:focus-visible { outline: 2px solid var(--color-brand); outline-offset: -4px; border-radius: 8px; }

.caption { min-height: 50px; }
.caption-title { display: flex; align-items: baseline; gap: 9px; font-size: 16px; font-weight: 600; line-height: 1.5; }
.count { flex: none; color: var(--color-brand); font-size: 13px; font-variant-numeric: tabular-nums; }
.caption-text { margin-top: 2px; color: var(--color-text-secondary); font-size: 13.5px; line-height: 1.6; }

.controls { display: grid; grid-template-columns: 44px minmax(0, 1fr) 44px; gap: 10px; margin-top: 12px; }
.controls button { display: inline-flex; align-items: center; justify-content: center; gap: 7px; min-height: 44px; padding: 0; border: 1px solid var(--color-border); border-radius: var(--radius-full); background: var(--color-surface-elevated); color: var(--color-text-primary); font: 600 14px/1 var(--font-sans); cursor: pointer; transition: border-color 0.2s var(--ease-out-quart), background-color 0.2s var(--ease-out-quart); }
.controls svg { width: 18px; height: 18px; fill: none; stroke: currentColor; stroke-width: 2; stroke-linecap: round; stroke-linejoin: round; }
.controls .solid { width: 16px; height: 16px; fill: currentColor; stroke: none; }
.controls .play { border-color: var(--tint-brand-border); background: var(--tint-brand); color: var(--color-brand); }
.controls button[aria-disabled="true"] { opacity: 0.4; cursor: default; }
.controls button:focus-visible { outline: 2px solid var(--color-brand); outline-offset: 2px; }
.hint { margin-top: 12px; color: var(--color-text-tertiary); font-size: 12px; line-height: 1.6; text-align: center; }
.hint a { color: var(--color-brand); text-underline-offset: 3px; }

@media (hover: hover) {
  .controls .round:hover:not([aria-disabled="true"]) { border-color: var(--color-border-hover); background: var(--color-surface-subtle); }
  .controls .play:hover { background: var(--tint-brand-strong); }
  .segments button:hover i { background: color-mix(in srgb, var(--color-brand) 34%, var(--color-surface-elevated)); }
}
@media (prefers-reduced-motion: reduce) {
  .spot::after, .segments .running i::after { animation: none; }
}
</style>
