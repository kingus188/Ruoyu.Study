<template>
  <div class="floating-particles">
    <div
      v-for="particle in particles"
      :key="particle.id"
      class="particle"
      :style="particleStyle(particle)"
    />
  </div>
</template>

<script setup>
import { ref, onMounted } from 'vue'

const particles = ref([])

const isMobile = window.matchMedia('(pointer: coarse)').matches
const particleCount = isMobile ? 8 : 15

onMounted(() => {
  particles.value = Array.from({ length: particleCount }, (_, i) => ({
    id: i,
    left: Math.random() * 100,
    top: Math.random() * 100,
    delay: Math.random() * 20,
    duration: 15 + Math.random() * 10,
  }))
})

const particleStyle = (particle) => ({
  left: `${particle.left}%`,
  top: `${particle.top}%`,
  animationDelay: `${particle.delay}s`,
  animationDuration: `${particle.duration}s`,
})
</script>

<style scoped>
.floating-particles {
  position: absolute;
  width: 100%;
  height: 100%;
  pointer-events: none;
  overflow: hidden;
}

.particle {
  position: absolute;
  width: 3px;
  height: 3px;
  background: #e0ddd9;
  border-radius: 50%;
  opacity: 0.1;
  animation: float 20s infinite cubic-bezier(0.45, 0.05, 0.55, 0.95);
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
