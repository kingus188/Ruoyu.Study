<template>
  <section class="login-landing">
    <span class="login-landing-seal">若</span>
    <p class="login-landing-overline">{{ overline }}</p>
    <h1>{{ title }}</h1>
    <p class="login-landing-copy">{{ description }}</p>
    <button
      type="button"
      class="login-landing-btn"
      :disabled="restoring"
      :aria-busy="restoring"
      @click="$emit('login')"
    >{{ restoring ? '正在恢复登录…' : buttonText }}</button>
    <p class="login-landing-foot" aria-live="polite">{{ restoring ? '检测到上次的登录，正在自动恢复' : '账号由学校或平台统一配置' }}</p>
  </section>
</template>

<script setup lang="ts">
withDefaults(defineProps<{
  overline: string
  title: string
  description: string
  buttonText?: string
  /** The Portal is renewing stored credentials; signing in again must wait for the outcome. */
  restoring?: boolean
}>(), {
  buttonText: '登录并继续',
  restoring: false,
})

defineEmits<{ login: [] }>()
</script>

<style scoped>
.login-landing {
  position: relative;
  width: min(560px, 100%);
  margin: auto;
  padding: 34px 28px 30px;
  overflow: hidden;
  border: 1px solid var(--color-border);
  border-radius: var(--radius-xl);
  background:
    radial-gradient(90% 120% at 100% 0%, color-mix(in srgb, var(--color-brand) 10%, transparent), transparent 58%),
    var(--color-surface-elevated);
}

.login-landing-seal {
  position: absolute;
  right: 25px;
  top: 24px;
  width: 42px;
  height: 42px;
  display: grid;
  place-items: center;
  border: 1px solid color-mix(in srgb, var(--seal) 55%, transparent);
  border-radius: 8px;
  color: var(--seal);
  font-family: var(--font-display);
  font-size: 20px;
  transform: rotate(4deg);
  opacity: 0.82;
}

.login-landing-overline {
  font-family: var(--font-mono);
  font-size: 9px;
  letter-spacing: 0.16em;
  color: var(--color-text-muted);
}

.login-landing h1 {
  max-width: 100%;
  margin-top: 20px;
  font-family: var(--font-display);
  font-size: clamp(28px, 4.5vw, 43px);
  line-height: 1.5;
  white-space: pre-line;
  font-weight: 500;
  letter-spacing: 0.04em;
  color: var(--color-text-primary);
  text-wrap: balance;
}

.login-landing-copy {
  max-width: 34ch;
  margin-top: 16px;
  color: var(--color-text-tertiary);
  font-size: 12.5px;
  line-height: 1.8;
  text-wrap: pretty;
}

.login-landing-btn {
  height: 42px;
  margin-top: 24px;
  padding: 0 20px;
  border: 1px solid var(--color-brand);
  border-radius: var(--radius-sm);
  background: var(--color-brand);
  color: var(--paper-high);
  font-size: 13px;
  font-weight: 500;
  cursor: pointer;
  transition: background 0.2s var(--ease-out-quart), transform 0.2s var(--ease-out-quart);
}

.login-landing-btn:hover:not(:disabled) {
  background: var(--color-brand-light);
}

.login-landing-btn:active:not(:disabled) {
  transform: translateY(1px);
}

.login-landing-btn:disabled {
  cursor: progress;
  opacity: 0.72;
}

.login-landing-foot {
  margin-top: 14px;
  font-size: 10px;
  color: var(--color-text-muted);
}

@media (max-width: 1023px) {
  .login-landing {
    padding: 28px 21px 25px;
  }

  .login-landing h1 {
    font-size: 28px;
    line-height: 1.55;
  }
}
</style>
