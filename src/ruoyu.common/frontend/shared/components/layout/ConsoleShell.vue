<template>
  <div class="console" :class="{ 'console--in': state === 'authenticated' }">
    <template v-if="state === 'authenticated'">
      <aside class="cx-side">
        <div class="cx-side-top">
          <div class="cx-brand">
            <span class="cx-seal" aria-hidden="true">若</span>
            <span class="cx-brand-copy">
              <b>若愚智库</b>
              <small class="cx-brand-sub">{{ portalName }} · 管理端</small>
              <small class="cx-brand-en" aria-hidden="true">RUOYU STUDY</small>
            </span>
          </div>

          <div class="cx-account cx-account--compact">
            <span class="cx-avatar" aria-hidden="true">{{ initial }}</span>
            <button type="button" class="cx-skin cx-skin--compact" :aria-label="skinToggleLabel" :title="skinToggleLabel" @click="toggleSkin">
              <svg width="16" height="16" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.8" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true"><path d="M12 3a9 9 0 1 0 0 18c1.1 0 1.8-.8 1.8-1.8 0-.5-.2-.9-.5-1.2-.3-.3-.5-.7-.5-1.2 0-1 .8-1.8 1.8-1.8h2.1A4.3 4.3 0 0 0 21 10.7C21 6.4 17 3 12 3z"/><circle cx="7.5" cy="11" r="1"/><circle cx="10.5" cy="7" r="1"/><circle cx="15" cy="7.5" r="1"/></svg>
            </button>
            <button type="button" class="cx-signout" :disabled="busy" @click="logout">{{ busy ? '正在退出…' : '退出登录' }}</button>
          </div>
        </div>

        <p class="cx-side-portal" aria-hidden="true">
          <span class="cx-side-dot"></span>{{ portalName }}<em>ADMIN CONSOLE</em>
        </p>

        <nav v-if="sections.length" class="cx-nav" aria-label="管理功能">
          <button
            v-for="item in sections"
            :key="item.id"
            type="button"
            class="cx-tab"
            :aria-current="active === item.id ? 'page' : undefined"
            @click="select(item.id)"
          >
            <span class="cx-tab-icon" aria-hidden="true" v-html="icons[item.icon ?? ''] ?? icons.dot"></span>
            <span class="cx-tab-label">{{ item.label }}</span>
          </button>
        </nav>

        <div class="cx-side-foot">
          <div class="cx-account">
            <span class="cx-avatar" aria-hidden="true">{{ initial }}</span>
            <span class="cx-account-copy">
              <b>{{ displayName || '管理员' }}</b>
              <small>平台管理员</small>
            </span>
            <button type="button" class="cx-signout-icon cx-skin" :aria-label="skinToggleLabel" :title="skinToggleLabel" @click="toggleSkin">
              <svg width="16" height="16" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.8" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true"><path d="M12 3a9 9 0 1 0 0 18c1.1 0 1.8-.8 1.8-1.8 0-.5-.2-.9-.5-1.2-.3-.3-.5-.7-.5-1.2 0-1 .8-1.8 1.8-1.8h2.1A4.3 4.3 0 0 0 21 10.7C21 6.4 17 3 12 3z"/><circle cx="7.5" cy="11" r="1"/><circle cx="10.5" cy="7" r="1"/><circle cx="15" cy="7.5" r="1"/></svg>
            </button>
            <button type="button" class="cx-signout-icon" :disabled="busy" :aria-label="busy ? '正在退出…' : '退出登录'" :title="busy ? '正在退出…' : '退出登录'" @click="logout">
              <svg width="16" height="16" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.8" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true"><path d="M15 4h3a2 2 0 0 1 2 2v12a2 2 0 0 1-2 2h-3"/><path d="M10 17l-5-5 5-5"/><path d="M5 12h11"/></svg>
            </button>
          </div>
        </div>
      </aside>

      <main class="cx-main">
        <p v-if="notice" class="cx-alert cx-alert-warn" role="status">{{ notice }}</p>
        <PortalUpdateNotice :blocked="busy" />
        <slot :fetch="fetch" :expire="expire" :section="active" />
      </main>
    </template>

    <main v-else class="cx-gate">
      <PortalUpdateNotice :blocked="busy || state === 'loading'" />

      <section v-if="state === 'loading'" class="cx-gate-wait" aria-busy="true">
        <span class="cx-spinner" aria-hidden="true"></span>
        正在确认登录状态…
      </section>

      <section v-else class="cx-gate-card">
        <div class="cx-gate-ink">
          <span class="cx-gate-seal" aria-hidden="true">若</span>
          <p class="cx-gate-over">ADMIN CONSOLE</p>
          <p class="cx-gate-portal">{{ portalName }}管理端</p>
          <ul v-if="sections.some(s => s.hint)" class="cx-gate-list">
            <li v-for="item in sections" :key="item.id">
              <span class="cx-gate-icon" aria-hidden="true" v-html="icons[item.icon ?? ''] ?? icons.dot"></span>
              <span><b>{{ item.label }}</b><small>{{ item.hint }}</small></span>
            </li>
          </ul>
          <p class="cx-gate-sign">若愚智库 · INK &amp; PAPER</p>
        </div>

        <div class="cx-gate-body">
          <p v-if="notice" class="cx-alert cx-alert-warn" role="status">{{ notice }}</p>

          <template v-if="state === 'error'">
            <span class="cx-gate-badge cx-gate-badge--warn" aria-hidden="true">
              <svg width="22" height="22" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.8" stroke-linecap="round" stroke-linejoin="round"><path d="M12 9v4"/><path d="M12 17h.01"/><path d="M10.3 3.9 1.8 18a2 2 0 0 0 1.7 3h17a2 2 0 0 0 1.7-3L13.7 3.9a2 2 0 0 0-3.4 0z"/></svg>
            </span>
            <h1 class="cx-gate-title">连接中断</h1>
            <p class="cx-gate-copy">暂时无法连接管理端服务。</p>
            <button type="button" class="cx-gate-btn" @click="refresh">重试</button>
          </template>

          <template v-else>
            <span class="cx-gate-badge" aria-hidden="true">
              <svg width="22" height="22" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.8" stroke-linecap="round" stroke-linejoin="round"><path d="M12 3 4.5 6v5.5c0 4.6 3.1 8.4 7.5 9.5 4.4-1.1 7.5-4.9 7.5-9.5V6z"/><path d="m9 12 2.2 2.2L15.5 10"/></svg>
            </span>
            <h1 class="cx-gate-title">管理员登录</h1>
            <p class="cx-gate-copy">仅限平台管理员使用，请用若愚统一认证（SignaCore）的管理员账号登录。</p>
            <p v-if="state === 'expired'" class="cx-alert cx-alert-warn cx-gate-expired" role="status">登录已过期，请重新登录。</p>
            <button type="button" class="cx-gate-btn" :disabled="busy" :aria-busy="busy" @click="signIn">
              {{ busy ? '正在跳转…' : '以管理员身份登录' }}
              <svg v-if="!busy" width="16" height="16" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true"><path d="M5 12h14"/><path d="m13 6 6 6-6 6"/></svg>
            </button>
            <p class="cx-gate-foot">将跳转到 SignaCore 登录，完成后自动回到这里。</p>
          </template>
        </div>
      </section>
    </main>
  </div>
