<template>
  <section class="textbook-audio" aria-label="听课文">
    <header>
      <h2>听课文</h2>
      <p>选好教材和单元就会按单元循环连播；也可以从任意 Section 或单条开始，播完自动接本单元下一条。下次进来接着播放上次选的单元。</p>
    </header>
    <p v-if="!studentId" class="audio-hint">请先选择关联学生</p>
    <template v-else>
      <div v-if="selectedNode && !pickerOpen" ref="summaryBar" class="outline-summary">
        <span class="summary-icon" aria-hidden="true" v-html="bookIcon"></span>
        <span class="summary-copy"><small>{{ currentDocument?.title }}</small>{{ selectedNode.path }}</span>
        <button type="button" :aria-expanded="pickerOpen" @click="pickerOpen = true">更换</button>
      </div>
      <div v-show="!selectedNode || pickerOpen" class="audio-picker">
        <div v-if="documents.length" class="picker-step">
          <h3 class="step-label">选择教材</h3>
          <div class="book-list" role="radiogroup" aria-label="教材">
            <button v-for="item in documents" :key="item.id" type="button" role="radio" class="book-card" :class="{ selected: documentId === item.id }"
              :aria-checked="documentId === item.id" :data-document-id="item.id" :disabled="loading === 'documents'" @click="chooseDocument(item.id)">
              <span class="book-icon" aria-hidden="true" v-html="bookIcon"></span>
              <span class="book-copy"><strong>{{ item.title }}</strong><small>{{ bookFacts(item) }}</small></span>
            </button>
          </div>
        </div>
        <div v-if="documentId && structure.length" class="picker-step">
          <h3 class="step-label">选择单元<small>点单元循环连播整个单元；点 Section 或单条从那里开始，播完继续本单元后面的录音</small></h3>
          <nav class="lesson-picker" aria-label="课文目录">
            <div v-for="unit in structure" :key="unit.id" class="unit-card" :class="{ current: chainIds.has(unit.id) }">
              <button type="button" class="lesson-node unit-head" :class="{ selected: nodeId === unit.id }" :aria-pressed="nodeId === unit.id" :title="unit.path" @click="chooseNode(unit.id)">
                <span class="lesson-name"><strong>{{ label(unit.name).head }}</strong><small v-if="label(unit.name).rest">{{ label(unit.name).rest }}</small></span>
                <span class="lesson-count">{{ totals.get(unit.id) }} 条</span>
              </button>
              <div v-if="unit.children.length" class="unit-sections">
                <button v-for="row in descendants(unit)" :key="row.node.id" type="button" class="lesson-node chip" :class="{ selected: nodeId === row.node.id }"
                  :style="{ '--depth': row.depth }" :aria-pressed="nodeId === row.node.id" :title="row.node.path" @click="chooseNode(row.node.id)">
                  <span class="lesson-name">{{ row.node.name }}</span><span class="lesson-count">{{ totals.get(row.node.id) }}</span>
                </button>
              </div>
            </div>
          </nav>
        </div>
      </div>
      <div v-if="error" class="audio-error" role="alert">
        <p>{{ error }}</p><button type="button" @click="retryCatalog">重试目录</button>
      </div>
      <p v-else-if="loading === 'documents' || loading === 'structure'" role="status" class="audio-hint">{{ loading === 'documents' ? '正在加载教材…' : '正在加载课文目录…' }}</p>
      <template v-else-if="ready || loading === 'audio'">
        <p v-if="!documents.length" class="audio-hint">暂无带录音的教材</p>
        <p v-else-if="!documentId" class="audio-hint">请选择一本教材开始浏览</p>
        <p v-else-if="!audioNodes.length" class="audio-hint">这本教材暂无录音，请选择其他教材</p>
        <div v-else class="audio-list">
          <p v-if="loading === 'audio'" role="status" class="audio-hint">正在加载录音…</p>
          <p v-else-if="!selectedNode" class="audio-hint">请选择一个单元开始收听</p>
          <template v-else>
            <p v-if="!tracks.length" class="audio-hint">这篇课文暂无录音，可选择其他课文</p>
            <ol v-else class="audio-tracks" aria-label="课文录音">
              <li v-for="(track, index) in tracks" :key="track.id">
                <button type="button" class="audio-track" :class="{ selected: selectedTrack?.id === track.id }" :aria-pressed="selectedTrack?.id === track.id" :aria-label="`播放 ${audioTitle(track.fileName)}`" @click="chooseTrack(track)">
                  <span class="track-number" aria-hidden="true">{{ index + 1 }}</span>
                  <span class="track-copy"><strong>{{ audioTitle(track.fileName) }}</strong><small v-if="track.nodeId !== queueNodeId">{{ track.nodeName }}</small></span>
                  <span class="track-action" aria-hidden="true">{{ selectedTrack?.id === track.id ? (playing ? '播放中' : '当前') : '播放' }}</span>
                </button>
              </li>
            </ol>
          </template>
        </div>
      </template>
      <section v-if="selectedTrack" ref="playerPanel" class="audio-player" data-defer-update aria-label="当前录音播放器">
        <div class="player-title"><span>正在听</span><h3>{{ audioTitle(selectedTrack.fileName) }}</h3><p>{{ selectedTrack.nodePath }}</p></div>
        <div class="player-transport">
          <button type="button" :disabled="!canPrevious || !!loading" @click="previous">上一首</button>
          <button type="button" class="player-primary" @click="resume">播放</button>
          <button type="button" @click="pause">暂停</button>
          <button type="button" @click="stop">停止</button>
          <button type="button" :disabled="!canNext || !!loading" @click="next">下一首</button>
        </div>
        <label class="player-progress">播放进度
          <input aria-label="播放进度" type="range" min="0" :max="duration" step="0.1" :value="position" :aria-valuetext="`${formatTime(position)} / ${formatDuration(duration)}`" @input="seek(Number(($event.target as HTMLInputElement).value))" />
        </label>
        <div class="player-options">
          <span class="player-time">{{ formatTime(position) }} / {{ formatDuration(duration) }}</span>
          <label>速度
            <select aria-label="速度" :value="speed" @change="setSpeed(Number(($event.target as HTMLSelectElement).value))">
              <option v-for="value in speeds" :key="value" :value="value">{{ value }}×</option>
            </select>
          </label>
          <label class="player-loop"><input type="checkbox" :checked="continuous" @change="setContinuous(($event.target as HTMLInputElement).checked)" />自动连播</label>
          <label class="player-loop"><input type="checkbox" :checked="loop" @change="setLoop(($event.target as HTMLInputElement).checked)" />单曲循环</label>
        </div>
        <p class="player-status" role="status" aria-live="polite">{{ mediaMessage || (linkLoading ? '正在获取播放链接…' : mediaLoading ? '正在加载录音…' : playing ? '播放中' : '已暂停；点击播放可继续') }}</p>
        <p class="audio-note">选择单元后从第一条开始循环连播，单元会连同其下各个 Section 一起播放，播完最后一条回到第一条；点 Section 或单条会从那里开始，播完自动接本单元下一条。锁屏时也会继续播放。</p>
      </section>
    </template>
  </section>
