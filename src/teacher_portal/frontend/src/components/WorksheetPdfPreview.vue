<template>
  <div class="pdf-view">
    <div class="sheet"><canvas ref="canvas" :aria-label="'A4 题单第 ' + page + ' 页'"></canvas></div>
    <nav v-if="total" aria-label="题单分页">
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
  background: #e7e9e7;
  padding: 16px;
  border-radius: 9px;
}
.sheet {
  margin: auto;
  max-width: 620px;
  background: white;
  box-shadow: 0 2px 9px #17222924;
}
canvas {
  width: 100%;
  display: block;
}
nav {
  display: flex;
  justify-content: center;
  align-items: center;
  gap: 14px;
  margin-top: 12px;
}
button {
  border: 1px solid #c7cecc;
  background: white;
  border-radius: 6px;
  padding: 5px 10px;
  color: inherit;
}
button:disabled {
  opacity: 0.4;
}
</style>
