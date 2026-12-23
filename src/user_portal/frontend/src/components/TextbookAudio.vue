<template>
  <!-- The 听课文 module card already names the page, so the player opens on the picker without its own title. -->
  <section class="textbook-audio" aria-label="听课文">
    <p v-if="!studentId" class="audio-hint">请先选择关联学生</p>
    <template v-else>
      <div v-if="selectedNode && !pickerOpen" ref="summaryBar" class="outline-summary">
        <span class="summary-icon" aria-hidden="true" v-html="bookIcon"></span>
        <span class="summary-copy"><small>{{ currentDocument?.title }}</small><span class="summary-path"><template v-for="(part, index) in pathParts(selectedNode.path)" :key="index"><template v-if="index">{{ ' ' }}<span class="path-sep" aria-hidden="true">&gt;</span>{{ ' ' }}</template>{{ part }}</template></span></span>
        <button type="button" class="summary-change" :aria-expanded="pickerOpen" @click="pickerOpen = true">更换</button>
      </div>
      <div v-show="!selectedNode || pickerOpen" class="audio-picker">
        <div v-if="documents.length" class="picker-step">
          <div class="picker-heading">
            <h3 class="step-label">选择教材</h3>
            <button v-if="selectedNode" class="summary-change" type="button" @click="pickerOpen = false">收起目录</button>
          </div>
          <div class="book-list" role="radiogroup" aria-label="教材">
            <button v-for="item in documents" :key="item.id" type="button" role="radio" class="book-card" :class="{ selected: documentId === item.id }"
              :aria-checked="documentId === item.id" :data-document-id="item.id" :disabled="loading === 'documents'" @click="chooseDocument(item.id)">
              <span class="book-icon" aria-hidden="true" v-html="bookIcon"></span>
              <span class="book-copy"><strong>{{ item.title }}</strong><small>{{ bookFacts(item) }}</small></span>
              <span class="book-check" aria-hidden="true"></span>
            </button>
          </div>
        </div>
        <div v-if="documentId && structure.length" class="picker-step">
          <h3 class="step-label">选择单元<small>整单元循环连播，下次进来接着播；点 Section 从那里开始</small></h3>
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
          <p v-if="error" class="ip-alert" role="alert">{{ error }} <button type="button" @click="retryCatalog">重试目录</button></p>
          <p v-else-if="loading === 'documents' || loading === 'structure'" role="status" class="audio-hint is-loading">{{ loading === 'documents' ? '正在加载教材…' : '正在加载课文目录…' }}</p>
          <template v-else-if="ready || loading === 'audio'">
            <p v-if="!documents.length" class="audio-hint">暂无带录音的教材</p>
            <p v-else-if="!documentId" class="audio-hint">请选择一本教材开始浏览</p>
            <p v-else-if="!audioNodes.length" class="audio-hint">这本教材暂无录音，请选择其他教材</p>
            <div v-else class="audio-list">
              <p v-if="loading === 'audio'" role="status" class="audio-hint is-loading">正在加载录音…</p>
              <p v-else-if="!selectedNode" class="audio-hint">请选择一个单元开始收听</p>
              <template v-else>
                <p v-if="!tracks.length" class="audio-hint">这篇课文暂无录音，可选择其他课文</p>
                <div v-else class="queue">
                  <div class="queue-heading">
                    <svg width="20" height="20" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.8" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true">
                      <path d="M3 5h16M3 11h10M3 17h6M17 18V9l4 2"/><ellipse cx="14" cy="18" rx="3" ry="2.5"/>
                    </svg>
                    <h3>播放列表</h3>
                    <span>{{ tracks.length }} 条录音</span>
                  </div>
                  <ol class="audio-tracks" aria-label="课文录音">
                    <li v-for="(track, index) in tracks" :key="track.id">
                      <button type="button" class="audio-track" :class="{ selected: selectedTrack?.id === track.id }" :aria-pressed="selectedTrack?.id === track.id" :aria-label="`播放 ${audioTitle(track.fileName)}`" @click="chooseTrack(track)">
                        <span class="track-number" aria-hidden="true"><span v-if="selectedTrack?.id === track.id" class="eq"><i></i><i></i><i></i></span><template v-else>{{ String(index + 1).padStart(2, '0') }}</template></span>
                        <span class="track-copy"><strong>{{ audioTitle(track.fileName) }}</strong><small v-if="track.nodeId !== queueNodeId">{{ track.nodeName }}</small></span>
                        <!-- The row being heard says so in words; the others show a play glyph that lights up on hover. -->
                        <span class="track-action" aria-hidden="true">{{ selectedTrack?.id === track.id ? trackState : '' }}</span>
                      </button>
                    </li>
                  </ol>
                </div>
              </template>
            </div>
          </template>
        </div>
        <section v-if="selectedTrack" ref="playerPanel" class="audio-player" data-defer-update aria-label="当前录音播放器">
          <div class="player-head">
            <span class="player-state" aria-hidden="true"><span class="eq"><i></i><i></i><i></i><i></i></span>{{ trackState }}</span>
            <div class="player-cover" aria-hidden="true">
              <span class="record"><span class="record-label"></span></span>
            </div>
            <div class="player-title">
              <h3 :title="audioTitle(selectedTrack.fileName)">{{ audioTitle(selectedTrack.fileName) }}</h3>
              <p>{{ pathParts(selectedTrack.nodePath).join(' · ') }}</p>
            </div>
            <label class="player-speed"><span>速度</span>
              <select aria-label="速度" :value="speed" @change="setSpeed(Number(($event.target as HTMLSelectElement).value))">
                <option v-for="value in speeds" :key="value" :value="value">{{ value }}×</option>
              </select>
            </label>
          </div>
          <label class="player-progress"><span class="progress-label">播放进度</span>
            <input aria-label="播放进度" type="range" :disabled="!duration" min="0" :max="duration" step="0.1" :value="position" :aria-valuetext="`${formatTime(position)} / ${formatDuration(duration)}`" @input="seek(Number(($event.target as HTMLInputElement).value))" />
          </label>
          <span class="player-time" aria-hidden="true"><span>{{ formatTime(position) }}</span><span>{{ formatDuration(duration) }}</span></span>
          <div class="player-transport">
            <button type="button" class="transport skip-back" title="后退 10 秒" aria-label="后退 10 秒" :disabled="!duration || position <= 0 || linkLoading" @click="seek(position - 10)">
              <svg viewBox="0 0 24 24" aria-hidden="true"><path d="M4 8a9 9 0 1 1-.6 7M4 3.5V8h4.5"/></svg>10
            </button>
            <button type="button" class="transport prev" title="上一首" :disabled="!canPrevious || !!loading" @click="previous">上一首</button>
            <button type="button" class="transport toggle" :class="playing ? 'pause' : 'play'" :title="playing ? '暂停' : '播放'" @click="playing ? pause() : resume()">{{ playing ? '暂停' : '播放' }}</button>
            <button type="button" class="transport next" title="下一首" :disabled="!canNext || !!loading" @click="next">下一首</button>
            <button type="button" class="transport skip-ahead" title="前进 10 秒" aria-label="前进 10 秒" :disabled="!duration || position >= duration || linkLoading" @click="seek(position + 10)">
              <svg viewBox="0 0 24 24" aria-hidden="true"><path d="M20 8a9 9 0 1 0 .6 7M20 3.5V8h-4.5"/></svg>10
            </button>
          </div>
          <div class="player-options">
            <button type="button" class="transport stop" title="停止" @click="stop" aria-label="停止">停止</button>
            <label class="player-toggle"><input data-switch type="checkbox" :checked="continuous" @change="setContinuous(($event.target as HTMLInputElement).checked)" /><span>自动连播</span></label>
            <label class="player-toggle"><input data-switch type="checkbox" :checked="loop" @change="setLoop(($event.target as HTMLInputElement).checked)" /><span>单曲循环</span></label>
          </div>
          <p class="player-status" :class="{ alert: !!mediaMessage, quiet: !mediaMessage && !linkLoading && !mediaLoading }" role="status" aria-live="polite">{{ mediaMessage || (linkLoading ? '正在获取播放链接…' : mediaLoading ? '正在加载录音…' : trackState) }}</p>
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
// "Unit 1 问候 > Section A" as its segments, so the lesson path can draw its own separators.
function pathParts(path: string) {
  return path.split(/\s*>\s*/).filter(Boolean)
}
// Use the same playback state in the queue and the player.
const trackState = computed(() => {
  if (linkLoading.value || mediaLoading.value || (playing.value && mediaMessage.value)) return '加载中'
  if (mediaMessage.value) return '播放异常'
  if (playing.value) return '播放中'
  if (duration.value > 0 && position.value >= duration.value) return '已结束'
  return position.value > 0 ? '已暂停' : '待播放'
})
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
.textbook-audio { container-type: inline-size; min-width: 0; color: var(--color-text-primary); }
h2, h3, p { margin: 0; }
label { display: flex; gap: 8px; align-items: center; font-size: 13px; color: var(--color-text-secondary); }
select { min-width: 0; max-width: 100%; padding: 10px; border: 1px solid var(--color-border); border-radius: var(--radius-sm); background: var(--color-surface-elevated); color: var(--color-text-primary); font: inherit; }
button { padding: 10px 14px; border: 1px solid var(--color-border); border-radius: var(--radius-sm); background: var(--color-surface-elevated); color: var(--color-text-primary); cursor: pointer; font: inherit; font-size: 13px; }
button:hover:not(:disabled) { border-color: var(--color-border-hover); background: var(--color-surface-subtle); }
button:disabled, select:disabled { opacity: 0.55; cursor: default; }
button:focus-visible, select:focus-visible, input:focus-visible { outline: 2px solid var(--color-brand); outline-offset: 3px; }
/* Waiting, empty and "choose first" notes: a quiet dashed slip, the empty language of the other portal lists. */
.audio-hint { display: flex; align-items: center; justify-content: center; gap: 10px; min-height: 64px; padding: 16px 18px; border: 1px dashed var(--color-border); border-radius: var(--radius-lg);
  background: color-mix(in srgb, var(--color-surface-elevated) 60%, transparent); color: var(--color-text-tertiary); font-size: 13px; line-height: 1.6; text-align: center; }
