<template>
  <section v-if="book" class="rp rp-book rp-stack" ref="bookTop" :style="{ '--stick-gap': stickGap + 'px' }">
    <div class="rp-row rp-toolbar" :class="{ 'is-batch': batch, 'is-stuck': stuck }">
      <span class="rp-grow rp-muted" v-if="!batch"
        >共 <b>{{ filtered.length }}</b> 道</span
      >
      <button :class="{ 'rp-soft': count }" @click="openFilter">
        <PracticeIcon name="filter" />筛选{{ count ? ' · ' + count : '' }}
      </button>
      <button :disabled="busy || !initial" :aria-pressed="batch" @click="toggleBatch">
        <PracticeIcon name="select" />{{ batch ? '退出选择' : '批量选择' }}
      </button>
      <template v-if="initial">
        <button v-if="batch" class="rp-primary" :disabled="busy || !pending.length" @click="add(pending)">
          <PracticeIcon name="check" />加入待组卷 · {{ pending.length }}
        </button>
        <button v-else class="rp-primary" :disabled="busy" @click="draft = true">
          <PracticeIcon name="paper" />待组卷 · {{ total }}<PracticeIcon name="next" />
        </button>
      </template>
    </div>
    <p role="alert" v-if="error" class="ip-alert">{{ error }} <button @click="reload">刷新</button></p>
    <EmptyState
      v-if="!filtered.length && !error"
      :icon="count ? 'search' : 'book'"
      :title="count ? '没有符合筛选条件的错题' : '暂无错题'"
      :description="count ? '换个条件，或清空后查看全部。' : '确认后的错题会收在这里。'"
      :action-text="count ? '清空条件' : undefined"
      @action="apply(blankFilters())"
    />
    <div class="rp-records">
      <article
        class="ip-panel rp-card rp-stack"
        v-for="r in visible"
        :key="r.id"
        :class="{ 'rp-picked': batch && pending.includes(r.questionId) }"
      >
        <div class="rp-row rp-muted">
          <label v-if="batch" class="rp-pick">
            <input
              type="checkbox"
              :aria-label="'选择 ' + (r.statement || r.id)"
              :disabled="busy || !r.linked || r.added"
              :value="r.questionId"
              v-model="pending"
            />
            {{ pending.includes(r.questionId) ? '已选' : '选择' }}
          </label>
          <span class="ip-subject" :data-subject="getSubjectClass(subjects[r.subject] || '')">{{ subjects[r.subject] || '未知学科' }}</span>{{ gradeName(r.grade) }}
          <time class="rp-end" :title="exactLabel(r.collectedAt)">{{ dayLabel(r.collectedAt) }} 收录</time>
        </div>
        <button class="rp-plain rp-stem" @click="emit('original', r.id)">
          <span class="rp-clamp">{{
            r.statement || questions[r.questionId]?.content || '查看原始错题与图片'
          }}</span>
          <span v-for="src in questions[r.questionId]?.picturePaths" class="rp-figure" :key="src">
            <img v-image-state loading="lazy" :src="src" alt="题目插图" referrerpolicy="no-referrer" />
          </span>
        </button>
        <PracticeActions :row="r" :batch="batch" :busy="busy" @history="history" @toggle="toggle">
          <button class="rp-flat" @click="emit('original', r.id)">错题详情</button>
        </PracticeActions>
      </article>
    </div>
    <ListPagination
      v-if="pages > 1"
      class="rp-pages"
      :current-page="page"
      :total-pages="pages"
      :total-count="filtered.length"
      count-unit="道"
      label="错题分页"
      @change="turnPage"
    />
    <ConfirmDialog
      managed-focus
      confirm-btn-class="primary"
      :visible="!!addingIds"
      title="仍要加入组卷吗？"
      description="所选题目中有未完成的重练作业，继续加入可能会重复练习。"
      confirm-text="继续加入"
      @cancel="addingIds = null"
      @confirm="add(addingIds!, true)"
    />
    <PracticeDialog ref="filterPanel" panel v-if="filtering" title="筛选错题" @close="filtering = false">
      <div class="rp-options">
        <h3>学科</h3>
        <label class="ip-pick" v-for="s in subjectChoices" :key="s"
          ><input type="checkbox" :value="s" v-model="form.subjects" />{{ subjects[s] }}</label
        >
        <h3>年级</h3>
        <label class="ip-pick" v-for="g in grades" :key="g"
          ><input type="checkbox" :value="g" v-model="form.grades" />{{ gradeName(g) }}</label
        >
        <h3>收录时间</h3>
        <label class="ip-pick" v-for="n in [7, 30]" :key="n"
          ><input type="checkbox" v-model="form.periods" :value="n" />近 {{ n }} 天</label
        >
        <div class="rp-dates">
          <input aria-label="开始日期" type="date" v-model="form.start" />至<input
            aria-label="结束日期"
            type="date"
            v-model="form.end"
          />
        </div>
        <h3>重练状态</h3>
        <label class="ip-pick" v-for="s in ['new', 'correct', 'wrong', 'blank']" :key="s"
          ><input type="checkbox" :value="s" v-model="form.states" />{{ s === 'new' ? '' : '上次'
          }}{{ outcomes[s] }}</label
        >
        <h3>题库关联</h3>
        <label class="ip-pick" v-for="s in ['已关联', '未关联']" :key="s"
          ><input type="checkbox" :value="s" v-model="form.links" />{{ s }}</label
        >
      </div>
      <p v-if="form.start && form.end && form.start > form.end" class="rp-warning">
        结束日期不能早于开始日期
      </p>
      <template #footer>
        <button @click="apply(blankFilters())">清空条件</button>
        <button
          class="rp-primary rp-grow"
          :disabled="Boolean(form.start && form.end && form.start > form.end)"
          @click="apply(form)"
        >
          应用筛选
        </button>
      </template>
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
        (id, image) => {
          draft = false
          task = id
          fresh = true
          cover = image
          reload()
        }
      "
    />
    <PracticeTask
      v-if="task"
      v-bind="context"
      :id="task"
      :fresh="fresh"
      :cover="cover"
      @close="
        () => {
          task = ''
          fresh = false
          cover = ''
          reload()
        }
      "
    />

    <PracticeDialog :landscape="teacher ? 'dai' : 'qing'" v-if="row" title="重练记录" @close="row = null">
      <div class="rp-card ip-panel rp-stack">
        <p class="rp-stem">{{ row.statement || questions[row.questionId]?.content }}</p>
        <PracticeStats v-if="row.stats" :stats="row.stats" />
      </div>
      <p v-if="historyError" class="ip-alert" role="alert">
        {{ historyError }} <button @click="history(row)">重试</button>
      </p>
      <p v-else-if="loadingHistory" class="ip-loading" role="status">正在读取重练记录…</p>
      <EmptyState v-else-if="!attempts.length" icon="paper" title="暂无已确认的重练记录" />
      <article class="ip-panel rp-card rp-stack" v-for="a in attempts" :key="a.id">
        <button
          class="rp-plain rp-row"
          :aria-expanded="expanded === a.id"
          @click="expanded = expanded === a.id ? '' : a.id"
        >
          <span class="rp-grow"
            ><strong>{{ a.title }}</strong> <br /><time class="rp-muted" :title="exactLabel(a.submittedAt)"
              >{{ momentLabel(a.submittedAt) }} 提交 · 第 {{ a.item.number }} 题</time
            >
          </span>
          <span class="rp-tag" :data-state="a.item.result?.outcome">{{
            outcomes[a.item.result?.outcome || '']
          }}</span>
          <PracticeIcon :name="expanded === a.id ? 'up' : 'down'" />
        </button>
        <PracticeEvidence v-if="expanded === a.id" v-bind="context" :id="a.id" :item="a.item" />
      </article>
    </PracticeDialog>
  </section>
  <SkeletonCard v-else-if="probing" />
  <p v-else-if="error" class="ip-alert" role="alert">{{ error }} <button @click="reload">重试</button></p>