</template>

<script setup lang="ts">
import { computed, nextTick, ref, watch } from 'vue'
import { audioTitle, useTextbookAudio } from '../composables/useTextbookAudio'
import type { TextbookDocument, TextbookStructureNode, TextbookTrack } from '../types/textbookAudio'

const { studentId, documents, structure, outline, audioNodes, selectedNode, documentId, nodeId, queueNodeId, tracks, loading, ready, error,
  selectedTrack, linkLoading, mediaLoading, playing, position, duration, speed, speeds, loop, continuous, mediaMessage, canPrevious, canNext,
  selectDocument, selectNode, retryCatalog, rememberChoice, unlock, startTrack, play, pause, stop, seek, setSpeed, setLoop, setContinuous,
  previous, next } = useTextbookAudio()
const playerPanel = ref<HTMLElement | null>(null), summaryBar = ref<HTMLElement | null>(null)
// After a lesson is resumed on entry the picker folds into one line; a later playback advance must not fold
// a picker the student opened again, and an explicit choice folds it in chooseNode.
const pickerOpen = ref(true)
watch(nodeId, (id, previous) => { if (id && !previous) pickerOpen.value = false })

const bookIcon = '<svg viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.7" stroke-linecap="round" stroke-linejoin="round"><path d="M4 5.5A2.5 2.5 0 0 1 6.5 3H20v17H6.5A2.5 2.5 0 0 1 4 17.5z"/><path d="M4 17.5A2.5 2.5 0 0 1 6.5 15H20M9 7h7M9 10h4"/></svg>'
const currentDocument = computed(() => documents.value.find(item => item.id === documentId.value) ?? null)
const totals = computed(() => new Map(outline.value.map(row => [row.node.id, row.total])))
// The chosen lesson and its ancestors, to mark the Unit it belongs to.
const chainIds = computed(() => {
  const path: string[] = []
  const find = (nodes: TextbookStructureNode[]): boolean => nodes.some(node => {
    path.push(node.id)
    if (node.id === nodeId.value || find(node.children)) return true
    path.pop()
    return false
  })
  find(structure.value)
  return new Set(path)
})
// Everything below a Unit, depth-first, for its chips.
function descendants(unit: TextbookStructureNode) {
  const rows: { node: TextbookStructureNode, depth: number }[] = []
  const visit = (nodes: TextbookStructureNode[], depth: number) => nodes.forEach(node => { rows.push({ node, depth }); visit(node.children, depth + 1) })
  visit(unit.children, 0)
  return rows
}
// "Unit 3 Could you …" reads as a short label with its title underneath; other names stay whole.
function label(name: string) {
  const match = /^((?:Unit|Module|Lesson|Starter)\s*\d+[A-Za-z]?|第[一二三四五六七八九十百\d]+[单元课章节])\s*[:：.、-]?\s*(.+)$/i.exec(name)
  return match ? { head: match[1]!, rest: match[2]! } : { head: name, rest: '' }
}
function bookFacts(item: TextbookDocument) {
  return [item.subject, item.grade, `${item.audioCount} 条录音`].filter(Boolean).join(' · ')
}

