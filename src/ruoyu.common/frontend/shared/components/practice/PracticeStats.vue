<template>
  <!-- The latest outcome leads; the counts follow as one line of facts that wraps without a stray dot. -->
  <div class="rp-stats">
    <span class="rp-tag" :data-state="stats.latest ? stats.outcome : 'new'">{{
      stats.latest ? '上次' + outcomes[stats.outcome || 'new'] : '未重练'
    }}</span>
    <span v-if="stats.open" class="rp-tag" data-state="review">有重练作业未完成</span>
    <div class="ip-facts">
      <time v-if="stats.latest" :title="exactLabel(stats.latest)">{{ dayLabel(stats.latest) }}</time>
      <span>原始错误 <b>{{ stats.original }}</b></span>
      <template v-if="stats.latest || stats.attempts">
        <span>重练 <b>{{ stats.attempts }}</b></span>
        <span>重练错误 <b>{{ stats.wrong }}</b></span>
        <span v-if="stats.blank">未作答 <b>{{ stats.blank }}</b></span>
      </template>
    </div>
  </div>
</template>
<script setup lang="ts">
import { dayLabel, exactLabel } from '@shared/utils/dateTime'
import { outcomes, type Stats } from './practice'
defineProps<{ stats: Stats }>()
</script>