.audio-hint::before { content: ""; flex-shrink: 0; width: 18px; height: 18px; background: color-mix(in srgb, var(--color-brand) 60%, var(--color-text-tertiary));
  -webkit-mask: var(--headphones) center / contain no-repeat; mask: var(--headphones) center / contain no-repeat; }
/* While reading, the headphones give way to the shared waiting ring (`.ip-loading`). */
.audio-hint.is-loading::before { box-sizing: border-box; width: 14px; height: 14px; border: 2px solid var(--color-border); border-top-color: var(--color-brand); border-radius: 50%; background: none; -webkit-mask: none; mask: none; animation: globalSpin 0.8s linear infinite; }
@media (prefers-reduced-motion: reduce) { .audio-hint.is-loading::before { animation-duration: 2.4s; } }
.textbook-audio { --headphones: url("data:image/svg+xml,%3Csvg xmlns='http://www.w3.org/2000/svg' viewBox='0 0 24 24' fill='none' stroke='black' stroke-width='1.8' stroke-linecap='round' stroke-linejoin='round'%3E%3Cpath d='M4 15v-3a8 8 0 0 1 16 0v3'/%3E%3Crect x='3' y='14' width='4.5' height='6.5' rx='1.6'/%3E%3Crect x='16.5' y='14' width='4.5' height='6.5' rx='1.6'/%3E%3C/svg%3E"); }
.listen-main > .audio-hint, .audio-list > .audio-hint { margin-top: 4px; }

