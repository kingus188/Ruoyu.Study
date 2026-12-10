<template>
  <ConsoleShell portal-name="学生门户" landing-path="/console/" :sections="sections">
    <template #default="{ fetch, expire, section }">
      <ConsoleWorkspace :fetch="fetch" :expire="expire" :section="section" />
    </template>
  </ConsoleShell>
</template>

<script setup lang="ts">
import ConsoleShell, { type ConsoleSection } from '@shared/components/layout/ConsoleShell.vue'
import ConsoleWorkspace from './ConsoleWorkspace.vue'

const sections: ConsoleSection[] = [
  { id: 'students', label: '学生', icon: 'students', hint: '档案、关联登录账户与开放学科' },
  { id: 'uploads', label: '上传记录', icon: 'uploads', hint: '预览、旋转、重置状态，分配成错题' },
  { id: 'quotes', label: '激励语', icon: 'quotes', hint: '学生登录页轮换显示的句子' },
]
</script>
