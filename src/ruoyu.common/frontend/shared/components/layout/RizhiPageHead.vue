<template>
  <header class="rizhi-head" :class="[`rizhi-head--${tone}`, { 'is-compact': compact }]">
    <RizhiLandscape class="rizhi-head-scene" :tone="tone" :width="375" :height="178" :sun-x="300" :sun-y="62" />
    <div class="rizhi-head-copy">
      <p class="rizhi-head-eyebrow"><span>{{ eyebrow }}</span><span lang="en">{{ eyebrowEn }}</span></p>
      <h1 class="rizhi-head-title"><slot>{{ title }}</slot></h1>
      <p v-if="sub || $slots.sub" class="rizhi-head-sub"><slot name="sub">{{ sub }}</slot></p>
    </div>
    <div class="rizhi-head-date" aria-hidden="true">
      <b>{{ date.day }}</b>
      <span><em>{{ date.cn }}</em><small lang="en">{{ date.en }}</small></span>
    </div>
  </header>
</template>

<script setup lang="ts">
/**
 * The 日知 skin's page heading: a journal eyebrow, a serif title and the day's date. On a phone it
 * sits on a small landscape band. Pages show it only under the 日知 skin, in place of `.page-overline`.
 */
import { computed } from 'vue'
import RizhiLandscape from './RizhiLandscape.vue'

withDefaults(defineProps<{
  eyebrow: string
  eyebrowEn: string
  title?: string
  sub?: string
  tone?: 'qing' | 'dai'
  /** On a short phone, keep only the title: for a page whose main action must stay on the first screen. */
  compact?: boolean
}>(), { title: '', sub: '', tone: 'qing', compact: false })

const MONTHS = ['一', '二', '三', '四', '五', '六', '七', '八', '九', '十', '十一', '十二']
const WEEKDAYS = ['日', '一', '二', '三', '四', '五', '六']
const date = computed(() => {
  const now = new Date()
  return {
    day: now.getDate(),
    cn: `${MONTHS[now.getMonth()]}月 · 周${WEEKDAYS[now.getDay()]}`,
    en: `${now.toLocaleString('en-US', { month: 'short' }).toUpperCase()} ${now.getFullYear()}`,
  }
})
</script>

<style scoped>
.rizhi-head {
  position: relative;
  display: flex;
  align-items: flex-end;
  justify-content: space-between;
  gap: 24px;
  min-width: 0;
}

.rizhi-head-scene { display: none; }

.rizhi-head-copy {
  position: relative;
  min-width: 0;
  display: flex;
  flex-direction: column;
  gap: 6px;
}

.rizhi-head-eyebrow {
  display: flex;
  align-items: center;
  gap: 8px;
  margin: 0;
  font-size: 11px;
  font-weight: 600;
  letter-spacing: 0.2em;
  color: var(--color-brand);
}

.rizhi-head-eyebrow::before {
  content: "";
  width: 18px;
  height: 1.5px;
  background: currentColor;
}

.rizhi-head-eyebrow [lang="en"] { font-size: 10.5px; }
.rizhi-head-eyebrow [lang="en"]::before { content: "· "; }

.rizhi-head-title {
  margin: 0;
  font-family: var(--font-display);
  font-size: clamp(24px, 2.6vw, 32px);
  font-weight: 600;
  line-height: 1.25;
  letter-spacing: 0.04em;
  color: var(--color-text-primary);
}

/* The 青柠 highlighter under a name or key word in the title. */
.rizhi-head-title :deep(mark) {
  padding: 0 0.12em;
  color: inherit;
  background: linear-gradient(transparent 58%, var(--rizhi-citrus) 58%, var(--rizhi-citrus) 92%, transparent 92%);
}

.rizhi-head-sub {
  margin: 0;
  font-size: 13.5px;
  color: var(--color-text-tertiary);
}

.rizhi-head-date {
  flex: none;
  display: flex;
  align-items: center;
  gap: 10px;
  padding-bottom: 2px;
  color: var(--color-text-primary);
}

.rizhi-head-date b {
  font-family: var(--font-display);
  font-size: 46px;
  font-weight: 600;
  line-height: 0.9;
  color: var(--color-brand);
}

.rizhi-head-date span {
  display: flex;
  flex-direction: column;
  gap: 3px;
  padding-left: 10px;
  border-left: 1px solid var(--color-border);
}

.rizhi-head-date em {
  font-family: var(--font-display);
  font-style: normal;
  font-size: 14px;
  letter-spacing: 0.08em;
}

.rizhi-head-date small {
  font-size: 10px;
  font-weight: 600;
  letter-spacing: 0.2em;
  color: var(--color-text-muted);
}

/* A phone: the heading sits on a landscape band that bleeds to the screen edges. */
@media (max-width: 1023px) {
  .rizhi-head {
    overflow: hidden;
    min-height: 150px;
    margin: -18px calc(-1 * var(--portal-gutter, 14px)) 0;
    padding: 22px var(--portal-gutter, 18px) 18px;
    border-radius: 0 0 22px 22px;
  }

  .rizhi-head-scene { display: block; }

  .rizhi-head::after {
    content: "";
    position: absolute;
    inset: 0;
    background: linear-gradient(90deg, rgba(255, 255, 255, 0.82) 0, rgba(255, 255, 255, 0.5) 55%, rgba(255, 255, 255, 0) 80%);
    pointer-events: none;
  }

  .rizhi-head-copy,
  .rizhi-head-date { position: relative; z-index: 1; }
  .rizhi-head-copy { align-self: flex-start; }
  .rizhi-head-date { display: none; }
  .rizhi-head-sub { color: var(--color-text-secondary); }
}

@media (max-width: 480px) and (max-height: 740px), (max-width: 1023px) and (max-height: 480px) {
  .rizhi-head.is-compact { min-height: 0; padding-block: 16px 14px; }
  .is-compact :is(.rizhi-head-eyebrow, .rizhi-head-sub) { display: none; }
}

@media (min-width: 640px) and (max-width: 1023px) and (max-height: 480px) {
  .rizhi-head.is-compact { padding-block: 8px; }
}
</style>