</template>
<script setup lang="ts">
import EmptyState from '../data/EmptyState.vue'
import PracticeIcon from './PracticeIcon.vue'
import PracticeActions from './PracticeActions.vue'
import PracticeStats from './PracticeStats.vue'
import ConfirmDialog from '../common/ConfirmDialog.vue'
import SkeletonCard from '../common/SkeletonCard.vue'
import ListPagination from '../common/ListPagination.vue'
import { useStickyBar } from '../../composables/useStickyBar'
import { vImageState } from '@shared/utils/imageState'
import { dayLabel, exactLabel, momentLabel } from '@shared/utils/dateTime'
import { getSubjectClass } from '@shared/utils/record'
import { ref, computed, onMounted, onBeforeUnmount } from 'vue'
import PracticeDialog from './PracticeDialog.vue'
import PracticeDraft from './PracticeDraft.vue'
import PracticeTask from './PracticeTask.vue'
import PracticeEvidence from './PracticeEvidence.vue'
import {
  subjects,
  gradeName,
  request,
  message,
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
const emit = defineEmits<{
  original: [string]
  ready: [boolean]
  /** The first read is on its way: the host holds back the plain archive, so the page doesn't swap layouts. */
  probing: [boolean]
}>()
const context: Context = { studentId: props.studentId, teacher: props.teacher, fetcher: props.fetcher }
const key = (props.teacher ? 'teacher:' : 'learner:') + props.studentId
const book = ref<Book>(),
  busy = ref(false),
  error = ref(''),
  pending = ref<string[]>([]),
  batch = ref(false),
  draft = ref(false),
  task = ref(''),
  /** The paper was published a moment ago: the task opens on handing it out, with the previewed first page. */
  fresh = ref(false),
  cover = ref('')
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
const total = computed(() => book.value?.lists.reduce((n, l) => n + l.draft.items.length, 0) || 0)
const lastAdded = ref<number>()
const initial = computed(
  () =>
    book.value?.lists.find((x) => x.subject === lastAdded.value && x.draft.items.length)?.subject ||
    (applied.value.subjects.length === 1 && filtered.value.find((x) => x.linked)?.subject) ||
    book.value?.lists.find((x) => x.draft.items.length)?.subject ||
    filtered.value.find((x) => x.linked)?.subject ||
    records.value.find((x) => x.linked)?.subject ||
    0,
)
const bookTop = ref<HTMLElement>()
const filterPanel = ref<InstanceType<typeof PracticeDialog>>()
const addingIds = ref<string[] | null>(null)
// The toolbar sticks flush with the portal view's top edge; its shadow shows only while stuck.
const { stuck, gap: stickGap } = useStickyBar(() => bookTop.value?.querySelector('.rp-toolbar'))
function turnPage(next: number) {
  page.value = next
  bookTop.value?.scrollIntoView({ block: 'start' })
}
function toggleBatch() {
  batch.value = !batch.value
  pending.value = []
}
function openFilter() {
  form.value = JSON.parse(JSON.stringify(applied.value))
  filtering.value = true
}
async function apply(next: ReturnType<typeof blankFilters>) {
  if (JSON.stringify(next) !== JSON.stringify(applied.value)) {
    if (
      pending.value.length &&
      !(await filterPanel.value?.confirmAction(
        '更改筛选条件？',
        '尚未加入待组卷的勾选会被清空。',
        '继续筛选',
      ))
    )
      return
    pending.value = []
    applied.value = next
    filters.set(key, next)
    page.value = 1
    bookTop.value?.scrollIntoView({ block: 'start' })
    lastAdded.value = undefined
  }
  filtering.value = false
}
let disposed = false
/** A read slower than this shows the plain archive after all, instead of keeping the page on a placeholder. */
const PROBE_LIMIT = 3000
const probing = ref(false)
let probeTimer: ReturnType<typeof setTimeout> | undefined
function probe(on: boolean) {
  clearTimeout(probeTimer)
  if (probing.value === on) return
  probing.value = on
  emit('probing', on)
  if (on) probeTimer = setTimeout(() => probe(false), PROBE_LIMIT)
}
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
    error.value = book.value ? '错题本未刷新，' + message(e) : message(e)
  }
}
onMounted(async () => {
  probe(true)
  await reload()
  if (!disposed) probe(false)
})
onBeforeUnmount(() => {
  disposed = true
  probe(false)
  emit('ready', false)
})
async function add(ids: string[], confirmed = false) {
  if (!confirmed && records.value.some((r) => ids.includes(r.questionId) && r.stats?.open)) {
    addingIds.value = ids
    return
  }
  addingIds.value = null
  busy.value = true
  try {
    await request(context, 'add', { ids })
    lastAdded.value = records.value.find((r) => r.questionId === ids[0])?.subject
    pending.value = pending.value.filter((x) => !ids.includes(x))
    if (!pending.value.length) batch.value = false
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
const loadingHistory = ref(false)
const row = ref<Source | null>(null),
  expanded = ref(''),
  historyError = ref('')
const attempts = ref<{ id: string; title: string; submittedAt: string; item: Item }[]>([])
async function history(r: Source) {
  row.value = r
  loadingHistory.value = true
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
    if (row.value?.id === r.id) historyError.value = message(e)
  } finally {
    if (row.value?.id === r.id) loadingHistory.value = false
  }
}
function find(id: string) {
  return records.value.find((r) => r.id === id)
}
defineExpose({ reload, find, toggle, history, busy, error })
</script>
