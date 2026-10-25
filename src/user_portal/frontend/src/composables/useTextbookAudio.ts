import { computed, onUnmounted, ref, watch } from 'vue'
import { useAuth } from './useAuth'
import type { TextbookDocument, TextbookNodeAudio, TextbookPlayback, TextbookStructureNode, TextbookTrack } from '../types/textbookAudio'

class AudioRequestError extends Error {
  constructor(public status: number) { super('Textbook audio request failed') }
}

type Stage = 'documents' | 'structure' | 'audio'
const text = (value: unknown) => typeof value === 'string' && value.trim().length > 0
const count = (value: unknown, minimum = 0) => Number.isInteger(value) && (value as number) >= minimum

/** File name without its extension; a name that is only an extension stays as it is. */
export function audioTitle(fileName: string) {
  const title = fileName.replace(/\.[^./\\]+$/, '')
  return title.trim() ? title : fileName
}

/** A few milliseconds of 8-bit silence, played inside a tap so iOS lets the same element play later tracks. */
function silentWav() {
  const samples = 100, bytes = new Uint8Array(44 + samples), view = new DataView(bytes.buffer)
  const ascii = (offset: number, value: string) => [...value].forEach((c, i) => view.setUint8(offset + i, c.charCodeAt(0)))
  ascii(0, 'RIFF'); view.setUint32(4, 36 + samples, true); ascii(8, 'WAVEfmt '); view.setUint32(16, 16, true)
  view.setUint16(20, 1, true); view.setUint16(22, 1, true); view.setUint32(24, 8000, true); view.setUint32(28, 8000, true)
  view.setUint16(32, 1, true); view.setUint16(34, 8, true); ascii(36, 'data'); view.setUint32(40, samples, true)
  bytes.fill(128, 44)
  return 'data:audio/wav;base64,' + btoa(String.fromCharCode(...bytes))
}

/** Version 4 UUID; plain-HTTP deployments have no crypto.randomUUID. */
function newId() {
  const source = globalThis.crypto
  if (source && typeof source.randomUUID === 'function') return source.randomUUID()
  const bytes = new Uint8Array(16)
  if (source && typeof source.getRandomValues === 'function') source.getRandomValues(bytes)
  else bytes.forEach((_, i) => { bytes[i] = Math.floor(Math.random() * 256) })
  bytes[6] = (bytes[6]! & 0x0f) | 0x40
  bytes[8] = (bytes[8]! & 0x3f) | 0x80
  const hex = Array.from(bytes, byte => byte.toString(16).padStart(2, '0')).join('')
  return `${hex.slice(0, 8)}-${hex.slice(8, 12)}-${hex.slice(12, 16)}-${hex.slice(16, 20)}-${hex.slice(20)}`
}

/** Listening of one recording in one visit (ADR-0022); the server keeps the cumulative maximum. */
interface ListeningSession {
  id: string, visitId: string, studentId: string, documentId: string, scopeNodeId: string, track: TextbookTrack
  listenedMs: number, maxPositionMs: number, durationMs: number | null, completed: boolean
  lastPosition: number, reportedMs: number, sending: boolean, again: boolean
}
/** Periodic report interval of actually played time; pauses, track changes and leaving report at once. */
const REPORT_INTERVAL_MS = 30_000

