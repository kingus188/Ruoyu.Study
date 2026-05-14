<template>
  <Teleport to="body">
    <Transition name="drawer-backdrop">
      <div v-if="visible" class="drawer-backdrop" @click.self="close">
        <Transition name="drawer-panel">
          <div v-if="visible" class="drawer-panel" :class="drawerClass" :style="{ maxWidth }">
            <div class="drawer-header">
              <slot name="header" />
            </div>
            <div class="drawer-content">
              <slot />
            </div>
          </div>
        </Transition>
      </div>
    </Transition>
  </Teleport>
</template>

<script setup lang="ts">
import { watch } from 'vue'

const props = defineProps<{
  visible: boolean
  maxWidth?: string
  drawerClass?: string
}>()

const emit = defineEmits<{
  close: []
}>()

const close = () => emit('close')

watch(() => props.visible, (val) => {
  if (val) {
    document.body.style.overflow = 'hidden'
  } else {
    document.body.style.overflow = ''
  }
})
</script>

<style scoped>
.drawer-backdrop {
  position: fixed;
  inset: 0;
  z-index: 1000;
  background: rgba(15, 23, 42, 0.35);
  backdrop-filter: blur(4px);
  -webkit-backdrop-filter: blur(4px);
  display: flex;
  justify-content: flex-end;
}

.drawer-panel {
  background: var(--color-surface);
  width: 100%;
  max-width: 100%;
  height: 100%;
  display: flex;
  flex-direction: column;
  box-shadow: -4px 0 24px rgba(15, 23, 42, 0.08);
  overflow: hidden;
}

.drawer-header {
  flex-shrink: 0;
  padding: 16px;
  display: flex;
  justify-content: flex-end;
  align-items: center;
}

.drawer-content {
  flex: 1;
  overflow-y: auto;
  overflow-x: hidden;
  -webkit-overflow-scrolling: touch;
  padding: 0 16px 32px;
  display: flex;
  flex-direction: column;
  align-items: center;
}

.drawer-backdrop-enter-active,
.drawer-backdrop-leave-active {
  transition: opacity 0.35s var(--ease-out-expo);
}

.drawer-backdrop-enter-from,
.drawer-backdrop-leave-to {
  opacity: 0;
}

.drawer-panel-enter-active {
  transition: transform 0.45s var(--ease-out-expo);
}

.drawer-panel-leave-active {
  transition: transform 0.35s var(--ease-out-quart);
}

.drawer-panel-enter-from,
.drawer-panel-leave-to {
  transform: translateX(100%);
}

@media (min-width: 768px) {
  .drawer-panel {
    border-radius: var(--radius-xl) 0 0 var(--radius-xl);
  }

  .drawer-content {
    padding: 0 24px 40px;
  }
}
</style>
