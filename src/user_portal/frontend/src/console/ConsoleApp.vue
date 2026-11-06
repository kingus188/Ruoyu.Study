<template>
  <ConsoleShell portal-name="学生门户" landing-path="/console/">
    <section class="console-empty">
      <h1>学生门户管理端</h1>
      <p>管理功能会陆续迁入这里，目前还没有可用的功能。</p>
    </section>
  </ConsoleShell>
</template>

<script setup lang="ts">
import ConsoleShell from '@shared/components/layout/ConsoleShell.vue'
</script>

<style scoped>
.console-empty {
  padding: 28px;
  border: 1px dashed var(--color-border-hover);
  border-radius: var(--radius-lg);
  color: var(--color-text-secondary);
}

.console-empty h1 {
  font-family: var(--font-display);
  font-size: 22px;
  font-weight: 500;
  color: var(--color-text-primary);
}

.console-empty p {
  margin-top: 10px;
  font-size: 14px;
  line-height: 1.8;
}
</style>
