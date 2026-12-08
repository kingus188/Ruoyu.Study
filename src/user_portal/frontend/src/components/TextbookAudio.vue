<template>
  <section class="textbook-audio" aria-label="听课文">
    <header>
      <h2>听课文</h2>
      <p>选一个单元就会整单元循环连播，下次进来接着播。</p>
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
          <h3 class="step-label">选择单元<small>点 Section 或单条可从那里开始</small></h3>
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
      <!-- Playlist and player share one stage: side by side on wide screens so the controls stay in view. -->
      <div class="listen-stage" :class="{ 'has-player': selectedTrack, playing }" :style="{ '--progress': progress }">
        <div class="listen-main">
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
                      <span class="track-number" aria-hidden="true"><span v-if="selectedTrack?.id === track.id" class="eq"><i></i><i></i><i></i></span><template v-else>{{ index + 1 }}</template></span>
                      <span class="track-copy"><strong>{{ audioTitle(track.fileName) }}</strong><small v-if="track.nodeId !== queueNodeId">{{ track.nodeName }}</small></span>
                      <span class="track-action" aria-hidden="true">{{ selectedTrack?.id === track.id ? (playing ? '播放中' : '当前') : '播放' }}</span>
                    </button>
                  </li>
                </ol>
              </template>
            </div>
          </template>
        </div>
        <section v-if="selectedTrack" ref="playerPanel" class="audio-player" data-defer-update aria-label="当前录音播放器">
          <div class="player-head">
            <span class="player-cover" aria-hidden="true"><span class="eq"><i></i><i></i><i></i><i></i></span></span>
            <div class="player-title"><span>正在听</span><h3>{{ audioTitle(selectedTrack.fileName) }}</h3><p>{{ selectedTrack.nodePath }}</p></div>
          </div>
          <label class="player-progress"><span class="progress-label">播放进度</span>
            <input aria-label="播放进度" type="range" min="0" :max="duration" step="0.1" :value="position" :aria-valuetext="`${formatTime(position)} / ${formatDuration(duration)}`" @input="seek(Number(($event.target as HTMLInputElement).value))" />
          </label>
          <span class="player-time">{{ formatTime(position) }} / {{ formatDuration(duration) }}</span>
          <!-- Icon buttons keep their words as the accessible name; the glyph is drawn by CSS. -->
          <div class="player-transport">
            <button type="button" class="transport prev" title="上一首" :disabled="!canPrevious || !!loading" @click="previous">上一首</button>
            <button type="button" class="transport play" :class="{ lead: !playing }" title="播放" @click="resume">播放</button>
            <button type="button" class="transport pause" :class="{ lead: playing }" title="暂停" @click="pause">暂停</button>
            <button type="button" class="transport stop" title="停止" @click="stop">停止</button>
            <button type="button" class="transport next" title="下一首" :disabled="!canNext || !!loading" @click="next">下一首</button>
          </div>
          <div class="player-options">
            <label class="player-speed"><span>速度</span>
              <select aria-label="速度" :value="speed" @change="setSpeed(Number(($event.target as HTMLSelectElement).value))">
                <option v-for="value in speeds" :key="value" :value="value">{{ value }}×</option>
              </select>
            </label>
            <label class="player-toggle"><input type="checkbox" :checked="continuous" @change="setContinuous(($event.target as HTMLInputElement).checked)" /><span>自动连播</span></label>
            <label class="player-toggle"><input type="checkbox" :checked="loop" @change="setLoop(($event.target as HTMLInputElement).checked)" /><span>单曲循环</span></label>
          </div>
          <p class="player-status" :class="{ alert: !!mediaMessage }" role="status" aria-live="polite">{{ mediaMessage || (linkLoading ? '正在获取播放链接…' : mediaLoading ? '正在加载录音…' : playing ? '播放中' : '已暂停；点击播放可继续') }}</p>
        </section>
      </div>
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
// Share of the current recording already heard, for the progress fill and the playing row.
const progress = computed(() => `${duration.value > 0 ? Math.min(100, Math.max(0, position.value / duration.value * 100)) : 0}%`)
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
/* Playlist and player: one column on phones, side by side once there is room so the controls never scroll away. */
.listen-stage { min-width: 0; }
.listen-main { min-width: 0; }
.audio-list { min-width: 0; }
.audio-list .audio-hint { padding-top: 0; }
.audio-tracks { list-style: none; margin: 0; padding: 0; display: grid; gap: 8px; }
.audio-track { position: relative; overflow: hidden; width: 100%; display: flex; align-items: center; gap: 14px; padding: 14px 16px; border-radius: var(--radius-md); text-align: left;
  transition: border-color 160ms var(--ease-out-quart), background-color 160ms var(--ease-out-quart), transform 160ms var(--ease-out-quart); }
