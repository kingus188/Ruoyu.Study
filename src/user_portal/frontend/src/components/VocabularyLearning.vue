<template>
  <section class="learning" aria-label="每日词汇学习">
    <h2>每日学习</h2><div v-if="!studentId"><p>登录并选择学生后开始学习。</p><button v-if="!isLoggedIn" @click="showLogin()">登录</button><button v-else @click="openStudentSelector()">选择学生</button></div>
    <template v-else>
      <p v-if="error" class="error" role="alert">{{ error }} <button v-if="!expired" :disabled="loading" @click="retry">重试</button></p>
      <p v-if="notice" role="status">{{ notice }}</p>
      <div v-if="today && !noPlan" class="summary">
        <p>今日新词：{{ today.newWords.learned }} / {{ today.newWords.target }}</p>
        <p>计划范围内复习：{{ today.review.inScopeCompleted }} / {{ today.review.inScopeRequired }}</p>
        <p>全部到期复习：{{ today.review.allDue }}（范围外复习不影响打卡要求）</p>
        <strong>{{ today.dayCompleted ? '今天已打卡' : '完成今日新词与范围内复习即可打卡' }}</strong>
      </div>
      <div v-if="noPlan" class="summary">
        <p>没有进行中的计划，可复习到期词或创建新计划。</p>
        <template v-if="reviews"><p>全部到期复习：{{ reviews.allDue }}</p><p v-if="reviews.allDue === 0">暂无到期复习</p></template>
        <p>独立复习不计入计划进度或打卡。</p>
        <button :disabled="loading" @click="$emit('create-plan')">创建新计划</button>
      </div>
      <p v-if="loading" role="status">正在读取…</p>
      <div v-if="question && (!noPlan || freeQuestion || result)" class="question">
        <p>{{ question.direction === 'EnglishToChinese' ? '选择对应的中文释义' : '选择对应的英文单词' }}</p><h3>{{ question.prompt }}</h3>
        <div class="options"><button v-for="option in question.options" :key="option.optionId" :disabled="loading || !!result || expired || answerLocked"
          :class="{ correct: result?.correctOptionId === option.optionId, selected: selectedOption === option.optionId }"
          @click="answer(option.optionId)">{{ option.text }}<span v-if="result?.correctOptionId === option.optionId"> ✓ 正确答案</span></button></div>
        <button v-if="!result" :disabled="loading || expired || answerLocked" @click="answer(null)">不认识</button>
        <p>不认识不扣分，蒙错会更频繁复习。</p>
        <p v-if="result" role="status">{{ result.result === 'Correct' ? '答对了' : result.result === 'Unknown' ? '已记录不认识，系统会安排再次复习' : '答错了，系统会安排再次复习' }}</p>
        <button v-if="result || expired" :disabled="loading || (noPlan && !reviews)" @click="next()">下一题</button>
      </div>
      <div v-if="!noPlan && (!question || result || expired)" class="actions">
        <button :disabled="loading || !today" @click="next('new')">学习今日新词</button>
        <button :disabled="loading || !today" @click="next('review')">复习到期词</button>
        <button :disabled="loading || !today?.canLearnExtra" @click="next('extra')">再学一组</button>
      </div>
      <div v-if="noPlan && (!question || (!freeQuestion && !result))" class="actions">
        <button :disabled="loading || !reviews || reviews.allDue === 0" @click="next('review')">开始复习</button>
      </div>
      <button :disabled="loading" @click="refresh">{{ noPlan ? '刷新到期复习' : '刷新今日进度' }}</button>
    </template>
  </section>
</template>
<script setup lang="ts">
import { useVocabularyLearning } from '../composables/useVocabularyLearning'
defineEmits<{ 'create-plan': [] }>()
const { isLoggedIn, showLogin, openStudentSelector, studentId, today, reviews, freeQuestion, question, result, loading, error, notice, noPlan, expired, selectedOption, answerLocked, refresh, next, answer, retry } = useVocabularyLearning()
</script>
<style scoped>
.learning { max-width: 720px; margin: 20px auto; padding: 24px; background: var(--color-surface-elevated); border: 1px solid var(--color-border); border-radius: var(--radius-lg); color: var(--color-text-primary); }
.summary, .question { padding: 16px; margin: 16px 0; background: var(--color-surface-subtle); border-radius: var(--radius-md); }
h3 { overflow-wrap: anywhere; font-size: 24px; } p { line-height: 1.7; color: var(--color-text-secondary); }
.options { display: grid; grid-template-columns: 1fr 1fr; gap: 10px; margin: 16px 0; }
button { border: 1px solid var(--color-border); border-radius: var(--radius-sm); background: var(--color-surface-elevated); color: var(--color-text-primary); padding: 12px 16px; cursor: pointer; overflow-wrap: anywhere; }
button:hover:not(:disabled) { border-color: var(--color-brand); } button:disabled { cursor: default; opacity: .65; }
button.correct { background: var(--color-accent-green-bg); border-color: var(--color-accent-green-border); color: var(--color-accent-green); opacity: 1; } button.selected { outline: 2px solid var(--color-brand); }
.actions { display: flex; flex-wrap: wrap; gap: 10px; margin: 16px 0; } .error { color: var(--color-accent-red); }
@media (max-width: 480px) { .learning { margin: 12px; padding: 16px; } .options { grid-template-columns: 1fr; } }
</style>
