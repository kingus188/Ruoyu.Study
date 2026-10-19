<template>
  <div ref="root" class="ip-page ai-tutor" data-ai-tutor>
    <PageHead title="AI 辅导" overline="一题一解" overline-en="AI TUTOR" subtitle="把一道难题，慢慢讲明白。" />
    <div class="tutor-intro">
      <p><span class="tutor-badge">详细解答</span> 发来题目或照片，首条回复即展示完整思路与步骤。</p>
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
            <button type="button" class="tutor-button tutor-button--primary" :disabled="busy" data-tutor-photo @click="cameraInput?.click()">拍照提问</button>
            <div class="tutor-file-actions">
              <button type="button" class="tutor-button" :disabled="busy" @click="albumInput?.click()">上传图片</button>
              <button type="button" class="tutor-button" :disabled="busy" @click="cameraInput?.click()">使用相机</button>
              <button type="button" class="tutor-button" :disabled="busy" @click="writeQuestion">文字提问</button>
            </div>
          </div>
          <input ref="albumInput" type="file" accept="image/jpeg,image/png,image/webp" :disabled="busy" hidden data-tutor-file="album" @change="imageChanged">
          <input ref="cameraInput" type="file" accept="image/jpeg,image/png,image/webp" capture="environment" :disabled="busy" hidden data-tutor-file="camera" @change="imageChanged">
          <div v-if="preview" class="tutor-preview">
            <img :key="preview.url" :src="preview.url" alt="本次提问的本地图片预览" @error="imageFailed"><span>{{ preview.name }}</span>
          </div>
          <p class="tutor-note">支持 JPEG、PNG、WebP；编码后最多 6,000,000 字符（约 4.5 MB）。选择后点击发送。</p>
          <p v-if="error && !messages.length" class="tutor-error" role="alert">{{ error }}</p>
        </section>

        <button type="button" class="tutor-example" :disabled="busy" data-tutor-example @click="example">
          <span class="tutor-eyebrow">试一道示例题 · {{ tutorExample.subject }}</span>
          <strong>{{ tutorExample.title }} <span aria-hidden="true">→</span></strong>
          <span>{{ tutorExample.question }}</span><small>点击开始辅导</small>
        </button>

      </aside>

      <section ref="classroom" class="tutor-card tutor-classroom" aria-label="AI 辅导对话">
        <header class="tutor-classroom-heading"><span class="tutor-teacher-icon" aria-hidden="true">✧</span><div><h2>若愚老师</h2><p>详细步骤、计算与答案，直接呈现</p></div><span class="tutor-badge">AI 辅导</span></header>
        <p class="tutor-status" role="status" data-tutor-status>{{ status }}</p>
        <div ref="thread" class="tutor-thread" role="log" aria-label="师生对话" aria-live="off" tabindex="0">
          <article v-for="message in messages" :key="message.id" class="tutor-message" :class="`tutor-message--${message.role}`">
            <span class="tutor-message-avatar" aria-hidden="true">{{ message.role === 'assistant' ? '若' : '我' }}</span>
            <div><b>{{ message.role === 'assistant' ? '若愚老师' : `学生 · ${studentName}` }}</b><img v-if="message.image" class="tutor-message-image" :src="message.image" alt="本次提交的题目图片"><p>{{ message.content }}</p><small v-if="message.state === 'incomplete'">未完成 · 未加入后续对话</small></div>
          </article>
          <div v-if="!messages.length" class="tutor-welcome"><span aria-hidden="true">✧</span><h3>你好，我们一起想一想。</h3><p>不会做也没关系。发来题目，<br>我会陪你从第一个条件开始。</p><small>读懂题意 → 详细步骤 → 计算与答案</small></div>
        </div>
        <div class="tutor-tools">
          <p v-if="error && messages.length" class="tutor-error" role="alert">{{ error }}</p>
          <button v-if="busy" type="button" class="tutor-button" data-tutor-stop @click="stop">停止生成</button>
          <button v-if="canRetry" type="button" class="tutor-button" data-tutor-retry @click="retry">重试本次提问</button>
          <p v-if="historyProblem" class="tutor-error" role="status">{{ historyProblem }}</p>
        </div>
        <form class="tutor-composer" @submit.prevent="send()">
          <label for="ai-tutor-input">写下题目，或说说你卡在哪一步</label>
          <textarea id="ai-tutor-input" ref="input" v-model="draft" rows="2" placeholder="试试：为什么周长要先除以 2？" @keydown="inputKeydown" @focus="ensureInputVisible" />
          <div class="tutor-composer-foot"><span>Enter 发送 · Shift + Enter 换行</span><button type="submit" class="tutor-button tutor-button--primary" :disabled="!canSend" data-tutor-send>{{ busy ? '回复中…' : '发送 →' }}</button></div>
          <p class="tutor-note">每次提问最多 2,000 个字符；对话仅保留在当前页面。AI 内容请核对，离页会清空。</p>
        </form>
        <p class="tutor-sr" aria-live="polite">{{ announcement }}</p>
      </section>
    </div>
  </div>
