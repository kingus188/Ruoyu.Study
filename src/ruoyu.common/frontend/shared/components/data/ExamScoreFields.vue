<template>
  <div class="score-fields">
    <div v-if="model.scoreToken" v-glide class="ip-segment modes" role="group" aria-label="计分方式">
      <button type="button" :aria-pressed="!split" @click="changeMode(false)">整卷计分</button>
      <button type="button" :aria-pressed="split" @click="changeMode(true)">A、B 卷分别计分</button>
    </div>
    <div v-for="row in rows" :key="row.earned" class="pair">
      <label>{{ row.label }}实得分<input type="number" step="any" min="0" placeholder="选填"
        :required="split && !sectionText(model)" :value="model[row.earned]" @input="update(row.earned, $event)" /></label>
      <label>{{ row.label }}满分<input type="number" step="any" min="0" placeholder="选填"
        :value="model[row.possible]" @input="update(row.possible, $event)" /></label>
    </div>
    <p v-if="split && !sectionText(model) && (overall.score != null || overall.maxScore != null)">请填写分卷成绩，保存后将替换原总分。</p>
    <p v-if="split" aria-live="polite">合计 {{ model.score ?? '—' }} / {{ model.maxScore ?? '—' }} 分 · 两卷均填写后自动相加</p>
  </div>
</template>

<script setup lang="ts">
import { computed, ref } from 'vue'
import { vGlide } from '../../utils/glide'
import { copyScores, sectionText, type ExamScore } from '../../utils/examArchive'

const model = defineModel<ExamScore>({ required: true })
const split = ref(!!sectionText(model.value))
const rows = computed(() => split.value ? [
  { label: 'A 卷', earned: 'scoreA', possible: 'maxScoreA' },
  { label: 'B 卷', earned: 'scoreB', possible: 'maxScoreB' },
] as const : [{ label: '', earned: 'score', possible: 'maxScore' }] as const)
let overall = copyScores(model.value)
let sections = split.value ? copyScores(model.value) : undefined

function changeMode(next: boolean) {
  if (next === split.value) return
  const current = model.value
  if (next) overall = copyScores(current)
  else sections = copyScores(current)
  model.value = next
    ? sections ?? { score: null, maxScore: null, scoreToken: current.scoreToken }
    : { score: overall.score, maxScore: overall.maxScore, scoreToken: current.scoreToken,
        scoreA: null, maxScoreA: null, scoreB: null, maxScoreB: null }
  split.value = next
}

function sum(a?: number | null, b?: number | null) {
  return a == null || b == null ? null : Number((a + b).toPrecision(15))
}
function update(key: Exclude<keyof ExamScore, 'scoreToken'>, event: Event) {
  const input = event.target as HTMLInputElement
  const value = { ...model.value, [key]: input.value === '' ? null : input.valueAsNumber }
  if (split.value) {
    value.score = sum(value.scoreA, value.scoreB)
    value.maxScore = sum(value.maxScoreA, value.maxScoreB)
  }
  model.value = value
}
</script>

<style scoped>
.score-fields { display: grid; gap: 12px; min-width: 0; }
.pair { display: grid; grid-template-columns: repeat(2, minmax(0, 1fr)); gap: 10px; }
.modes { display: flex; }
.modes > button { flex: 1 1 0; min-height: 36px; font-size: 13.5px; }
label { display: grid; gap: 6px; color: var(--ink-soft); font-size: 14px; min-width: 0; }
input { min-width: 0; width: 100%; box-sizing: border-box; border: 1px solid var(--field-line); border-radius: var(--radius-md); padding: 11px; font-size: 16px; color: var(--ink); background: var(--field-bg); }
p { margin: 0; color: var(--ink-soft); font-size: 14px; }
</style>