</template>

<script lang="ts">
export interface ConsoleSection {
  id: string
  label: string
  /** One of the shell's icons: students, teachers, uploads, mistakes, quotes. */
  icon?: string
  /** A short line for the sign-in page's overview. */
  hint?: string
}
</script>

<script setup lang="ts">
import { computed, onBeforeUnmount, onMounted, ref } from 'vue'
import PortalUpdateNotice from './PortalUpdateNotice.vue'
import { useConsoleSession } from '@shared/composables/useConsoleSession'
import { usePortalSkin } from '@shared/composables/usePortalSkin'
import { SKIN_OPTIONS } from '@shared/utils/portalSkin'

const props = withDefaults(defineProps<{
  /** The Portal the console administers, for example 学生门户. */
  portalName: string
  /** The console page's own path; sign-in lands back here. */
  landingPath: string
  /** Prefix in front of `/api/console`, for a Portal served under a sub-path. */
  apiBase?: string
  /** The console's areas, shown as the side navigation; the active one is kept in the URL hash. */
  sections?: ConsoleSection[]
}>(), { sections: () => [] })

// The console has room for one switch: it steps through the skins in picker order.
const { skin, setSkin } = usePortalSkin()
const nextSkin = computed(() => SKIN_OPTIONS[(SKIN_OPTIONS.findIndex(option => option.value === skin.value) + 1) % SKIN_OPTIONS.length])
const skinToggleLabel = computed(() => `切换到${nextSkin.value.label}皮肤`)
const toggleSkin = () => setSkin(nextSkin.value.value)

