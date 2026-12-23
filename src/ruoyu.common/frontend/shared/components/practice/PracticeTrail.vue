<template>
  <ol class="rp-trail" aria-label="组卷步骤">
    <li
      v-for="(step, i) in ['选题排版', '预览确认', '转发打印']"
      :key="step"
      :class="{ 'is-done': i + 1 < current }"
      :aria-current="i + 1 === current ? 'step' : undefined"
    >
      <i aria-hidden="true"><PracticeIcon v-if="i + 1 < current" name="check" /><template v-else>{{ i + 1 }}</template></i>
      <span>{{ step }}</span>
    </li>
  </ol>
</template>
<script setup lang="ts">
import PracticeIcon from './PracticeIcon.vue'
defineProps<{ current: 1 | 2 | 3 }>()
</script>
