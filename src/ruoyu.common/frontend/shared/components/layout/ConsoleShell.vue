<template>
  <div class="console">
    <header class="console-bar">
      <div class="console-brand">
        <span class="console-seal" aria-hidden="true">若</span>
        <span class="console-name">若愚智库</span>
        <span class="console-tag">{{ portalName }} · 管理端</span>
      </div>
      <div v-if="state === 'authenticated'" class="console-account">
        <span class="console-admin">{{ displayName || '管理员' }}</span>
        <button type="button" class="console-btn console-btn-ghost" :disabled="busy" @click="logout">
          {{ busy ? '正在退出…' : '退出登录' }}
        </button>
      </div>
    </header>

    <main class="console-main">
      <p v-if="notice" class="console-notice" role="status">{{ notice }}</p>
      <PortalUpdateNotice :blocked="busy || state === 'loading'" />

      <section v-if="state === 'loading'" class="console-card console-quiet" aria-busy="true">正在确认登录状态…</section>

      <section v-else-if="state === 'error'" class="console-card">
        <p class="console-copy">暂时无法连接管理端服务。</p>
        <button type="button" class="console-btn" @click="refresh">重试</button>
      </section>

      <section v-else-if="state !== 'authenticated'" class="console-card">
        <p class="console-overline">ADMIN CONSOLE · {{ portalName }}</p>
        <h1 class="console-title">管理端</h1>
        <p class="console-copy">仅限平台管理员使用，请用若愚统一认证（SignaCore）的管理员账号登录。</p>
        <p v-if="state === 'expired'" class="console-copy console-warn">登录已过期，请重新登录。</p>
        <button type="button" class="console-btn" :disabled="busy" :aria-busy="busy" @click="signIn">
          {{ busy ? '正在跳转…' : '以管理员身份登录' }}
        </button>
      </section>

      <slot v-else :fetch="fetch" :expire="expire" />
    </main>
  </div>
</template>

<script setup lang="ts">
import { onMounted } from 'vue'
import PortalUpdateNotice from './PortalUpdateNotice.vue'
import { useConsoleSession } from '@shared/composables/useConsoleSession'

const props = defineProps<{
  /** The Portal the console administers, for example 学生门户. */
  portalName: string
  /** The console page's own path; sign-in lands back here. */
  landingPath: string
  /** Prefix in front of `/api/console`, for a Portal served under a sub-path. */
  apiBase?: string
}>()

const { state, displayName, notice, busy, refresh, signIn, logout, expire, fetch } =
  useConsoleSession({ landingPath: props.landingPath, apiBase: props.apiBase })

onMounted(refresh)
</script>

<style scoped>
.console {
  min-height: 100vh;
  min-height: 100dvh;
  background: var(--color-surface);
  color: var(--color-text-primary);
  font-family: var(--font-sans);
}

.console-bar {
  display: flex;
  align-items: center;
  justify-content: space-between;
  gap: 16px;
  padding: 14px 24px;
  border-bottom: 1px solid var(--color-border);
  background: var(--color-surface-elevated);
}

.console-brand,
.console-account {
  display: flex;
  align-items: center;
  gap: 10px;
  min-width: 0;
}

.console-seal {
  width: 28px;
  height: 28px;
  display: grid;
  place-items: center;
  border: 1px solid color-mix(in srgb, var(--seal) 55%, transparent);
  border-radius: 6px;
  color: var(--seal);
  font-family: var(--font-display);
  font-size: 14px;
}

.console-name {
  font-family: var(--font-display);
  font-size: 16px;
  white-space: nowrap;
}

.console-tag,
.console-admin {
  overflow: hidden;
  color: var(--color-text-tertiary);
  font-size: 13px;
  text-overflow: ellipsis;
  white-space: nowrap;
}

.console-main {
  width: min(960px, 100%);
  margin: 0 auto;
  padding: 32px 24px 48px;
}

.console-card {
  width: min(560px, 100%);
  margin: 0 auto;
  padding: 32px 28px;
  border: 1px solid var(--color-border);
  border-radius: var(--radius-xl);
  background: var(--color-surface-elevated);
}

.console-quiet {
  color: var(--color-text-tertiary);
  font-size: 14px;
}

.console-overline {
  font-family: var(--font-mono);
  font-size: 10px;
  letter-spacing: 0.16em;
  color: var(--color-text-muted);
}

.console-title {
  margin-top: 14px;
  font-family: var(--font-display);
  font-size: 32px;
  font-weight: 500;
}

.console-copy {
  margin-top: 12px;
  color: var(--color-text-secondary);
  font-size: 14px;
  line-height: 1.8;
}

.console-warn {
  color: var(--color-accent-orange);
}

.console-notice {
  width: min(560px, 100%);
  margin: 0 auto 16px;
  padding: 10px 14px;
  border: 1px solid var(--color-accent-yellow-border);
  border-radius: var(--radius-sm);
  background: var(--color-accent-yellow-bg);
  color: var(--color-accent-yellow);
  font-size: 13px;
}

.console-btn {
  height: 40px;
  margin-top: 22px;
  padding: 0 18px;
  border: 1px solid var(--color-brand);
  border-radius: var(--radius-sm);
  background: var(--color-brand);
  color: var(--paper-high);
  font-size: 14px;
  cursor: pointer;
}

.console-btn:hover:not(:disabled) {
  background: var(--color-brand-light);
}

.console-btn:disabled {
  cursor: progress;
  opacity: 0.72;
}

.console-btn-ghost {
  height: 32px;
  margin-top: 0;
  padding: 0 12px;
  background: transparent;
  color: var(--color-brand);
  font-size: 13px;
}

.console-btn-ghost:hover:not(:disabled) {
  background: var(--color-surface-subtle);
}

@media (max-width: 640px) {
  .console-bar {
    padding: 12px 16px;
  }

  .console-tag {
    display: none;
  }

  .console-main {
    padding: 20px 16px 32px;
  }

  .console-card {
    padding: 24px 20px;
  }
}
</style>