// Taps unlock the shared media element before anything is awaited, so automatic playback is allowed on phones.
async function chooseDocument(id: string) {
  unlock()
  pickerOpen.value = true
  const operation = selectDocument(id)
  rememberChoice()
  await operation
}

async function chooseNode(id: string) {
  unlock()
  // Folding here keeps a running playback advance from closing a picker the student reopened.
  pickerOpen.value = false
  const operation = selectNode(id)
  // selectNode assigns the Unit queue synchronously; playback then moves the selected node to the
  // recording's owner, so the post-load scroll tracks the queue instead of the clicked node.
  const chosenQueue = queueNodeId.value
  rememberChoice()
  // Scroll once the playlist has rendered; before that the page may be too short to bring it up.
  await new Promise<void>(resolve => {
    const stopWatching = watch(loading, value => { if (value !== 'audio') { stopWatching(); resolve() } }, { immediate: false })
    if (loading.value !== 'audio') { stopWatching(); resolve() }
  })
  await nextTick()
  if (chosenQueue && queueNodeId.value === chosenQueue && typeof window !== 'undefined' && window.matchMedia?.('(max-width: 767px)').matches)
    summaryBar.value?.scrollIntoView({ behavior: 'smooth', block: 'start' })
  await operation
}

function resume() {
  unlock()
  return play()
}

async function chooseTrack(track: TextbookTrack) {
  unlock()
  const student = studentId.value
  const operation = startTrack(track)
  await nextTick()
  if (studentId.value === student && selectedTrack.value?.id === track.id && selectedTrack.value.nodeId === track.nodeId)
    playerPanel.value?.scrollIntoView({ behavior: 'smooth', block: 'nearest' })
  await operation
}

function formatTime(seconds: number) {
  const whole = Math.max(0, Math.floor(seconds))
  return `${Math.floor(whole / 60)}:${String(whole % 60).padStart(2, '0')}`
}

function formatDuration(seconds: number) {
  return seconds > 0 ? formatTime(seconds) : '--:--'
}
</script>

