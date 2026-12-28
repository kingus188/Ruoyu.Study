<template>
  <span class="question-text"
    ><template v-for="(part, i) in parts" :key="i"
      ><img v-if="part.image" :src="part.image" alt="题图" loading="lazy" decoding="async" /><span v-else-if="part.math" v-html="part.math"></span
      ><template v-else>{{ part.text }}</template></template
    ></span
  >
</template>
<script setup lang="ts">
import { computed } from 'vue'
import katex from 'katex'
const props = defineProps<{ text: string; rich: boolean; pictures: string[] }>()
const parts = computed(() => {
  const values: { text?: string; image?: string; math?: string }[] = []
  if (!props.rich) return [{ text: props.text }] as typeof values
  let offset = 0
  for (const m of props.text.matchAll(/\\\$|\[\[image:(\d+)\]\]|\$\$([\s\S]+?)\$\$|\$([^$\n]+?)\$/g)) {
    values.push({ text: props.text.slice(offset, m.index) })
    if (m[1]) values.push({ image: props.pictures[Number(m[1]) - 1], text: '[题图缺失]' })
    else if (m[0] === '\\$') values.push({ text: '$' })
    else
      values.push({
        math: katex.renderToString(m[2] ?? m[3] ?? '', {
          output: 'mathml',
          displayMode: !!m[2],
          trust: false,
          throwOnError: false,
        }),
      })
    offset = m.index! + m[0].length
  }
  values.push({ text: props.text.slice(offset) })
  return values
})
</script>
<style scoped>
.question-text {
  white-space: pre-wrap;
  overflow-wrap: anywhere;
}
img {
  max-width: 100%;
  max-height: 124px;
  vertical-align: middle;
  object-fit: contain;
}
</style>
