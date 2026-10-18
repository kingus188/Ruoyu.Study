<template>
  <section class="textbook-audio" aria-label="教材录音">
    <header>
      <h2>教材录音</h2>
      <p>选教材、选单元，点击想听的录音。不需要先创建单词计划。</p>
    </header>
    <p v-if="!studentId" class="audio-hint">请先选择关联学生</p>
    <template v-else>
      <div class="audio-selection">
        <label>教材
          <select aria-label="教材" :value="bookId" :disabled="loading === 'books'" @change="selectBook(($event.target as HTMLSelectElement).value)">
            <option value="">请选择教材</option>
            <option v-for="book in books" :key="book.id" :value="book.id">{{ book.bookName }}</option>
          </select>
        </label>
        <label>单元
          <select aria-label="单元" :value="unitId" :disabled="!bookId || loading === 'books' || loading === 'units'" @change="selectUnit(($event.target as HTMLSelectElement).value)">
            <option value="">请选择单元</option>
            <option v-for="unit in units" :key="unit.id" :value="unit.id">{{ unit.number }} · {{ unit.title || '未命名单元' }}</option>
          </select>
        </label>
      </div>
      <div v-if="error" class="audio-error" role="alert">
        <p>{{ error }}</p><button type="button" @click="retryCatalog">重试目录</button>
      </div>
      <p v-else-if="loading" role="status" class="audio-hint">{{ loading === 'books' ? '正在加载教材…' : loading === 'units' ? '正在加载单元…' : '正在加载录音…' }}</p>
      <template v-else-if="ready">
        <p v-if="!books.length" class="audio-hint">暂无可选教材</p>
        <p v-else-if="!bookId" class="audio-hint">请选择一本教材开始浏览</p>
        <p v-else-if="!units.length" class="audio-hint">这本教材暂无单元，请选择其他教材</p>
        <p v-else-if="!unitId" class="audio-hint">请选择单元查看录音</p>
        <template v-else>
          <p v-if="!tracks.length" class="audio-hint">本页暂无录音，可选择其他单元或返回上一页</p>
          <ol v-else class="audio-tracks" aria-label="单元录音" :start="(page - 1) * pageSize + 1">
            <li v-for="(track, index) in tracks" :key="track.id">
              <button type="button" class="audio-track" :class="{ selected: selectedTrack?.id === track.id }" :aria-pressed="selectedTrack?.id === track.id" :aria-label="`播放 ${track.title}`" @click="chooseTrack(track)">
                <span class="track-number" aria-hidden="true">{{ (page - 1) * pageSize + index + 1 }}</span>
                <span class="track-copy"><strong>{{ track.title }}</strong><span>顺序 {{ track.displayOrder }} · {{ formatTime(track.durationSeconds) }}</span></span>
                <span class="track-action" aria-hidden="true">{{ selectedTrack?.id === track.id ? '当前' : '播放' }}</span>
              </button>
            </li>
          </ol>
          <nav v-if="totalPage > 1 || page > 1" class="audio-pagination" aria-label="录音分页">
            <button type="button" :disabled="page <= 1" @click="loadPage(page - 1)">上一页</button>
            <span>第 {{ page }} / {{ totalPage }} 页 · 共 {{ totalCount }} 条</span>
            <button type="button" :disabled="page >= totalPage" @click="loadPage(page + 1)">下一页</button>
          </nav>
        </template>
      </template>
      <section v-if="selectedTrack" ref="playerPanel" class="audio-player" aria-label="当前录音播放器">
        <div class="player-title"><span>正在听</span><h3>{{ selectedTrack.title }}</h3></div>
        <div class="player-transport">
          <button type="button" :disabled="!canPrevious || !!loading" @click="previous">上一首</button>
          <button type="button" class="player-primary" @click="play">播放</button>
          <button type="button" @click="pause">暂停</button>
          <button type="button" @click="stop">停止</button>
          <button type="button" :disabled="!canNext || !!loading" @click="next">下一首</button>
        </div>
        <label class="player-progress">播放进度
          <input aria-label="播放进度" type="range" min="0" :max="duration" step="0.1" :value="position" :aria-valuetext="`${formatTime(position)} / ${formatTime(duration)}`" @input="seek(Number(($event.target as HTMLInputElement).value))" />
        </label>
        <div class="player-options">
          <span class="player-time">{{ formatTime(position) }} / {{ formatTime(duration) }}</span>
          <label>速度
            <select aria-label="速度" :value="speed" @change="setSpeed(Number(($event.target as HTMLSelectElement).value))">
              <option v-for="value in speeds" :key="value" :value="value">{{ value }}×</option>
            </select>
          </label>
          <label class="player-loop"><input type="checkbox" :checked="loop" @change="setLoop(($event.target as HTMLInputElement).checked)" />单曲循环</label>
        </div>
        <p class="player-status" role="status" aria-live="polite">{{ mediaMessage || (linkLoading ? '正在获取播放链接…' : mediaLoading ? '正在加载录音…' : playing ? '播放中' : '已暂停；点击播放可继续') }}</p>
        <p class="audio-note">上一首、下一首由你选择；播放结束后不会自动连播。</p>
      </section>
    </template>
  </section>
