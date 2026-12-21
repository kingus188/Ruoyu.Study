<template>
  <section class="worksheet-entry" aria-labelledby="worksheet-entry-title">
    <div class="entry-heading">
      <h3 id="worksheet-entry-title">题库题单<span class="optional">可选</span></h3>
      <span v-if="selected.length" class="entry-count">{{ selected.length }} / {{ LIMIT }}</span>
    </div>
    <button
      v-if="!selected.length"
      type="button"
      class="entry-start"
      :disabled="disabled || !subject"
      @click="open"
    >
      <svg width="28" height="28" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.5" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true"><path d="M6 3h9l4 4v13a1 1 0 0 1-1 1H6a1 1 0 0 1-1-1V4a1 1 0 0 1 1-1Z" /><path d="M14 3v5h5M8.5 12.5h7M8.5 16h5" /></svg>
      <span class="entry-copy">
        <span class="entry-title">从题库选题</span>
        <span class="entry-hint">按年级、题型、难度筛选，排好顺序后生成 A4 题单</span>
      </span>
    </button>
    <div v-else class="entry-card" :class="{ ready: approved }">
      <svg class="entry-icon" width="26" height="26" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.5" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true"><path d="M6 3h9l4 4v13a1 1 0 0 1-1 1H6a1 1 0 0 1-1-1V4a1 1 0 0 1 1-1Z" /><path d="M14 3v5h5M8.5 12.5h7M8.5 16h5" /></svg>
      <span class="entry-copy">
        <span class="entry-title">{{ selected.length }} 道题</span>
        <span class="entry-state">
          <svg v-if="approved" width="13" height="13" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2.4" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true"><path d="m5 12.5 4.5 4.5L19 7.5" /></svg>
          {{ approved ? '已预览 A4 PDF' : '待预览' }}
        </span>
      </span>
      <button type="button" class="ghost" :disabled="disabled || !subject" @click="open">
        {{ approved ? '查看题单' : '继续编辑' }}
      </button>
    </div>
    <p v-if="selected.length && !approved" class="entry-note">需要预览并确认 A4 题单后才能布置作业。</p>
  </section>
  <Teleport to="body"
    ><dialog
      ref="dialog"
      class="worksheet-dialog"
      aria-labelledby="worksheet-dialog-title"
      @close="opened = false"
      @cancel="cancel"
    >
      <header>
        <div class="dialog-heading">
          <small>{{ studentName }} · {{ subjectName }}</small>
          <h2 id="worksheet-dialog-title" class="dialog-title">{{ title.trim() || '题库题单' }}</h2>
        </div>
        <button type="button" class="close" aria-label="返回作业表单" @click="dialog?.close()">
          <svg width="16" height="16" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.8" stroke-linecap="round" aria-hidden="true"><path d="m6 6 12 12M18 6 6 18" /></svg>
        </button>
      </header>
      <nav class="steps" aria-label="选题步骤">
        <button type="button" :aria-current="tab === 'catalog' ? 'step' : undefined" @click="tab = 'catalog'">
          <span class="step-index" aria-hidden="true">1</span>浏览题库
        </button>
        <span class="step-line" aria-hidden="true"></span>
        <button type="button" :aria-current="tab === 'cart' ? 'step' : undefined" @click="tab = 'cart'">
          <span class="step-index" aria-hidden="true">2</span>已选题单<b v-if="selected.length" class="step-count">{{ selected.length }}</b>
        </button>
        <span class="step-line" aria-hidden="true"></span>
        <button
          type="button"
          :aria-current="tab === 'pdf' ? 'step' : undefined"
          :disabled="!selected.length || generating"
          @click="preview"
        >
          <span class="step-index" aria-hidden="true">
            <svg v-if="approved" width="12" height="12" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2.6" stroke-linecap="round" stroke-linejoin="round"><path d="m5 12.5 4.5 4.5L19 7.5" /></svg
            ><template v-else>3</template></span
          >预览 A4
        </button>
      </nav>
      <main ref="body" :class="'view-' + tab">
        <template v-if="tab === 'catalog'">
          <div class="toolbar">
            <form role="search" @submit.prevent="search">
              <svg class="search-icon" width="16" height="16" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.8" stroke-linecap="round" aria-hidden="true"><circle cx="11" cy="11" r="6.5" /><path d="m20 20-4.2-4.2" /></svg>
              <input v-model="keyword" type="search" aria-label="题干关键词" placeholder="搜索题干关键词" maxlength="200" />
              <button type="submit" class="search-submit">搜索</button>
            </form>
            <div class="filters">
              <label class="filter"
                ><span>年级</span
                ><select v-model="grade" aria-label="年级">
                  <option v-for="g in grades" :key="g.value" :value="g.value">{{ g.displayName }}</option>
                </select></label
              >
              <label class="filter" :class="{ set: type !== '' }"
                ><span>题型</span
                ><select v-model="type" aria-label="题型">
                  <option value="">全部</option>
                  <option v-for="(v, i) in types" :key="v" :value="i + 1">{{ v }}</option>
                </select></label
              >
              <label class="filter" :class="{ set: level !== '' }"
                ><span>难度</span
                ><select v-model="level" aria-label="难度">
                  <option value="">全部</option>
                  <option v-for="(v, i) in levels" :key="v" :value="i + 1">{{ v }}</option>
                </select></label
              >
              <label class="filter" :class="{ set: tag !== '' }"
                ><span>标签</span
                ><select v-model="tag" aria-label="标签">
                  <option value="">全部</option>
                  <option v-for="t in tags" :key="t.id" :value="t.id">{{ t.name }}</option>
                </select></label
              >
              <button v-if="narrowed" type="button" class="clear-filters" @click="clearFilters">清除筛选</button>
            </div>
          </div>
          <div v-if="loading" class="skeleton" role="status" aria-label="正在读取题库">
            <div v-for="n in 3" :key="n" class="skeleton-card" aria-hidden="true">
              <i class="w-30"></i><i class="w-90"></i><i class="w-60"></i>
            </div>
          </div>
          <p v-else-if="listError" class="ip-alert" role="alert">
            {{ listError }} <button type="button" @click="search">重试</button>
          </p>
          <div v-else-if="!rows.length" class="empty">
            <svg width="34" height="34" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.3" stroke-linecap="round" aria-hidden="true"><circle cx="11" cy="11" r="6.5" /><path d="m20 20-4.2-4.2M8.5 11h5" /></svg>
            <p>这个筛选范围内还没有题目。</p>
            <button v-if="narrowed" type="button" class="ghost" @click="clearFilters">清除筛选</button>
          </div>
          <ol v-else class="questions" :aria-label="gradeName(grade) + '题目'">
            <li v-for="q in rows" :key="q.id" class="question" :class="{ picked: selectedIds.has(q.id) }">
              <div class="question-meta">
                <span class="type-tag">{{ types[q.type - 1] || '综合题' }}</span>
                <span v-if="levels[q.level - 1]" class="level" :class="'level-' + q.level"
                  ><i v-for="n in 3" :key="n" :class="{ on: n <= q.level }" aria-hidden="true"></i
                  >{{ levels[q.level - 1] }}</span
                >
                <span class="grade">{{ gradeName(q.grade) }}</span>
                <button
                  type="button"
                  class="pick"
                  :aria-pressed="selectedIds.has(q.id)"
                  :disabled="!selectedIds.has(q.id) && selected.length >= LIMIT"
                  :title="!selectedIds.has(q.id) && selected.length >= LIMIT ? '题单最多 ' + LIMIT + ' 道题' : undefined"
                  @click="toggle(q)"
                >
                  <svg v-if="selectedIds.has(q.id)" width="14" height="14" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2.4" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true"><path d="m5 12.5 4.5 4.5L19 7.5" /></svg>
                  <svg v-else width="14" height="14" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2.2" stroke-linecap="round" aria-hidden="true"><path d="M12 5v14M5 12h14" /></svg>
                  <span class="pick-label">{{ selectedIds.has(q.id) ? '已加入' : '加入题单' }}</span>
                  <span class="pick-undo" aria-hidden="true">移出</span>
                </button>
              </div>
              <div class="stem">
                <WorksheetQuestionText :text="q.content" :rich="q.contentFormat === 'rich'" :pictures="q.picturePaths" />
              </div>
              <ol v-if="q.options.length" class="options" :class="{ compact: compactOptions(q) }" type="A">
                <li v-for="(option, index) in q.options" :key="index">
                  <span class="letter" aria-hidden="true">{{ String.fromCharCode(65 + index) }}</span>
                  <WorksheetQuestionText :text="option" rich :pictures="q.picturePaths" />
                </li>
              </ol>
              <div
                v-if="(q.contentFormat !== 'rich' || (!q.content && !q.options.length)) && extraPictures(q).length"
                class="figures"
              >
                <img v-for="src in extraPictures(q)" :key="src" :src="src" alt="题目配图" class="diagram" />
              </div>
            </li>
          </ol>
          <ListPagination
            v-if="!loading && !listError && pages > 1"
            :current-page="page"
            :total-pages="pages"
            label="题库分页"
            @change="page = $event"
          />
        </template>
        <template v-else-if="tab === 'cart'">
          <div v-if="!selected.length" class="empty">
            <svg width="34" height="34" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.3" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true"><path d="M6 3h9l4 4v13a1 1 0 0 1-1 1H6a1 1 0 0 1-1-1V4a1 1 0 0 1 1-1Z" /><path d="M14 3v5h5" /></svg>
            <p>还没有选题。</p>
            <button type="button" class="ghost" @click="tab = 'catalog'">去题库选题</button>
          </div>
          <template v-else>
            <p class="cart-hint">按这里的顺序排进 A4 题单，可随时调整或移除。</p>
            <ol class="cart" aria-label="已选题目">
              <li v-for="(q, i) in selected" :key="q.id" class="cart-item" :data-question="q.id">
                <span class="number" aria-hidden="true">{{ i + 1 }}</span>
                <div class="cart-body">
                  <div class="question-meta">
                    <span class="type-tag">{{ types[q.type - 1] || '综合题' }}</span>
                    <span v-if="levels[q.level - 1]" class="level" :class="'level-' + q.level"
                      ><i v-for="n in 3" :key="n" :class="{ on: n <= q.level }" aria-hidden="true"></i
                      >{{ levels[q.level - 1] }}</span
                    >
                    <span class="grade">{{ gradeName(q.grade) }}</span>
                  </div>
                  <div class="stem">
                    <WorksheetQuestionText :text="q.content" :rich="q.contentFormat === 'rich'" :pictures="q.picturePaths" />
                  </div>
                  <ol v-if="q.options.length" class="options" :class="{ compact: compactOptions(q) }" type="A">
                    <li v-for="(option, index) in q.options" :key="index">
                      <span class="letter" aria-hidden="true">{{ String.fromCharCode(65 + index) }}</span>
                      <WorksheetQuestionText :text="option" rich :pictures="q.picturePaths" />
                    </li>
                  </ol>
                  <div
                    v-if="(q.contentFormat !== 'rich' || (!q.content && !q.options.length)) && extraPictures(q).length"
                    class="figures"
                  >
                    <img v-for="src in extraPictures(q)" :key="src" :src="src" alt="题目配图" class="diagram" />
                  </div>
                </div>
                <div class="order" role="group" :aria-label="'第 ' + (i + 1) + ' 题'">
                  <button type="button" class="icon" data-action="up" :disabled="i === 0" :aria-label="'上移第 ' + (i + 1) + ' 题'" title="上移" @click="move(i, -1)">
                    <svg width="16" height="16" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true"><path d="m6 15 6-6 6 6" /></svg>
                  </button>
                  <button type="button" class="icon" data-action="down" :disabled="i === selected.length - 1" :aria-label="'下移第 ' + (i + 1) + ' 题'" title="下移" @click="move(i, 1)">
                    <svg width="16" height="16" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true"><path d="m6 9 6 6 6-6" /></svg>
                  </button>
                  <button type="button" class="icon remove" :aria-label="'移除第 ' + (i + 1) + ' 题'" title="移除" @click="remove(i)">
                    <svg width="16" height="16" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.8" stroke-linecap="round" aria-hidden="true"><path d="m7 7 10 10M17 7 7 17" /></svg>
                  </button>
                </div>
              </li>
            </ol>
          </template>
        </template>
        <div v-else class="pdf-stage">
          <p v-if="!approved" class="pdf-status" role="status">正在排版预览…</p>
          <WorksheetPdfPreview v-if="bytes" :bytes="bytes" @ready="approved = true" @failed="previewFailed" />
        </div>
      </main>
      <p v-if="message" class="message" role="alert">{{ message }}</p>
      <footer>
        <span class="tally" aria-live="polite"
          ><b>{{ selected.length }}</b> 道题<small v-if="tab !== 'pdf'"> · 最多 {{ LIMIT }} 道</small></span
        >
        <template v-if="tab === 'pdf'">
          <button type="button" class="ghost" @click="tab = 'cart'">调整题目</button>
          <button type="button" class="primary" :disabled="!approved" @click="dialog?.close()">使用这份题单</button>
        </template>
        <button v-else type="button" class="primary" :disabled="!selected.length || generating" @click="preview">
          <span v-if="generating" class="spinner" aria-hidden="true"></span>
          {{ generating ? '正在生成…' : '预览 A4 PDF' }}
          <svg v-if="!generating" width="15" height="15" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true"><path d="M5 12h14M13 6l6 6-6 6" /></svg>
        </button>
      </footer>
    </dialog></Teleport
  >
