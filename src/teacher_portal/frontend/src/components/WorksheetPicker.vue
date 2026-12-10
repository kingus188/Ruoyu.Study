<template>
  <div class="worksheet-entry">
    <div>
      <b>题库题单</b
      ><small v-if="selected.length"
        >{{ selected.length }} 道题 · {{ approved ? '已预览 A4 PDF' : '待预览' }}</small
      >
    </div>
    <button type="button" class="outline" :disabled="disabled || !subject" @click="open">
      {{ selected.length ? '查看题单' : '从题库选题' }}
    </button>
  </div>
  <Teleport to="body"
    ><dialog ref="dialog" class="worksheet-dialog" @close="opened = false" @cancel="cancel">
      <header>
        <div>
          <small>{{ studentName }} · {{ subjectName }}</small>
          <h2 class="dialog-title">{{ tab === 'pdf' ? 'A4 题单预览' : '从题库选题' }}</h2>
        </div>
        <button type="button" class="close" aria-label="返回作业表单" @click="dialog?.close()">×</button>
      </header>
      <nav v-if="tab !== 'pdf'" aria-label="选题视图">
        <button :class="{ current: tab === 'catalog' }" @click="tab = 'catalog'">浏览题库</button>
        <button :class="{ current: tab === 'cart' }" @click="tab = 'cart'">
          已选题单 <b>{{ selected.length }}</b>
        </button>
      </nav>
      <main>
        <template v-if="tab === 'catalog'">
          <div class="filters">
            <label
              >年级<select v-model="grade" aria-label="年级">
                <option v-for="g in grades" :key="g.value" :value="g.value">{{ g.displayName }}</option>
              </select></label
            >
            <label
              >题型<select v-model="type" aria-label="题型">
                <option value="">全部题型</option>
                <option v-for="(v, i) in types" :key="v" :value="i + 1">{{ v }}</option>
              </select></label
            >
            <label
              >难度<select v-model="level" aria-label="难度">
                <option value="">全部难度</option>
                <option v-for="(v, i) in levels" :key="v" :value="i + 1">{{ v }}</option>
              </select></label
            >
            <label
              >标签<select v-model="tag" aria-label="标签">
                <option value="">全部标签</option>
                <option v-for="t in tags" :key="t.id" :value="t.id">{{ t.name }}</option>
              </select></label
            >
          </div>
          <form @submit.prevent="search">
            <input v-model="keyword" aria-label="题干关键词" placeholder="搜索题干关键词" maxlength="200" /><button
              class="outline"
            >
              搜索
            </button>
          </form>
          <p v-if="loading" role="status">正在读取题库…</p>
          <p v-else-if="listError" class="ip-alert" role="alert">{{ listError }} <button @click="search">重试</button></p>
          <p v-else-if="!rows.length" class="empty">这个筛选范围内还没有题目。</p>
        </template>
        <p v-if="tab === 'cart' && !selected.length" class="empty">还没有选题。可返回题库添加。</p>
        <article v-for="(q, i) in tab === 'catalog' ? rows : tab === 'cart' ? selected : []" :key="q.id">
          <div class="row-top">
            <span
              >{{ tab === 'cart' ? '第 ' + (i + 1) + ' 题 · ' : '' }}{{ gradeName(q.grade) }} ·
              {{ types[q.type - 1] || '综合题'
              }}<template v-if="levels[q.level - 1]"> · {{ levels[q.level - 1] }}</template></span
            >
            <button
              v-if="tab === 'catalog'"
              class="add"
              :disabled="selectedIds.has(q.id) || selected.length >= 100"
              @click="add(q)"
            >
              {{ selectedIds.has(q.id) ? '已加入' : '＋ 加入题单' }}
            </button>
            <div v-else class="order">
              <button :disabled="i === 0" @click="move(i, -1)">上移</button
              ><button :disabled="i === selected.length - 1" @click="move(i, 1)">下移</button
              ><button @click="selected.splice(i, 1)">移除</button>
            </div>
          </div>
          <div class="stem">
            <WorksheetQuestionText
              :text="q.content"
              :rich="q.contentFormat === 'rich'"
              :pictures="q.picturePaths"
            />
          </div>
          <div v-for="(option, index) in q.options" :key="index" class="option">
            {{ String.fromCharCode(65 + index) }}.
            <WorksheetQuestionText :text="option" rich :pictures="q.picturePaths" />
          </div>
          <template v-if="q.contentFormat !== 'rich' || (!q.content && !q.options.length)"
            ><img v-for="src in extraPictures(q)" :key="src" :src="src" alt="题目配图" class="diagram"
          /></template>
        </article>
        <div v-if="tab === 'catalog' && pages > 1" class="pages">
          <button :disabled="loading || page === 1" @click="page--">上一页</button>{{ page }} / {{ pages
          }}<button :disabled="loading || page >= pages" @click="page++">下一页</button>
        </div>
        <WorksheetPdfPreview
          v-if="tab === 'pdf' && bytes"
          :bytes="bytes"
          @ready="approved = true"
          @failed="previewFailed"
        />
        <p v-if="message" role="alert">{{ message }}</p>
      </main>
      <footer>
        <span>{{ selected.length }} 道题</span
        ><button v-if="tab === 'pdf'" class="outline" @click="tab = 'cart'">调整题目</button>
        <button v-if="tab === 'pdf'" class="primary" :disabled="!approved" @click="dialog?.close()">
          使用这份题单
        </button>
        <button v-else class="primary" :disabled="!selected.length || generating" @click="preview">
          {{ generating ? '正在生成…' : '预览 A4 PDF' }}
        </button>
      </footer>
    </dialog></Teleport
  >
