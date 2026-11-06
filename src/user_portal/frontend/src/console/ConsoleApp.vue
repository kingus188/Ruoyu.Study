<template>
  <ConsoleShell portal-name="学生门户" landing-path="/console/">
    <template #default="{ fetch, expire }">
      <ConsoleWorkspace :fetch="fetch" :expire="expire" />
    </template>
  </ConsoleShell>
</template>

<script setup lang="ts">
import ConsoleShell from '@shared/components/layout/ConsoleShell.vue'
import ConsoleWorkspace from './ConsoleWorkspace.vue'
</script>
