<template>
  <section class="learning" aria-label="每日词汇学习">
    <div v-if="!studentId" class="card empty">
      <h2>每日学习</h2>
      <p>登录并选择学生后开始学习。</p>
      <button v-if="!isLoggedIn" class="primary" @click="showLogin()">登录</button><button v-else class="primary" @click="openStudentSelector()">选择学生</button>
    </div>
    <template v-else>
      <div v-if="today && !noPlan" class="card progress">
        <div class="card-head">
          <h2>今日任务</h2>
          <button :disabled="loading" class="link" @click="refresh">刷新今日进度</button>
        </div>
        <p v-if="teacherAdjusted" class="teacher-note">老师在 {{ teacherAdjusted }}调整了你的计划</p>
        <div class="meters">
          <div class="meter">
            <div class="meter-label"><span>今日新词</span><b>{{ today.newWords.learned }} / {{ today.newWords.target }}</b></div>
            <div class="bar" :data-full="today.newWords.learned >= today.newWords.target || undefined"><i :style="{ width: (today.newWords.target > 0 ? Math.min(100, Math.round(today.newWords.learned / today.newWords.target * 100)) : 100) + '%' }"></i></div>
          </div>
          <div class="meter">
            <div class="meter-label"><span>计划范围内复习</span><b>{{ today.review.inScopeCompleted }} / {{ today.review.inScopeRequired }}</b></div>
            <div class="bar" :data-full="today.review.inScopeCompleted >= today.review.inScopeRequired || undefined"><i :style="{ width: (today.review.inScopeRequired > 0 ? Math.min(100, Math.round(today.review.inScopeCompleted / today.review.inScopeRequired * 100)) : 100) + '%' }"></i></div>
          </div>
        </div>
        <p v-if="today.dayCompleted" class="checkin done"><span aria-hidden="true">✓</span>今天已打卡</p>
        <p v-else class="checkin">完成今日新词与范围内复习即可打卡</p>
        <p class="due">全部到期复习 <b>{{ today.review.allDue }}</b> · 范围外复习不影响打卡要求</p>
      </div>
      <div v-if="noPlan" class="card progress">
        <div class="card-head">
          <h2>自由复习</h2>
          <button :disabled="loading" class="link" @click="refresh">刷新到期复习</button>
        </div>
        <p>没有进行中的计划，可复习到期词或创建新计划。</p>
        <p v-if="reviews" class="due-count"><b>{{ reviews.allDue }}</b>全部到期复习</p>
        <p v-if="reviews && reviews.allDue === 0" class="hint">暂无到期复习</p>
        <p class="hint">独立复习不计入计划进度或打卡。</p>
        <div class="row">
          <button v-if="!question || (!freeQuestion && !result)" :disabled="loading || !reviews || reviews.allDue === 0" class="primary" @click="next('review')">开始复习</button>
          <button :disabled="loading" class="secondary" @click="$emit('create-plan')">创建新计划</button>
        </div>
      </div>
      <div v-if="question && questionVisible" ref="questionCard" class="question">
        <div class="question-meta">
          <span class="kind">{{ question.kind === 'New' ? '新词' : question.kind === 'Extra' ? '加练' : '复习' }}</span>
          <span>{{ question.direction === 'FillLetters' ? '填写缺少的字母' : question.direction === 'EnglishToChinese' ? '选择对应的中文释义' : '选择对应的英文单词' }}</span>
        </div>
        <div class="prompt-row">
          <h3 :lang="question.direction === 'EnglishToChinese' ? 'en' : 'zh'">{{ question.prompt }}</h3>
          <div v-if="question.direction === 'EnglishToChinese'" class="audio-row">
            <button class="secondary audio" aria-label="播放英音" :disabled="audioLoading === 'en-GB'" @click="playAudio('en-GB')">英 🔊</button>
            <button class="secondary audio" aria-label="播放美音" :disabled="audioLoading === 'en-US'" @click="playAudio('en-US')">美 🔊</button>
            <span aria-live="polite">{{ audioMessage }}</span>
          </div>
        </div>
        <template v-if="question.direction === 'FillLetters'">
          <div class="letter-word" lang="en" aria-label="填写缺少的字母">
            <template v-for="(slot, position) in letterSlots" :key="position">
              <span v-if="slot.character !== null" class="visible-letter">{{ slot.character }}</span>
              <input v-else :ref="element => setLetterInput(slot.blank, element)" :value="letters[slot.blank]"
                class="letter-input" :class="letterMark(slot.blank, position)" :aria-label="`第 ${slot.blank + 1} 个空`"
                :disabled="loading || !!result || expired || answerLocked" autocomplete="off" autocapitalize="off" autocorrect="off"
                :spellcheck="false" inputmode="text" enterkeyhint="done"
                @focus="revealSubmit" @input="inputLetter($event, slot.blank, slot.owner)" @paste="pasteLetters($event, slot.blank, slot.owner)"
                @keydown="letterKeydown($event, slot.blank, slot.owner)" @compositionstart="startComposition(slot.owner)" @compositionend="endComposition($event, slot.blank, slot.owner)" />
            </template>
          </div>
          <button v-if="!result" ref="submitButton" class="primary submit-letters"
            :disabled="!canSubmitLetters || composing || loading || expired || answerLocked" @click="submitLetters">提交</button>
          <p v-if="result" class="correct-word">正确单词：<strong lang="en">{{ result.correctWord }}</strong></p>
        </template>
        <div v-else class="options">
          <button v-for="(option, index) in question.options" :key="option.optionId" :disabled="loading || !!result || expired || answerLocked"
            :class="{ correct: result?.correctOptionId === option.optionId, wrong: !!result && selectedOption === option.optionId && result.correctOptionId !== option.optionId, selected: selectedOption === option.optionId }"
            @click="answer(option.optionId)"><span class="key" aria-hidden="true">{{ index + 1 }}</span><span class="text">{{ option.text }}</span><span v-if="result?.correctOptionId === option.optionId" class="mark"> ✓ 正确答案</span></button>
        </div>
        <div v-if="question.direction !== 'EnglishToChinese' && result" class="audio-row">
          <span>正确答案读音：</span>
          <button class="secondary audio" aria-label="播放英音" :disabled="audioLoading === 'en-GB'" @click="playAudio('en-GB')">英 🔊</button>
          <button class="secondary audio" aria-label="播放美音" :disabled="audioLoading === 'en-US'" @click="playAudio('en-US')">美 🔊</button>
          <span aria-live="polite">{{ audioMessage }}</span>
        </div>
        <div v-if="!result" class="unknown">
          <button :disabled="loading || expired || answerLocked || composing" class="secondary" @click="answer(null)">不认识</button>
          <span>不认识不扣分，蒙错会更频繁复习。</span>
        </div>
        <p v-if="result" role="status" class="feedback" :data-result="result.result">{{ result.result === 'Correct' ? '答对了' : result.result === 'Unknown' ? '已记录不认识，系统会安排再次复习' : '答错了，系统会安排再次复习' }}</p>
        <button v-if="result || expired" :disabled="loading || (noPlan && !reviews)" class="primary next" @click="next()">下一题</button>
      </div>
      <p v-if="error" class="message error" role="alert">{{ error }} <button v-if="!expired" :disabled="loading" class="secondary" @click="retry">重试</button></p>
      <p v-if="notice" class="message" role="status">{{ notice }}</p>
      <p v-if="loading" class="loading" role="status">正在读取…</p>
      <div v-if="!noPlan && (!question || result || expired)" class="modes">
        <p v-if="question" class="modes-title">或切换学习内容</p>
        <div class="modes-row">
          <button :disabled="loading || !today" :data-recommended="recommended === 'new' || undefined" @click="next('new')">学习今日新词</button>
          <button :disabled="loading || !today" :data-recommended="recommended === 'review' || undefined" @click="next('review')">复习到期词</button>
          <button :disabled="loading || !today?.canLearnExtra" :data-recommended="recommended === 'extra' || undefined" @click="next('extra')">再学一组</button>
        </div>
      </div>
    </template>
  </section>
