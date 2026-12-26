<template>
  <div class="consent">
    <header class="consent-bar">
      <component :is="students ? 'a' : 'span'" class="consent-brand" :href="students && '/'" :aria-label="students && '若愚智库，返回学生端'">
        <span class="consent-seal" aria-hidden="true">若</span>
        <span>若愚智库</span>
      </component>
      <p v-if="account" class="consent-account">登录账号 <b>{{ account }}</b></p>
      <a v-if="students" class="consent-exit" href="/">返回学生端</a>
      <template v-else>
        <button type="button" class="consent-exit" @click="$emit('teacher')">进入教师端</button>
        <button type="button" class="consent-exit" @click="$emit('switch')">切换账号</button>
      </template>
    </header>

    <div class="consent-intro">
      <div class="consent-link" aria-hidden="true">
        <span class="consent-tile">
          <svg viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.6" stroke-linejoin="round"><path d="M12 3.5 13.9 10 20.5 12 13.9 14 12 20.5 10.1 14 3.5 12 10.1 10zM19 3v4M17 5h4"/></svg>
        </span>
        <span class="consent-wire">
          <svg viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.8" stroke-linecap="round" stroke-linejoin="round"><path d="M2.5 12S6 5.5 12 5.5 21.5 12 21.5 12 18 18.5 12 18.5 2.5 12 2.5 12z"/><circle cx="12" cy="12" r="2.8"/></svg>
        </span>
        <span class="consent-tile is-book">
          <svg viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.6" stroke-linejoin="round"><path d="M12 6.5C10 5 7 4.5 3 5v13c4-.5 7 0 9 1.5 2-1.5 5-2 9-1.5V5c-4-.5-7 0-9 1.5zM12 6.5v13"/></svg>
        </span>
      </div>
      <h1>授权智能助手</h1>
      <p>让你信任的助手读取错题本。它只能查看，不能修改，你可以随时撤销。</p>
    </div>

    <McpGrants dedicated :students="students" :current="current" :fetcher="fetcher" />
  </div>
</template>

<script setup lang="ts">
import McpGrants from './McpGrants.vue'
import type { Student } from '../types'

defineProps<{
  account?: string
  /** Left out for a teacher without student portal access, who leaves for the teacher portal instead. */
  students?: Student[]
  current: string
  fetcher: (url: string, init?: RequestInit) => Promise<Response>
}>()
defineEmits<{ teacher: []; switch: [] }>()
</script>

<style scoped>
.consent {
  width: 100%;
  max-width: 1080px;
  margin: 0 auto;
  padding: 0 clamp(16px, 4vw, 40px) max(48px, env(safe-area-inset-bottom));
}

.consent-bar {
  display: flex;
  align-items: center;
  gap: 16px;
  min-height: 68px;
}

.consent-brand {
  display: inline-flex;
  align-items: center;
  gap: 11px;
  min-height: 44px;
  margin-right: auto;
  color: var(--color-text-primary);
  font-family: var(--font-display);
  font-size: 18px;
  font-weight: 600;
  letter-spacing: 0.06em;
  text-decoration: none;
  white-space: nowrap;
}

.consent-seal {
  display: grid;
  place-items: center;
  width: 32px;
  height: 32px;
  border-radius: 6px;
  outline: 1px solid color-mix(in srgb, var(--paper-high) 80%, transparent);
  outline-offset: -4px;
  background: var(--seal);
  color: var(--paper-high);
  font-size: 17px;
  letter-spacing: 0;
}

.consent-account {
  overflow: hidden;
  color: var(--color-text-tertiary);
  font-size: 13px;
  text-overflow: ellipsis;
  white-space: nowrap;
}

.consent-account b { color: var(--color-text-secondary); font-weight: 600; }

.consent-exit {
  display: inline-flex;
  flex: none;
  align-items: center;
  min-height: 38px;
  padding: 0 16px;
  border: 1px solid var(--color-border);
  border-radius: var(--radius-full);
  background: var(--color-surface-elevated);
  color: var(--color-text-secondary);
  font-size: 13px;
  font-weight: 500;
  text-decoration: none;
  white-space: nowrap;
  cursor: pointer;
  transition: border-color 0.2s var(--ease-out-quart), color 0.2s var(--ease-out-quart);
}

.consent-intro {
  display: grid;
  justify-items: center;
  padding: 8px 0 clamp(22px, 3vw, 28px);
  text-align: center;
}

.consent-link { display: flex; align-items: center; margin-bottom: 14px; }

.consent-tile {
  display: grid;
  place-items: center;
  width: 56px;
  height: 56px;
  border: 1px solid var(--color-border);
  border-radius: 17px;
  background: var(--color-surface-elevated);
  color: var(--color-brand);
  box-shadow: var(--shadow-hover);
}

.consent-tile.is-book {
  border-color: transparent;
  background: linear-gradient(145deg, var(--color-brand-light), var(--color-brand));
  color: var(--color-on-brand);
}

.consent-tile svg { width: 26px; height: 26px; }

/* The read-only sign sits on the wire between the assistant and the book. */
.consent-wire {
  display: grid;
  place-items: center;
  width: 76px;
  background: linear-gradient(90deg, color-mix(in srgb, var(--color-brand) 45%, transparent) 50%, transparent 0) 0 50% / 8px 1.5px repeat-x;
  color: var(--color-brand);
}

.consent-wire svg {
  width: 30px;
  height: 30px;
  padding: 6px;
  border: 1px solid var(--tint-brand-border);
  border-radius: 50%;
  background: var(--tint-brand);
}

.consent-intro h1 { font-size: clamp(27px, 3.4vw, 34px); line-height: 1.3; }

.consent-intro p {
  max-width: 34em;
  margin-top: 6px;
  color: var(--color-text-secondary);
  font-size: 15px;
  line-height: 1.7;
  text-wrap: balance;
}

:root[data-skin="mingchuang"] .consent-seal { border-radius: 9px; outline: 0; background: var(--mingchuang-gradient); color: #fff; }

@media (hover: hover) {
  .consent-exit:hover { border-color: var(--color-border-hover); color: var(--color-text-primary); }
}

@media (pointer: coarse) { .consent-exit { min-height: 44px; } }

@media (max-width: 600px) {
  .consent-bar { gap: 8px; min-height: 64px; }
  .consent-exit { padding: 0 13px; }
  .consent-account { display: none; }
  .consent-tile { width: 50px; height: 50px; border-radius: 15px; }
  .consent-link { margin-bottom: 16px; }
  .consent-intro p { font-size: 14px; }
}
</style>
