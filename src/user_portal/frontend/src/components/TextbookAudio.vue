<template>
  <section class="textbook-audio" aria-label="听课文">
    <header>
      <h2>听课文</h2>
      <p>选教材、选课文，自动连播这篇课文的全部录音。不需要先创建单词计划。</p>
    </header>
    <p v-if="!studentId" class="audio-hint">请先选择关联学生</p>
    <template v-else>
      <div class="audio-selection">
        <label>教材
          <select aria-label="教材" :value="documentId" :disabled="loading === 'documents'" @change="selectDocument(($event.target as HTMLSelectElement).value)">
            <option value="">请选择教材</option>
            <option v-for="item in documents" :key="item.id" :value="item.id">{{ documentLabel(item) }}</option>
          </select>
        </label>
      </div>
      <div v-if="error" class="audio-error" role="alert">
        <p>{{ error }}</p><button type="button" @click="retryCatalog">重试目录</button>
      </div>
      <p v-else-if="loading === 'documents' || loading === 'structure'" role="status" class="audio-hint">{{ loading === 'documents' ? '正在加载教材…' : '正在加载课文目录…' }}</p>
      <template v-else-if="ready || loading === 'audio'">
        <p v-if="!documents.length" class="audio-hint">暂无带录音的教材</p>
        <p v-else-if="!documentId" class="audio-hint">请选择一本教材开始浏览</p>
        <p v-else-if="!audioNodes.length" class="audio-hint">这本教材暂无录音，请选择其他教材</p>
        <div v-else class="audio-browser" :class="{ 'outline-collapsed': selectedNode && !outlineOpen }">
          <div v-if="selectedNode" ref="summaryBar" class="outline-summary">
            <span><small>当前课文</small>{{ selectedNode.path }}</span>
            <button type="button" :aria-expanded="outlineOpen" @click="outlineOpen = !outlineOpen">{{ outlineOpen ? '收起目录' : '更换课文' }}</button>
          </div>
          <nav class="audio-outline" aria-label="课文目录">
            <ul>
              <li v-for="row in outline" :key="row.node.id" :style="{ '--depth': row.depth }">
                <button type="button" class="outline-node" :class="{ selected: nodeId === row.node.id, branch: row.node.children.length > 0 }" :aria-pressed="nodeId === row.node.id" :title="row.node.path" @click="chooseNode(row.node.id)">
                  <span class="outline-name">{{ row.node.name }}</span>
                  <span class="outline-count">{{ row.total }} 条</span>
                </button>
              </li>
            </ul>
          </nav>
          <div class="audio-list">
            <p v-if="loading === 'audio'" role="status" class="audio-hint">正在加载录音…</p>
            <p v-else-if="!selectedNode" class="audio-hint">请在目录中选择课文</p>
            <template v-else>
              <h3 class="list-title">{{ selectedNode.path }}</h3>
              <p v-if="!tracks.length" class="audio-hint">这篇课文暂无录音，可选择其他课文</p>
              <ol v-else class="audio-tracks" aria-label="课文录音">
                <li v-for="(track, index) in tracks" :key="track.id">
                  <button type="button" class="audio-track" :class="{ selected: selectedTrack?.id === track.id }" :aria-pressed="selectedTrack?.id === track.id" :aria-label="`播放 ${audioTitle(track.fileName)}`" @click="chooseTrack(track)">
                    <span class="track-number" aria-hidden="true">{{ index + 1 }}</span>
                    <span class="track-copy"><strong>{{ audioTitle(track.fileName) }}</strong><small v-if="track.nodeId !== nodeId">{{ track.nodeName }}</small></span>
                    <span class="track-action" aria-hidden="true">{{ selectedTrack?.id === track.id ? '当前' : '播放' }}</span>
                  </button>
                </li>
              </ol>
            </template>
          </div>
        </div>
      </template>
      <section v-if="selectedTrack" ref="playerPanel" class="audio-player" aria-label="当前录音播放器">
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
        <p class="audio-note">选择课文后从第一条开始连播，Unit 会连同其下各个 Section 一起播放，播完本课文最后一条后停止；上一首、下一首按目录顺序切换。</p>
      </section>
    </template>
  </section>
</template>

<script setup lang="ts">
import { nextTick, ref, watch } from 'vue'
import { audioTitle, useTextbookAudio } from '../composables/useTextbookAudio'
import type { TextbookDocument, TextbookTrack } from '../types/textbookAudio'