.audio-track:hover:not(:disabled) { transform: translateY(-1px); }
.audio-track:active:not(:disabled) { transform: translateY(0); }
.audio-track.selected, .audio-track.selected:hover:not(:disabled) { border-color: color-mix(in srgb, var(--color-brand) 55%, transparent); background: color-mix(in srgb, var(--color-brand) 7%, var(--color-surface-elevated)); }
/* The row being heard carries a thin bar of how far it has played. */
.audio-track.selected::after { content: ""; position: absolute; left: 0; bottom: 0; width: var(--progress); height: 3px; background: var(--color-brand); transition: width 240ms linear; }
.track-number { flex: 0 0 32px; height: 32px; display: grid; place-items: center; border-radius: 50%; background: var(--color-surface-subtle); color: var(--color-text-tertiary); font-family: var(--font-mono); font-size: 12px; }
.audio-track.selected .track-number { background: var(--color-brand); color: var(--color-surface-elevated); }
.track-copy { min-width: 0; flex: 1; display: grid; gap: 4px; overflow-wrap: anywhere; }
.track-copy strong { font-size: 15px; font-weight: 500; line-height: 1.45; }
.audio-track.selected .track-copy strong { font-weight: 600; }
.track-copy small { font-size: 12px; color: var(--color-text-tertiary); }
.track-action { flex-shrink: 0; display: inline-flex; align-items: center; gap: 6px; padding: 4px 10px; border-radius: 999px; font-size: 12px; color: var(--color-text-tertiary); transition: color 160ms, background-color 160ms; }
.track-action::before { content: ""; width: 9px; height: 10px; background: currentColor; clip-path: polygon(0 0, 100% 50%, 0 100%); }
.audio-track:hover:not(:disabled) .track-action { color: var(--color-brand); background: color-mix(in srgb, var(--color-brand) 8%, transparent); }
.audio-track.selected .track-action { color: var(--color-brand); background: color-mix(in srgb, var(--color-brand) 10%, transparent); font-weight: 600; }
.audio-track.selected .track-action::before { display: none; }
/* Equalizer bars: still while paused, moving while the recording plays. */
.eq { display: inline-flex; align-items: flex-end; gap: 2px; height: 12px; }
.eq i { width: 3px; height: 100%; border-radius: 1px; background: currentColor; transform-origin: bottom; transform: scaleY(0.45); }
.eq i:nth-child(2) { transform: scaleY(0.85); }
.eq i:nth-child(3) { transform: scaleY(0.6); }
.eq i:nth-child(4) { transform: scaleY(0.75); }
.playing .eq i { animation: eq-bounce 900ms ease-in-out infinite alternate; }
.playing .eq i:nth-child(2) { animation-delay: -300ms; }
.playing .eq i:nth-child(3) { animation-delay: -600ms; }
.playing .eq i:nth-child(4) { animation-delay: -150ms; }
@keyframes eq-bounce { from { transform: scaleY(0.25); } to { transform: scaleY(1); } }
/* Player card */
.audio-player { margin-top: 20px; padding: 20px; border: 1px solid var(--color-border); border-radius: var(--radius-xl); background: var(--color-surface-elevated); box-shadow: var(--shadow-rest); }
.player-head { display: grid; grid-template-columns: 56px minmax(0, 1fr); align-items: center; gap: 14px; }
.player-cover { display: grid; place-items: center; width: 56px; height: 56px; border-radius: 16px; color: var(--color-surface-elevated);
  background: linear-gradient(145deg, var(--color-brand-light), var(--color-brand)); box-shadow: 0 8px 18px -10px var(--color-brand); }
