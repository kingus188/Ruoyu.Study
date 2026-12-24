<template>
  <section class="login-landing" aria-labelledby="login-landing-title">
    <div class="login-landing-content">
      <p class="login-landing-overline">{{ overline }}</p>
      <h1 id="login-landing-title" :class="{ 'long-quote': title.length > 22 }">{{ title }}</h1>
      <p class="login-landing-copy">{{ description }}</p>

      <button
        type="button"
        class="login-landing-btn"
        :disabled="restoring"
        :aria-busy="restoring"
        aria-haspopup="dialog"
        @click="$emit('login')"
      >{{ restoring ? '正在恢复登录…' : buttonText }}</button>
      <p v-if="restoring" class="login-landing-foot" aria-live="polite">检测到上次的登录，正在自动恢复</p>
    </div>
  </section>
</template>

<script setup lang="ts">
withDefaults(defineProps<{
  overline: string
  title: string
  description: string
  buttonText?: string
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
  isolation: isolate;
  display: flex;
  flex: 1 0 auto;
  flex-direction: column;
  justify-content: center;
  width: 100%;
  overflow: clip;
  padding-block: 32px max(32px, 15dvh);
}

/* Keep the sun circular. Fade the edges into the paper without washing out the mountains. */
.login-landing::after {
  content: "";
  position: absolute;
  z-index: -1;
  right: 0;
  bottom: 0;
  width: min(90%, 160dvh, (100dvh - 72px) * 1.775);
  aspect-ratio: 1672 / 941;
  background: url('./river-cranes.webp') center / cover;
  mask-image:
    linear-gradient(to right, transparent, rgba(0,0,0,0.16) 30%, black 65%),
    linear-gradient(to bottom, transparent, black 22%);
  mask-composite: intersect;
}

.login-landing-content {
  width: 38%;
  margin-left: max(9%, (100% - 1480px) / 2);
}

.login-landing-overline {
  display: flex;
  align-items: center;
  gap: 16px;
  color: var(--seal);
  font: 600 12px/1.5 var(--font-sans);
  letter-spacing: 0.2em;
}

.login-landing-overline::before {
  content: "";
  width: 36px;
  height: 1px;
  background: currentColor;
}

.login-landing h1 {
  margin-top: 24px;
  font-size: clamp(26px, 3.6vw, 68px);
  line-height: 1.48;
  letter-spacing: 0.04em;
  white-space: pre-line;
  overflow-wrap: anywhere;
  text-wrap: balance;
}

.login-landing h1.long-quote {
  font-size: clamp(24px, 2.92vw, 54px);
}

.login-landing h1:empty { min-height: 2lh; }

.login-landing-copy {
  margin-top: 20px;
  font-size: clamp(15px, 1.18vw, 19px);
  line-height: 1.8;
  letter-spacing: 0.045em;
  color: var(--color-text-secondary);
  text-wrap: pretty;
}

.login-landing-btn {
  display: inline-flex;
  align-items: center;
  justify-content: space-between;
  gap: 32px;
  min-width: 206px;
  min-height: 56px;
  margin-top: 40px;
  padding: 0 30px;
  border: none;
  border-radius: var(--radius-full);
  background: var(--color-brand);
  box-shadow: 0 8px 22px -10px color-mix(in srgb, var(--color-brand) 55%, transparent);
  color: var(--paper-high);
  font-size: 16px;
  font-weight: 600;
  letter-spacing: 0.08em;
  cursor: pointer;
  transition: background 0.2s var(--ease-out-quart), transform 0.2s var(--ease-out-quart);
}

.login-landing-btn::after {
  content: "";
  width: 24px;
  height: 24px;
  background: currentColor;
  mask: url("data:image/svg+xml,%3Csvg xmlns='http://www.w3.org/2000/svg' viewBox='0 0 24 24' fill='none' stroke='black' stroke-width='1.6' stroke-linecap='round' stroke-linejoin='round'%3E%3Cpath d='M2 12h19m-7-7 7 7-7 7'/%3E%3C/svg%3E") center / contain no-repeat;
  transition: transform 0.2s var(--ease-out-quart);
}

.login-landing-btn:focus-visible {
  outline: 2px solid var(--color-brand);
  outline-offset: 5px;
}

.login-landing-btn:hover:enabled { background: var(--color-brand-light); }
.login-landing-btn:hover:enabled::after { transform: translateX(4px); }
.login-landing-btn:active:enabled { transform: scale(0.98); }
.login-landing-btn:disabled { cursor: progress; }
.login-landing-btn:disabled::after {
  width: 16px;
  height: 16px;
  mask: none;
  border: 2px solid color-mix(in srgb, currentColor 35%, transparent);
  border-top-color: currentColor;
  border-radius: var(--radius-full);
  background: transparent;
  animation: landing-spin 0.8s linear infinite;
}

.login-landing-foot {
  margin-top: 12px;
  color: var(--color-text-secondary);
  font-size: 13px;
}

@keyframes landing-spin { to { transform: rotate(360deg); } }

/* Phones draw the landscape small enough for the 960px copy. */
@media (max-width: 600px), (max-height: 560px) {
  .login-landing::after { background-image: url('./river-cranes-small.webp'); }
}

/* Stack the landscape below the action on portrait screens, including tablets. */
@media (orientation: portrait) {
  .login-landing {
    padding: 0;
    justify-content: space-between;
  }

  .login-landing-content {
    width: 86%;
    margin: auto;
    padding-block: clamp(24px, 6dvh, 80px) 28px;
  }

  .login-landing::after {
    position: relative;
    flex: none;
    align-self: flex-end;
    width: clamp(100%, 86dvh, 166%);
    mask-image: linear-gradient(to bottom, transparent, black 24%);
  }

  .login-landing-overline { font-size: 11px; gap: 12px; }
  .login-landing h1 { font-size: clamp(25px, 8.1vw, 49px); margin-top: 18px; }
  .login-landing h1.long-quote { font-size: clamp(22px, 6.2vw, 38px); }
  .login-landing-copy { margin-top: 14px; font-size: clamp(14px, 3.64vw, 17px); }
  .login-landing-btn { margin-top: 28px; min-width: 186px; min-height: 50px; font-size: 15px; padding: 0 24px; }
}

@media (max-aspect-ratio: 1/1) and (max-height: 740px) {
  .login-landing-content { padding-block: 20px 8px; }
  .login-landing h1 { margin-top: 12px; }
  .login-landing-copy { margin-top: 10px; }
  .login-landing-btn { margin-top: 20px; }
  .login-landing::after { width: clamp(100%, 75dvh, 160%); }
  .login-landing:has(.long-quote)::after { width: clamp(100%, 62dvh, 150%); }
}

@media (orientation: landscape) and (max-height: 560px), (orientation: landscape) and (max-width: 760px) {
  .login-landing { padding-block: 16px 24px; }
  .login-landing::after { max-width: 80%; }
  .login-landing-content { width: 47%; margin-left: 5%; }
  .login-landing-overline { font-size: 10px; gap: 10px; }
  .login-landing h1 { margin-top: 10px; font-size: clamp(22px, 3.6vw, 36px); }
  .login-landing h1.long-quote { font-size: clamp(17px, 2.8vw, 26px); }
  .login-landing-copy { margin-top: 8px; font-size: 13px; line-height: 1.5; }
  .login-landing-btn { margin-top: 16px; min-height: 46px; min-width: 176px; padding: 0 22px; }
}

@media (orientation: landscape) and (max-height: 400px) {
  .login-landing { padding-block: 10px; }
  .login-landing-overline { display: none; }
  .login-landing h1 { margin-top: 0; line-height: 1.35; }
}

@media (prefers-reduced-motion: reduce) {
  .login-landing-btn, .login-landing-btn::after { transition: none; animation: none; }
}
</style>
