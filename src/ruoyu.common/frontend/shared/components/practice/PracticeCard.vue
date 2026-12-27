<template>
  <!-- A re-practice paper in a homework list. The row follows the portal's own homework row beside it:
       the student list leads with the subject, the teacher board with a seal for the state. -->
  <div class="practice-row" :class="[teacher ? 'is-teacher' : 'is-student', `tone-${tone}`]">
    <button type="button" class="rp-homework" @click="$emit('open')">
      <span v-if="teacher" class="row-mark" aria-hidden="true"><PracticeIcon :name="sealIcon" /></span>
      <span v-else class="row-mark" :data-subject="getSubjectClass(subject)">{{ subject || '重练' }}</span>

      <span class="row-main">
        <strong class="row-title">{{ task.title }}</strong>
        <span class="row-facts ip-facts">
          <span v-if="teacher && subject && !hideSubject" class="ip-subject" :data-subject="getSubjectClass(subject)">{{ subject }}</span>
          <span class="row-status" :class="{ 'is-heard': statusInHeading }" :data-state="task.state"><i aria-hidden="true"></i>{{ states[task.state] }}</span>
          <span class="row-kind ip-tag" data-tone="brand">错题重练</span>
          <span v-if="task.late" class="row-late ip-tag" data-tone="red">逾期提交</span>
          <span v-if="task.state === 'completed'">
            共 {{ task.total }} 题 · 正确 {{ task.correct }} · 错误 {{ task.wrong }} · 未作答 {{ task.blank }}
          </span>
          <!-- The deadline and the 布置 day wrap as one unit, so a wrapped line does not hold the day alone. -->
          <span class="ip-facts-tail">
            <time v-if="task.deadline && !closed" :title="exactLabel(task.deadline)">截止 {{ momentLabel(task.deadline) }}</time>
            <time class="row-assigned" :title="exactLabel(task.assignedAt)">{{ dayLabel(task.assignedAt) }} 布置</time>
          </span>
        </span>
      </span>

      <span class="row-trail"><span class="row-action" :class="{ 'is-primary': primary }">
        <span class="row-action-text">{{ action }}</span>
        <svg width="13" height="13" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.8" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true"><polyline points="9 18 15 12 9 6" /></svg>
      </span></span>
    </button>
  </div>
</template>
<script setup lang="ts">
import PracticeIcon from './PracticeIcon.vue'
import { dayLabel, exactLabel, momentLabel } from '@shared/utils/dateTime'
import { getSubjectClass } from '@shared/utils/record'
import { computed } from 'vue'
import { states, subjects, type Summary } from './practice'
const props = defineProps<{
  task: Summary
  teacher?: boolean
  /** The teacher board is already scoped to one subject, so its name would repeat on every row. */
  hideSubject?: boolean
}>()
defineEmits<{ open: [] }>()
const subject = computed(() => subjects[props.task.subject] || '')
const closed = computed(() => ['completed', 'canceled'].includes(props.task.state))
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
/** The next step reads as a button for the side it waits on, as on the homework rows. */
const primary = computed(() => ['submitted', 'failed', 'review', ...(props.teacher ? [] : ['pending'])].includes(props.task.state))
const tone = computed(() => {
  switch (props.task.state) {
    case 'pending':
      return 'waiting'
    case 'failed':
      return 'failed'
    case 'completed':
      return 'done'
    case 'canceled':
      return 'closed'
    default:
      return 'working'
  }
})
/** The group heading above the row already reads 待提交 / 待批阅 / 已批阅; only a state it does not name is drawn. */
const statusInHeading = computed(() => (props.teacher ? ['submitted', 'completed'] : ['pending', 'completed']).includes(props.task.state))
const sealIcon = computed(() => (tone.value === 'done' ? 'check' : tone.value === 'waiting' || tone.value === 'closed' ? 'paper' : 'edit'))
</script>
<style scoped>
.practice-row { position: relative; min-width: 0; border-radius: inherit; container: practice-row / inline-size; }
.tone-waiting { --tone: var(--color-accent-yellow); --tone-bg: var(--color-accent-yellow-bg); --tone-line: var(--color-accent-yellow-border); }
.tone-working { --tone: var(--color-accent-blue); --tone-bg: var(--color-accent-blue-bg); --tone-line: var(--color-accent-blue-border); }
.tone-failed { --tone: var(--color-accent-red); --tone-bg: var(--color-accent-red-bg); --tone-line: var(--color-accent-red-border); }
.tone-done { --tone: var(--color-accent-green); --tone-bg: var(--color-accent-green-bg); --tone-line: var(--color-accent-green-border); }
.tone-closed { --tone: var(--color-text-tertiary); --tone-bg: var(--color-surface-subtle); --tone-line: var(--color-border); }