</template>
<script setup lang="ts">
import { computed, nextTick, onMounted, onUnmounted, ref, watch } from 'vue'
import type { ComponentPublicInstance } from 'vue'
import type { VocabularyQuestion } from '../types/vocabularyLearning'
import { useVocabularyLearning } from '../composables/useVocabularyLearning'
defineEmits<{ 'create-plan': [] }>()
const { letters, composing, canSubmitLetters, submitLetters, audioLoading, audioMessage, playAudio, isLoggedIn, showLogin, openStudentSelector, studentId, today, reviews, freeQuestion, question, result, loading, error, notice, noPlan, expired, selectedOption, answerLocked, recommended, questionVisible, teacherAdjusted, refresh, next, answer, shortcut, retry } = useVocabularyLearning()
const questionCard = ref<HTMLElement | null>(null)
const submitButton = ref<HTMLButtonElement | null>(null)
const letterInputs = new Map<number, HTMLInputElement>()
const letterSlots = computed(() => {
  let blank = 0
  return (question.value?.pattern ?? []).map(character => ({ character, blank: character === null ? blank++ : -1, owner: question.value }))
})
const inputsLocked = (owner: VocabularyQuestion | null) => !owner || question.value !== owner || !questionVisible.value || loading.value || !!result.value || expired.value || answerLocked.value
function setLetterInput(index: number, element: Element | ComponentPublicInstance | null) {
  if (element) letterInputs.set(index, element as HTMLInputElement)
  else letterInputs.delete(index)
}
function focusLetter(index: number) {
  const input = letterInputs.get(index)
  input?.focus(); input?.select()
}
function revealSubmit() {
  void nextTick(() => submitButton.value?.scrollIntoView?.({ block: 'nearest', behavior: 'smooth' }))
}
function keyboardResized() {
  if (question.value?.direction === 'FillLetters' && questionCard.value?.contains(document.activeElement)) revealSubmit()
}
function inputLetter(event: Event, index: number, owner: VocabularyQuestion | null) {
  if (inputsLocked(owner) || composing.value || (event as InputEvent).isComposing) return
  const input = event.target as HTMLInputElement
  const value = Array.from(input.value).find(character => /^\p{L}$/u.test(character)) ?? ''
  letters.value[index] = value; input.value = value
  if (value) focusLetter(index + 1)
}
function pasteLetters(event: ClipboardEvent, index: number, owner: VocabularyQuestion | null) {
  event.preventDefault()
  if (inputsLocked(owner) || composing.value) return
  const values = Array.from(event.clipboardData?.getData('text') ?? '').filter(character => /^\p{L}$/u.test(character))
  if (!values.length) return
  const filled = Math.min(values.length, letters.value.length - index)
  for (let offset = 0; offset < filled; offset++) letters.value[index + offset] = values[offset]!
  focusLetter(Math.min(index + filled, letters.value.length - 1))
}
function startComposition(owner: VocabularyQuestion | null) {
  if (!inputsLocked(owner)) composing.value = true
}
function endComposition(event: CompositionEvent, index: number, owner: VocabularyQuestion | null) {
  if (inputsLocked(owner)) return
  composing.value = false
  inputLetter(event, index, owner)
}
function letterKeydown(event: KeyboardEvent, index: number, owner: VocabularyQuestion | null) {
  if (event.isComposing || composing.value || event.keyCode === 229 || inputsLocked(owner)) return
  if (event.key === 'Backspace' && !letters.value[index] && index > 0) {
    event.preventDefault(); letters.value[index - 1] = ''; focusLetter(index - 1)
  }
  if (event.key === 'Enter') {
    event.preventDefault(); event.stopPropagation()
    if (!event.repeat) shortcut('Enter')
  }
}
// Match Rune.ToUpperInvariant: simple scalar uppercase, never a multi-letter expansion.
function upperLetter(value: string) {
  const code = value.codePointAt(0)!
  if (code === 0x131) return value // Invariant casing preserves the Turkish dotless i.
  if (code >= 0x1f80 && code <= 0x1f87 || code >= 0x1f90 && code <= 0x1f97 || code >= 0x1fa0 && code <= 0x1fa7) return String.fromCodePoint(code + 8)
  if (code === 0x1fb3 || code === 0x1fc3 || code === 0x1ff3) return String.fromCodePoint(code + 9)
  const upper = value.toUpperCase()
  return Array.from(upper).length === 1 ? upper : value
}
function letterMark(blank: number, position: number) {
  if (!result.value) return ''
  const expected = Array.from(result.value.correctWord ?? '')[position], value = letters.value[blank]
  return expected && value && upperLetter(value) === upperLetter(expected) ? 'correct' : 'wrong'
}
watch(question, issued => {
  if (issued) void nextTick(() => {
    if (question.value !== issued) return
    questionCard.value?.scrollIntoView?.({ block: 'nearest', behavior: 'smooth' })
  })
})
let focusedQuestion: VocabularyQuestion | null = null
watch([question, loading, questionVisible], ([issued, busy, visible]) => {
  if (!issued) focusedQuestion = null
  if (!busy && visible && issued?.direction === 'FillLetters' && issued !== focusedQuestion) void nextTick(() => {
    if (question.value !== issued || loading.value || !questionVisible.value || result.value || expired.value || answerLocked.value) return
    focusLetter(0); focusedQuestion = issued
  })
})
function onKeydown(event: KeyboardEvent) {
  if (event.ctrlKey || event.metaKey || event.altKey || event.repeat || event.isComposing || composing.value || event.keyCode === 229) return
  const target = event.target as HTMLElement | null
  if (target?.closest('input, textarea, select, [contenteditable="true"]')) return
  // Enter on a focused button keeps its native click.
  if (event.key === 'Enter' && target?.closest('button')) return
  if (shortcut(event.key)) event.preventDefault()
}
onMounted(() => {
  window.addEventListener('keydown', onKeydown)
  window.visualViewport?.addEventListener('resize', keyboardResized)
})
onUnmounted(() => {
  window.removeEventListener('keydown', onKeydown)
  window.visualViewport?.removeEventListener('resize', keyboardResized)
  letterInputs.clear()
})
</script>
<style scoped>
.learning { width: 100%; display: flex; flex-direction: column; gap: 12px; color: var(--color-text-primary); }
.card, .question { padding: 20px; background: var(--color-surface-elevated); border: 1px solid var(--color-border); border-radius: var(--radius-lg); box-shadow: var(--shadow-rest); display: flex; flex-direction: column; gap: 12px; }
h2 { font-size: 17px; font-weight: 600; } p { line-height: 1.6; color: var(--color-text-secondary); font-size: 14px; }
.empty { align-items: flex-start; }
.card-head { display: flex; align-items: center; justify-content: space-between; gap: 12px; }
.teacher-note { padding: 8px 12px; font-size: 13px; color: var(--color-accent-blue); background: var(--color-accent-blue-bg); border: 1px solid var(--color-accent-blue-border); border-radius: var(--radius-md); }
.meters { display: grid; grid-template-columns: repeat(2, minmax(0, 1fr)); gap: 16px; }
.meter { display: flex; flex-direction: column; gap: 6px; min-width: 0; }
.meter-label { display: flex; justify-content: space-between; gap: 8px; font-size: 13px; color: var(--color-text-secondary); }
.meter-label b { color: var(--color-text-primary); font-variant-numeric: tabular-nums; }
.bar { height: 8px; background: var(--color-surface-subtle); border-radius: var(--radius-full); overflow: hidden; }
.bar i { display: block; height: 100%; background: var(--color-brand); border-radius: inherit; transition: width 0.35s var(--ease-out-quart); }
.bar[data-full] i { background: var(--color-accent-green); }
.checkin { font-size: 13px; color: var(--color-text-tertiary); }
.checkin.done { display: inline-flex; align-self: flex-start; align-items: center; gap: 6px; padding: 6px 12px; font-weight: 600; color: var(--color-accent-green); background: var(--color-accent-green-bg); border: 1px solid var(--color-accent-green-border); border-radius: var(--radius-full); animation: pop 0.4s var(--ease-spring); }
.due, .hint { font-size: 12px; color: var(--color-text-tertiary); } .due b { color: var(--color-text-primary); }
.due-count { display: flex; align-items: baseline; gap: 8px; } .due-count b { font-size: 32px; color: var(--color-text-primary); font-variant-numeric: tabular-nums; }
.row { display: flex; flex-wrap: wrap; gap: 10px; }
button { font: inherit; font-size: 14px; border: 1px solid var(--color-border); border-radius: var(--radius-md); background: var(--color-surface-elevated); color: var(--color-text-primary); padding: 10px 16px; cursor: pointer; overflow-wrap: anywhere; transition: border-color 0.2s var(--ease-out-quart), background 0.2s var(--ease-out-quart), transform 0.2s var(--ease-out-quart); }
button:hover:not(:disabled) { border-color: var(--color-border-hover); } button:active:not(:disabled) { transform: scale(0.98); }
button:disabled { cursor: default; opacity: 0.5; }
button.primary { background: var(--color-brand); border-color: var(--color-brand); color: var(--color-surface-elevated); font-weight: 600; }
button.primary:hover:not(:disabled) { background: var(--color-brand-light); }
button.secondary { color: var(--color-text-secondary); }
button.link { padding: 4px 8px; border: none; background: transparent; font-size: 12px; color: var(--color-text-tertiary); }
button.link:hover:not(:disabled) { color: var(--color-text-primary); }
.question { gap: 14px; animation: rise 0.35s var(--ease-out-quart); scroll-margin: 16px; }
.question-meta { display: flex; align-items: center; gap: 8px; font-size: 13px; color: var(--color-text-tertiary); }
.kind { padding: 2px 10px; font-size: 12px; font-weight: 600; color: var(--color-accent-blue); background: var(--color-accent-blue-bg); border-radius: var(--radius-full); }
h3 { padding: 12px 0 4px; text-align: center; font-size: clamp(26px, 8vw, 36px); font-weight: 700; line-height: 1.25; overflow-wrap: anywhere; }
h3:lang(zh) { font-size: clamp(22px, 6vw, 28px); }
.prompt-row { display: flex; align-items: center; justify-content: center; flex-wrap: wrap; gap: 8px 16px; }
.prompt-row h3 { min-width: 0; }
.audio-row { display: flex; align-items: center; justify-content: center; flex-wrap: wrap; gap: 8px; font-size: 13px; color: var(--color-text-tertiary); }
button.audio { padding: 6px 10px; white-space: nowrap; }
.letter-word { display: flex; flex-wrap: wrap; align-items: center; justify-content: center; gap: 6px 4px; min-width: 0; font-size: clamp(20px, 5vw, 28px); line-height: 1.5; }
.visible-letter { white-space: pre; }
.letter-input { width: 1.65em; min-width: 0; height: 2em; padding: 0; box-sizing: border-box; text-align: center; font: inherit; color: var(--color-text-primary); background: var(--color-surface); border: 1px solid var(--color-border-hover); border-radius: var(--radius-sm); scroll-margin: 20px; }
.letter-input:focus { outline: 2px solid var(--color-brand); outline-offset: 2px; }
.letter-input:disabled { opacity: 1; -webkit-text-fill-color: currentColor; }
.letter-input.correct { color: var(--color-accent-green); background: var(--color-accent-green-bg); border-color: var(--color-accent-green-border); }
.letter-input.wrong { color: var(--color-accent-red); background: var(--color-accent-red-bg); border-color: var(--color-accent-red-border); }
.submit-letters { min-height: 48px; scroll-margin: 20px; }
.correct-word { text-align: center; overflow-wrap: anywhere; }
.correct-word strong { color: var(--color-text-primary); }
.options { display: grid; grid-template-columns: 1fr; gap: 10px; }
.options button { display: flex; align-items: center; gap: 12px; min-height: 52px; text-align: left; }
.options button:disabled { opacity: 1; color: var(--color-text-tertiary); }
.key { flex-shrink: 0; display: inline-flex; align-items: center; justify-content: center; width: 24px; height: 24px; font-size: 12px; font-weight: 600; color: var(--color-text-tertiary); background: var(--color-surface-subtle); border-radius: var(--radius-sm); }
.text { flex: 1; min-width: 0; }
.options button.selected { border-color: var(--color-brand); box-shadow: 0 0 0 1px var(--color-brand); }
.options button.correct { color: var(--color-accent-green); background: var(--color-accent-green-bg); border-color: var(--color-accent-green-border); box-shadow: none; animation: pop 0.4s var(--ease-spring); }
.options button.correct .key { color: var(--color-surface-elevated); background: var(--color-accent-green); }
.options button.wrong { color: var(--color-accent-red); background: var(--color-accent-red-bg); border-color: var(--color-accent-red-border); box-shadow: none; animation: shake 0.4s var(--ease-out-quart); }
.options button.wrong .key { color: var(--color-surface-elevated); background: var(--color-accent-red); }
.mark { flex-shrink: 0; font-size: 12px; font-weight: 600; }
.unknown { display: flex; align-items: center; flex-wrap: wrap; gap: 8px 12px; font-size: 12px; color: var(--color-text-tertiary); }
.feedback { padding: 10px 14px; font-weight: 600; border-radius: var(--radius-md); animation: rise 0.3s var(--ease-out-quart); }
.feedback[data-result="Correct"] { color: var(--color-accent-green); background: var(--color-accent-green-bg); }
.feedback[data-result="Wrong"] { color: var(--color-accent-red); background: var(--color-accent-red-bg); }
.feedback[data-result="Unknown"] { color: var(--color-accent-yellow); background: var(--color-accent-yellow-bg); }
.next { width: 100%; min-height: 48px; }
.message { padding: 10px 14px; font-size: 13px; background: var(--color-accent-blue-bg); color: var(--color-accent-blue); border: 1px solid var(--color-accent-blue-border); border-radius: var(--radius-md); }
.message.error { display: flex; align-items: center; justify-content: space-between; gap: 12px; background: var(--color-accent-red-bg); color: var(--color-accent-red); border-color: var(--color-accent-red-border); }
.message button { padding: 6px 12px; font-size: 12px; }
.loading { font-size: 12px; color: var(--color-text-tertiary); text-align: center; }
.modes { display: flex; flex-direction: column; gap: 8px; }
.modes-title { font-size: 12px; color: var(--color-text-tertiary); }
.modes-row { display: grid; grid-template-columns: repeat(3, minmax(0, 1fr)); gap: 8px; }
.modes-row button { padding: 12px 8px; font-size: 13px; }
.modes-row button[data-recommended] { background: var(--color-brand); border-color: var(--color-brand); color: var(--color-surface-elevated); font-weight: 600; }
@media (min-width: 560px) { .options { grid-template-columns: 1fr 1fr; } .card, .question { padding: 24px; } }
@media (hover: none) { .key { display: none; } }
@media (max-width: 480px) { .meters { grid-template-columns: 1fr; gap: 12px; } .card, .question { padding: 16px; } }
@keyframes rise { from { opacity: 0; transform: translateY(6px); } to { opacity: 1; transform: none; } }
@keyframes pop { 0% { transform: scale(0.97); } 60% { transform: scale(1.02); } 100% { transform: scale(1); } }
@keyframes shake { 0%, 100% { transform: translateX(0); } 25% { transform: translateX(-4px); } 75% { transform: translateX(4px); } }
@media (prefers-reduced-motion: reduce) { .question, .feedback, .options button, .checkin.done { animation: none; } }
</style>
