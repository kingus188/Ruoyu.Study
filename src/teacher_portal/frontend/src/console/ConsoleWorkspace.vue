<template>
  <TeachersPanel v-if="section === 'teachers'" :api="api" />
  <MistakesPanel v-else-if="section === 'mistakes'" :api="api" />
  <QuotesPanel v-else-if="section === 'quotes'" :api="api" :landing="LANDING" readers="教师" />
</template>

<script setup lang="ts">
import { createConsoleApi, type ConsoleFetch } from '@shared/utils/consoleApi'
import TeachersPanel from './TeachersPanel.vue'
import MistakesPanel from './MistakesPanel.vue'
import QuotesPanel from '@shared/components/console/LoginQuotesPanel.vue'
import { LANDING } from '../landing'

const props = defineProps<{ fetch: ConsoleFetch, expire: () => void, section: string }>()

const api = createConsoleApi(props.fetch, props.expire)
</script>