.rp-homework {
  display: grid;
  grid-template-columns: auto minmax(0, 1fr) auto;
  grid-template-areas: "mark main trail";
  align-items: center;
  column-gap: 14px;
  width: 100%;
  min-height: 72px;
  padding: 14px 18px 14px 16px;
  border: 0;
  border-radius: inherit;
  background: transparent;
  color: var(--color-text-primary);
  font: inherit;
  text-align: left;
  cursor: pointer;
  transition: background-color 0.2s var(--ease-out-quart);
  -webkit-tap-highlight-color: transparent;
}
.is-teacher .rp-homework { min-height: 74px; padding: 15px 20px 15px 16px; }
.rp-homework:focus-visible { outline: 2px solid var(--color-brand); outline-offset: -2px; }
.rp-homework:active { background: color-mix(in srgb, var(--color-surface-subtle) 70%, transparent); }
@media (hover: hover) {
  .rp-homework:hover { background: color-mix(in srgb, var(--color-surface-subtle) 55%, transparent); }
  .rp-homework:hover .row-title { color: var(--color-brand); }
  .rp-homework:hover .row-action:not(.is-primary) { color: var(--color-brand); }
  .rp-homework:hover .row-action.is-primary { background: color-mix(in srgb, var(--color-brand) 86%, black); }
  .rp-homework:hover .row-action svg { transform: translateX(2px); }
}

.row-mark {
  grid-area: mark;
  display: grid;
  place-items: center;
  width: 44px;
  height: 44px;
  border-radius: 12px;
  background: var(--subject-tint, var(--color-surface-subtle));
  color: var(--subject-ink, var(--color-text-secondary));
  box-shadow: inset 0 0 0 1px color-mix(in srgb, currentColor 14%, transparent);
  font: 600 13px/1 var(--font-display);
  letter-spacing: 0.04em;
  white-space: nowrap;
}
.is-teacher .row-mark { width: 42px; height: 42px; background: var(--tone-bg); color: var(--tone); }

.row-main { grid-area: main; display: flex; flex-direction: column; gap: 5px; min-width: 0; }
.row-title {
  overflow: hidden;
  font: 600 15.5px/1.4 var(--font-display);
  letter-spacing: 0.015em;
  text-overflow: ellipsis;
  white-space: nowrap;
  transition: color 0.2s var(--ease-out-quart);
}
.row-facts { color: var(--color-text-tertiary); font-size: 12px; line-height: 20px; }
.row-facts > * { white-space: nowrap; }
.row-assigned { color: var(--color-text-muted); }

.row-status { display: inline-flex; align-items: center; gap: 6px; color: var(--tone); font-weight: 600; }
.row-status > i { width: 7px; height: 7px; margin-left: 3px; border-radius: 50%; background: currentColor; box-shadow: 0 0 0 3px color-mix(in srgb, currentColor 16%, transparent); }
.row-status.is-heard { position: absolute; width: 1px; height: 1px; overflow: hidden; clip: rect(0 0 0 0); }
/* The teacher list labels the state with a tag, in the shape of .ip-tag. */
.is-teacher .row-status:not(.is-heard) { height: 20px; padding: 0 7px; border: 1px solid var(--tone-line); border-radius: 6px; background: var(--tone-bg); font-size: 11.5px; letter-spacing: 0.02em; }
.is-teacher .row-status > i { display: none; }
.is-teacher :is(.row-kind, .row-late) { margin-left: 6px; }
.is-teacher :is(.row-kind, .row-late)::before { display: none; }
.is-teacher .row-status.is-heard + .row-kind { margin-left: var(--facts-gap); }

