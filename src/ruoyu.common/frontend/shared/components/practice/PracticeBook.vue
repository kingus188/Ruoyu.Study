<template>
  <section class="rp" v-if="book">
    <div class="rp-row">
      <strong>错题本 · {{ filtered.length }} 道</strong>
      <button @click="openFilter">筛选{{ count ? ' · ' + count : '' }}</button>
      <button
        :disabled="busy"
        @click="
          () => {
            batch = !batch
            pending = []
          }
        "
      >
        {{ batch ? '退出选择' : '批量选择' }}
      </button>
    </div>
    <p role="alert" v-if="error" class="rp-alert">{{ error }} <button @click="reload">刷新</button></p>
    <p v-if="!filtered.length">暂无符合条件的错题。</p>
    <article class="rp-card" v-for="r in visible" :key="r.id">
      <div class="rp-row">
        <input
          v-if="batch"
          type="checkbox"
          :aria-label="'选择 ' + (r.statement || r.id)"
          :disabled="busy || !r.linked || r.added"
          :value="r.questionId"
          v-model="pending"
        />
        <strong>{{ subjects[r.subject] }} · {{ grade(r.grade) }}</strong
        ><small>{{ day(r.collectedAt) }}</small>
      </div>
      <button class="rp-link" @click="emit('original', r.id)">
        <p class="clamp">{{ r.statement || questions[r.questionId]?.content || '查看原始错题与图片' }}</p>
        <img
          v-for="src in questions[r.questionId]?.picturePaths"
          loading="lazy"
          class="thumb"
          :key="src"
          :src="src"
          alt="题目插图"
        />
      </button>
      <p v-if="r.stats" class="muted">{{ statsText(r.stats) }}</p>
      <p v-if="r.stats?.open" class="warning">已有未完成的重练作业</p>
      <div class="rp-row">
        <button @click="emit('original', r.id)">错题详情</button>
        <button v-if="r.stats?.latest" @click="history(r)">重练记录</button>
        <button
          v-if="!batch || r.added || !r.linked"
          :disabled="busy || !r.linked || batch"
          :aria-pressed="r.added"
          @click="toggle(r)"
        >
          {{ label(r) }}
        </button>
      </div>
    </article>
    <div v-if="pages > 1" class="rp-row">
      <button :disabled="page === 1" @click="page--">上一页</button>{{ page }} / {{ pages
      }}<button :disabled="page === pages" @click="page++">下一页</button>
    </div>
    <div v-if="batch" class="rp-foot">
      <button class="primary" :disabled="busy || !pending.length" @click="add(pending)">
        加入待组卷 · {{ pending.length }}
      </button>
    </div>
    <button class="basket primary" :disabled="busy || !initial" @click="draft = true">
      待组卷 · {{ total }}
    </button>
    <PracticeDialog panel v-if="filtering" title="筛选错题" @close="filtering = false">
      <h3>学科</h3>
      <label v-for="s in subjectChoices" :key="s"
        ><input type="checkbox" :value="s" v-model="form.subjects" />{{ subjects[s] }}</label
      >
      <h3>年级</h3>
      <label v-for="g in grades" :key="g"
        ><input type="checkbox" :value="g" v-model="form.grades" />{{ grade(g) }}</label
      >
      <h3>收录时间</h3>
      <div class="rp-row">
        <label v-for="n in [7, 30]" :key="n"
          ><input type="checkbox" v-model="form.periods" :value="n" />近 {{ n }} 天</label
        >
      </div>
      <div class="rp-row">
        <input aria-label="开始日期" type="date" v-model="form.start" />至<input
          aria-label="结束日期"
          type="date"
          v-model="form.end"
        />
      </div>
      <h3>重练状态</h3>
      <label v-for="s in ['new', 'correct', 'wrong', 'blank']" :key="s"
        ><input type="checkbox" :value="s" v-model="form.states" />{{ s === 'new' ? '' : '上次'
        }}{{ outcomes[s] }}</label
      >
      <h3>题库关联</h3>
      <label v-for="s in ['已关联', '未关联']" :key="s"
        ><input type="checkbox" :value="s" v-model="form.links" />{{ s }}</label
      >
      <div class="rp-row rp-foot">
        <button @click="apply(blankFilters())">清空条件</button>
        <button
          class="primary"
          :disabled="Boolean(form.start && form.end && form.start > form.end)"
          @click="apply(form)"
        >
          应用筛选
        </button>
      </div>
    </PracticeDialog>
    <PracticeDraft
      v-if="draft"
      v-bind="context"
      :book="book"
      :initial="initial"
      @close="
        () => {
          draft = false
          reload()
        }
      "
      @published="
        (id) => {
          draft = false
          task = id
          reload()
        }
      "
    />
    <PracticeTask
      v-if="task"
      v-bind="context"
      :id="task"
      @close="
        () => {
          task = ''
          reload()
        }
      "
    />
    <PracticeDialog v-if="row" title="重练记录" @close="row = null">
      <p>{{ row.statement || questions[row.questionId]?.content }}</p>
      <p v-if="row.stats">{{ statsText(row.stats) }}</p>
      <p v-if="historyError" class="warning">{{ historyError }}</p>
      <article class="rp-card" v-for="a in attempts" :key="a.id">
        <button class="rp-link" @click="expanded = expanded === a.id ? '' : a.id">
          {{ momentLabel(a.submittedAt) }} · {{ a.title }} · 第 {{ a.item.number }} 题　{{
            outcomes[a.item.result?.outcome || '']
          }}
          ▾
        </button>
        <PracticeEvidence v-if="expanded === a.id" v-bind="context" :id="a.id" :item="a.item" />
      </article>
    </PracticeDialog>
  </section>
  <p v-else-if="error" class="rp" role="alert">{{ error }} <button @click="reload">重试</button></p>