const { state, displayName, notice, busy, refresh, signIn, logout, expire, fetch } =
  useConsoleSession({ landingPath: props.landingPath, apiBase: props.apiBase })

const initial = computed(() => (displayName.value || '管').trim().slice(0, 1))

const fromHash = () => {
  let id = ''
  try {
    id = decodeURIComponent(window.location.hash.slice(1))
  } catch {
    // A malformed escape in a pasted link falls back to the first area.
  }
  return props.sections.some(s => s.id === id) ? id : props.sections[0]?.id ?? ''
}
const active = ref(fromHash())

function select(id: string) {
  if (id === active.value) return
  active.value = id
  window.history.replaceState(window.history.state, '', `${window.location.pathname}${window.location.search}#${id}`)
  window.scrollTo({ top: 0 })
}

const onHash = () => { active.value = fromHash() }

const stroke = 'width="18" height="18" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.7" stroke-linecap="round" stroke-linejoin="round"'
const icons: Record<string, string> = {
  students: `<svg ${stroke}><path d="M3 9.5 12 5l9 4.5-9 4.5z"/><path d="M7 11.5v4c1.4 1.3 3.1 2 5 2s3.6-.7 5-2v-4"/><path d="M21 9.5v5"/></svg>`,
  teachers: `<svg ${stroke}><circle cx="9" cy="8" r="3.5"/><path d="M2.5 20c.6-3.4 3.3-5.5 6.5-5.5s5.9 2.1 6.5 5.5"/><path d="M16 4.5a3.5 3.5 0 0 1 0 7"/><path d="M18.5 14.8c1.6.8 2.7 2.6 3 5.2"/></svg>`,
  uploads: `<svg ${stroke}><rect x="3" y="4" width="18" height="16" rx="2.5"/><circle cx="9" cy="10" r="2"/><path d="m21 16-5.5-5.5L6 20"/></svg>`,
  mistakes: `<svg ${stroke}><path d="M5 4h11l3 3v13H5z"/><path d="M9 10l5 5"/><path d="M14 10l-5 5"/></svg>`,
  quotes: `<svg ${stroke}><path d="M4 18V6a2 2 0 0 1 2-2h12a2 2 0 0 1 2 2v8a2 2 0 0 1-2 2H8z"/><path d="M9 9.5h6"/><path d="M9 12.5h3.5"/></svg>`,
  dot: `<svg ${stroke}><circle cx="12" cy="12" r="3"/></svg>`,
}

onMounted(() => {
  window.addEventListener('hashchange', onHash)
  void refresh()
})
onBeforeUnmount(() => window.removeEventListener('hashchange', onHash))
</script>

<style scoped>
.console {
  min-height: 100vh;
  min-height: 100dvh;
  color: var(--color-text-primary);
  font-family: var(--font-sans);
}

/* ---------- Signed in: side navigation + content ---------- */

.console--in {
  display: grid;
  grid-template-columns: minmax(0, 1fr);
  align-content: start;
}

