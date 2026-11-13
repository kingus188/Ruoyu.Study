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
          <span class="nudge-grab" aria-hidden="true"></span>
          <header class="nudge-head">
            <span class="nudge-avatar" aria-hidden="true">{{ sheet.request.studentName.slice(0, 1) }}</span>
            <div class="nudge-title">
              <h2>提醒{{ sheet.request.studentName }}</h2>
              <p v-if="kindLabel">{{ kindLabel }}提醒</p>
            </div>
            <CloseButton variant="default" aria-label="关闭" @click="closeSheet" />
          </header>

          <!-- One element holds the whole text, so a long-press selection still copies the full link. -->
          <p class="nudge-text">
            <span class="nudge-message">{{ parts.message }}</span>
            <span v-if="parts.link" class="nudge-link">
              <svg viewBox="0 0 24 24" aria-hidden="true"><path d="M10 13a5 5 0 0 0 7.5.5l3-3a5 5 0 0 0-7-7l-1.7 1.7"/><path d="M14 11a5 5 0 0 0-7.5-.5l-3 3a5 5 0 0 0 7 7l1.7-1.7"/></svg>
              <span class="nudge-url">{{ parts.link }}</span>
            </span>
          </p>

          <p v-if="sheet.context.environment === 'wechat'" class="nudge-hint">
            <svg viewBox="0 0 24 24" aria-hidden="true"><circle cx="12" cy="12" r="9"/><path d="M12 11v5M12 8h.01"/></svg>
            复制后回到学生的微信聊天，粘贴发送
          </p>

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
import { computed, nextTick, ref, watch } from 'vue'
import CloseButton from '@shared/components/common/CloseButton.vue'
import { useNudge } from '@/composables/useNudge'
import { nudgeKindLabel, splitNudgeText } from '@/utils/nudge'

const { sheet, closeSheet, copyFromSheet, sendByWeChat, sendBySms, sendByShareSheet } = useNudge()
const panelRef = ref<HTMLElement | null>(null)
let returnFocus: HTMLElement | null = null

const kindLabel = computed(() => sheet.value ? nudgeKindLabel(sheet.value.request.key) : null)
const parts = computed(() => splitNudgeText(sheet.value?.request.text ?? ''))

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
.nudge-overlay { position: fixed; inset: 0; z-index: 60; display: flex; align-items: flex-end; justify-content: center; background: var(--color-overlay); }
.nudge-sheet { width: 100%; max-width: 520px; max-height: 85dvh; overflow-y: auto; box-sizing: border-box; padding: 8px 20px max(20px, env(safe-area-inset-bottom)); border-radius: var(--radius-xl) var(--radius-xl) 0 0; background: var(--color-surface-elevated); box-shadow: 0 -18px 48px -28px color-mix(in srgb, var(--color-text-primary) 45%, transparent); outline: none; }
.nudge-grab { display: block; width: 36px; height: 4px; margin: 0 auto 12px; border-radius: var(--radius-full); background: var(--color-border); }

.nudge-head { display: flex; align-items: center; gap: 12px; margin-bottom: 16px; }
.nudge-avatar { display: grid; flex: none; place-items: center; width: 40px; height: 40px; border-radius: 50%; background: var(--role-accent-soft, var(--color-surface-subtle)); font-family: var(--font-display); font-size: 17px; font-weight: 600; color: var(--color-brand); }
.nudge-title { flex: 1; min-width: 0; }
.nudge-title h2 { margin: 0; overflow: hidden; font-size: 17px; font-weight: 600; line-height: 1.3; color: var(--color-text-primary); white-space: nowrap; text-overflow: ellipsis; }
.nudge-title p { margin: 2px 0 0; font-size: 12.5px; color: var(--color-text-tertiary); }
.nudge-head :deep(.close-btn) { position: static; flex: none; width: 40px; height: 40px; }

