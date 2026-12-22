<template>
  <aside class="rizhi-aside" aria-label="今日旁注">
    <section class="ra-card ra-student">
      <span class="ra-avatar" aria-hidden="true">{{ initial }}</span>
      <span class="ra-student-copy">
        <b>{{ studentName || '未选择学生' }}</b>
        <small>{{ studentName ? studentSub || '年级未设置' : '选择学生后开始' }}</small>
      </span>
      <button v-if="canSwitch || !studentName" type="button" class="ra-link" @click="emit('students')">{{ studentName ? '切换' : '选择' }}</button>
    </section>

    <section class="ra-card ra-verse" aria-label="今日一句">
      <p class="ra-verse-text">日知其所亡，<br>月无忘其所能。</p>
      <p class="ra-verse-source">论语 · 子张</p>
      <span class="ra-stamp" aria-hidden="true">日知</span>
    </section>

    <section class="ra-card ra-homework" aria-labelledby="ra-homework-title">
      <header class="ra-head">
        <h2 id="ra-homework-title">待办作业</h2>
        <button type="button" class="ra-link" @click="emit('homework', null)">全部</button>
      </header>
      <p v-if="state === 'loading'" class="ra-note ip-loading" role="status">正在读取…</p>
      <p v-else-if="state === 'error'" class="ra-note">暂时读不到作业 <button type="button" class="ra-link" @click="load">重试</button></p>
      <p v-else-if="!items.length" class="ra-note">最近两周没有待提交的作业</p>
      <ul v-else class="ra-list">
        <li v-for="item in items" :key="item.id">
          <button type="button" class="ra-item" @click="emit('homework', item.id)">
            <span class="ra-subject" :data-subject="getSubjectClass(subjectName(item.subject))">{{ subjectName(item.subject) }}</span>
            <span class="ra-item-copy">
              <b>{{ item.title || '作业' }}</b>
              <small>{{ deadlineText(item.deadline) }}</small>
            </span>
          </button>
        </li>
      </ul>
      <p v-if="total > items.length" class="ra-more">还有 {{ total - items.length }} 项</p>
    </section>
  </aside>
</template>

<script setup lang="ts">
/**
 * 日知 skin, wide desktops: the context column beside 日常. It reads only what the portal already
 * offers (the current student and the 待提交 homework of the last two weeks) and opens the matching
 * page; it stores nothing.
 */
import { computed, onBeforeUnmount, ref, watch } from 'vue'
import { useHomework, type HomeworkView } from '../composables/useHomework'
import { homeworkDateBounds, recentHomeworkRange } from '../utils/homeworkDates'
import { dayLabel } from '@shared/utils/dateTime'
import { getSubjectClass } from '@shared/utils/record'

const props = defineProps<{
  studentId: string
  studentName: string
  studentSub: string
  canSwitch: boolean
}>()

const emit = defineEmits<{
  students: []
  /** Open the homework page, at one task when an id is given. */
  homework: [id: string | null]
}>()

const SUBJECT_NAMES: Record<number, string> = {
  1: '语文', 2: '数学', 3: '英语', 4: '物理', 5: '化学',
  6: '生物', 7: '历史', 8: '地理', 9: '政治',
}
const subjectName = (subject: number) => SUBJECT_NAMES[subject] || '作业'
const deadlineText = (deadline?: string | null) => deadline ? `${dayLabel(deadline)}截止` : '未设截止时间'
const initial = computed(() => Array.from(props.studentName.trim() || '学')[0])

const { fetchHomeworkList } = useHomework()
const items = ref<HomeworkView[]>([])
const total = ref(0)
const state = ref<'loading' | 'error' | 'ready'>('loading')
let controller: AbortController | null = null

async function load() {
  controller?.abort()
  items.value = []
  total.value = 0
  if (!props.studentId) {
    state.value = 'ready'
    return
  }
  const request = new AbortController()
  controller = request
  state.value = 'loading'
  try {
    const result = await fetchHomeworkList({ status: 1, page: 1, size: 4, ...homeworkDateBounds(recentHomeworkRange()) }, request.signal)
    if (request.signal.aborted) return
    if (!result.success || !result.data) {
      state.value = 'error'
      return
    }
    items.value = result.data.items
    total.value = result.data.pageMeta.totalCount
    state.value = 'ready'
  } catch {
    if (!request.signal.aborted) state.value = 'error'
  }
}

watch(() => props.studentId, load, { immediate: true })
onBeforeUnmount(() => controller?.abort())
</script>

<style scoped>
.rizhi-aside {
  display: flex;
  flex-direction: column;
  gap: 14px;
  min-width: 0;
}