.cx-side {
  position: sticky;
  top: 0;
  z-index: 20;
  display: grid;
  gap: 2px;
  padding: 10px 16px 0;
  border-bottom: 1px solid var(--color-border);
  background: color-mix(in srgb, var(--paper-high) 88%, transparent);
  backdrop-filter: saturate(1.4) blur(12px);
  -webkit-backdrop-filter: saturate(1.4) blur(12px);
}

.cx-side-top {
  display: flex;
  align-items: center;
  justify-content: space-between;
  gap: 12px;
  min-height: 40px;
}

.cx-brand {
  display: flex;
  align-items: center;
  gap: 10px;
  min-width: 0;
}

.cx-seal {
  width: 30px;
  height: 30px;
  flex: none;
  display: grid;
  place-items: center;
  border: 1px solid color-mix(in srgb, var(--seal) 45%, transparent);
  border-radius: 8px;
  background: color-mix(in srgb, var(--seal) 7%, transparent);
  color: var(--seal);
  font-family: var(--font-display);
  font-size: 15px;
}

.cx-brand-copy {
  display: flex;
  flex-direction: column;
  min-width: 0;
  line-height: 1.25;
}

.cx-brand-copy b {
  font-family: var(--font-display);
  font-size: 15px;
  font-weight: 600;
  letter-spacing: 0.08em;
  white-space: nowrap;
}

.cx-brand-en { display: none; }

.cx-brand-copy small {
  overflow: hidden;
  color: var(--color-text-tertiary);
  font-size: 11.5px;
  text-overflow: ellipsis;
  white-space: nowrap;
}

.cx-account {
  display: flex;
  align-items: center;
  gap: 8px;
  min-width: 0;
}

.cx-avatar {
  width: 30px;
  height: 30px;
  flex: none;
  display: grid;
  place-items: center;
  border-radius: 50%;
  background: color-mix(in srgb, var(--color-brand) 14%, var(--paper-high));
  color: var(--color-brand);
  font-size: 13px;
  font-weight: 600;
}

.cx-signout {
  height: 30px;
  padding: 0 12px;
  border: 1px solid var(--color-border);
  border-radius: var(--radius-full);
  background: var(--paper-high);
  color: var(--color-text-secondary);
  font: inherit;
  font-size: 12.5px;
  white-space: nowrap;
  cursor: pointer;
}

.cx-signout:hover:not(:disabled) {
  border-color: var(--color-border-hover);
  color: var(--color-text-primary);
}

.cx-signout:disabled { cursor: progress; opacity: 0.7; }

.cx-skin--compact {
  width: 30px;
  height: 30px;
  flex: none;
  display: grid;
  place-items: center;
  padding: 0;
  border: 1px solid var(--color-border);
  border-radius: 50%;
  background: var(--paper-high);
  color: var(--color-text-secondary);
  cursor: pointer;
}

.cx-skin--compact:hover {
  border-color: var(--color-border-hover);
  color: var(--color-text-primary);
}

.cx-side-portal,
.cx-side-foot {
  display: none;
}

.cx-nav {
  display: flex;
  gap: 4px;
  margin: 0 -16px;
  padding: 8px 16px 10px;
  overflow-x: auto;
  scrollbar-width: none;
}

.cx-nav::-webkit-scrollbar { display: none; }

.cx-tab {
  display: inline-flex;
  flex: none;
  align-items: center;
  gap: 7px;
  height: 34px;
  padding: 0 13px 0 11px;
  border: 1px solid transparent;
  border-radius: var(--radius-full);
  background: transparent;
  color: var(--color-text-secondary);
  font: inherit;
  font-size: 13.5px;
  white-space: nowrap;
  cursor: pointer;
  transition: background 0.18s var(--ease-out-quart), color 0.18s var(--ease-out-quart), border-color 0.18s var(--ease-out-quart);
}

.cx-tab:hover {
  background: color-mix(in srgb, var(--ink) 5%, transparent);
  color: var(--color-text-primary);
}

.cx-tab[aria-current='page'] {
  border-color: color-mix(in srgb, var(--color-brand) 22%, transparent);
  background: color-mix(in srgb, var(--color-brand) 10%, var(--paper-high));
  color: var(--color-brand);
  font-weight: 600;
}

