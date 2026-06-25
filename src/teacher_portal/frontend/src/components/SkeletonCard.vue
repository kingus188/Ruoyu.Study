<template>
  <div class="skeleton-list">
    <div v-for="i in count" :key="i" class="skeleton-card">
      <div class="skeleton-image"></div>
      <div class="skeleton-info">
        <div class="skeleton-line skeleton-line-title"></div>
        <div class="skeleton-line skeleton-line-tag"></div>
        <div class="skeleton-line skeleton-line-desc"></div>
        <div class="skeleton-line skeleton-line-desc-short"></div>
      </div>
    </div>
  </div>
</template>

<script setup lang="ts">
withDefaults(defineProps<{
  count?: number
}>(), {
  count: 3
})
</script>

<style scoped>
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
}

.skeleton-image {
  width: 96px;
  height: 96px;
  border-radius: 14px;
  flex-shrink: 0;
  background: var(--color-surface-subtle);
  background: linear-gradient(
    90deg,
    var(--color-surface-subtle) 25%,
    var(--color-border-subtle) 50%,
    var(--color-surface-subtle) 75%
  );
  background-size: 200% 100%;
  animation: skeletonShimmer 1.5s ease-in-out infinite;
}

.skeleton-info {
  flex: 1;
  min-width: 0;
  display: flex;
  flex-direction: column;
  gap: 10px;
  padding-top: 4px;
}

.skeleton-line {
  height: 12px;
  border-radius: 6px;
  background: var(--color-surface-subtle);
  background: linear-gradient(
    90deg,
    var(--color-surface-subtle) 25%,
    var(--color-border-subtle) 50%,
    var(--color-surface-subtle) 75%
  );
  background-size: 200% 100%;
  animation: skeletonShimmer 1.5s ease-in-out infinite;
}

.skeleton-line-title {
  width: 60%;
  height: 14px;
}

.skeleton-line-tag {
  width: 40%;
  height: 10px;
}

.skeleton-line-desc {
  width: 100%;
}

.skeleton-line-desc-short {
  width: 80%;
}

@keyframes skeletonShimmer {
  0% {
    background-position: 200% 0;
  }
  100% {
    background-position: -200% 0;
  }
}

@media (max-width: 480px) {
  .skeleton-card {
    gap: 12px;
    padding: 12px;
  }

  .skeleton-image {
    width: 76px;
    height: 76px;
    border-radius: 10px;
  }
}

@media (min-width: 768px) {
  .skeleton-image {
    width: 108px;
    height: 108px;
    border-radius: var(--radius-lg);
  }
}
</style>