/* A chat bubble: the sentence reads first, the link sits underneath on one shortened line. */
.nudge-text { display: flex; flex-direction: column; gap: 10px; margin: 0 0 16px; padding: 14px 16px; border: 1px solid color-mix(in srgb, var(--color-brand) 14%, transparent); border-radius: var(--radius-lg) var(--radius-lg) var(--radius-lg) 4px; background: var(--role-accent-soft, var(--color-surface-subtle)); color: var(--color-text-primary); font-size: 15px; line-height: 1.65; overflow-wrap: anywhere; user-select: text; -webkit-user-select: text; }
.nudge-link { display: flex; align-items: center; gap: 6px; min-width: 0; padding: 7px 10px; border-radius: var(--radius-sm); background: var(--color-surface-elevated); font-size: 12.5px; line-height: 1.4; color: var(--color-brand); }
.nudge-link svg { flex: none; width: 14px; height: 14px; fill: none; stroke: currentColor; stroke-width: 2; stroke-linecap: round; stroke-linejoin: round; }
.nudge-url { min-width: 0; overflow: hidden; white-space: nowrap; text-overflow: ellipsis; }

.nudge-hint { display: flex; align-items: flex-start; gap: 6px; margin: -4px 0 14px; color: var(--color-text-tertiary); font-size: 13px; line-height: 1.5; }
.nudge-hint svg { flex: none; width: 15px; height: 15px; margin-top: 2px; fill: none; stroke: currentColor; stroke-width: 1.8; stroke-linecap: round; stroke-linejoin: round; }

/* The primary action takes the full width; the others share the row below as icon tiles. */
.nudge-actions { display: flex; flex-wrap: wrap; gap: 8px; }
.nudge-action { display: flex; flex: 1 1 0; flex-direction: column; align-items: center; justify-content: center; gap: 4px; min-width: 0; min-height: 64px; padding: 8px 6px; border: 1px solid var(--color-border); border-radius: var(--radius-md); background: var(--color-surface-elevated); font: inherit; font-size: 13px; font-weight: 600; color: var(--color-text-secondary); cursor: pointer; transition: transform .15s var(--ease-out-quart), background .15s var(--ease-out-quart), border-color .15s var(--ease-out-quart); -webkit-tap-highlight-color: transparent; }
.nudge-action svg { width: 20px; height: 20px; fill: none; stroke: currentColor; stroke-width: 1.8; stroke-linecap: round; stroke-linejoin: round; }
.nudge-action:active { transform: scale(.97); background: var(--color-surface-subtle); }
.nudge-action:focus-visible { outline: 2px solid var(--color-brand); outline-offset: 2px; }
.nudge-action.primary { flex-basis: 100%; flex-direction: row; gap: 8px; min-height: 50px; border-color: var(--color-brand); background: var(--color-brand); font-size: 16px; color: var(--color-surface-elevated); box-shadow: 0 8px 18px -12px color-mix(in srgb, var(--color-brand) 80%, transparent); }
.nudge-action.primary svg { width: 19px; height: 19px; }
.nudge-action.primary:active { background: var(--color-brand-light); }
@media (hover: hover) {
  .nudge-action:hover { border-color: var(--color-border-hover); }
  .nudge-action.primary:hover { background: var(--color-brand-light); }
}

/* Wider screens (tablets, or a computer whose copy failed) get a floating card instead of an edge-to-edge sheet. */
@media (min-width: 560px) {
  .nudge-overlay { align-items: center; padding: 24px; }
  .nudge-sheet { padding-top: 20px; border-radius: var(--radius-xl); box-shadow: var(--shadow-elevated); }
  .nudge-grab { display: none; }
}

.nudge-sheet-enter-active, .nudge-sheet-leave-active { transition: opacity .2s var(--ease-out-quart); }
.nudge-sheet-enter-active .nudge-sheet, .nudge-sheet-leave-active .nudge-sheet { transition: transform .28s var(--ease-out-expo); }
.nudge-sheet-enter-from, .nudge-sheet-leave-to { opacity: 0; }
.nudge-sheet-enter-from .nudge-sheet, .nudge-sheet-leave-to .nudge-sheet { transform: translateY(32px); }
@media (prefers-reduced-motion: reduce) {
  .nudge-sheet-enter-active, .nudge-sheet-leave-active, .nudge-sheet-enter-active .nudge-sheet, .nudge-sheet-leave-active .nudge-sheet { transition: none; }
  .nudge-action:active { transform: none; }
}
</style>