/* Picker: book cards, then Unit cards carrying their Section chips; selection follows the 日常 module cards. */
.audio-picker { display: grid; gap: 22px; margin: 0 0 18px; }
.picker-step { display: grid; gap: 10px; min-width: 0; }
.step-label { display: flex; flex-wrap: wrap; align-items: baseline; gap: 4px 10px; font-size: 13px; font-weight: 600; letter-spacing: 0.04em; color: var(--color-text-secondary); }
.step-label small { font-size: 12px; font-weight: 400; letter-spacing: 0; color: var(--color-text-tertiary); }
.book-list { display: grid; grid-template-columns: repeat(auto-fill, minmax(240px, 1fr)); gap: 10px; }
.book-card { display: grid; grid-template-columns: 40px minmax(0, 1fr) 18px; align-items: center; gap: 12px; padding: 14px 16px; border-radius: var(--radius-lg); text-align: left; box-shadow: var(--shadow-rest);
  transition: border-color 160ms var(--ease-out-quart), background-color 160ms var(--ease-out-quart), box-shadow 200ms var(--ease-out-quart); }
@media (hover: hover) { .book-card:hover:not(:disabled) { background: var(--color-surface-elevated); box-shadow: var(--shadow-hover); } }
.book-icon, .summary-icon { display: grid; place-items: center; width: 40px; height: 40px; border-radius: 12px; background: var(--color-surface-subtle); color: var(--color-text-tertiary); }
.book-icon :deep(svg), .summary-icon :deep(svg) { width: 20px; height: 20px; }
.book-copy { min-width: 0; display: grid; gap: 3px; }
.book-copy strong { font-size: 15px; font-weight: 600; line-height: 1.4; overflow-wrap: anywhere; }
.book-copy small { font-size: 12px; color: var(--color-text-tertiary); }
/* A radio mark on the right: an empty ring, filled with a check once the book is chosen. */
.book-check { width: 18px; height: 18px; border: 1.5px solid var(--color-border-hover); border-radius: 50%; }
.book-card.selected .book-check { border-color: var(--color-brand); background: var(--color-brand) url("data:image/svg+xml,%3Csvg xmlns='http://www.w3.org/2000/svg' viewBox='0 0 12 12' fill='none' stroke='white' stroke-width='2' stroke-linecap='round' stroke-linejoin='round'%3E%3Cpath d='m3 6.2 2 2L9 4'/%3E%3C/svg%3E") center / 12px no-repeat; }
.book-card.selected, .book-card.selected:hover:not(:disabled), .unit-card.current {
  border-color: color-mix(in srgb, var(--color-brand) 55%, transparent);
  background: color-mix(in srgb, var(--color-brand) 7%, var(--color-surface-elevated));
}
.book-card.selected .book-icon, .summary-icon { background: var(--color-brand); color: var(--color-surface-elevated); }
.lesson-picker { display: grid; grid-template-columns: repeat(auto-fill, minmax(240px, 1fr)); gap: 10px; align-items: start; }
.unit-card { min-width: 0; display: grid; gap: 8px; padding: 8px 8px 12px; border: 1px solid var(--color-border); border-radius: var(--radius-lg); background: var(--color-surface-elevated); box-shadow: var(--shadow-rest); }
.lesson-node { display: flex; align-items: center; justify-content: space-between; gap: 10px; min-width: 0; text-align: left; }
.lesson-name { min-width: 0; overflow-wrap: anywhere; }
.lesson-count { flex-shrink: 0; font-size: 12px; color: var(--color-text-tertiary); font-variant-numeric: tabular-nums; }
/* The Unit header reads like a title, not a grey block: the label in the display face, its topic underneath. */
.unit-head { width: 100%; padding: 8px 10px; border-color: transparent; border-radius: var(--radius-md); background: transparent; line-height: 1.45; }
.unit-head .lesson-name { display: grid; gap: 1px; }
.unit-head strong { font-family: var(--font-display); font-size: 17px; font-weight: 600; letter-spacing: 0.02em; }
.unit-head small { font-size: 12px; color: var(--color-text-secondary); }
.unit-head .lesson-count { padding: 3px 9px; border-radius: 999px; background: var(--color-surface-subtle); }
.unit-head.selected small { color: inherit; opacity: 0.85; }
.unit-head.selected .lesson-count { background: color-mix(in srgb, var(--color-surface-elevated) 18%, transparent); }
.unit-sections { display: flex; flex-wrap: wrap; gap: 6px; padding: 0 8px; }
.chip { display: inline-flex; gap: 8px; padding: 6px 12px; margin-left: calc(var(--depth, 0) * 12px); border-radius: 999px; font-size: 13px; }
.lesson-node.selected, .lesson-node.selected:hover:not(:disabled) { border-color: var(--color-brand); background: var(--color-brand); color: var(--color-surface-elevated); }
.lesson-node.selected .lesson-count { color: inherit; opacity: 0.8; }

