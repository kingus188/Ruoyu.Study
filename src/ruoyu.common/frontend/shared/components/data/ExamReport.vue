<template>
  <section class="exam-report ip-panel" :aria-label="section === 2 ? '已确认的关联错题' : '分析报告'">
    <div v-show="section === 1">
      <div class="report-tools">
        <label v-if="entries.length && !editing">发布记录
          <select class="ip-select" :value="revision" :disabled="loading" @change="changeRevision">
            <option v-for="entry in entries" :key="entry.revision" :value="entry.revision">
              第 {{ entry.revision }} 版 · {{ new Date(entry.publishedAt).toLocaleDateString('zh-CN') }}
            </option>
          </select>
        </label>
        <strong v-else>{{ editing ? '教师草稿' : '试卷分析' }}</strong>
        <button v-if="teacher" type="button" @click="toggleEditor">{{ editing ? '查看已发布版本' : '编辑分析' }}</button>
      </div>
      <ExamReportEditor v-if="teacher && started" v-show="editing" ref="editor" :request="request"
        :page-count="pageCount" :exam-id="examId" @page="emit('page', $event)" @published="published" />
      <template v-if="!editing">
        <p v-if="loading && !report" role="status">正在读取报告…</p>
        <p v-else-if="!error && !report" class="no-data">这份试卷还没有已发布的分析。原卷和批注仍可查看。</p>
        <template v-if="report">
          <p v-if="report.publication.stale" class="ip-alert" role="status">原卷资料已有变化。以下为发布时的分析，当前成绩和批注请查看原卷。</p>
          <ExamReportReader :key="report.publication.revision" :report="report" @page="emit('page', $event)" />
        </template>
      </template>
    </div>
    <section v-if="section === 2">
      <h3>本卷已确认错题</h3>
      <p v-if="!loading && !error && !items.length" class="no-data">这份试卷暂无已确认的错题。</p>
      <article v-for="(item, i) in items" :key="item.id" class="linked-item">
        <strong>{{ i + 1 }}　{{ item.statement || '请对照原卷查看题目' }}</strong>
        <p v-if="item.studentAnswer">我的作答　{{ item.studentAnswer }}</p>
        <p>参考答案　{{ item.referenceAnswer || '待核实' }}</p>
        <p v-if="item.explanation">{{ item.explanation }}</p>
      </article>
      <p v-if="loading" role="status">正在读取错题…</p>
      <button v-else-if="more && !error" type="button" @click="load(true)">加载更多错题</button>
    </section>
    <p v-if="error && !(section === 1 && editing)" class="ip-alert" role="alert">{{ error }} <button type="button" @click="load()">重试</button></p>
  </section>
</template>

<script setup lang="ts">
import { computed, onBeforeUnmount, ref, shallowRef, watch } from 'vue'
import type { EmendaFetcher } from '../../types/emenda'
import type { CorrectionPage, ExamCorrection, Publication, PublishedReport } from '../../types/examReport'
import { reportApi, ReportFailure, reportMessage } from '../../utils/examReport'
import ExamReportReader from './ExamReportReader.vue'
import ExamReportEditor from './ExamReportEditor.vue'

const props = defineProps<{ path: string; fetcher: EmendaFetcher; teacher: boolean; section: number; pageCount: number }>()
const emit = defineEmits<{ denied: []; page: [position: number] }>()
const request = reportApi(props.fetcher, props.path, () => emit('denied'))
const examId = props.path.slice(props.path.lastIndexOf('/') + 1)
const report = shallowRef<PublishedReport>()
const revision = ref<number>()
const entries = ref<Publication[]>([])
const items = ref<ExamCorrection[]>([])
const more = ref(false)
const editing = ref(false)
const started = ref(false)
const editor = ref<InstanceType<typeof ExamReportEditor>>()
defineExpose({
  dirty: computed(() => editor.value?.dirty),
  writing: computed(() => editor.value?.busy),
})
const loading = ref(false)
const error = ref('')
let page = 0
let pending: AbortController | undefined

function toggleEditor() {
  editing.value = !editing.value
  if (editing.value) {
    pending?.abort()
    if (started.value) void editor.value?.recheck()
    started.value = true
  } else void load()
}
function published() {
  editing.value = started.value = false
  revision.value = undefined
  void load()
}
function changeRevision(event: Event) {
  revision.value = Number((event.target as HTMLSelectElement).value)
  void load()
}
async function load(append = false) {
  pending?.abort()
  const { signal } = pending = new AbortController()
  loading.value = true
  error.value = ''
  report.value = undefined
  if (!append) { items.value = []; more.value = false; page = 0 }
  try {
    if (props.section === 2) {
      const result = await request<CorrectionPage>('corrections?page=' + (page + 1), signal)
      if (signal.aborted) return
      if (result.examId !== examId) throw new Error('Wrong exam')
      items.value.push(...result.items)
      more.value = result.hasMore
      page++
    } else {
      const history = await request<Publication[]>('report/history', signal)
      if (signal.aborted) return
      entries.value = history
      if (!history.length) return
      if (!history.some(e => e.revision === revision.value)) revision.value = history[0].revision
      const result = await request<PublishedReport>('report/published?revision=' + revision.value, signal)
      if (!signal.aborted && result.publication.revision === revision.value) report.value = result
    }
  } catch (e) {
    if (!signal.aborted) error.value = e instanceof ReportFailure && e.detail.errorCode === 'report_not_found'
      ? '该版本暂时不可用，请刷新发布记录。' : reportMessage(e)
  } finally {
    if (!signal.aborted) loading.value = false
  }
}
watch(() => props.section, section => {
  pending?.abort()
  if (section === 1 && editing.value) void editor.value?.recheck()
  else if (section) void load()
}, { immediate: true })
onBeforeUnmount(() => pending?.abort())
</script>

<style scoped>
.exam-report { min-width: 0; padding: clamp(14px, 3vw, 32px); overflow-wrap: anywhere; }
.report-tools { display: flex; align-items: center; justify-content: space-between; flex-wrap: wrap; gap: 10px; border-bottom: 1px solid var(--line); padding-bottom: 14px; margin-bottom: 18px; }
.report-tools label { font-size: 13px; color: var(--ink-muted); }
.report-tools select { margin-left: 8px; max-width: 100%; min-height: 42px; border-radius: var(--radius-md); border: 1px solid var(--line); color: var(--ink); padding-inline: 10px; background: var(--paper-high); font: inherit; font-size: 14px; }
.exam-report :deep(button:not(.reading button, aside button)) { border: 1px solid var(--line); background: var(--paper-high); padding: 8px 14px; border-radius: var(--radius-full); color: var(--color-brand); cursor: pointer; font: inherit; font-size: 14px; min-height: 42px; }
.exam-report :deep(button:disabled) { opacity: .55; cursor: default; }
.exam-report :deep(button:hover:not(:disabled)) { border-color: var(--color-brand); }
.exam-report :deep(button.primary) { background: var(--color-brand); color: var(--color-on-brand); }
.no-data { color: var(--ink-soft); line-height: 1.7; padding-block: 20px; text-align: center; }
.linked-item { border-top: 1px solid var(--line); padding: 18px 0; white-space: pre-wrap; line-height: 1.7; }
.linked-item p { margin-block: 8px; }
</style>