.player-cover .eq { gap: 3px; height: 22px; }
.player-cover .eq i { width: 4px; border-radius: 2px; }
.player-title { min-width: 0; }
.player-title > span { font-size: 11px; font-weight: 600; letter-spacing: 0.12em; color: var(--color-brand); }
.player-title h3 { margin-top: 2px; font-family: var(--font-display); font-size: 19px; font-weight: 600; line-height: 1.4; overflow-wrap: anywhere; }
.player-title p { margin-top: 2px; font-size: 12px; color: var(--color-text-tertiary); overflow-wrap: anywhere; }
.player-progress { position: relative; display: block; margin-top: 20px; }
.progress-label { position: absolute; width: 1px; height: 1px; overflow: hidden; clip-path: inset(50%); white-space: nowrap; }
.player-progress input { display: block; width: 100%; height: 20px; margin: 0; background: transparent; cursor: pointer; appearance: none; -webkit-appearance: none; }
.player-progress input::-webkit-slider-runnable-track { height: 6px; border-radius: 999px;
  background: linear-gradient(to right, var(--color-brand) var(--progress), color-mix(in srgb, var(--color-text-primary) 12%, transparent) var(--progress)); }
.player-progress input::-moz-range-track { height: 6px; border-radius: 999px; background: color-mix(in srgb, var(--color-text-primary) 12%, transparent); }
.player-progress input::-moz-range-progress { height: 6px; border-radius: 999px; background: var(--color-brand); }
.player-progress input::-webkit-slider-thumb { width: 16px; height: 16px; margin-top: -5px; border: 3px solid var(--color-brand); border-radius: 50%; background: var(--color-surface-elevated);
  box-shadow: 0 1px 4px rgb(0 0 0 / 0.18); appearance: none; -webkit-appearance: none; transition: transform 160ms var(--ease-out-quart); }
.player-progress input::-moz-range-thumb { width: 10px; height: 10px; border: 3px solid var(--color-brand); border-radius: 50%; background: var(--color-surface-elevated); box-shadow: 0 1px 4px rgb(0 0 0 / 0.18); }
.player-progress input:hover::-webkit-slider-thumb, .player-progress input:active::-webkit-slider-thumb { transform: scale(1.15); }
.player-progress input:focus-visible { outline-offset: 2px; border-radius: 999px; }
.player-time { display: block; margin-top: 2px; text-align: right; font-family: var(--font-mono); font-size: 12px; color: var(--color-text-tertiary); font-variant-numeric: tabular-nums; }
/* Transport: round icon buttons; whichever of 播放 / 暂停 fits the current state is the filled one. */
.player-transport { display: flex; align-items: center; justify-content: center; gap: 10px; margin: 10px 0 18px; }
.transport { position: relative; display: grid; place-items: center; width: 44px; height: 44px; padding: 0; border-color: transparent; border-radius: 50%; background: transparent;
  color: var(--color-text-secondary); font-size: 0; line-height: 0; transition: background-color 160ms, color 160ms, border-color 160ms, transform 160ms var(--ease-out-quart); }
/* The glyph is laid out of flow: the hidden words would otherwise take a grid row and push it upward. */
.transport::before { content: ""; position: absolute; inset: 0; margin: auto; width: 20px; height: 20px; background: currentColor; -webkit-mask: var(--glyph) center / contain no-repeat; mask: var(--glyph) center / contain no-repeat; }
@media (hover: hover) { .transport:hover:not(:disabled) { border-color: transparent; background: var(--color-surface-subtle); color: var(--color-text-primary); } }
.transport:active:not(:disabled) { transform: scale(0.94); }
.transport.play, .transport.pause { width: 52px; height: 52px; border-color: var(--color-border); background: var(--color-surface-elevated); color: var(--color-brand); }
.transport.play::before, .transport.pause::before { width: 22px; height: 22px; }
.transport.lead, .transport.lead:hover:not(:disabled) { width: 60px; height: 60px; border-color: var(--color-brand); background: var(--color-brand); color: var(--color-surface-elevated);
  box-shadow: 0 10px 22px -12px var(--color-brand); }
