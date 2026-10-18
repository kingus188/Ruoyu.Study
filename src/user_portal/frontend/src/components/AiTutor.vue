<template>
  <div ref="root" class="ip-page ai-tutor" data-ai-tutor>
    <PageHead title="AI 辅导" overline="一题一解" overline-en="AI TUTOR" subtitle="把一道难题，慢慢讲明白。" />
    <div class="tutor-intro">
      <p><span class="tutor-badge">演示模式</span> 固定示例题与模拟回复，陪你体验完整辅导过程。</p>
      <button type="button" class="tutor-button" data-tutor-new @click="newQuestion">＋ 开始新题</button>
    </div>

    <div v-if="!available" class="tutor-card tutor-no-student">
      <h2>先选择一名学生</h2><p>辅导对话会跟随当前学生，切换后重新开始。</p>
      <button type="button" class="tutor-button tutor-button--primary" @click="$emit('students')">选择学生</button>
    </div>

    <div v-else class="tutor-layout">
      <aside class="tutor-material" aria-label="题目与图片">
        <section class="tutor-card tutor-capture">
          <h2>带来一道题</h2>
          <div class="tutor-drop" :class="{ 'is-over': dragOver }" @dragover.prevent="dragOver = !busy" @dragleave="dragOver = false" @drop.prevent="dropImage">
            <svg class="capture-icon" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.5" aria-hidden="true"><path d="M4 6h4l2-3h4l2 3h4v14H4z"/><circle cx="12" cy="12" r="4"/></svg>
            <strong>拍下题目，一起拆解</strong><p>拍清题干与条件，也可以拖入图片</p>
            <button type="button" class="tutor-button tutor-button--primary" :disabled="busy" data-tutor-photo @click="samplePhoto">拍照演示</button>
            <div class="tutor-file-actions">
              <button type="button" class="tutor-button" :disabled="busy" @click="albumInput?.click()">上传图片</button>
              <button type="button" class="tutor-button" :disabled="busy" @click="cameraInput?.click()">使用相机</button>
              <button type="button" class="tutor-button" :disabled="busy" @click="writeQuestion">文字提问</button>
            </div>
          </div>
          <input ref="albumInput" type="file" accept="image/*" :disabled="busy" hidden data-tutor-file="album" @change="imageChanged">
          <input ref="cameraInput" type="file" accept="image/*" capture="environment" :disabled="busy" hidden data-tutor-file="camera" @change="imageChanged">
          <div v-if="preview" class="tutor-preview">
            <img :key="preview.url" :src="preview.url" alt="本次提问的本地图片预览" @error="imageFailed"><span>{{ preview.name }}</span>
          </div>
          <p class="tutor-note">图片仅在本地预览（最多 15 MB）；识别固定使用下方示例题。</p>
          <p v-if="error" class="tutor-error" role="alert">{{ error }}</p>
        </section>

        <button type="button" class="tutor-example" :disabled="busy" data-tutor-example @click="example">
          <span class="tutor-eyebrow">试一道示例题 · {{ tutorExample.subject }}</span>
          <strong>{{ tutorExample.title }} <span aria-hidden="true">→</span></strong>
          <span>{{ tutorExample.question }}</span><small>点击开始辅导</small>
        </button>

        <section class="tutor-card tutor-question" aria-label="题目卡片">
          <div class="tutor-card-heading"><h2>题目卡片</h2><span class="tutor-badge">{{ questionReady ? '已识别 · 数学' : '等待提问' }}</span></div>
          <template v-if="questionReady">
            <p>{{ tutorExample.question }}</p>
            <svg class="tutor-diagram" viewBox="0 0 280 128" role="img" aria-label="长方形示意图，长为 x 加 5，宽为 x">
              <rect x="49" y="34" width="170" height="72" rx="2" fill="none" stroke="currentColor" stroke-width="2"/>
              <path d="M49 95h11v11" fill="none" stroke="currentColor"/>
              <text x="134" y="23" text-anchor="middle" fill="currentColor" font-size="15">(x + 5) cm</text>
              <text x="233" y="76" fill="currentColor" font-size="14">x cm</text>
              <text x="134" y="77" text-anchor="middle" fill="currentColor" font-size="12">周长 34 cm</text>
            </svg>
            <div class="tutor-facts"><span>周长 = 34 cm</span><span>长 − 宽 = 5 cm</span></div>
            <p class="tutor-note">示意图不按比例绘制</p>
          </template>
          <p v-else class="tutor-note">识别后，题干与关键条件会出现在这里。</p>
        </section>
      </aside>

      <section ref="classroom" class="tutor-card tutor-classroom" aria-label="AI 辅导对话">
        <header class="tutor-classroom-heading"><span class="tutor-teacher-icon" aria-hidden="true">✧</span><div><h2>若愚老师</h2><p>先给思路，再一起解题</p></div><span class="tutor-badge">数学辅导</span></header>
        <ol class="tutor-process" aria-label="辅导进度">
          <li v-for="(item, index) in phases" :key="item.key" :class="{ current: phase === item.key, done: phaseIndex > index || completed }" :aria-current="phase === item.key ? 'step' : undefined"><b>{{ index + 1 }}</b>{{ item.label }}</li>
        </ol>
        <p class="tutor-status" role="status" data-tutor-status>{{ status }}</p>
        <div ref="thread" class="tutor-thread" role="log" aria-label="师生对话" aria-live="off" tabindex="0">
          <article v-for="message in messages" :key="message.id" class="tutor-message" :class="`tutor-message--${message.role}`">
            <span class="tutor-message-avatar" aria-hidden="true">{{ message.role === 'teacher' ? '若' : '我' }}</span>
            <div><b>{{ message.role === 'teacher' ? '若愚老师' : `学生 · ${studentName}` }}</b><p>{{ message.text }}</p></div>
          </article>
          <div v-if="!messages.length" class="tutor-welcome"><span aria-hidden="true">✧</span><h3>你好，我们一起想一想。</h3><p>不会做也没关系。发来题目，<br>我会陪你从第一个条件开始。</p><small>读懂题意 → 找等量关系 → 自己解出来</small></div>
        </div>
        <div class="tutor-tools">
          <button type="button" class="tutor-button" :disabled="busy || !questionReady" data-tutor-hint @click="hint()">✧ 给我提示</button>
          <button type="button" class="tutor-button" :disabled="busy || !questionReady" data-tutor-solution @click="solution()">查看完整解答</button>
        </div>
        <div class="tutor-suggestions"><template v-if="suggestion"><span>试着回答</span><button type="button" data-tutor-reply @click="send(suggestion)">{{ suggestion }}</button></template></div>
        <form class="tutor-composer" @submit.prevent="send()">
          <label for="ai-tutor-input">写下题目，或说说你卡在哪一步</label>
          <textarea id="ai-tutor-input" ref="input" v-model="draft" rows="2" maxlength="1000" placeholder="试试：为什么周长要先除以 2？" @keydown="inputKeydown" @focus="ensureInputVisible" />
          <div class="tutor-composer-foot"><span>Enter 发送 · Shift + Enter 换行</span><button type="submit" class="tutor-button tutor-button--primary" :disabled="!canSend" data-tutor-send>{{ busy ? '回复中…' : '发送 →' }}</button></div>
          <p class="tutor-note">本页固定讲解示例题，输入作为本题提问；回复为模拟数据。</p>
        </form>
        <p class="tutor-sr" aria-live="polite">{{ announcement }}</p>
      </section>
    </div>
  </div>
