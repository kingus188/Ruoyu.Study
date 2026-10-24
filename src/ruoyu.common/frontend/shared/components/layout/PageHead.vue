<template>
  <header class="ip-page-head">
    <div class="ip-page-head-main">
      <div v-if="overline || overlineEn" class="ip-page-overline">
        <span v-if="overline" class="cn">{{ overline }}</span>
        <span v-if="overlineEn" class="en">{{ overlineEn }}</span>
      </div>
      <h1 class="ip-page-title">{{ title }}</h1>
      <p v-if="subtitle" class="ip-page-subtitle">{{ subtitle }}</p>
    </div>
    <div v-if="$slots.side || note" class="ip-page-side">
      <slot name="side">
        <span class="ip-page-note">{{ note }}</span>
      </slot>
    </div>
    <!-- Page actions stay visible on every width, unlike the desktop-only side note. -->
    <div v-if="$slots.actions" class="ip-page-actions">
      <slot name="actions" />
    </div>
  </header>
</template>

<script setup lang="ts">
withDefaults(defineProps<{
  title: string
  overline?: string
  overlineEn?: string
  subtitle?: string
  note?: string
}>(), {
  overline: '',
  overlineEn: '',
  subtitle: '',
  note: '',
})
</script>

<style scoped>
.ip-page-head {
  position: relative;
  display: flex;
  align-items: flex-end;
  justify-content: space-between;
  gap: 24px;
  padding: 4px 0 18px;
  border-bottom: 1px solid var(--color-border);
}

.ip-page-head::after {
  content: "";
  position: absolute;
  left: 0;
  bottom: -1px;
  width: 46px;
  height: 2px;
  background: var(--color-brand);
  opacity: 0.8;
}

.ip-page-head-main {
  flex: 1;
  min-width: 0;
}

.ip-page-overline {
  display: flex;
  align-items: center;
  gap: 8px;
  font-family: var(--font-mono);
  font-size: 9px;
  line-height: 1.2;
  letter-spacing: 0.14em;
  text-transform: uppercase;
  color: var(--color-text-muted);
  margin-bottom: 8px;
}

.ip-page-overline::before {
  content: "";
  width: 18px;
  height: 1px;
  background: var(--color-brand);
  opacity: 0.7;
}

.ip-page-overline .cn {
  color: var(--color-text-tertiary);
  letter-spacing: 0.08em;
}

.ip-page-title {
  font-family: var(--font-display);
  font-size: 34px;
  line-height: 1.18;
  font-weight: 600;
  letter-spacing: 0.04em;
  color: var(--color-text-primary);
}

.ip-page-subtitle {
  max-width: 62ch;
  margin-top: 7px;
  font-size: 13px;
  line-height: 1.7;
  color: var(--color-text-tertiary);
  text-wrap: pretty;
}

.ip-page-side {
  flex: none;
  padding-bottom: 4px;
}

.ip-page-actions {
  flex: none;
  display: flex;
  align-items: center;
  gap: 8px;
  padding-bottom: 4px;
}

.ip-page-side + .ip-page-actions {
  margin-left: -12px;
}

.ip-page-note {
  display: inline-flex;
  align-items: center;
  gap: 5px;
  font-size: 10.5px;
  color: var(--color-text-muted);
  white-space: nowrap;
}

@media (max-width: 1023px) {
  .ip-page-head {
    gap: 12px;
    padding-bottom: 14px;
  }

  .ip-page-title {
    font-size: 29px;
  }

  .ip-page-subtitle {
    font-size: 12.5px;
  }

  .ip-page-side {
    display: none;
  }

  .ip-page-actions {
    align-self: flex-start;
    margin-top: 22px;
    padding-bottom: 0;
  }
}

@media (max-width: 380px) {
  .ip-page-title {
    font-size: 27px;
  }
}
</style>
