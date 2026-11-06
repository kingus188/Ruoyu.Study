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
    <StudentsPanel v-if="active === 'students'" :api="api" />
    <UploadsPanel v-else-if="active === 'uploads'" :api="api" />
    <QuotesPanel v-else-if="active === 'quotes'" :api="api" />
  </div>
</template>

<script setup lang="ts">
import { ref } from 'vue'
import { createConsoleApi, type ConsoleFetch } from '@shared/utils/consoleApi'
import StudentsPanel from './StudentsPanel.vue'
import UploadsPanel from './UploadsPanel.vue'
import QuotesPanel from '@shared/components/console/LoginQuotesPanel.vue'

const props = defineProps<{ fetch: ConsoleFetch, expire: () => void }>()

const api = createConsoleApi(props.fetch, props.expire)
const tabs = [{ id: 'students', label: '学生' }, { id: 'uploads', label: '上传记录' }, { id: 'quotes', label: '激励语' }] as const
const active = ref<(typeof tabs)[number]['id']>('students')
</script>
