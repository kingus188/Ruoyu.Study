<template>
  <div class="rp-question">
    <p class="rp-stem">{{ question?.content || '图片题目' }}</p>
    <div v-if="question?.options?.length" class="rp-answers" :data-fit="fit">
      <p v-for="(option, n) in question.options" :key="n">
        <b>{{ String.fromCharCode(65 + n) }}.</b> {{ option }}
      </p>
    </div>
    <span class="rp-figure" v-for="url in question?.picturePaths" :key="url">
      <img v-image-state loading="lazy" :src="url" alt="题目插图" referrerpolicy="no-referrer" />
    </span>
  </div>
</template>
<script setup lang="ts">
import { computed } from 'vue'
import { vImageState } from '@shared/utils/imageState'
import type { Question } from './practice'
const props = defineProps<{ question?: Question }>()
/** Options line up as they do on the paper: all in one row, in pairs, or one per line, never three and one. */
const fit = computed(() => {
  const widths = (props.question?.options || []).map((option) =>
    [...option].reduce((sum, c) => sum + (c.charCodeAt(0) < 256 ? 0.55 : 1), 0),
  )
  const widest = Math.max(0, ...widths)
  return widest <= 7 ? 'row' : widest <= 16 ? 'pair' : 'line'
})
</script>
