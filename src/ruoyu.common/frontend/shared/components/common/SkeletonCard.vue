<template>
  <!-- Placeholders mirror the cards that replace them, so the page does not jump when data arrives. -->
  <div v-if="variant === 'homework'" class="skeleton-homework" role="status" aria-label="正在加载">
    <div class="skeleton-group-head" aria-hidden="true">
      <span class="bone bone-dot"></span>
      <span class="bone bone-group-label"></span>
      <span class="skeleton-group-rule"></span>
    </div>
    <div class="skeleton-hw-grid" aria-hidden="true">
      <div v-for="i in count" :key="i" class="skeleton-hw-card" :style="{ '--skeleton-delay': `${(i - 1) * 90}ms` }">
        <div class="skeleton-hw-head">
          <span class="bone bone-pill"></span>
          <span class="bone bone-pill bone-pill-wide"></span>
          <span class="bone bone-time"></span>
        </div>
        <span class="bone bone-hw-title" :class="{ 'is-short': i % 2 === 0 }"></span>
        <span class="bone bone-hw-sub"></span>
        <div class="skeleton-hw-foot">
          <span class="bone bone-status"></span>
          <span class="bone bone-cta"></span>
        </div>
      </div>
    </div>
  </div>

  <div v-else class="skeleton-list" role="status" aria-label="正在加载">
    <div v-for="i in count" :key="i" class="skeleton-card" aria-hidden="true" :style="{ '--skeleton-delay': `${(i - 1) * 90}ms` }">
      <div class="bone skeleton-image"></div>
      <div class="skeleton-info">
        <div class="bone skeleton-line skeleton-line-title"></div>
        <div class="bone skeleton-line skeleton-line-tag"></div>
        <div class="bone skeleton-line skeleton-line-desc"></div>
        <div class="bone skeleton-line skeleton-line-desc-short"></div>
      </div>
    </div>
  </div>
</template>

<script setup lang="ts">
withDefaults(defineProps<{
  count?: number
  /** `record`: thumbnail + text rows (mistake lists). `homework`: the homework card grid. */
  variant?: 'record' | 'homework'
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
  gap: 10px;
  padding-top: 4px;
}

.skeleton-line { height: 12px; }
.skeleton-line-title { width: 60%; height: 14px; }
.skeleton-line-tag { width: 40%; height: 10px; }
.skeleton-line-desc { width: 100%; }
.skeleton-line-desc-short { width: 80%; }

@media (max-width: 480px) {
  .skeleton-card { gap: 12px; padding: 12px; }
  .skeleton-image { width: 76px; height: 76px; border-radius: 10px; }
}

@media (min-width: 768px) {
  .skeleton-image { width: 108px; height: 108px; border-radius: var(--radius-lg); }
}

/* ---- homework variant: status group header + the same one/two-column card grid ---- */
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

.skeleton-group-rule {
  flex: 1;
  height: 1px;
  background: var(--color-border-subtle);
}

.skeleton-hw-grid {
  display: grid;
  grid-template-columns: minmax(0, 1fr);
  gap: 10px;
}



.skeleton-hw-card {
  position: relative;
  display: flex;
  flex-direction: column;
  padding: 14px 14px 14px 16px;
  overflow: hidden;
  background: var(--color-surface-elevated);
  border: 1px solid var(--color-border);
  border-radius: var(--radius-md);
  box-shadow: var(--shadow-rest);
}

.skeleton-hw-card::before {
  content: "";
  position: absolute;
  inset: 0 auto 0 0;
  width: 3px;
  background: var(--color-border);
}

.skeleton-hw-head {
  display: flex;
  align-items: center;
  gap: 6px;
  margin-bottom: 7px;
}

.bone-pill { width: 36px; height: 22px; }
.bone-pill-wide { width: 58px; border-radius: var(--radius-full); }
.bone-time { width: 52px; height: 10px; margin-left: auto; }
.bone-hw-title { width: 62%; height: 17px; margin: 4px 0 3px; }
.bone-hw-title.is-short { width: 48%; }
.bone-hw-sub { width: 34%; height: 11px; margin: 8px 0 3px; }

.skeleton-hw-foot {
  display: flex;
  align-items: center;
  justify-content: space-between;
  margin-top: 12px;
  padding-top: 10px;
  border-top: 1px dashed var(--color-border);
}

@media (min-width: 1024px) {
  .skeleton-hw-grid {
    grid-template-columns: repeat(2, minmax(0, 1fr));
    gap: 12px;
  }

  .skeleton-hw-card { padding: 18px 18px 18px 20px; }
}

.bone-status { width: 64px; height: 11px; }
.bone-cta { width: 64px; height: 28px; border-radius: var(--radius-full); }
</style>
