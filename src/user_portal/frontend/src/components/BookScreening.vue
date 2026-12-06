<template>
  <section id="book-screening" class="screening" aria-label="单词筛查" tabindex="-1">
    <template v-if="s.view === 'card'">
      <div class="heading"><strong>单词筛查</strong>
        <div class="heading-links">
          <a href="/guides/book-screening.html" target="_blank" rel="noopener" aria-label="单词筛查使用说明" title="单词筛查使用说明"><span aria-hidden="true">?</span></a>
          <button v-if="s.active" class="link" :disabled="s.busy" @click="s.pick">更换词书</button>
        </div>
      </div>
      <template v-if="s.task">
        <h3>{{ s.task.bookName }}</h3>
        <div class="progress-text"><span>已筛 <b>{{ s.task.answered.toLocaleString() }}</b> / {{ s.task.total.toLocaleString() }} 词</span>
          <span>{{ Math.floor(100 * (s.task.answered + s.task.skipped) / s.task.total) }}%</span></div>
        <progress :value="s.task.answered + s.task.skipped" :max="s.task.total" aria-label="词书进度"></progress>
        <p v-if="s.task.skipped">另有 {{ s.task.skipped }} 个词因无法出题已跳过</p>
        <p v-if="!s.active">本书筛查完成</p>
      </template>
      <p v-else-if="s.ready">从一本词书中筛出需要加入生词本的词。</p>
      <div v-if="s.ready" class="actions">
        <button class="primary" :disabled="s.busy" @click="s.active ? s.resume() : s.pick()">{{ s.active ? '继续筛查 →' : '选择词书，开始筛查' }}</button>
        <button v-if="s.pending" class="link" :disabled="s.busy" @click="s.candidates()">查看待加入的 {{ s.pending }} 个词 ›</button>
      </div>
    </template>

    <template v-if="s.view === 'books'">
      <div class="heading"><strong>选择筛查词书</strong><button class="link" @click="s.close">返回</button></div>
      <label for="screen-book">{{ s.active ? '当前词书的进度已保存，换回来可以继续。' : '每次筛查一本书，进度自动保存。' }}</label>
      <select id="screen-book" v-model="s.selectedBook" :disabled="s.busy">
        <option disabled value="">请选择词书</option>
        <option v-for="book in s.books" :key="book.id" :value="book.id">{{ book.bookName }}</option>
      </select>
      <p v-if="!s.busy && !s.error && !s.books.length">{{ s.active ? '暂无其他可选词书' : '暂无可筛查的词书' }}</p>
      <button class="primary" :disabled="!s.selectedBook || s.busy" @click="s.start">{{ s.active ? '切换并继续' : '开始筛查' }}</button>
    </template>

    <template v-if="s.view === 'candidates'">
      <div class="heading"><strong>待加入生词本 · {{ s.pending }}</strong>
        <div class="actions">
          <button v-if="s.reviewable" :disabled="s.busy" @click="s.reviewAll">复核全部错词（{{ s.reviewable }}）</button>
          <button class="link" @click="s.close">返回</button>
        </div>
      </div>
      <p v-if="!s.rows.length">暂无待加入的词</p>
      <div v-for="row in s.rows" :key="row.questionId" class="candidate">
        <label><input v-model="s.selected" type="checkbox" :value="row.questionId" :disabled="s.busy" />
          <span><b>{{ row.word }}</b><template v-if="row.outcome === 'unknown' || row.review">　{{ row.meaning }}</template>
            <small>{{ row.bookName }} · {{ row.review ? '已复核' : row.outcome === 'unknown' ? '想不起来' : '待复核' }}</small>
          </span>
        </label>
      </div>
      <div class="actions">
        <button v-if="s.rows.length" class="primary" :disabled="s.busy || !s.selected.length" @click="s.addSelected">加入所选 {{ s.selected.length }} 个词</button>
        <button v-if="s.page > 1" :disabled="s.busy" @click="s.candidates(s.page - 1)">上一页</button>
        <button v-if="s.page * 50 < s.pending" :disabled="s.busy" @click="s.candidates(s.page + 1)">下一页</button>
      </div>
    </template>

    <VocabularyLearning v-if="s.view === 'question'" :screening="s" />
    <p v-if="s.error && s.view !== 'question'" role="alert">{{ s.error }} <button @click="s.retry">重试</button></p>
    <p v-if="s.busy && !s.ready" role="status">正在读取筛查进度…</p>
  </section>
</template>

<script setup lang="ts">
import { onBeforeUnmount, reactive, watch } from 'vue'
import { useBookScreening } from '../composables/useBookScreening'
import VocabularyLearning from './VocabularyLearning.vue'
const props = defineProps<{ studentId: string; fetcher: (url: string, options?: RequestInit) => Promise<Response> }>()
const emit = defineEmits<{ changed: []; session: [boolean] }>()
const s = reactive(useBookScreening(props.studentId, props.fetcher, () => emit('changed')))
watch(() => s.view, view => emit('session', view === 'question'))
onBeforeUnmount(() => emit('session', false))
</script>

<style scoped>
.heading-links {display:flex;align-items:center;gap:8px;flex-wrap:wrap}.heading-links a {display:grid;place-items:center;min-width:44px;min-height:44px;color:var(--color-primary,#315d49);text-decoration:none}.heading-links a span {display:grid;place-items:center;width:20px;height:20px;border:1.5px solid currentColor;border-radius:50%;font:600 14px/1 sans-serif}
.screening { margin:16px clamp(16px,3vw,24px) 0; padding:16px; border:1px solid var(--color-border); border-radius:12px; background:color-mix(in srgb,var(--color-primary,#315d49) 8%,var(--color-surface-elevated)); display:grid; gap:12px; min-width:0 }
.heading,.actions,.progress-text,.candidate { display:flex; align-items:center; justify-content:space-between; gap:10px }
.actions { flex-wrap:wrap }.heading strong { font-size:.95rem }
.screening h3,.screening p {margin:0}.screening h3 { font-size:1.3rem }.progress-text,small { font-size:.82rem }
progress {width:100%;height:6px;border:0;border-radius:9px;overflow:hidden;appearance:none;background:#d6dfd2}
progress::-webkit-progress-bar {background:#d6dfd2}progress::-webkit-progress-value {background:#376c51}progress::-moz-progress-bar {background:#376c51}
button,select {font:inherit;color:inherit;border:1px solid var(--color-border);border-radius:9px;background:var(--color-surface-elevated);min-height:42px;padding:8px 13px}
select {width:100%}button {cursor:pointer}button:disabled {opacity:.6;cursor:default}.primary {background:#285440;color:white;font-weight:650;border-color:#285440}
.link {background:transparent;color:var(--color-primary,#315d49);border:0;padding-inline:0}.candidate {border-top:1px solid var(--color-border);padding-top:8px}.candidate label {display:flex;align-items:center;gap:8px;overflow-wrap:anywhere}.candidate small {display:block}
</style>