</template>
<script setup lang="ts">
import { momentLabel } from '@shared/utils/dateTime'
import { ref, computed, onMounted, onBeforeUnmount } from 'vue'
import PracticeDialog from './PracticeDialog.vue'
import PracticeDraft from './PracticeDraft.vue'
import PracticeTask from './PracticeTask.vue'
import PracticeEvidence from './PracticeEvidence.vue'
import {
  subjects,
  statsText,
  request,
  message,
  day,
  matches,
  filters,
  blankFilters,
  outcomes,
  type Book,
  type Context,
  type Item,
  type Source,
} from './practice'
const props = defineProps<Context & { examId?: string }>()
const emit = defineEmits<{ original: [string]; ready: [boolean] }>()
const context: Context = { studentId: props.studentId, teacher: props.teacher, fetcher: props.fetcher }
const key = (props.teacher ? 'teacher:' : 'learner:') + props.studentId
const book = ref<Book>(),
  busy = ref(false),
  error = ref(''),
  pending = ref<string[]>([]),
  batch = ref(false),
  draft = ref(false),
  task = ref('')
const applied = ref(filters.get(key) || blankFilters()),
  form = ref(blankFilters()),
  filtering = ref(false),
  page = ref(1)
const count = computed(
  () =>
    [
      applied.value.subjects.length,
      applied.value.grades.length,
      applied.value.links.length,
      applied.value.states.length,
      applied.value.periods.length || applied.value.start || applied.value.end,
    ].filter(Boolean).length,
)
const records = computed(() => book.value?.records || [])
const questions = computed(() => Object.fromEntries((book.value?.questions || []).map((x) => [x.id, x])))
const filtered = computed(() =>
  records.value.filter((r) => (!props.examId || r.examId === props.examId) && matches(r, applied.value)),
)
const pages = computed(() => Math.ceil(filtered.value.length / 10))
const visible = computed(() => filtered.value.slice((page.value - 1) * 10, page.value * 10))
const subjectChoices = computed(() => [...new Set(records.value.map((x) => x.subject))].sort())
const grades = computed(() => [...new Set(records.value.map((x) => x.grade))].sort((a, b) => a - b))
function grade(g: number) {
  return g ? g + ' 年级' : '年级未设置'
}
const total = computed(() => book.value?.lists.reduce((n, l) => n + l.draft.items.length, 0) || 0)
const initial = computed(
  () =>
    book.value?.lists.find((x) => x.draft.items.length)?.subject ||
    filtered.value.find((x) => x.linked)?.subject ||
    records.value.find((x) => x.linked)?.subject ||
    0,
)
function openFilter() {
  form.value = JSON.parse(JSON.stringify(applied.value))
  filtering.value = true
}
function apply(next: ReturnType<typeof blankFilters>) {
  if (JSON.stringify(next) !== JSON.stringify(applied.value)) {
    if (pending.value.length && !confirm('变更筛选会清空尚未加入的勾选，继续？')) return
    pending.value = []
    applied.value = next
    filters.set(key, next)
    page.value = 1
  }
  filtering.value = false
}
let disposed = false
async function reload() {
  error.value = ''
  try {
    const response = await context.fetcher(
      '/api/homework/repractice/' + encodeURIComponent(context.studentId) + '/book',
      {
        method: 'POST',
        headers: { 'Content-Type': 'application/json' },
        body: '{}',
      },
    )
    if (response.status === 503 && !book.value) return
    if (!response.ok) throw new Error('暂时无法加载重练记录')
    const result: Book = await response.json()
    if (!Array.isArray(result?.records) || !Array.isArray(result?.lists) || !Array.isArray(result?.questions))
      throw new Error('暂时无法加载重练记录')
    if (disposed) return
    book.value = result
    pending.value = pending.value.filter((id) =>
      result.records.some((x) => x.questionId === id && x.linked && !x.added),
    )
    page.value = Math.min(page.value, pages.value || 1)
    emit('ready', true)
  } catch (e) {
    error.value = message(e)
  }
}
onMounted(reload)
onBeforeUnmount(() => {
  disposed = true
  emit('ready', false)
})
function label(r: Source) {
  return !r.linked ? '未关联题库' : r.added ? '已加入' : '＋ 加入组卷'
}
async function add(ids: string[]) {
  if (
    records.value.some((r) => ids.includes(r.questionId) && r.stats?.open) &&
    !confirm('所选题目已有未完成的重练作业，仍要加入？')
  )
    return
  busy.value = true
  try {
    await request(context, 'add', { ids })
    pending.value = pending.value.filter((x) => !ids.includes(x))
    await reload()
  } catch (e) {
    error.value = message(e)
  } finally {
    busy.value = false
  }
}
async function toggle(r: Source) {
  if (!r.linked || busy.value) return
  if (!r.added) return add([r.questionId])
  const list = book.value?.lists.find((l) => l.subject === r.subject)
  if (!list) return
  busy.value = true
  try {
    await request(context, 'save', {
      subject: list.subject,
      version: list.version,
      title: list.draft.title,
      items: list.draft.items.filter((i) => i.id !== r.questionId),
    })
    await reload()
  } catch (e) {
    error.value = message(e)
  } finally {
    busy.value = false
  }
}
const row = ref<Source | null>(null),
  expanded = ref(''),
  historyError = ref('')
const attempts = ref<{ id: string; title: string; submittedAt: string; item: Item }[]>([])
async function history(r: Source) {
  row.value = r
  expanded.value = ''
  historyError.value = ''
  attempts.value = []
  try {
    const data = await request<typeof attempts.value>(context, 'history', { itemId: r.questionId })
    if (row.value?.id === r.id) {
      attempts.value = data
      expanded.value = data[0]?.id || ''
    }
  } catch (e) {
    historyError.value = message(e)
  }
}
function find(id: string) {
  return records.value.find((r) => r.id === id)
}
defineExpose({ reload, find, toggle, history, label, busy, error })
</script>
