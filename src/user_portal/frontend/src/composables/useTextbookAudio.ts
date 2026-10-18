import { computed, onUnmounted, ref, watch } from 'vue'
import { useAuth } from './useAuth'
import type { VocabularyBook, VocabularyUnit } from '../types/vocabulary'
import type { TextbookPlayback, TextbookTrack, TextbookTrackPage } from '../types/textbookAudio'

class AudioRequestError extends Error {
  constructor(public status: number) { super('Textbook audio request failed') }
}

export function useTextbookAudio() {
  const { isLoggedIn, selectedStudent, apiFetch } = useAuth()
  const studentId = computed(() => isLoggedIn.value ? selectedStudent.value?.id ?? '' : '')
  const books = ref<VocabularyBook[]>([]), units = ref<VocabularyUnit[]>([])
  const bookId = ref(''), unitId = ref(''), tracks = ref<TextbookTrack[]>([])
  const pageSize = 20, page = ref(1), totalCount = ref(0), totalPage = ref(0)
  const loading = ref<'books' | 'units' | 'tracks' | null>(null), ready = ref(false)
  const error = ref(''), mediaMessage = ref(''), selectedTrack = ref<TextbookTrack | null>(null)
  const linkLoading = ref(false), mediaLoading = ref(false), playing = ref(false)
  const position = ref(0), duration = ref(0), speed = ref(1), loop = ref(false)
  const speeds = [0.75, 1, 1.25, 1.5, 2]
  let generation = 0, attempt = 0, playIntent = 0, disposed = false, wantsPlay = false, renewals = 0
  let player: HTMLAudioElement | null = null, linkRequest: AbortController | null = null, expiry = 0
  let failedStage: 'books' | 'units' | 'tracks' = 'books'
  const requests = new Set<AbortController>()
  const current = (epoch: number, student: string) => !disposed && generation === epoch && studentId.value === student
  const message = (failure: unknown) => failure instanceof AudioRequestError ? (
    failure.status === 401 ? '登录已过期，请重新登录' :
    failure.status === 403 ? '无权访问该学生的教材录音，请重新选择学生' :
    failure.status === 404 ? '教材、单元或录音已下架或不存在，请重新选择' :
    failure.status === 422 ? '教材已停用，请重新选择教材' :
    failure.status === 429 ? '请求过于频繁，请稍后重试' :
    '教材录音暂时不可用，请重试') : '教材录音暂时不可用，请重试'

  async function request<T>(path: string, controller: AbortController): Promise<T> {
    const response = await apiFetch(path, { signal: controller.signal, cache: 'no-store' })
    if (!response.ok) throw new AudioRequestError(response.status)
    const json = await response.json()
    if (json?.success !== true || !Object.prototype.hasOwnProperty.call(json, 'data')) throw new AudioRequestError(503)
    return json.data as T
  }

  // Invalidate callbacks before pause/load can dispatch more media events.
  function releaseMedia() {
    const old = player
    player = null; expiry = 0; mediaLoading.value = false; playing.value = false
    if (!old) return
    old.onloadedmetadata = old.ontimeupdate = old.ondurationchange = old.onplay = old.onpause = old.onended = old.onerror = null
    old.pause(); old.removeAttribute('src'); old.load()
  }
  function clearPlayback() {
    attempt++; playIntent++; wantsPlay = false
    linkRequest?.abort(); linkRequest = null
    releaseMedia(); linkLoading.value = false; mediaMessage.value = ''
  }
  function invalidate() {
    generation++
    requests.forEach(controller => controller.abort()); requests.clear()
    clearPlayback(); selectedTrack.value = null; position.value = 0; duration.value = 0
    loading.value = null; ready.value = false; error.value = ''
  }
  async function catalog<T>(stage: 'books' | 'units' | 'tracks', path: string, apply: (data: T) => void) {
    const epoch = generation, student = studentId.value, controller = new AbortController()
    if (!student) return false
    requests.add(controller); loading.value = stage; failedStage = stage; error.value = ''
    try {
      const data = await request<T>(path, controller)
      if (!current(epoch, student) || controller.signal.aborted) return false
      apply(data)
      return true
    } catch (failure) {
      if (current(epoch, student) && !controller.signal.aborted) error.value = message(failure)
      return false
    } finally {
      requests.delete(controller)
      if (current(epoch, student)) loading.value = null
    }
  }
  async function loadBooks() {
    invalidate(); books.value = []; units.value = []; tracks.value = []; bookId.value = ''; unitId.value = ''
    page.value = 1; totalCount.value = totalPage.value = 0
    await catalog<{ books: VocabularyBook[] }>('books', `/api/vocabulary/catalog/books?studentId=${encodeURIComponent(studentId.value)}`, data => {
      if (!Array.isArray(data?.books) || data.books.some(book => !book?.id || !book.bookName)) throw new AudioRequestError(503)
      books.value = data.books; ready.value = true
    })
  }
  async function selectBook(id: string) {
    invalidate(); bookId.value = id; unitId.value = ''; units.value = []; tracks.value = []
    page.value = 1; totalCount.value = totalPage.value = 0
    if (!id) { ready.value = true; return }
    await catalog<{ units: VocabularyUnit[] }>('units', `/api/vocabulary/catalog/books/${encodeURIComponent(id)}/units?studentId=${encodeURIComponent(studentId.value)}`, data => {
      if (!Array.isArray(data?.units) || data.units.some(unit => !unit?.id || !Number.isFinite(unit.number))) throw new AudioRequestError(503)
      units.value = data.units; ready.value = true
    })
  }
  const trackPath = () => `/api/textbook-audio/books/${encodeURIComponent(bookId.value)}/units/${encodeURIComponent(unitId.value)}/tracks`
  async function loadPage(target: number) {
    if (!Number.isInteger(target) || target < 1 || !bookId.value || !unitId.value) return false
    invalidate(); tracks.value = []; page.value = target
    return catalog<TextbookTrackPage>('tracks', `${trackPath()}?studentId=${encodeURIComponent(studentId.value)}&page=${target}&size=${pageSize}`, data => {
      if (!data || !Number.isInteger(data.totalCount) || data.totalCount < 0 || data.totalPage !== Math.ceil(data.totalCount / pageSize)
        || !Array.isArray(data.items) || data.items.length !== Math.max(0, Math.min(pageSize, data.totalCount - (target - 1) * pageSize))
        || data.items.some(track => !track?.id || !track.title || !track.version || track.bookId !== bookId.value || track.unitId !== unitId.value
          || !Number.isInteger(track.displayOrder) || track.displayOrder < 0 || !Number.isFinite(track.durationSeconds) || track.durationSeconds <= 0)) throw new AudioRequestError(503)
      // Keep the server's displayOrder/id order, including ties; never sort by title.
      tracks.value = data.items; totalCount.value = data.totalCount; totalPage.value = data.totalPage; ready.value = true
    })
  }
  async function selectUnit(id: string) {
    invalidate(); unitId.value = id; tracks.value = []; page.value = 1; totalCount.value = totalPage.value = 0
    if (id) await loadPage(1)
    else ready.value = true
  }
  async function retryCatalog() {
    if (failedStage === 'books') await loadBooks()
    else if (failedStage === 'units') await selectBook(bookId.value)
    else await loadPage(page.value)
  }

  function seek(value: number) {
    if (!Number.isFinite(value) || !selectedTrack.value) return
    position.value = Math.max(0, Math.min(value, duration.value))
    if (player?.readyState) {
      try { player.currentTime = position.value } catch { /* Metadata may still be changing. */ }
    }
  }
  function pause() {
    playIntent++; wantsPlay = false; playing.value = false
    if (player?.readyState && Number.isFinite(player.currentTime)) position.value = player.currentTime
    player?.pause()
  }
  function stop() {
    clearPlayback(); position.value = 0
  }
  function setSpeed(value: number) {
    if (!speeds.includes(value)) return
    speed.value = value
    if (player) player.playbackRate = value
  }
  function setLoop(value: boolean) {
    loop.value = value
    if (player) player.loop = value
  }

  async function beginLink(epoch: number, student: string, playbackAttempt: number, track: TextbookTrack) {
    const valid = () => current(epoch, student) && attempt === playbackAttempt && selectedTrack.value?.id === track.id
    const controller = new AbortController()
    linkRequest = controller; requests.add(controller); linkLoading.value = true
    try {
      const data = await request<TextbookPlayback>(`${trackPath()}/${encodeURIComponent(track.id)}/playback?studentId=${encodeURIComponent(student)}`, controller)
      if (!valid() || controller.signal.aborted) return
      let url: URL
      try { url = new URL(data.url) } catch { throw new AudioRequestError(503) }
      if (data.trackId !== track.id || !['https:', 'http:'].includes(url.protocol)
        || typeof data.expiresAt !== 'string' || !/^\d{4}-\d{2}-\d{2}T\d{2}:\d{2}:\d{2}(?:\.\d+)?(?:Z|\+00:00)$/.test(data.expiresAt)
        || !Number.isFinite(Date.parse(data.expiresAt))
        || new Date(data.expiresAt).toISOString().slice(0, 19) !== data.expiresAt.slice(0, 19)) throw new AudioRequestError(503)
      if (Date.parse(data.expiresAt) <= Date.now()) {
        if (renewals++ >= 1) throw new AudioRequestError(503)
        await beginLink(epoch, student, playbackAttempt, track)
        return
      }
      const audio = new Audio()
      player = audio; expiry = Date.parse(data.expiresAt); mediaLoading.value = true
      let metadataReady = false
      const active = () => valid() && player === audio
      const playCurrent = async () => {
        if (!active() || !wantsPlay || !metadataReady) return
        if (expiry <= Date.now()) { await renew(); return }
        const intent = playIntent
        try {
          await audio.play()
          if (!active() || intent !== playIntent) return
          if (!wantsPlay) { audio.pause(); return }
          playing.value = true; mediaMessage.value = ''
        } catch (failure) {
          if (!active() || !wantsPlay || intent !== playIntent) return
          wantsPlay = false; playing.value = false; mediaLoading.value = false
          mediaMessage.value = failure instanceof Error && failure.name === 'NotAllowedError'
            ? '浏览器阻止了播放，请点击播放重试' : '无法播放录音，请点击播放或重新选择录音'
        }
      }
      const renew = async () => {
        if (!active()) return
        if (metadataReady && Number.isFinite(audio.currentTime)) position.value = audio.currentTime
        if (renewals++ >= 1) {
          wantsPlay = false; releaseMedia(); mediaMessage.value = '播放链接无法使用，请重新点击录音重试'; return
        }
        releaseMedia(); mediaMessage.value = '正在重新获取播放链接…'
        await beginLink(epoch, student, playbackAttempt, track)
      }
      audio.onloadedmetadata = () => {
        if (!active() || metadataReady) return
        metadataReady = true; mediaLoading.value = false
        if (Number.isFinite(audio.duration) && audio.duration > 0) duration.value = audio.duration
        seek(position.value); audio.playbackRate = speed.value; audio.loop = loop.value
        void playCurrent()
      }
      audio.ontimeupdate = () => { if (active() && metadataReady && Number.isFinite(audio.currentTime)) position.value = audio.currentTime }
      audio.ondurationchange = () => { if (active() && Number.isFinite(audio.duration) && audio.duration > 0) duration.value = audio.duration }
      audio.onplay = () => { if (active()) { if (wantsPlay) playing.value = true; else audio.pause() } }
      audio.onpause = () => { if (active()) playing.value = false }
      audio.onended = () => { if (active()) { wantsPlay = false; playing.value = false; position.value = duration.value } }
      audio.onerror = () => {
        if (!active()) return
        if (audio.error?.code === 2) void renew()
        else { wantsPlay = false; releaseMedia(); mediaMessage.value = '录音格式或媒体暂不可用，请重新点击录音重试' }
      }
      audio.preload = 'metadata'; audio.crossOrigin = 'anonymous'; audio.playbackRate = speed.value; audio.loop = loop.value
      audio.src = data.url; audio.load()
    } catch (failure) {
      if (valid() && !controller.signal.aborted) { wantsPlay = false; releaseMedia(); mediaMessage.value = message(failure) }
    } finally {
      requests.delete(controller)
      if (valid() && linkRequest === controller) { linkRequest = null; linkLoading.value = false }
    }
  }
  async function startTrack(track: TextbookTrack) {
    if (!studentId.value || loading.value || track.bookId !== bookId.value || track.unitId !== unitId.value
      || !tracks.value.includes(track)) return
    clearPlayback(); selectedTrack.value = track; position.value = 0; duration.value = track.durationSeconds
    wantsPlay = true; renewals = 0
    await beginLink(generation, studentId.value, attempt, track)
  }
  async function play() {
    const track = selectedTrack.value
    if (!track) return
    playIntent++; wantsPlay = true; mediaMessage.value = ''
    if (linkLoading.value || mediaLoading.value) return
    if (!player) { await startTrack(track); return }
    if (expiry <= Date.now()) {
      if (player.readyState && Number.isFinite(player.currentTime)) position.value = player.currentTime
      if (renewals++ >= 1) { pause(); releaseMedia(); mediaMessage.value = '播放链接已过期，请重新点击录音重试'; return }
      releaseMedia(); await beginLink(generation, studentId.value, attempt, track); return
    }
    const active = player, playbackAttempt = attempt, intent = playIntent
    try {
      await active.play()
      if (player !== active || attempt !== playbackAttempt || intent !== playIntent || disposed) return
      if (!wantsPlay) active.pause()
      else playing.value = true
    } catch (failure) {
      if (player !== active || attempt !== playbackAttempt || intent !== playIntent || !wantsPlay) return
      pause(); mediaMessage.value = failure instanceof Error && failure.name === 'NotAllowedError'
        ? '浏览器阻止了播放，请点击播放重试' : '无法播放录音，请重新点击录音重试'
    }
  }
  const trackIndex = computed(() => tracks.value.findIndex(track => track.id === selectedTrack.value?.id))
  const canPrevious = computed(() => trackIndex.value >= 0 && (trackIndex.value > 0 || page.value > 1))
  const canNext = computed(() => trackIndex.value >= 0 && (trackIndex.value < tracks.value.length - 1 || page.value < totalPage.value))
  async function adjacent(offset: -1 | 1) {
    if (loading.value || (offset === -1 ? !canPrevious.value : !canNext.value)) return
    const index = trackIndex.value + offset
    if (index >= 0 && index < tracks.value.length) { await startTrack(tracks.value[index]!); return }
    if (await loadPage(page.value + offset)) {
      const track = offset === 1 ? tracks.value[0] : tracks.value[tracks.value.length - 1]
      if (track) await startTrack(track)
    }
  }
  watch(studentId, () => { speed.value = 1; loop.value = false; void loadBooks() }, { immediate: true, flush: 'sync' })
  onUnmounted(() => { disposed = true; invalidate(); books.value = []; units.value = []; tracks.value = []; bookId.value = ''; unitId.value = '' })
  return { studentId, books, units, bookId, unitId, tracks, page, pageSize, totalCount, totalPage, loading, ready, error,
    selectedTrack, linkLoading, mediaLoading, playing, position, duration, speed, speeds, loop, mediaMessage, canPrevious, canNext,
    loadBooks, selectBook, selectUnit, loadPage, retryCatalog, startTrack, play, pause, stop, seek, setSpeed, setLoop,
    previous: () => adjacent(-1), next: () => adjacent(1) }
}
