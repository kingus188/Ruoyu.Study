<template>
  <section class="ip-page page-overline-row collection-header" :data-section="collection">
    <div class="page-overline"><h1 class="cn">收录</h1><span lang="en">COLLECTION</span></div>
    <div v-glide class="collection-switch" role="group" aria-label="收录分类">
      <button type="button" :aria-pressed="collection === 'book'" @click="collection = 'book'">错题本</button>
      <button type="button" :aria-pressed="collection === 'exams'" @click="collection = 'exams'">考试档案</button>
      <button type="button" :aria-pressed="collection === 'reports'" @click="collection = 'reports'">学情分析</button>
    </div>
  </section>
</template>

<script setup lang="ts">
import { vGlide } from '../../utils/glide'

const collection = defineModel<'book' | 'exams' | 'reports'>({ required: true })
</script>

<style scoped>
/* An open paper or report is a page of its own: its back bar takes the heading's place at the top.
   The section is named because a draft can keep the exam browser mounted while the student visits the book. */
:global(.portal-view:has(> .collection-header[data-section="exams"] + .exams > .topline)),
:global(.portal-view:has(> .collection-header[data-section="reports"] + .analysis-archive > .topline)) {
  padding-top: 0;
  background: var(--paper);
}
.collection-header[data-section="exams"]:has(+ .exams > .topline),
.collection-header[data-section="reports"]:has(+ .analysis-archive > .topline) { display: none; }
.collection-header { flex-direction: row; margin-bottom: 22px; }
.collection-switch {
  display: grid;
  grid-template-columns: repeat(3, minmax(0, 1fr));
  gap: 4px;
  width: 100%;
  max-width: 360px;
  padding: 4px;
  border: 1px solid var(--color-border-subtle);
  border-radius: var(--radius-full);
  background: var(--color-surface-subtle);
  --glide-shadow: 0 1px 2px rgba(32, 43, 38, 0.08), 0 0 0 1px var(--color-border-subtle);
}
.collection-switch button {
  min-height: 38px;
  padding: 0 4px;
  border: 0;
  border-radius: var(--radius-full);
  background: transparent;
  color: var(--color-text-tertiary);
  font: 500 14px/1 var(--font-sans);
  letter-spacing: 0.04em;
  cursor: pointer;
  transition: color 0.2s var(--ease-out-quart), background-color 0.2s var(--ease-out-quart), box-shadow 0.2s var(--ease-out-quart);
}
/* The gliding thumb (ink-paper.css) carries the raised paper; the chosen label only changes ink. */
.collection-switch[data-glide] button[aria-pressed=true] { background: transparent; box-shadow: none; }
.collection-switch button:hover { color: var(--color-text-primary); }
.collection-switch button[aria-pressed=true] {
  color: var(--color-brand);
  background: var(--color-surface-elevated);
  font-weight: 600;
  box-shadow: 0 1px 2px rgba(32, 43, 38, 0.08), 0 0 0 1px var(--color-border-subtle);
}
.collection-switch button:focus-visible { outline: 2px solid var(--color-brand); outline-offset: 1px; }
/* Beside the heading the switch is as high as the heading's line, so every page's heading sits at one height. */
@media (min-width: 601px) {
  .collection-switch { padding: 3px; }
  .collection-switch button { min-height: 32px; }
}
@media (max-width: 600px) { .collection-switch { max-width: none; } }
@media (prefers-reduced-motion: reduce) { .collection-switch button { transition: none; } }
</style>