const { studentId, documents, outline, audioNodes, selectedNode, documentId, nodeId, tracks, loading, ready, error,
  selectedTrack, linkLoading, mediaLoading, playing, position, duration, speed, speeds, loop, continuous, mediaMessage, canPrevious, canNext,
  selectDocument, selectNode, retryCatalog, unlock, startTrack, play, pause, stop, seek, setSpeed, setLoop, setContinuous, previous, next } = useTextbookAudio()
const playerPanel = ref<HTMLElement | null>(null), summaryBar = ref<HTMLElement | null>(null)
// Phones show one column: the outline folds away after a choice so the recordings and player stay on screen.
const outlineOpen = ref(true)
watch(documentId, () => { outlineOpen.value = true })

// Taps unlock the shared media element before anything is awaited, so automatic playback is allowed on phones.
async function chooseNode(id: string) {
  unlock()
  outlineOpen.value = false
  const operation = selectNode(id)
  // Scroll once the playlist has rendered; before that the page may be too short to bring it up.
  await new Promise<void>(resolve => {
    const stopWatching = watch(loading, value => { if (value !== 'audio') { stopWatching(); resolve() } }, { immediate: false })
    if (loading.value !== 'audio') { stopWatching(); resolve() }
  })
  await nextTick()
  if (nodeId.value === id && typeof window !== 'undefined' && window.matchMedia?.('(max-width: 767px)').matches)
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

function documentLabel(item: TextbookDocument) {
  const facts = [item.subject, item.grade].filter(Boolean).join(' · ')
  return `${item.title}${facts ? `（${facts}）` : ''}`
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
.audio-selection { display: grid; grid-template-columns: minmax(0, 420px); gap: 16px; margin: 24px 0; }
label { display: flex; gap: 8px; align-items: center; font-size: 13px; color: var(--color-text-secondary); }
.audio-selection label { flex-direction: column; align-items: stretch; }
select { min-width: 0; max-width: 100%; padding: 10px; border: 1px solid var(--color-border); border-radius: var(--radius-sm); background: var(--color-surface-elevated); color: var(--color-text-primary); font: inherit; }
button { padding: 10px 14px; border: 1px solid var(--color-border); border-radius: var(--radius-sm); background: var(--color-surface-elevated); color: var(--color-text-primary); cursor: pointer; font: inherit; font-size: 13px; }
button:hover:not(:disabled) { border-color: var(--color-border-hover); background: var(--color-surface-subtle); }
button:disabled, select:disabled { opacity: 0.55; cursor: default; }
button:focus-visible, select:focus-visible, input:focus-visible { outline: 2px solid var(--color-brand); outline-offset: 3px; }
.audio-hint { padding: 24px 0; color: var(--color-text-secondary); font-size: 14px; line-height: 1.7; }
.audio-error { padding: 16px; border: 1px solid var(--color-accent-red-border); border-radius: var(--radius-md); background: var(--color-accent-red-bg); color: var(--color-accent-red); }
.audio-error p { margin-bottom: 12px; }
.audio-browser { display: grid; grid-template-columns: minmax(200px, 300px) minmax(0, 1fr); gap: 24px; align-items: start; }
.audio-outline ul { list-style: none; margin: 0; padding: 0; display: grid; gap: 4px; }
.audio-outline li { min-width: 0; padding-left: calc(var(--depth, 0) * 14px); }
.outline-node { width: 100%; display: flex; justify-content: space-between; align-items: center; gap: 10px; padding: 9px 12px; text-align: left; }
.outline-node.selected { border-color: var(--color-brand); background: var(--color-surface-subtle); }
.outline-node.branch { font-weight: 600; }
.outline-summary { display: none; }
.outline-name { min-width: 0; overflow-wrap: anywhere; }
.outline-count { flex-shrink: 0; font-size: 11px; color: var(--color-text-tertiary); }
.audio-list { min-width: 0; }
.list-title { margin-bottom: 12px; font-size: 15px; line-height: 1.5; overflow-wrap: anywhere; }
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
  .audio-browser { grid-template-columns: minmax(0, 1fr); gap: 14px; }
  .outline-summary { display: flex; align-items: center; justify-content: space-between; gap: 12px; padding: 12px 14px; border: 1px solid var(--color-brand); border-radius: var(--radius-md); background: var(--color-surface-subtle); }
  .outline-summary > span { min-width: 0; display: grid; gap: 2px; font-size: 14px; line-height: 1.5; overflow-wrap: anywhere; }
  .outline-summary small { font-size: 11px; color: var(--color-text-tertiary); }
  .outline-summary button { flex-shrink: 0; }
  .audio-browser.outline-collapsed .audio-outline { display: none; }
  .audio-browser .list-title { display: none; }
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
