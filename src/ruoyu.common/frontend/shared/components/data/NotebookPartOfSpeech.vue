<template>
  <select v-model="value" class="ip-select">
    <option value="">不指定词性</option>
    <option v-for="option in options" :key="option.value" :value="option.value">{{ option.label }}</option>
  </select>
</template>

<script setup lang="ts">
import { computed } from 'vue'
import { vocabularyPartsOfSpeech } from './vocabularyPartsOfSpeech'

const value = defineModel<string>({ required: true })
const props = defineProps<{ catalogLabels?: (string | null)[]; original?: string | null }>()
const options = computed(() => {
  const labels = new Set([value.value, props.original, ...(props.catalogLabels ?? [])]
    .filter((label): label is string => !!label?.trim()))
  const choices = vocabularyPartsOfSpeech.map(({ code, abbreviation, label }) => {
    // Keep the catalog spelling on the wire, including existing unabbreviated labels.
    const spellings = [code, abbreviation, abbreviation.slice(0, -1)]
    const matches = [...labels].filter(text => spellings.includes(text.trim().toLowerCase()))
    for (const match of matches) labels.delete(match)
    return { value: matches[0] ?? abbreviation, label: label + '（' + abbreviation + '）' }
  })
  for (const text of labels) choices.push({ value: text, label: text })
  return choices
})
</script>
