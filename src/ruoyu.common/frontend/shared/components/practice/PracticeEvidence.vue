<template>
  <div v-if="item.result" class="rp-stack rp-evidence">
    <div v-if="item.result.crops.length" class="rp-grid">
      <button class="rp-photo" v-for="(crop, i) in item.result.crops" :key="i" @click="view(crop.page)">
        <span v-if="snips[i]"><img v-image-state :src="snips[i]" alt="手写作答截图" /></span>
        <span v-else>查看第 {{ crop.page }} 页</span>
      </button>
    </div>
    <div class="rp-row">
      <button class="rp-flat" v-for="p in pages" :key="p" @click="view(p)">
        查看第 {{ p }} 页原图<PracticeIcon name="next" />
      </button>
    </div>
    <div class="rp-row" v-for="(part, i) in item.result.parts" :key="i">
      <strong>{{ part.label || '作答' }}</strong>
      <span class="rp-tag" :data-state="part.verdict">{{ outcomes[part.verdict] }}</span>
      <p class="rp-grow">{{ part.response || '—' }}</p>
    </div>
    <details>
      <summary>参考答案、解析与错因</summary>
      <dl>
        <dt>参考答案</dt>
        <dd>{{ item.result.answer || '—' }}</dd>
        <dt>解析</dt>
        <dd>{{ item.result.solution || '—' }}</dd>
        <template v-if="item.result.cause"
          ><dt>错因</dt>
          <dd>{{ item.result.cause }}</dd></template
        >
        <template v-if="item.result.trend"
          ><dt>重练分析</dt>
          <dd>{{ item.result.trend }}</dd></template
        >
      </dl>
    </details>
    <p class="rp-warning" role="alert" v-if="error">{{ error }}</p>
    <PracticeDialog v-if="full" title="答卷原图" @close="closeFull">
      <div class="rp-sheet"><img v-image-state :src="full" alt="答卷原图" /></div>
    </PracticeDialog>
  </div>
</template>
<script setup lang="ts">
import { ref, computed, onBeforeUnmount, onMounted } from 'vue'
import PracticeIcon from './PracticeIcon.vue'
import { vImageState } from '@shared/utils/imageState'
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