.cx-tab:focus-visible,
.cx-signout:focus-visible,
.cx-signout-icon:focus-visible,
.cx-gate-btn:focus-visible {
  outline: 2px solid var(--color-brand);
  outline-offset: 2px;
}

.cx-tab-icon {
  display: grid;
  width: 18px;
  height: 18px;
  place-items: center;
}

.cx-tab-icon :deep(svg) {
  width: 17px;
  height: 17px;
}

.cx-main {
  width: 100%;
  min-width: 0;
  padding: 20px 16px 48px;
}

.cx-main > .cx-alert {
  margin-bottom: 16px;
}

@media (min-width: 1024px) {
  .console--in {
    grid-template-columns: 248px minmax(0, 1fr);
  }

  .cx-side {
    height: 100vh;
    height: 100dvh;
    grid-template-rows: auto auto 1fr auto;
    align-content: start;
    gap: 0;
    padding: 22px 14px 14px;
    border-right: 1px solid var(--rail-edge);
    border-bottom: 0;
    /* The rail tokens: dark ink under 纸墨, white under 日知. Inside it, "paper" is the rail's own ink. */
    --paper: var(--rail-paper);
    --paper-high: var(--rail-paper-high);
    background:
      radial-gradient(120% 60% at 110% 0%, color-mix(in srgb, var(--color-brand-deep) 24%, transparent), transparent 55%),
      linear-gradient(168deg, var(--rail-bg-from) 0%, var(--rail-bg-to) 72%);
    backdrop-filter: none;
    -webkit-backdrop-filter: none;
    color: var(--paper);
  }

  .cx-side-top { padding: 0 6px; }
  .cx-account--compact { display: none; }

  .cx-seal {
    width: 34px;
    height: 34px;
    border-color: rgb(var(--rail-ink-rgb) / 0.17);
    border-radius: 9px;
    background: color-mix(in srgb, var(--paper) 13%, transparent);
    color: var(--rail-paper-high);
    font-size: 17px;
  }

  .cx-brand-copy b { font-size: 16px; letter-spacing: 0.11em; }
  .cx-brand-sub { display: none; }
  .cx-brand-copy .cx-brand-en {
    display: block;
    margin-top: 3px;
    color: rgb(var(--rail-ink-rgb) / 0.42);
    font-family: var(--font-mono);
    font-size: 8px;
    letter-spacing: 0.2em;
  }

  .cx-side-portal {
    display: flex;
    align-items: center;
    gap: 8px;
    margin: 26px 2px 14px;
    padding: 9px 10px;
    border: 1px solid rgb(var(--rail-ink-rgb) / 0.11);
    border-radius: 9px;
    background: rgb(var(--rail-wash-rgb) / 0.03);
    color: rgb(var(--rail-ink-rgb) / 0.78);
    font-size: 12px;
    letter-spacing: 0.04em;
  }

  .cx-side-portal em {
    margin-left: auto;
    color: rgb(var(--rail-ink-rgb) / 0.32);
    font-family: var(--font-mono);
    font-size: 8px;
    font-style: normal;
    letter-spacing: 0.12em;
  }

  .cx-side-dot {
    width: 6px;
    height: 6px;
    flex: none;
    border-radius: 50%;
    background: var(--color-brand-lighter);
    box-shadow: 0 0 0 3px color-mix(in srgb, var(--color-brand-lighter) 22%, transparent);
  }

  .cx-nav {
    flex-direction: column;
    align-self: start;
    gap: 3px;
    margin: 0;
    padding: 0;
    overflow: visible;
  }

  .cx-tab {
    position: relative;
    width: 100%;
    height: 42px;
    gap: 11px;
    padding: 0 12px;
    border: 0;
    border-radius: 9px;
    color: rgb(var(--rail-ink-rgb) / 0.6);
    font-size: 13.5px;
    letter-spacing: 0.02em;
  }

  .cx-tab::before {
    content: "";
    position: absolute;
    left: 0;
    top: 50%;
    width: 2px;
    height: 18px;
    border-radius: 0 2px 2px 0;
    background: var(--color-brand-lighter);
    transform: translateY(-50%) scaleY(0);
    transition: transform 0.22s var(--ease-out-quart);
  }

  .cx-tab:hover {
    background: rgb(var(--rail-wash-rgb) / 0.04);
    color: rgb(var(--rail-ink-rgb) / 0.88);
  }

  .cx-tab[aria-current='page'] {
    border: 0;
    background: rgb(var(--rail-wash-rgb) / 0.075);
    color: var(--rail-paper-high);
    font-weight: 500;
  }

  .cx-tab[aria-current='page']::before { transform: translateY(-50%) scaleY(1); }
  .cx-tab:focus-visible { outline-color: var(--color-brand-lighter); outline-offset: -2px; }

  .cx-side-foot {
    display: block;
    padding-top: 14px;
    border-top: 1px solid rgb(var(--rail-ink-rgb) / 0.1);
  }

  .cx-side-foot .cx-account {
    padding: 7px 6px 7px 7px;
    border: 1px solid rgb(var(--rail-ink-rgb) / 0.11);
    border-radius: 10px;
    background: rgb(var(--rail-wash-rgb) / 0.035);
  }

  .cx-side-foot .cx-avatar {
    background: color-mix(in srgb, var(--paper) 14%, transparent);
    color: var(--rail-paper-high);
  }

  .cx-account-copy {
    display: flex;
    flex: 1;
    flex-direction: column;
    min-width: 0;
    line-height: 1.3;
  }

  .cx-account-copy b {
    overflow: hidden;
    color: rgb(var(--rail-ink-rgb) / 0.92);
    font-size: 13px;
    font-weight: 500;
    text-overflow: ellipsis;
    white-space: nowrap;
  }

  .cx-account-copy small {
    color: rgb(var(--rail-ink-rgb) / 0.45);
    font-size: 11px;
  }

  .cx-signout-icon {
    width: 32px;
    height: 32px;
    flex: none;
    display: grid;
    place-items: center;
    border: 0;
    border-radius: 8px;
    background: transparent;
    color: rgb(var(--rail-ink-rgb) / 0.6);
    cursor: pointer;
  }

  .cx-signout-icon:hover:not(:disabled) {
    background: rgb(var(--rail-wash-rgb) / 0.08);
    color: var(--rail-paper-high);
  }

  .cx-signout-icon:disabled { cursor: progress; opacity: 0.6; }
  .cx-signout-icon:focus-visible { outline-color: var(--color-brand-lighter); }

  .cx-main {
    padding: 34px clamp(28px, 4vw, 56px) 56px;
  }

  .cx-main > :deep(*) {
    max-width: 1180px;
  }
}

