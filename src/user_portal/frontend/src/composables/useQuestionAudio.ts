import { ref, watch, onUnmounted, type Ref } from 'vue'
import type { VocabularyAudio } from '../types/vocabularyLearning'

/** Daily and practice questions use the same learner-scoped recording and autoplay rules. */
export function useQuestionAudio(
  studentId: Readonly<Ref<string>>,
  question: Readonly<Ref<{ id: string } | null>>,
  questionVisible: Readonly<Ref<boolean>>,
  showsTargetWord: Readonly<Ref<boolean>>,
  scored: Readonly<Ref<boolean>>,
  readAudio: (path: string, controller: AbortController) => Promise<VocabularyAudio>,
) {
  const audioLoading = ref<VocabularyAudio['locale'] | null>(null)
  const audioMessage = ref('')
  let audioGeneration = 0
  let audioRequest: AbortController | null = null
  let player: HTMLAudioElement | null = null
  let audioTimer: ReturnType<typeof setTimeout> | null = null
  let audioFeedbackGeneration = 0
  let manualAudioRequest: AbortController | null = null
  let manualAudioPlayed = false, automaticAudioAttempted = false, promptAudioRefused = false
  function clearAudio(clearFeedback = true) {
    audioGeneration++
    audioRequest?.abort(); audioRequest = null; manualAudioRequest = null
    if (player) { player.onerror = null; player.pause(); player.removeAttribute('src'); player.load(); player = null }
    audioLoading.value = null
    if (clearFeedback) {
      audioFeedbackGeneration++
      if (audioTimer !== null) clearTimeout(audioTimer)
      audioTimer = null; audioMessage.value = ''
    }
  }
  function automaticAudio() {
    const issued = question.value
    if (!issued || !questionVisible.value || manualAudioPlayed || manualAudioRequest) return
    // English prompts are read once shown; other directions wait for the score so audio cannot give the answer away.
    if (!scored.value && (!showsTargetWord.value || automaticAudioAttempted)) return
    // A prompt attempt the browser refused gets one retry at the score.
    if (scored.value && automaticAudioAttempted && !promptAudioRefused) return
    // Consume before any asynchronous work, including missing audio or browser refusal.
    automaticAudioAttempted = true; promptAudioRefused = false
    void initiateAudio('en-US', true)
  }
  async function playAudio(locale: VocabularyAudio['locale']) { await initiateAudio(locale, false) }
  async function initiateAudio(locale: VocabularyAudio['locale'], automatic: boolean) {
    const issued = question.value
    if (!issued || !questionVisible.value || !studentId.value
      || !showsTargetWord.value && !scored.value) return
    // A silent attempt must preserve an earlier manual announcement and its deadline.
    clearAudio(!automatic)
    const epoch = audioGeneration, id = studentId.value, questionId = issued.id, promptAttempt = automatic && !scored.value
    const controller = new AbortController()
    audioRequest = controller; audioLoading.value = locale
    if (!automatic) manualAudioRequest = controller
    const sameScope = () => studentId.value === id && question.value === issued && questionVisible.value
    const valid = () => sameScope() && epoch === audioGeneration && !controller.signal.aborted
    const message = (text: string) => {
      if (automatic || !valid()) return
      audioMessage.value = text
      if (audioTimer !== null) clearTimeout(audioTimer)
      const feedback = audioFeedbackGeneration
      audioTimer = setTimeout(() => {
        if (feedback !== audioFeedbackGeneration) return
        if (sameScope()) audioMessage.value = ''
        audioTimer = null
      }, 3000)
    }
    try {
      const data = await readAudio(`questions/${encodeURIComponent(questionId)}/audio?studentId=${encodeURIComponent(id)}&locale=${locale}`, controller)
      if (!valid()) return
      if (data.status === 'missing') { message('暂无发音'); return }
      if (data.locale !== locale || !['ready', 'stale'].includes(data.status) || typeof data.url !== 'string'
        || !/^https?:\/\//i.test(data.url) || typeof data.expiresAt !== 'string' || !Number.isFinite(Date.parse(data.expiresAt))) throw new Error('Invalid audio response')
      const audio = new Audio(data.url)
      player = audio
      audio.onerror = () => message('发音暂不可用')
      try { await audio.play() } catch (failure) {
        // Only the autoplay policy refusal is retried; source and decoding failures would fail again.
        if (promptAttempt && valid() && (failure as Error | null)?.name === 'NotAllowedError') promptAudioRefused = true
        throw failure
      }
      if (!automatic && valid()) manualAudioPlayed = true
    } catch { message('发音暂不可用') }
    finally {
      if (valid()) {
        audioLoading.value = null; audioRequest = null
        if (manualAudioRequest === controller) { manualAudioRequest = null; automaticAudio() }
        // A refusal that settles after the score takes its retry now.
        else if (promptAudioRefused && scored.value) automaticAudio()
      }
    }
  }
  watch([question, studentId], () => {
    clearAudio()
    manualAudioPlayed = false
    automaticAudioAttempted = false
    promptAudioRefused = false
  }, { flush: 'sync' })
  watch(questionVisible, visible => { if (!visible) clearAudio() }, { flush: 'sync' })
  onUnmounted(clearAudio)
  return { audioLoading, audioMessage, playAudio, automaticAudio, clearAudio }
}
