<template>
  <StudentsPanel v-if="section === 'students'" :api="api" />
  <UploadsPanel v-else-if="section === 'uploads'" :api="api" />
  <QuotesPanel v-else-if="section === 'quotes'" :api="api" :landing="LANDING" />
</template>

<script setup lang="ts">
import { createConsoleApi, type ConsoleFetch } from '@shared/utils/consoleApi'
import StudentsPanel from './StudentsPanel.vue'
import UploadsPanel from './UploadsPanel.vue'
import QuotesPanel from '@shared/components/console/LoginQuotesPanel.vue'
import { LANDING } from '../landing'

const props = defineProps<{ fetch: ConsoleFetch, expire: () => void, section: string }>()

const api = createConsoleApi(props.fetch, props.expire)
</script>
