<template>
  <Teleport to="body">
    <dialog
      ref="surface"
      class="rp-dialog"
      :class="{ panel, sheet }"
      :aria-label="title"
      @keydown="!ask && emit('keydown', $event)"
      @cancel.prevent="stepBack"
      @close.self="reopen"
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
          <button v-if="!sheet" class="rp-back ip-back" :aria-disabled="locked || undefined" @click="!locked && emit('close', false)" :aria-label="back">{{ back }}</button>
          <!-- Takes the first focus, so a screen opens on its name and not with 返回 outlined. -->
          <h2 class="dialog-title rp-grow" tabindex="-1" autofocus>{{ title }}</h2>
          <slot name="actions" />
          <CloseButton v-if="sheet" variant="quiet" aria-label="关闭" @click="emit('close', false)" />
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
import { nextTick, ref, onMounted, onBeforeUnmount } from 'vue'
import CloseButton from '../common/CloseButton.vue'
import ConfirmDialog from '../common/ConfirmDialog.vue'
import { useBackClose } from '@shared/composables/useBackClose'
import { usePortalSkin } from '@shared/composables/usePortalSkin'
import RizhiLandscape from '../layout/RizhiLandscape.vue'
const { skin } = usePortalSkin()
withDefaults(defineProps<{ title: string; panel?: boolean; sheet?: boolean; back?: string; locked?: boolean; landscape?: 'qing' | 'dai' }>(), {
  back: '返回',
})
/** `close` carries whether Escape or the system back gesture asked, rather than a button. */
const emit = defineEmits<{ close: [dismissed: boolean]; keydown: [KeyboardEvent] }>()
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
/** Escape and Back: a question on top is declined first. */
function stepBack() {
  if (ask.value) answer(false)
  else emit('close', true)
}
useBackClose(ref(true), stepBack)
function confirmAction(title: string, description: string, action: string, primary = false) {
  return new Promise<boolean>((resolve) => {
    ask.value = { title, description, action, primary, resolve }
  })
}
defineExpose({ confirmAction, top: () => body.value?.scrollTo(0, 0) })
/** A browser may close the dialog itself on a repeated Escape or back gesture; its owner still decides. */
async function reopen() {
  emit('close', true)
  await nextTick()
  if (surface.value?.isConnected && !surface.value.open) surface.value.showModal()
}
onMounted(() => surface.value?.showModal())
onBeforeUnmount(() => {
  answer(false)
  surface.value?.close()
})
</script>
<style src="./practice.css"></style>
