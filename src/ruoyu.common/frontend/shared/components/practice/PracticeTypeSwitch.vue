<template>
  <div v-glide class="ip-segment" role="group" aria-label="作业类型">
    <button
      v-for="option in options"
      :key="option.value"
      type="button"
      :aria-pressed="modelValue === option.value"
      @click="$emit('update:modelValue', option.value)"
    >
      {{ option.label }}
    </button>
  </div>
</template>
<script setup lang="ts">
import { vGlide } from '@shared/utils/glide'
defineProps<{ modelValue: string }>()
defineEmits<{ 'update:modelValue': [string] }>()
const options = [
  { value: 'all', label: '全部作业' },
  { value: 'ordinary', label: '普通作业' },
  { value: 'practice', label: '错题重练' },
]
</script>
