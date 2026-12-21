<template>
  <div class="rp-question">
    <p class="rp-stem">{{ question?.content || '图片题目' }}</p>
    <div v-if="question?.options?.length" class="rp-answers">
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
import { vImageState } from '@shared/utils/imageState'
import type { Question } from './practice'
defineProps<{ question?: Question }>()
</script>
