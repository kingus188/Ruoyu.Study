<template>
  <div class="exercise-task">
    <div v-if="homeworkId" class="actions">
      <span role="status">{{ state }}</span>
      <button v-if="available" type="button" @click="review = true">{{ submitted ? '查看作答' : '查看作业' }}</button>
      <button v-else-if="!loading" type="button" @click="loadStatus">刷新状态</button>
    </div>
    <form v-else-if="editing" ref="form" @submit.prevent="assign">
      <strong>{{ studentName }} · {{ subjectName(report.subject) }} · 第 {{ report.revision }} 版</strong>
      <label>作业标题<input v-model.trim="title" required maxlength="100" :disabled="saving"></label>
      <label>作业要求<textarea v-model.trim="instructions" rows="2" maxlength="2000" :disabled="saving" /></label>
      <small>普通作业 · 不计分 · 无截止日期</small>
      <div class="actions">
        <button type="button" :disabled="saving" @click="editing = false">取消</button>
        <button class="primary" :disabled="disabled || saving || !title" type="submit">
          {{ saving ? '正在布置…' : '确认布置' }}
        </button>
      </div>
    </form>
    <div v-else class="actions">
      <span>{{ file.publicationPending ? '上次布置尚未确认' : '未布置' }}</span>
      <button type="button" :disabled="disabled" @click="openForm">
        {{ file.publicationPending ? '继续布置' : '布置为作业' }}
      </button>
    </div>
    <p v-if="error" role="alert">{{ error }}</p>
    <NormalHomeworkReviewModal v-if="review" :visible="review" :homework-id="homeworkId"
      :student-id="studentId" :student-name="studentName" @close="review = false" @reviewed="reviewed" />
  </div>
</template>

<script setup lang="ts">
import { nextTick, onBeforeUnmount, ref, watch } from 'vue'
import { subjectName } from '@shared/utils/examArchive'
import { useAuth } from '@/composables/useAuth'
import { useHomework } from '@/composables/useHomework'
import NormalHomeworkReviewModal from './NormalHomeworkReviewModal.vue'

const props = defineProps<{
  studentId: string
  studentName: string
  report: { id: string; revision: number; subject: number; body: { title: string } }
  file: { id: string; name: string; homeworkId?: string | null; publicationPending?: boolean }
  disabled: boolean
}>()
const emit = defineEmits<{ assigned: [] }>()
const { apiFetch } = useAuth()
const { fetchHomeworkDetail } = useHomework()
const homeworkId = ref<string | null>(null)
const title = ref((props.file.name.replace(/\.pdf$/i, '') || props.report.body.title).slice(0, 100))
const instructions = ref('完成附件中的练习后，拍照提交作答。')
const editing = ref(false)
const form = ref<HTMLFormElement | null>(null)
const saving = ref(false)
const error = ref('')
const state = ref('')
const loading = ref(false)
const submitted = ref(false)
const available = ref(false)
const review = ref(false)
const lifetime = new AbortController()

async function openForm() {
  error.value = ''
  editing.value = true
  await nextTick()
  form.value?.scrollIntoView({ block: 'center', behavior: 'instant' })
}

async function loadStatus() {
  const id = homeworkId.value
  if (!id || loading.value) return
  loading.value = true
  available.value = false
  state.value = '正在读取作业…'
  try {
    const result = await fetchHomeworkDetail(id, lifetime.signal)
    const task = result.data
    if (!result.success || !task || task.id !== id || task.studentId !== props.studentId ||
      task.subject !== props.report.subject || task.homeworkType !== 'Normal') {
      state.value = '作业不可用或已删除'
      return
    }
    available.value = true
    submitted.value = task.status === 2 || task.status === 3
    state.value = task.status === 3 ? '已批阅' : task.status === 2 ? '已提交' : '待提交'
  } catch {
    state.value = '作业状态读取失败'
  } finally {
    loading.value = false
  }
}
watch(() => props.file, file => {
  homeworkId.value = file.homeworkId || homeworkId.value
  if (homeworkId.value) void loadStatus()
}, { immediate: true })
function reviewed() {
  review.value = false
  void loadStatus()
}
async function assign() {
  if (props.disabled || saving.value || homeworkId.value || !title.value) return
  saving.value = true
  error.value = ''
  const { studentId, report, file } = props
  const path = [studentId, report.subject, report.id, report.revision, file.id].map(encodeURIComponent).join('/')
  try {
    const response = await apiFetch('/api/homework/analysis-exercises/' + path, {
      method: 'POST', signal: lifetime.signal,
      body: JSON.stringify({ title: title.value, instructions: instructions.value })
    })
    if (!response.ok) {
      error.value = response.status === 403 ? '无权给这名学生布置该练习。'
        : response.status === 404 ? '练习不可用，请刷新档案。'
        : response.status === 400 ? '请检查作业标题和要求。' : '尚未确认布置结果，请重试。'
      return
    }
    const result = await response.json()
    if (!result.success || !result.data?.homeworkId) throw new Error('Missing homework receipt')
    if (lifetime.signal.aborted) return
    homeworkId.value = result.data.homeworkId
    emit('assigned')
    await loadStatus()
  } catch {
    error.value = '尚未确认布置结果，请重试。'
  } finally {
    saving.value = false
  }
}
onBeforeUnmount(() => lifetime.abort())
</script>

<style scoped>
.exercise-task { padding: 0 4px 10px; color: var(--color-text-secondary); font-size: 14px; }
.actions { display: flex; align-items: center; justify-content: space-between; gap: 12px; }
form, label { display: grid; gap: 6px; }
form { gap: 12px; background: var(--color-surface-subtle); padding: 14px; border-radius: 12px; }
input, textarea, button { border-radius: 9px; border: 1px solid var(--color-border-subtle); padding: 9px 12px; font: inherit; color: var(--color-text-primary); background: var(--color-surface-elevated); }
input, textarea { min-width: 0; width: 100%; box-sizing: border-box; font-size: 16px; }
button { color: var(--color-brand); cursor: pointer; min-height: 40px; }
button.primary { background: var(--color-brand); color: var(--color-on-brand); }
button:disabled { opacity: .55; }
p[role=alert] { color: var(--color-danger, #a33127); }
</style>
