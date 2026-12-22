<template>
  <!-- Phones and tablets: a full-screen layer kept outside PortalShell's scrolling/clipping
       containers on iOS. Desktop: an in-page conversation that keeps the portal navigation. -->
  <Teleport to="body" :disabled="desktop">
    <section
      ref="root"
      class="ai-tutor"
      :class="{ 'is-short': !desktop && frameHeight < 460, 'is-inline': desktop, 'is-empty': available && !messages.length }"
      :style="desktop ? undefined : layerStyle"
      :role="desktop ? 'region' : 'dialog'"
      :aria-modal="desktop ? undefined : 'true'"
      aria-label="答疑"
      tabindex="-1"
      data-ai-tutor
      :data-busy="busy"
    >
      <header class="tutor-bar" :inert="confirmingExit">
        <CloseButton v-if="!desktop" variant="quiet" aria-label="退出答疑" data-tutor-exit @click="requestExit" />
        <button v-if="available && studentId" type="button" class="tutor-history-toggle" :aria-expanded="showHistory" :aria-controls="showHistory ? 'tutor-history-list' : undefined" @click="toggleHistory">
          <svg width="17" height="17" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.8" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true"><path d="M3 11a9 9 0 1 1 3 7M3 4v7h7M12 7v5l3 2"/></svg>
          <strong>对话历史</strong>
          <svg class="tutor-history-chevron" width="14" height="14" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true"><path d="m6 9 6 6 6-6"/></svg>
        </button>
        <button v-if="messages.length" type="button" class="tutor-icon tutor-new" aria-label="新对话" title="新对话" data-tutor-new @click="newQuestion">
          <svg width="18" height="18" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.9" stroke-linecap="round" aria-hidden="true"><path d="M12 5v14M5 12h14"/></svg>
          <span class="tutor-new-label" aria-hidden="true">新对话</span>
        </button>
      </header>

      <div v-if="!available" class="tutor-no-student" :inert="confirmingExit">
        <span class="tutor-mark" aria-hidden="true"><svg width="26" height="26" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.7" stroke-linecap="round" stroke-linejoin="round"><circle cx="12" cy="8" r="3.6"/><path d="M5 20a7 7 0 0 1 14 0"/></svg></span>
        <h2>先选择一名学生</h2>
        <p>答疑会按学生保存对话，选好后就可以提问。</p>
        <button type="button" class="tutor-button" @click="$emit('students')">选择学生</button>
      </div>

      <div v-else class="tutor-stage" :inert="confirmingExit">
        <section v-if="showHistory" id="tutor-history-list" ref="historyPanel" class="tutor-history tutor-column" aria-label="该学生的对话历史" :aria-busy="!!historyAction">
          <p v-if="historyError" class="ip-alert" role="alert">{{ historyError }} <button type="button" :disabled="!!historyAction" @click="refreshHistory">重新读取</button></p>
          <p v-if="historyAction === 'list'" class="tutor-history-note" role="status"><span class="tutor-spinner" aria-hidden="true"></span>正在读取…</p>
          <p v-else-if="!conversations.length && !historyError" class="tutor-history-note">还没有保存的对话。</p>
          <template v-for="(group, index) in historyGroups" :key="`${index}:${group.label}`">
            <h3 class="tutor-history-group">{{ group.label }}</h3>
            <div v-for="item in group.items" :key="item.id" class="tutor-history-row" :class="{ 'is-current': item.id === conversationId }">
              <button type="button" class="tutor-history-item" :disabled="busy || !!historyAction" :aria-current="item.id === conversationId ? 'true' : undefined" @click="openConversation(item.id)">
                <span>{{ item.title }}</span><time :datetime="item.updatedAt" :title="exactLabel(item.updatedAt)">{{ historyTime(group.label, item.updatedAt) }}</time>
              </button>
              <button type="button" class="tutor-history-action" :aria-label="`删除对话：${item.title}`" :disabled="!canDeleteConversation" @click="removeFromHistory(item.id)">删除</button>
            </div>
          </template>
        </section>
        <div ref="thread" class="tutor-thread" role="log" aria-label="答疑对话" aria-live="off" tabindex="0" @scroll="trackScroll">
          <div class="tutor-column">
            <div v-if="!messages.length" class="tutor-intro">
              <span class="tutor-mark" aria-hidden="true"><svg width="28" height="28" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.6" stroke-linecap="round" stroke-linejoin="round"><path d="m12 3 2.4 6.6L21 12l-6.6 2.4L12 21l-2.4-6.6L3 12l6.6-2.4zM19 3v4M17 5h4"/></svg></span>
              <h2>有什么想问的？</h2>
            </div>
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
                <details v-if="message.reasoning?.trim()" class="tutor-reasoning" data-tutor-reasoning>
                  <summary>
                    <svg class="tutor-reasoning-icon" width="16" height="16" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.7" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true"><path d="M5 19h4l11-11-4-4L5 15v4ZM14 6l4 4"/></svg>
                    <strong :class="{ 'is-live': !message.content && message.state === 'pending' }">思路摘要</strong>
                    <template v-if="!message.content && message.state === 'pending'">
                      <span class="tutor-reasoning-excerpt" aria-hidden="true"><span>{{ message.reasoning }}</span></span>
                      <span class="tutor-elapsed" data-tutor-elapsed>{{ elapsedSeconds }} 秒</span>
                    </template>
                    <svg class="tutor-reasoning-chevron" width="14" height="14" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true"><path d="m6 9 6 6 6-6"/></svg>
                  </summary>
                  <p>{{ message.reasoning }}</p>
                </details>
                <div v-else-if="!message.content && message.state === 'pending'" class="tutor-waiting" data-tutor-typing>
                  <div class="tutor-waiting-line">
                    <span class="tutor-typing" aria-hidden="true"><i></i><i></i><i></i></span>
                    <span>{{ status }}</span>
                    <span class="tutor-elapsed" data-tutor-elapsed>已等待 {{ elapsedSeconds }} 秒</span>
                  </div>
                </div>
                <AiTutorAnswer v-if="message.content" :content="message.content" :streaming="message.state === 'pending'" @source="openMistakeSource" />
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
                <svg width="15" height="15" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.8" stroke-linecap="round" aria-hidden="true"><path d="M20 11a8 8 0 1 0-2.3 5.7M20 4v7h-7"/></svg>{{ execution?.status === 'completed' ? '同步历史' : execution ? '重试这道题' : '重试' }}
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
              <label class="tutor-sr" for="ai-tutor-input">输入你的问题</label>
              <textarea id="ai-tutor-input" ref="input" v-model="draft" rows="1" :placeholder="messages.length ? '还想问点什么？' : '写下题目，或添加图片'" aria-describedby="ai-tutor-input-help" @input="fitInput" @keydown="inputKeydown" @focus="syncViewport" />
              <p id="ai-tutor-input-help" class="tutor-sr">每次提问最多 2,000 个字符。Enter 发送，Shift + Enter 换行。每次最多 9 张图片，支持 JPEG、PNG、WebP；单张编码后最多 6,000,000 字符，约 4.5 MB，超出的照片会自动压缩。完整对话和图片合计最多 8 MiB。</p>
              <button v-if="!busy" type="submit" class="tutor-send" :disabled="!canSend" aria-label="发送" data-tutor-send>
                <svg width="19" height="19" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.9" stroke-linecap="round" aria-hidden="true"><path d="M12 19V5m-6 6 6-6 6 6"/></svg>
              </button>
              <button v-else type="button" class="tutor-send tutor-stop" :aria-label="phase === 'image' ? '取消读取图片' : '停止生成'" data-tutor-stop @click="stop"><span aria-hidden="true"></span></button>
            </div>
          </div>
          <input ref="fileInput" type="file" accept="image/jpeg,image/png,image/webp" multiple :disabled="busy || execution?.status === 'running'" hidden data-tutor-file @change="imageChanged">
        </form>

      <div v-if="confirmingExit" class="tutor-confirm" @click.self="confirmingExit = false">
        <div class="tutor-confirm-card" role="alertdialog" aria-modal="true" aria-labelledby="tutor-confirm-title">
          <h2 class="dialog-title" id="tutor-confirm-title">离开答疑？</h2>
          <p>{{ studentId ? '已提交的题目可从对话历史查看。正在生成的回答会继续，未发送的草稿将清除。' : '未保存的对话和草稿将清除。' }}</p>
          <div>
            <button ref="stayButton" type="button" class="tutor-confirm-stay" data-tutor-stay @click="confirmingExit = false">继续辅导</button>
            <button type="button" class="tutor-confirm-leave" data-tutor-leave @click="leave">离开</button>
          </div>
        </div>
      </div>
      <p class="tutor-sr" aria-live="polite">{{ announcement }}</p>
    </section>
  </Teleport>
  <RecordDetail v-if="sourceVisible" drawer-class="tutor-source-drawer" :visible="sourceVisible" :record="sourceRecord" :detail-data="sourceRecord" :loading="sourceLoading" :show-delete="false" @close="closeMistakeSource" @open-preview="(_, index) => viewSourceImages(sourceRecord?.fullscreenUrls || [], index, sourceRecord?.originalUrls)" />
  <ImagePreview v-model:visible="viewingImage" :image-urls="viewedImages" :original-urls="viewedOriginals" :initial-index="viewedImageIndex" />
