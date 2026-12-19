<template>
  <div class="rp">
    <button class="rp-link" style="padding: 14px" @click="show = true">
      <div class="rp-row">
        <strong>{{ task.title }}</strong
        ><span class="tag">{{ states[task.state] }}</span>
      </div>
      <div class="rp-row">
        <span class="tag">错题重练</span>{{ subjects[task.subject] }} · {{ day(task.assignedAt) }}
        <span v-if="task.late" class="warning">逾期提交</span>
        <small v-if="task.deadline">截止 {{ day(task.deadline) }}</small>
      </div>
      <p v-if="task.state === 'completed'">
        共 {{ task.total }} 题 · 正确 {{ task.correct }} · 错误 {{ task.wrong }} · 未作答 {{ task.blank }}
      </p>
    </button>
    <PracticeTask
      v-if="show"
      :id="task.id"
      :student-id="studentId"
      :teacher="teacher"
      :fetcher="fetcher"
      @close="
        () => {
          show = false
          changed()
        }
      "
    />
  </div>
</template>
<script setup lang="ts">
import { ref } from 'vue'
import PracticeTask from './PracticeTask.vue'
import { states, subjects, day, changed, type Context, type Summary } from './practice'
defineProps<Context & { task: Summary }>()
const show = ref(false)
</script>
