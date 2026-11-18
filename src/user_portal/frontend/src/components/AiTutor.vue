<template>
  <!-- Phones and tablets: a full-screen layer kept outside PortalShell's scrolling/clipping
       containers on iOS. Desktop: an in-page conversation that keeps the portal navigation. -->
  <Teleport to="body" :disabled="desktop">
    <section
      ref="root"
      class="ai-tutor"
      :class="{ 'is-short': !desktop && frameHeight < 460, 'is-inline': desktop }"
      :style="desktop ? undefined : layerStyle"
      :role="desktop ? 'region' : 'dialog'"
      :aria-modal="desktop ? undefined : 'true'"
      aria-labelledby="ai-tutor-title"
      tabindex="-1"
      data-ai-tutor
      :data-busy="busy"
    >
      <header class="tutor-bar" :inert="confirmingExit">
        <button v-if="!desktop" type="button" class="tutor-icon" aria-label="退出答疑" data-tutor-exit @click="requestExit">
          <svg width="20" height="20" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" aria-hidden="true"><path d="M18 6 6 18M6 6l12 12"/></svg>
        </button>
        <span v-else class="tutor-icon" aria-hidden="true"></span>
        <div class="tutor-title">
          <h1 id="ai-tutor-title">答疑</h1>
          <!-- Desktop keeps the portal top bar and its student switch. -->
          <button v-if="studentName && !desktop" type="button" class="tutor-student" :aria-label="`当前学生 ${studentName}，切换学生`" @click="$emit('students')">
            {{ studentName }}
            <svg width="11" height="11" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" aria-hidden="true"><path d="m6 9 6 6 6-6"/></svg>
          </button>
        </div>
        <button v-if="studentId" type="button" class="tutor-icon" aria-label="对话历史" title="对话历史" :aria-expanded="showHistory" :disabled="busy" @click="openHistory">
          <svg width="20" height="20" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.8" aria-hidden="true"><path d="M3 11a9 9 0 1 1 3 7M3 4v7h7M12 7v5l3 2"/></svg>
        </button>
        <button v-if="studentId" type="button" class="tutor-icon" aria-label="辅导记忆" title="辅导记忆" :aria-expanded="showMemories" :disabled="busy" @click="showMemories = !showMemories; showHistory = false">
          <svg width="20" height="20" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.8" aria-hidden="true"><path d="M5 3h14v18l-7-4-7 4z"/></svg>
        </button>
        <button v-if="messages.length" type="button" class="tutor-icon" aria-label="新对话" title="新对话" :disabled="clearingHistory" data-tutor-new @click="newQuestion">
          <svg width="20" height="20" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.8" stroke-linecap="round" aria-hidden="true"><path d="M12 5v14M5 12h14"/></svg>
        </button>
        <span v-else class="tutor-icon" aria-hidden="true"></span>
      </header>

      <div v-if="!available" class="tutor-no-student" :inert="confirmingExit">
        <h2>先选择一名学生</h2>
        <button type="button" class="tutor-button" @click="$emit('students')">选择学生</button>
      </div>

      <div v-else class="tutor-stage" :inert="confirmingExit">
        <AiTutorMemories v-if="showMemories && studentId" :key="sessionKey || ''" :session-key="sessionKey" :student-id="studentId" @close="showMemories = false" @source="openMemorySource" />
        <section v-if="showHistory" class="tutor-history tutor-column" aria-label="该学生的对话历史" :aria-busy="busy">
          <div class="tutor-history-heading"><strong>对话历史</strong><div class="tutor-history-actions"><button v-if="conversations.length" type="button" class="tutor-retry" :disabled="busy || execution?.status === 'running'" @click="confirmingClear = true">清除历史</button><button type="button" class="tutor-retry" :disabled="clearingHistory" @click="showHistory = false; confirmingClear = false">关闭</button></div></div>
          <div v-if="confirmingClear" class="tutor-history-confirm" role="group" aria-label="确认清除对话历史">
            <p>清除{{ studentName ? `「${studentName}」的` : '当前学生的' }}全部对话历史？记录会隐藏并保留在服务端，相关自动辅导记忆会失效。</p>
            <button type="button" class="tutor-retry" :disabled="busy" @click="confirmClearHistory">{{ clearingHistory ? '正在清除…' : '确认清除' }}</button><button type="button" class="tutor-retry" :disabled="busy" @click="confirmingClear = false">取消</button>
          </div>
          <p v-if="busy" role="status">{{ clearingHistory ? '正在清除…' : '正在读取…' }}</p>
          <p v-else-if="!conversations.length">还没有保存的对话。</p>
          <button v-for="item in conversations" :key="item.id" type="button" class="tutor-history-item" :disabled="busy" :aria-current="item.id === conversationId ? 'true' : undefined" @click="openConversation(item.id)">
            <span>{{ item.title }}</span><time :datetime="item.updatedAt">{{ new Date(item.updatedAt).toLocaleDateString() }}</time>
          </button>
        </section>
        <div ref="thread" class="tutor-thread" role="log" aria-label="答疑对话" aria-live="off" tabindex="0" @scroll="trackScroll">
          <div class="tutor-column">
            <div v-if="!messages.length" class="tutor-intro"><h2>有什么想问的？</h2></div>
            <article v-for="message in messages" :key="message.id" class="tutor-message" :class="`tutor-message--${message.role}`" :aria-label="message.role === 'assistant' ? 'AI 回答' : '我的提问'">
              <template v-if="message.role === 'user'">
                <button v-if="message.image" type="button" class="tutor-message-image" aria-label="放大查看题目图片" data-tutor-zoom @click="viewImage(message.image)">
                  <img :src="message.image" alt="本次提交的题目图片">
                </button>
                <p v-if="message.content">{{ message.content }}</p>
                <div v-if="message.meta?.problems.some(question => question.assetIds.length)" class="tutor-questions">
                  <button v-for="(question, index) in message.meta.problems.filter(question => question.assetIds.length)" :key="question.id" type="button" class="tutor-retry" :disabled="questionImageLoading || busy" @click="viewQuestionImages(question.assetIds)">
                    {{ questionImageLoading ? '正在打开…' : `查看第 ${index + 1} 题` }}
                  </button>
                </div>
              </template>
              <template v-else>
                <!-- Only real provider output creates a summary. The reader owns its expanded state. -->
                <details v-if="message.reasoning" class="tutor-reasoning" data-tutor-reasoning>
                  <summary>思路摘要<span v-if="!message.content && message.state === 'pending'"> · 正在接收</span></summary>
                  <p>{{ message.reasoning }}</p>
                </details>
                <div v-if="!message.content && message.state === 'pending'" class="tutor-waiting" data-tutor-typing>
                  <div class="tutor-waiting-line">
                    <span class="tutor-typing" aria-hidden="true"><i></i><i></i><i></i></span>
                    <span>{{ status }}</span>
                    <span class="tutor-elapsed" data-tutor-elapsed>已等待 {{ elapsedSeconds }} 秒</span>
                  </div>
                  <p v-if="elapsedSeconds >= 15" class="tutor-wait-hint">等待时间较长，可以继续等待或停止生成。</p>
                </div>
                <AiTutorAnswer v-else-if="message.content" :content="message.content" :streaming="message.state === 'pending'" @source="openMistakeSource" />
              </template>
              <small v-if="message.state === 'incomplete'">未完成 · 未加入后续对话</small>
            </article>
            <div v-if="error || sourceError || memoryNotice || questionNotice || historyProblem || canRetry || execution?.status === 'running'" class="tutor-feedback">
              <p v-if="sourceError" class="tutor-error" role="alert">{{ sourceError }}</p>
              <p v-if="memoryNotice" class="tutor-error" role="status">{{ memoryNotice }}</p>
              <p v-if="questionNotice" role="status">{{ questionNotice }}</p>
              <p v-if="error" class="tutor-error" role="alert">{{ error }}</p>
              <p v-if="historyProblem && historyProblem !== error" class="tutor-error" role="status">{{ historyProblem }}</p>
              <button v-if="canRetry" type="button" class="tutor-retry" data-tutor-retry @click="retry">
                <svg width="15" height="15" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.8" stroke-linecap="round" aria-hidden="true"><path d="M20 11a8 8 0 1 0-2.3 5.7M20 4v7h-7"/></svg>{{ execution?.status === 'completed' ? '同步历史' : execution ? '恢复回答' : '重试' }}
              </button>
              <template v-if="execution && !busy">
                <button type="button" class="tutor-retry" @click="refreshExecution">更新执行状态</button>
                <button v-if="execution.status === 'running'" type="button" class="tutor-retry" @click="stop">停止生成</button>
              </template>
            </div>
          </div>
        </div>

        <button v-if="awayFromLatest" type="button" class="tutor-jump" aria-label="回到最新内容" data-tutor-jump @click="jumpToLatest">
          <svg width="18" height="18" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.8" stroke-linecap="round" aria-hidden="true"><path d="M12 5v14m-6-6 6 6 6-6"/></svg>
        </button>
      </div>

      <form v-if="available" class="tutor-composer" :inert="confirmingExit" :class="{ 'is-over': dragOver }" @submit.prevent="submit" @dragover.prevent="dragOver = !busy" @dragleave="dragOver = false" @drop.prevent="dropImage">
          <div class="tutor-column">
            <div v-if="previews.length" class="tutor-previews">
              <div v-for="preview in previews" :key="preview.url" class="tutor-preview">
                <img :src="preview.url" alt="待发送的题目图片" @error="imageFailed"><span>{{ preview.name }}</span>
                <button type="button" class="tutor-remove" :disabled="busy" :aria-label="`移除图片 ${preview.name}`" data-tutor-remove @click="removeImage(preview.url)">
                  <svg width="14" height="14" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.8" aria-hidden="true"><path d="m6 6 12 12M18 6 6 18"/></svg>
                </button>
              </div>
            </div>
            <div class="tutor-field">
              <button type="button" class="tutor-attach" :disabled="busy || execution?.status === 'running'" aria-label="添加图片：拍照或从相册选择" title="拍照或选择图片" data-tutor-image @click="fileInput?.click()">
                <svg width="21" height="21" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.7" stroke-linejoin="round" aria-hidden="true"><path d="M4 7h3l2-3h6l2 3h3v13H4z"/><circle cx="12" cy="13" r="3.5"/></svg>
              </button>
              <label class="tutor-sr" for="ai-tutor-input">写下题目或继续追问</label>
              <textarea id="ai-tutor-input" ref="input" v-model="draft" rows="1" :placeholder="messages.length ? '继续追问…' : '写下题目，或添加图片'" aria-describedby="ai-tutor-input-help" @input="fitInput" @keydown="inputKeydown" @focus="syncViewport" />
              <p id="ai-tutor-input-help" class="tutor-sr">每次提问最多 2,000 个字符。Enter 发送，Shift + Enter 换行。每次最多 9 张图片，支持 JPEG、PNG、WebP；单张编码后最多 6,000,000 字符，约 4.5 MB，超出的照片会自动压缩。完整对话和图片合计最多 8 MiB。</p>
              <button v-if="!busy" type="submit" class="tutor-send" :disabled="!canSend" aria-label="发送" data-tutor-send>
                <svg width="19" height="19" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.9" stroke-linecap="round" aria-hidden="true"><path d="M12 19V5m-6 6 6-6 6 6"/></svg>
              </button>
              <button v-else type="button" class="tutor-send tutor-stop" :disabled="clearingHistory" :aria-label="clearingHistory ? '正在清除历史' : phase === 'image' ? '取消读取图片' : '停止生成'" data-tutor-stop @click="stop"><span aria-hidden="true"></span></button>
            </div>
          </div>
          <input ref="fileInput" type="file" accept="image/jpeg,image/png,image/webp" multiple :disabled="busy || execution?.status === 'running'" hidden data-tutor-file @change="imageChanged">
        </form>

      <div v-if="confirmingExit" class="tutor-confirm" @click.self="confirmingExit = false">
        <div class="tutor-confirm-card" role="alertdialog" aria-modal="true" aria-labelledby="tutor-confirm-title">
          <h2 id="tutor-confirm-title">结束这次辅导？</h2>
          <p>对话不会保存。</p>
          <div>
            <button ref="stayButton" type="button" class="tutor-confirm-stay" data-tutor-stay @click="confirmingExit = false">继续辅导</button>
            <button type="button" class="tutor-confirm-leave" data-tutor-leave @click="leave">结束</button>
          </div>
        </div>
      </div>
      <p class="tutor-sr" aria-live="polite">{{ announcement }}</p>
    </section>
  </Teleport>
  <RecordDetail v-if="sourceVisible" drawer-class="tutor-source-drawer" :visible="sourceVisible" :record="sourceRecord" :detail-data="sourceRecord" :loading="sourceLoading" :show-delete="false" @close="closeMistakeSource" @open-preview="viewSourceImages" />
  <ImagePreview v-model:visible="viewingImage" :image-urls="viewedImages" :initial-index="viewedImageIndex" />
