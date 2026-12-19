<template>
  <Teleport to="body">
    <dialog
      ref="surface"
      class="rp rp-dialog"
      :class="{ panel }"
      @cancel.prevent="emit('close')"
      :aria-label="title"
    >
      <header class="rp-row">
        <button type="button" @click="emit('close')">← 返回</button>
        <h2 class="dialog-title">{{ title }}</h2>
        <slot name="actions" />
      </header>
      <main><slot /></main>
    </dialog>
  </Teleport>
</template>
<script setup lang="ts">
import { ref, onMounted, onBeforeUnmount } from 'vue'
defineProps<{ title: string; panel?: boolean }>()
const emit = defineEmits<{ close: [] }>()
const surface = ref<HTMLDialogElement>()
onMounted(() => surface.value?.showModal())
onBeforeUnmount(() => surface.value?.close())
</script>
<style src="./practice.css"></style>
