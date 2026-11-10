<template>
  <Teleport to="body">
    <Transition name="nudge-sheet">
      <div v-if="sheet" class="nudge-overlay" @click="closeSheet">
        <section
          ref="panelRef"
          class="nudge-sheet"
          role="dialog"
          aria-modal="true"
          :aria-label="`提醒${sheet.request.studentName}`"
          tabindex="-1"
          @click.stop
          @keydown.esc="closeSheet"
        >
          <header class="nudge-head">
            <h2>提醒{{ sheet.request.studentName }}</h2>
            <CloseButton variant="default" aria-label="关闭" @click="closeSheet" />
          </header>
          <p class="nudge-text">{{ sheet.request.text }}</p>
          <p v-if="sheet.context.environment === 'wechat'" class="nudge-hint">复制后回到学生的微信聊天，粘贴发送</p>
          <div class="nudge-actions">
            <template v-if="sheet.context.environment === 'mobile'">
              <button type="button" class="nudge-action primary" @click="sendByWeChat">
                <svg viewBox="0 0 24 24" aria-hidden="true"><path d="M8.5 4C4.9 4 2 6.4 2 9.4c0 1.7.9 3.2 2.4 4.2L4 16l2.6-1.3c.6.2 1.2.3 1.9.3"/><path d="M15.5 9c-3.6 0-6.5 2.4-6.5 5.3s2.9 5.3 6.5 5.3c.7 0 1.3-.1 1.9-.3L20 20.6l-.4-2.4c1.5-1 2.4-2.4 2.4-3.9C22 11.4 19.1 9 15.5 9Z"/></svg>
                发微信
              </button>
              <button type="button" class="nudge-action" @click="sendBySms">
                <svg viewBox="0 0 24 24" aria-hidden="true"><path d="M21 12a8 8 0 0 1-11.6 7.1L4 20l1-4.6A8 8 0 1 1 21 12Z"/></svg>
                {{ sheet.context.platform === 'ios' ? '发信息' : '发短信' }}
              </button>
              <button v-if="sheet.context.canShare" type="button" class="nudge-action" @click="sendByShareSheet">
                <svg viewBox="0 0 24 24" aria-hidden="true"><path d="M12 15V3"/><path d="m7 8 5-5 5 5"/><path d="M5 12v7a2 2 0 0 0 2 2h10a2 2 0 0 0 2-2v-7"/></svg>
                更多
              </button>
            </template>
            <button type="button" class="nudge-action" :class="{ primary: sheet.context.environment !== 'mobile' }" @click="copyFromSheet">
              <svg viewBox="0 0 24 24" aria-hidden="true"><rect x="9" y="9" width="12" height="12" rx="2"/><path d="M5 15V5a2 2 0 0 1 2-2h10"/></svg>
              复制文案
            </button>
          </div>
        </section>
      </div>
    </Transition>
  </Teleport>
</template>

<script setup lang="ts">
import { nextTick, ref, watch } from 'vue'
import CloseButton from '@shared/components/common/CloseButton.vue'
import { useNudge } from '@/composables/useNudge'

const { sheet, closeSheet, copyFromSheet, sendByWeChat, sendBySms, sendByShareSheet } = useNudge()
const panelRef = ref<HTMLElement | null>(null)
let returnFocus: HTMLElement | null = null

watch(() => !!sheet.value, (open) => {
  if (open) {
    returnFocus = document.activeElement as HTMLElement | null
    nextTick(() => panelRef.value?.focus({ preventScroll: true }))
  } else {
    returnFocus?.focus?.({ preventScroll: true })
    returnFocus = null
  }
})
</script>

<style scoped>
.nudge-overlay { position: fixed; inset: 0; z-index: 60; display: flex; align-items: flex-end; justify-content: center; background: color-mix(in srgb, var(--color-text-primary) 32%, transparent); }
.nudge-sheet { width: 100%; max-width: 520px; max-height: 85dvh; overflow-y: auto; box-sizing: border-box; padding: 16px 18px max(18px, env(safe-area-inset-bottom)); border-radius: var(--radius-lg) var(--radius-lg) 0 0; background: var(--color-surface-elevated); box-shadow: var(--shadow-rest); outline: none; }
.nudge-head { display: flex; align-items: center; justify-content: space-between; gap: 12px; margin-bottom: 10px; }
.nudge-head :deep(.close-btn) { position: static; flex: none; width: 40px; height: 40px; }
.nudge-head h2 { margin: 0; font-size: 16px; font-weight: 600; color: var(--color-text-primary); }
.nudge-text { margin: 0 0 14px; padding: 12px; border-radius: var(--radius-md); background: var(--color-surface-subtle); color: var(--color-text-secondary); font-size: 14px; line-height: 1.7; overflow-wrap: anywhere; user-select: text; -webkit-user-select: text; }
.nudge-hint { margin: -6px 0 14px; color: var(--color-text-tertiary); font-size: 13px; line-height: 1.6; }
.nudge-actions { display: grid; grid-template-columns: minmax(0, 1fr); gap: 8px; }
.nudge-action { display: flex; align-items: center; justify-content: center; gap: 8px; min-height: 48px; border: 1px solid var(--color-border); border-radius: var(--radius-md); background: var(--color-surface-elevated); font: inherit; font-size: 15px; font-weight: 600; color: var(--color-text-primary); cursor: pointer; }
.nudge-action:focus-visible { outline: 2px solid var(--color-brand); outline-offset: 2px; }
.nudge-action.primary { border-color: var(--color-brand); background: var(--color-brand); color: var(--color-surface-elevated); }
.nudge-action svg { width: 18px; height: 18px; fill: none; stroke: currentColor; stroke-width: 1.8; stroke-linecap: round; stroke-linejoin: round; }
.nudge-sheet-enter-active, .nudge-sheet-leave-active { transition: opacity .2s var(--ease-out-quart); }
.nudge-sheet-enter-active .nudge-sheet, .nudge-sheet-leave-active .nudge-sheet { transition: transform .25s var(--ease-out-quart); }
.nudge-sheet-enter-from, .nudge-sheet-leave-to { opacity: 0; }
.nudge-sheet-enter-from .nudge-sheet, .nudge-sheet-leave-to .nudge-sheet { transform: translateY(24px); }
@media (prefers-reduced-motion: reduce) {
  .nudge-sheet-enter-active, .nudge-sheet-leave-active, .nudge-sheet-enter-active .nudge-sheet, .nudge-sheet-leave-active .nudge-sheet { transition: none; }
}
</style>