.transport.lead::before { width: 24px; height: 24px; }
.transport.lead:hover:not(:disabled) { background: var(--color-brand-light); }
.prev { --glyph: url("data:image/svg+xml,%3Csvg xmlns='http://www.w3.org/2000/svg' viewBox='0 0 24 24'%3E%3Crect x='5' y='5' width='2.4' height='14' rx='1'/%3E%3Cpath d='M19 6.2v11.6a1 1 0 0 1-1.5.9L9 12.9a1 1 0 0 1 0-1.8l8.5-5.8a1 1 0 0 1 1.5.9z'/%3E%3C/svg%3E"); }
.next { --glyph: url("data:image/svg+xml,%3Csvg xmlns='http://www.w3.org/2000/svg' viewBox='0 0 24 24'%3E%3Crect x='16.6' y='5' width='2.4' height='14' rx='1'/%3E%3Cpath d='M5 6.2v11.6a1 1 0 0 0 1.5.9l8.5-5.8a1 1 0 0 0 0-1.8L6.5 5.3A1 1 0 0 0 5 6.2z'/%3E%3C/svg%3E"); }
.play { --glyph: url("data:image/svg+xml,%3Csvg xmlns='http://www.w3.org/2000/svg' viewBox='0 0 24 24'%3E%3Cpath d='M7 5.3v13.4a1 1 0 0 0 1.5.9l10-6.7a1 1 0 0 0 0-1.7L8.5 4.4A1 1 0 0 0 7 5.3z'/%3E%3C/svg%3E"); }
.pause { --glyph: url("data:image/svg+xml,%3Csvg xmlns='http://www.w3.org/2000/svg' viewBox='0 0 24 24'%3E%3Crect x='6' y='5' width='4' height='14' rx='1.2'/%3E%3Crect x='14' y='5' width='4' height='14' rx='1.2'/%3E%3C/svg%3E"); }
.stop { --glyph: url("data:image/svg+xml,%3Csvg xmlns='http://www.w3.org/2000/svg' viewBox='0 0 24 24'%3E%3Crect x='6.5' y='6.5' width='11' height='11' rx='2'/%3E%3C/svg%3E"); }
.transport.stop::before { width: 18px; height: 18px; }
/* Options: speed as a pill, continuous play and single loop as switches. */
/* Options sit centered in one row; beside the playlist each becomes a settings row, name left and control right. */
.player-options { display: flex; flex-wrap: wrap; justify-content: center; gap: 10px 32px; padding-top: 14px; border-top: 1px solid var(--color-border); }
.player-options label { justify-content: space-between; min-height: 32px; color: var(--color-text-primary); }
.player-speed { position: relative; gap: 6px; }
.player-speed select { padding: 6px 28px 6px 12px; border-radius: 999px; background: var(--color-surface-subtle) url("data:image/svg+xml,%3Csvg xmlns='http://www.w3.org/2000/svg' viewBox='0 0 24 24' fill='none' stroke='%23888' stroke-width='2' stroke-linecap='round' stroke-linejoin='round'%3E%3Cpath d='m7 10 5 5 5-5'/%3E%3C/svg%3E") no-repeat right 8px center / 14px;
  font-family: var(--font-mono); font-size: 13px; cursor: pointer; appearance: none; -webkit-appearance: none; }