</template>

<script setup lang="ts">
import { nextTick, ref } from 'vue'
import { useTextbookAudio } from '../composables/useTextbookAudio'
import type { TextbookTrack } from '../types/textbookAudio'

const { studentId, books, units, bookId, unitId, tracks, page, pageSize, totalCount, totalPage, loading, ready, error,
  selectedTrack, linkLoading, mediaLoading, playing, position, duration, speed, speeds, loop, mediaMessage, canPrevious, canNext,
  selectBook, selectUnit, loadPage, retryCatalog, startTrack, play, pause, stop, seek, setSpeed, setLoop, previous, next } = useTextbookAudio()
const playerPanel = ref<HTMLElement | null>(null)

async function chooseTrack(track: TextbookTrack) {
  const student = studentId.value
  const operation = startTrack(track)
  await nextTick()
  if (studentId.value === student && selectedTrack.value?.id === track.id
    && selectedTrack.value.bookId === track.bookId && selectedTrack.value.unitId === track.unitId)
    playerPanel.value?.scrollIntoView({ behavior: 'smooth', block: 'nearest' })
  await operation
}

function formatTime(seconds: number) {
  const whole = Math.max(0, Math.floor(seconds))
  return `${Math.floor(whole / 60)}:${String(whole % 60).padStart(2, '0')}`
}
</script>

<style scoped>
.textbook-audio { min-width: 0; color: var(--color-text-primary); }
h2, h3, p { margin: 0; }
h2 { font-size: 21px; }
header p { margin-top: 8px; color: var(--color-text-secondary); font-size: 14px; line-height: 1.7; }
.audio-selection { display: grid; grid-template-columns: repeat(2, minmax(0, 1fr)); gap: 16px; margin: 24px 0; }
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
.audio-tracks { list-style: none; margin: 0; padding: 0; display: grid; gap: 8px; }
.audio-track { width: 100%; display: flex; align-items: center; gap: 14px; padding: 16px; text-align: left; }
.audio-track.selected { border-color: var(--color-brand); background: var(--color-surface-subtle); }
.track-number { flex: 0 0 24px; color: var(--color-text-tertiary); font-family: var(--font-mono); }
.track-copy { min-width: 0; flex: 1; display: grid; gap: 6px; overflow-wrap: anywhere; }
.track-copy strong { font-size: 15px; font-weight: 500; }
.track-copy > span, .track-action { font-size: 12px; color: var(--color-text-tertiary); }
.track-action { flex-shrink: 0; }
.audio-pagination { display: flex; justify-content: space-between; align-items: center; flex-wrap: wrap; gap: 10px; margin-top: 16px; font-size: 12px; color: var(--color-text-secondary); }
.audio-player { margin-top: 24px; padding: 20px; border: 1px solid var(--color-border); border-radius: var(--radius-lg); background: var(--color-surface-subtle); }
.player-title > span { font-size: 11px; letter-spacing: 0.1em; color: var(--color-text-tertiary); }
h3 { margin-top: 6px; font-size: 18px; line-height: 1.5; overflow-wrap: anywhere; }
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
@media (max-width: 480px) {
  .audio-selection { grid-template-columns: minmax(0, 1fr); gap: 14px; }
  .audio-player { padding: 16px; }
  .player-transport button { padding: 10px 12px; }
}
</style>
