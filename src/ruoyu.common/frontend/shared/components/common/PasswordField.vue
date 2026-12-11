<template>
  <div class="password-field">
    <input
      v-bind="$attrs"
      :id="id"
      class="password-control"
      :type="revealed ? 'text' : 'password'"
      :value="modelValue"
      :autocomplete="autocomplete"
      :placeholder="placeholder"
      :disabled="disabled"
      autocapitalize="none"
      spellcheck="false"
      @input="updateValue"
    >
    <button
      type="button"
      class="password-toggle"
      :aria-label="toggleText"
      :title="toggleText"
      :aria-controls="id"
      :aria-pressed="revealed"
      :disabled="disabled"
      @click="toggle"
    >
      <svg v-if="revealed" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.7" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true">
        <path d="m3 3 18 18" />
        <path d="M10.6 5.2A10.7 10.7 0 0 1 12 5c5.5 0 9 7 9 7a17 17 0 0 1-2.1 3.2M6.3 6.3A17 17 0 0 0 3 12s3.5 7 9 7a9.8 9.8 0 0 0 4-.8" />
        <path d="M9.9 9.9a3 3 0 0 0 4.2 4.2" />
      </svg>
      <svg v-else viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.7" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true">
        <path d="M3 12s3.5-7 9-7 9 7 9 7-3.5 7-9 7-9-7-9-7Z" />
        <circle cx="12" cy="12" r="3" />
      </svg>
    </button>
  </div>
</template>

<script setup lang="ts">
import { computed, ref, watch } from 'vue'

defineOptions({ inheritAttrs: false })

const props = withDefaults(defineProps<{
  id: string
  modelValue?: string
  autocomplete?: string
  placeholder?: string
  disabled?: boolean
  toggleLabel?: string
}>(), {
  modelValue: '',
  autocomplete: 'current-password',
  placeholder: '',
  disabled: false,
  toggleLabel: '密码',
})

const emit = defineEmits<{ 'update:modelValue': [value: string] }>()
const revealed = ref(false)
const toggleText = computed(() => `${revealed.value ? '隐藏' : '显示'}${props.toggleLabel}`)

watch(() => [props.modelValue, props.disabled, props.id], ([value, disabled, id], previous) => {
  if (!value || disabled || id !== previous?.[2]) revealed.value = false
}, { flush: 'sync' })

const toggle = () => {
  if (!props.disabled) revealed.value = !revealed.value
}
const updateValue = (event: Event) => {
  emit('update:modelValue', (event.target as HTMLInputElement).value)
}
</script>

<style scoped>
.password-field {
  position: relative;
  width: 100%;
}

.password-field .password-control {
  display: block;
  width: 100%;
  height: 48px;
  min-width: 0;
  padding: 0 54px 0 16px;
  border: 1px solid var(--color-border);
  border-radius: var(--radius-md);
  background: var(--color-surface);
  color: var(--color-text-primary);
  font: inherit;
  font-size: 15px;
  line-height: 1.5;
  outline: none;
  transition: border-color 0.2s var(--ease-out-quart), background-color 0.2s var(--ease-out-quart), box-shadow 0.2s var(--ease-out-quart);
}

.password-field .password-control:focus {
  border-color: var(--color-brand);
  background: var(--color-surface-elevated);
  box-shadow: 0 0 0 3px color-mix(in srgb, var(--color-brand) 14%, transparent);
}

.password-field .password-control:disabled {
  background: var(--color-surface-subtle);
  color: var(--color-text-tertiary);
  cursor: not-allowed;
}

.password-field input::-ms-reveal {
  display: none;
}

.password-toggle {
  position: absolute;
  top: 50%;
  right: 4px;
  display: grid;
  place-items: center;
  width: 40px;
  height: 40px;
  padding: 0;
  border: 0;
  border-radius: var(--radius-full);
  background: transparent;
  color: var(--color-text-tertiary);
  cursor: pointer;
  transform: translateY(-50%);
  transition: color 0.2s var(--ease-out-quart), background-color 0.2s var(--ease-out-quart);
}

.password-toggle svg {
  width: 19px;
  height: 19px;
}

.password-toggle:focus-visible {
  outline: 2px solid var(--color-brand);
  outline-offset: -1px;
}

.password-toggle:disabled {
  opacity: 0.45;
  cursor: not-allowed;
}

@media (hover: hover) {
  .password-toggle:hover:not(:disabled) {
    background: color-mix(in srgb, var(--color-brand) 8%, transparent);
    color: var(--color-brand);
  }
}

@media (hover: none), (pointer: coarse) {
  .password-toggle {
    width: 44px;
    height: 44px;
  }
}

@media (prefers-reduced-motion: reduce) {
  .password-control, .password-toggle { transition: none; }
}
</style>