export function useTextbookAudio() {
  const { isLoggedIn, selectedStudent, apiFetch } = useAuth()
  const studentId = computed(() => isLoggedIn.value ? selectedStudent.value?.id ?? '' : '')
  const documents = ref<TextbookDocument[]>([]), structure = ref<TextbookStructureNode[]>([])
  const documentId = ref(''), nodeId = ref(''), tracks = ref<TextbookTrack[]>([])
  const loading = ref<Stage | null>(null), ready = ref(false)
  const error = ref(''), mediaMessage = ref(''), selectedTrack = ref<TextbookTrack | null>(null)
  const linkLoading = ref(false), mediaLoading = ref(false), playing = ref(false)
  const position = ref(0), duration = ref(0), speed = ref(1), loop = ref(false), continuous = ref(true)
  const speeds = [0.75, 1, 1.25, 1.5, 2]
  let generation = 0, attempt = 0, playIntent = 0, disposed = false, wantsPlay = false, renewals = 0, mediaToken = 0, unlocked = false
  // One element for the whole session: iOS only lets an element that was started by a tap play later tracks by itself.
  let element: HTMLAudioElement | null = null, player: HTMLAudioElement | null = null, linkRequest: AbortController | null = null, expiry = 0
  let failedStage: Stage = 'documents'
  const requests = new Set<AbortController>()
  // One visit is one stay in 听课文 for one student; a student switch starts another.
  let visitId = newId(), session: ListeningSession | null = null
  const current = (epoch: number, student: string) => !disposed && generation === epoch && studentId.value === student
  const message = (failure: unknown) => failure instanceof AudioRequestError ? (
    failure.status === 401 ? '登录已过期，请重新登录' :
    failure.status === 403 ? '无权访问该学生的课文录音，请重新选择学生' :
    failure.status === 404 ? '教材、课文或录音已下架或不存在，请重新选择' :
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

  async function request<T>(path: string, controller: AbortController): Promise<T> {
    const response = await apiFetch(path, { signal: controller.signal, cache: 'no-store' })
    if (!response.ok) throw new AudioRequestError(response.status)
    const json = await response.json()
    if (json?.success !== true || !Object.prototype.hasOwnProperty.call(json, 'data')) throw new AudioRequestError(503)
    return json.data as T
  }

  // Reports never block playback; a failure is retried by the next report of the same session.
  async function report(target: ListeningSession, keepalive = false) {
    if (target.listenedMs <= 0) return
    if (target.sending && !keepalive) { target.again = true; return }
    target.sending = true; target.again = false; target.reportedMs = target.listenedMs
    const body = JSON.stringify({ visitId: target.visitId, documentId: target.documentId, scopeNodeId: target.scopeNodeId, nodeId: target.track.nodeId,
      audioId: target.track.id, listenedMs: Math.round(target.listenedMs), maxPositionMs: Math.round(target.maxPositionMs),
      durationMs: target.durationMs, completed: target.completed })
    try {
      await apiFetch(`/api/textbook-audio/listening/${encodeURIComponent(target.id)}?studentId=${encodeURIComponent(target.studentId)}`,
        { method: 'PUT', body, keepalive, cache: 'no-store' })
    } catch { /* The next report carries the same cumulative values. */ }
    finally {
      target.sending = false
      if (target.again) void report(target)
    }
  }
  function endSession(keepalive = false) {
    const ended = session
    session = null
    if (ended) void report(ended, keepalive)
  }
  // Counts only time the media actually advanced while playing; seeks, stalls and pauses add nothing.
  function measure(audio: HTMLAudioElement) {
    const target = session
    if (!target || target.track !== selectedTrack.value || !Number.isFinite(audio.currentTime)) return
    const delta = audio.currentTime - target.lastPosition
    target.lastPosition = audio.currentTime
    if (!audio.paused && delta > 0 && delta <= 2 * Math.max(audio.playbackRate, 1)) target.listenedMs += delta / (audio.playbackRate || 1) * 1000
    target.maxPositionMs = Math.max(target.maxPositionMs, audio.currentTime * 1000)
    if (target.listenedMs > 0 && (target.reportedMs === 0 || target.listenedMs - target.reportedMs >= REPORT_INTERVAL_MS)) void report(target)
  }
  const onHidden = () => { if (typeof document === 'undefined' || document.visibilityState === 'hidden') { const target = session; if (target) void report(target, true) } }
  if (typeof document !== 'undefined') document.addEventListener('visibilitychange', onHidden)
  if (typeof window !== 'undefined') window.addEventListener('pagehide', onHidden)

  // Invalidate callbacks before pause/load can dispatch more media events; the element itself is kept.
  function releaseMedia() {
    const old = player
    player = null; mediaToken++; expiry = 0; mediaLoading.value = false; playing.value = false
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
    endSession()
    generation++
    requests.forEach(controller => controller.abort()); requests.clear()
    clearPlayback(); selectedTrack.value = null; position.value = 0; duration.value = 0
    loading.value = null; ready.value = false; error.value = ''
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
  async function loadDocuments() {
    invalidate(); documents.value = []; structure.value = []; tracks.value = []; documentId.value = ''; nodeId.value = ''
    await catalog<{ items: TextbookDocument[] }>('documents', [`/api/textbook-audio/documents${query()}`], ([data]) => {
      if (!Array.isArray(data?.items) || data.items.some(item => !text(item?.id) || !text(item.title) || !count(item.audioCount, 1)
        || ![item.subject, item.grade].every(value => value === null || typeof value === 'string'))) throw new AudioRequestError(503)
      // Keep the server's title order.
      documents.value = data.items; ready.value = true
    })
  }
  function validTree(nodes: unknown, depth: number): nodes is TextbookStructureNode[] {
    return depth <= 50 && Array.isArray(nodes) && nodes.every(node => text(node?.id) && text(node.levelName) && text(node.name) && text(node.path)
      && count(node.audioCount) && validTree(node.children, depth + 1))
  }
  async function selectDocument(id: string) {
    invalidate(); documentId.value = id; nodeId.value = ''; structure.value = []; tracks.value = []
    if (!id) { ready.value = true; return }
    await catalog<{ documentId: string, nodes: TextbookStructureNode[] }>('structure', [`/api/textbook-audio/documents/${encodeURIComponent(id)}/structure${query()}`], ([data]) => {
      if (data?.documentId !== id || !validTree(data.nodes, 1)) throw new AudioRequestError(503)
      structure.value = data.nodes; ready.value = true
    })
  }
  /**
   * Selects a Unit, Section or any other node and loads its own audio followed by its descendants' audio.
   * With `autoplay` (on while continuous playback is on), playback starts at `start`: an index, or a function choosing one.
   */
  async function selectNode(id: string, autoplay = continuous.value, start: number | ((list: TextbookTrack[]) => number) = 0) {
    const node = outline.value.find(row => row.node.id === id)?.node
    if (!node || !documentId.value) return false
    invalidate(); nodeId.value = node.id; tracks.value = []
    const sources = members(node)
    const loaded = await catalog<{ nodeId: string, items: TextbookNodeAudio[] }>('audio',
      sources.map(source => `/api/textbook-audio/nodes/${encodeURIComponent(source.id)}/audio${query()}`), lists => {
        if (lists.some((data, index) => data?.nodeId !== sources[index]!.id || !Array.isArray(data.items) || data.items.some(item => !text(item?.id)
          || !text(item.fileName) || !text(item.contentType) || !count(item.sizeBytes, 1)))) throw new AudioRequestError(503)
        // Keep the server's order within each node; never sort by file name.
        tracks.value = lists.flatMap((data, index) => data.items.map(item => ({ id: item.id, fileName: item.fileName, contentType: item.contentType,
          sizeBytes: item.sizeBytes, nodeId: sources[index]!.id, nodeName: sources[index]!.name, nodePath: sources[index]!.path })))
        ready.value = true
      })
    if (loaded && autoplay && tracks.value.length) {
      const index = typeof start === 'function' ? start(tracks.value) : start
      const track = tracks.value[index]
      if (track) await startTrack(track)
    }
    return loaded
  }
  async function retryCatalog() {
    if (failedStage === 'documents') await loadDocuments()
    else if (failedStage === 'structure') await selectDocument(documentId.value)
    else await selectNode(nodeId.value)
  }

  /** Call synchronously inside the tap that selects a node or track, before any request is awaited. */
  function unlock() {
    if (unlocked || player || typeof Audio === 'undefined') return
    const audio = element ??= new Audio()
    unlocked = true
    audio.src = silentWav()
    Promise.resolve(audio.play()).then(() => { if (!player) audio.pause() }, () => { unlocked = false })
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
    if (session) void report(session)
  }
  function stop() {
    endSession(); clearPlayback(); position.value = 0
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
  async function beginLink(epoch: number, student: string, playbackAttempt: number, track: TextbookTrack) {
    const valid = () => current(epoch, student) && attempt === playbackAttempt && selectedTrack.value?.id === track.id
    const controller = new AbortController()
    linkRequest = controller; requests.add(controller); linkLoading.value = true
    try {
      const data = await request<TextbookPlayback>(`/api/textbook-audio/nodes/${encodeURIComponent(track.nodeId)}/audio/${encodeURIComponent(track.id)}/playback?studentId=${encodeURIComponent(student)}`, controller)
      if (!valid() || controller.signal.aborted) return
      if (data?.audioId !== track.id || !validLink(track, data.url)
        || typeof data.expiresAt !== 'string' || !/^\d{4}-\d{2}-\d{2}T\d{2}:\d{2}:\d{2}(?:\.\d+)?(?:Z|\+00:00)$/.test(data.expiresAt)
        || !Number.isFinite(Date.parse(data.expiresAt))
        || new Date(data.expiresAt).toISOString().slice(0, 19) !== data.expiresAt.slice(0, 19)) throw new AudioRequestError(503)
      if (Date.parse(data.expiresAt) <= Date.now()) {
        if (renewals++ >= 1) throw new AudioRequestError(503)
        await beginLink(epoch, student, playbackAttempt, track)
        return
      }
      const audio = element ??= new Audio()
      player = audio; const token = ++mediaToken; expiry = Date.parse(data.expiresAt); mediaLoading.value = true
      let metadataReady = false
      const active = () => valid() && player === audio && mediaToken === token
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
        if (session?.track === track) { session.lastPosition = audio.currentTime; if (duration.value > 0) session.durationMs = Math.round(duration.value * 1000) }
        void playCurrent()
      }
      audio.ontimeupdate = () => {
        if (!active() || !metadataReady || !Number.isFinite(audio.currentTime)) return
        position.value = audio.currentTime; measure(audio)
      }
      audio.ondurationchange = () => { if (active() && Number.isFinite(audio.duration) && audio.duration > 0) duration.value = audio.duration }
      audio.onplay = () => {
        if (!active()) return
        if (session?.track === track && Number.isFinite(audio.currentTime)) session.lastPosition = audio.currentTime
        if (wantsPlay) playing.value = true; else audio.pause()
      }
      audio.onpause = () => { if (active()) playing.value = false }
      audio.onended = () => {
        if (!active()) return
        wantsPlay = false; playing.value = false; position.value = duration.value
        if (session?.track === track) { measure(audio); session.completed = true; void report(session) }
        if (continuous.value) void advance(track)
      }
      audio.onerror = () => {
        if (!active()) return
        if (audio.error?.code === 2) void renew()
        else { wantsPlay = false; releaseMedia(); mediaMessage.value = '录音格式或媒体暂不可用，请重新点击录音重试' }
      }
      // Same-origin relay: the media request carries no Portal bearer and needs no CORS mode.
      audio.preload = 'metadata'; audio.playbackRate = speed.value; audio.loop = loop.value
      audio.src = data.url; audio.load()
    } catch (failure) {
      if (valid() && !controller.signal.aborted) { wantsPlay = false; releaseMedia(); mediaMessage.value = message(failure) }
    } finally {
      requests.delete(controller)
      if (valid() && linkRequest === controller) { linkRequest = null; linkLoading.value = false }
    }
  }
  async function startTrack(track: TextbookTrack) {
    if (!studentId.value || loading.value || !tracks.value.includes(track)) return
    // Duration is unknown until the media metadata arrives.
    endSession(); clearPlayback(); selectedTrack.value = track; position.value = 0; duration.value = 0
    session = { id: newId(), visitId, studentId: studentId.value, documentId: documentId.value, scopeNodeId: nodeId.value, track,
      listenedMs: 0, maxPositionMs: 0, durationMs: null, completed: false, lastPosition: 0, reportedMs: 0, sending: false, again: false }
    wantsPlay = true; renewals = 0
    await beginLink(generation, studentId.value, attempt, track)
  }
  // Continuous playback stays inside the selected node; the last recording ends the run.
  async function advance(finished: TextbookTrack) {
    const index = tracks.value.indexOf(finished)
    const following = index >= 0 ? tracks.value[index + 1] : undefined
    if (following) await startTrack(following)
    else if (index >= 0) mediaMessage.value = '这篇课文的录音已全部播完'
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
    const active = player, playbackAttempt = attempt, intent = playIntent, token = mediaToken
    try {
      await active.play()
      if (player !== active || mediaToken !== token || attempt !== playbackAttempt || intent !== playIntent || disposed) return
      if (!wantsPlay) active.pause()
      else playing.value = true
    } catch (failure) {
      if (player !== active || mediaToken !== token || attempt !== playbackAttempt || intent !== playIntent || !wantsPlay) return
      pause(); mediaMessage.value = failure instanceof Error && failure.name === 'NotAllowedError'
        ? '浏览器阻止了播放，请点击播放重试' : '无法播放录音，请重新点击录音重试'
    }
  }
  // Previous/next move through the selected node's playlist, then to the neighbouring nodes in directory order.
  const trackIndex = computed(() => selectedTrack.value ? tracks.value.indexOf(selectedTrack.value) : -1)
  const scopeRange = computed(() => {
    const node = selectedNode.value, own = node ? members(node) : []
    return own.length ? [audioNodes.value.indexOf(own[0]!), audioNodes.value.indexOf(own[own.length - 1]!)] as const : [-1, -1] as const
  })
  const canPrevious = computed(() => trackIndex.value >= 0 && (trackIndex.value > 0 || scopeRange.value[0] > 0))
  const canNext = computed(() => trackIndex.value >= 0 && (trackIndex.value < tracks.value.length - 1
    || (scopeRange.value[1] >= 0 && scopeRange.value[1] < audioNodes.value.length - 1)))
  async function adjacent(offset: -1 | 1) {
    if (loading.value || (offset === -1 ? !canPrevious.value : !canNext.value)) return
    const index = trackIndex.value + offset
    if (index >= 0 && index < tracks.value.length) { await startTrack(tracks.value[index]!); return }
    const node = audioNodes.value[offset === 1 ? scopeRange.value[1] + 1 : scopeRange.value[0] - 1]
    // Going back lands on the neighbour's own last recording, the one just before the current node in directory order.
    if (node) await selectNode(node.id, true, offset === 1 ? 0 : list => list.map(track => track.nodeId).lastIndexOf(node.id))
  }
  watch(studentId, () => { endSession(); visitId = newId(); speed.value = 1; loop.value = false; continuous.value = true; void loadDocuments() }, { immediate: true, flush: 'sync' })
  onUnmounted(() => {
    if (typeof document !== 'undefined') document.removeEventListener('visibilitychange', onHidden)
    if (typeof window !== 'undefined') window.removeEventListener('pagehide', onHidden)
    endSession(true); disposed = true; invalidate(); documents.value = []; structure.value = []; tracks.value = []; documentId.value = ''; nodeId.value = ''
    element?.pause(); element?.removeAttribute('src'); element?.load(); element = null
  })
  return { studentId, documents, structure, outline, audioNodes, selectedNode, documentId, nodeId, tracks, loading, ready, error,
    selectedTrack, linkLoading, mediaLoading, playing, position, duration, speed, speeds, loop, continuous, mediaMessage, canPrevious, canNext,
    loadDocuments, selectDocument, selectNode, retryCatalog, unlock, startTrack, play, pause, stop, seek, setSpeed, setLoop, setContinuous,
    previous: () => adjacent(-1), next: () => adjacent(1) }
}
