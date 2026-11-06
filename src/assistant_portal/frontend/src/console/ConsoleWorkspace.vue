<template>
  <div>
    <nav class="cx-tabs" aria-label="管理功能">
      <button type="button" class="cx-tab" aria-current="page">助教</button>
    </nav>
    <AssistantsPanel :api="api" />
  </div>
</template>

<script setup lang="ts">
import { createConsoleApi, type ConsoleFetch } from '@shared/utils/consoleApi'
import AssistantsPanel from './AssistantsPanel.vue'

const props = defineProps<{ fetch: ConsoleFetch, expire: () => void }>()

const api = createConsoleApi(props.fetch, props.expire)
</script>