.picker-heading { display: flex; align-items: center; justify-content: space-between; }
/* The lesson path stays separate from the queue when the directory folds. */
.outline-summary { display: grid; grid-template-columns: auto minmax(0, 1fr) auto; align-items: center; gap: 12px; margin-bottom: 16px; scroll-margin-top: 12px; }
.outline-summary .summary-icon { background: transparent; color: var(--color-brand); width: 26px; }
.summary-icon :deep(svg) { width: 24px; height: 24px; }
.summary-copy { min-width: 0; display: grid; gap: 2px; line-height: 1.45; }
.summary-copy small { font-size: 12px; color: var(--color-text-secondary); overflow-wrap: anywhere; }
.summary-path { font-size: 18px; font-weight: 600; overflow-wrap: anywhere; }
/* The path keeps its plain " > " text for copy and search; a small chevron draws the step instead. */
.path-sep { display: inline-block; width: 10px; height: 14px; vertical-align: -1px; overflow: hidden; color: transparent; font-size: 0; }
.path-sep::before { content: ""; display: block; width: 10px; height: 14px; background: var(--color-text-tertiary);
  -webkit-mask: url("data:image/svg+xml,%3Csvg xmlns='http://www.w3.org/2000/svg' viewBox='0 0 12 16' fill='none' stroke='black' stroke-width='1.8' stroke-linecap='round' stroke-linejoin='round'%3E%3Cpath d='m4.5 4 4 4-4 4'/%3E%3C/svg%3E") center / contain no-repeat;
  mask: url("data:image/svg+xml,%3Csvg xmlns='http://www.w3.org/2000/svg' viewBox='0 0 12 16' fill='none' stroke='black' stroke-width='1.8' stroke-linecap='round' stroke-linejoin='round'%3E%3Cpath d='m4.5 4 4 4-4 4'/%3E%3C/svg%3E") center / contain no-repeat; }
