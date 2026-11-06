<template>
  <!-- Assistant Web is published under /assistant; the console API is /assistant/api/console. -->
  <ConsoleShell portal-name="助教门户" landing-path="/assistant/console/" api-base="/assistant">
    <template #default="{ fetch, expire }">
      <ConsoleWorkspace :fetch="fetch" :expire="expire" />
    </template>
  </ConsoleShell>
</template>

<script setup lang="ts">
import ConsoleShell from '@shared/components/layout/ConsoleShell.vue'
import ConsoleWorkspace from './ConsoleWorkspace.vue'
</script>
