<template>
  <section class="login-landing" aria-labelledby="login-landing-title">
    <div class="login-landing-content">
      <p class="login-landing-overline">
        <span aria-hidden="true"></span>
        {{ overline }}
      </p>

      <h1 id="login-landing-title">{{ title }}</h1>
      <p class="login-landing-copy">{{ description }}</p>

      <div class="login-landing-actions">
        <button
          type="button"
          class="login-landing-btn"
          :class="{ 'is-restoring': restoring }"
          :disabled="restoring"
          :aria-busy="restoring"
          @click="$emit('login')"
        >{{ restoring ? '正在恢复登录…' : buttonText }}</button>
        <p v-if="restoring" class="login-landing-foot" aria-live="polite">检测到上次的登录，正在自动恢复</p>
      </div>
    </div>

    <div class="login-landing-visual" aria-hidden="true">
      <span class="visual-index">RUOYU · 学习志</span>
      <span class="visual-seal">若</span>
      <svg class="visual-book" viewBox="0 0 320 280" fill="none" stroke-linecap="round" stroke-linejoin="round">
        <circle cx="160" cy="140" r="108" class="book-orbit"/>
        <path d="M69 103c38-10 69-2 91 20 22-22 53-30 91-20v105c-38-10-69-2-91 20-22-22-53-30-91-20V103Z" class="book-outline"/>
        <path d="M160 123v105" class="book-outline"/>
        <path d="M91 132c22-4 39 0 51 8M91 153c22-4 39 0 51 8M178 140c12-8 29-12 51-8M178 161c12-8 29-12 51-8" class="book-lines"/>
        <path d="M218 66v24M206 78h24" class="book-spark"/>
        <circle cx="82" cy="217" r="4" class="book-dot"/>
      </svg>
      <p class="visual-note">心有好奇，日日精进。</p>
      <span class="visual-caption">A QUIET PLACE TO GROW</span>
    </div>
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
  display: grid;
  grid-template-columns: minmax(0, 1.12fr) minmax(340px, 0.88fr);
  width: min(1120px, 100%);
  /* 151px = desktop top bar (69px) + portal-view padding (28px + 54px); any less overflows the view by a pixel. */
  min-height: min(620px, calc(100dvh - 151px));
  margin: auto;
  overflow: hidden;
  border: 1px solid color-mix(in srgb, var(--color-border) 78%, transparent);
  border-radius: var(--radius-xl);
  background: var(--color-surface-elevated);
  box-shadow: 0 24px 64px -44px color-mix(in srgb, var(--ink) 38%, transparent);
  animation: landing-enter 0.5s var(--ease-out-expo) both;
}

.login-landing-content {
  display: flex;
  flex-direction: column;
  justify-content: center;
  min-width: 0;
  padding: clamp(42px, 5vw, 68px);
}

.login-landing-overline {
  display: flex;
  align-items: center;
  gap: 11px;
  font-family: var(--font-mono);
  font-size: 9px;
  letter-spacing: 0.16em;
  color: var(--color-text-tertiary);
}

.login-landing-overline > span {
  width: 22px;
  height: 1px;
  background: var(--seal);
}

.login-landing h1 {
  max-width: 12em;
  margin-top: 26px;
  font-family: var(--font-display);
  font-size: clamp(30px, 3.1vw, 40px);
  line-height: 1.42;
  white-space: pre-line;
  font-weight: 500;
  letter-spacing: 0.035em;
  color: var(--color-text-primary);
  text-wrap: balance;
}

.login-landing-copy {
  max-width: 35ch;
  margin-top: 22px;
  color: var(--color-text-secondary);
  font-size: 14px;
  line-height: 1.9;
  letter-spacing: 0.015em;
  text-wrap: pretty;
}

.login-landing-actions {
  margin-top: 34px;
}

.login-landing-btn {
  display: inline-flex;
  align-items: center;
  justify-content: center;
  gap: 28px;
  min-width: 184px;
  height: 52px;
  padding: 0 22px;
  border: 1px solid var(--color-brand);
  border-radius: var(--radius-md);
  background: var(--color-brand);
  color: var(--paper-high);
  font-size: 13px;
  font-weight: 600;
  letter-spacing: 0.04em;
  cursor: pointer;
  transition: background 0.2s var(--ease-out-quart), transform 0.2s var(--ease-out-quart), box-shadow 0.2s var(--ease-out-quart);
}

.login-landing-btn::after {
  content: "→";
  width: 18px;
  font-family: var(--font-sans);
  font-size: 20px;
  font-weight: 400;
  line-height: 1;
  transition: transform 0.2s var(--ease-out-quart);
}

.login-landing-btn:hover:not(:disabled) {
  background: var(--color-brand-light);
  box-shadow: 0 10px 24px -16px color-mix(in srgb, var(--color-brand) 70%, transparent);
  transform: translateY(-1px);
}

.login-landing-btn:hover:not(:disabled)::after {
  transform: translateX(3px);
}

.login-landing-btn:active:not(:disabled) {
  transform: translateY(0);
}

.login-landing-btn:disabled {
  cursor: progress;
  opacity: 0.7;
}

