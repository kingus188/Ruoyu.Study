<template>
  <svg
    width="18"
    height="18"
    viewBox="0 0 24 24"
    fill="none"
    stroke="currentColor"
    stroke-width="1.7"
    stroke-linecap="round"
    stroke-linejoin="round"
    aria-hidden="true"
  >
    <path :d="paths[name]" />
  </svg>
</template>
<script setup lang="ts">
const paths = {
  back: 'M15 5l-7 7 7 7',
  next: 'M9 5l7 7-7 7',
  up: 'M5 15l7-7 7 7',
  down: 'M5 9l7 7 7-7',
  paper: 'M6 3h10l4 4v12H6z M15 3v5h5 M9 11h8 M9 15h5 M3 7v15h13',
  filter: 'M3 6h18 M6 12h12 M10 18h4',
  check: 'M4 12l5 5L20 6',
  plus: 'M12 5v14 M5 12h14',
  select: 'M20 12v7a2 2 0 0 1-2 2H5a2 2 0 0 1-2-2V6a2 2 0 0 1 2-2h10 M8 11l4 4L22 4',
  history: 'M3 4v5h5 M3 9a9 9 0 1 1 0 6 M12 7v5l3 2',
  stars: 'M10 4q0 8 8 8-8 0-8 9 0-9-8-9 8 0 8-8Z M19 2v6 M16 5h6',
  camera: 'M3 7h4l2-3h6l2 3h4a1 1 0 0 1 1 1v11H2V8a1 1 0 0 1 1-1 M16 13a4 4 0 1 1-8 0 4 4 0 1 1 8 0',
  download: 'M12 3v12 M6 9l6 6 6-6 M4 15v5h16v-5',
  shuffle: 'M3 6h3c5 0 7 12 12 12h3l-3-3 M18 21l3-3 M3 18h3q2 0 4-3 M14 9q2-3 4-3h3l-3-3 M18 9l3-3',
  edit: 'M4 16L17 3l4 4L8 20l-5 1z M14 6l4 4 M13 21h8',
  drag: 'M9 5h.1 M9 12h.1 M9 19h.1 M15 5h.1 M15 12h.1 M15 19h.1',
}
defineProps<{ name: keyof typeof paths }>()
</script>