</template>

<script setup lang="ts">
import { computed, defineAsyncComponent, defineComponent, h, nextTick, onMounted, onUnmounted, ref, toRef, watch } from 'vue'
import { useAiTutor } from '../composables/useAiTutor'
import { useTutorQuestions } from '../composables/useTutorQuestions'
import { useAuth } from '../composables/useAuth'
import { useModalManager } from '@/composables/useModalManager'
import { DESKTOP_QUERY, useMediaQuery } from '@shared/composables/useMediaQuery'
import ImagePreview from '@shared/components/data/ImagePreview.vue'
import AiTutorMemories from './AiTutorMemories.vue'
import RecordDetail from './RecordDetail.vue'
import { useTutorMistakeSource } from '../composables/useTutorMistakeSource'

const PlainAnswer = defineComponent({
  props: { content: { type: String, required: true }, streaming: Boolean },
  setup: props => () => h('p', props.content),
})
const AiTutorAnswer = defineAsyncComponent({
  loader: () => import('./AiTutorAnswer.vue'),
  loadingComponent: PlainAnswer,
  errorComponent: PlainAnswer,
  delay: 0,
})

const props = defineProps<{ sessionKey: string | null; studentName: string; studentId?: string | null }>()
const emit = defineEmits<{ students: []; exit: [] }>()
const { apiFetch } = useAuth()
const { openModal, closeModal } = useModalManager()
const desktop = useMediaQuery(DESKTOP_QUERY)
let scrollLocked = false
// Only the full-screen layer locks page scrolling; the desktop page keeps its own scroll area.
function lockScroll(lock: boolean) {
  if (lock === scrollLocked) return
  scrollLocked = lock
  if (lock) openModal(); else closeModal()
}
const { phase, elapsedSeconds, busy, draft, messages, previews, error, memoryNotice, questionOperationId, announcement, available, canSend, canRetry, historyProblem,
  status, reset, stop, send, retry, selectImages, previewFailed, removeImage, conversations, conversationId, execution, clearingHistory, clearHistory, refreshHistory, loadConversation, refreshExecution, syncQuestionMetadata } = useAiTutor(toRef(props, 'sessionKey'), apiFetch, props.studentId === undefined ? undefined : computed(() => props.studentId || null))
