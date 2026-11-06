<template>
  <div>
    <nav class="cx-tabs" role="tablist" aria-label="管理功能">
      <button
        v-for="tab in tabs"
        :key="tab.id"
        type="button"
        role="tab"
        class="cx-tab"
        :aria-selected="active === tab.id"
        @click="active = tab.id"
      >{{ tab.label }}</button>
    </nav>
    <StudentsPanel v-if="active === 'students'" :api="api" />
  </div>
</template>

<script setup lang="ts">
import { ref } from 'vue'
import { createConsoleApi, type ConsoleFetch } from '@shared/utils/consoleApi'
import StudentsPanel from './StudentsPanel.vue'

const props = defineProps<{ fetch: ConsoleFetch, expire: () => void }>()

const api = createConsoleApi(props.fetch, props.expire)
const tabs = [{ id: 'students', label: '学生' }] as const
const active = ref<(typeof tabs)[number]['id']>('students')
</script>
