<template>
  <div class="pdf-view">
    <div class="sheet"><canvas ref="canvas" :aria-label="'A4 题单第 ' + page + ' 页'"></canvas></div>
    <nav v-if="total > 1" aria-label="题单分页">
      <button :disabled="page === 1" @click="page--">上一页</button> <span>{{ page }} / {{ total }}</span
      ><button :disabled="page === total" @click="page++">下一页</button>
    </nav>
  </div>
</template>
<script setup lang="ts">
import { onMounted, onBeforeUnmount, ref, watch } from 'vue'
import { getDocument, GlobalWorkerOptions, type RenderTask } from 'pdfjs-dist'
import workerUrl from 'pdfjs-dist/build/pdf.worker.min.mjs?worker&url'
GlobalWorkerOptions.workerSrc = workerUrl
const props = defineProps<{ bytes: ArrayBuffer }>()
const emit = defineEmits<{ ready: []; failed: [] }>()
const canvas = ref<HTMLCanvasElement>(),
  page = ref(1),
  total = ref(0)
let disposed = false,
  render: RenderTask | undefined,
  epoch = 0
const documentTask = getDocument({ data: new Uint8Array(props.bytes.slice(0)), useSystemFonts: true })
async function draw() {
  const version = ++epoch
  render?.cancel()
  try {
    const pdf = await documentTask.promise,
      sheet = await pdf.getPage(page.value)
    if (disposed || epoch !== version || !canvas.value) return
    total.value = pdf.numPages
    const viewport = sheet.getViewport({ scale: 1.6 })
    canvas.value.width = viewport.width
    canvas.value.height = viewport.height
    render = sheet.render({ canvas: canvas.value, viewport })
    await render.promise
    if (!disposed && epoch === version) emit('ready')
  } catch {
    if (!disposed && version === epoch) emit('failed')
  }
}
onMounted(draw)
watch(page, draw)
onBeforeUnmount(() => {
  disposed = true
  render?.cancel()
  void documentTask.destroy()
})
</script>
<style scoped>
.pdf-view {
  padding: 24px 20px 0;
}
.sheet {
  margin: auto;
  max-width: 620px;
  background: #fff;
  box-shadow:
    0 1px 2px rgba(24, 34, 28, 0.08),
    0 18px 40px -22px rgba(24, 34, 28, 0.35);
}
canvas {
  width: 100%;
  display: block;
}
nav {
  position: sticky;
  bottom: 14px;
  display: flex;
  justify-content: center;
  align-items: center;
  gap: 4px;
  width: max-content;
  margin: 14px auto 14px;
  padding: 4px;
  border: 1px solid var(--color-border);
  border-radius: var(--radius-full);
  background: color-mix(in srgb, var(--paper-high) 92%, transparent);
  box-shadow: var(--shadow-hover);
  backdrop-filter: blur(6px);
  color: var(--color-text-secondary);
  font-size: 13px;
  font-variant-numeric: tabular-nums;
}
nav span {
  padding: 0 8px;
}
button {
  min-height: 32px;
  padding: 0 12px;
  border: 0;
  border-radius: var(--radius-full);
  background: transparent;
  color: var(--color-brand);
  font: inherit;
  cursor: pointer;
}
button:disabled {
  opacity: 0.35;
  cursor: default;
}
button:focus-visible {
  outline: 2px solid var(--color-brand);
  outline-offset: 1px;
}
@media (hover: hover) and (pointer: fine) {
  button:hover:not(:disabled) {
    background: var(--color-surface-subtle);
  }
}
@media (max-width: 600px) {
  .pdf-view {
    padding: 14px 12px 0;
  }
}
</style>