<style scoped>
.textbook-audio { min-width: 0; color: var(--color-text-primary); }
h2, h3, p { margin: 0; }
h2 { font-size: 21px; }
header p { margin-top: 8px; color: var(--color-text-secondary); font-size: 14px; line-height: 1.7; }
label { display: flex; gap: 8px; align-items: center; font-size: 13px; color: var(--color-text-secondary); }
select { min-width: 0; max-width: 100%; padding: 10px; border: 1px solid var(--color-border); border-radius: var(--radius-sm); background: var(--color-surface-elevated); color: var(--color-text-primary); font: inherit; }
button { padding: 10px 14px; border: 1px solid var(--color-border); border-radius: var(--radius-sm); background: var(--color-surface-elevated); color: var(--color-text-primary); cursor: pointer; font: inherit; font-size: 13px; }
button:hover:not(:disabled) { border-color: var(--color-border-hover); background: var(--color-surface-subtle); }
button:disabled, select:disabled { opacity: 0.55; cursor: default; }
button:focus-visible, select:focus-visible, input:focus-visible { outline: 2px solid var(--color-brand); outline-offset: 3px; }
.audio-hint { padding: 24px 0; color: var(--color-text-secondary); font-size: 14px; line-height: 1.7; }
.audio-error { padding: 16px; border: 1px solid var(--color-accent-red-border); border-radius: var(--radius-md); background: var(--color-accent-red-bg); color: var(--color-accent-red); }
.audio-error p { margin-bottom: 12px; }
/* Picker: book cards, then Unit cards carrying their Section chips; selection follows the 日常 module cards. */
.audio-picker { display: grid; gap: 22px; margin: 22px 0 8px; }
.picker-step { display: grid; gap: 10px; min-width: 0; }
.step-label { display: flex; flex-wrap: wrap; align-items: baseline; gap: 4px 10px; font-size: 13px; font-weight: 600; letter-spacing: 0.04em; color: var(--color-text-secondary); }
.step-label small { font-size: 12px; font-weight: 400; letter-spacing: 0; color: var(--color-text-tertiary); }
.book-list { display: grid; grid-template-columns: repeat(auto-fill, minmax(240px, 1fr)); gap: 10px; }
.book-card { display: grid; grid-template-columns: 40px minmax(0, 1fr); align-items: center; gap: 12px; padding: 14px 16px; border-radius: var(--radius-md); text-align: left; }
.book-icon, .summary-icon { display: grid; place-items: center; width: 40px; height: 40px; border-radius: 10px; background: var(--color-surface-subtle); color: var(--color-text-tertiary); }
.book-icon :deep(svg), .summary-icon :deep(svg) { width: 20px; height: 20px; }
.book-copy { min-width: 0; display: grid; gap: 3px; }
.book-copy strong { font-size: 15px; font-weight: 600; line-height: 1.4; overflow-wrap: anywhere; }
.book-copy small { font-size: 12px; color: var(--color-text-tertiary); }
.book-card.selected, .book-card.selected:hover:not(:disabled), .unit-card.current {
  border-color: color-mix(in srgb, var(--color-brand) 55%, transparent);
  background: color-mix(in srgb, var(--color-brand) 7%, var(--color-surface-elevated));
}
.book-card.selected .book-icon, .summary-icon { background: var(--color-brand); color: var(--color-surface-elevated); }
.lesson-picker { display: grid; grid-template-columns: repeat(auto-fill, minmax(260px, 1fr)); gap: 10px; align-items: start; }
.unit-card { min-width: 0; display: grid; gap: 10px; padding: 12px; border: 1px solid var(--color-border); border-radius: var(--radius-md); background: var(--color-surface-elevated); }
.lesson-node { display: flex; align-items: center; justify-content: space-between; gap: 10px; min-width: 0; text-align: left; }
.lesson-name { min-width: 0; overflow-wrap: anywhere; }
.lesson-count { flex-shrink: 0; font-size: 12px; color: var(--color-text-tertiary); }
.unit-head { width: 100%; padding: 10px 12px; border-color: transparent; background: var(--color-surface-subtle); line-height: 1.45; }
.unit-head .lesson-name { display: grid; gap: 2px; }
.unit-head strong { font-size: 15px; font-weight: 600; }
.unit-head small { font-size: 12px; color: var(--color-text-secondary); }
.unit-head.selected small { color: inherit; opacity: 0.85; }
.unit-sections { display: flex; flex-wrap: wrap; gap: 8px; }
.chip { padding: 7px 12px; margin-left: calc(var(--depth, 0) * 12px); border-radius: 999px; font-size: 13px; }
.lesson-node.selected, .lesson-node.selected:hover:not(:disabled) { border-color: var(--color-brand); background: var(--color-brand); color: var(--color-surface-elevated); }
.lesson-node.selected .lesson-count { color: inherit; opacity: 0.8; }
/* One line once a lesson is chosen: book, lesson path and a way back to the picker. */
.outline-summary { display: grid; grid-template-columns: 40px minmax(0, 1fr) auto; align-items: center; gap: 12px; margin: 20px 0 14px; padding: 12px 14px;
  border: 1px solid color-mix(in srgb, var(--color-brand) 55%, transparent); border-radius: var(--radius-md);
  background: color-mix(in srgb, var(--color-brand) 7%, var(--color-surface-elevated)); }
