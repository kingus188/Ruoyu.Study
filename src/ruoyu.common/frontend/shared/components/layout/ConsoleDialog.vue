<template>
  <Teleport to="body">
    <Transition name="cx-dialog">
      <div v-if="open" class="cx-overlay" @mousedown.self="closeOnOverlay && close()">
        <section
          ref="panel"
          class="cx-dialog"
          :style="{ maxWidth: width }"
          role="dialog"
          aria-modal="true"
          :aria-label="title"
          tabindex="-1"
          @keydown.esc="close"
          @keydown.tab="trapTab"
        >
          <header class="cx-dialog-head">
            <h2 class="dialog-title">{{ title }}</h2>
            <div v-if="$slots.tools" class="cx-dialog-tools"><slot name="tools" /></div>
            <CloseButton variant="quiet" aria-label="关闭" :disabled="locked" @click="close" />
          </header>
          <div class="cx-dialog-body" :class="{ 'is-flush': flush }">
            <slot />
          </div>
          <footer v-if="$slots.footer" class="cx-dialog-foot" :class="{ 'is-flush': flush }">
            <slot name="footer" />
          </footer>
        </section>
      </div>
    </Transition>
  </Teleport>
</template>

<script setup lang="ts">
import CloseButton from '../common/CloseButton.vue'
import { nextTick, ref, watch } from 'vue'

const props = withDefaults(defineProps<{
  open: boolean
  title: string
  width?: string
  /** While true, the dialog stays open (a save is in flight). */
  locked?: boolean
  /** A click on the backdrop closes the dialog. Off by default so a form is never lost by a stray click. */
  closeOnOverlay?: boolean
  /** Lets the content reach the dialog's edges and scroll its own parts. */
  flush?: boolean
}>(), { width: '520px', locked: false, closeOnOverlay: false, flush: false })

const emit = defineEmits<{ close: [] }>()
const panel = ref<HTMLElement | null>(null)
let opener: HTMLElement | null = null

// Focus moves into the dialog on open and back to what opened it on close.
watch(() => props.open, async (open) => {
  if (!open) {
    opener?.focus()
    opener = null
    return
  }
  opener = document.activeElement instanceof HTMLElement ? document.activeElement : null
  await nextTick()
  panel.value?.focus()
})

const FOCUSABLE = 'a[href], button:not([disabled]), input:not([disabled]), select:not([disabled]), textarea:not([disabled]), [tabindex]:not([tabindex="-1"])'

/** Keeps Tab and Shift+Tab inside the dialog. */
function trapTab(event: KeyboardEvent) {
  const items = [...(panel.value?.querySelectorAll<HTMLElement>(FOCUSABLE) ?? [])]
  if (items.length === 0) {
    event.preventDefault()
    return
  }
  const first = items[0]
  const last = items[items.length - 1]
  const active = document.activeElement
  if (event.shiftKey && (active === first || active === panel.value)) {
    event.preventDefault()
    last.focus()
  } else if (!event.shiftKey && active === last) {
    event.preventDefault()
    first.focus()
  }
}

function close() {
  if (!props.locked) emit('close')
}
</script>

<style scoped>
.cx-overlay {
  position: fixed;
  inset: 0;
  z-index: 100;
  display: grid;
  place-items: center;
  padding: 16px;
  background: var(--color-overlay);
  backdrop-filter: blur(3px);
  -webkit-backdrop-filter: blur(3px);
}

.cx-dialog {
  display: flex;
  flex-direction: column;
  width: 100%;
  max-height: calc(100dvh - 32px);
  border: 1px solid var(--color-border);
  border-radius: var(--radius-xl);
  background: var(--color-surface-elevated);
  box-shadow: var(--shadow-elevated), 0 2px 8px rgba(24, 34, 28, 0.06);
  outline: none;
  overflow: hidden;
}

.cx-dialog-head {
  display: flex;
  align-items: center;
  justify-content: space-between;
  gap: 12px;
  padding: 6px 8px 6px 22px;
  border-bottom: 1px solid var(--color-border-subtle);
}

.cx-dialog-body {
  padding: 20px 22px;
  overflow-y: auto;
  overscroll-behavior: contain;
  font-size: 14px;
  line-height: 1.7;
}

.cx-dialog-body.is-flush {
  padding: 0;
  overflow: hidden;
}

.cx-dialog-tools {
  display: flex;
  align-items: center;
  gap: 4px;
  margin-left: auto;
}

.cx-dialog-foot {
  display: flex;
  justify-content: flex-end;
  gap: 10px;
  padding: 12px 18px;
  border-top: 1px solid var(--color-border-subtle);
  background: color-mix(in srgb, var(--paper) 45%, var(--paper-high));
}

.cx-dialog-enter-active,
.cx-dialog-leave-active {
  transition: opacity 0.2s ease;
}

.cx-dialog-enter-active .cx-dialog,
.cx-dialog-leave-active .cx-dialog {
  transition: transform 0.28s var(--ease-out-expo), opacity 0.2s ease;
}

.cx-dialog-enter-from,
.cx-dialog-leave-to {
  opacity: 0;
}

.cx-dialog-enter-from .cx-dialog,
.cx-dialog-leave-to .cx-dialog {
  opacity: 0;
  transform: translateY(12px) scale(0.98);
}

/* Phones: a bottom sheet with thumb-sized actions. */
@media (max-width: 640px) {
  .cx-overlay {
    place-items: end stretch;
    padding: 0;
  }

  .cx-dialog {
    max-width: none !important;
    max-height: calc(100dvh - 24px);
    border-bottom: 0;
    border-radius: var(--radius-xl) var(--radius-xl) 0 0;
  }

  .cx-dialog-head {
    padding-left: 18px;
  }

  .cx-dialog-body {
    padding: 16px 18px;
  }

  .cx-dialog-body.is-flush {
    padding: 0;
  }

  .cx-dialog-foot.is-flush {
    flex-wrap: wrap;
  }

  .cx-dialog-foot {
    padding: 12px 16px calc(12px + env(safe-area-inset-bottom));
  }

  .cx-dialog-foot :deep(.cx-btn) {
    flex: 1;
    height: 42px;
  }

  .cx-dialog-enter-from .cx-dialog,
  .cx-dialog-leave-to .cx-dialog {
    transform: translateY(40px);
  }
}

@media (prefers-reduced-motion: reduce) {
  .cx-dialog-enter-active,
  .cx-dialog-leave-active,
  .cx-dialog-enter-active .cx-dialog,
  .cx-dialog-leave-active .cx-dialog {
    transition: none;
  }
}
</style>