.summary-change { min-height: 38px; padding: 0 17px; border-radius: var(--radius-full); font-size: 13px; font-weight: 600; color: var(--color-brand); }

/* A single queue surface keeps long Unit lists easy to scan. */
.listen-stage, .listen-main, .audio-list { min-width: 0; }
.queue { border: 1px solid var(--color-border); border-radius: var(--radius-xl); background: var(--paper-high); box-shadow: var(--shadow-rest); overflow: hidden; }
.queue-heading { display: flex; align-items: center; gap: 10px; padding: 20px 22px; border-bottom: 1px solid var(--color-border-subtle); }
.queue-heading svg { color: var(--color-brand); }
.queue-heading h3 { font-size: 16px; font-weight: 600; }
.queue-heading span { margin-left: auto; font-size: 13px; color: var(--color-text-tertiary); }
.audio-tracks { list-style: none; margin: 0; padding: 0; }
.audio-tracks li + li { border-top: 1px solid var(--color-border-subtle); }
.audio-track { width: 100%; display: flex; align-items: center; gap: 16px; padding: 14px 22px; text-align: left; border: 0; border-radius: 0; transition: background-color .2s var(--ease-out-quart); }
.audio-track:focus-visible { outline-offset: -3px; }
.audio-track.selected, .audio-track.selected:hover:not(:disabled) { background: linear-gradient(var(--color-brand-light), var(--color-brand-light)) left bottom / var(--progress) 2px no-repeat, var(--role-accent-soft); color: var(--color-brand); box-shadow: inset 3px 0 var(--color-brand); }
.track-number { flex: 0 0 25px; display: grid; place-items: center; color: var(--color-text-tertiary); font: 13px var(--font-sans); font-variant-numeric: tabular-nums; }
.selected .track-number { color: var(--color-brand); }
.track-copy { min-width: 0; flex: 1; display: grid; gap: 3px; overflow-wrap: anywhere; }
.track-copy strong { font-size: 15px; font-weight: 500; line-height: 1.45; }
.audio-track.selected .track-copy strong { font-weight: 600; }
.track-copy small { font-size: 12px; line-height: 1.4; color: var(--color-text-tertiary); }
.track-action { display: grid; place-items: center; width: 32px; height: 32px; border-radius: 50%; color: var(--color-text-tertiary); }
.audio-track:not(.selected) .track-action::before { content: ""; width: 11px; height: 12px; margin-left: 2px; background: currentColor; clip-path: polygon(0 0, 100% 50%, 0 100%); }
@media (hover: hover) {
  .audio-track:not(.selected):hover .track-action { background: var(--color-brand); color: var(--paper-high); }
}
.audio-track.selected .track-action { width: auto; font-size: 12px; font-weight: 600; color: var(--color-brand); }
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

