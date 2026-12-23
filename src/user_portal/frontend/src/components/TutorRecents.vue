<template>
  <!-- The way back into an unfinished question, shown only while the history list is out of sight. -->
  <nav v-if="recent.length" class="tutor-recents" aria-label="最近的对话">
    <p>接着上次问<button v-if="tutor.conversations.value.length > recent.length" type="button" @click="$emit('all')">全部对话</button></p>
    <button v-for="item in recent" :key="item.id" type="button" class="tutor-recent" :disabled="tutor.busy.value" @click="$emit('open', item.id)">
      <span>{{ item.title }}</span><time :datetime="item.updatedAt" :title="exactLabel(item.updatedAt)">{{ momentLabel(item.updatedAt) }}</time>
      <svg width="15" height="15" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.9" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true"><path d="m9 6 6 6-6 6"/></svg>
    </button>
  </nav>
</template>

<script setup lang="ts">
import { computed } from 'vue'
import { exactLabel, momentLabel } from '@shared/utils/dateTime'
import type { useAiTutor } from '../composables/useAiTutor'

const props = defineProps<{ tutor: ReturnType<typeof useAiTutor> }>()
defineEmits<{ open: [id: string]; all: [] }>()
const recent = computed(() => props.tutor.conversations.value.slice(0, 3))
</script>

<style scoped>
.tutor-recents { width: 100%; font-size: 13px; animation: tutor-recents-in .4s var(--ease-out-expo) both; }
.tutor-recents p { display: flex; align-items: center; justify-content: space-between; min-height: 36px; padding: 0 4px 0 12px; color: var(--color-text-tertiary); }
.tutor-recents p button { min-height: 36px; padding: 0 8px; border: 0; border-radius: var(--radius-sm); background: transparent; color: var(--color-brand); font: inherit; cursor: pointer; }
.tutor-recents p button:hover { text-decoration: underline; text-underline-offset: 3px; }
.tutor-recent { display: grid; grid-template-columns: minmax(0, 1fr) auto auto; align-items: center; gap: 10px; width: 100%; min-height: 48px; padding: 0 12px; border: 0; border-top: 1px solid var(--color-border-subtle); background: transparent; color: var(--color-text-primary); text-align: left; font: inherit; cursor: pointer; transition: background-color .16s ease; }
.tutor-recent:hover:not(:disabled) { background: var(--tutor-tint); }
.tutor-recent span { overflow: hidden; text-overflow: ellipsis; white-space: nowrap; font-size: 14.5px; }
.tutor-recent time { color: var(--color-text-tertiary); font-size: 12px; font-variant-numeric: tabular-nums; }
.tutor-recent svg { color: var(--color-text-muted); transition: transform .2s var(--ease-out-quart), color .16s ease; }
.tutor-recent:hover:not(:disabled) svg { color: var(--color-brand); transform: translateX(2px); }
@keyframes tutor-recents-in { from { opacity: 0; transform: translateY(8px); } to { opacity: 1; transform: none; } }
@media (prefers-reduced-motion: reduce) { .tutor-recents { animation: none; } }
</style>
