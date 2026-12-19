<template>
  <div v-if="item.result" class="rp">
    <div v-if="item.result.crops.length" class="rp-grid">
      <button v-for="(crop, i) in item.result.crops" :key="i" @click="view(crop.page)">
        <img v-if="snips[i]" :src="snips[i]" alt="手写作答截图" /><span v-else
          >查看第 {{ crop.page }} 页</span
        >
      </button>
    </div>
    <button v-for="p in pages" :key="p" @click="view(p)">查看第 {{ p }} 页原图</button>
    <div v-for="(part, i) in item.result.parts" :key="i">
      <p>
        <b>{{ part.label || '作答' }} · {{ outcomes[part.verdict] }}</b
        >　{{ part.response }}
      </p>
    </div>
    <details>
      <summary>参考答案、解析与错因</summary>
      <p>参考答案　{{ item.result.answer }}</p>
      <p>解析　{{ item.result.solution }}</p>
      <p v-if="item.result.cause">错因　{{ item.result.cause }}</p>
      <p v-if="item.result.trend">重练分析　{{ item.result.trend }}</p>
    </details>
    <p class="warning" v-if="error">{{ error }}</p>
    <PracticeDialog v-if="full" title="答卷原图" @close="closeFull"
      ><img style="max-width: 100%" :src="full" alt="答卷原图"
    /></PracticeDialog>
  </div>
</template>
<script setup lang="ts">
import { ref, computed, onBeforeUnmount, onMounted } from 'vue'
import PracticeDialog from './PracticeDialog.vue'
import { message, send, outcomes, type Item, type Context } from './practice'
const props = defineProps<Context & { id: string; item: Item }>()
const pages = computed(() =>
  Array.from(
    { length: props.item.region.end - props.item.region.start + 1 },
    (_, i) => i + props.item.region.start,
  ),
)
const snips = ref<string[]>([]),
  full = ref(''),
  error = ref('')
function closeFull() {
  if (full.value) URL.revokeObjectURL(full.value)
  full.value = ''
}
let disposed = false
async function photo(page: number) {
  return (await send(props, 'photo', { id: props.id, page })).blob()
}
async function view(page: number) {
  try {
    const blob = await photo(page)
    if (disposed) return
    if (full.value) URL.revokeObjectURL(full.value)
    full.value = URL.createObjectURL(blob)
  } catch (e) {
    error.value = message(e)
  }
}
onMounted(async () => {
  try {
    for (const [i, b] of (props.item.result?.crops || []).entries()) {
      if (disposed) return
      const img = await createImageBitmap(await photo(b.page))
      try {
        const canvas = document.createElement('canvas')
        canvas.width = Math.max(1, Math.round(img.width * b.w))
        canvas.height = Math.max(1, Math.round(img.height * b.h))
        canvas.getContext('2d')?.drawImage(img, -img.width * b.x, -img.height * b.y)
        snips.value[i] = canvas.toDataURL('image/jpeg', 0.9)
      } finally {
        img.close()
      }
    }
  } catch {
    error.value = '截图暂不可用，请查看完整答卷'
  }
})
onBeforeUnmount(() => {
  disposed = true
  if (full.value) URL.revokeObjectURL(full.value)
})
</script>

<style scoped>
summary { display: flex; align-items: center; gap: 6px; padding-block: 10px; cursor: pointer; list-style: none; }
summary::-webkit-details-marker { display: none; }
summary::after { content: ''; flex: none; width: 7px; height: 7px; border: solid currentColor; border-width: 0 1.5px 1.5px 0; transform: translateY(-2px) rotate(45deg); }
details[open] > summary::after { transform: translateY(2px) rotate(225deg); }
summary:focus-visible { outline: 2px solid var(--color-brand); outline-offset: 2px; border-radius: var(--radius-sm); }
</style>