</template>

<script setup lang="ts">
import CloseButton from '@shared/components/common/CloseButton.vue'
import { computed, defineAsyncComponent, defineComponent, h, nextTick, onMounted, onUnmounted, ref, toRef, watch } from 'vue'
import type { useAiTutor } from '../composables/useAiTutor'
import { useTutorQuestions } from '../composables/useTutorQuestions'
import { clockLabel, exactLabel, momentLabel } from '@shared/utils/dateTime'
import { useAuth } from '../composables/useAuth'
import { useModalManager } from '@/composables/useModalManager'
import { DESKTOP_QUERY, useMediaQuery } from '@shared/composables/useMediaQuery'
import ImagePreview from '@shared/components/data/ImagePreview.vue'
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

const props = defineProps<{ tutor: ReturnType<typeof useAiTutor>; sessionKey: string | null; studentId?: string | null }>()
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
const { phase, elapsedSeconds, busy, draft, messages, previews, error, memoryNotice, announcement, available, canSend, canRetry, historyProblem,
  status, reset, restorePending, reconnect, forgetPending, stop, send, retry, selectImages, previewFailed, removeImage, conversations, conversationId, execution, refreshHistory, loadConversation, refreshExecution, deleteConversation, canDeleteConversation, historyAction, historyError } = props.tutor
