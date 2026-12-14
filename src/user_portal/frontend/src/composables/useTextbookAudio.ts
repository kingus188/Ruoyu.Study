import { computed, onUnmounted, ref, watch } from 'vue'
import { useAuth } from './useAuth'
import { newId } from '../utils/uuid'
import type { TextbookDocument, TextbookNodeAudio, TextbookPlayback, TextbookStructureNode, TextbookTrack } from '../types/textbookAudio'

class AudioRequestError extends Error {
  constructor(public status: number) { super('Textbook audio request failed') }
}

type Stage = 'documents' | 'structure' | 'audio'
const text = (value: unknown) => typeof value === 'string' && value.trim().length > 0
const count = (value: unknown, minimum = 0) => Number.isInteger(value) && (value as number) >= minimum

/** Status of an expired login. */
const HTTP_UNAUTHORIZED = 401
/** Status of a recording this Portal may not read for the selected student. */
const HTTP_FORBIDDEN = 403
/** Status of a recording that no longer exists. */
const HTTP_NOT_FOUND = 404
/** Status used when an answer cannot be trusted as a valid payload. */
const HTTP_SERVICE_UNAVAILABLE = 503
/** Deepest structure tree that is accepted from the server. */
const MAX_TREE_DEPTH = 50
/** Poll interval while waiting for an in-flight prefetch of the next recording. */
const PREFETCH_POLL_MS = 100
/** Minimum interval between two Media Session position updates. */
const POSITION_STATE_INTERVAL_MS = 1_000
/** Size of the WAV header in bytes; the audio samples follow it. */
const WAV_HEADER_BYTES = 44
/** Bytes of the RIFF chunk after its size field, without the samples. */
const RIFF_CHUNK_BYTES = 36
/** Number of 8-bit samples in the silent clip. */
const SILENT_SAMPLE_COUNT = 100
/** Sample rate of the silent clip. */
const SILENT_SAMPLE_RATE = 8000
/** Audio format of the silent clip (uncompressed PCM). */
const SILENT_AUDIO_FORMAT = 1
/** Channels of the silent clip. */
const SILENT_CHANNELS = 1
/** Bytes one sample frame of the silent clip takes. */
const SILENT_BLOCK_ALIGN = 1
/** Bits per sample of the silent clip. */
const SILENT_BITS_PER_SAMPLE = 8
/** Value of an 8-bit silent sample. */
const SILENCE_SAMPLE_VALUE = 128

/** File name without its extension; a name that is only an extension stays as it is. */
export function audioTitle(fileName: string) {
  const title = fileName.replace(/\.[^./\\]+$/, '')
  return title.trim() ? title : fileName
}

/** A few milliseconds of 8-bit silence, played inside a tap so iOS lets the same element play later tracks. */
function silentWav() {
  const samples = SILENT_SAMPLE_COUNT, bytes = new Uint8Array(WAV_HEADER_BYTES + samples), view = new DataView(bytes.buffer)
  const ascii = (offset: number, value: string) => [...value].forEach((c, i) => view.setUint8(offset + i, c.charCodeAt(0)))
  ascii(0, 'RIFF'); view.setUint32(4, RIFF_CHUNK_BYTES + samples, true); ascii(8, 'WAVEfmt '); view.setUint32(16, 16, true)
  view.setUint16(20, SILENT_AUDIO_FORMAT, true); view.setUint16(22, SILENT_CHANNELS, true); view.setUint32(24, SILENT_SAMPLE_RATE, true); view.setUint32(28, SILENT_SAMPLE_RATE, true)
  view.setUint16(32, SILENT_BLOCK_ALIGN, true); view.setUint16(34, SILENT_BITS_PER_SAMPLE, true); ascii(36, 'data'); view.setUint32(40, samples, true)
  bytes.fill(SILENCE_SAMPLE_VALUE, WAV_HEADER_BYTES)
  return 'data:audio/wav;base64,' + btoa(String.fromCharCode(...bytes))
}

/** Listening of one recording in one visit (ADR-0022); the server keeps the cumulative maximum. */
interface ListeningSession {
  id: string, visitId: string, studentId: string, documentId: string, scopeNodeId: string, track: TextbookTrack
  listenedMs: number, maxPositionMs: number, durationMs: number | null, completed: boolean
  coveredMs: number, ranges: [number, number][], registered: boolean
  lastPosition: number, reportedMs: number, sending: boolean, again: boolean
}
/** Periodic report interval of actually played time; pauses, track changes and leaving report at once. */
const REPORT_INTERVAL_MS = 30_000
/** A prefetched next link is used only while it stays valid for at least this long. */
const PREFETCH_MARGIN_MS = 10_000
/** While the page's own timers run, a long recording refreshes its next link this long before it expires. */
const PREFETCH_REFRESH_MS = 60_000
/** Backs off refetching a next link that keeps being unavailable. */
const PREFETCH_RETRY_MS = 30_000
/** A recording at most this large is downloaded ahead into page memory, so a backgrounded phone needs no network at the switch. */
const MAX_BUFFERED_AUDIO_BYTES = 12 * 1024 * 1024
/** How long an automatic transition waits for an in-flight next-recording prefetch before it fetches the link itself. */
const PREFETCH_WAIT_MS = 2_500
/** Delays between attempts to fetch a next link while a page is mid-transition (first try runs immediately). */
const CONTINUE_RETRY_MS = [0, 1_000, 3_000, 8_000, 15_000]
/** Delays between attempts to resume after an unexpected background pause; nothing is retried once the intent is paused. */
const RESUME_RETRY_MS = [1_000, 3_000, 8_000]
/** A buffered-audio fetch is abandoned after this long so a stalled request cannot block the prefetch chain. */
const BUFFER_TIMEOUT_MS = 45_000

/**
 * One media element for the page: iOS only lets an element that was started by a tap play later tracks by itself.
 * It lives at module level so the tap that opens 听课文 can unlock it before the player even mounts.
 */
const shared: { element: HTMLAudioElement | null, unlocked: boolean, inUse: boolean } = { element: null, unlocked: false, inUse: false }

/** Call synchronously inside a tap (opening 听课文, choosing a lesson or recording, play) before anything is awaited. */
export function unlockTextbookAudio() {
  if (shared.unlocked || shared.inUse || typeof Audio === 'undefined') return
  const audio = shared.element ??= new Audio()
  shared.unlocked = true
  audio.src = silentWav()
  Promise.resolve(audio.play()).then(() => { if (!shared.inUse) audio.pause() }, () => { shared.unlocked = false })
}