</template>

<script setup lang="ts">
import { computed, nextTick, onMounted, onUnmounted, ref, toRef, watch } from 'vue'
import PageHead from '@shared/components/layout/PageHead.vue'
import { tutorExample, useAiTutorDemo, type TutorPhase } from '../composables/useAiTutorDemo'

const props = defineProps<{ sessionKey: string | null; studentName: string }>()
defineEmits<{ students: [] }>()
const { phase, questionReady, completed, busy, draft, messages, preview, error, announcement, available,
  canSend, suggestion, status, reset, send, hint, solution, example, samplePhoto, selectImage, previewFailed } = useAiTutorDemo(toRef(props, 'sessionKey'))
const root = ref<HTMLElement | null>(null), classroom = ref<HTMLElement | null>(null), thread = ref<HTMLElement | null>(null)
const input = ref<HTMLTextAreaElement | null>(null), albumInput = ref<HTMLInputElement | null>(null), cameraInput = ref<HTMLInputElement | null>(null)
const dragOver = ref(false)
const phases: { key: TutorPhase; label: string }[] = [{ key: 'recognizing', label: '识别题目' }, { key: 'thinking', label: '思考解题' }, { key: 'guiding', label: '逐步辅导' }]
const phaseIndex = computed(() => phases.findIndex(item => item.key === phase.value))