.row-trail { grid-area: trail; display: flex; align-items: center; justify-content: flex-end; }
.row-action {
  display: inline-flex;
  align-items: center;
  justify-content: flex-end;
  gap: 2px;
  color: var(--color-text-tertiary);
  font-size: 12px;
  white-space: nowrap;
  transition: color 0.2s var(--ease-out-quart), background-color 0.2s var(--ease-out-quart);
}
.is-teacher .row-action { font-size: 12.5px; font-weight: 500; }
.row-action svg { flex: none; transition: transform 0.2s var(--ease-out-quart); }
.row-action.is-primary {
  height: 32px;
  padding: 0 10px 0 15px;
  border-radius: var(--radius-full);
  background: var(--color-brand);
  color: var(--color-surface-elevated);
  font-size: 12.5px;
  font-weight: 600;
  letter-spacing: 0.06em;
  box-shadow: 0 1px 2px color-mix(in srgb, var(--color-brand) 30%, transparent), inset 0 1px 0 rgba(255, 255, 255, 0.12);
}

/* 明窗 from 900px: the student list is a grid of cards, so the next step sits on a hairline at the card's foot. */
@media (min-width: 900px) {
  :root[data-skin="mingchuang"] .is-student .rp-homework {
    grid-template-columns: auto minmax(0, 1fr);
    grid-template-rows: 1fr auto;
    grid-template-areas: "mark main" "trail trail";
    align-items: start;
    row-gap: 14px;
    height: 100%;
    padding: 18px 18px 14px;
  }
  :root[data-skin="mingchuang"] .is-student .row-trail { padding-top: 12px; border-top: 1px solid var(--color-border-subtle); }
  :root[data-skin="mingchuang"] .is-student .row-action.is-primary { padding: 0 12px 0 14px; border-radius: 10px; }
}

/* Phones, at the width where each portal's homework rows change. */
@media (max-width: 767px) {
  .is-student .rp-homework { column-gap: 12px; min-height: 68px; padding: 13px 14px 13px 12px; }
  .is-student .row-mark { align-self: start; width: 40px; height: 40px; margin-top: 1px; border-radius: 11px; font-size: 12px; }
  .is-student .row-title { display: -webkit-box; -webkit-box-orient: vertical; -webkit-line-clamp: 2; font-size: 15px; white-space: normal; text-wrap: balance; }
  .is-student .row-facts { --facts-gap: 12px; font-size: 11.5px; }
  .is-student .row-action:not(.is-primary) .row-action-text { position: absolute; width: 1px; height: 1px; overflow: hidden; clip: rect(0 0 0 0); }
  .is-student .row-action.is-primary { height: 30px; padding: 0 8px 0 12px; font-size: 12px; letter-spacing: 0.04em; }
}
@container practice-row (max-width: 639px) {
  .is-teacher .rp-homework {
    grid-template-columns: auto minmax(0, 1fr);
    grid-template-areas: "mark main" "mark trail";
    align-items: start;
    row-gap: 10px;
    padding: 14px 14px 13px 12px;
    column-gap: 12px;
  }
  .is-teacher .row-mark { width: 40px; height: 40px; margin-top: 1px; border-radius: 11px; }
  .is-teacher .row-title { display: -webkit-box; -webkit-box-orient: vertical; -webkit-line-clamp: 2; font-size: 15px; white-space: normal; text-wrap: balance; }
  .is-teacher .row-facts { --facts-gap: 12px; font-size: 11.5px; }
  .is-teacher .row-trail { min-height: 28px; }
}
@media (prefers-reduced-motion: reduce) {
  .rp-homework, .row-title, .row-action, .row-action svg { transition: none; }
}
</style>