/* The record label turns with playback, while the grooves reflect a fixed light. */
.audio-player {
  --deck: color-mix(in srgb, var(--color-feature-surface) 78%, var(--color-brand-deep));
  --bright: var(--color-on-feature);
  --soft: color-mix(in srgb, var(--bright) 76%, transparent);
  --hairline: color-mix(in srgb, var(--bright) 16%, transparent);
  --highlight: color-mix(in srgb, var(--gold) 55%, var(--color-on-feature));
  color: var(--bright);
  background: radial-gradient(ellipse at 50% 0, var(--color-brand-light) -40%, transparent 70%), var(--deck);
  border-radius: var(--radius-xl);
  box-shadow: var(--shadow-hover);
  margin-top: 16px;
  padding: 20px clamp(22px, 3cqi, 34px) 12px;
}
.audio-player :focus-visible { outline-color: var(--highlight); }
.player-head { display: grid; grid-template-columns: 1fr auto; align-items: center; gap: 12px; }
.player-state { display: flex; align-items: center; gap: 9px; font-size: 13px; font-weight: 500; color: var(--soft); }
.player-state .eq { color: var(--highlight); height: 15px; }
.player-cover { grid-column: 1 / -1; justify-self: center; width: clamp(128px, 19vh, 182px); }
.record {
  --disc: color-mix(in srgb, var(--color-feature-surface) 50%, black);
  display: grid;
  place-items: center;
  aspect-ratio: 1;
  border-radius: 50%;
  background:
    repeating-radial-gradient(circle, transparent 0 2px, rgba(255,255,255,.09) 2.5px, transparent 3px),
    conic-gradient(from 20deg, var(--disc), rgba(255,255,255,.18) 12%, var(--disc) 24% 49%, rgba(255,255,255,.14) 62%, var(--disc) 75%),
    var(--disc);
  box-shadow: inset 0 0 0 4px var(--disc), 0 0 0 1px var(--hairline), 0 14px 24px rgba(0,0,0,.33);
}
.record-label {
  width: 40%; aspect-ratio: 1; border-radius: 50%;
  background: radial-gradient(circle, var(--deck) 0 6%, var(--highlight) 7% 9%, transparent 10% 58%, var(--highlight) 59% 60%, transparent 61%),
    linear-gradient(30deg, var(--seal) 30%, var(--gold) 30% 35%, var(--highlight) 35% 40%, var(--color-accent-orange) 40%);
  box-shadow: 0 0 0 4px var(--disc);
  animation: spin-label 7s linear infinite paused;
}
.playing .record-label { animation-play-state: running; }
@keyframes spin-label { to { transform: rotate(1turn); } }
.player-title { grid-column: 1 / -1; min-width: 0; text-align: center; }
.player-title h3 { font: 600 22px/1.35 var(--font-display); overflow-wrap: anywhere; }
.player-title p { margin-top: 5px; font-size: 13px; line-height: 1.5; color: var(--soft); overflow-wrap: anywhere; }
.player-speed { grid-area: 1 / 2; position: relative; }
.player-speed > span, .progress-label { position: absolute; width: 1px; height: 1px; overflow: hidden; clip-path: inset(50%); }
.player-speed select { padding: 6px 24px 6px 12px; background: var(--hairline); border: 0; border-radius: var(--radius-full); color: var(--bright); font-size: 13px; cursor: pointer; appearance: none; }
.player-speed option { color: var(--ink); background: var(--paper-high); }
.player-speed::after { content: ''; position: absolute; right: 12px; width: 5px; height: 5px; border: solid var(--soft); border-width: 0 1.5px 1.5px 0; transform: translateY(-2px) rotate(45deg); pointer-events: none; }
.player-progress { display: block; margin-top: 8px; }
.player-progress input { display: block; appearance: none; width: 100%; height: 28px; margin: 0; background: transparent; cursor: pointer; }
.player-progress input::-webkit-slider-runnable-track { height: 4px; border-radius: var(--radius-full); background: linear-gradient(to right, var(--highlight) var(--progress), var(--hairline) var(--progress)); }
.player-progress input::-moz-range-track { height: 4px; border-radius: var(--radius-full); background: var(--hairline); }
.player-progress input::-moz-range-progress { height: 4px; background: var(--highlight); }
.player-progress input::-webkit-slider-thumb { appearance: none; width: 13px; height: 13px; margin-top: -4.5px; border-radius: 50%; background: var(--bright); }
.player-progress input::-moz-range-thumb { width: 13px; height: 13px; border: 0; border-radius: 50%; background: var(--bright); }
.player-time { display: flex; justify-content: space-between; font-size: 12px; color: var(--soft); font-variant-numeric: tabular-nums; }
.player-transport { display: flex; justify-content: space-between; align-items: center; max-width: 360px; margin: 4px auto 16px; }
.transport { position: relative; display: grid; place-items: center; width: 44px; height: 44px; padding: 0; border: 0; border-radius: 50%; background: transparent; color: var(--bright); font-size: 0; transition: background-color .2s var(--ease-out-quart), transform .2s var(--ease-out-quart); }
.transport::before { content: ""; position: absolute; inset: 0; margin: auto; width: 24px; height: 24px; background: currentColor; mask: var(--glyph) center / contain no-repeat; }
.transport:hover:not(:disabled) { background: var(--hairline); }
.transport:active:not(:disabled) { transform: scale(.94); }
.transport.toggle, .transport.toggle:hover:not(:disabled) { width: 60px; height: 60px; color: var(--deck); background: var(--bright); }
.transport.toggle::before { width: 28px; height: 28px; }
.transport.skip-back, .transport.skip-ahead { font-size: 10px; font-weight: 600; font-variant-numeric: tabular-nums; padding-top: 2px; }
.skip-back::before, .skip-ahead::before { display: none; }
.transport svg { position: absolute; width: 26px; height: 26px; stroke: currentColor; stroke-width: 1.6; stroke-linecap: round; stroke-linejoin: round; fill: none; }
.prev { --glyph: url("data:image/svg+xml,%3Csvg xmlns='http://www.w3.org/2000/svg' viewBox='0 0 24 24'%3E%3Crect x='5' y='5' width='2.4' height='14' rx='1'/%3E%3Cpath d='M19 6.2v11.6a1 1 0 0 1-1.5.9L9 12.9a1 1 0 0 1 0-1.8l8.5-5.8a1 1 0 0 1 1.5.9z'/%3E%3C/svg%3E"); }
.next { --glyph: url("data:image/svg+xml,%3Csvg xmlns='http://www.w3.org/2000/svg' viewBox='0 0 24 24'%3E%3Crect x='16.6' y='5' width='2.4' height='14' rx='1'/%3E%3Cpath d='M5 6.2v11.6a1 1 0 0 0 1.5.9l8.5-5.8a1 1 0 0 0 0-1.8L6.5 5.3A1 1 0 0 0 5 6.2z'/%3E%3C/svg%3E"); }
.play { --glyph: url("data:image/svg+xml,%3Csvg xmlns='http://www.w3.org/2000/svg' viewBox='0 0 24 24'%3E%3Cpath d='M8 5.3v13.4a1 1 0 0 0 1.5.9l10-6.7a1 1 0 0 0 0-1.7L9.5 4.4A1 1 0 0 0 8 5.3z'/%3E%3C/svg%3E"); }
.pause { --glyph: url("data:image/svg+xml,%3Csvg xmlns='http://www.w3.org/2000/svg' viewBox='0 0 24 24'%3E%3Crect x='6' y='5' width='4' height='14' rx='1.2'/%3E%3Crect x='14' y='5' width='4' height='14' rx='1.2'/%3E%3C/svg%3E"); }
.stop { --glyph: url("data:image/svg+xml,%3Csvg xmlns='http://www.w3.org/2000/svg' viewBox='0 0 24 24'%3E%3Crect x='6.5' y='6.5' width='11' height='11' rx='2'/%3E%3C/svg%3E"); }
.player-options { display: flex; align-items: center; justify-content: space-between; border-top: 1px solid var(--hairline); padding-top: 8px; gap: 6px; }
.transport.stop { display: flex; gap: 4px; width: auto; font-size: 12px; color: var(--soft); border-radius: var(--radius-sm); }
.transport.stop::before { position: static; width: 18px; height: 18px; }
.player-toggle { gap: 7px; min-height: 44px; color: var(--bright); cursor: pointer; white-space: nowrap; font-size: 12px; }
.player-toggle input { appearance: none; margin: 0; width: 30px; height: 18px; border-radius: var(--radius-full); cursor: pointer; background: var(--hairline); }
.player-toggle input::before { content: ""; display: block; width: 12px; height: 12px; margin: 3px; border-radius: 50%; background: var(--bright); transition: transform .2s var(--ease-out-quart); }
.player-toggle input:checked { background: var(--highlight); }
.player-toggle input:checked::before { transform: translateX(12px); background: var(--deck); }
.player-status { font-size: 13px; text-align: center; color: var(--soft); }
.player-status.alert { color: var(--color-accent-orange-border); }
.player-status.quiet { position: absolute; width: 1px; height: 1px; margin: 0; overflow: hidden; clip-path: inset(50%); }
@media (min-width: 768px) {
  @container (min-width: 640px) {
    .listen-stage.has-player { display: grid; grid-template-columns: max(292px, 41%) minmax(0, 1fr); align-items: start; gap: clamp(12px, 2cqi, 20px); }
    .has-player .listen-main { grid-area: 1 / 2; }
    .has-player .audio-player { grid-area: 1 / 1; position: sticky; top: 14px; margin-top: 0; }
  }
}
@media (max-width: 767px) {
  .book-list, .lesson-picker { grid-template-columns: minmax(0, 1fr); }
  .book-card { padding: 12px 14px; }
  .audio-picker { gap: 18px; }
  /* Units stack as compact rows on phones: the header line, then the Section chips. */
  .unit-card { gap: 6px; padding: 6px 6px 10px; }
  .unit-head { padding: 6px 8px; }
  .unit-head strong { font-size: 16px; }
  .unit-sections { padding: 0 6px; }
  .outline-summary { gap: 8px; margin-bottom: 12px; }
  .summary-path { font-size: 14px; }
  .summary-change { padding-inline: 12px; }
  .queue { border-radius: var(--radius-lg); }
  .queue-heading { padding: 12px 14px; }
  .queue-heading h3 { font-size: 14px; }
  .queue-heading span { font-size: 12px; }
  .audio-track { gap: 10px; padding: 9px 14px; }
  .track-copy strong { font-size: 14px; }
  .track-number { flex-basis: 20px; }
  .audio-player { position: sticky; bottom: 0; z-index: 2; margin-top: 12px; padding: 14px 16px 4px; border-radius: var(--radius-lg); box-shadow: var(--shadow-elevated); }
  /* Cover the shell padding so scrolling rows cannot peek out beneath the dock. */
  .audio-player::after { content: ""; position: absolute; inset: 100% 0 auto; height: 26px; background: var(--color-surface); }
  .has-player .audio-track { scroll-margin-bottom: 226px; }
  .player-head { grid-template-columns: 46px minmax(0, 1fr) auto; gap: 10px; }
  .player-state { display: none; }
  .player-cover { width: 46px; grid-column: 1; }
  .record { box-shadow: inset 0 0 0 1px var(--disc), 0 0 0 1px var(--hairline); }
  .record-label { box-shadow: none; }
  .player-title { grid-column: 2; text-align: left; }
  .player-title h3, .player-title p { overflow: hidden; text-overflow: ellipsis; white-space: nowrap; }
  .player-title h3 { font: 600 15px/1.4 var(--font-sans); }
  .player-title p { margin-top: 2px; font-size: 11px; }
  .player-speed { grid-area: 1 / 3; }
  .player-progress { margin-top: 4px; }
  .player-time { font-size: 11px; }
  .player-transport { margin: 0 auto 8px; }
  .transport.toggle, .transport.toggle:hover:not(:disabled) { width: 50px; height: 50px; }
  .player-options { padding-top: 0; }
  .player-status:not(.quiet) { padding-bottom: 6px; }
}
@media (max-width: 359px) {
  .player-head { grid-template-columns: minmax(0, 1fr) auto; }
  .player-title { grid-column: 1; }
  .player-cover { display: none; }
  .player-speed { grid-column: 2; }
}
@media (prefers-reduced-motion: reduce) {
  .playing .eq i, .record-label { animation: none; }
  .audio-track, .book-card, .transport, .player-toggle input::before { transition: none; }
}
</style>