.player-toggle { flex-direction: row-reverse; gap: 8px; cursor: pointer; white-space: nowrap; }
.player-toggle input { flex-shrink: 0; width: 34px; height: 20px; margin: 0; border-radius: 999px; cursor: pointer; appearance: none; -webkit-appearance: none;
  background: radial-gradient(circle, #fff 0 6.5px, transparent 7.5px) no-repeat left 1px center / 18px 18px, color-mix(in srgb, var(--color-text-primary) 18%, transparent);
  transition: background-position 180ms var(--ease-out-quart), background-color 180ms; }
.player-toggle input:checked { background: radial-gradient(circle, #fff 0 6.5px, transparent 7.5px) no-repeat right 1px center / 18px 18px, var(--color-brand); }
.player-toggle:hover input:not(:checked) { background-color: color-mix(in srgb, var(--color-text-primary) 26%, transparent); }
.player-status { display: flex; align-items: center; justify-content: center; gap: 8px; margin-top: 14px; min-height: 1.6em; color: var(--color-text-secondary); font-size: 13px; line-height: 1.6; text-align: center; }
.player-status::before { content: ""; flex-shrink: 0; width: 7px; height: 7px; border-radius: 50%; background: var(--color-text-tertiary); }
.playing .player-status::before { background: var(--color-brand); box-shadow: 0 0 0 4px color-mix(in srgb, var(--color-brand) 18%, transparent); }
.player-status.alert { color: var(--color-accent-red); }
.player-status.alert::before { background: var(--color-accent-red); box-shadow: none; }
@media (min-width: 1100px) {
  .listen-stage.has-player { display: grid; grid-template-columns: minmax(0, 1fr) minmax(300px, 340px); align-items: start; gap: 20px; }
  .has-player .audio-player { position: sticky; top: 16px; margin-top: 0; }
  .has-player .player-options { display: grid; grid-template-columns: minmax(0, 1fr); gap: 4px; }
}
@media (max-width: 767px) {
  .book-list, .lesson-picker { grid-template-columns: minmax(0, 1fr); }
  .outline-summary { margin-top: 16px; }
  .audio-track { padding: 12px 14px; gap: 12px; }
  .audio-track:hover:not(:disabled) { transform: none; }
  .track-action { padding: 4px 8px; }
  /* The player stays above the tab bar while the playlist scrolls. */
  .audio-player { position: sticky; bottom: 0; z-index: 2; margin-top: 16px; padding: 12px 14px 10px; border-radius: var(--radius-lg); box-shadow: var(--shadow-elevated); }
  .player-head { grid-template-columns: 40px minmax(0, 1fr); gap: 10px; }
  .player-cover { width: 40px; height: 40px; border-radius: 12px; }
  .player-cover .eq { height: 16px; }
  .player-cover .eq i { width: 3px; }
  .player-title > span, .player-title p { display: none; }
  .player-title h3 { margin-top: 0; font-size: 15px; white-space: nowrap; overflow: hidden; text-overflow: ellipsis; }
  .player-title { padding-right: 84px; }
  /* The time moves up beside the title so the docked player stays short. */
  .player-time { position: absolute; top: 24px; right: 14px; margin: 0; }
  .player-progress { margin-top: 6px; }
  .player-transport { justify-content: space-between; gap: 4px; margin: 0 0 6px; }
  .transport { width: 40px; height: 40px; }
  .transport.play, .transport.pause { width: 46px; height: 46px; }
  .transport.lead, .transport.lead:hover:not(:disabled) { width: 52px; height: 52px; }
  .player-options { display: flex; flex-wrap: nowrap; justify-content: space-between; gap: 8px; padding-top: 8px; }
  .player-options label { min-height: 0; }
  .player-toggle { flex-direction: row; }
  .player-speed > span { position: absolute; width: 1px; height: 1px; overflow: hidden; clip-path: inset(50%); }
  .player-speed select { padding: 4px 24px 4px 10px; font-size: 12px; background-position: right 6px center; }
  .player-toggle { gap: 6px; font-size: 12px; }
  .player-toggle input { width: 30px; height: 18px; background: radial-gradient(circle, #fff 0 5.5px, transparent 6.5px) no-repeat left 1px center / 16px 16px, color-mix(in srgb, var(--color-text-primary) 18%, transparent); }
  .player-toggle input:checked { background: radial-gradient(circle, #fff 0 5.5px, transparent 6.5px) no-repeat right 1px center / 16px 16px, var(--color-brand); }
  .player-status { justify-content: flex-start; margin-top: 6px; min-height: 0; font-size: 12px; }
}
@media (max-width: 360px) {
  .player-toggle { font-size: 11px; }
}
@media (prefers-reduced-motion: reduce) {
  .playing .eq i { animation: none; }
  .audio-track, .transport, .player-toggle input, .audio-track.selected::after { transition: none; }
}
</style>