</template>
<script setup lang="ts">
import { computed, defineAsyncComponent, onBeforeUnmount, ref, shallowRef, watch } from 'vue'
import { useAuth } from '@/composables/useAuth'
import { useEnumOptions } from '@/composables/useEnumOptions'
import WorksheetQuestionText from './WorksheetQuestionText.vue'
const WorksheetPdfPreview = defineAsyncComponent(() => import('./WorksheetPdfPreview.vue'))
interface Question {
  id: string
  grade: number
  type: number
  level: number
  content: string
  contentFormat: string
  picturePaths: string[]
  options: string[]
}
const props = defineProps<{
  studentId: string
  studentName: string
  studentGrade?: string
  subject: number
  subjectName: string
  title: string
  disabled: boolean
}>()
const emit = defineEmits<{ change: [count: number, previewId: string] }>()
const { apiFetch } = useAuth(),
  { enumOptions } = useEnumOptions()
const levels = ['简单', '中等', '困难'],
  types = ['单选', '多选', '判断', '填空', '问答']
const defaults = [
  '一年级',
  '二年级',
  '三年级',
  '四年级',
  '五年级',
  '六年级',
  '七年级',
  '八年级',
  '九年级',
  '高一',
  '高二',
  '高三',
]
const grades = computed(() =>
  enumOptions.value.grades.length
    ? enumOptions.value.grades.filter((g) => g.value >= 1 && g.value <= 12)
    : defaults.map((displayName, i) => ({ value: i + 1, displayName, name: String(i + 1) }))
)
function gradeName(n: number) {
  return grades.value.find((g) => g.value === n)?.displayName ?? String(n)
}
const grade = ref(
  grades.value.find((g) => [g.name, g.displayName, String(g.value)].includes(String(props.studentGrade)))?.value ??
    1
)
const type = ref(''),
  level = ref(''),
  tag = ref(''),
  keyword = ref(''),
  term = ref(''),
  page = ref(1),
  pages = ref(0)
const rows = ref<Question[]>([]),
  selected = ref<Question[]>([]),
  tags = ref<{ id: string; name: string }[]>([])
const selectedIds = computed(() => new Set(selected.value.map((q) => q.id)))
const dialog = ref<HTMLDialogElement>(),
  opened = ref(false),
  tab = ref<'catalog' | 'cart' | 'pdf'>('catalog')
const message = ref(''),
  listError = ref(''),
  loading = ref(false),
  generating = ref(false),
  approved = ref(false),
  previewId = ref('')
const bytes = shallowRef<ArrayBuffer>(),
  scope = () => new URLSearchParams({ studentId: props.studentId, subject: String(props.subject) })
let version = 0,
  controller: AbortController | undefined,
  previewRequest: AbortController | undefined