/* ---------- Signed out, expired, loading and error ---------- */

.cx-gate {
  display: grid;
  min-height: 100vh;
  min-height: 100dvh;
  align-content: center;
  justify-items: center;
  gap: 16px;
  padding: 24px 16px;
}

.cx-gate-wait {
  display: inline-flex;
  align-items: center;
  gap: 10px;
  color: var(--color-text-tertiary);
  font-size: 14px;
}

.cx-spinner {
  width: 16px;
  height: 16px;
  border: 2px solid color-mix(in srgb, var(--color-brand) 22%, transparent);
  border-top-color: var(--color-brand);
  border-radius: 50%;
  animation: cx-spin 0.8s linear infinite;
}

@keyframes cx-spin { to { transform: rotate(360deg); } }

.cx-gate-card {
  display: grid;
  width: min(880px, 100%);
  overflow: hidden;
  border: 1px solid var(--color-border);
  border-radius: var(--radius-xl);
  background: var(--color-surface-elevated);
  box-shadow: var(--shadow-elevated);
  animation: cx-rise 0.5s var(--ease-out-expo) both;
}

@keyframes cx-rise {
  from { opacity: 0; transform: translateY(10px); }
  to { opacity: 1; transform: none; }
}

.cx-gate-ink {
  position: relative;
  display: flex;
  flex-direction: column;
  padding: 26px 26px 22px;
  overflow: hidden;
  --paper: var(--rail-paper);
  --paper-high: var(--rail-paper-high);
  background:
    radial-gradient(120% 70% at 110% 0%, color-mix(in srgb, var(--color-brand-deep) 30%, transparent), transparent 55%),
    linear-gradient(168deg, var(--rail-bg-from) 0%, var(--rail-bg-to) 72%);
  color: var(--paper);
}

