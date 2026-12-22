<template>
  <figure class="login-preview">
    <div class="stage" :data-device="device">
      <!-- A frame of its own, so the sign-in page's viewport units and breakpoints answer to the previewed screen. -->
      <div ref="screen" class="screen" :class="{ ready: page }">
        <iframe
          ref="frame"
          title="登录页预览"
          tabindex="-1"
          aria-hidden="true"
          inert
          :srcdoc="BLANK"
          :width="size.width"
          :height="size.height"
          :style="{ transform: `scale(${scale})` }"
          @load="connect"
        ></iframe>
      </div>
      <Teleport v-if="page" :to="page">
        <div class="page">
          <div class="page-bar">
            <span class="page-seal">若</span>
            <b>若愚智库</b>
            <span class="page-role">
              <svg width="21" height="21" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.6" stroke-linecap="round" stroke-linejoin="round">
                <path v-if="readers === '学生'" d="m2 9 10-5 10 5-10 5zM6 11v6q6 4 12 0v-6m4-2v7" />
                <path v-else d="M12 6q-4-3-10-1v14q6-2 10 1 4-3 10-1V5q-6-2-10 1v14" />
              </svg>
              {{ readers }}端
            </span>
          </div>
          <LoginLanding :overline="landing.overline" :title="title" :description="landing.description" />
        </div>
      </Teleport>
    </div>
    <figcaption>
      <div class="caption" aria-live="polite"><slot /></div>
      <div class="devices" role="group" aria-label="预览设备">
        <button v-for="d in DEVICES" :key="d.id" type="button" :aria-pressed="device === d.id" @click="device = d.id">{{ d.label }}</button>
      </div>
    </figcaption>
  </figure>
</template>

<script setup lang="ts">
import { computed, onBeforeUnmount, onMounted, ref } from 'vue'
import LoginLanding from '../layout/LoginLanding.vue'
import type { LandingCopy } from '@shared/utils/loginQuotePool'

/** The real sign-in page, scaled down, in the default skin that a new visitor sees. */
defineProps<{ title: string, landing: LandingCopy, readers: string }>()
const device = defineModel<'desktop' | 'phone'>('device', { required: true })

const DEVICES = [
  { id: 'desktop', label: '电脑', width: 1280, height: 800 },
  { id: 'phone', label: '手机', width: 390, height: 844 },
] as const
const BLANK = '<!doctype html><html lang="zh-CN"><head><style>html,body{overflow:hidden}</style></head><body></body></html>'

const frame = ref<HTMLIFrameElement | null>(null)
const screen = ref<HTMLElement | null>(null)
const page = ref<HTMLElement | null>(null)
const screenWidth = ref(0)
const size = computed(() => DEVICES.find(d => d.id === device.value)!)
const scale = computed(() => screenWidth.value / size.value.width)

/** Gives the frame this page's stylesheets, then shows the sign-in page in it once they have loaded. */
async function connect() {
  const target = frame.value?.contentDocument
  if (!target) return
  const sheets = [...document.querySelectorAll<HTMLLinkElement | HTMLStyleElement>('link[rel="stylesheet"], style')].map((sheet) => {
    const copy = sheet.cloneNode(true) as HTMLLinkElement | HTMLStyleElement
    if (sheet instanceof HTMLLinkElement) (copy as HTMLLinkElement).href = sheet.href
    return copy
  })
  const loaded = sheets.filter(sheet => sheet.localName === 'link').map(sheet => new Promise<void>((resolve) => {
    sheet.addEventListener('load', () => resolve(), { once: true })
    sheet.addEventListener('error', () => resolve(), { once: true })
  }))
  target.head.append(...sheets)
  await Promise.all(loaded)
  if (frame.value?.contentDocument === target) page.value = target.body
}

let observer: ResizeObserver | undefined
onMounted(() => {
  observer = new ResizeObserver(([entry]) => { screenWidth.value = entry.contentRect.width })
  if (screen.value) observer.observe(screen.value)
})
onBeforeUnmount(() => observer?.disconnect())
</script>

<style scoped>
.login-preview {
  margin: 0;
}

.stage {
  display: grid;
  justify-items: center;
  background: color-mix(in srgb, var(--ink) 7%, var(--paper));
}

.screen {
  position: relative;
  width: 100%;
  aspect-ratio: 1280 / 800;
  overflow: hidden;
  background: var(--paper-high);
}

.stage[data-device='phone'] {
  padding: 20px 0;
}

.stage[data-device='phone'] .screen {
  width: 180px;
  aspect-ratio: 390 / 844;
  border-radius: 22px;
  box-shadow: 0 0 0 5px var(--ink), var(--shadow-elevated);
}

.screen iframe {
  position: absolute;
  top: 0;
  left: 0;
  border: 0;
  opacity: 0;
  transform-origin: 0 0;
  pointer-events: none;
  transition: opacity 0.3s ease;
}

.screen.ready iframe {
  opacity: 1;
}

figcaption {
  display: flex;
  align-items: center;
  justify-content: space-between;
  gap: 12px;
  min-height: 52px;
  padding: 8px 10px 8px 16px;
  border-top: 1px solid var(--color-border-subtle);
}

.caption {
  min-width: 0;
}

.devices {
  display: inline-flex;
  flex: none;
  gap: 2px;
  padding: 3px;
  border-radius: 9px;
  background: color-mix(in srgb, var(--ink) 6%, transparent);
}

.devices button {
  height: 26px;
  padding: 0 10px;
  border: 0;
  border-radius: 7px;
  background: transparent;
  color: var(--color-text-tertiary);
  font: inherit;
  font-size: 12.5px;
  cursor: pointer;
  transition: background 0.15s ease, color 0.15s ease;
}

.devices button:hover { color: var(--color-text-primary); }

.devices button[aria-pressed='true'] {
  background: var(--paper-high);
  box-shadow: 0 1px 2px color-mix(in srgb, var(--ink) 16%, transparent);
  color: var(--color-text-primary);
  font-weight: 600;
}

.devices button:focus-visible {
  outline: 2px solid var(--color-brand);
  outline-offset: 1px;
}

@media (max-width: 640px) {
  figcaption { gap: 8px; padding: 8px 8px 8px 14px; }
  .devices button { height: 34px; padding: 0 10px; }
}

/* ---------- Inside the frame: the signed-out page as PortalShell lays it out ---------- */

.page {
  display: flex;
  flex-direction: column;
  height: 100dvh;
  background: var(--paper-high);
}

.page-bar {
  display: flex;
  flex: none;
  align-items: center;
  gap: 12px;
  min-height: clamp(72px, 10dvh, 108px);
  padding-inline: clamp(22px, 5vw, 104px);
  color: var(--color-text-primary);
}

.page-bar b {
  font: 600 clamp(18px, 1.6vw, 24px) / 1.5 var(--font-display);
  letter-spacing: 0.06em;
}

.page-seal {
  display: grid;
  place-items: center;
  width: 1.9em;
  height: 1.9em;
  border-radius: 6px;
  outline: 1px solid color-mix(in srgb, var(--paper-high) 80%, transparent);
  outline-offset: -4px;
  background: var(--seal);
  color: var(--paper);
  font: 600 clamp(17px, 1.4vw, 22px) / 1 var(--font-display);
}

.page-role {
  display: inline-flex;
  align-items: center;
  gap: 8px;
  margin-left: auto;
  color: var(--color-brand);
  font-size: 14px;
  font-weight: 600;
  letter-spacing: 0.08em;
}

@media (prefers-reduced-motion: reduce) {
  .screen iframe { transition: none; }
}
</style>
