<template>
  <div class="floating-particles">
    <div
      v-for="particle in particles"
      :key="particle.id"
      class="particle"
      :class="{ paused: isPaused }"
      :style="particleStyle(particle)"
    />
  </div>
</template>

<script setup lang="ts">
import { ref, onMounted, onUnmounted } from 'vue'

interface Particle {
  id: number
  left: number
  top: number
  delay: number
  duration: number
}

const particles = ref<Particle[]>([])
const isPaused = ref(false)

const isMobile = window.matchMedia('(pointer: coarse)').matches
const particleCount = isMobile ? 8 : 15

let visibilityHandler: (() => void) | null = null
let reduceMotionQuery: MediaQueryList | null = null

onMounted(() => {
  particles.value = Array.from({ length: particleCount }, (_, i) => ({
    id: i,
    left: Math.random() * 100,
    top: Math.random() * 100,
    delay: Math.random() * 20,
    duration: 15 + Math.random() * 10,
  }))

  // 页面不可见时暂停动画（节省 GPU/电池）
  visibilityHandler = () => {
    isPaused.value = document.hidden
  }
  document.addEventListener('visibilitychange', visibilityHandler)

  // 用户开启「减少动效」时暂停
  reduceMotionQuery = window.matchMedia('(prefers-reduced-motion: reduce)')
  if (reduceMotionQuery.matches) {
    isPaused.value = true
  }
  reduceMotionQuery.addEventListener('change', (e: MediaQueryListEvent) => {
    if (e.matches) isPaused.value = true
    else isPaused.value = false
  })
})

onUnmounted(() => {
  if (visibilityHandler) {
    document.removeEventListener('visibilitychange', visibilityHandler)
  }
  if (reduceMotionQuery) {
    reduceMotionQuery.removeEventListener('change', () => {})
  }
})

const particleStyle = (particle: Particle): Record<string, string> => ({
  left: `${particle.left}%`,
  top: `${particle.top}%`,
  animationDelay: `${particle.delay}s`,
  animationDuration: `${particle.duration}s`,
  willChange: 'transform',
})
</script>

<style scoped>
.floating-particles {
  position: absolute;
  top: 0;
  left: 0;
  width: 100%;
  height: 100%;
  pointer-events: none;
  overflow: hidden;
}

.particle {
  position: absolute;
  width: 3px;
  height: 3px;
  background: var(--color-border-hover);
  border-radius: 50%;
  opacity: 0.12;
  animation: float 20s infinite var(--ease-in-out-quart);
}

.particle.paused {
  animation-play-state: paused;
}

@keyframes float {
  0%, 100% {
    transform: translateY(0) translateX(0);
  }
  33% {
    transform: translateY(-12px) translateX(8px);
  }
  66% {
    transform: translateY(8px) translateX(-8px);
  }
}
</style>
