<template>
  <div class="ip-page">
    <section v-if="state === 'failed'" class="ip-panel workspace-failed" role="alert">
      <h2>页面内容加载失败</h2>
      <p>请检查网络后刷新页面，登录状态会保留。</p>
      <button type="button" @click="reload">刷新页面</button>
    </section>
    <p v-else class="workspace-loading" role="status">正在加载…</p>
  </div>
</template>

<script setup lang="ts">
import type { WorkspaceState } from '../../composables/useWorkspace'

defineProps<{ state: WorkspaceState }>()

// A browser may remember a failed module, and a release may have replaced the file: only a reload recovers from both.
const reload = () => window.location.reload()
</script>

<style scoped>
.workspace-failed { width: 100%; max-width: 32rem; margin-inline: auto; padding: 24px; }
.workspace-failed h2 { font-size: 20px; }
.workspace-failed p { margin: 12px 0 20px; color: var(--color-text-secondary); }
.workspace-failed button {
  min-height: 40px;
  padding: 0 16px;
  border: 1px solid var(--color-brand);
  border-radius: var(--radius-md);
  background: var(--color-brand);
  color: var(--paper-high);
  cursor: pointer;
}
.workspace-failed button:focus-visible { outline: 2px solid var(--color-brand); outline-offset: 2px; }

/* Usually the chunk is already there; say something only when it is not. */
.workspace-loading {
  padding: 48px 0;
  color: var(--color-text-tertiary);
  font-size: 14px;
  text-align: center;
  animation: workspace-loading 0.2s 0.4s both;
}

@keyframes workspace-loading { from { opacity: 0; } }
</style>