</template>
<script setup lang="ts">
import { computed, defineAsyncComponent, nextTick, onBeforeUnmount, ref, shallowRef, watch } from 'vue'
import ListPagination from '@shared/components/common/ListPagination.vue'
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
const LIMIT = 100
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
  body = ref<HTMLElement>(),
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
  if (!selectedIds.value.has(q.id) && selected.value.length < LIMIT) selected.value.push(q)
}
/** The catalog button adds a question, or takes an added one back out of the sheet. */
function toggle(q: Question) {
  if (selectedIds.value.has(q.id)) selected.value = selected.value.filter((item) => item.id !== q.id)
  else add(q)
}
function remove(i: number) {
  const next = selected.value[i + 1]?.id ?? selected.value[i - 1]?.id
  selected.value.splice(i, 1)
  // Keep the keyboard on the list: focus the neighbour's remove button, or the way back to the catalog.
  void nextTick(() =>
    (
      (next && body.value?.querySelector<HTMLElement>(`[data-question="${CSS.escape(next)}"] .remove`)) ||
      body.value?.querySelector<HTMLElement>('.empty button')
    )?.focus()
  )
}
/** Short options (A–D words or numbers) sit side by side; sentences keep a line each. */
function compactOptions(q: Question) {
  return q.options.length > 1 && q.options.every((o) => o.length <= 18 && !o.includes('[[image:') && !o.includes('$$'))
}
const narrowed = computed(() => !!(type.value || level.value || tag.value || term.value))
function clearFilters() {
  const refetches = !!(type.value || level.value || tag.value)
  type.value = level.value = tag.value = ''
  keyword.value = ''
  term.value = ''
  if (!refetches) search()
}
function extraPictures(q: Question) {
  return q.picturePaths.filter((_, i) => !q.options.some((option) => option.includes('[[image:' + (i + 1) + ']]')))
}
function move(i: number, d: number) {
  const next = selected.value.slice(),
    id = next[i].id
  next.splice(i + d, 0, ...next.splice(i, 1))
  selected.value = next
  // Follow the moved question so repeated presses keep moving it; at either end, focus the other arrow.
  void nextTick(() => {
    const row = body.value?.querySelector(`[data-question="${CSS.escape(id)}"]`)
    const same = row?.querySelector<HTMLButtonElement>(`[data-action="${d < 0 ? 'up' : 'down'}"]`)
    ;(same && !same.disabled ? same : row?.querySelector<HTMLElement>(`[data-action="${d < 0 ? 'down' : 'up'}"]`))?.focus()
  })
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
watch(page, () => body.value?.scrollTo(0, 0))
// Each view keeps its own scroll position; the watcher runs before the DOM swaps views.
const scrolled: Record<string, number> = {}
watch(tab, (now, before) => {
  scrolled[before] = body.value?.scrollTop ?? 0
  void nextTick(() => body.value?.scrollTo(0, now === 'pdf' ? 0 : (scrolled[now] ?? 0)))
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
/* ---- Entry inside the homework form: a section like 图片 / 参考链接 below it ---- */
.worksheet-entry {
  margin: 24px 0 0;
  padding-top: 22px;
  border-top: 1px solid var(--color-border-subtle);
}
.entry-heading {
  display: flex;
  align-items: center;
  justify-content: space-between;
  gap: 8px;
  margin-bottom: 12px;
}
.entry-heading h3 {
  margin: 0;
  font: inherit;
  font-size: 14px;
  font-weight: 600;
  color: var(--color-text-primary);
}
.optional {
  margin-left: 6px;
  color: var(--color-text-muted);
  font-size: 12px;
  font-weight: 400;
}
.entry-count {
  color: var(--color-text-muted);
  font-size: 12px;
  font-variant-numeric: tabular-nums;
}
button {
  display: inline-flex;
  align-items: center;
  justify-content: center;
  gap: 6px;
  flex-shrink: 0;
  font: inherit;
  cursor: pointer;
  transition:
    color 0.18s var(--ease-out-quart),
    background-color 0.18s var(--ease-out-quart),
    border-color 0.18s var(--ease-out-quart),
    box-shadow 0.18s var(--ease-out-quart),
    transform 0.18s var(--ease-out-quart);
}
button:disabled {
  opacity: 0.45;
  cursor: not-allowed;
}
button:focus-visible,
select:focus-visible {
  outline: 2px solid var(--color-brand);
  outline-offset: 2px;
}
.entry-start {
  width: 100%;
  min-height: 92px;
  justify-content: flex-start;
  gap: 14px;
  padding: 18px;
  border: 1px dashed color-mix(in srgb, var(--color-brand) 40%, var(--color-border));
  border-radius: 12px;
  background: color-mix(in srgb, var(--color-brand) 3%, var(--color-surface-elevated));
  color: var(--color-brand);
  text-align: left;
}
.entry-copy {
  display: flex;
  flex-direction: column;
  gap: 4px;
  min-width: 0;
}
.entry-title {
  font-size: 13px;
  font-weight: 600;
}
.entry-hint {
  color: var(--color-text-secondary);
  font-size: 12px;
  line-height: 1.5;
}
.entry-card {
  display: flex;
  align-items: center;
  gap: 14px;
  padding: 14px 14px 14px 16px;
  border: 1px solid var(--color-border);
  border-radius: 12px;
  background: var(--color-surface-elevated);
}
.entry-card .entry-copy {
  flex: 1;
}
.entry-card .entry-title {
  color: var(--color-text-primary);
  font-size: 14px;
}
.entry-icon {
  flex: none;
  color: var(--color-brand);
}
.entry-state {
  display: inline-flex;
  align-items: center;
  gap: 4px;
  align-self: flex-start;
  padding: 1px 8px;
  border-radius: var(--radius-full);
  background: var(--color-accent-yellow-bg);
  color: var(--color-accent-yellow);
  font-size: 12px;
}
.entry-card.ready .entry-state {
  background: var(--color-accent-green-bg);
  color: var(--color-accent-green);
}
.entry-note {
  margin: 9px 0 0;
  color: var(--color-accent-yellow);
  font-size: 12px;
  line-height: 1.6;
}

/* ---- Shared buttons ---- */
.ghost {
  min-height: 38px;
  padding: 0 14px;
  border: 1px solid var(--color-border);
  border-radius: 9px;
  background: var(--color-surface-elevated);
  color: var(--color-brand);
  font-size: 13px;
  font-weight: 500;
}
.primary {
  min-height: 42px;
  padding: 0 18px;
  border: 1px solid var(--color-brand);
  border-radius: 10px;
  background: var(--color-brand);
  color: var(--color-on-brand);
  font-size: 14px;
  font-weight: 600;
  box-shadow: 0 8px 18px -12px color-mix(in srgb, var(--color-brand) 80%, transparent);
}
.primary:disabled {
  box-shadow: none;
}

/* ---- Dialog ---- */
.worksheet-dialog {
  box-sizing: border-box;
  width: min(820px, calc(100vw - 32px));
  max-width: none;
  height: min(88dvh, 960px);
  max-height: none;
  margin: auto;
  padding: 0;
  overflow: hidden;
  border: 1px solid var(--color-border);
  border-radius: var(--radius-xl);
  background: var(--paper-high);
  color: var(--color-text-primary);
  box-shadow: var(--shadow-elevated), 0 2px 10px rgba(24, 34, 28, 0.06);
}
.worksheet-dialog[open] {
  display: flex;
  flex-direction: column;
  animation: sheet-in 0.32s var(--ease-out-expo);
}
.worksheet-dialog::backdrop {
  background: var(--color-overlay);
  backdrop-filter: blur(2px);
}
.worksheet-dialog[open]::backdrop {
  animation: fade-in 0.24s ease-out;
}
@keyframes sheet-in {
  from {
    opacity: 0;
    transform: translateY(10px) scale(0.985);
  }
}
@keyframes fade-in {
  from {
    opacity: 0;
  }
}
header,
nav,
footer,
.message {
  flex-shrink: 0;
}
header {
  display: flex;
  align-items: flex-start;
  justify-content: space-between;
  gap: 12px;
  padding: 20px 20px 14px 26px;
}
.dialog-heading {
  min-width: 0;
}
.dialog-heading small {
  display: block;
  margin-bottom: 2px;
  color: var(--color-text-muted);
  font-size: 12px;
}
.dialog-heading h2 {
  margin: 0;
}
.close {
  width: 44px;
  height: 44px;
  margin: -4px -4px 0 0;
  border: 0;
  border-radius: 50%;
  background: transparent;
  color: var(--color-text-secondary);
}

/* Steps: 1 浏览题库 — 2 已选题单 — 3 预览 A4 */
.steps {
  display: flex;
  align-items: center;
  gap: 6px;
  margin: 0 26px;
  padding-bottom: 14px;
}
.steps button {
  min-height: 36px;
  gap: 8px;
  padding: 0 12px 0 6px;
  border: 1px solid transparent;
  border-radius: var(--radius-full);
  background: transparent;
  color: var(--color-text-secondary);
  font-size: 13px;
  white-space: nowrap;
}
.steps button:disabled {
  opacity: 0.5;
}
.step-index {
  display: inline-grid;
  place-items: center;
  width: 22px;
  height: 22px;
  border: 1px solid var(--color-border-hover);
  border-radius: 50%;
  background: var(--paper-high);
  font-size: 12px;
  font-variant-numeric: tabular-nums;
}
.steps [aria-current='step'] {
  border-color: color-mix(in srgb, var(--color-brand) 22%, transparent);
  background: color-mix(in srgb, var(--color-brand) 9%, var(--paper-high));
  color: var(--color-brand);
  font-weight: 600;
}
.steps [aria-current='step'] .step-index {
  border-color: var(--color-brand);
  background: var(--color-brand);
  color: var(--color-on-brand);
}
.step-line {
  flex: 1 1 12px;
  max-width: 48px;
  height: 1px;
  background: var(--color-border);
}
.step-count {
  min-width: 20px;
  padding: 0 6px;
  border-radius: var(--radius-full);
  background: var(--color-brand);
  color: var(--color-on-brand);
  font-size: 11px;
  font-weight: 600;
  line-height: 18px;
  text-align: center;
  font-variant-numeric: tabular-nums;
}

main {
  flex: 1;
  border-top: 1px solid var(--color-border-subtle);
  min-height: 0;
  overflow: auto;
  overscroll-behavior: contain;
  padding: 18px 26px 24px;
  background: var(--paper);
  scrollbar-gutter: stable;
}

/* Catalog toolbar: search on top, filters as compact pills */
.toolbar {
  display: flex;
  flex-direction: column;
  gap: 10px;
  margin-bottom: 16px;
}
form {
  position: relative;
  display: flex;
  align-items: center;
  padding: 4px 4px 4px 38px;
  border: 1px solid var(--color-border);
  border-radius: 12px;
  background: var(--paper-high);
  transition:
    border-color 0.18s var(--ease-out-quart),
    box-shadow 0.18s var(--ease-out-quart);
}
form:focus-within {
  border-color: var(--color-brand);
  box-shadow: 0 0 0 3px color-mix(in srgb, var(--color-brand) 12%, transparent);
}
.search-icon {
  position: absolute;
  left: 13px;
  color: var(--color-text-muted);
}
form input {
  flex: 1;
  min-width: 0;
  height: 36px;
  padding: 0;
  border: 0;
  background: transparent;
  font-size: 14px;
  outline: none;
}
form input::-webkit-search-cancel-button {
  cursor: pointer;
}
.search-submit {
  min-height: 36px;
  padding: 0 16px;
  border: 0;
  border-radius: 9px;
  background: color-mix(in srgb, var(--color-brand) 9%, var(--paper-high));
  color: var(--color-brand);
  font-size: 13px;
  font-weight: 600;
}
.filters {
  display: flex;
  flex-wrap: wrap;
  align-items: center;
  gap: 8px;
}
.filter {
  position: relative;
  display: inline-flex;
  align-items: center;
  min-width: 0;
  height: 34px;
  padding-left: 12px;
  border: 1px solid var(--color-border);
  border-radius: var(--radius-full);
  background: var(--paper-high);
  color: var(--color-text-muted);
  font-size: 12px;
  transition:
    border-color 0.18s var(--ease-out-quart),
    background-color 0.18s var(--ease-out-quart);
}
.filter.set {
  border-color: color-mix(in srgb, var(--color-brand) 30%, var(--color-border));
  background: color-mix(in srgb, var(--color-brand) 7%, var(--paper-high));
}
.filter select {
  height: 100%;
  min-width: 0;
  max-width: 11em;
  padding: 0 28px 0 6px;
  border: 0;
  border-radius: var(--radius-full);
  background: transparent
    url("data:image/svg+xml,%3Csvg xmlns='http://www.w3.org/2000/svg' width='12' height='12' viewBox='0 0 24 24' fill='none' stroke='%236d776f' stroke-width='2.2' stroke-linecap='round' stroke-linejoin='round'%3E%3Cpath d='m6 9 6 6 6-6'/%3E%3C/svg%3E")
    no-repeat right 11px center;
  color: var(--color-text-primary);
  font-size: 13px;
  font-weight: 500;
  -webkit-appearance: none;
  appearance: none;
  cursor: pointer;
}
.filter select:focus-visible {
  outline-offset: 0;
}
.filter:has(select:focus-visible) {
  border-color: var(--color-brand);
}
.clear-filters {
  min-height: 34px;
  padding: 0 8px;
  border: 0;
  background: transparent;
  color: var(--color-brand);
  font-size: 12.5px;
  text-decoration: underline;
  text-decoration-color: color-mix(in srgb, var(--color-brand) 35%, transparent);
  text-underline-offset: 3px;
}

/* Question cards */
.questions,
.cart,
.options {
  margin: 0;
  padding: 0;
  list-style: none;
}
.questions {
  display: grid;
  gap: 12px;
}
.question {
  position: relative;
  padding: 14px 16px 16px 18px;
  border: 1px solid var(--color-border-subtle);
  border-radius: 14px;
  background: var(--color-surface-elevated);
  box-shadow: var(--shadow-rest);
  transition:
    border-color 0.2s var(--ease-out-quart),
    background-color 0.2s var(--ease-out-quart);
}
.question::before {
  content: '';
  position: absolute;
  inset: 12px auto 12px 0;
  width: 3px;
  border-radius: 0 3px 3px 0;
  background: var(--color-brand);
  opacity: 0;
  transition: opacity 0.2s var(--ease-out-quart);
}
.question.picked {
  border-color: color-mix(in srgb, var(--color-brand) 40%, var(--color-border-subtle));
  box-shadow: 0 0 0 3px color-mix(in srgb, var(--color-brand) 7%, transparent);
}
.question.picked::before {
  opacity: 1;
}
.question-meta {
  display: flex;
  flex-wrap: wrap;
  align-items: center;
  gap: 6px 10px;
  min-height: 34px;
  color: var(--color-text-muted);
  font-size: 12px;
}
.type-tag {
  padding: 2px 8px;
  border-radius: 6px;
  background: var(--color-accent-blue-bg);
  color: var(--color-accent-blue);
  font-weight: 600;
}
.level {
  display: inline-flex;
  align-items: center;
  gap: 2px;
}
.level i {
  width: 6px;
  height: 6px;
  border-radius: 50%;
  background: var(--color-border);
}
.level i:last-of-type {
  margin-right: 4px;
}
.level-1 i.on {
  background: var(--color-accent-green);
}
.level-2 i.on {
  background: var(--color-accent-yellow);
}
.level-3 i.on {
  background: var(--color-accent-red);
}
.grade::before {
  content: '·';
  margin-right: 10px;
  color: var(--color-border-hover);
}
.pick {
  position: relative;
  margin-left: auto;
  min-height: 34px;
  gap: 5px;
  padding: 0 13px 0 11px;
  border: 1px solid color-mix(in srgb, var(--color-brand) 35%, var(--color-border));
  border-radius: var(--radius-full);
  background: var(--paper-high);
  color: var(--color-brand);
  font-size: 12.5px;
  font-weight: 600;
}
.pick[aria-pressed='true'] {
  border-color: var(--color-brand);
  background: var(--color-brand);
  color: var(--color-on-brand);
}
.pick-undo {
  display: none;
}
.pick:active:not(:disabled) {
  transform: scale(0.97);
}
.stem {
  margin-top: 8px;
  color: var(--color-text-primary);
  font-size: 15.5px;
  line-height: 1.65;
}
.options {
  display: grid;
  gap: 6px;
  margin-top: 10px;
}
.options.compact {
  grid-template-columns: repeat(auto-fill, minmax(150px, 1fr));
}
.options li {
  display: flex;
  align-items: baseline;
  gap: 8px;
  min-width: 0;
  color: var(--color-text-secondary);
  font-size: 14px;
  line-height: 1.6;
}
.letter {
  flex: none;
  display: inline-grid;
  place-items: center;
  width: 20px;
  height: 20px;
  border: 1px solid var(--color-border);
  border-radius: 6px;
  color: var(--color-text-muted);
  font-size: 11px;
  font-weight: 600;
  transform: translateY(-1px);
}
.figures {
  display: flex;
  flex-wrap: wrap;
  gap: 8px;
  margin-top: 10px;
}
.diagram {
  max-width: 100%;
  max-height: 124px;
  padding: 6px;
  border: 1px solid var(--color-border-subtle);
  border-radius: 8px;
  background: #fff;
}
.questions + .list-pagination {
  margin-top: 14px;
}

/* Loading, empty and error states */
.skeleton {
  display: grid;
  gap: 12px;
}
.skeleton-card {
  display: grid;
  gap: 12px;
  padding: 18px;
  border: 1px solid var(--color-border-subtle);
  border-radius: 14px;
  background: var(--color-surface-elevated);
}
.skeleton-card i {
  height: 12px;
  border-radius: 6px;
  background: linear-gradient(90deg, var(--color-surface-subtle) 25%, var(--paper-high) 50%, var(--color-surface-subtle) 75%);
  background-size: 200% 100%;
  animation: shimmer 1.4s ease-in-out infinite;
}
.skeleton-card .w-30 {
  width: 30%;
}
.skeleton-card .w-90 {
  width: 90%;
  height: 16px;
}
.skeleton-card .w-60 {
  width: 60%;
}
@keyframes shimmer {
  to {
    background-position: -200% 0;
  }
}
.empty {
  display: flex;
  flex-direction: column;
  align-items: center;
  gap: 10px;
  padding: 48px 16px;
  color: var(--color-text-muted);
  text-align: center;
}
.empty svg {
  color: var(--color-border-hover);
}
.empty p {
  margin: 0;
  color: var(--color-text-secondary);
  font-size: 14px;
}

/* Selected list */
.cart-hint {
  margin: 0 0 12px;
  color: var(--color-text-muted);
  font-size: 12.5px;
}
.cart {
  border: 1px solid var(--color-border-subtle);
  border-radius: 14px;
  background: var(--color-surface-elevated);
  box-shadow: var(--shadow-rest);
}
.cart-item {
  display: grid;
  grid-template-columns: auto minmax(0, 1fr) auto;
  gap: 14px;
  padding: 14px 12px 16px 16px;
}
.cart-item + .cart-item {
  border-top: 1px solid var(--color-border-subtle);
}
.number {
  min-width: 26px;
  padding-top: 2px;
  color: var(--color-brand);
  font: 600 20px/1.2 var(--font-display);
  font-variant-numeric: tabular-nums;
  text-align: right;
}
.cart .question-meta {
  min-height: 0;
}
.cart .stem {
  margin-top: 6px;
  font-size: 15px;
}
.order {
  display: flex;
  flex-direction: column;
  align-self: start;
  gap: 1px;
  padding: 2px;
  border: 1px solid var(--color-border-subtle);
  border-radius: 11px;
  background: var(--paper-high);
}
.cart .diagram {
  max-height: 76px;
}
.icon {
  width: 32px;
  height: 32px;
  border: 1px solid transparent;
  border-radius: 9px;
  background: transparent;
  color: var(--color-text-secondary);
}
.icon:disabled {
  opacity: 0.28;
}

/* PDF */
.view-pdf {
  padding: 0;
  background: var(--paper-deep);
}
.pdf-stage {
  position: relative;
  min-height: 100%;
}
.pdf-status {
  position: absolute;
  top: 40%;
  left: 0;
  right: 0;
  margin: 0;
  color: var(--color-text-muted);
  font-size: 13px;
  text-align: center;
}

/* Footer */
.message {
  margin: 0 26px 10px;
  padding: 9px 12px;
  border-radius: 10px;
  background: var(--color-accent-red-bg);
  color: var(--color-accent-red);
  font-size: 13px;
  line-height: 1.5;
}
footer {
  display: flex;
  align-items: center;
  gap: 10px;
  padding: 14px 20px 14px 26px;
  border-top: 1px solid var(--color-border-subtle);
  background: color-mix(in srgb, var(--paper) 55%, var(--paper-high));
}
.tally {
  margin-right: auto;
  color: var(--color-text-secondary);
  font-size: 13px;
  font-variant-numeric: tabular-nums;
}
.tally b {
  color: var(--color-text-primary);
  font: 600 20px/1 var(--font-display);
  margin-right: 2px;
}
.tally small {
  color: var(--color-text-muted);
  font-size: 12px;
}
.spinner {
  width: 14px;
  height: 14px;
  border: 2px solid color-mix(in srgb, currentColor 40%, transparent);
  border-top-color: currentColor;
  border-radius: 50%;
  animation: spin 0.7s linear infinite;
}
@keyframes spin {
  to {
    transform: rotate(360deg);
  }
}

@media (hover: hover) and (pointer: fine) {
  .entry-start:hover:not(:disabled) {
    border-color: var(--color-brand);
    background: color-mix(in srgb, var(--color-brand) 7%, var(--color-surface-elevated));
  }
  .ghost:hover:not(:disabled),
  .search-submit:hover {
    background: var(--color-surface-subtle);
  }
  .close:hover,
  .icon:hover:not(:disabled) {
    background: var(--color-surface-subtle);
    color: var(--color-text-primary);
  }
  .icon.remove:hover {
    background: var(--color-accent-red-bg);
    color: var(--color-accent-red);
  }
  .steps button:hover:not(:disabled):not([aria-current='step']) {
    background: var(--color-surface-subtle);
    color: var(--color-text-primary);
  }
  .filter:hover {
    border-color: var(--color-border-hover);
  }
  .question:hover:not(.picked) {
    border-color: var(--color-border);
  }
  .pick:hover:not(:disabled):not([aria-pressed='true']) {
    background: color-mix(in srgb, var(--color-brand) 8%, var(--paper-high));
  }
  .pick[aria-pressed='true']:hover {
    border-color: var(--color-accent-red-border);
    background: var(--color-accent-red-bg);
    color: var(--color-accent-red);
  }
  .pick[aria-pressed='true']:hover svg,
  .pick[aria-pressed='true']:hover .pick-label {
    display: none;
  }
  .pick[aria-pressed='true']:hover .pick-undo {
    display: inline;
  }
  .primary:hover:not(:disabled) {
    background: color-mix(in srgb, var(--color-brand) 88%, #000);
  }
}

@media (max-width: 600px) {
  .worksheet-dialog {
    width: 100%;
    height: calc(100dvh - 12px);
    margin: auto 0 0;
    border-width: 1px 0 0;
    border-radius: 20px 20px 0 0;
  }
  .worksheet-dialog[open] {
    animation-name: sheet-up;
  }
  @keyframes sheet-up {
    from {
      transform: translateY(24px);
      opacity: 0;
    }
  }
  header {
    padding: 16px 10px 10px 16px;
  }
  .steps {
    margin: 0 16px;
    gap: 2px;
    padding-bottom: 10px;
  }
  .steps button {
    gap: 6px;
    padding: 0 9px 0 4px;
  }
  .step-line {
    max-width: 14px;
  }
  main {
    padding: 14px 16px 20px;
  }
  .filters {
    flex-wrap: nowrap;
    margin: 0 -16px;
    padding: 0 16px 2px;
    overflow-x: auto;
    scrollbar-width: none;
  }
  .filter {
    flex: none;
  }
  .question {
    padding: 12px 12px 14px 14px;
  }
  .pick {
    padding: 0 11px 0 9px;
  }
  .options.compact {
    grid-template-columns: repeat(2, minmax(0, 1fr));
  }
  .icon {
    width: 36px;
    height: 36px;
  }
  .cart-item {
    gap: 10px;
    padding: 12px 6px 14px 10px;
  }
  .number {
    min-width: 20px;
    font-size: 18px;
  }
  .message {
    margin: 0 16px 8px;
  }
  footer {
    padding: 12px 16px calc(12px + env(safe-area-inset-bottom));
  }
  .tally small {
    display: none;
  }
}
@media (max-width: 400px) {
  .step-line {
    display: none;
  }
  .entry-card {
    flex-wrap: wrap;
  }
  .entry-card .ghost {
    width: 100%;
  }
  .steps button {
    font-size: 12.5px;
  }
}
@media (max-width: 360px) {
  .steps button {
    gap: 4px;
    padding: 0 6px 0 3px;
    font-size: 12px;
  }
  .step-index {
    width: 20px;
    height: 20px;
  }
}
@media (prefers-reduced-motion: reduce) {
  .worksheet-dialog[open],
  .worksheet-dialog[open]::backdrop,
  .skeleton-card i,
  .spinner {
    animation: none;
  }
  button,
  .question,
  .question::before,
  form,
  .filter {
    transition: none;
  }
}
</style>
