<template>
  <section ref="root" class="ai-tutor" :class="{ 'is-compact': frameHeight < 420, 'is-short': frameHeight < 340 }" :style="{ '--tutor-height': `${frameHeight}px` }" data-ai-tutor>
    <header class="tutor-heading">
      <h1>AI 辅导</h1>
      <button v-if="messages.length" type="button" class="tutor-quiet" data-tutor-new @click="newQuestion">
        <svg width="17" height="17" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.7" aria-hidden="true"><path d="M12 5v14M5 12h14"/></svg>
        新对话
      </button>
    </header>

    <div v-if="!available" class="tutor-no-student">
      <h2>先选择一名学生</h2><p>辅导对话会跟随当前学生，切换后重新开始。</p>
      <button type="button" class="tutor-button" @click="$emit('students')">选择学生</button>
    </div>

    <section v-else class="tutor-classroom" :class="{ 'has-messages': messages.length }" aria-label="AI 辅导对话">
      <div v-if="!messages.length" class="tutor-intro">
        <h2>有什么想问的？</h2><p>输入题目，或上传一张照片。</p>
      </div>
      <div v-show="messages.length" ref="thread" class="tutor-thread" role="log" aria-label="师生对话" aria-live="off" tabindex="0">
        <article v-for="message in messages" :key="message.id" class="tutor-message" :class="`tutor-message--${message.role}`" :aria-label="message.role === 'assistant' ? 'AI 回答' : '我的提问'">
          <div>
            <img v-if="message.image" class="tutor-message-image" :src="message.image" alt="本次提交的题目图片">
            <AiTutorAnswer v-if="message.content && message.role === 'assistant'" :content="message.content" />
            <p v-else-if="message.content">{{ message.content }}</p>
            <small v-if="message.state === 'incomplete'">未完成 · 未加入后续对话</small>
          </div>
        </article>
      </div>
      <p v-if="busy" class="tutor-status" role="status" data-tutor-status>{{ status }}</p>
      <div v-if="error || historyProblem || canRetry" class="tutor-feedback">
        <p v-if="error" class="tutor-error" role="alert">{{ error }}</p>
        <p v-if="historyProblem && historyProblem !== error" class="tutor-error" role="status">{{ historyProblem }}</p>
        <button v-if="canRetry" type="button" class="tutor-quiet" data-tutor-retry @click="retry">重试本次提问</button>
      </div>
      <form class="tutor-composer" :class="{ 'is-over': dragOver, 'has-preview': preview }" @submit.prevent="send()" @dragover.prevent="dragOver = !busy" @dragleave="dragOver = false" @drop.prevent="dropImage">
        <div v-if="preview" class="tutor-preview">
          <img :key="preview.url" :src="preview.url" alt="待发送的题目图片" @error="imageFailed"><span>{{ preview.name }}</span>
          <button type="button" class="tutor-remove" :disabled="busy" aria-label="移除图片" data-tutor-remove @click="removeImage">
            <svg width="15" height="15" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.7" aria-hidden="true"><path d="m6 6 12 12M18 6 6 18"/></svg>
          </button>
        </div>
        <label class="tutor-sr" for="ai-tutor-input">写下题目或继续追问</label>
        <textarea id="ai-tutor-input" ref="input" v-model="draft" rows="2" placeholder="写下题目，或说说你卡在哪一步…" aria-describedby="ai-tutor-input-help" @keydown="inputKeydown" @focus="ensureInputVisible" />
        <p id="ai-tutor-input-help" class="tutor-sr">每次提问最多 2,000 个字符。Enter 发送，Shift + Enter 换行。图片支持 JPEG、PNG、WebP，编码后最多 6,000,000 字符，约 4.5 MB。</p>
        <div class="tutor-composer-foot">
          <div class="tutor-attachments">
            <button type="button" class="tutor-quiet" :disabled="busy" @click="albumInput?.click()">
              <svg width="17" height="17" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.7" aria-hidden="true"><rect x="3" y="4.5" width="18" height="15" rx="2"/><circle cx="8" cy="9" r="1.5"/><path d="m21 16-5-5L8 19"/></svg>图片
            </button>
            <button type="button" class="tutor-quiet" :disabled="busy" data-tutor-photo @click="cameraInput?.click()">
              <svg width="17" height="17" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.7" aria-hidden="true"><path d="M4 6h4l2-3h4l2 3h4v14H4z"/><circle cx="12" cy="12" r="4"/></svg>拍照
            </button>
          </div>
          <button v-show="!busy" type="submit" class="tutor-send" :disabled="!canSend" aria-label="发送" data-tutor-send>
            <svg width="19" height="19" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.7" aria-hidden="true"><path d="M12 20V4m-6 6 6-6 6 6"/></svg>
          </button>
          <button v-if="busy" type="button" class="tutor-send tutor-stop" :aria-label="phase === 'image' ? '取消读取图片' : '停止生成'" data-tutor-stop @click="stop"><span aria-hidden="true"></span></button>
        </div>
        <input ref="albumInput" type="file" accept="image/jpeg,image/png,image/webp" :disabled="busy" hidden data-tutor-file="album" @change="imageChanged">
        <input ref="cameraInput" type="file" accept="image/jpeg,image/png,image/webp" capture="environment" :disabled="busy" hidden data-tutor-file="camera" @change="imageChanged">
      </form>
      <div v-if="!messages.length" class="tutor-example-row">
        <button type="button" :disabled="busy" data-tutor-example @click="example">试试：{{ tutorExample.title }}
          <svg width="14" height="14" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.7" aria-hidden="true"><path d="M6 18 18 6M7 6h11v11"/></svg>
        </button>
      </div>
      <p class="tutor-note">AI 内容请核对 · 对话仅保留在当前页面</p>
    </section>
    <p class="tutor-sr" aria-live="polite">{{ announcement }}</p>
  </section>