/** The last chosen book and lesson per student, kept in this browser only. */
interface SavedChoice { documentId: string, nodeId: string }
const choiceKey = (student: string) => `textbookAudio:lastChoice:${student}`

export function useTextbookAudio() {
  const { isLoggedIn, selectedStudent, apiFetch } = useAuth()
  const studentId = computed(() => isLoggedIn.value ? selectedStudent.value?.id ?? '' : '')
  const documents = ref<TextbookDocument[]>([]), structure = ref<TextbookStructureNode[]>([])
  const documentId = ref(''), nodeId = ref(''), tracks = ref<TextbookTrack[]>([])
  const loading = ref<Stage | null>(null), ready = ref(false)
  const error = ref(''), mediaMessage = ref(''), selectedTrack = ref<TextbookTrack | null>(null)
  const linkLoading = ref(false), mediaLoading = ref(false), playing = ref(false)
  const position = ref(0), duration = ref(0), speed = ref(1), loop = ref(false), continuous = ref(true)
  // Playback is scoped to one top-level Unit: its queue holds every recording of the Unit and its descendants.
  const queueNodeId = ref('')
  const speeds = [0.75, 1, 1.25, 1.5, 2]
  let generation = 0, attempt = 0, playIntent = 0, disposed = false, wantsPlay = false, renewals = 0, mediaToken = 0, lastPrefetchAt = 0
  let player: HTMLAudioElement | null = null, linkRequest: AbortController | null = null, expiry = 0
  // The next recording's link and, when it fits in memory, its downloaded audio. Handing the same element a local
  // object URL makes the recording switch network-free, which is what keeps a backgrounded Android phone playing:
  // a fresh network fetch at the recording boundary is what lets Android Chrome drop the media session there.
  let prefetched: { track: TextbookTrack, url: string, expiry: number, audioUrl: string | null } | null = null
  let prefetching: TextbookTrack | null = null, prefetchController: AbortController | null = null
  let currentAudioUrl: string | null = null, resumeTimer: ReturnType<typeof setTimeout> | null = null, resumeAttempts = 0
  let positionStateAt = 0, advancing = false, resumeSuspended = false
  // Transition timers resolve early when playback is invalidated, so a stale retry never outlives its intent.
  const pendingTimers = new Set<ReturnType<typeof setTimeout>>(), pendingSleeps = new Set<() => void>()
  let failedStage: Stage = 'documents'
  const requests = new Set<AbortController>()
  // One visit is one stay in 听课文 for one student; a student switch starts another.
  let visitId = newId(), session: ListeningSession | null = null
  const current = (epoch: number, student: string) => !disposed && generation === epoch && studentId.value === student
  const message = (failure: unknown) => failure instanceof AudioRequestError ? (
    failure.status === HTTP_UNAUTHORIZED ? '登录已过期，请重新登录' :
    failure.status === HTTP_FORBIDDEN ? '无权访问该学生的课文录音，请重新选择学生' :
    failure.status === HTTP_NOT_FOUND ? '教材、课文或录音已下架或不存在，请重新选择' :
    '课文录音暂时不可用，请重试') : '课文录音暂时不可用，请重试'

  // Directory order: depth-first, the server's sibling order, a node's own audio before its children.
  const outline = computed(() => {
    const rows: { node: TextbookStructureNode, depth: number, total: number }[] = []
    const visit = (nodes: TextbookStructureNode[], depth: number) => nodes.reduce((sum, node) => {
      const row = { node, depth, total: 0 }
      rows.push(row)
      row.total = node.audioCount + visit(node.children, depth + 1)
      return sum + row.total
    }, 0)
    visit(structure.value, 0)
    return rows
  })
  const audioNodes = computed(() => outline.value.map(row => row.node).filter(node => node.audioCount > 0))
  const selectedNode = computed(() => outline.value.find(row => row.node.id === nodeId.value)?.node ?? null)
  // Nodes with their own audio inside a node's subtree, in directory order: the node first, then its descendants.
  const members = (root: TextbookStructureNode) => {
    const result: TextbookStructureNode[] = []
    const visit = (node: TextbookStructureNode) => { if (node.audioCount > 0) result.push(node); node.children.forEach(visit) }
    visit(root)
    return result
  }
  // The top-level node (Unit) that contains a node; a top-level node is its own Unit and playback scope.
  function unitOf(id: string): TextbookStructureNode | null {
    const holds = (node: TextbookStructureNode): boolean => node.id === id || node.children.some(holds)
    return structure.value.find(holds) ?? null
  }
  // Queue position of the selected node's own first recording, so a Section starts its first recording.
  function startIndexOf(node: TextbookStructureNode) {
    const ids = new Set(members(node).map(member => member.id))
    const index = tracks.value.findIndex(track => ids.has(track.nodeId))
    return index < 0 ? 0 : index
  }

  async function request<T>(path: string, controller: AbortController): Promise<T> {
    const response = await apiFetch(path, { signal: controller.signal, cache: 'no-store' })
    if (!response.ok) throw new AudioRequestError(response.status)
    const json = await response.json()
    if (json?.success !== true || !Object.prototype.hasOwnProperty.call(json, 'data')) throw new AudioRequestError(HTTP_SERVICE_UNAVAILABLE)
    return json.data as T
  }

  // Register each pass at zero before admitting progress. Failed registration never interrupts audio.
  async function report(target: ListeningSession, keepalive = false) {
    if (!target.durationMs) return
    if (target.sending && !(keepalive && target.registered)) { target.again = true; return }
    target.sending = true; target.again = false; target.reportedMs = target.listenedMs
    const send = async (initial: boolean) => {
      const body = JSON.stringify({ visitId: target.visitId, documentId: target.documentId, scopeNodeId: target.scopeNodeId, nodeId: target.track.nodeId,
        audioId: target.track.id, listenedMs: initial ? 0 : Math.round(target.listenedMs), coveredMs: initial ? 0 : Math.round(target.coveredMs),
        durationMs: target.durationMs, completed: initial ? false : target.completed })
      const result = await apiFetch(`/api/textbook-audio/listening-passes/${encodeURIComponent(target.id)}?studentId=${encodeURIComponent(target.studentId)}`,
        { method: 'PUT', body, keepalive, cache: 'no-store' })
      if (!result.ok) throw new AudioRequestError(result.status)
    }
    try {
      if (!target.registered) { await send(true); target.registered = true }
      if (target.listenedMs > 0) {
        target.reportedMs = target.listenedMs
        await send(false)
        if (typeof window !== 'undefined') window.dispatchEvent(new Event('textbook-listening-updated'))
      }
    } catch { /* A later cumulative report retries; playback remains available. */ }
    finally {
      target.sending = false
      if (target.again) void report(target, keepalive)
    }
  }
  function endSession(keepalive = false) {
    if (player) measure(player, true)
    const ended = session
    session = null
    if (ended) void report(ended, keepalive)
  }
  function addContent(target: ListeningSession, from: number, to: number) {
    const duration = (target.durationMs ?? 0) / 1000
    from = Math.max(0, Math.min(from, duration)); to = Math.max(from, Math.min(to, duration))
    if (to <= from) return
    target.listenedMs = Math.min(target.durationMs ?? 0, target.listenedMs + (to - from) * 1000)
    const merged: [number, number][] = []
    for (const range of [...target.ranges, [from, to] as [number, number]].sort((a, b) => a[0] - b[0])) {
      const last = merged[merged.length - 1]
      if (last && range[0] <= last[1]) last[1] = Math.max(last[1], range[1])
      else merged.push([...range])
    }
    target.ranges = merged
    target.coveredMs = Math.min(target.listenedMs, Math.round(merged.reduce((sum, [a, b]) => sum + b - a, 0) * 1000))
  }
  // Content time is independent of speed; seeks reset the baseline and never add skipped content.
  function measure(audio: HTMLAudioElement, finishing = false) {
    let target = session
    if (!target || target.track !== selectedTrack.value || !Number.isFinite(audio.currentTime)) return
    const currentPosition = audio.currentTime
    if (currentPosition < target.lastPosition && loop.value && !audio.paused) {
      addContent(target, target.lastPosition, (target.durationMs ?? 0) / 1000)
      target.completed = true; void report(target)
      // A synchronous student switch may be closing this pass; keep the original owner.
      session = target = newSession(target.track, target)
      target.durationMs = Math.round(audio.duration * 1000)
      void report(target)
      addContent(target, 0, currentPosition)
    } else if ((!audio.paused || finishing) && currentPosition > target.lastPosition) {
      addContent(target, target.lastPosition, currentPosition)
    }
    target.lastPosition = currentPosition
    target.maxPositionMs = Math.max(target.maxPositionMs, currentPosition * 1000)
    if (target.listenedMs > 0 && (target.reportedMs === 0 || target.listenedMs - target.reportedMs >= REPORT_INTERVAL_MS)) void report(target)
  }
  const onPageHide = () => {
    if (player) measure(player)
    const target = session
    if (target) void report(target, true)
  }
  // Buffered audio for the next recording lives only in page memory; revoke it once nothing references it.
  function revokeAudio(url: string | null) {
    if (!url || typeof URL === 'undefined' || typeof URL.revokeObjectURL !== 'function') return
    try { URL.revokeObjectURL(url) } catch { /* Already revoked. */ }
  }
  function releasePrefetched() { revokeAudio(prefetched?.audioUrl ?? null); prefetched = null }
  function releaseCurrentAudio() { revokeAudio(currentAudioUrl); currentAudioUrl = null }
  function cancelResume() {
    if (resumeTimer) clearTimeout(resumeTimer)
    resumeTimer = null
  }
  // A cancellable sleep: invalidating playback resolves it immediately so stale transitions stop at once.
  function sleep(ms: number) {
    return new Promise<void>(resolve => {
      const done = () => { pendingTimers.delete(timer); pendingSleeps.delete(done); resolve() }
      const timer = setTimeout(() => { pendingTimers.delete(timer); pendingSleeps.delete(done); resolve() }, ms)
      pendingTimers.add(timer); pendingSleeps.add(done)
    })
  }
  function cancelSleeps() {
    pendingTimers.forEach(timer => clearTimeout(timer))
    pendingTimers.clear()
    const sleeps = [...pendingSleeps]; pendingSleeps.clear(); sleeps.forEach(done => done())
  }
  // Resumes the current element, renewing the link first when it has expired; bounded retries live in scheduleResume.
  function resumePlayback() {
    if (!player) return
    if (expiry <= Date.now()) { void play(); return }
    const audio = player
    Promise.resolve(audio.play()).then(() => {
      if (audio !== player || !wantsPlay) return
      resumeAttempts = 0; resumeSuspended = false; playing.value = true; syncMediaSession()
    }, () => scheduleResume())
  }
  // A background interaction can pause the element without the student asking; retry while the playing intent holds.
  function scheduleResume() {
    cancelResume()
    if (!wantsPlay || disposed) return
    if (resumeAttempts >= RESUME_RETRY_MS.length) {
      // Retries are exhausted: report an honest paused state while keeping the intent for the next foreground event.
      resumeSuspended = true; syncMediaSession(); return
    }
    resumeTimer = setTimeout(() => {
      resumeTimer = null
      if (!wantsPlay || disposed || !player) return
      const audio = player
      if (!audio.paused && !audio.ended) { resumeAttempts = 0; return }
      resumeAttempts++
      if (audio.ended) { if (continuous.value && selectedTrack.value) void advance(selectedTrack.value); return }
      resumePlayback()
    }, RESUME_RETRY_MS[Math.min(resumeAttempts, RESUME_RETRY_MS.length - 1)])
  }
  // Returning to the foreground is the safest moment to re-align a player that an interruption or a freeze paused.
  function recoverOnResume() {
    if (!wantsPlay || disposed) return
    cancelResume()
    if (!player) return
    if (player.ended) { if (continuous.value && selectedTrack.value) void advance(selectedTrack.value); return }
    if (!player.paused) return
    resumePlayback()
  }
  const onVisibility = () => {
    if (typeof document === 'undefined') return
    if (document.visibilityState === 'hidden') onPageHide()
    else recoverOnResume()
  }
  const onPageShow = () => recoverOnResume()
  const onLifecycleResume = () => recoverOnResume()
  if (typeof document !== 'undefined') {
    document.addEventListener('visibilitychange', onVisibility)
    // Page Lifecycle `resume` after a frozen background page; not part of the standard DocumentEventMap.
    ;(document.addEventListener as (type: string, listener: EventListener) => void)('resume', onLifecycleResume)
  }
  if (typeof window !== 'undefined') {
    window.addEventListener('pagehide', onPageHide)
    window.addEventListener('pageshow', onPageShow)
  }

  // Invalidate callbacks before pause/load can dispatch more media events; the element itself is kept.
  function detach(audio: HTMLAudioElement) {
    audio.onloadedmetadata = audio.ontimeupdate = audio.ondurationchange = audio.onplay = audio.onpause = audio.onended = audio.onerror = audio.onseeking = null
  }
  function releaseMedia() {
    const old = player
    player = null; shared.inUse = false; mediaToken++; expiry = 0; mediaLoading.value = false; playing.value = false
    cancelResume()
    if (old) { detach(old); old.pause(); old.removeAttribute('src'); old.load() }
    releaseCurrentAudio()
  }
  function clearPlayback() {
    attempt++; playIntent++; wantsPlay = false; resumeAttempts = 0; resumeSuspended = false; advancing = false
    cancelSleeps()
    linkRequest?.abort(); linkRequest = null
    prefetchController?.abort(); prefetchController = null; prefetching = null; releasePrefetched()
    releaseMedia(); linkLoading.value = false; mediaMessage.value = ''
    syncMediaSession()
  }
  function invalidate() {
    endSession(); lastPrefetchAt = 0
    generation++
    requests.forEach(controller => controller.abort()); requests.clear()
    clearPlayback(); selectedTrack.value = null; position.value = 0; duration.value = 0
    queueNodeId.value = ''; loading.value = null; ready.value = false; error.value = ''
    syncMediaSession()
  }
  async function catalog<T>(stage: Stage, paths: string[], apply: (data: T[]) => void) {
    const epoch = generation, student = studentId.value, controller = new AbortController()
    if (!student) return false
    requests.add(controller); loading.value = stage; failedStage = stage; error.value = ''
    try {
      const data = await Promise.all(paths.map(path => request<T>(path, controller)))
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
  const query = () => `?studentId=${encodeURIComponent(studentId.value)}`
  function readChoice(student: string): SavedChoice | null {
    try {
      const saved = JSON.parse(localStorage.getItem(choiceKey(student)) ?? 'null')
      return text(saved?.documentId) && typeof saved.nodeId === 'string' ? { documentId: saved.documentId, nodeId: saved.nodeId } : null
    } catch { return null }
  }
  function writeChoice(student: string, choice: SavedChoice | null) {
    try {
      if (choice) localStorage.setItem(choiceKey(student), JSON.stringify(choice))
      else localStorage.removeItem(choiceKey(student))
    } catch { /* Private browsing may refuse storage; the choice is then simply not remembered. */ }
  }
  /** Remembers the current book and lesson for this student; called for explicit choices only. */
  function rememberChoice() {
    if (studentId.value && documentId.value) writeChoice(studentId.value, { documentId: documentId.value, nodeId: nodeId.value })
  }
  // Reopens the remembered book and lesson; a lesson starts playing while continuous playback is on.
  async function resume() {
    const student = studentId.value, saved = student ? readChoice(student) : null
    const only = documents.value.length === 1 ? documents.value[0]! : null
    if (!saved && only) { await selectDocument(only.id); return }
    if (!saved) return
    if (!documents.value.some(item => item.id === saved.documentId)) { writeChoice(student, null); return }
    await selectDocument(saved.documentId)
    // Stop if the student chose something else or switched while the tree loaded.
    if (!saved.nodeId || documentId.value !== saved.documentId || studentId.value !== student || nodeId.value) return
    if (outline.value.some(row => row.node.id === saved.nodeId)) await selectNode(saved.nodeId)
    else if (structure.value.length) writeChoice(student, { documentId: saved.documentId, nodeId: '' })
  }
  async function loadDocuments() {
    invalidate(); documents.value = []; structure.value = []; tracks.value = []; documentId.value = ''; nodeId.value = ''
    const loaded = await catalog<{ items: TextbookDocument[] }>('documents', [`/api/textbook-audio/documents${query()}`], ([data]) => {
      if (!Array.isArray(data?.items) || data.items.some(item => !text(item?.id) || !text(item.title) || !count(item.audioCount, 1)
        || ![item.subject, item.grade].every(value => value === null || typeof value === 'string'))) throw new AudioRequestError(HTTP_SERVICE_UNAVAILABLE)
      // Keep the server's title order.
      documents.value = data.items; ready.value = true
    })
    if (loaded) await resume()
  }
  function validTree(nodes: unknown, depth: number): nodes is TextbookStructureNode[] {
    return depth <= MAX_TREE_DEPTH && Array.isArray(nodes) && nodes.every(node => text(node?.id) && text(node.levelName) && text(node.name) && text(node.path)
      && count(node.audioCount) && validTree(node.children, depth + 1))
  }
  async function selectDocument(id: string) {
    invalidate(); documentId.value = id; nodeId.value = ''; structure.value = []; tracks.value = []
    if (!id) { ready.value = true; return }
    await catalog<{ documentId: string, nodes: TextbookStructureNode[] }>('structure', [`/api/textbook-audio/documents/${encodeURIComponent(id)}/structure${query()}`], ([data]) => {
      if (data?.documentId !== id || !validTree(data.nodes, 1)) throw new AudioRequestError(HTTP_SERVICE_UNAVAILABLE)
      structure.value = data.nodes; ready.value = true
    })
  }
  /**
   * Selects a Unit, Section or any other node. The playback queue is always the whole top-level Unit that contains
   * it, in directory order: the Unit's own audio, then each descendant's. With `autoplay` (on while continuous
   * playback is on), playback starts at the selected node's first recording and wraps around the Unit at its end.
   */
  async function selectNode(id: string, autoplay = continuous.value) {
    const node = outline.value.find(row => row.node.id === id)?.node
    if (!node || !documentId.value) return false
    const unit = unitOf(node.id) ?? node
    invalidate(); nodeId.value = node.id; queueNodeId.value = unit.id; tracks.value = []
    const sources = members(unit)
    const loaded = await catalog<{ nodeId: string, items: TextbookNodeAudio[] }>('audio',
      sources.map(source => `/api/textbook-audio/nodes/${encodeURIComponent(source.id)}/audio${query()}`), lists => {
        if (lists.some((data, index) => data?.nodeId !== sources[index]!.id || !Array.isArray(data.items) || data.items.some(item => !text(item?.id)
          || !text(item.fileName) || !text(item.contentType) || !count(item.sizeBytes, 1)))) throw new AudioRequestError(HTTP_SERVICE_UNAVAILABLE)
        // Keep the server's order within each node; never sort by file name.
        tracks.value = lists.flatMap((data, index) => data.items.map(item => ({ id: item.id, fileName: item.fileName, contentType: item.contentType,
          sizeBytes: item.sizeBytes, nodeId: sources[index]!.id, nodeName: sources[index]!.name, nodePath: sources[index]!.path })))
        ready.value = true
      })
    if (loaded && autoplay && tracks.value.length) {
      const track = tracks.value[startIndexOf(node)]
      if (track) await startTrack(track)
    }
    return loaded
  }
  async function retryCatalog() {
    if (failedStage === 'documents') await loadDocuments()
    else if (failedStage === 'structure') await selectDocument(documentId.value)
    else await selectNode(nodeId.value)
  }


  function seek(value: number) {
    if (!Number.isFinite(value) || !selectedTrack.value) return
    position.value = Math.max(0, Math.min(value, duration.value))
    if (player?.readyState) {
      try {
        if (session) {
          measure(player)
          if (position.value < player.currentTime) {
            const old = session; endSession(); session = newSession(old.track)
            session.durationMs = old.durationMs; void report(session)
          }
          session.lastPosition = position.value
        }
        player.currentTime = position.value
      } catch { /* Metadata may still be changing. */ }
    }
  }
  function pause() {
    playIntent++; wantsPlay = false; playing.value = false; resumeSuspended = false
    cancelResume(); resumeAttempts = 0; cancelSleeps()
    if (player?.readyState && Number.isFinite(player.currentTime)) position.value = player.currentTime
    if (player) measure(player)
    player?.pause()
    if (session) void report(session)
    syncMediaSession()
  }
  function stop() {
    endSession(); clearPlayback(); position.value = 0; duration.value = 0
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
  function setContinuous(value: boolean) {
    continuous.value = value
  }

  // The only accepted link is this Portal's same-origin content route for exactly this node and audio.
  const validLink = (track: TextbookTrack, url: unknown) => {
    const prefix = `/api/textbook-audio/nodes/${encodeURIComponent(track.nodeId)}/audio/${encodeURIComponent(track.id)}/content?token=`
    return typeof url === 'string' && url.startsWith(prefix) && /^[A-Za-z0-9_-]{1,2048}$/.test(url.slice(prefix.length))
  }
  const linkPath = (track: TextbookTrack, student: string) =>
    `/api/textbook-audio/nodes/${encodeURIComponent(track.nodeId)}/audio/${encodeURIComponent(track.id)}/playback?studentId=${encodeURIComponent(student)}`
  async function fetchLink(track: TextbookTrack, student: string, controller: AbortController) {
    const data = await request<TextbookPlayback>(linkPath(track, student), controller)
    if (data?.audioId !== track.id || !validLink(track, data.url)
      || typeof data.expiresAt !== 'string' || !/^\d{4}-\d{2}-\d{2}T\d{2}:\d{2}:\d{2}(?:\.\d+)?(?:Z|\+00:00)$/.test(data.expiresAt)
      || !Number.isFinite(Date.parse(data.expiresAt))
      || new Date(data.expiresAt).toISOString().slice(0, 19) !== data.expiresAt.slice(0, 19)) throw new AudioRequestError(HTTP_SERVICE_UNAVAILABLE)
    return { url: data.url, expiry: Date.parse(data.expiresAt) }
  }
  async function beginLink(epoch: number, student: string, playbackAttempt: number, track: TextbookTrack) {
    const valid = () => current(epoch, student) && attempt === playbackAttempt && selectedTrack.value?.id === track.id
    const ready = readySource(track)
    if (ready) {
      prefetched = null
      if (ready.buffered) { releaseCurrentAudio(); currentAudioUrl = ready.url }
      attach(epoch, student, playbackAttempt, track, { url: ready.url, expiry: ready.expiry }, false)
      return
    }
    const controller = new AbortController()
    linkRequest = controller; requests.add(controller); linkLoading.value = true
    try {
      const link = await fetchLink(track, student, controller)
      if (!valid() || controller.signal.aborted) return
      if (link.expiry <= Date.now()) {
        if (renewals++ >= 1) throw new AudioRequestError(HTTP_SERVICE_UNAVAILABLE)
        await beginLink(epoch, student, playbackAttempt, track)
        return
      }
      attach(epoch, student, playbackAttempt, track, link, false)
    } catch (failure) {
      if (valid() && !controller.signal.aborted) { wantsPlay = false; releaseMedia(); mediaMessage.value = message(failure); syncMediaSession() }
    } finally {
      requests.delete(controller)
      if (valid() && linkRequest === controller) { linkRequest = null; linkLoading.value = false }
    }
  }
  // The recording that follows this one in the Unit queue, wrapping from the last recording to the first.
  function followingOf(track: TextbookTrack) {
    if (!continuous.value || loop.value || !tracks.value.length) return undefined
    const index = tracks.value.indexOf(track)
    return index < 0 ? undefined : tracks.value[(index + 1) % tracks.value.length]
  }
  // The prepared next recording: a downloaded local object URL wins, because playing it needs no network at all.
  function readySource(track: TextbookTrack) {
    const entry = prefetched
    if (!entry || entry.track !== track) return null
    if (entry.audioUrl) return { url: entry.audioUrl, expiry: Number.POSITIVE_INFINITY, buffered: true }
    return entry.expiry - Date.now() > PREFETCH_MARGIN_MS ? { url: entry.url, expiry: entry.expiry, buffered: false } : null
  }
  const canBufferAudio = () => typeof fetch === 'function' && typeof URL !== 'undefined' && typeof URL.createObjectURL === 'function'
  /** Downloads the next recording into page memory so the ended event can hand the element a local object URL. */
  async function bufferAudio(link: { url: string }, track: TextbookTrack, controller: AbortController) {
    if (!canBufferAudio() || track.sizeBytes > MAX_BUFFERED_AUDIO_BYTES) return null
    const connection = (navigator as Navigator & { connection?: { saveData?: boolean } }).connection
    if (connection?.saveData) return null
    try {
      // The content route is an anonymous same-origin capability; no cookie or Portal bearer may accompany the bytes.
      const response = await fetch(link.url, { signal: controller.signal, cache: 'no-store', credentials: 'omit', redirect: 'error' })
      if (!response.ok) return null
      const blob = await response.blob()
      return blob.size > 0 ? URL.createObjectURL(blob) : null
    } catch { return null }
  }
  // Fetches the following recording's link (and, when it fits in memory, its audio) while the current one plays.
  // `replace` refreshes a prefetched entry; a failed refresh keeps the old, still-usable one.
  async function prefetchNext(track: TextbookTrack, replace = false) {
    const following = followingOf(track)
    if (!following || prefetching === following) return
    const existing = prefetched?.track === following ? prefetched : null
    if (!replace && existing) {
      if (existing.audioUrl) return
      // A valid link but no audio yet: retry the download at most once per back-off window.
      if (existing.expiry - Date.now() > PREFETCH_MARGIN_MS && Date.now() - lastPrefetchAt < PREFETCH_RETRY_MS) return
    }
    const epoch = generation, student = studentId.value, playbackAttempt = attempt, intent = playIntent
    const live = () => current(epoch, student) && attempt === playbackAttempt && playIntent === intent
    const controller = new AbortController()
    const timer = setTimeout(() => controller.abort(), BUFFER_TIMEOUT_MS)
    prefetching = following; prefetchController = controller; lastPrefetchAt = Date.now(); requests.add(controller)
    try {
      const link = await fetchLink(following, student, controller)
      if (!live() || controller.signal.aborted || !tracks.value.includes(following)) return
      const entry = prefetched?.track === following ? prefetched : null
      if (entry) { entry.url = link.url; entry.expiry = link.expiry }
      else { releasePrefetched(); prefetched = { track: following, url: link.url, expiry: link.expiry, audioUrl: null } }
      const target = prefetched!
      if (!target.audioUrl) {
        const audioUrl = await bufferAudio(link, following, controller)
        if (!audioUrl) return
        if (live() && !controller.signal.aborted && prefetched === target) {
          target.audioUrl = audioUrl; target.expiry = Number.POSITIVE_INFINITY
        } else revokeAudio(audioUrl)
      }
    } catch { /* A still-usable entry is kept; the boundary fallback fetches its own link when needed. */ }
    finally {
      clearTimeout(timer)
      if (prefetchController === controller) prefetchController = null
      requests.delete(controller)
      if (prefetching === following) prefetching = null
    }
  }
  // Best-effort refresh while the page's own timers run; a suspended page relies on the deployment link lifetime.
  function keepPrefetchFresh(track: TextbookTrack) {
    if (!continuous.value || loop.value || prefetching) return
    const following = followingOf(track)
    if (!following) return
    const entry = prefetched?.track === following ? prefetched : null
    // A link without downloaded audio retries the download while the current recording plays.
    if (entry && !entry.audioUrl && Date.now() - lastPrefetchAt >= PREFETCH_RETRY_MS) { void prefetchNext(track, true); return }
    if (entry?.audioUrl) return
    const remaining = entry ? entry.expiry - Date.now() : -Infinity
    if (remaining > PREFETCH_REFRESH_MS) return
    if (Date.now() - lastPrefetchAt < PREFETCH_RETRY_MS) return
    void prefetchNext(track, true)
  }
  // Waits briefly for an in-flight preparation of this recording while the transition is still wanted. A link alone
  // is not enough: while its audio is still downloading the boundary keeps waiting, so the switch can use the
  // network-free object URL when it arrives.
  function waitForPrefetch(track: TextbookTrack, timeout: number, stable: () => boolean) {
    return new Promise<void>(resolve => {
      const startedAt = Date.now()
      const settled = () => {
        const entry = prefetched?.track === track ? prefetched : null
        return !!entry?.audioUrl || prefetching !== track
      }
      const poll = async () => {
        if (!stable() || settled() || Date.now() - startedAt >= timeout) { resolve(); return }
        await sleep(PREFETCH_POLL_MS)
        poll()
      }
      void poll()
    })
  }
  // Inside the ended event: switch the same element to the prepared recording and play at once. The element is
  // never paused or cleared here, because a paused/cleared media element is what ends background playback on Android.
  function continueWith(following: TextbookTrack, source: { url: string, expiry: number, buffered: boolean }) {
    const audio = player
    if (!audio) return false
    const previousAudioUrl = currentAudioUrl
    prefetched = null; endSession()
    attempt++; playIntent++; linkRequest?.abort(); linkRequest = null; linkLoading.value = false; mediaMessage.value = ''; resumeAttempts = 0; resumeSuspended = false
    detach(audio); mediaToken++
    currentAudioUrl = source.buffered ? source.url : null
    selectedTrack.value = following; nodeId.value = following.nodeId; position.value = 0; duration.value = 0; wantsPlay = true; renewals = 0
    showMediaSession(following)
    session = newSession(following)
    attach(generation, studentId.value, attempt, following, { url: source.url, expiry: source.expiry }, true)
    revokeAudio(previousAudioUrl)
    syncMediaSession()
    return true
  }
  function attach(epoch: number, student: string, playbackAttempt: number, track: TextbookTrack, link: { url: string, expiry: number }, immediate: boolean) {
    const valid = () => current(epoch, student) && attempt === playbackAttempt && selectedTrack.value?.id === track.id
    const audio = shared.element ??= new Audio()
    player = audio; shared.inUse = true; const token = ++mediaToken; expiry = link.expiry; mediaLoading.value = true
    let metadataReady = false
    const active = () => valid() && player === audio && mediaToken === token
    const started = () => { if (session && session.durationMs === null && duration.value > 0) { session.durationMs = Math.round(duration.value * 1000); void report(session) }; playing.value = true; mediaMessage.value = ''; showMediaSession(track); syncMediaSession(); updatePositionState(); void prefetchNext(track) }
    const refused = (failure: unknown) => {
      wantsPlay = false; playing.value = false; mediaLoading.value = false
      mediaMessage.value = failure instanceof Error && failure.name === 'NotAllowedError'
        ? '点击「播放」开始收听' : '无法播放录音，请点击播放或重新选择录音'
      syncMediaSession()
    }
    const playCurrent = async () => {
      if (!active() || !wantsPlay || !metadataReady || (playing.value && !audio.paused)) return
      if (expiry <= Date.now()) { await renew(); return }
      const intent = playIntent
      try {
        await audio.play()
        if (!active() || intent !== playIntent) return
        if (!wantsPlay) { audio.pause(); return }
        started()
      } catch (failure) {
        if (!active() || !wantsPlay || intent !== playIntent) return
        refused(failure)
      }
    }
    const renew = async () => {
      if (!active()) return
      if (metadataReady && Number.isFinite(audio.currentTime)) position.value = audio.currentTime
      if (renewals++ >= 1) {
        wantsPlay = false; releaseMedia(); mediaMessage.value = '播放链接无法使用，请重新点击录音重试'; syncMediaSession(); return
      }
      releaseMedia(); mediaMessage.value = '正在重新获取播放链接…'; syncMediaSession()
      await beginLink(epoch, student, playbackAttempt, track)
    }
    audio.onloadedmetadata = () => {
      if (!active() || metadataReady) return
      metadataReady = true; mediaLoading.value = false
      if (Number.isFinite(audio.duration) && audio.duration > 0) duration.value = audio.duration
      seek(position.value); audio.playbackRate = speed.value; audio.loop = loop.value
      if (session?.track === track) { session.lastPosition = audio.currentTime; if (session.durationMs === null && duration.value > 0) session.durationMs = Math.round(duration.value * 1000) }
      updatePositionState()
      void playCurrent()
    }
    audio.ontimeupdate = () => {
      if (!active() || !metadataReady || !Number.isFinite(audio.currentTime)) return
      position.value = audio.currentTime; measure(audio); keepPrefetchFresh(track); updatePositionState()
    }
    audio.ondurationchange = () => { if (active() && Number.isFinite(audio.duration) && audio.duration > 0) duration.value = audio.duration }
    audio.onplay = () => {
      if (!active()) return
      resumeAttempts = 0; resumeSuspended = false
      if (session?.track === track && Number.isFinite(audio.currentTime)) {
        // Pressing play after an ended recording begins a new independent pass.
        if (session.completed) session = newSession(track)
        session.lastPosition = audio.currentTime
        if (session.durationMs === null && Number.isFinite(audio.duration) && audio.duration > 0) session.durationMs = Math.round(audio.duration * 1000)
        void report(session)
      }
      if (wantsPlay) { playing.value = true; syncMediaSession() } else audio.pause()
    }
    audio.onpause = () => {
      if (!active()) return
      measure(audio, true); playing.value = false; if (session) void report(session)
      // An interruption or system pause is not the student's pause: keep the intent and try to recover.
      if (wantsPlay && !audio.ended) scheduleResume()
      syncMediaSession()
    }
    audio.onseeking = () => {
      if (!active() || !session) return
      if (loop.value && audio.currentTime < session.lastPosition) measure(audio)
      else session.lastPosition = audio.currentTime
    }
    audio.onended = () => {
      if (!active()) return
      if (session?.track === track) { measure(audio, true); session.completed = true; void report(session) }
      position.value = duration.value
      // Keep the playing intent and the media session through the automatic switch. Pausing or clearing the element
      // here is what lets a backgrounded Android browser drop the notification and stop playback.
      if (!continuous.value || loop.value || !wantsPlay) { wantsPlay = false; playing.value = false; syncMediaSession(); return }
      playing.value = true
      syncMediaSession()
      void advance(track)
    }
    audio.onerror = () => {
      if (!active()) return
      if (audio.error?.code === 2) void renew()
      else { wantsPlay = false; releaseMedia(); mediaMessage.value = '录音格式或媒体暂不可用，请重新点击录音重试'; syncMediaSession() }
    }
    // Same-origin relay: the media request carries no Portal bearer and needs no CORS mode.
    audio.preload = 'metadata'; audio.playbackRate = speed.value; audio.loop = loop.value
    audio.src = link.url
    if (!immediate) { audio.load(); return }
    // play() also loads the new source; awaiting anything before it would let a locked phone suspend the page.
    const intent = playIntent
    Promise.resolve(audio.play()).then(() => {
      if (!active() || intent !== playIntent) return
      if (!wantsPlay) audio.pause(); else started()
    }, failure => { if (active() && wantsPlay && intent === playIntent) refused(failure) })
  }
  const newSession = (track: TextbookTrack, previous?: ListeningSession): ListeningSession => ({ id: newId(),
    visitId: previous?.visitId ?? visitId, studentId: previous?.studentId ?? studentId.value, documentId: previous?.documentId ?? documentId.value,
    scopeNodeId: previous?.scopeNodeId ?? (queueNodeId.value || nodeId.value), track, listenedMs: 0, maxPositionMs: 0, durationMs: null, completed: false, lastPosition: 0, reportedMs: 0,
    sending: false, again: false, coveredMs: 0, ranges: [], registered: false })
  async function startTrack(track: TextbookTrack) {
    if (!studentId.value || loading.value || !tracks.value.includes(track)) return
    // Duration is unknown until the media metadata arrives.
    endSession(); clearPlayback(); selectedTrack.value = track; nodeId.value = track.nodeId; position.value = 0; duration.value = 0
    session = newSession(track)
    wantsPlay = true; renewals = 0
    await beginLink(generation, studentId.value, attempt, track)
  }
  // Continuous playback walks the whole Unit queue and wraps from its last recording to its first. The element is
  // never torn down here: the next recording is prepared while the current one plays, and a backgrounded phone
  // gets a network-free switch whenever possible.
  async function advance(finished: TextbookTrack) {
    if (advancing) return
    const following = followingOf(finished)
    if (!following) { wantsPlay = false; playing.value = false; syncMediaSession(); return }
    const epoch = generation, student = studentId.value, playbackAttempt = attempt, intent = playIntent
    // Only this transition may switch. An explicit stop/play or a different recording bumps attempt/playIntent,
    // and the finished recording must still be the current one.
    const stable = () => current(epoch, student) && attempt === playbackAttempt && playIntent === intent
      && wantsPlay && !disposed && selectedTrack.value?.id === finished.id
    advancing = true
    try {
      if (prefetching === following) await waitForPrefetch(following, PREFETCH_WAIT_MS, stable)
      if (!stable()) return
      const ready = readySource(following)
      if (ready && continueWith(following, ready)) return
      await continueFetched(following, student, stable)
    } finally {
      advancing = false
    }
  }
  // Last-resort automatic switch: fetch the link in place, retrying with backoff only while this transition is wanted.
  async function continueFetched(following: TextbookTrack, student: string, stable: () => boolean) {
    mediaMessage.value = '正在续播…'
    for (const delay of CONTINUE_RETRY_MS) {
      if (!stable()) return
      if (delay) await sleep(delay)
      if (!stable()) return
      const ready = readySource(following)
      if (ready && continueWith(following, ready)) return
      const controller = new AbortController()
      linkRequest = controller; requests.add(controller); linkLoading.value = true; mediaMessage.value = '正在获取播放链接…'
      let switched = false
      try {
        const link = await fetchLink(following, student, controller)
        if (!stable() || controller.signal.aborted) return
        if (link.expiry > Date.now()) switched = continueWith(following, { url: link.url, expiry: link.expiry, buffered: false })
      } catch { /* Retry with backoff. */ }
      finally {
        requests.delete(controller)
        if (linkRequest === controller) { linkRequest = null; linkLoading.value = false }
      }
      if (switched) return
    }
    if (!stable()) return
    wantsPlay = false; playing.value = false; linkLoading.value = false; mediaMessage.value = '网络中断，播放已暂停；点击播放继续'
    syncMediaSession()
  }
  async function play() {
    const track = selectedTrack.value
    if (!track) return
    playIntent++; wantsPlay = true; mediaMessage.value = ''; resumeAttempts = 0; resumeSuspended = false; cancelResume()
    if (linkLoading.value || mediaLoading.value) return
    if (!player) { await startTrack(track); return }
    if (expiry <= Date.now()) {
      if (player.readyState && Number.isFinite(player.currentTime)) position.value = player.currentTime
      if (renewals++ >= 1) { pause(); releaseMedia(); mediaMessage.value = '播放链接已过期，请重新点击录音重试'; return }
      releaseMedia(); await beginLink(generation, studentId.value, attempt, track); return
    }
    const active = player, playbackAttempt = attempt, intent = playIntent, token = mediaToken
    try {
      await active.play()
      if (player !== active || mediaToken !== token || attempt !== playbackAttempt || intent !== playIntent || disposed) return
      if (!wantsPlay) active.pause()
      else { playing.value = true; showMediaSession(track); syncMediaSession(); void prefetchNext(track) }
    } catch (failure) {
      if (player !== active || mediaToken !== token || attempt !== playbackAttempt || intent !== playIntent || !wantsPlay) return
      pause(); mediaMessage.value = failure instanceof Error && failure.name === 'NotAllowedError'
        ? '浏览器阻止了播放，请点击播放重试' : '无法播放录音，请重新点击录音重试'
    }
  }
  // Lock-screen and headset controls; unsupported actions are skipped.
  const mediaSession = typeof navigator !== 'undefined' ? navigator.mediaSession : undefined
  function showMediaSession(track: TextbookTrack) {
    if (!mediaSession || typeof MediaMetadata === 'undefined') return
    mediaSession.metadata = new MediaMetadata({ title: audioTitle(track.fileName), artist: track.nodePath,
      album: documents.value.find(item => item.id === documentId.value)?.title ?? '' })
  }
  // Media Session state follows the playing intent, not the transient element state. A paused notification at a
  // recording boundary is exactly what lets a backgrounded Android browser drop the media session while the next
  // recording is being prepared.
  function syncMediaSession() {
    if (!mediaSession) return
    mediaSession.playbackState = !selectedTrack.value ? 'none' : playing.value || (wantsPlay && !resumeSuspended) ? 'playing' : 'paused'
  }
  function updatePositionState() {
    if (!mediaSession?.setPositionState || !player) return
    const now = Date.now()
    if (now - positionStateAt < POSITION_STATE_INTERVAL_MS) return
    positionStateAt = now
    const total = player.duration
    if (!Number.isFinite(total) || total <= 0 || !Number.isFinite(player.currentTime)) return
    try {
      mediaSession.setPositionState({ duration: total, playbackRate: player.playbackRate, position: Math.min(Math.max(player.currentTime, 0), total) })
    } catch { /* Unsupported position values are ignored. */ }
  }
  const mediaActions: [MediaSessionAction, MediaSessionActionHandler | null][] = [
    ['play', () => { void play() }], ['pause', () => pause()],
    ['previoustrack', () => { void adjacent(-1) }], ['nexttrack', () => { void adjacent(1) }],
    ['seekto', details => { if (typeof details.seekTime === 'number') seek(details.seekTime) }]]
  function bindMediaSession(bind: boolean) {
    for (const [action, handler] of mediaActions) {
      try { mediaSession?.setActionHandler(action, bind ? handler : null) } catch { /* Not supported by this browser. */ }
    }
  }
  bindMediaSession(true)
  watch(playing, syncMediaSession)

  // Previous/next walk the Unit queue in directory order and wrap at its ends; nothing crosses to another Unit.
  const trackIndex = computed(() => selectedTrack.value ? tracks.value.indexOf(selectedTrack.value) : -1)
  const canPrevious = computed(() => trackIndex.value >= 0 && tracks.value.length > 1)
  const canNext = computed(() => trackIndex.value >= 0 && tracks.value.length > 1)
  async function adjacent(offset: -1 | 1) {
    if (loading.value || (offset === -1 ? !canPrevious.value : !canNext.value)) return
    await startTrack(tracks.value[(trackIndex.value + offset + tracks.value.length) % tracks.value.length]!)
  }
  watch(studentId, () => { endSession(); visitId = newId(); speed.value = 1; loop.value = false; continuous.value = true; void loadDocuments() }, { immediate: true, flush: 'sync' })
  onUnmounted(() => {
    if (typeof document !== 'undefined') {
      document.removeEventListener('visibilitychange', onVisibility)
      ;(document.removeEventListener as (type: string, listener: EventListener) => void)('resume', onLifecycleResume)
    }
    if (typeof window !== 'undefined') {
      window.removeEventListener('pagehide', onPageHide)
      window.removeEventListener('pageshow', onPageShow)
    }
    bindMediaSession(false)
    if (mediaSession) { mediaSession.metadata = null; mediaSession.playbackState = 'none' }
    cancelResume(); prefetchController?.abort(); prefetchController = null
    endSession(true); disposed = true; invalidate(); documents.value = []; structure.value = []; tracks.value = []; documentId.value = ''; nodeId.value = ''
    const audio = shared.element
    shared.element = null; shared.unlocked = false; shared.inUse = false
    audio?.pause(); audio?.removeAttribute('src'); audio?.load()
  })
  return { studentId, documents, structure, outline, audioNodes, selectedNode, documentId, nodeId, queueNodeId, tracks, loading, ready, error,
    selectedTrack, linkLoading, mediaLoading, playing, position, duration, speed, speeds, loop, continuous, mediaMessage, canPrevious, canNext,
    loadDocuments, selectDocument, selectNode, retryCatalog, rememberChoice, unlock: unlockTextbookAudio, startTrack, play, pause, stop, seek, setSpeed, setLoop, setContinuous,
    previous: () => adjacent(-1), next: () => adjacent(1) }
}
