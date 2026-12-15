<template>
  <div class="hw-field hw-grading">
    <div class="hw-label"><span>批阅方式</span><span class="hw-optional">学生提交前可见</span></div>
    <div class="grading-options" role="radiogroup" aria-label="批阅方式">
      <label v-for="option in gradingOptions" :key="option.value" class="grading-option" :class="{ active: gradingType === option.value }">
        <input v-model="gradingType" type="radio" name="homework-grading" :value="option.value" :disabled="disabled" @click="focusOption" />
        <span>{{ option.label }}</span>
      </label>
    </div>
    <div class="grading-details">
      <label class="grading-detail max-score-field" :class="{ active: gradingType === 'Points' }" :aria-hidden="gradingType !== 'Points'">
        <span>满分</span>
        <input v-model.number="maxScore" type="number" min="0.01" max="10000" step="0.01" class="hw-input" :disabled="disabled || gradingType !== 'Points'" />
        <span>分</span>
      </label>
      <p class="grading-detail grading-hint" :class="{ active: gradingType === 'Percentage' }" :aria-hidden="gradingType !== 'Percentage'">按答对比例批阅，范围为 0–100%。</p>
      <p class="grading-detail grading-hint" :class="{ active: gradingType === 'CommentOnly' }" :aria-hidden="gradingType !== 'CommentOnly'">可写评语、批注图片，不记录分数。</p>
    </div>
  </div>
</template>

<script setup lang="ts">
import type { GradingType } from '@/composables/useHomework'

defineProps<{ disabled: boolean }>()
const gradingType = defineModel<GradingType>('gradingType', { required: true })
const maxScore = defineModel<number>('maxScore', { required: true })
// WebKit does not always focus a radio on tap. Keep arrow navigation on the selected option.
function focusOption(event: MouseEvent) {
  if (event.currentTarget instanceof HTMLInputElement) event.currentTarget.focus({ preventScroll: true })
}

const gradingOptions: { value: GradingType; label: string }[] = [
  { value: 'Percentage', label: '正确率' },
  { value: 'Points', label: '分数制' },
  { value: 'CommentOnly', label: '不计分' },
]
</script>

<style scoped>
.grading-options {
  display: grid;
  grid-template-columns: repeat(3, minmax(0, 1fr));
  gap: 8px;
}

.grading-option {
  position: relative;
  padding: 9px 8px;
  border: 1px solid var(--color-border);
  border-radius: var(--radius-sm);
  background: var(--color-surface);
  color: var(--color-text-secondary);
  font-size: 13px;
  text-align: center;
  cursor: pointer;
  transition: border-color 0.2s var(--ease-out-quart), background-color 0.2s var(--ease-out-quart), color 0.2s var(--ease-out-quart);
}

.grading-option:hover {
  border-color: var(--color-border-hover);
}

.grading-option.active {
  border-color: var(--color-brand);
  background: color-mix(in srgb, var(--color-brand) 7%, var(--color-surface-elevated));
  color: var(--color-text-primary);
  font-weight: 600;
}

.grading-option input {
  position: absolute;
  inset: 0;
  width: 100%;
  height: 100%;
  margin: 0;
  opacity: 0;
  cursor: inherit;
}

.grading-details {
  display: grid;
  margin-top: 12px;
}

/* Retain every panel's intrinsic height so switching cannot move the scroll boundary. */
.grading-detail {
  grid-area: 1 / 1;
  align-self: center;
  margin: 0;
  visibility: hidden;
}

.grading-detail.active {
  visibility: visible;
}

.grading-hint {
  color: var(--color-text-secondary);
  font-size: 13px;
  line-height: 1.7;
}

.max-score-field {
  display: grid;
  grid-template-columns: auto minmax(0, 150px) auto;
  align-items: center;
  gap: 8px;
  color: var(--color-text-secondary);
  font-size: 13px;
}
</style>
