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
  // The next recording's link, fetched while the current one plays, so a locked phone can switch without waiting on the network.
  let prefetched: { track: TextbookTrack, url: string, expiry: number } | null = null, prefetching: TextbookTrack | null = null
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
    if (json?.success !== true || !Object.prototype.hasOwnProperty.call(json, 'data')) throw new AudioRequestError(503)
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
  const onHidden = () => { if (typeof document === 'undefined' || document.visibilityState === 'hidden') onPageHide() }
  if (typeof document !== 'undefined') document.addEventListener('visibilitychange', onHidden)
  if (typeof window !== 'undefined') window.addEventListener('pagehide', onPageHide)

  // Invalidate callbacks before pause/load can dispatch more media events; the element itself is kept.
  function detach(audio: HTMLAudioElement) {
    audio.onloadedmetadata = audio.ontimeupdate = audio.ondurationchange = audio.onplay = audio.onpause = audio.onended = audio.onerror = audio.onseeking = null
  }
  function releaseMedia() {
    const old = player
    player = null; shared.inUse = false; mediaToken++; expiry = 0; mediaLoading.value = false; playing.value = false
    if (!old) return
    detach(old); old.pause(); old.removeAttribute('src'); old.load()
  }
  function clearPlayback() {
    attempt++; playIntent++; wantsPlay = false
    linkRequest?.abort(); linkRequest = null
    releaseMedia(); linkLoading.value = false; mediaMessage.value = ''
  }
  function invalidate() {
    endSession(); prefetched = null; prefetching = null; lastPrefetchAt = 0
    generation++
    requests.forEach(controller => controller.abort()); requests.clear()
    clearPlayback(); selectedTrack.value = null; position.value = 0; duration.value = 0
    queueNodeId.value = ''; loading.value = null; ready.value = false; error.value = ''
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
        || ![item.subject, item.grade].every(value => value === null || typeof value === 'string'))) throw new AudioRequestError(503)
      // Keep the server's title order.
      documents.value = data.items; ready.value = true
    })
    if (loaded) await resume()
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
          || !text(item.fileName) || !text(item.contentType) || !count(item.sizeBytes, 1)))) throw new AudioRequestError(503)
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
    playIntent++; wantsPlay = false; playing.value = false
    if (player?.readyState && Number.isFinite(player.currentTime)) position.value = player.currentTime
    if (player) measure(player)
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
  const linkPath = (track: TextbookTrack, student: string) =>
    `/api/textbook-audio/nodes/${encodeURIComponent(track.nodeId)}/audio/${encodeURIComponent(track.id)}/playback?studentId=${encodeURIComponent(student)}`
  async function fetchLink(track: TextbookTrack, student: string, controller: AbortController) {
    const data = await request<TextbookPlayback>(linkPath(track, student), controller)
    if (data?.audioId !== track.id || !validLink(track, data.url)
      || typeof data.expiresAt !== 'string' || !/^\d{4}-\d{2}-\d{2}T\d{2}:\d{2}:\d{2}(?:\.\d+)?(?:Z|\+00:00)$/.test(data.expiresAt)
      || !Number.isFinite(Date.parse(data.expiresAt))
      || new Date(data.expiresAt).toISOString().slice(0, 19) !== data.expiresAt.slice(0, 19)) throw new AudioRequestError(503)
    return { url: data.url, expiry: Date.parse(data.expiresAt) }
  }
  async function beginLink(epoch: number, student: string, playbackAttempt: number, track: TextbookTrack) {
    const valid = () => current(epoch, student) && attempt === playbackAttempt && selectedTrack.value?.id === track.id
    const ready = prefetched?.track === track && prefetched.expiry - Date.now() > PREFETCH_MARGIN_MS ? prefetched : null
    if (ready) { prefetched = null; attach(epoch, student, playbackAttempt, track, ready, false); return }
    const controller = new AbortController()
    linkRequest = controller; requests.add(controller); linkLoading.value = true
    try {
      const link = await fetchLink(track, student, controller)
      if (!valid() || controller.signal.aborted) return
      if (link.expiry <= Date.now()) {
        if (renewals++ >= 1) throw new AudioRequestError(503)
        await beginLink(epoch, student, playbackAttempt, track)
        return
      }
      attach(epoch, student, playbackAttempt, track, link, false)
    } catch (failure) {
      if (valid() && !controller.signal.aborted) { wantsPlay = false; releaseMedia(); mediaMessage.value = message(failure) }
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
  // Fetches the following recording's link while this one plays; failures leave the normal path in place.
  // `replace` refreshes a prefetched link that is about to expire; a failed refresh keeps the old one.
  async function prefetchNext(track: TextbookTrack, replace = false) {
    const following = followingOf(track)
    if (!following || prefetching === following) return
    if (!replace && prefetched?.track === following && prefetched.expiry - Date.now() > PREFETCH_MARGIN_MS) return
    const epoch = generation, student = studentId.value, controller = new AbortController()
    prefetching = following; lastPrefetchAt = Date.now(); requests.add(controller)
    try {
      const link = await fetchLink(following, student, controller)
      if (current(epoch, student) && !controller.signal.aborted && tracks.value.includes(following)) prefetched = { track: following, ...link }
    } catch { /* A still-usable prefetched link is kept; otherwise the next recording fetches its own when it starts. */ }
    finally {
      requests.delete(controller)
      if (prefetching === following) prefetching = null
    }
  }
  // Best-effort refresh while the page's own timers run; a suspended page relies on the deployment link lifetime.
  function keepPrefetchFresh(track: TextbookTrack) {
    if (!continuous.value || loop.value || prefetching) return
    const following = followingOf(track)
    if (!following) return
    const remaining = prefetched?.track === following ? prefetched.expiry - Date.now() : -Infinity
    if (remaining > PREFETCH_REFRESH_MS) return
    if (Date.now() - lastPrefetchAt < PREFETCH_RETRY_MS) return
    void prefetchNext(track, true)
  }
  // Inside the ended event: switch the same element to the prefetched recording and play at once, with nothing awaited first.
  function continueWith(following: TextbookTrack, link: { url: string, expiry: number }) {
    const audio = player
    if (!audio) return false
    prefetched = null; endSession()
    attempt++; playIntent++; linkRequest?.abort(); linkRequest = null; linkLoading.value = false; mediaMessage.value = ''
    detach(audio); mediaToken++
    selectedTrack.value = following; nodeId.value = following.nodeId; position.value = 0; duration.value = 0; wantsPlay = true; renewals = 0
    session = newSession(following)
    attach(generation, studentId.value, attempt, following, link, true)
    return true
  }
  function attach(epoch: number, student: string, playbackAttempt: number, track: TextbookTrack, link: { url: string, expiry: number }, immediate: boolean) {
    const valid = () => current(epoch, student) && attempt === playbackAttempt && selectedTrack.value?.id === track.id
    const audio = shared.element ??= new Audio()
    player = audio; shared.inUse = true; const token = ++mediaToken; expiry = link.expiry; mediaLoading.value = true
    let metadataReady = false
    const active = () => valid() && player === audio && mediaToken === token
    const started = () => { if (session && session.durationMs === null && duration.value > 0) { session.durationMs = Math.round(duration.value * 1000); void report(session) }; playing.value = true; mediaMessage.value = ''; showMediaSession(track); void prefetchNext(track) }
    const refused = (failure: unknown) => {
      wantsPlay = false; playing.value = false; mediaLoading.value = false
      mediaMessage.value = failure instanceof Error && failure.name === 'NotAllowedError'
        ? '点击「播放」开始收听' : '无法播放录音，请点击播放或重新选择录音'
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
      if (session?.track === track) { session.lastPosition = audio.currentTime; if (session.durationMs === null && duration.value > 0) session.durationMs = Math.round(duration.value * 1000) }
      void playCurrent()
    }
    audio.ontimeupdate = () => {
      if (!active() || !metadataReady || !Number.isFinite(audio.currentTime)) return
      position.value = audio.currentTime; measure(audio); keepPrefetchFresh(track)
    }
    audio.ondurationchange = () => { if (active() && Number.isFinite(audio.duration) && audio.duration > 0) duration.value = audio.duration }
    audio.onplay = () => {
      if (!active()) return
      if (session?.track === track && Number.isFinite(audio.currentTime)) {
        // Pressing play after an ended recording begins a new independent pass.
        if (session.completed) session = newSession(track)
        session.lastPosition = audio.currentTime
        if (session.durationMs === null && Number.isFinite(audio.duration) && audio.duration > 0) session.durationMs = Math.round(audio.duration * 1000)
        void report(session)
      }
      if (wantsPlay) playing.value = true; else audio.pause()
    }
    audio.onpause = () => { if (active()) { measure(audio, true); playing.value = false; if (session) void report(session) } }
    audio.onseeking = () => {
      if (!active() || !session) return
      if (loop.value && audio.currentTime < session.lastPosition) measure(audio)
      else session.lastPosition = audio.currentTime
    }
    audio.onended = () => {
      if (!active()) return
      wantsPlay = false; playing.value = false; position.value = duration.value
      if (session?.track === track) { measure(audio, true); session.completed = true; void report(session) }
      if (!continuous.value || loop.value) return
      const following = followingOf(track)
      const ready = following && prefetched?.track === following && prefetched.expiry - Date.now() > PREFETCH_MARGIN_MS ? prefetched : null
      if (!(following && ready && continueWith(following, ready))) void advance(track)
    }
    audio.onerror = () => {
      if (!active()) return
      if (audio.error?.code === 2) void renew()
      else { wantsPlay = false; releaseMedia(); mediaMessage.value = '录音格式或媒体暂不可用，请重新点击录音重试' }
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
  // Continuous playback walks the whole Unit queue and wraps from its last recording to its first.
  // A covering queue always yields a following recording; this runs from the ended fallback.
  async function advance(finished: TextbookTrack) {
    const following = followingOf(finished)
    if (following) await startTrack(following)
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
      else { playing.value = true; showMediaSession(track); void prefetchNext(track) }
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
  watch(playing, value => { if (mediaSession) mediaSession.playbackState = value ? 'playing' : selectedTrack.value ? 'paused' : 'none' })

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
    if (typeof document !== 'undefined') document.removeEventListener('visibilitychange', onHidden)
    if (typeof window !== 'undefined') window.removeEventListener('pagehide', onPageHide)
    bindMediaSession(false)
    if (mediaSession) { mediaSession.metadata = null; mediaSession.playbackState = 'none' }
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