</template>

<script setup lang="ts">
import { defineAsyncComponent, defineComponent, h, nextTick, onMounted, onUnmounted, ref, toRef, watch } from 'vue'
import { tutorExample, useAiTutor } from '../composables/useAiTutor'
import { useAuth } from '../composables/useAuth'

const PlainAnswer = defineComponent({
  props: { content: { type: String, required: true } },
  setup: props => () => h('p', props.content),
})
const AiTutorAnswer = defineAsyncComponent({
  loader: () => import('./AiTutorAnswer.vue'),
  loadingComponent: PlainAnswer,
  errorComponent: PlainAnswer,
  delay: 0,
})

const props = defineProps<{ sessionKey: string | null; studentName: string }>()
defineEmits<{ students: [] }>()
const { apiFetch } = useAuth()
const { phase, busy, draft, messages, preview, error, announcement, available, canSend, canRetry, historyProblem,
  status, reset, stop, send, retry, example, selectImage, previewFailed, removeImage } = useAiTutor(toRef(props, 'sessionKey'), apiFetch)
const root = ref<HTMLElement | null>(null), thread = ref<HTMLElement | null>(null)
const input = ref<HTMLTextAreaElement | null>(null), albumInput = ref<HTMLInputElement | null>(null), cameraInput = ref<HTMLInputElement | null>(null)
const dragOver = ref(false), frameHeight = ref(500)
let viewObserver: ResizeObserver | undefined
function updateFrame() {
  const view = root.value?.closest('.portal-view')
  if (!(view instanceof HTMLElement)) return
  const bounds = view.getBoundingClientRect(), style = getComputedStyle(view), viewport = window.visualViewport
  const top = bounds.top + parseFloat(style.paddingTop)
  const bottom = Math.min(bounds.bottom - parseFloat(style.paddingBottom), (viewport?.offsetTop ?? 0) + (viewport?.height ?? window.innerHeight))
  frameHeight.value = Math.max(180, Math.floor(bottom - top))
}
function writeQuestion() { input.value?.focus({ preventScroll: true }); ensureInputVisible() }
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
  updateFrame()
  if (document.activeElement !== input.value) return
  nextTick(() => {
    const viewport = window.visualViewport, composer = input.value?.closest('form')
    const bottom = (viewport?.offsetTop ?? 0) + (viewport?.height ?? window.innerHeight)
    if (composer instanceof HTMLElement && composer.getBoundingClientRect().bottom > bottom) composer.scrollIntoView({ block: 'end' })
  })
}
watch(() => messages.value[messages.value.length - 1]?.content, () => {
  const element = thread.value
  if (!element || element.scrollHeight - element.scrollTop - element.clientHeight > 70) return
  nextTick(() => { if (thread.value === element) element.scrollTop = element.scrollHeight })
})
onMounted(() => {
  updateFrame()
  const view = root.value?.closest('.portal-view')
  if (view) { viewObserver = new ResizeObserver(updateFrame); viewObserver.observe(view) }
  window.addEventListener('resize', ensureInputVisible)
  window.visualViewport?.addEventListener('resize', ensureInputVisible)
  window.visualViewport?.addEventListener('scroll', ensureInputVisible)
})
onUnmounted(() => {
  viewObserver?.disconnect()
  window.removeEventListener('resize', ensureInputVisible)
  window.visualViewport?.removeEventListener('resize', ensureInputVisible)
  window.visualViewport?.removeEventListener('scroll', ensureInputVisible)
})
</script>