const { visible: sourceVisible, loading: sourceLoading, error: sourceError, record: sourceRecord, open: openMistakeSource, close: closeMistakeSource }
  = useTutorMistakeSource(toRef(props, 'sessionKey'), computed(() => props.studentId || null), apiFetch)
const { notice: questionNotice, loadingImage: questionImageLoading, openImages: openQuestionImages } = useTutorQuestions(
  toRef(props, 'sessionKey'), computed(() => props.studentId || null), conversationId, busy, apiFetch)
async function viewQuestionImages(ids: string[]) { const images = await openQuestionImages(ids); if (images.length) viewSourceImages(images, 0) }
const network = (navigator as Navigator & { connection?: EventTarget }).connection
let wakeTimer: ReturnType<typeof setTimeout> | undefined
function wakeViewer() {
  clearTimeout(wakeTimer)
  if (document.visibilityState === 'visible' && navigator.onLine)
    wakeTimer = setTimeout(() => { void reconnect() }, 100)
}
function pageShown(event: PageTransitionEvent) { if (event.persisted) wakeViewer() }
onMounted(() => {
  void restorePending(undefined, true)
  document.addEventListener('visibilitychange', wakeViewer)
  window.addEventListener('pageshow', pageShown)
  window.addEventListener('online', wakeViewer)
  network?.addEventListener('change', wakeViewer)
})
onUnmounted(() => {
  clearTimeout(wakeTimer)
  document.removeEventListener('visibilitychange', wakeViewer)
  window.removeEventListener('pageshow', pageShown)
  window.removeEventListener('online', wakeViewer)
  network?.removeEventListener('change', wakeViewer)
})
const showHistory = ref(false), historyPanel = ref<HTMLElement | null>(null)
// Day buckets in the browser's local calendar; each row's tooltip keeps the exact moment.
/** Under 今天 and 昨天 the heading already names the day, so the row shows the time alone. */
const historyTime = (group: string, value: string) => group === '今天' || group === '昨天' ? clockLabel(value) : momentLabel(value)
const historyGroups = computed(() => {
  const now = new Date(), today = new Date(now.getFullYear(), now.getMonth(), now.getDate()).getTime(), day = 86_400_000
  const groups: { label: string; items: typeof conversations.value }[] = []
  for (const item of conversations.value) {
    const time = new Date(item.updatedAt).getTime()
    const label = !Number.isFinite(time) ? '更早' : time >= today ? '今天' : time >= today - day ? '昨天' : time >= today - 6 * day ? '近 7 天' : '更早'
    const last = groups[groups.length - 1]
    if (last?.label === label) last.items.push(item)
    else groups.push({ label, items: [item] })
  }
  return groups
})
// On desktop the history opens as a floating panel; a press elsewhere folds it away.
function closeHistoryOutside(event: PointerEvent) {
  if (!showHistory.value || !desktop.value || !(event.target instanceof Element)) return
  if (historyPanel.value?.contains(event.target) || event.target.closest('.tutor-history-toggle')) return
  showHistory.value = false
}
async function removeFromHistory(id: string) {
  const wasCurrent = id === conversationId.value
  if (await deleteConversation(id) && wasCurrent && !conversationId.value) showHistory.value = false
}
async function toggleHistory() {
  showHistory.value = !showHistory.value
  if (showHistory.value) await refreshHistory()
}
async function openConversation(id: string) { await loadConversation(id); if (!error.value) showHistory.value = false }
watch(() => props.sessionKey, () => { showHistory.value = false })
const root = ref<HTMLElement | null>(null), thread = ref<HTMLElement | null>(null), stayButton = ref<HTMLButtonElement | null>(null)
const input = ref<HTMLTextAreaElement | null>(null), fileInput = ref<HTMLInputElement | null>(null)
const dragOver = ref(false), confirmingExit = ref(false), awayFromLatest = ref(false)
const viewedOriginals = ref<string[]>([])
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
  closeMistakeSource(); forgetPending(); reset(); dragOver.value = false; awayFromLatest.value = false
  nextTick(() => { fitInput(); input.value?.focus({ preventScroll: true }) })
}
function requestExit() {
  if (messages.value.length || busy.value || previews.value.length || draft.value.trim()) {
    confirmingExit.value = true
    nextTick(() => stayButton.value?.focus())
  } else emit('exit')
}
function leave() { confirmingExit.value = false; emit('exit') }
function imageChanged(event: Event) {
  const control = event.target as HTMLInputElement
  const files = Array.from(control.files || []); control.value = ''; selectImages(files)
}
function imageFailed(event: Event) {
  const image = event.currentTarget
  if (image instanceof HTMLImageElement) previewFailed(image.getAttribute('src') || '')
}
function viewSourceImages(images: string[], index: number, originals: string[] = []) { viewedOriginals.value = originals; viewedImageIndex.value = index; viewedImages.value = images; viewingImage.value = true }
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
  // An open history list folds before Escape can ask to leave.
  if (showHistory.value && !confirmingExit.value) { event.preventDefault(); showHistory.value = false; return }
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
  document.addEventListener('pointerdown', closeHistoryOutside)
  window.addEventListener('resize', syncViewport)
  window.visualViewport?.addEventListener('resize', syncViewport)
  window.visualViewport?.addEventListener('scroll', syncViewport)
  nextTick(() => {
    if (thread.value) thread.value.scrollTop = thread.value.scrollHeight
    root.value?.focus({ preventScroll: true })
  })
})
onUnmounted(() => {
  lockScroll(false)
  window.removeEventListener('keydown', sourceKeydown, true)
  window.removeEventListener('keydown', onKeydown)
  document.removeEventListener('pointerdown', closeHistoryOutside)
  window.removeEventListener('resize', syncViewport)
  window.visualViewport?.removeEventListener('resize', syncViewport)
  window.visualViewport?.removeEventListener('scroll', syncViewport)
})
</script>

