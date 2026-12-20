<template>
  <button v-if="!editing" type="button" class="score-button" @click="begin">填写成绩</button>
  <form v-else class="ip-panel" @submit.prevent="save">
    <fieldset :disabled="saving">
      <ExamScoreFields v-model="scores" />
      <p v-if="error" class="ip-alert" role="alert">{{ error }}</p>
      <div class="score-actions">
        <button type="button" class="score-button" @click="editing = false">取消</button>
        <button class="score-button primary">{{ saving ? '正在保存…' : '保存成绩' }}</button>
      </div>
    </fieldset>
  </form>
</template>

<script setup lang="ts">
import { onBeforeUnmount, ref } from 'vue'
import ExamScoreFields from './ExamScoreFields.vue'
import { copyScores, scoreError, type Exam, type ExamScore } from '../../utils/examArchive'
import type { EmendaFetcher } from '../../types/emenda'

const props = defineProps<{ exam: Exam; path: string; fetcher: EmendaFetcher }>()
const emit = defineEmits<{ saved: [id: string, scores: ExamScore] }>()
const scores = ref(copyScores(props.exam))
const editing = ref(false)
const saving = ref(false)
const error = ref('')
const life = new AbortController()
onBeforeUnmount(() => life.abort())
function begin() {
  scores.value = copyScores(props.exam)
  error.value = ''
  editing.value = true
}
async function save() {
  error.value = scoreError(scores.value)
  if (saving.value || error.value) return
  saving.value = true
  try {
    const response = await props.fetcher(props.path + '/score', {
      method: 'PUT', headers: { 'Content-Type': 'application/json' },
      body: JSON.stringify(scores.value), signal: life.signal,
    })
    if (response.status === 409) {
      error.value = '成绩已更新，请返回列表重新打开试卷。'
      return
    }
    if (!response.ok) throw new Error('Score unavailable')
    const { data } = await response.json()
    if (data?.id !== props.exam.id || !data.scoreToken) throw new Error('Invalid score response')
    if (!life.signal.aborted) emit('saved', props.exam.id, { ...scores.value, score: data.score, maxScore: data.maxScore, scoreToken: data.scoreToken })
    editing.value = false
  } catch {
    error.value = '成绩未能保存，请刷新试卷后重试。'
  } finally {
    saving.value = false
  }
}
</script>

<style scoped>
form { padding: 16px; max-width: 520px; width: 100%; box-sizing: border-box; }
fieldset { min-width: 0; border: 0; padding: 0; margin: 0; }
.score-actions { display: flex; gap: 10px; justify-content: flex-end; margin-top: 12px; }
.score-button { align-self: flex-start; justify-self: start; background: var(--paper-high); border: 1px solid var(--line); border-radius: var(--radius-full); color: var(--ink-soft); padding: 8px 14px; font-size: 14px; cursor: pointer; }
.primary { background: var(--color-brand); color: white; }
</style>
