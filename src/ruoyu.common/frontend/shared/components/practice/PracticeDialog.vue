<template>
  <Teleport to="body">
    <dialog
      ref="surface"
      class="rp-dialog"
      :class="{ panel, sheet }"
      :aria-label="title"
      @keydown="emit('keydown', $event)"
      @cancel.prevent="ask ? answer(false) : emit('close')"
    >
      <header>
        <RizhiLandscape
          v-if="landscape && skin === 'rizhi'"
          :tone="landscape"
          :width="360"
          :height="95"
          :sun-x="270"
          class="rp-landscape"
        />
        <div class="rp rp-wrap rp-row">
          <button v-if="!sheet" class="rp-flat rp-back" @click="emit('close')" :aria-label="back">
            <PracticeIcon name="back" />{{ back }}
          </button>
          <h2 class="dialog-title rp-grow">{{ title }}</h2>
          <slot name="actions" />
          <CloseButton v-if="sheet" variant="quiet" aria-label="关闭" @click="emit('close')" />
        </div>
      </header>
      <main ref="body">
        <div class="rp rp-wrap rp-stack"><slot /></div>
      </main>
      <footer v-if="$slots.footer">
        <div class="rp rp-wrap rp-row"><slot name="footer" /></div>
      </footer>
      <ConfirmDialog
        :confirm-btn-class="ask?.primary ? 'primary' : ''"
        :icon="ask?.primary ? 'info' : 'warning'"
        inline
        managed-focus
        :visible="!!ask"
        :title="ask?.title || ''"
        :description="ask?.description || ''"
        :confirm-text="ask?.action"
        @cancel="answer(false)"
        @confirm="answer(true)"
      >
        <template #extra><slot name="confirm-extra" /></template>
      </ConfirmDialog>
    </dialog>
  </Teleport>
</template>
<script setup lang="ts">
import { ref, onMounted, onBeforeUnmount } from 'vue'
import CloseButton from '../common/CloseButton.vue'
import ConfirmDialog from '../common/ConfirmDialog.vue'
import { usePortalSkin } from '@shared/composables/usePortalSkin'
import RizhiLandscape from '../layout/RizhiLandscape.vue'
import PracticeIcon from './PracticeIcon.vue'
const { skin } = usePortalSkin()
withDefaults(defineProps<{ title: string; panel?: boolean; sheet?: boolean; back?: string; landscape?: 'qing' | 'dai' }>(), {
  back: '返回',
})
const emit = defineEmits<{ close: []; keydown: [KeyboardEvent] }>()
const surface = ref<HTMLDialogElement>()
const body = ref<HTMLElement>()
const ask = ref<{
  title: string
  description: string
  action: string
  primary: boolean
  resolve: (yes: boolean) => void
}>()
function answer(yes: boolean) {
  ask.value?.resolve(yes)
  ask.value = undefined
}
function confirmAction(title: string, description: string, action: string, primary = false) {
  return new Promise<boolean>((resolve) => {
    ask.value = { title, description, action, primary, resolve }
  })
}
defineExpose({ confirmAction, top: () => body.value?.scrollTo(0, 0) })
onMounted(() => surface.value?.showModal())
onBeforeUnmount(() => {
  answer(false)
  surface.value?.close()
})
</script>
<style src="./practice.css"></style>