const lifetime = new AbortController()
function add(q: Question) {
  if (!selectedIds.value.has(q.id) && selected.value.length < 100) selected.value.push(q)
}
function extraPictures(q: Question) {
  return q.picturePaths.filter((_, i) => !q.options.some((option) => option.includes('[[image:' + (i + 1) + ']]')))
}
function move(i: number, d: number) {
  const next = selected.value.slice()
  next.splice(i + d, 0, ...next.splice(i, 1))
  selected.value = next
}
function invalidate() {
  version++
  previewRequest?.abort()
  generating.value = false
  approved.value = false
  previewId.value = ''
  bytes.value = undefined
  message.value = ''
  if (tab.value === 'pdf') tab.value = 'cart'
}
defineExpose({ invalidate })
watch(() => [props.title, ...selected.value.map((q) => q.id)], invalidate, { flush: 'sync' })
watch(
  () => [selected.value.length, approved.value, previewId.value],
  () => emit('change', selected.value.length, approved.value ? previewId.value : ''),
  { flush: 'sync' }
)
function previewFailed() {
  invalidate()
  message.value = '题单预览加载失败，请重新生成。'
}
function cancel() {
  opened.value = false
}
async function open() {
  opened.value = true
  tab.value = selected.value.length ? 'cart' : 'catalog'
  dialog.value?.showModal()
  if (tags.value.length) return
  try {
    let current = 1
    const allTags: { id: string; name: string }[] = []
    while (!lifetime.signal.aborted) {
      const params = scope()
      params.set('page', String(current))
      const res = await apiFetch('/api/homework/worksheet-catalog/tags?' + params, { signal: lifetime.signal })
      if (!res.ok) return
      const batch = await res.json()
      allTags.push(...batch.data)
      if (!batch.data.length || current >= batch.totalPages || !batch.totalPages) break
      current++
    }
    tags.value = allTags
  } catch {
    /* The catalog remains searchable without tags. */
  }
}
function search() {
  term.value = keyword.value.trim()
  if (page.value === 1) void read()
  else page.value = 1
}
watch([grade, type, level, tag], () => {
  if (page.value === 1) void read()
  else page.value = 1
})
watch([opened, page], () => {
  if (opened.value) void read()
})
async function read() {
  controller?.abort()
  const req = new AbortController()
  controller = req
  loading.value = true
  rows.value = []
  pages.value = 0
  listError.value = ''
  const params = scope()
  for (const [key, value] of Object.entries({
    grade: grade.value,
    keyword: term.value,
    level: level.value,
    type: type.value,
    tagId: tag.value,
    page: page.value,
  }))
    if (value) params.set(key, String(value))
  try {
    const res = await apiFetch('/api/homework/worksheet-catalog?' + params, { signal: req.signal })
    if (!res.ok) throw Error()
    const data = await res.json()
    if (!req.signal.aborted) {
      rows.value = data.data.map((q: Question) => ({ ...q, id: q.id.toLowerCase() }))
      pages.value = data.totalPages
    }
  } catch {
    if (!req.signal.aborted) listError.value = '题库读取失败。'
  } finally {
    if (!req.signal.aborted) loading.value = false
  }
}
async function preview() {
  if (!props.title.trim()) {
    message.value = '请先返回作业表单填写标题，再预览题单。'
    return
  }
  if (bytes.value && previewId.value) {
    tab.value = 'pdf'
    return
  }
  const current = version
  generating.value = true
  message.value = ''
  const req = new AbortController()
  previewRequest = req
  try {
    const res = await apiFetch('/api/homework/worksheet-previews', {
      method: 'POST',
      signal: req.signal,
      body: JSON.stringify({
        studentId: props.studentId,
        subject: props.subject,
        title: props.title.trim(),
        ids: selected.value.map((q) => q.id),
      }),
    })
    const data = await res.json()
    if (!res.ok) throw Error(data.message || '生成题单失败，请重试。')
    const id = data.data.worksheetId
    const pdf = await apiFetch('/api/homework/worksheet-previews/' + encodeURIComponent(id) + '?' + scope(), {
      signal: req.signal,
    })
    if (!pdf.ok || pdf.headers.get('content-type')?.split(';')[0] !== 'application/pdf')
      throw Error('预览文件读取失败，请重试。')
    const buffer = await pdf.arrayBuffer()
    if (version !== current) return
    previewId.value = id
    bytes.value = buffer
    tab.value = 'pdf'
    dialog.value?.querySelector('main')?.scrollTo(0, 0)
  } catch (e) {
    if (version === current) message.value = e instanceof Error ? e.message : '预览失败'
  } finally {
    if (version === current) generating.value = false
  }
}
onBeforeUnmount(() => {
  version++
  controller?.abort()
  previewRequest?.abort()
  lifetime.abort()
})
</script>
<style scoped>
.worksheet-entry,
.worksheet-dialog header,
.worksheet-dialog footer,
.row-top,
nav,
.pages,
form,
.order {
  display: flex;
  align-items: center;
  gap: 10px;
}
.worksheet-entry {
  background: var(--color-surface-subtle, #f3f5f7);
  border: 1px solid #d9e1da;
  border-radius: 10px;
  padding: 12px 15px;
  justify-content: space-between;
  margin: 8px 0 14px;
}
.worksheet-entry small,
header small {
  display: block;
  color: #566960;
  font-size: 12px;
}
.worksheet-entry b {
  font-size: 14px;
}
button,
select,
input {
  font: inherit;
}
button {
  cursor: pointer;
}
button:disabled {
  cursor: default;
  opacity: 0.55;
}
.outline,
.primary,
.add,
.pages button,
.order button {
  border: 1px solid #bdcec4;
  background: white;
  border-radius: 7px;
  color: #294e40;
  padding: 6px 12px;
  font-size: 13px;
}
.worksheet-dialog {
  margin: auto;
  box-sizing: border-box;
  color: #24372f;
  padding: 0;
  border: 1px solid #d3ded6;
  border-radius: 16px;
  width: min(760px, 95vw);
  max-height: min(86dvh, 920px);
  box-shadow: 0 22px 70px #17291e35;
  background: #fff;
}
.worksheet-dialog[open] {
  display: flex;
  flex-direction: column;
}
.worksheet-dialog::backdrop {
  background: #16241f70;
}
header,
footer,
nav {
  flex-shrink: 0;
}
header {
  padding: 19px 24px 12px;
  justify-content: space-between;
}
h2 {
  margin: 3px 0 0;
}
.close {
  border: 0;
  background: transparent;
  font-size: 26px;
  color: #55645c;
}
nav {
  padding: 0 24px;
  border-bottom: 1px solid #dbe2dd;
}
nav button {
  border: 0;
  border-bottom: 2px solid transparent;
  background: transparent;
  padding: 10px 3px;
  color: #65736a;
}
nav .current {
  border-color: var(--color-brand);
  color: var(--color-brand);
  font-weight: 650;
}
nav b {
  font-size: 12px;
}
main {
  min-height: 0;
  overflow: auto;
  overscroll-behavior: contain;
  padding: 15px 24px;
  scrollbar-gutter: stable;
}
.filters {
  display: grid;
  grid-template-columns: repeat(4, minmax(0, 1fr));
  gap: 10px;
}
.filters label {
  font-size: 12px;
  color: #58665e;
}
select,
input {
  width: 100%;
  min-width: 0;
  padding: 8px;
  border: 1px solid #cbd5cf;
  background: #fff;
  border-radius: 6px;
  color: #24372f;
}
form {
  margin: 10px 0 4px;
}
form button {
  flex-shrink: 0;
}
article {
  padding: 14px 0;
  border-bottom: 1px solid #e1e7e2;
}
.row-top {
  justify-content: space-between;
  font-size: 12px;
  color: #657369;
}
.order {
  gap: 4px;
}
.order button {
  padding: 3px 7px;
}
.stem {
  font-size: 16px;
  margin-top: 7px;
  line-height: 1.55;
}
.option {
  font-size: 14px;
  margin-top: 4px;
}
.diagram {
  max-width: 100%;
  max-height: 124px;
}
.pages {
  justify-content: center;
  margin-top: 12px;
  font-size: 13px;
}
.empty {
  color: #66736a;
  padding: 16px 0;
}
footer {
  padding: 12px 24px;
  border-top: 1px solid #dbe2dd;
}
footer span {
  margin-right: auto;
  font-size: 14px;
}
.primary {
  background: var(--color-brand, #3f5b79);
  color: white;
  border-color: var(--color-brand, #3f5b79);
  padding: 9px 16px;
}
@media (max-width: 520px) {
  .worksheet-dialog {
    width: 100%;
    max-width: 100%;
    max-height: 95dvh;
    border-radius: 14px;
  }
  .filters {
    grid-template-columns: repeat(2, 1fr);
  }
  main,
  header,
  footer,
  nav {
    padding-left: 14px;
    padding-right: 14px;
  }
}
</style>
