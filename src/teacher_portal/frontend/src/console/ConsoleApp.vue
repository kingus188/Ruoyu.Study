<template>
  <!-- Teacher Web is published under /teacher; the console API is /teacher/api/console. -->
  <ConsoleShell portal-name="教师门户" landing-path="/teacher/console/" api-base="/teacher" :sections="sections">
    <template #default="{ fetch, expire, section }">
      <ConsoleWorkspace :fetch="fetch" :expire="expire" :section="section" />
    </template>
  </ConsoleShell>
</template>

<script setup lang="ts">
import ConsoleShell, { type ConsoleSection } from '@shared/components/layout/ConsoleShell.vue'
import ConsoleWorkspace from './ConsoleWorkspace.vue'

const sections: ConsoleSection[] = [
  { id: 'teachers', label: '教师', icon: 'teachers', hint: '设为教师、负责学科与学生端权限' },
  { id: 'mistakes', label: '错题', icon: 'mistakes', hint: '按学生和状态查询，修正学科或年级' },
  { id: 'quotes', label: '激励语', icon: 'quotes', hint: '教师登录页轮换显示的句子' },
]
</script>