const { visible: sourceVisible, loading: sourceLoading, error: sourceError, record: sourceRecord, open: openMistakeSource, close: closeMistakeSource }
  = useTutorMistakeSource(toRef(props, 'sessionKey'), computed(() => props.studentId || null), apiFetch)
const { notice: questionNotice, loadingImage: questionImageLoading, openImages: openQuestionImages } = useTutorQuestions(
  toRef(props, 'sessionKey'), computed(() => props.studentId || null), conversationId, questionOperationId, busy, messages, computed(() => phase.value === 'complete'), apiFetch, syncQuestionMetadata)
async function viewQuestionImages(ids: string[]) { const images = await openQuestionImages(ids); if (images.length) viewSourceImages(images, 0) }
const showHistory = ref(false)
const showMemories = ref(false)
const confirmingClear = ref(false)
async function confirmClearHistory() { if (await clearHistory()) { confirmingClear.value = false; closeMistakeSource() } }
async function openHistory() { confirmingClear.value = false; showMemories.value = false; showHistory.value = !showHistory.value; if (showHistory.value) await refreshHistory() }
async function openConversation(id: string) { confirmingClear.value = false; await loadConversation(id); if (!error.value) showHistory.value = false }
async function openMemorySource(id: string) { await loadConversation(id); if (!error.value) showMemories.value = false }
watch(() => props.sessionKey, () => { showMemories.value = false; showHistory.value = false; confirmingClear.value = false })
const root = ref<HTMLElement | null>(null), thread = ref<HTMLElement | null>(null), stayButton = ref<HTMLButtonElement | null>(null)
const input = ref<HTMLTextAreaElement | null>(null), fileInput = ref<HTMLInputElement | null>(null)
const dragOver = ref(false), confirmingExit = ref(false), awayFromLatest = ref(false)
const viewingImage = ref(false), viewedImages = ref<string[]>([]), viewedImageIndex = ref(0)
watch(() => [props.sessionKey, conversationId.value], () => { viewingImage.value = false; viewedImages.value = [] })
const viewport = ref<{ top: number; height: number } | null>(null), windowHeight = ref(window.innerHeight)
const frameHeight = computed(() => viewport.value?.height ?? windowHeight.value)
// Follow the visual viewport so the composer stays above the on-screen keyboard.
const layerStyle = computed(() => viewport.value ? { top: `${viewport.value.top}px`, bottom: 'auto', height: `${viewport.value.height}px` } : undefined)