function scrollToElement(element: HTMLElement | null, center = false) {
  const view = root.value?.closest('.portal-view')
  if (!(view instanceof HTMLElement) || !element) return
  let top = element.getBoundingClientRect().top - view.getBoundingClientRect().top + view.scrollTop
  if (center) top -= Math.max(0, (view.clientHeight - element.clientHeight) / 2)
  view.scrollTo({ top: Math.max(0, top - 12), behavior: matchMedia('(prefers-reduced-motion: reduce)').matches ? 'instant' : 'smooth' })
}
function writeQuestion() { input.value?.focus({ preventScroll: true }); scrollToElement(input.value, true) }
function newQuestion() { reset(); dragOver.value = false; nextTick(writeQuestion) }
function imageChanged(event: Event) {
  const control = event.target as HTMLInputElement
  const file = control.files?.[0]; control.value = ''; selectImage(file)
}
function imageFailed(event: Event) {
  const image = event.currentTarget
  if (image instanceof HTMLImageElement) previewFailed(image.getAttribute('src') || '')
}
function dropImage(event: DragEvent) { dragOver.value = false; selectImage(event.dataTransfer?.files[0]) }
function inputKeydown(event: KeyboardEvent) {
  if (event.key === 'Enter' && !event.shiftKey && !event.isComposing && event.keyCode !== 229) { event.preventDefault(); send() }
}
function ensureInputVisible() {
  if (document.activeElement !== input.value) return
  const height = window.visualViewport?.height ?? window.innerHeight
  const composer = input.value?.closest('form')
  if (composer instanceof HTMLElement && composer.getBoundingClientRect().bottom > height) scrollToElement(composer, true)
}
watch(phase, value => {
  if ((value === 'recognizing' || value === 'thinking') && matchMedia('(max-width: 1099px)').matches) nextTick(() => scrollToElement(classroom.value))
})
watch(() => messages.value[messages.value.length - 1]?.text, () => {
  const element = thread.value
  if (!element || element.scrollHeight - element.scrollTop - element.clientHeight > 70) return
  nextTick(() => { if (thread.value === element) element.scrollTop = element.scrollHeight })
})
onMounted(() => window.visualViewport?.addEventListener('resize', ensureInputVisible))
onUnmounted(() => window.visualViewport?.removeEventListener('resize', ensureInputVisible))
</script>

