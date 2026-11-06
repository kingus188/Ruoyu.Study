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
    <TeachersPanel v-if="active === 'teachers'" :api="api" />
    <MistakesPanel v-else-if="active === 'mistakes'" :api="api" />
  </div>
</template>

<script setup lang="ts">
import { ref } from 'vue'
import { createConsoleApi, type ConsoleFetch } from '@shared/utils/consoleApi'
import TeachersPanel from './TeachersPanel.vue'
import MistakesPanel from './MistakesPanel.vue'

const props = defineProps<{ fetch: ConsoleFetch, expire: () => void }>()

const api = createConsoleApi(props.fetch, props.expire)
const tabs = [{ id: 'teachers', label: '教师' }, { id: 'mistakes', label: '错题' }] as const
const active = ref<(typeof tabs)[number]['id']>('teachers')
</script>