<style scoped>
.ai-tutor { display: flex; flex-direction: column; width: 100%; max-width: 800px; height: var(--tutor-height); min-height: 0; margin: 0 auto; color: var(--color-text-primary); }
.tutor-heading { display: flex; align-items: center; justify-content: space-between; flex: none; min-height: 44px; margin-bottom: 16px; }
.tutor-heading h1 { font-family: var(--font-sans); font-size: 17px; font-weight: 500; color: var(--color-text-secondary); }
.tutor-quiet { display: inline-flex; align-items: center; justify-content: center; gap: 7px; min-height: 44px; padding: 8px 10px; border: 0; border-radius: var(--radius-sm); background: transparent; color: var(--color-text-tertiary); font: inherit; font-size: 13px; cursor: pointer; }
.tutor-quiet:hover { background: var(--color-surface-subtle); color: var(--color-text-primary); }
.tutor-classroom { display: flex; flex-direction: column; justify-content: center; flex: 1; min-height: 0; }
.tutor-intro { flex: none; text-align: center; margin-bottom: 30px; }
.tutor-intro h2 { font-family: var(--font-display); font-size: clamp(27px, 3vw, 34px); font-weight: 500; line-height: 1.5; letter-spacing: .04em; }
.tutor-intro p { color: var(--color-text-tertiary); font-size: 14px; line-height: 1.8; margin-top: 10px; }
.tutor-classroom.has-messages { justify-content: flex-end; }
.tutor-thread { flex: 1; min-height: 0; overflow-y: auto; overscroll-behavior: contain; scrollbar-width: thin; padding: 12px 8px 22px; }
.tutor-message { display: flex; margin-bottom: 30px; font-size: 15px; line-height: 1.95; }
.tutor-message > div { min-width: 0; max-width: 100%; }
.tutor-message p { white-space: pre-wrap; overflow-wrap: anywhere; }
.tutor-message--user { justify-content: flex-end; }
.tutor-message--user > div { max-width: 88%; padding: 13px 18px; border-radius: 18px 18px 4px 18px; background: var(--color-surface-subtle); }
.tutor-message--assistant { padding: 0 6px; }
.tutor-message-image { display: block; width: auto; max-width: min(100%, 320px); max-height: 210px; object-fit: contain; border-radius: var(--radius-sm); margin-bottom: 10px; }
.tutor-message small { display: block; font-size: 12px; color: var(--color-text-tertiary); margin-top: 10px; }
.tutor-status { flex: none; color: var(--color-text-tertiary); font-size: 12px; line-height: 1.8; padding: 0 12px 10px; }
.tutor-feedback { flex: none; max-height: 25%; overflow-y: auto; padding: 0 5px 10px; }
.tutor-error { color: var(--color-accent-red); font-size: 12px; line-height: 1.7; overflow-wrap: anywhere; }
.tutor-composer { flex: none; padding: 14px 14px 10px; background: var(--color-surface-elevated); border: 1px solid var(--color-border-hover); border-radius: 20px; box-shadow: var(--shadow-rest); }
.tutor-composer:focus-within, .tutor-composer.is-over { border-color: var(--color-brand); }
.tutor-composer.is-over { background: var(--role-accent-soft); }
.tutor-composer textarea { display: block; width: 100%; min-height: 60px; max-height: 140px; resize: none; border: 0; border-radius: 0; padding: 2px 5px 8px; background: transparent; color: var(--color-text-primary); font: inherit; font-size: 16px; line-height: 1.75; }
.tutor-composer textarea:focus { outline: none; }
.tutor-composer textarea::placeholder { color: var(--color-text-tertiary); font-size: 14px; }
.tutor-composer-foot { display: flex; align-items: center; justify-content: space-between; gap: 10px; }
.tutor-attachments { display: flex; align-items: center; gap: 3px; }
.tutor-send { display: grid; place-items: center; flex: none; width: 44px; height: 44px; border: 0; border-radius: 50%; background: var(--color-brand); color: var(--paper-high); cursor: pointer; }
.tutor-send:disabled { background: var(--color-surface-subtle); color: var(--color-text-muted); cursor: default; }
.tutor-stop span { display: block; width: 13px; height: 13px; border-radius: 2px; background: currentColor; }
.tutor-preview { display: flex; align-items: center; gap: 10px; width: fit-content; max-width: 100%; padding: 6px 8px 6px 6px; margin-bottom: 10px; background: var(--color-surface-subtle); border-radius: var(--radius-sm); font-size: 12px; }
.tutor-preview img { width: 44px; height: 44px; object-fit: cover; border-radius: 7px; flex: none; }
.tutor-preview > span { min-width: 0; max-width: 220px; overflow: hidden; text-overflow: ellipsis; white-space: nowrap; color: var(--color-text-secondary); }
.tutor-remove { display: grid; place-items: center; flex: none; width: 44px; height: 44px; border: 0; border-radius: 50%; background: transparent; color: var(--color-text-tertiary); cursor: pointer; }
.tutor-remove:hover { background: var(--color-border); }
.tutor-example-row { flex: none; display: flex; justify-content: center; padding-top: 18px; }
.tutor-example-row button { display: inline-flex; align-items: center; justify-content: center; gap: 7px; min-height: 44px; border: 0; background: transparent; color: var(--color-text-tertiary); padding: 5px 10px; font: inherit; font-size: 12px; cursor: pointer; }
.tutor-example-row button:hover { color: var(--color-brand); }
.tutor-note { flex: none; text-align: center; color: var(--color-text-tertiary); font-size: 11px; line-height: 1.6; margin-top: 12px; }
.tutor-no-student { margin: auto; text-align: center; }
.tutor-no-student h2 { font-family: var(--font-display); font-size: 24px; font-weight: 500; }
.tutor-no-student p { margin: 12px 0 20px; color: var(--color-text-tertiary); font-size: 13px; line-height: 1.8; }
.tutor-button { min-height: 44px; padding: 9px 16px; border: 0; border-radius: var(--radius-sm); background: var(--color-brand); color: var(--paper-high); font: inherit; cursor: pointer; }
.tutor-sr { position: absolute; width: 1px; height: 1px; overflow: hidden; clip-path: inset(50%); white-space: nowrap; }
button:disabled { cursor: default; }
.tutor-quiet:disabled, .tutor-remove:disabled { opacity: .45; }
:focus-visible { outline: 2px solid var(--color-brand); outline-offset: 3px; }
.is-compact .tutor-heading { margin-bottom: 4px; }
.is-compact .tutor-intro { margin-bottom: 12px; }
.is-compact .tutor-intro h2 { font-size: 24px; }
.is-compact .tutor-intro p, .is-compact .tutor-note { display: none; }
.is-compact .tutor-composer textarea { min-height: 44px; }
.is-compact .tutor-example-row { padding-top: 4px; }
@media (max-width: 599px) {
  .tutor-heading { margin-bottom: 10px; }
  .tutor-heading h1 { font-size: 16px; }
  .tutor-intro { margin-bottom: 24px; }
  .tutor-intro h2 { font-size: 28px; }
  .tutor-intro p { font-size: 13px; margin-top: 8px; }
  .tutor-thread { padding: 10px 0 14px; }
  .tutor-message { font-size: 14px; margin-bottom: 24px; }
  .tutor-message--user > div { padding: 11px 14px; }
  .tutor-message--assistant { padding: 0 3px; }
  .tutor-composer { padding: 12px 10px 8px; border-radius: 18px; }
  .tutor-example-row { padding-top: 10px; }
  .tutor-preview > span { max-width: 150px; }
}
.is-short .tutor-intro, .is-short .tutor-example-row { display: none; }
.is-short .tutor-composer { position: relative; }
.is-short .tutor-composer textarea { height: 44px; min-height: 44px; padding-bottom: 4px; }
.is-short .tutor-preview { position: absolute; bottom: 8px; left: 10px; max-width: calc(100% - 74px); margin: 0; padding: 0; gap: 4px; background: transparent; }
.is-short .tutor-preview img { width: 32px; height: 32px; }
.is-short .has-preview .tutor-attachments { visibility: hidden; }
.is-short .tutor-status { position: absolute; width: 1px; height: 1px; padding: 0; overflow: hidden; clip-path: inset(50%); }
.is-short .tutor-feedback { flex-shrink: 1; min-height: 0; padding-bottom: 8px; }
</style>