</template>

<script setup lang="ts">
import { nextTick, onMounted, onUnmounted, ref, toRef, watch } from 'vue'
import PageHead from '@shared/components/layout/PageHead.vue'
import { tutorExample, useAiTutor } from '../composables/useAiTutor'
import { useAuth } from '../composables/useAuth'

const props = defineProps<{ sessionKey: string | null; studentName: string }>()
defineEmits<{ students: [] }>()
const { apiFetch } = useAuth()
const { phase, busy, draft, messages, preview, error, announcement, available, canSend, canRetry, historyProblem,
  status, reset, stop, send, retry, example, selectImage, previewFailed } = useAiTutor(toRef(props, 'sessionKey'), apiFetch)
const root = ref<HTMLElement | null>(null), classroom = ref<HTMLElement | null>(null), thread = ref<HTMLElement | null>(null)
const input = ref<HTMLTextAreaElement | null>(null), albumInput = ref<HTMLInputElement | null>(null), cameraInput = ref<HTMLInputElement | null>(null)
const dragOver = ref(false)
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
  if (value === 'waiting' && matchMedia('(max-width: 1099px)').matches) nextTick(() => scrollToElement(classroom.value))
})
watch(() => messages.value[messages.value.length - 1]?.content, () => {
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
.tutor-capture { padding: 19px; }
.tutor-card h2 { font-size: 15px; font-weight: 600; }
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
.tutor-classroom-heading { display: flex; align-items: center; gap: 12px; padding: 19px 22px; border-bottom: 1px solid var(--color-border); background: var(--color-surface); }
.tutor-classroom-heading > .tutor-badge { margin-left: auto; }
.tutor-classroom-heading p { font-size: 11px; color: var(--color-text-tertiary); margin-top: 3px; }
.tutor-teacher-icon { display: grid; place-items: center; flex: none; width: 42px; height: 42px; background: var(--role-accent-soft); border-radius: var(--radius-sm); font-size: 28px; color: var(--color-brand); }
.tutor-status { min-height: 42px; padding: 12px 22px; color: var(--color-brand); font-size: 11px; line-height: 1.7; }
.tutor-thread { height: 320px; overflow-y: auto; overscroll-behavior: contain; padding: 8px 20px 20px; scrollbar-width: thin; }
.tutor-message { display: flex; gap: 9px; margin-bottom: 20px; }
.tutor-message-avatar { display: grid; place-items: center; flex: none; width: 29px; height: 29px; border-radius: 50%; background: var(--role-accent-soft); color: var(--color-brand); font-size: 12px; }
.tutor-message-image { display: block; max-width: 100%; max-height: 180px; object-fit: contain; margin-bottom: 8px; }
.tutor-message small { display: block; margin-top: 6px; color: var(--color-text-tertiary); font-size: 11px; }
.tutor-message > div { min-width: 0; max-width: 92%; }
.tutor-message b { display: block; margin-bottom: 6px; color: var(--color-text-tertiary); font-size: 10px; font-weight: 500; }
.tutor-message p { padding: 12px 15px; min-height: 46px; border: 1px solid var(--color-border); border-left: 2px solid var(--color-accent-green-border); border-radius: 0 var(--radius-md) var(--radius-md); background: var(--color-surface); font-size: 14px; line-height: 1.95; white-space: pre-wrap; overflow-wrap: anywhere; }
.tutor-message--user { flex-direction: row-reverse; }
.tutor-message--user b { text-align: right; }
.tutor-message--user p { background: var(--role-accent-soft); border-color: transparent; border-radius: var(--radius-md) 0 var(--radius-md) var(--radius-md); }
.tutor-welcome { text-align: center; padding: 32px 4px 20px; }
.tutor-welcome > span { display: block; color: var(--color-brand); font-size: 42px; margin-bottom: 12px; }
.tutor-welcome h3 { font-family: var(--font-display); font-size: 20px; font-weight: 500; margin-bottom: 12px; }
.tutor-welcome p { color: var(--color-text-tertiary); font-size: 13px; line-height: 1.9; }
.tutor-welcome small { display: block; margin-top: 24px; font-size: 10px; color: var(--color-brand); }
.tutor-tools > p { flex-basis: 100%; }
.tutor-tools { display: flex; flex-wrap: wrap; gap: 8px; padding: 14px 20px 10px; border-top: 1px solid var(--color-border); }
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
  .tutor-capture, .tutor-example { padding: 16px; }
  .tutor-classroom-heading { padding: 16px; gap: 9px; }
  .tutor-status { padding: 12px 15px; }
  .tutor-thread { height: 300px; padding: 8px 14px 16px; }
  .tutor-message p { padding: 10px 12px; }
  .tutor-tools { padding: 12px 14px 8px; }
  .tutor-tools .tutor-button { padding: 8px 10px; }
  .tutor-composer { margin: 0 14px 17px; }
  .tutor-composer-foot > span { font-size: 9px; }
}
@media (prefers-reduced-motion: reduce) { .tutor-button { transition: none; } }
</style>
