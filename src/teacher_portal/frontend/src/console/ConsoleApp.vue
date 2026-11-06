<template>
  <!-- Teacher Web is published under /teacher; the console API is /teacher/api/console. -->
  <ConsoleShell portal-name="教师门户" landing-path="/teacher/console/" api-base="/teacher">
    <template #default="{ fetch, expire }">
      <ConsoleWorkspace :fetch="fetch" :expire="expire" />
    </template>
  </ConsoleShell>
</template>

<script setup lang="ts">
import ConsoleShell from '@shared/components/layout/ConsoleShell.vue'
import ConsoleWorkspace from './ConsoleWorkspace.vue'
</script>
