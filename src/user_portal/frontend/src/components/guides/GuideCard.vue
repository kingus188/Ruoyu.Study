<template>
  <a class="guide-card" :class="{ compact }" :data-tone="guide.tone" :href="guide.href">
    <span class="card-stage" aria-hidden="true">
      <span class="card-phone"><img :src="guide.frames[cover]!.image" alt="" width="780" height="1360"></span>
    </span>
    <span class="card-copy">
      <span class="card-topic">{{ guide.topic }}</span>
      <strong>{{ guide.title }}</strong>
      <small>{{ guide.summary }}</small>
      <span class="card-foot">
        <span>{{ stepCount(guide) }} 步 · {{ guide.frames.length }} 张图示</span>
        <svg viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round"><path d="M5 12h14m-6.5-6.5L19 12l-6.5 6.5"/></svg>
      </span>
    </span>
  </a>
</template>

<script setup lang="ts">
import { stepCount, type Guide } from '../../utils/guides'

withDefaults(defineProps<{ guide: Guide; cover?: number; compact?: boolean }>(), { cover: 0, compact: false })
</script>

<style scoped>
.guide-card {
  --tone: var(--color-brand);
  display: flex;
  flex-direction: column;
  min-width: 0;
  overflow: hidden;
  border: 1px solid var(--color-border);
  border-radius: var(--radius-xl);
  background: var(--color-surface-elevated);
  box-shadow: var(--shadow-rest);
  color: var(--color-text-primary);
  text-decoration: none;
  transition: border-color 0.25s var(--ease-out-quart), box-shadow 0.25s var(--ease-out-quart), transform 0.25s var(--ease-out-quart);
}
.guide-card[data-tone="blue"] { --tone: var(--color-accent-blue); }

/* A phone rises out of the foot of the tinted stage. */
.card-stage {
  position: relative;
  display: block;
  height: 292px;
  overflow: hidden;
  background:
    radial-gradient(circle at 50% 118%, color-mix(in srgb, var(--tone) 26%, transparent), transparent 62%),
    color-mix(in srgb, var(--tone) 9%, var(--color-surface-elevated));
}
.card-phone {
  position: absolute;
  top: 34px;
  left: 50%;
  width: 252px;
  margin-left: -126px;
  padding: 6px;
  border-radius: 32px;
  background: var(--ink);
  box-shadow: 0 24px 48px -22px color-mix(in srgb, var(--ink) 60%, transparent);
  transition: transform 0.45s var(--ease-out-expo);
}
.card-phone img { display: block; width: 100%; height: auto; border-radius: 26px; background: #f3efe6; }

.card-copy { display: flex; flex: 1; flex-direction: column; padding: 22px 24px 20px; }
.card-topic { color: var(--tone); font-size: 12px; font-weight: 600; letter-spacing: 0.08em; }
.card-copy strong { margin-top: 6px; font-family: var(--font-display); font-size: 21px; font-weight: 600; letter-spacing: 0.02em; line-height: 1.4; text-wrap: balance; }
.card-copy small { margin-top: 6px; color: var(--color-text-secondary); font-size: 14px; line-height: 1.65; }
.card-foot {
  display: flex;
  align-items: center;
  justify-content: space-between;
  margin-top: auto;
  padding-top: 18px;
  color: var(--color-text-tertiary);
  font-size: 13px;
  font-variant-numeric: tabular-nums;
}
.card-foot svg { width: 20px; height: 20px; color: var(--tone); transition: transform 0.25s var(--ease-out-quart); }

/* One row: at the end of an article, and in the directory on phones. */
.guide-card.compact { flex-direction: row; align-items: stretch; }
.compact .card-stage { flex: 0 0 132px; height: auto; min-height: 132px; }
.compact .card-phone { top: 18px; width: 100px; margin-left: -50px; padding: 3px; border-radius: 16px; }
.compact .card-phone img { border-radius: 13px; }
.compact .card-copy { padding: 16px 18px; }
.compact .card-copy strong { font-size: 17px; }
.compact .card-copy small { font-size: 13px; }
.compact .card-foot { padding-top: 10px; }

.guide-card:focus-visible { outline: 2px solid var(--color-brand); outline-offset: 3px; }
@media (hover: hover) {
  .guide-card:hover { border-color: color-mix(in srgb, var(--tone) 45%, var(--color-border)); box-shadow: var(--shadow-hover); }
  .guide-card:hover .card-phone { transform: translateY(-10px); }
  .guide-card:hover .card-foot svg { transform: translateX(4px); }
}
@media (max-width: 600px) {
  .card-stage { height: 232px; }
  .card-phone { top: 26px; }
  .card-copy { padding: 18px 20px; }
  .compact .card-stage { flex-basis: 116px; height: auto; }
  .compact .card-phone { top: 18px; }
}
@media (prefers-reduced-motion: reduce) { .guide-card, .card-phone, .card-foot svg { transition: none; } }
</style>
