<template>
  <div class="rp">
    <button class="rp-plain rp-homework" @click="show = true">
      <span class="rp-mark">{{ subjects[task.subject] || '重练' }}</span>
      <span class="rp-grow">
        <strong>{{ task.title }}</strong>
        <span class="rp-row rp-muted">
          <span class="rp-tag">错题重练</span>
          <span class="rp-tag" :data-state="task.state">{{ states[task.state] }}</span>
          <span v-if="task.late" class="rp-warning">逾期提交</span>
          <time v-if="task.deadline" :title="exactLabel(task.deadline)"
            >{{ momentLabel(task.deadline) }} 截止</time
          >
          <time :title="exactLabel(task.assignedAt)">{{ momentLabel(task.assignedAt) }} 布置</time>
        </span>
        <span class="rp-counts" v-if="task.state === 'completed'">
          共 {{ task.total }} 题 · 正确 {{ task.correct }} · 错误 {{ task.wrong }} · 未作答 {{ task.blank }}
        </span>
      </span>
      <span class="rp-row rp-trail">
        <span class="rp-row rp-next" :class="{ 'rp-submit': !teacher && task.state === 'pending' }">
          <span>{{ action }}</span><PracticeIcon name="next" />
        </span>
      </span>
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
import PracticeIcon from './PracticeIcon.vue'
import { exactLabel, momentLabel } from '@shared/utils/dateTime'
import { computed, ref } from 'vue'
import PracticeTask from './PracticeTask.vue'
import { states, subjects, changed, type Context, type Summary } from './practice'
const props = defineProps<Context & { task: Summary }>()
const action = computed(() => {
  switch (props.task.state) {
    case 'pending':
      return props.teacher ? '查看试卷' : '去提交'
    case 'submitted':
      return '去批改'
    case 'failed':
      return '重新批改'
    case 'review':
      return '去核对'
    case 'completed':
      return '查看结果'
    default:
      return '查看详情'
  }
})
const show = ref(false)
</script>
