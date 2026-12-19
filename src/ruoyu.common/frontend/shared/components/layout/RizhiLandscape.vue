<template>
  <svg class="rizhi-landscape" :viewBox="`0 0 ${width} ${height}`" preserveAspectRatio="xMidYMax slice" aria-hidden="true" focusable="false">
    <defs>
      <linearGradient :id="skyId" x1="0" y1="0" x2="0" y2="1">
        <stop offset="0" :stop-color="palette.sky[0]" />
        <stop offset="1" :stop-color="palette.sky[1]" />
      </linearGradient>
      <linearGradient :id="mistId" x1="0" y1="0" x2="0" y2="1">
        <stop offset="0" stop-color="#fff" stop-opacity="0" />
        <stop offset=".5" stop-color="#fff" stop-opacity=".75" />
        <stop offset="1" stop-color="#fff" stop-opacity="0" />
      </linearGradient>
    </defs>
    <rect :width="width" :height="height" :fill="`url(#${skyId})`" />
    <circle class="rizhi-sun" :cx="sunX ?? width * 0.62" :cy="sunY ?? height * 0.3" :r="height * 0.13" :fill="palette.sun" opacity=".85" />
    <template v-for="layer in layers" :key="layer.d">
      <path :d="layer.d" :fill="layer.fill" />
      <rect v-if="layer.mist !== undefined" x="0" :y="layer.mist" :width="width" :height="height * 0.12" :fill="`url(#${mistId})`" />
    </template>
  </svg>
</template>

<script setup lang="ts">
/**
 * 青绿山水: the layered-ridge landscape of the 日知 skin. It is decoration only (aria-hidden) and is
 * drawn from fixed parameters, so every hero shows the same calm scene. `qing` is the student's
 * mineral blue-green; `dai` is the teacher's indigo.
 */
import { computed, useId } from 'vue'

const props = withDefaults(defineProps<{
  tone?: 'qing' | 'dai'
  width?: number
  height?: number
  sunX?: number
  sunY?: number
}>(), { tone: 'qing', width: 900, height: 290 })

type Layer = [fill: string, base: number, amp: number, peaks: number, phase: number]
const PALETTES: Record<'qing' | 'dai', { sky: [string, string]; sun: string; layers: Layer[] }> = {
  qing: {
    sky: ['#f3f6f0', '#e6efea'],
    sun: '#f4cdb3',
    layers: [['#d2e2da', 0.66, 0.3, 2.1, 0.15], ['#a8cdbf', 0.78, 0.32, 1.5, 0.55], ['#6faa98', 0.9, 0.26, 2.3, 0.25], ['#3e7f95', 1, 0.18, 1.8, 0.75], ['#2a6176', 1.08, 0.12, 2.6, 0.4]],
  },
  dai: {
    sky: ['#eef2f6', '#e3eaf1'],
    sun: '#f2d9c2',
    layers: [['#d3dde7', 0.7, 0.26, 2.2, 0.1], ['#a9bcd0', 0.8, 0.28, 1.6, 0.6], ['#6f8ba8', 0.9, 0.22, 2.4, 0.3], ['#3f5d7e', 1.02, 0.16, 1.9, 0.8]],
  },
}

const uid = `rizhi-ls-${useId()}`
const skyId = `${uid}-sky`
const mistId = `${uid}-mist`
const palette = computed(() => PALETTES[props.tone])

function ridge(w: number, h: number, base: number, amp: number, peaks: number, phase: number) {
  let d = `M0 ${h}L0 ${base.toFixed(1)}`
  const n = 48
  for (let i = 0; i <= n; i++) {
    const t = i / n
    const y = base - amp * (0.55 * Math.pow(Math.max(0, Math.sin(Math.PI * (t * peaks + phase))), 1.6)
      + 0.125 * Math.sin(Math.PI * (t * peaks * 2.7 + phase * 3)) + 0.2 * Math.sin(Math.PI * t * 1.3 + phase))
    d += `L${(w * t).toFixed(1)} ${y.toFixed(1)}`
  }
  return `${d}L${w} ${h}Z`
}

const layers = computed(() => palette.value.layers.map(([fill, base, amp, peaks, phase], index) => ({
  fill,
  d: ridge(props.width, props.height, props.height * base, props.height * amp, peaks, phase),
  mist: index === 1 || index === 2 ? props.height * (base - 0.08) : undefined,
})))
</script>

<style scoped>
.rizhi-landscape {
  position: absolute;
  inset: 0;
  width: 100%;
  height: 100%;
  display: block;
  pointer-events: none;
}
</style>
