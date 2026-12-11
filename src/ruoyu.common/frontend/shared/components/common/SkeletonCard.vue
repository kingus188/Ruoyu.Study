<template>
  <!-- Placeholders mirror the cards that replace them, so the page does not jump when data arrives. -->
  <div v-if="variant === 'homework-rows'" class="skeleton-homework" role="status" aria-label="正在加载">
    <div class="skeleton-group-head" aria-hidden="true">
      <span class="bone bone-dot"></span>
      <span class="bone bone-group-label"></span>
    </div>
    <div class="skeleton-hw-rows" aria-hidden="true">
      <div v-for="i in count" :key="i" class="skeleton-hw-row" :style="{ '--skeleton-delay': `${(i - 1) * 90}ms` }">
        <span class="bone bone-mark"></span>
        <span class="skeleton-hw-row-main">
          <span class="bone bone-hw-title" :class="{ 'is-short': i % 2 === 0 }"></span>
          <span class="bone bone-hw-sub"></span>
        </span>
        <span class="bone bone-cta"></span>
      </div>
    </div>
  </div>

  <!-- A detail drawer's body: optional photo, then labelled text sections. It gives the drawer its loaded
       proportions up front, so the sheet opens at its working size instead of snapping from a spinner. -->
  <div v-else-if="variant === 'detail'" class="skeleton-detail" :class="{ 'skeleton-detail--media': media }" role="status" aria-label="正在加载">
    <span v-if="media" class="bone bone-media" aria-hidden="true"></span>
    <div class="skeleton-detail-text" aria-hidden="true">
      <div v-for="i in count" :key="i" class="skeleton-detail-section" :style="{ '--skeleton-delay': `${i * 90}ms` }">
        <span class="bone bone-detail-label"></span>
        <span class="bone bone-detail-line"></span>
        <span class="bone bone-detail-line" :class="i % 2 ? 'is-short' : 'is-mid'"></span>
      </div>
    </div>
  </div>

  <div v-else class="skeleton-list" role="status" aria-label="正在加载">
    <div v-for="i in count" :key="i" class="skeleton-card" aria-hidden="true" :style="{ '--skeleton-delay': `${(i - 1) * 90}ms` }">
      <div class="bone skeleton-image"></div>
      <div class="skeleton-info">
        <div class="skeleton-heading">
          <span class="bone skeleton-subject"></span>
          <span class="bone skeleton-time"></span>
        </div>
        <div class="bone skeleton-line skeleton-line-desc"></div>
        <div class="bone skeleton-line skeleton-line-desc-short"></div>
      </div>
    </div>
  </div>
</template>

<script setup lang="ts">
withDefaults(defineProps<{
  count?: number
  /**
   * `record`: thumbnail + text rows (mistake lists). `homework-rows`: the grouped homework list of both portals.
   * `detail`: the body of a detail drawer; `count` is its number of text sections.
   */
  variant?: 'record' | 'homework-rows' | 'detail'
  /** `detail` only: lead with a photo block, for drawers whose content opens on an image. */
  media?: boolean
}>(), {
  count: 3,
  variant: 'record',
})
</script>

<style scoped>
/* One shimmer sweeps across every bone together instead of each block pulsing on its own. */
.bone {
  display: block;
  border-radius: 6px;
  background-color: var(--color-surface-subtle);
  background-image: linear-gradient(
    100deg,
    transparent 30%,
    color-mix(in srgb, var(--paper-high) 70%, transparent) 50%,
    transparent 70%
  );
  background-size: 220% 100%;
  background-repeat: no-repeat;
  animation: skeletonShimmer 1.6s var(--ease-in-out-quart) infinite;
  animation-delay: var(--skeleton-delay, 0ms);
}

@keyframes skeletonShimmer {
  0% { background-position: 160% 0; }
  100% { background-position: -60% 0; }
}

@media (prefers-reduced-motion: reduce) {
  .bone { animation: none; background-image: none; }
}

/* ---- record variant (mistake lists) ---- */
.skeleton-list {
  display: flex;
  flex-direction: column;
  gap: 12px;
}