.ra-card {
  position: relative;
  padding: 16px 18px;
  border: 1px solid var(--color-border-subtle);
  border-radius: var(--radius-lg);
  background: var(--color-surface-elevated);
  box-shadow: var(--shadow-rest);
}

.ra-student {
  display: flex;
  align-items: center;
  gap: 12px;
}

.ra-avatar {
  flex: none;
  display: grid;
  place-items: center;
  width: 42px;
  height: 42px;
  border-radius: 50%;
  background: var(--color-brand);
  color: #fff;
  font-family: var(--font-display);
  font-size: 18px;
}

.ra-student-copy {
  flex: 1;
  min-width: 0;
  display: flex;
  flex-direction: column;
  gap: 2px;
}

.ra-student-copy b {
  overflow: hidden;
  text-overflow: ellipsis;
  white-space: nowrap;
  font-family: var(--font-display);
  font-size: 16px;
  font-weight: 600;
}

.ra-student-copy small { font-size: 12px; color: var(--color-text-tertiary); }

.ra-link {
  flex: none;
  padding: 4px 10px;
  border: 1px solid color-mix(in srgb, var(--color-brand) 30%, var(--color-border));
  border-radius: var(--radius-full);
  background: transparent;
  font: inherit;
  font-size: 12px;
  font-weight: 600;
  color: var(--color-brand);
  cursor: pointer;
}

.ra-link:hover { background: var(--tint-brand); }

/* The verse: 论语·子张, set vertically beside its source and a small cinnabar 日知 stamp. */
.ra-verse {
  overflow: hidden;
  padding: 20px 20px 18px;
  background:
    radial-gradient(160px 90px at 100% 100%, color-mix(in srgb, var(--color-brand) 10%, transparent), transparent 70%),
    var(--color-surface-elevated);
}

.ra-verse-text {
  margin: 0;
  font-family: var(--font-display);
  font-size: 19px;
  line-height: 1.75;
  letter-spacing: 0.12em;
  color: var(--color-text-primary);
}

.ra-verse-source {
  margin: 10px 0 0;
  font-size: 11.5px;
  letter-spacing: 0.28em;
  color: var(--color-text-tertiary);
}

.ra-stamp {
  position: absolute;
  right: 18px;
  bottom: 16px;
  display: grid;
  place-items: center;
  width: 38px;
  height: 38px;
  border-radius: 4px;
  background: var(--seal);
  color: #fff;
  box-shadow: inset 0 0 0 2px var(--seal), inset 0 0 0 3px var(--rizhi-seal-rule);
  font-family: var(--font-display);
  font-size: 13px;
  line-height: 1.05;
  writing-mode: vertical-rl;
  letter-spacing: 0.08em;
  transform: rotate(-6deg);
}

.ra-head {
  display: flex;
  align-items: center;
  justify-content: space-between;
  margin-bottom: 10px;
}

.ra-head h2 {
  margin: 0;
  font-family: var(--font-display);
  font-size: 16px;
}

.ra-note { margin: 0; font-size: 12.5px; color: var(--color-text-tertiary); }

.ra-list {
  display: flex;
  flex-direction: column;
  margin: 0;
  padding: 0;
  list-style: none;
}

.ra-list li + li { border-top: 1px dashed var(--color-border); }

.ra-item {
  display: flex;
  align-items: center;
  gap: 10px;
  width: 100%;
  padding: 10px 0;
  border: 0;
  background: transparent;
  font: inherit;
  text-align: left;
  color: inherit;
  cursor: pointer;
}

.ra-item:hover b { color: var(--color-brand); }
.ra-item:focus-visible { outline: 2px solid var(--color-brand); outline-offset: 2px; border-radius: 6px; }

.ra-subject {
  flex: none;
  display: grid;
  place-items: center;
  width: 34px;
  height: 34px;
  border-radius: 10px;
  background: var(--subject-tint, var(--color-surface-subtle));
  color: var(--subject-ink, var(--color-text-secondary));
  font-family: var(--font-display);
  font-size: 12.5px;
}

.ra-item-copy {
  min-width: 0;
  display: flex;
  flex-direction: column;
  gap: 1px;
}

.ra-item-copy b {
  overflow: hidden;
  text-overflow: ellipsis;
  white-space: nowrap;
  font-size: 13.5px;
  font-weight: 600;
}

.ra-item-copy small { font-size: 11.5px; color: var(--color-accent-red); }
.ra-more { margin: 6px 0 0; font-size: 12px; color: var(--color-text-tertiary); }
</style>
