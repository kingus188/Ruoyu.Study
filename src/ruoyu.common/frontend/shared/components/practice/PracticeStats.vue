<template>
  <div class="rp-stats">
    <span
      >原始错误 <b>{{ stats.original }}</b></span
    >
    <span
      >重练 <b>{{ stats.attempts }}</b></span
    >
    <span
      >重练错误 <b>{{ stats.wrong }}</b></span
    >
    <span
      >未作答 <b>{{ stats.blank }}</b></span
    >
    <span v-if="stats.latest" class="rp-latest">
      <time :title="exactLabel(stats.latest)">{{ momentLabel(stats.latest) }}</time>
      <span class="rp-tag" :data-state="stats.outcome">上次{{ outcomes[stats.outcome || 'new'] }}</span>
    </span>
    <span v-else class="rp-tag" data-state="new">未重练</span>
  </div>
</template>
<script setup lang="ts">
import { momentLabel, exactLabel } from '@shared/utils/dateTime'
import { outcomes, type Stats } from './practice'
defineProps<{ stats: Stats }>()
</script>