.login-landing-btn.is-restoring::after {
  content: "";
  width: 14px;
  height: 14px;
  border: 1.5px solid color-mix(in srgb, var(--paper-high) 35%, transparent);
  border-top-color: var(--paper-high);
  border-radius: var(--radius-full);
  animation: landing-spin 0.8s linear infinite;
}

.login-landing-foot {
  display: flex;
  align-items: center;
  gap: 6px;
  margin-top: 14px;
  font-size: 10px;
  color: var(--color-text-tertiary);
}

.login-landing-foot::before {
  content: "";
  width: 3px;
  height: 3px;
  flex: none;
  border-radius: var(--radius-full);
  background: var(--color-brand-lighter);
}

.login-landing-visual {
  position: relative;
  display: flex;
  align-items: center;
  justify-content: center;
  min-width: 0;
  min-height: clamp(220px, calc(100dvh - 280px), 500px);
  margin: 12px;
  overflow: hidden;
  border-radius: calc(var(--radius-xl) - 7px);
  background:
    radial-gradient(75% 65% at 50% 46%, color-mix(in srgb, var(--paper-high) 75%, transparent), transparent 78%),
    var(--color-surface-subtle);
}

.visual-index {
  position: absolute;
  top: 27px;
  left: 28px;
  color: var(--color-text-tertiary);
  font-family: var(--font-mono);
  font-size: 8px;
  letter-spacing: 0.13em;
}

.visual-seal {
  position: absolute;
  top: 23px;
  right: 26px;
  display: grid;
  place-items: center;
  width: 34px;
  height: 34px;
  border: 1px solid color-mix(in srgb, var(--seal) 55%, transparent);
  border-radius: 7px;
  color: var(--seal);
  font-family: var(--font-display);
  font-size: 16px;
  transform: rotate(4deg);
}

.visual-book {
  width: min(78%, 330px);
  height: auto;
  transform: translateY(-8px);
}

.book-orbit {
  stroke: color-mix(in srgb, var(--color-brand) 13%, transparent);
  stroke-width: 1;
  stroke-dasharray: 2 7;
}

.book-outline {
  stroke: var(--color-brand);
  stroke-width: 1.6;
}

.book-lines {
  stroke: color-mix(in srgb, var(--color-brand) 37%, transparent);
  stroke-width: 1.2;
}

.book-spark {
  stroke: var(--seal);
  stroke-width: 1.4;
}

.book-dot {
  fill: var(--gold);
}

.visual-note {
  position: absolute;
  bottom: 61px;
  color: var(--color-text-secondary);
  font-family: var(--font-display);
  font-size: 15px;
  letter-spacing: 0.13em;
}

.visual-caption {
  position: absolute;
  bottom: 29px;
  color: var(--color-text-tertiary);
  font-family: var(--font-mono);
  font-size: 7px;
  letter-spacing: 0.16em;
}

@keyframes landing-enter {
  from { opacity: 0; transform: translateY(10px); }
  to { opacity: 1; transform: translateY(0); }
}

@keyframes landing-spin {
  to { transform: rotate(360deg); }
}

@media (max-width: 1000px) {
  .login-landing {
    grid-template-columns: minmax(0, 1.1fr) minmax(310px, 0.9fr);
    min-height: 570px;
  }

  .login-landing-content { padding: 42px; }
  .login-landing h1 { font-size: clamp(28px, 3.6vw, 34px); }
}

@media (max-width: 900px) and (min-width: 768px) {
  .login-landing-content { padding: 36px 32px; }
  .login-landing h1 { font-size: clamp(26px, 3.2vw, 30px); }
}

@media (min-width: 768px) and (max-height: 640px) {
  .login-landing-content { padding-top: 28px; padding-bottom: 28px; }
  .login-landing h1 { margin-top: 18px; }
  .login-landing-copy { margin-top: 12px; }
  .login-landing-actions { margin-top: 22px; }
  .login-landing-btn { height: 48px; }
  .visual-book { width: min(58%, 190px); transform: none; }
  .visual-note,
  .visual-caption { display: none; }
}

@media (max-width: 767px) {
  .login-landing {
    display: flex;
    flex-direction: column;
    width: 100%;
    min-height: 0;
  }

  .login-landing-content { padding: 32px 28px 27px; }
  .login-landing-overline { font-size: 8px; }
  .login-landing h1 { margin-top: 21px; font-size: clamp(23px, 6.2vw, 28px); line-height: 1.45; }
  .login-landing-copy { margin-top: 17px; font-size: 13px; line-height: 1.85; }
  .login-landing-actions { margin-top: 26px; }
  .login-landing-btn { min-width: 180px; height: 50px; }
  .login-landing-visual { min-height: 240px; margin: 0 9px 9px; }
  .visual-index { top: 19px; left: 21px; font-size: 7px; }
  .visual-seal { top: 16px; right: 19px; width: 29px; height: 29px; font-size: 13px; }
  .visual-book { width: 205px; transform: translateY(-14px); }
  .visual-note { bottom: 39px; font-size: 12px; }
  .visual-caption { bottom: 18px; font-size: 6px; }
}

@media (max-width: 380px) {
  .login-landing-content { padding-left: 23px; padding-right: 23px; }
}

@media (prefers-reduced-motion: reduce) {
  .login-landing,
  .login-landing-btn.is-restoring::after { animation: none; }
  .login-landing-btn,
  .login-landing-btn::after { transition: none; }
}
</style>