<style scoped>
:global(.drawer-overlay:has(> .tutor-source-drawer)) { z-index: 70; }
.ai-tutor {
  --tutor-tint: var(--tint-brand);
  --tutor-tint-strong: var(--tint-brand-strong);
  --tutor-ring: color-mix(in srgb, var(--color-brand) 14%, transparent);
  --tutor-mark-end: #24503f;
  position: fixed; inset: 0; z-index: 60; display: flex; flex-direction: column; height: 100vh; height: 100dvh; padding-top: env(safe-area-inset-top);
  background: var(--color-surface); color: var(--color-text-primary); overscroll-behavior: contain; outline: none; animation: tutor-in .26s var(--ease-out-quart);
}
.tutor-column { width: 100%; max-width: 760px; margin: 0 auto; padding-inline: 16px; }

/* Toolbar */
.tutor-bar { flex: none; display: grid; grid-template-columns: 44px minmax(0, 1fr) auto; align-items: center; gap: 0 4px; width: 100%; max-width: 760px; margin: 0 auto; padding: 4px 16px 6px; }
.tutor-bar .tutor-icon { grid-area: 1 / 3; }
.tutor-bar .tutor-history-toggle { grid-area: 2 / 1 / 3 / -1; }
.tutor-icon { display: inline-flex; align-items: center; justify-content: center; gap: 6px; flex: none; min-width: 44px; height: 44px; padding: 0; border: 0; border-radius: var(--radius-full); background: transparent; color: var(--color-text-secondary); font: inherit; font-size: 13px; cursor: pointer; transition: background-color .18s ease, color .18s ease, border-color .18s ease, box-shadow .18s ease; }
.tutor-icon:hover { background: var(--color-surface-subtle); color: var(--color-text-primary); }
.tutor-new-label { display: none; }
.tutor-history-toggle { width: 100%; min-height: 42px; display: flex; align-items: center; gap: 8px; padding: 0 14px; border: 1px solid var(--color-border-subtle); border-radius: var(--radius-md); background: var(--color-surface-elevated); color: var(--color-text-secondary); font: inherit; font-size: 13px; cursor: pointer; transition: background-color .18s ease, border-color .18s ease, color .18s ease; }
.tutor-history-toggle strong { font-weight: 600; color: var(--color-text-primary); }
.tutor-history-toggle:hover:not(:disabled) { border-color: var(--color-border-hover); color: var(--color-text-primary); }
.tutor-history-toggle[aria-expanded="true"] { border-color: var(--tutor-tint-strong); background: var(--tutor-tint); color: var(--color-brand); }
.tutor-history-chevron { margin-left: auto; color: var(--color-text-tertiary); transition: transform .22s var(--ease-out-quart); }
.tutor-history-toggle[aria-expanded="true"] .tutor-history-chevron { transform: rotate(180deg); color: var(--color-brand); }

/* History */
.tutor-stage { position: relative; display: flex; flex: 1; min-height: 0; flex-direction: column; }
.tutor-history { flex: none; width: calc(100% - 32px); max-width: 728px; max-height: 48%; overflow: auto; overscroll-behavior-y: contain; margin: 0 auto 8px; padding: 6px; border: 1px solid var(--color-border-subtle); border-radius: var(--radius-lg); background: var(--color-surface-elevated); box-shadow: var(--shadow-hover); font-size: 13px; scrollbar-width: thin; animation: tutor-pop .2s var(--ease-out-quart); }
.tutor-history-group { margin: 12px 10px 4px; color: var(--color-text-tertiary); font-size: 11.5px; font-weight: 600; letter-spacing: .08em; }
.tutor-history-group:first-of-type { margin-top: 4px; }
.tutor-history-note { display: flex; align-items: center; gap: 8px; padding: 14px 10px; color: var(--color-text-tertiary); }
.tutor-history-row { position: relative; display: grid; grid-template-columns: minmax(0, 1fr) auto; align-items: center; gap: 0 2px; border-radius: var(--radius-md); transition: background-color .16s ease; }
.tutor-history-row:hover, .tutor-history-row:focus-within { background: var(--color-surface-subtle); }
.tutor-history-row.is-current { background: var(--tutor-tint); }
.tutor-history-row.is-current::before { content: ''; position: absolute; left: 0; top: 10px; bottom: 10px; width: 3px; border-radius: 3px; background: var(--color-brand); }
.tutor-history-item { display: flex; align-items: center; justify-content: space-between; gap: 16px; width: 100%; min-height: 46px; padding: 8px 6px 8px 12px; border: 0; border-radius: var(--radius-md); background: transparent; color: var(--color-text-primary); text-align: left; font: inherit; cursor: pointer; }
.tutor-history-item span { min-width: 0; overflow: hidden; text-overflow: ellipsis; white-space: nowrap; font-size: 14px; }
.tutor-history-item time { flex: none; color: var(--color-text-tertiary); font-size: 12px; font-variant-numeric: tabular-nums; }
.tutor-history-item[aria-current="true"] span { font-weight: 600; color: var(--color-brand); }
.tutor-history-action { min-height: 36px; min-width: 44px; margin-right: 4px; padding: 0 10px; border: 0; border-radius: var(--radius-sm); background: transparent; color: var(--color-text-tertiary); font: inherit; font-size: 12px; cursor: pointer; transition: opacity .16s ease, background-color .16s ease, color .16s ease; }
.tutor-history-action:hover:not(:disabled) { background: var(--color-accent-red-bg); color: var(--color-accent-red); }
/* With a mouse, 删除 takes the timestamp's place on the hovered or focused row. */
@media (hover: hover) and (pointer: fine) {
  .tutor-history-row { grid-template-columns: minmax(0, 1fr); }
  .tutor-history-item { padding-right: 12px; }
  .tutor-history-item time { transition: opacity .16s ease; }
  .tutor-history-action { position: absolute; top: 50%; right: 6px; margin: 0; transform: translateY(-50%); }
  .tutor-history-row:not(:hover, :focus-within) .tutor-history-action { opacity: 0; }
  .tutor-history-row:is(:hover, :focus-within) time { opacity: 0; }
}
@media (max-width: 540px) {
  .tutor-history-item { flex-direction: column; align-items: flex-start; gap: 2px; }
}
/* Stacked rows keep the title clear of the hover-revealed 删除. */
@media (hover: hover) and (pointer: fine) and (max-width: 540px) {
  .tutor-history-item { padding-right: 60px; }
}

