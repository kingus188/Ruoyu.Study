<template>
  <div class="rp rp-stack" :class="{ 'rp-detail': detail }">
    <PracticeStats v-if="row.stats" :stats="row.stats" />
    <span class="rp-warning" v-if="row.stats?.open">这道题还有重练作业未完成</span>
    <div class="rp-row rp-actions">
      <slot />
      <button v-if="row.stats?.latest" class="rp-flat" @click="$emit('history', row)">
        <PracticeIcon name="history" />重练记录
      </button>
      <button
        v-if="!batch || row.added || !row.linked"
        class="rp-end"
        :class="{ 'rp-soft': row.linked && !row.added }"
        :disabled="busy || !row.linked || batch"
        :aria-pressed="row.added"
        :title="row.added ? '点击移出待组卷' : undefined"
        @click="$emit('toggle', row)"
      >
        <PracticeIcon v-if="row.added" name="check" />
        {{ !row.linked ? '未关联题库' : row.added ? '已加入' : '＋ 加入组卷' }}
      </button>
    </div>
    <p v-if="error" role="alert" class="rp-warning">{{ error }}</p>
  </div>
</template>
<script setup lang="ts">
import PracticeStats from './PracticeStats.vue'
import PracticeIcon from './PracticeIcon.vue'
import type { Source } from './practice'
defineProps<{ row: Source; busy: boolean; batch?: boolean; detail?: boolean; error?: string }>()
defineEmits<{ toggle: [Source]; history: [Source] }>()
</script>