.skeleton-card {
  display: flex;
  gap: 14px;
  padding: 14px;
  background: var(--color-surface-elevated);
  border: 1px solid var(--color-border);
  border-radius: var(--radius-lg);
  box-shadow: var(--shadow-rest);
}

.skeleton-image {
  width: 96px;
  height: 96px;
  border-radius: 14px;
  flex-shrink: 0;
}

.skeleton-info {
  flex: 1;
  min-width: 0;
  display: flex;
  flex-direction: column;
  justify-content: center;
  gap: 10px;
}

.skeleton-heading { display: flex; align-items: center; justify-content: space-between; gap: 12px; min-height: 22px; }
.skeleton-subject { width: 76px; height: 20px; }
.skeleton-time { width: 42px; height: 10px; }
.skeleton-line { height: 12px; }
.skeleton-line-desc { width: 100%; }
.skeleton-line-desc-short { width: 80%; }

@media (max-width: 480px) {
  .skeleton-card { gap: 12px; padding: 12px; }
  .skeleton-image { width: 76px; height: 76px; border-radius: 10px; }
}

@media (min-width: 768px) {
  .skeleton-image { width: 108px; height: 108px; border-radius: var(--radius-lg); }
}

/* ---- homework-rows variant: status group header + one grouped surface of list rows ---- */
.skeleton-homework {
  display: flex;
  flex-direction: column;
  gap: 10px;
}

.skeleton-group-head {
  display: flex;
  align-items: center;
  gap: 8px;
  height: 18px;
}

.bone-dot { width: 6px; height: 6px; border-radius: 50%; }
.bone-group-label { width: 52px; height: 10px; }

.skeleton-hw-rows {
  display: flex;
  flex-direction: column;
  border: 1px solid var(--color-border);
  border-radius: 16px;
  background: var(--color-surface-elevated);
  box-shadow: var(--shadow-rest);
  overflow: hidden;
}
.skeleton-hw-row {
  display: flex;
  align-items: center;
  gap: 14px;
  min-height: 72px;
  padding: 14px 18px 14px 16px;
}
.skeleton-hw-row + .skeleton-hw-row { box-shadow: inset 0 1px 0 var(--color-border-subtle); }
.skeleton-hw-row-main { display: flex; flex: 1; flex-direction: column; min-width: 0; }
.bone-mark { flex: none; width: 44px; height: 44px; border-radius: 12px; }
.bone-hw-title { width: 46%; height: 17px; }
.bone-hw-title.is-short { width: 34%; }
.bone-hw-sub { width: 28%; height: 11px; margin-top: 9px; }
.bone-cta { flex: none; width: 64px; height: 28px; border-radius: var(--radius-full); }

/* ---- detail variant: the body of a detail drawer ---- */
.skeleton-detail,
.skeleton-detail-text {
  display: flex;
  flex-direction: column;
  gap: 24px;
}
.skeleton-detail { padding-block: 4px 8px; }
/* The photo frame matches RecordPhotoGallery: on phones a mistake photo sits above its recap at 1.9:1 (capped at
   38svh) with a 14px gap; from 768px it is 8:5, capped at 56svh, beside the text. */
.bone-media { width: 100%; aspect-ratio: 1.9; max-height: 38svh; border-radius: var(--radius-lg); }
.skeleton-detail--media { gap: 14px; padding-top: 0; }
/* Photo and text sit side by side from 768px, on the even split RecordPhotoGallery gives a mistake and its recap. */
@media (min-width: 768px) {
  .skeleton-detail--media {
    display: grid;
    grid-template-columns: repeat(2, minmax(0, 1fr));
    align-items: start;
    gap: clamp(16px, 2vw, 28px);
    padding-block: 0;
  }
  .skeleton-detail--media .bone-media { aspect-ratio: 8 / 5; max-height: 56svh; }
}
.skeleton-detail-section { display: flex; flex-direction: column; gap: 10px; }
.bone-detail-label { width: 72px; height: 11px; margin-bottom: 2px; }
.bone-detail-line { width: 100%; height: 13px; }
.bone-detail-line.is-short { width: 58%; }
.bone-detail-line.is-mid { width: 82%; }
</style>