/* Conversation */
.tutor-thread { flex: 1; min-height: 0; overflow-y: auto; overscroll-behavior: contain; scrollbar-width: thin; outline: none;
  -webkit-mask-image: linear-gradient(to bottom, transparent 0, #000 18px, #000 calc(100% - 22px), transparent 100%);
  mask-image: linear-gradient(to bottom, transparent 0, #000 18px, #000 calc(100% - 22px), transparent 100%); }
.tutor-thread .tutor-column { display: flex; flex-direction: column; min-height: 100%; padding-block: 18px 28px; }
.tutor-intro { display: flex; flex-direction: column; align-items: center; gap: 18px; margin: auto 0; padding-bottom: 6vh; text-align: center; animation: tutor-rise .5s var(--ease-out-expo) both; }
.tutor-intro h2 { font-family: var(--font-display); font-size: clamp(26px, 3vw, 34px); font-weight: 500; letter-spacing: .05em; line-height: 1.4; }
.tutor-mark { position: relative; display: grid; place-items: center; width: 60px; height: 60px; border-radius: 20px; background: linear-gradient(150deg, var(--color-brand-light), var(--color-brand) 62%, var(--tutor-mark-end)); color: var(--paper-high); box-shadow: 0 18px 34px -18px color-mix(in srgb, var(--color-brand) 70%, transparent), inset 0 1px 0 rgba(255, 255, 255, .18); }
.tutor-mark::before { content: ''; position: absolute; inset: -14px; z-index: -1; border-radius: 30px; background: radial-gradient(closest-side, color-mix(in srgb, var(--color-brand) 16%, transparent), transparent); }
.tutor-message { display: flex; flex-direction: column; margin-bottom: 30px; font-size: 15px; line-height: 1.9; }
/* A follow-up re-renders the saved turns; only the newest question and reply animate in, so the thread does not flash. */
.tutor-message:nth-last-of-type(-n + 2) { animation: tutor-message-in .26s var(--ease-out-quart); }
.tutor-message p { white-space: pre-wrap; overflow-wrap: anywhere; }
.tutor-message--user { align-items: flex-end; align-self: flex-end; max-width: min(86%, 640px); }
.tutor-message--user p { padding: 10px 18px; border: 1px solid var(--tutor-tint-strong); border-radius: 20px 20px 6px 20px; background: var(--tutor-tint); color: var(--color-text-primary); line-height: 1.75; }
.tutor-message--assistant { min-width: 0; padding-inline: 2px; }
.tutor-message--assistant + .tutor-message--user { margin-top: 6px; }
.tutor-message-image { display: block; max-width: min(100%, 280px); margin-bottom: 8px; padding: 0; border: 1px solid var(--color-border); border-radius: 16px; background: var(--color-surface-elevated); box-shadow: var(--shadow-rest); overflow: hidden; cursor: zoom-in; transition: box-shadow .2s ease, transform .2s var(--ease-out-quart); }
.tutor-message-image:hover { box-shadow: var(--shadow-hover); transform: translateY(-1px); }
.tutor-message-image img { display: block; max-width: 100%; max-height: 220px; object-fit: contain; }
.tutor-message small { display: inline-flex; align-self: flex-start; margin-top: 10px; padding: 2px 10px; border-radius: var(--radius-full); background: var(--color-accent-yellow-bg); color: var(--color-accent-yellow); font-size: 12px; }

/* Thinking summary and waiting row */
.tutor-reasoning { max-width: 100%; margin-bottom: 14px; color: var(--color-text-secondary); font-size: 13px; line-height: 1.65; }
.tutor-reasoning summary { display: flex; align-items: center; gap: 8px; width: fit-content; max-width: 100%; min-height: 36px; padding: 4px 12px 4px 10px; border: 1px solid var(--color-border-subtle); border-radius: var(--radius-full); background: var(--color-surface-elevated); cursor: pointer; list-style: none; transition: border-color .18s ease, background-color .18s ease; }
.tutor-reasoning summary::-webkit-details-marker { display: none; }
.tutor-reasoning summary:hover { border-color: var(--color-border-hover); }
.tutor-reasoning summary:has(.tutor-elapsed) { border-color: var(--tutor-tint-strong); background: var(--tutor-tint); }
.tutor-reasoning summary strong, .tutor-reasoning summary svg { flex: none; }
.tutor-reasoning summary strong { font-weight: 600; color: var(--color-text-primary); }
.tutor-reasoning summary strong.is-live { background: linear-gradient(90deg, var(--color-brand) 0%, var(--color-brand-lighter) 45%, var(--color-brand) 90%) 0 0 / 220% 100%; -webkit-background-clip: text; background-clip: text; color: transparent; animation: tutor-shimmer 1.8s linear infinite; }
.tutor-reasoning-icon { color: var(--color-brand); }
.tutor-reasoning-chevron { color: var(--color-text-tertiary); transition: transform .22s var(--ease-out-quart); }
.tutor-reasoning-excerpt { display: flex; justify-content: flex-end; min-width: 0; overflow: hidden; white-space: nowrap; color: var(--color-text-tertiary); -webkit-mask-image: linear-gradient(to right, transparent, #000 24px); mask-image: linear-gradient(to right, transparent, #000 24px); }
.tutor-reasoning-excerpt > span { flex: none; }
.tutor-reasoning[open] .tutor-reasoning-excerpt { display: none; }
.tutor-reasoning[open] .tutor-reasoning-chevron { transform: rotate(180deg); }
.tutor-reasoning p { max-height: min(6.6em, 20vh); overflow-y: auto; margin: 8px 0 4px 14px; padding: 2px 0 2px 16px; border-left: 2px solid var(--tutor-tint-strong); scrollbar-width: thin; }
.tutor-waiting { color: var(--color-text-secondary); font-size: 13px; }
.tutor-waiting-line { display: inline-flex; flex-wrap: wrap; align-items: center; gap: 0 10px; min-height: 36px; padding: 3px 14px 3px 12px; border: 1px solid var(--color-border-subtle); border-radius: var(--radius-full); background: var(--color-surface-elevated); }
.tutor-elapsed { color: var(--color-text-tertiary); font-variant-numeric: tabular-nums; white-space: nowrap; }
.tutor-typing { display: inline-flex; align-items: center; gap: 4px; height: 28px; }
.tutor-typing i { width: 6px; height: 6px; border-radius: 50%; background: var(--color-brand); animation: tutor-dot 1.2s ease-in-out infinite; }
.tutor-typing i:nth-child(2) { animation-delay: .15s; }
.tutor-typing i:nth-child(3) { animation-delay: .3s; }

/* Inline feedback */
.tutor-feedback { display: flex; flex-wrap: wrap; align-items: center; gap: 8px 10px; margin-top: -12px; }
.tutor-feedback > p:not(.tutor-error) { flex-basis: 100%; color: var(--color-text-secondary); font-size: 13px; }
.tutor-questions { display: flex; flex-wrap: wrap; gap: 6px; margin-top: 8px; }
.tutor-error { flex-basis: 100%; padding: 10px 14px; border: 1px solid var(--color-accent-red-border); border-radius: var(--radius-md); background: var(--color-accent-red-bg); color: var(--color-accent-red); font-size: 13px; line-height: 1.7; overflow-wrap: anywhere; }
.tutor-retry { display: inline-flex; align-items: center; gap: 6px; min-height: 38px; padding: 0 16px; border: 1px solid var(--color-border-hover); border-radius: var(--radius-full); background: var(--color-surface-elevated); color: var(--color-text-primary); font: inherit; font-size: 13px; cursor: pointer; transition: background-color .18s ease, border-color .18s ease; }
.tutor-retry:hover:not(:disabled) { border-color: var(--color-brand-lighter); background: var(--tutor-tint); }
.tutor-jump { position: absolute; left: 50%; bottom: 12px; z-index: 1; display: grid; place-items: center; width: 40px; height: 40px; margin-left: -20px; border: 1px solid var(--color-border); border-radius: 50%; background: var(--color-surface-elevated); color: var(--color-text-secondary); box-shadow: var(--shadow-hover); cursor: pointer; animation: tutor-pop .2s var(--ease-out-quart); transition: color .16s ease, transform .2s var(--ease-out-quart); }
.tutor-jump:hover { color: var(--color-brand); transform: translateY(1px); }

/* Composer */
.tutor-composer { flex: none; padding: 4px 0 calc(10px + env(safe-area-inset-bottom)); background: var(--color-surface); }
.tutor-field { display: flex; align-items: flex-end; gap: 4px; padding: 6px; border: 1px solid var(--color-border-hover); border-radius: 26px; background: var(--color-surface-elevated); box-shadow: 0 1px 2px rgba(32, 43, 38, .04), 0 12px 32px -22px rgba(32, 43, 38, .38); transition: border-color .2s ease, box-shadow .2s ease, background-color .2s ease; }
.tutor-field:focus-within { border-color: var(--color-brand-lighter); box-shadow: 0 0 0 4px var(--tutor-ring), 0 14px 34px -22px rgba(32, 43, 38, .42); }
.is-over .tutor-field { border-color: var(--color-brand); border-style: dashed; background: var(--tutor-tint); }
.tutor-field textarea { flex: 1; min-width: 0; height: 44px; max-height: 140px; padding: 10px 4px; border: 0; background: transparent; color: var(--color-text-primary); font: inherit; font-size: 16px; line-height: 24px; resize: none; }
.tutor-field textarea:focus { outline: none; }
.tutor-field textarea::placeholder { color: var(--color-text-muted); font-size: 15px; }
.tutor-attach { display: grid; place-items: center; flex: none; width: 44px; height: 44px; border: 0; border-radius: 50%; background: transparent; color: var(--color-text-secondary); cursor: pointer; transition: background-color .16s ease, color .16s ease; }
.tutor-attach:hover:not(:disabled) { background: var(--tutor-tint); color: var(--color-brand); }
.tutor-send { display: grid; place-items: center; flex: none; width: 44px; height: 44px; border: 0; border-radius: 50%; background: var(--color-brand); color: var(--paper-high); box-shadow: 0 8px 18px -10px color-mix(in srgb, var(--color-brand) 90%, transparent); cursor: pointer; transition: background-color .18s ease, transform .18s var(--ease-out-quart), box-shadow .18s ease; }
.tutor-send:hover:not(:disabled) { background: var(--color-brand-light); transform: translateY(-1px); }
.tutor-send:active:not(:disabled) { transform: scale(.94); }
.tutor-send:disabled { background: var(--color-surface-subtle); color: var(--color-text-muted); box-shadow: none; cursor: default; }
.tutor-stop { background: var(--ink); box-shadow: 0 0 0 4px var(--tutor-ring); }
.tutor-stop:hover { background: var(--ink-soft); }
.tutor-stop span { width: 12px; height: 12px; border-radius: 3px; background: currentColor; }
.tutor-previews { display: flex; gap: 8px; overflow-x: auto; max-height: 64px; margin-bottom: 8px; }
.tutor-preview { display: flex; flex: none; align-items: center; gap: 8px; width: fit-content; max-width: 100%; padding: 4px; border: 1px solid var(--color-border-subtle); border-radius: 14px; background: var(--color-surface-elevated); font-size: 12px; animation: tutor-pop .2s var(--ease-out-quart); }
.tutor-preview img { flex: none; width: 44px; height: 44px; object-fit: cover; border-radius: 10px; }
.tutor-preview > span { min-width: 0; max-width: 200px; overflow: hidden; color: var(--color-text-secondary); text-overflow: ellipsis; white-space: nowrap; }
.tutor-remove { display: grid; place-items: center; flex: none; width: 36px; height: 36px; border: 0; border-radius: 50%; background: transparent; color: var(--color-text-tertiary); cursor: pointer; }
.tutor-remove:hover { background: var(--color-surface-subtle); color: var(--color-text-primary); }

/* No student */
.tutor-no-student { display: flex; flex: 1; flex-direction: column; align-items: center; justify-content: center; gap: 12px; padding: 16px; text-align: center; }
.tutor-no-student h2 { margin-top: 8px; font-family: var(--font-display); font-size: 24px; font-weight: 500; }
.tutor-no-student p { color: var(--color-text-tertiary); font-size: 14px; }
.tutor-button { min-height: 44px; margin-top: 6px; padding: 9px 22px; border: 0; border-radius: var(--radius-full); background: var(--color-brand); color: var(--paper-high); font: inherit; cursor: pointer; box-shadow: 0 8px 18px -10px color-mix(in srgb, var(--color-brand) 90%, transparent); transition: background-color .18s ease; }
.tutor-button:hover { background: var(--color-brand-light); }

/* Leave confirmation */
.tutor-confirm { position: absolute; inset: 0; z-index: 2; display: flex; align-items: flex-end; justify-content: center; padding: 16px 16px calc(16px + env(safe-area-inset-bottom)); background: var(--color-overlay); animation: tutor-fade .2s ease; }
.tutor-confirm-card { width: 100%; max-width: 360px; padding: 24px 20px 16px; border-radius: var(--radius-xl); background: var(--color-surface-elevated); box-shadow: var(--shadow-elevated); text-align: center; animation: tutor-in .22s var(--ease-out-quart); }
.tutor-confirm-card p { margin-top: 8px; color: var(--color-text-secondary); font-size: 13px; line-height: 1.7; }
.tutor-confirm-card div { display: flex; gap: 8px; margin-top: 20px; }
.tutor-confirm-card button { flex: 1; min-height: 44px; border-radius: var(--radius-md); font: inherit; font-size: 14px; cursor: pointer; }
.tutor-confirm-stay { border: 1px solid var(--color-border-hover); background: transparent; color: var(--color-text-primary); }
.tutor-confirm-leave { border: 0; background: var(--color-brand); color: var(--paper-high); }

.tutor-spinner { width: 14px; height: 14px; border: 2px solid var(--color-border); border-top-color: var(--color-brand); border-radius: 50%; animation: tutor-spin .8s linear infinite; }
.tutor-sr { position: absolute; width: 1px; height: 1px; overflow: hidden; clip-path: inset(50%); white-space: nowrap; }
button:disabled { cursor: default; }
.tutor-attach:disabled, .tutor-remove:disabled, .tutor-history-action:disabled { opacity: .45; }
.ai-tutor :focus-visible { outline: 2px solid var(--color-brand); outline-offset: 2px; }
.is-short .tutor-intro { gap: 10px; padding-bottom: 0; }
.is-short .tutor-intro h2 { font-size: 22px; }
.is-short .tutor-mark { width: 44px; height: 44px; border-radius: 15px; }
.is-short .tutor-mark svg { width: 22px; height: 22px; }
.is-short .tutor-bar { padding-block: 2px 4px; }
@media (min-width: 1024px) {
  .tutor-confirm { align-items: center; }
  .tutor-message { font-size: 16px; }
}

/* Desktop: fill the portal content area beside the navigation rail instead of covering the screen. */
.ai-tutor.is-inline { position: relative; inset: auto; z-index: auto; height: 100%; min-height: 420px; padding-top: 0; background: transparent; animation: none; }
.ai-tutor.is-inline .tutor-bar, .ai-tutor.is-inline .tutor-column { max-width: 1080px; padding-inline: 0; }
.ai-tutor.is-inline .tutor-bar { grid-template-columns: minmax(0, 1fr) auto; min-height: 52px; padding-block: 2px; }
.ai-tutor.is-inline .tutor-history-toggle { grid-area: 1 / 1; width: fit-content; min-height: 38px; padding-inline: 14px 12px; border-radius: var(--radius-full); }
.ai-tutor.is-inline .tutor-history-chevron { margin-left: 2px; }
.ai-tutor.is-inline .tutor-icon { grid-area: 1 / 2; }
.ai-tutor.is-inline .tutor-new { min-height: 38px; height: 38px; padding: 0 16px 0 12px; border: 1px solid var(--color-border-subtle); background: var(--color-surface-elevated); color: var(--color-text-primary); }
.ai-tutor.is-inline .tutor-new:hover { border-color: var(--color-brand-lighter); background: var(--tutor-tint); color: var(--color-brand); }
.ai-tutor.is-inline .tutor-new-label { display: inline; font-weight: 500; }
.ai-tutor.is-inline .tutor-history { position: absolute; top: 0; left: 0; z-index: 3; width: min(440px, 100%); max-width: none; max-height: min(520px, 64vh); margin: 0; padding: 8px; border: 1px solid var(--color-border); border-radius: var(--radius-lg); background: var(--color-surface-elevated); box-shadow: var(--shadow-elevated), 0 2px 6px rgba(32, 43, 38, .05); }
.ai-tutor.is-inline .tutor-history-item { flex-direction: row; }
.ai-tutor.is-inline .tutor-composer { padding-bottom: 0; background: transparent; }
/* Before the first question the composer sits under the welcome; it docks at the bottom once a conversation starts. */
.ai-tutor.is-inline.is-empty .tutor-stage { flex: 1.05 1 0; }
.ai-tutor.is-inline.is-empty .tutor-thread { -webkit-mask-image: none; mask-image: none; }
.ai-tutor.is-inline.is-empty .tutor-thread .tutor-column { justify-content: flex-end; padding-bottom: 30px; }
.ai-tutor.is-inline.is-empty .tutor-intro { margin: 0; padding-bottom: 0; }
.ai-tutor.is-inline.is-empty::after { content: ''; flex: 1 1 0; min-height: 16px; }
.ai-tutor.is-inline.is-empty .tutor-composer { animation: tutor-rise .5s .06s var(--ease-out-expo) both; }

@keyframes tutor-in { from { opacity: 0; transform: translateY(14px); } to { opacity: 1; transform: none; } }
@keyframes tutor-rise { from { opacity: 0; transform: translateY(10px); } to { opacity: 1; transform: none; } }
@keyframes tutor-pop { from { opacity: 0; transform: translateY(-4px) scale(.985); } to { opacity: 1; transform: none; } }
@keyframes tutor-fade { from { opacity: 0; } to { opacity: 1; } }
@keyframes tutor-message-in { from { opacity: 0; transform: translateY(8px); } to { opacity: 1; transform: none; } }
@keyframes tutor-dot { 0%, 80%, 100% { opacity: .25; transform: translateY(0); } 40% { opacity: 1; transform: translateY(-3px); } }
@keyframes tutor-shimmer { to { background-position: -220% 0; } }
@keyframes tutor-spin { to { transform: rotate(360deg); } }
@media (prefers-reduced-motion: reduce) {
  .ai-tutor, .tutor-message:nth-last-of-type(-n + 2), .tutor-confirm, .tutor-confirm-card, .tutor-intro, .tutor-history, .tutor-jump, .tutor-preview, .ai-tutor.is-inline.is-empty .tutor-composer { animation: none; }
  .tutor-typing i { animation: none; opacity: .6; }
  .tutor-reasoning summary strong.is-live { animation: none; background: none; color: var(--color-brand); }
  .tutor-spinner { animation-duration: 2.4s; }
}
/* 日知 and 明窗: the mark ends on the role's deep colour instead of paper's dark green. */
:root:is([data-skin="rizhi"], [data-skin="mingchuang"]) .ai-tutor { --tutor-mark-end: var(--color-brand-deep); }
</style>