<style scoped>
.ai-tutor { max-width: 1120px; }
.tutor-intro { display: flex; align-items: center; justify-content: space-between; flex-wrap: wrap; gap: 12px; }
.tutor-intro p { color: var(--color-text-tertiary); font-size: 12px; line-height: 1.8; }
.tutor-badge { display: inline-block; padding: 3px 8px; border-radius: var(--radius-full); font-size: 10px; color: var(--color-brand); background: var(--role-accent-soft); white-space: nowrap; }
.tutor-intro .tutor-badge { margin-right: 5px; }
.tutor-layout { display: grid; grid-template-columns: minmax(0, 1fr); gap: 18px; align-items: start; }
.tutor-material { display: grid; gap: 16px; min-width: 0; }
.tutor-card { min-width: 0; border: 1px solid var(--color-border); border-radius: var(--radius-md); background: var(--color-surface-elevated); overflow: hidden; }
.tutor-capture, .tutor-question { padding: 19px; }
.tutor-card h2 { font-size: 15px; font-weight: 600; }
.tutor-card-heading { display: flex; align-items: center; justify-content: space-between; gap: 8px; margin-bottom: 14px; }
.tutor-button { display: inline-flex; justify-content: center; align-items: center; gap: 6px; min-height: 44px; padding: 9px 13px; border: 1px solid var(--color-border); border-radius: var(--radius-sm); background: var(--color-surface-elevated); color: var(--color-text-secondary); font: inherit; font-size: 12px; line-height: 1.5; cursor: pointer; transition: background .2s var(--ease-out-quart), border-color .2s var(--ease-out-quart); }
.tutor-button:hover { border-color: var(--color-brand); background: var(--color-surface-subtle); }
.tutor-button--primary { color: var(--paper-high); background: var(--color-brand); border-color: var(--color-brand); }
.tutor-button--primary:hover { background: var(--color-brand-light); }
button:disabled { opacity: .45; cursor: default; }
:focus-visible { outline: 2px solid var(--color-brand); outline-offset: 3px; }
.tutor-drop { margin-top: 16px; padding: 23px 10px 16px; border: 1px dashed var(--color-border-hover); border-radius: var(--radius-sm); background: var(--color-surface); text-align: center; }
.tutor-drop.is-over { background: var(--role-accent-soft); border-color: var(--color-brand); }
.capture-icon { display: block; width: 48px; height: 48px; padding: 10px; border-radius: var(--radius-sm); color: var(--color-brand); background: var(--role-accent-soft); margin: 0 auto 12px; }
.tutor-drop strong { display: block; font-size: 14px; font-weight: 600; }
.tutor-drop p { color: var(--color-text-tertiary); font-size: 12px; margin: 5px 0 16px; }
.tutor-file-actions { display: flex; justify-content: center; flex-wrap: wrap; gap: 7px; margin-top: 10px; }
.tutor-file-actions .tutor-button { padding: 8px 10px; font-size: 11px; }
.tutor-note { margin-top: 10px; font-size: 11px; line-height: 1.8; color: var(--color-text-tertiary); }
.tutor-error { margin-top: 10px; font-size: 12px; line-height: 1.7; color: var(--color-accent-red); }
.tutor-preview { display: flex; align-items: center; gap: 10px; margin-top: 14px; overflow-wrap: anywhere; font-size: 12px; }
.tutor-preview img { flex: none; width: 64px; height: 64px; object-fit: contain; border: 1px solid var(--color-border); border-radius: var(--radius-sm); background: var(--color-surface); }
.tutor-example { display: grid; gap: 10px; padding: 19px; width: 100%; border: 1px solid var(--color-border); border-left: 3px solid var(--seal); border-radius: var(--radius-md); background: var(--color-surface-elevated); color: var(--color-text-secondary); text-align: left; cursor: pointer; font: inherit; font-size: 13px; line-height: 1.8; }
.tutor-example:hover { border-color: var(--color-brand); }
.tutor-eyebrow { font-size: 10px; color: var(--color-brand); }
.tutor-example strong { display: flex; align-items: center; justify-content: space-between; font-family: var(--font-display); font-size: 18px; font-weight: 600; color: var(--color-brand); }
.tutor-example small { font-size: 11px; color: var(--color-brand); }
.tutor-question p { font-size: 14px; line-height: 1.9; }
.tutor-question .tutor-note { font-size: 11px; }
.tutor-diagram { display: block; width: 100%; max-width: 320px; height: auto; color: var(--color-brand); margin: 8px auto; }
.tutor-facts { display: flex; flex-wrap: wrap; gap: 7px; }
.tutor-facts span { padding: 4px 7px; border: 1px solid var(--color-border); border-radius: 6px; font-size: 11px; }
.tutor-classroom-heading { display: flex; align-items: center; gap: 12px; padding: 19px 22px; border-bottom: 1px solid var(--color-border); background: var(--color-surface); }
.tutor-classroom-heading > .tutor-badge { margin-left: auto; }
.tutor-classroom-heading p { font-size: 11px; color: var(--color-text-tertiary); margin-top: 3px; }
.tutor-teacher-icon { display: grid; place-items: center; flex: none; width: 42px; height: 42px; background: var(--role-accent-soft); border-radius: var(--radius-sm); font-size: 28px; color: var(--color-brand); }
.tutor-process { list-style: none; display: grid; grid-template-columns: repeat(3, minmax(0, 1fr)); gap: 6px; padding: 18px 20px 0; }
.tutor-process li { display: flex; align-items: center; gap: 6px; color: var(--color-text-tertiary); font-size: 11px; }
.tutor-process b { display: grid; place-items: center; flex: none; width: 23px; height: 23px; border: 1px solid var(--color-border); border-radius: 50%; font-size: 10px; font-weight: 500; }
.tutor-process .current, .tutor-process .done { color: var(--color-brand); }
.tutor-process .current b { border-color: var(--color-brand); background: var(--role-accent-soft); }
.tutor-process .done b { background: var(--color-brand); border-color: var(--color-brand); color: var(--paper-high); }
.tutor-status { min-height: 42px; padding: 12px 22px; color: var(--color-brand); font-size: 11px; line-height: 1.7; }
.tutor-thread { height: 320px; overflow-y: auto; overscroll-behavior: contain; padding: 8px 20px 20px; scrollbar-width: thin; }
.tutor-message { display: flex; gap: 9px; margin-bottom: 20px; }
.tutor-message-avatar { display: grid; place-items: center; flex: none; width: 29px; height: 29px; border-radius: 50%; background: var(--role-accent-soft); color: var(--color-brand); font-size: 12px; }
.tutor-message > div { min-width: 0; max-width: 92%; }
.tutor-message b { display: block; margin-bottom: 6px; color: var(--color-text-tertiary); font-size: 10px; font-weight: 500; }
.tutor-message p { padding: 12px 15px; min-height: 46px; border: 1px solid var(--color-border); border-left: 2px solid var(--color-accent-green-border); border-radius: 0 var(--radius-md) var(--radius-md); background: var(--color-surface); font-size: 14px; line-height: 1.95; white-space: pre-wrap; overflow-wrap: anywhere; }
.tutor-message--student { flex-direction: row-reverse; }
.tutor-message--student b { text-align: right; }
.tutor-message--student p { background: var(--role-accent-soft); border-color: transparent; border-radius: var(--radius-md) 0 var(--radius-md) var(--radius-md); }
.tutor-welcome { text-align: center; padding: 32px 4px 20px; }
.tutor-welcome > span { display: block; color: var(--color-brand); font-size: 42px; margin-bottom: 12px; }
.tutor-welcome h3 { font-family: var(--font-display); font-size: 20px; font-weight: 500; margin-bottom: 12px; }
.tutor-welcome p { color: var(--color-text-tertiary); font-size: 13px; line-height: 1.9; }
.tutor-welcome small { display: block; margin-top: 24px; font-size: 10px; color: var(--color-brand); }
.tutor-tools { display: flex; flex-wrap: wrap; gap: 8px; padding: 14px 20px 10px; border-top: 1px solid var(--color-border); }
.tutor-suggestions { display: flex; flex-wrap: wrap; gap: 8px; align-items: center; min-height: 16px; margin: 0 20px 12px; font-size: 11px; color: var(--color-text-tertiary); }
.tutor-suggestions button { min-height: 40px; padding: 7px 10px; border: 1px dashed var(--color-border); border-radius: var(--radius-sm); background: var(--color-surface-elevated); color: var(--color-brand); cursor: pointer; font: inherit; }
.tutor-composer { margin: 0 20px 20px; }
.tutor-composer label { display: block; margin-bottom: 9px; font-size: 12px; font-weight: 500; }
.tutor-composer textarea { display: block; width: 100%; min-height: 82px; max-height: 220px; resize: vertical; padding: 12px; border: 1px solid var(--color-border); border-radius: var(--radius-sm); background: var(--color-surface-elevated); color: var(--color-text-primary); font: inherit; font-size: 16px; line-height: 1.7; }
.tutor-composer textarea::placeholder { font-size: 12px; color: var(--color-text-tertiary); }
.tutor-composer-foot { display: flex; align-items: center; justify-content: space-between; gap: 8px; margin-top: 9px; }
.tutor-composer-foot > span { color: var(--color-text-tertiary); font-size: 10px; }
.tutor-no-student { text-align: center; padding: 40px 20px; }
.tutor-no-student p { margin: 12px 0 20px; color: var(--color-text-tertiary); font-size: 13px; }
.tutor-sr { position: absolute; width: 1px; height: 1px; overflow: hidden; clip-path: inset(50%); white-space: nowrap; }
@media (min-width: 1100px) {
  .tutor-layout { grid-template-columns: minmax(260px, .8fr) minmax(0, 1.4fr); gap: 24px; }
  .tutor-thread { height: 380px; }
}
@media (max-width: 599px) {
  .tutor-capture, .tutor-question, .tutor-example { padding: 16px; }
  .tutor-classroom-heading { padding: 16px; gap: 9px; }
  .tutor-process { padding: 16px 14px 0; }
  .tutor-process li { gap: 5px; }
  .tutor-status { padding: 12px 15px; }
  .tutor-thread { height: 300px; padding: 8px 14px 16px; }
  .tutor-message p { padding: 10px 12px; }
  .tutor-tools { padding: 12px 14px 8px; }
  .tutor-tools .tutor-button { padding: 8px 10px; }
  .tutor-composer { margin: 0 14px 17px; }
  .tutor-suggestions { margin: 0 14px 10px; }
  .tutor-composer-foot > span { font-size: 9px; }
}
@media (prefers-reduced-motion: reduce) { .tutor-button { transition: none; } }
</style>