.cx-gate-ink::before {
  content: "";
  position: absolute;
  inset: 0;
  pointer-events: none;
  opacity: 0.35;
  background-image: linear-gradient(rgb(var(--rail-ink-rgb) / 0.04) 1px, transparent 1px);
  background-size: 100% 32px;
  mask-image: linear-gradient(to bottom, transparent, #000 20%, #000 75%, transparent);
}

.cx-gate-ink > * { position: relative; }

.cx-gate-seal {
  width: 42px;
  height: 42px;
  display: grid;
  place-items: center;
  border: 1px solid rgb(var(--rail-ink-rgb) / 0.2);
  border-radius: 11px;
  background: color-mix(in srgb, var(--paper) 12%, transparent);
  font-family: var(--font-display);
  font-size: 21px;
}

.cx-gate-over {
  margin-top: 22px;
  color: rgb(var(--rail-ink-rgb) / 0.45);
  font-family: var(--font-mono);
  font-size: 10px;
  letter-spacing: 0.2em;
}

.cx-gate-portal {
  margin-top: 6px;
  font-family: var(--font-display);
  font-size: 24px;
  font-weight: 600;
  letter-spacing: 0.06em;
}

.cx-gate-list {
  display: none;
  margin: 26px 0 0;
  padding: 0;
  list-style: none;
}

.cx-gate-list li {
  display: flex;
  gap: 12px;
  padding: 11px 0;
  border-top: 1px solid rgb(var(--rail-ink-rgb) / 0.09);
}

.cx-gate-icon {
  width: 32px;
  height: 32px;
  flex: none;
  display: grid;
  place-items: center;
  border-radius: 9px;
  background: rgb(var(--rail-wash-rgb) / 0.06);
  color: rgb(var(--rail-ink-rgb) / 0.85);
}

.cx-gate-list b {
  display: block;
  font-size: 13.5px;
  font-weight: 500;
}

.cx-gate-list small {
  display: block;
  margin-top: 1px;
  color: rgb(var(--rail-ink-rgb) / 0.55);
  font-size: 12px;
  line-height: 1.5;
}

.cx-gate-sign {
  display: none;
  margin-top: auto;
  padding-top: 22px;
  color: rgb(var(--rail-ink-rgb) / 0.3);
  font-family: var(--font-mono);
  font-size: 9px;
  letter-spacing: 0.18em;
}

.cx-gate-body {
  display: flex;
  flex-direction: column;
  align-items: flex-start;
  padding: 28px 24px 26px;
}

.cx-gate-body > .cx-alert {
  align-self: stretch;
  margin-bottom: 18px;
}

.cx-gate-badge {
  width: 46px;
  height: 46px;
  display: grid;
  place-items: center;
  border-radius: 14px;
  background: color-mix(in srgb, var(--color-brand) 10%, var(--paper-high));
  color: var(--color-brand);
}

.cx-gate-badge--warn {
  background: var(--color-accent-orange-bg);
  color: var(--color-accent-orange);
}

.cx-gate-title {
  margin-top: 18px;
  font-family: var(--font-display);
  font-size: 28px;
  font-weight: 600;
  letter-spacing: 0.04em;
}

.cx-gate-copy {
  margin-top: 8px;
  color: var(--color-text-secondary);
  font-size: 14px;
  line-height: 1.8;
}

.cx-gate-expired {
  align-self: stretch;
  margin: 14px 0 0;
}

.cx-gate-btn {
  display: inline-flex;
  align-items: center;
  justify-content: center;
  gap: 8px;
  align-self: stretch;
  height: 46px;
  margin-top: 24px;
  padding: 0 20px;
  border: 0;
  border-radius: 12px;
  background: var(--color-brand);
  box-shadow: 0 10px 24px -14px color-mix(in srgb, var(--color-brand) 80%, transparent);
  color: var(--paper-high);
  font: inherit;
  font-size: 15px;
  font-weight: 500;
  cursor: pointer;
  transition: background 0.18s var(--ease-out-quart), transform 0.18s var(--ease-out-quart);
}

.cx-gate-btn svg { transition: transform 0.2s var(--ease-out-quart); }
.cx-gate-btn:hover:not(:disabled) { background: var(--color-brand-light); }
.cx-gate-btn:hover:not(:disabled) svg { transform: translateX(3px); }
.cx-gate-btn:active:not(:disabled) { transform: translateY(1px); }
.cx-gate-btn:disabled { cursor: progress; opacity: 0.75; }

.cx-gate-foot {
  margin-top: 14px;
  color: var(--color-text-muted);
  font-size: 12px;
}

@media (min-width: 760px) {
  .cx-gate-card { grid-template-columns: 340px 1fr; min-height: 440px; }
  .cx-gate-ink { padding: 32px 30px 26px; }
  .cx-gate-list, .cx-gate-sign { display: block; }
  .cx-gate-body { justify-content: center; padding: 48px 52px; }
  .cx-gate-title { font-size: 32px; }
}

@media (prefers-reduced-motion: reduce) {
  .cx-gate-card { animation: none; }
  .cx-spinner { animation-duration: 2s; }
}

/* ---------- 日知 (rizhi) and 明窗 (mingchuang) skins ----------
   The console keeps its side bar, set light (rice paper under 日知, white under 明窗) under the skin's
   seal (cinnabar, or the indigo gradient tile); the current area sits on a soft wash of the role colour.
   The rest follows the rail tokens. */
@media (min-width: 1024px) {
  :root:is([data-skin="rizhi"], [data-skin="mingchuang"]) .cx-side {
    background: var(--rail-bg-from);
    box-shadow: none;
  }

  :root:is([data-skin="rizhi"], [data-skin="mingchuang"]) .cx-side-foot { border-top-color: var(--color-border-subtle); }
}

:root[data-skin="rizhi"] .cx-seal {
  border: 0;
  border-radius: 6px;
  background: var(--seal);
  color: #fff;
  box-shadow: inset 0 0 0 2px var(--seal), inset 0 0 0 3px var(--rizhi-seal-rule);
  font-family: var(--font-display);
  font-weight: 700;
}

:root[data-skin="mingchuang"] .cx-seal {
  border: 0;
  border-radius: 10px;
  background: var(--mingchuang-gradient);
  color: #fff;
  font-weight: 800;
}

:root:is([data-skin="rizhi"], [data-skin="mingchuang"]) .cx-side-dot { background: var(--color-brand); }

:root:is([data-skin="rizhi"], [data-skin="mingchuang"]) .cx-tab { color: var(--color-text-secondary); }
:root:is([data-skin="rizhi"], [data-skin="mingchuang"]) .cx-tab:hover { background: var(--color-surface-subtle); color: var(--color-text-primary); }
:root:is([data-skin="rizhi"], [data-skin="mingchuang"]) .cx-tab::before { background: var(--color-brand); }

:root:is([data-skin="rizhi"], [data-skin="mingchuang"]) .cx-tab[aria-current='page'] {
  background: color-mix(in srgb, var(--color-brand) 11%, #fff);
  color: var(--color-brand);
  font-weight: 600;
  box-shadow: none;
}

:root:is([data-skin="rizhi"], [data-skin="mingchuang"]) .cx-side-foot .cx-account {
  border-color: transparent;
  background: var(--color-surface-subtle);
}

:root:is([data-skin="rizhi"], [data-skin="mingchuang"]) .cx-avatar {
  border-radius: 50%;
  background: var(--color-brand);
  color: #fff;
  font-family: var(--font-display);
}
</style>
