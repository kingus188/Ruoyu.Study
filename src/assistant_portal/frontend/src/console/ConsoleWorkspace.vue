<template>
  <div>
    <nav class="cx-tabs" aria-label="管理功能">
      <button
        v-for="tab in tabs"
        :key="tab.id"
        type="button"
        class="cx-tab"
        :aria-current="active === tab.id ? 'page' : undefined"
        @click="active = tab.id"
      >{{ tab.label }}</button>
    </nav>
    <AssistantsPanel v-if="active === 'assistants'" :api="api" />
    <QuotesPanel v-else-if="active === 'quotes'" :api="api" readers="助教" />
  </div>
</template>

<script setup lang="ts">
import { ref } from 'vue'
import QuotesPanel from '@shared/components/console/LoginQuotesPanel.vue'
import { createConsoleApi, type ConsoleFetch } from '@shared/utils/consoleApi'
import AssistantsPanel from './AssistantsPanel.vue'

const props = defineProps<{ fetch: ConsoleFetch, expire: () => void }>()

const api = createConsoleApi(props.fetch, props.expire)
const tabs = [{ id: 'assistants', label: '助教' }, { id: 'quotes', label: '激励语' }] as const
const active = ref<(typeof tabs)[number]['id']>('assistants')
</script>