function syncViewport() {
  const visual = window.visualViewport
  windowHeight.value = window.innerHeight
  viewport.value = visual && Number.isFinite(visual.height) && visual.height > 0 ? { top: visual.offsetTop || 0, height: visual.height } : null
}
function nearLatest(element: HTMLElement) { return element.scrollHeight - element.scrollTop - element.clientHeight <= 70 }
function trackScroll() { if (thread.value) awayFromLatest.value = !nearLatest(thread.value) }
function jumpToLatest() {
  const element = thread.value
  if (!element) return
  element.scrollTo({ top: element.scrollHeight, behavior: matchMedia('(prefers-reduced-motion: reduce)').matches ? 'auto' : 'smooth' })
  awayFromLatest.value = false
}
function fitInput() {
  const element = input.value
  if (!element) return
  element.style.height = 'auto'
  element.style.height = `${Math.min(element.scrollHeight, 140)}px`
}
function submit() {
  const sending = send()
  nextTick(() => { fitInput(); if (thread.value) { thread.value.scrollTop = thread.value.scrollHeight; awayFromLatest.value = false } })
  return sending
}
function newQuestion() {
  closeMistakeSource(); reset(); dragOver.value = false; awayFromLatest.value = false
  nextTick(() => { fitInput(); input.value?.focus({ preventScroll: true }) })
}
function requestExit() {
  if (messages.value.length || busy.value || previews.value.length || draft.value.trim()) {
    confirmingExit.value = true
    nextTick(() => stayButton.value?.focus())
  } else emit('exit')
}
function leave() { confirmingExit.value = false; reset(); emit('exit') }
function imageChanged(event: Event) {
  const control = event.target as HTMLInputElement
  const files = Array.from(control.files || []); control.value = ''; selectImages(files)
}
function imageFailed(event: Event) {
  const image = event.currentTarget
  if (image instanceof HTMLImageElement) previewFailed(image.getAttribute('src') || '')
}
function viewSourceImages(images: string[], index: number) { viewedImageIndex.value = index; viewedImages.value = images; viewingImage.value = true }
function viewImage(image: string) { viewSourceImages([image], 0) }
function dropImage(event: DragEvent) { dragOver.value = false; selectImages(Array.from(event.dataTransfer?.files || [])) }
function inputKeydown(event: KeyboardEvent) {
  if (event.key === 'Enter' && !event.shiftKey && !event.isComposing && event.keyCode !== 229) { event.preventDefault(); submit() }
}
// The source drawer also listens on document. Handle its Escape during capture so
// one key cannot close the drawer and then trigger the tutor's exit confirmation.
function sourceKeydown(event: KeyboardEvent) {
  if (!sourceVisible.value || event.isComposing || event.key !== 'Escape') return
  event.preventDefault(); event.stopPropagation()
  if (viewingImage.value) viewingImage.value = false
  else closeMistakeSource()
}
function onKeydown(event: KeyboardEvent) {
  if (event.key !== 'Escape' || event.defaultPrevented || event.isComposing) return
  // An enlarged photo closes first, before Escape reaches the tutor itself.
  if (viewingImage.value) { event.preventDefault(); viewingImage.value = false; return }
  if (sourceVisible.value) { event.preventDefault(); closeMistakeSource(); return }
  // On desktop the tutor is an ordinary page; Escape only dismisses an open confirmation.
  if (desktop.value && !confirmingExit.value) return
  event.preventDefault()
  if (confirmingExit.value) confirmingExit.value = false
  else requestExit()
}
// Follow streamed output only while the reader is already at the latest content.
watch(() => { const latest = messages.value[messages.value.length - 1]; return `${latest?.reasoning?.length}:${latest?.content}` }, () => {
  const element = thread.value
  if (!element) return
  // Thinking scrolls inside its own capped box; keep its newest lines visible unless the reader scrolled up there.
  const boxes = element.querySelectorAll<HTMLElement>('[data-tutor-reasoning] p'), reasoning = boxes[boxes.length - 1]
  if (reasoning && nearLatest(reasoning)) nextTick(() => { reasoning.scrollTop = reasoning.scrollHeight })
  if (!nearLatest(element)) { awayFromLatest.value = true; return }
  nextTick(() => { if (thread.value === element) element.scrollTop = element.scrollHeight })
})
watch(() => messages.value.length, length => { if (!length) awayFromLatest.value = false })
watch(draft, () => nextTick(fitInput))