.summary-copy { min-width: 0; display: grid; gap: 2px; font-size: 15px; font-weight: 600; line-height: 1.45; overflow-wrap: anywhere; }
.summary-copy small { font-size: 12px; font-weight: 400; color: var(--color-text-tertiary); }
.audio-list { min-width: 0; }
.audio-list .audio-hint { padding-top: 0; }
.audio-tracks { list-style: none; margin: 0; padding: 0; display: grid; gap: 8px; }
.audio-track { width: 100%; display: flex; align-items: center; gap: 14px; padding: 16px; text-align: left; }
.audio-track.selected { border-color: var(--color-brand); background: var(--color-surface-subtle); }
.track-number { flex: 0 0 24px; color: var(--color-text-tertiary); font-family: var(--font-mono); }
.track-copy { min-width: 0; flex: 1; display: grid; gap: 6px; overflow-wrap: anywhere; }
.track-copy strong { font-size: 15px; font-weight: 500; }
.track-copy small { font-size: 12px; color: var(--color-text-tertiary); }
.track-action { flex-shrink: 0; font-size: 12px; color: var(--color-text-tertiary); }
.audio-player { margin-top: 24px; padding: 20px; border: 1px solid var(--color-border); border-radius: var(--radius-lg); background: var(--color-surface-subtle); }
.player-title > span { font-size: 11px; letter-spacing: 0.1em; color: var(--color-text-tertiary); }
.player-title h3 { margin-top: 6px; font-size: 18px; line-height: 1.5; overflow-wrap: anywhere; }
.player-title p { margin-top: 2px; font-size: 12px; color: var(--color-text-tertiary); overflow-wrap: anywhere; }
.player-transport { display: flex; flex-wrap: wrap; gap: 8px; margin: 20px 0; }
.player-primary { background: var(--color-brand); border-color: var(--color-brand); color: var(--color-surface-elevated); }
.player-primary:hover:not(:disabled) { background: var(--color-brand-light); }
.player-progress { flex-direction: column; align-items: stretch; }
.player-progress input { width: 100%; margin: 8px 0; accent-color: var(--color-brand); }
.player-options { display: flex; flex-wrap: wrap; align-items: center; justify-content: space-between; gap: 16px; margin-top: 8px; }
.player-time { font-family: var(--font-mono); font-size: 12px; color: var(--color-text-secondary); }
.player-options select { padding: 6px; }
.player-loop input { accent-color: var(--color-brand); }
.player-status { margin-top: 18px; min-height: 1.6em; color: var(--color-text-secondary); font-size: 13px; line-height: 1.6; }
.audio-note { margin-top: 8px; font-size: 12px; line-height: 1.6; color: var(--color-text-tertiary); }
@media (max-width: 767px) {
  .book-list, .lesson-picker { grid-template-columns: minmax(0, 1fr); }
  .outline-summary { margin-top: 16px; }
  .audio-track { padding: 13px 14px; }
  /* The player stays above the tab bar while the playlist scrolls. */
  .audio-player { position: sticky; bottom: 0; z-index: 2; margin-top: 16px; padding: 12px 14px; background: var(--color-surface-elevated); box-shadow: var(--shadow-elevated); }
  .player-title > span, .player-title p, .audio-note { display: none; }
  .player-title h3 { margin-top: 0; font-size: 15px; }
  .player-transport { flex-wrap: nowrap; gap: 6px; margin: 10px 0 4px; }
  .player-transport button { flex: 1 1 0; min-width: 0; padding: 9px 2px; }
  .player-progress { font-size: 0; }
  .player-progress input { margin: 2px 0; }
  .player-options { flex-wrap: nowrap; justify-content: flex-start; gap: 8px; margin-top: 0; font-size: 12px; }
  .player-options label { gap: 4px; font-size: 0; }
  .player-options .player-loop { font-size: 12px; white-space: nowrap; }
  .player-options select { padding: 4px; font-size: 12px; }
  .player-time { margin-right: auto; white-space: nowrap; }
  .player-status { margin-top: 4px; min-height: 0; font-size: 12px; }
}
@media (max-width: 480px) {
  .audio-selection { grid-template-columns: minmax(0, 1fr); gap: 14px; }
}
</style>