watch(desktop, value => {
  lockScroll(!value)
  if (value) confirmingExit.value = false
})
onMounted(() => {
  lockScroll(!desktop.value)
  syncViewport()
  window.addEventListener('keydown', sourceKeydown, true)
  window.addEventListener('keydown', onKeydown)
  window.addEventListener('resize', syncViewport)
  window.visualViewport?.addEventListener('resize', syncViewport)
  window.visualViewport?.addEventListener('scroll', syncViewport)
  nextTick(() => root.value?.focus({ preventScroll: true }))
})
onUnmounted(() => {
  lockScroll(false)
  window.removeEventListener('keydown', sourceKeydown, true)
  window.removeEventListener('keydown', onKeydown)
  window.removeEventListener('resize', syncViewport)
  window.visualViewport?.removeEventListener('resize', syncViewport)
  window.visualViewport?.removeEventListener('scroll', syncViewport)
})
</script>

<style scoped>
:global(.drawer-overlay:has(> .tutor-source-drawer)) { z-index: 70; }
.ai-tutor { position: fixed; inset: 0; z-index: 60; display: flex; flex-direction: column; height: 100vh; height: 100dvh; padding-top: env(safe-area-inset-top); background: var(--color-surface); color: var(--color-text-primary); overscroll-behavior: contain; outline: none; animation: tutor-in .26s var(--ease-out-quart); }
.tutor-column { width: 100%; max-width: 760px; margin: 0 auto; padding-inline: 16px; }
.tutor-bar { flex: none; display: flex; align-items: center; gap: 8px; width: 100%; max-width: 792px; margin: 0 auto; padding: 8px 8px 4px; }
.tutor-icon { display: grid; place-items: center; flex: none; width: 44px; height: 44px; padding: 0; border: 0; border-radius: var(--radius-full); background: transparent; color: var(--color-text-secondary); cursor: pointer; }
.tutor-icon:hover { background: var(--color-surface-subtle); color: var(--color-text-primary); }
.tutor-title { display: flex; flex: 1; min-width: 0; flex-direction: column; align-items: center; }
.tutor-title h1 { font-family: var(--font-sans); font-size: 15px; font-weight: 600; letter-spacing: normal; line-height: 1.4; }
.tutor-student { display: inline-flex; align-items: center; gap: 3px; max-width: 100%; min-height: 24px; padding: 0 6px; border: 0; border-radius: var(--radius-sm); background: transparent; color: var(--color-text-tertiary); font: inherit; font-size: 12px; cursor: pointer; }
.tutor-student:hover { color: var(--color-text-primary); }
.tutor-stage { position: relative; display: flex; flex: 1; min-height: 0; flex-direction: column; }
.tutor-history { flex: none; max-height: 45%; overflow: auto; padding-block: 12px; border-bottom: 1px solid var(--color-border); font-size: 13px; }
.tutor-history-heading { display: flex; align-items: center; justify-content: space-between; margin-bottom: 8px; }
.tutor-history-actions { display: flex; flex-wrap: wrap; justify-content: flex-end; gap: 8px; }
.tutor-history-confirm { padding-block: 8px; }
.tutor-history-confirm p { line-height: 1.6; overflow-wrap: anywhere; }
.tutor-history-item { display: flex; justify-content: space-between; gap: 16px; width: 100%; min-height: 44px; padding: 10px 4px; border: 0; border-bottom: 1px solid var(--color-border); background: transparent; color: var(--color-text-primary); text-align: left; font: inherit; cursor: pointer; }
.tutor-history-item span { min-width: 0; overflow: hidden; text-overflow: ellipsis; white-space: nowrap; }
.tutor-history-item time { flex: none; color: var(--color-text-tertiary); }
.tutor-history-item[aria-current="true"] { font-weight: 600; }
.tutor-thread { flex: 1; min-height: 0; overflow-y: auto; overscroll-behavior: contain; scrollbar-width: thin; outline: none; }
.tutor-thread .tutor-column { display: flex; flex-direction: column; min-height: 100%; padding-block: 12px 24px; }
.tutor-intro { margin: auto 0; padding-bottom: 6vh; text-align: center; }
.tutor-intro h2 { font-family: var(--font-display); font-size: clamp(26px, 3vw, 32px); font-weight: 500; letter-spacing: .04em; line-height: 1.5; }
.tutor-message { display: flex; flex-direction: column; margin-bottom: 26px; font-size: 15px; line-height: 1.9; animation: tutor-message-in .22s var(--ease-out-quart); }
.tutor-message p { white-space: pre-wrap; overflow-wrap: anywhere; }
.tutor-message--user { align-items: flex-end; align-self: flex-end; max-width: 86%; }
.tutor-message--user p { padding: 10px 16px; border-radius: 18px 18px 4px 18px; background: var(--color-surface-subtle); }
.tutor-message--assistant { min-width: 0; padding-inline: 2px; }
.tutor-message-image { display: block; max-width: min(100%, 280px); margin-bottom: 8px; padding: 0; border: 0; border-radius: 14px; background: transparent; cursor: zoom-in; }
.tutor-message-image img { display: block; max-width: 100%; max-height: 220px; object-fit: contain; border-radius: 14px; }
.tutor-message small { margin-top: 8px; color: var(--color-text-tertiary); font-size: 12px; }
.tutor-reasoning { margin-bottom: 6px; color: var(--color-text-tertiary); font-size: 13px; line-height: 1.7; }
.tutor-reasoning summary { width: fit-content; min-height: 32px; cursor: pointer; }
.tutor-reasoning p { max-height: 220px; overflow-y: auto; padding-left: 12px; border-left: 2px solid var(--color-border); }
.tutor-waiting { color: var(--color-text-secondary); font-size: 13px; }
.tutor-waiting-line { display: flex; flex-wrap: wrap; align-items: center; gap: 0 8px; min-height: 30px; }
.tutor-elapsed { color: var(--color-text-tertiary); font-variant-numeric: tabular-nums; white-space: nowrap; }
.tutor-wait-hint { margin-top: 4px; color: var(--color-text-tertiary); line-height: 1.7; }
.tutor-typing { display: inline-flex; align-items: center; gap: 5px; height: 30px; }
.tutor-typing i { width: 7px; height: 7px; border-radius: 50%; background: var(--color-text-tertiary); animation: tutor-dot 1.2s ease-in-out infinite; }
.tutor-typing i:nth-child(2) { animation-delay: .15s; }
.tutor-typing i:nth-child(3) { animation-delay: .3s; }
.tutor-feedback { display: flex; flex-wrap: wrap; align-items: center; gap: 4px 10px; margin-top: -10px; }
.tutor-questions { display: flex; flex-wrap: wrap; gap: 6px; margin-top: 8px; }
.tutor-error { flex-basis: 100%; color: var(--color-accent-red); font-size: 13px; line-height: 1.7; overflow-wrap: anywhere; }
.tutor-retry { display: inline-flex; align-items: center; gap: 6px; min-height: 40px; padding: 0 14px; border: 1px solid var(--color-border-hover); border-radius: var(--radius-full); background: transparent; color: var(--color-text-primary); font: inherit; font-size: 13px; cursor: pointer; }
.tutor-retry:hover { background: var(--color-surface-subtle); }
.tutor-jump { position: absolute; left: 50%; bottom: 10px; z-index: 1; display: grid; place-items: center; width: 40px; height: 40px; margin-left: -20px; border: 1px solid var(--color-border); border-radius: 50%; background: var(--color-surface-elevated); color: var(--color-text-secondary); box-shadow: var(--shadow-rest); cursor: pointer; }
.tutor-composer { flex: none; padding: 6px 0 calc(10px + env(safe-area-inset-bottom)); background: var(--color-surface); }
.tutor-field { display: flex; align-items: flex-end; gap: 4px; padding: 5px; border: 1px solid var(--color-border-hover); border-radius: 24px; background: var(--color-surface-elevated); box-shadow: var(--shadow-rest); }
.tutor-field:focus-within, .is-over .tutor-field { border-color: var(--color-brand); }
.is-over .tutor-field { background: var(--role-accent-soft); }
.tutor-field textarea { flex: 1; min-width: 0; height: 44px; max-height: 140px; padding: 10px 4px; border: 0; background: transparent; color: var(--color-text-primary); font: inherit; font-size: 16px; line-height: 24px; resize: none; }
.tutor-field textarea:focus { outline: none; }
.tutor-field textarea::placeholder { color: var(--color-text-tertiary); font-size: 15px; }
.tutor-attach { display: grid; place-items: center; flex: none; width: 44px; height: 44px; border: 0; border-radius: 50%; background: transparent; color: var(--color-text-secondary); cursor: pointer; }
.tutor-attach:hover:not(:disabled) { background: var(--color-surface-subtle); color: var(--color-text-primary); }
.tutor-send { display: grid; place-items: center; flex: none; width: 44px; height: 44px; border: 0; border-radius: 50%; background: var(--color-brand); color: var(--paper-high); cursor: pointer; }
.tutor-send:disabled { background: var(--color-surface-subtle); color: var(--color-text-muted); cursor: default; }
.tutor-stop span { width: 12px; height: 12px; border-radius: 2px; background: currentColor; }
.tutor-previews { display: flex; gap: 8px; overflow-x: auto; max-height: 64px; margin-bottom: 8px; }
.tutor-preview { display: flex; flex: none; align-items: center; gap: 8px; width: fit-content; max-width: 100%; padding: 4px; border-radius: 14px; background: var(--color-surface-subtle); font-size: 12px; }
.tutor-preview img { flex: none; width: 44px; height: 44px; object-fit: cover; border-radius: 10px; }
.tutor-preview > span { min-width: 0; max-width: 200px; overflow: hidden; color: var(--color-text-secondary); text-overflow: ellipsis; white-space: nowrap; }
.tutor-remove { display: grid; place-items: center; flex: none; width: 36px; height: 36px; border: 0; border-radius: 50%; background: transparent; color: var(--color-text-tertiary); cursor: pointer; }
.tutor-remove:hover { background: var(--color-border); }
.tutor-no-student { display: flex; flex: 1; flex-direction: column; align-items: center; justify-content: center; gap: 18px; padding: 16px; text-align: center; }
.tutor-no-student h2 { font-family: var(--font-display); font-size: 24px; font-weight: 500; }
.tutor-button { min-height: 44px; padding: 9px 18px; border: 0; border-radius: var(--radius-full); background: var(--color-brand); color: var(--paper-high); font: inherit; cursor: pointer; }
.tutor-confirm { position: absolute; inset: 0; z-index: 2; display: flex; align-items: flex-end; justify-content: center; padding: 16px 16px calc(16px + env(safe-area-inset-bottom)); background: var(--color-overlay); }
.tutor-confirm-card { width: 100%; max-width: 360px; padding: 22px 20px 16px; border-radius: var(--radius-xl); background: var(--color-surface-elevated); box-shadow: var(--shadow-elevated); text-align: center; animation: tutor-in .2s var(--ease-out-quart); }
.tutor-confirm-card h2 { font-family: var(--font-sans); font-size: 16px; font-weight: 600; letter-spacing: normal; }
.tutor-confirm-card p { margin-top: 6px; color: var(--color-text-secondary); font-size: 13px; }
.tutor-confirm-card div { display: flex; gap: 8px; margin-top: 18px; }
.tutor-confirm-card button { flex: 1; min-height: 44px; border-radius: var(--radius-md); font: inherit; font-size: 14px; cursor: pointer; }
.tutor-confirm-stay { border: 1px solid var(--color-border-hover); background: transparent; color: var(--color-text-primary); }
.tutor-confirm-leave { border: 0; background: var(--color-brand); color: var(--paper-high); }
.tutor-sr { position: absolute; width: 1px; height: 1px; overflow: hidden; clip-path: inset(50%); white-space: nowrap; }
button:disabled { cursor: default; }
.tutor-attach:disabled, .tutor-remove:disabled { opacity: .45; }
.ai-tutor :focus-visible { outline: 2px solid var(--color-brand); outline-offset: 2px; }
.is-short .tutor-intro { padding-bottom: 0; }
.is-short .tutor-intro h2 { font-size: 22px; }
.is-short .tutor-bar { padding-block: 2px 0; }
.is-short .tutor-student { display: none; }
@media (min-width: 1024px) {
  .tutor-bar { padding-top: 14px; }
  .tutor-confirm { align-items: center; }
  .tutor-message { font-size: 16px; }
}
/* Desktop: fill the portal content area beside the navigation rail instead of covering the screen. */
.ai-tutor.is-inline { position: relative; inset: auto; z-index: auto; height: 100%; min-height: 420px; padding-top: 0; background: transparent; animation: none; }
.ai-tutor.is-inline .tutor-bar { padding-top: 0; }
.ai-tutor.is-inline .tutor-composer { padding-bottom: 0; background: transparent; }
@keyframes tutor-in { from { opacity: 0; transform: translateY(14px); } to { opacity: 1; transform: none; } }
@keyframes tutor-message-in { from { opacity: 0; transform: translateY(6px); } to { opacity: 1; transform: none; } }
@keyframes tutor-dot { 0%, 80%, 100% { opacity: .25; transform: translateY(0); } 40% { opacity: 1; transform: translateY(-3px); } }
@media (prefers-reduced-motion: reduce) {
  .ai-tutor, .tutor-message, .tutor-confirm-card { animation: none; }
  .tutor-typing i { animation: none; opacity: .6; }
}
</style>
