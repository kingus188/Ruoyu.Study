<template>
  <PracticeDialog title="待组卷" @close="close">
    <div class="rp-row">
      <button
        v-for="s in available"
        :key="s"
        :disabled="busy"
        :aria-pressed="s === subject"
        @click="switchTo(s)"
      >
        {{ subjects[s] }} · {{ lists.find((l) => l.subject === s)?.draft.items.length || 0 }}
      </button>
    </div>
    <p v-if="error" class="rp-alert" role="alert">{{ error }} <button @click="reload">重新读取</button></p>
    <template v-if="current">
      <div class="rp-row">
        <input
          class="rp-grow"
          aria-label="试卷名称"
          maxlength="100"
          v-model="current.draft.title"
          @input="save"
        />
        <button
          @click="
            () => {
              recommend = true
              restart()
            }
          "
          :disabled="busy"
        >
          系统推荐
        </button>
      </div>
      <div class="rp-row">
        <strong>已选 {{ checked }} / 20　共 {{ items.length }} 道</strong
        ><small>{{ saving ? '保存中…' : saved ? '已保存' : '' }}</small>
        <button :disabled="items.length < 2" @click="shuffle">打乱顺序</button>
        <button :disabled="!items.length" @click="clear">清空列表</button>
      </div>
      <article
        class="rp-card"
        v-for="(item, i) in items"
        :key="item.id"
        draggable="true"
        @dragstart="dragged = i"
        @dragover.prevent
        @drop.prevent="move(dragged, i)"
      >
        <div class="rp-row">
          <label class="rp-grow"
            ><input type="checkbox" :checked="item.selected" @change="toggle(item, $event)" /> {{ i + 1 }}.
            {{ questions[item.id]?.content || '图片题目' }}</label
          >
          <button aria-label="上移" :disabled="i === 0" @click="move(i, i - 1)">↑</button>
          <button aria-label="下移" :disabled="i === items.length - 1" @click="move(i, i + 1)">↓</button>
          <button
            @click="
              () => {
                items.splice(i, 1)
                save()
              }
            "
          >
            移除
          </button>
        </div>
        <p v-for="(option, n) in questions[item.id]?.options" :key="n">
          {{ String.fromCharCode(65 + n) }}. {{ option }}
        </p>
        <img
          class="thumb"
          v-for="url in questions[item.id]?.picturePaths"
          :src="url"
          :key="url"
          alt="题目插图"
          referrerpolicy="no-referrer"
        />
        <p v-if="rows[item.id]?.stats" class="muted">{{ statsText(rows[item.id]!.stats!) }}</p>
        <div class="rp-row">
          作答留白 <button @click="space(item, mm(item) - 5)">−</button
          ><input
            aria-label="作答留白毫米"
            style="width: 86px"
            type="number"
            min="0"
            step="any"
            :value="mm(item)"
            @change="space(item, Number(($event.target as HTMLInputElement).value))"
          />mm <button @click="space(item, mm(item) + 5)">＋</button
          ><button
            @click="
              () => {
                item.spaceMm = null
                save()
              }
            "
          >
            恢复默认
          </button>
          <label><input type="checkbox" v-model="item.breakBefore" @change="save" />从新的一页开始</label>
        </div>
      </article>
      <p v-if="!items.length">暂无题目，可使用系统推荐或返回错题本添加。</p>
      <footer class="rp-foot rp-row">
        <button v-if="live" class="rp-row" :disabled="busy" @click="previewPaper">
          <img class="thumb" :src="live.image" alt="排版缩略图" />共 {{ live.count }} 页
        </button>
        <strong>已选 {{ checked }} 道</strong>
        <label v-if="teacher">截止日期（可选）<input type="date" v-model="deadline" /></label>
        <button
          class="primary"
          :disabled="busy || !checked || !current.draft.title.trim()"
          @click="previewPaper"
        >
          {{ busy ? '准备中…' : '预览试卷' }}
        </button>
      </footer>
    </template>
    <PracticeDialog v-if="recommend" title="系统推荐" panel @close="recommend = false">
      <div class="rp-row">
        <button v-for="n in [5, 10, 15, 20]" :key="n" :aria-pressed="size === n" @click="size = n">
          {{ n }} 道
        </button>
        <label
          >自定义 <input type="number" min="1" max="20" style="width: 76px" v-model.number="size"
        /></label>
      </div>
      <div class="rp-row">
        <label v-for="g in ['wrong', 'blank', 'new']" :key="g"
          ><input type="checkbox" :value="g" v-model="groups" />{{ g === 'new' ? '' : '上次'
          }}{{ outcomes[g] }}</label
        >
      </div>
      <div class="rp-row">
        <select class="ip-select" v-model="order" aria-label="推荐顺序">
          <option value="oldest">最早优先</option>
          <option value="newest">最近优先</option>
          <option value="random">随机抽取</option>
        </select>
        <button :disabled="busy || !groups.length" @click="suggest()">重新推荐</button
        ><button :disabled="busy" @click="restart">重新开始</button>
      </div>
      <p v-if="notice" class="warning">{{ notice }}</p>
      <article class="rp-card" v-for="(r, i) in suggestions" :key="r.id">
        <div class="rp-row">
          <label class="rp-grow"
            ><input type="checkbox" v-model="r.keep" />{{
              r.reason === 'new' ? '未重练' : '上次' + outcomes[r.reason]
            }}</label
          >
          <button :disabled="busy" @click="suggest(i)">换一题</button>
        </div>
        <p>{{ questions[r.id]?.content || '图片题目' }}</p>
        <p v-for="(option, n) in questions[r.id]?.options" :key="n">
          {{ String.fromCharCode(65 + n) }}. {{ option }}
        </p>
        <img
          v-for="url in questions[r.id]?.picturePaths"
          :key="url"
          class="thumb"
          :src="url"
          alt="题目插图"
        />
      </article>
      <footer class="rp-foot">
        <button class="primary" :disabled="busy || !suggestions.some((r) => r.keep)" @click="accept">
          加入待组卷 {{ suggestions.filter((r) => r.keep).length }} 道
        </button>
      </footer>
    </PracticeDialog>
    <PracticeDialog v-if="preview" title="试卷预览" @close="preview = null">
      <p v-if="error" class="rp-alert">{{ error }}</p>
      <div class="rp-row">
        <button :disabled="page <= 1 || busy" @click="showPage(page - 1)">上一页</button>
        <strong>{{ page }} / {{ preview.count }}</strong
        ><button :disabled="page >= preview.count || busy" @click="showPage(page + 1)">下一页</button>
        <button class="primary" :disabled="busy || !image" @click="publish()">确认布置作业</button>
      </div>
      <div class="rp-card" v-if="conflict">
        <p>第 {{ duplicateNumbers }} 题已有未完成的重练作业。</p>
        <button :disabled="busy" @click="removeDuplicates">从本卷移除并重新预览</button>
        <button :disabled="busy" @click="publish(conflict.challenge)">继续布置</button>
      </div>
      <img v-if="image" class="sheet" :src="image" alt="试卷预览" />
      <p v-else>正在加载页面…</p>
    </PracticeDialog>
  </PracticeDialog>
</template>

<script setup lang="ts">
import { computed, ref, onBeforeUnmount } from 'vue'
import PracticeDialog from './PracticeDialog.vue'
import {
  changed,
  day,
  message,
  outcomes,
  request,
  statsText,
  subjects,
  type Book,
  type Choice,
  type Context,
  type List,
} from './practice'
const props = defineProps<Context & { book: Book; initial: number }>()
const emit = defineEmits<{ close: []; published: [string] }>()
const lists = ref<List[]>(structuredClone(JSON.parse(JSON.stringify(props.book.lists))))
const subject = ref(props.initial)
const available = computed(() =>
  [
    ...new Set([
      ...props.book.records.filter((x) => x.linked).map((x) => x.subject),
      ...lists.value.map((l) => l.subject),
    ]),
  ].sort(),
)
const questions = computed(() => Object.fromEntries(props.book.questions.map((x) => [x.id, x])))
const rows = computed(() => Object.fromEntries(props.book.records.map((x) => [x.questionId, x])))
const adding = ref(false),
  saving = ref(false),
  saved = ref(false),
  error = ref(''),
  deadline = ref('')
const busy = computed(() => adding.value || saving.value)
const current = computed(() => lists.value.find((x) => x.subject === subject.value))
const items = computed(() => current.value?.draft.items || [])
const checked = computed(() => items.value.filter((x) => x.selected).length)
const preview = ref<{ id: string; count: number } | null>(null),
  image = ref(''),
  page = ref(1)
const conflict = ref<{ duplicates: string[]; challenge: string } | null>(null)
const duplicateNumbers = computed(() =>
  items.value
    .filter((i) => i.selected)
    .flatMap((x, n) => (conflict.value?.duplicates.includes(x.id) ? [n + 1] : []))
    .join('、'),
)
const live = ref<{ id: string; count: number; image: string }>()
let revision = 0,
  refreshTimer: number | undefined
function invalidate() {
  revision++
  clearTimeout(refreshTimer)
  live.value = undefined
}
onBeforeUnmount(invalidate)
function schedulePreview() {
  if (!checked.value || !current.value?.draft.title.trim()) return
  const version = current.value.version,
    s = subject.value,
    turn = revision
  refreshTimer = window.setTimeout(async () => {
    try {
      const pdf = await request<{ id: string; count: number }>(props, 'preview', { subject: s, version })
      if (turn !== revision) return
      const first = await request<{ image: string }>(props, 'preview-page', { id: pdf.id, page: 1 })
      if (turn === revision) live.value = { ...pdf, ...first }
    } catch {
      /* Explicit preview surfaces errors and permits retry. */
    }
  }, 850)
}
let dragged = -1,
  dirty = false
function switchTo(s: number) {
  invalidate()
  saved.value = false
  subject.value = s
  deadline.value = ''
  if (!current.value) lists.value.push({ subject: s, version: 0, draft: { title: '', items: [] } })
  if (current.value && !current.value.draft.title)
    current.value.draft.title = subjects[s] + '错题重练 ' + day(new Date().toISOString())
}
switchTo(props.initial)
async function save() {
  invalidate()
  dirty = true
  if (saving.value) return
  const list = current.value
  if (!list) return
  saving.value = true
  saved.value = false
  error.value = ''
  try {
    while (dirty) {
      dirty = false
      const r = await request<{ version: number }>(props, 'save', {
        subject: list.subject,
        version: list.version,
        ...list.draft,
      })
      list.version = r.version
    }
    saved.value = true
    schedulePreview()
  } catch (e) {
    error.value = message(e)
    dirty = true
  } finally {
    saving.value = false
  }
}
function close() {
  if (!busy.value && (!dirty || confirm('更改未保存，确认离开？'))) emit('close')
}
async function reload() {
  try {
    lists.value = (await request<Book>(props, 'book')).lists
    dirty = false
    switchTo(subject.value)
    error.value = ''
  } catch (e) {
    error.value = message(e)
  }
}
function move(from: number, to: number) {
  if (from < 0 || to < 0 || from >= items.value.length || to >= items.value.length) return
  items.value.splice(to, 0, items.value.splice(from, 1)[0]!)
  dragged = -1
  void save()
}
function shuffle() {
  for (let i = items.value.length - 1; i > 0; i--) {
    const j = Math.floor(Math.random() * (i + 1))
    const a = items.value[i]!
    items.value[i] = items.value[j]!
    items.value[j] = a
  }
  void save()
}
function clear() {
  if (confirm('清空该学科的待组卷列表？')) {
    items.value.splice(0)
    void save()
  }
}
function toggle(i: Choice, event: Event) {
  if (!i.selected && checked.value >= 20) {
    ;(event.target as HTMLInputElement).checked = false
    error.value = '每份试卷最多 20 道题，请先取消勾选其他题目'
    return
  }
  i.selected = !i.selected
  void save()
}
function mm(i: Choice) {
  return i.spaceMm ?? questions.value[i.id]?.answerSpaceMm ?? 0
}
function space(i: Choice, n: number) {
  i.spaceMm = Math.max(0, n || 0)
  void save()
}

const groups = ref(['wrong', 'blank', 'new'])
const recommend = ref(false),
  size = ref(10),
  order = ref('oldest'),
  notice = ref('')
type Suggestion = { id: string; reason: string; keep: boolean }
const suggestions = ref<Suggestion[]>([])
const seen = new Set<string>()
function restart() {
  seen.clear()
  suggestions.value = []
  void suggest()
}
async function suggest(index?: number) {
  if (!Number.isInteger(size.value) || size.value < 1 || size.value > 20) {
    notice.value = '请选择 1 至 20 道题'
    return
  }
  adding.value = true
  try {
    const count = index == null ? size.value : 1
    const rows = await request<Suggestion[]>(props, 'recommend', {
      subject: subject.value,
      count,
      groups: groups.value,
      order: order.value,
      seen: [...seen],
    })
    rows.forEach((r) => {
      seen.add(r.id)
      r.keep = true
    })
    notice.value =
      rows.length === 0
        ? '候选题已用尽，可以重新开始'
        : rows.length < count
          ? '当前仅有 ' + rows.length + ' 道符合条件的错题'
          : ''
    if (index != null && rows[0]) suggestions.value[index] = rows[0]
    else if (index == null) suggestions.value = rows
  } catch (e) {
    notice.value = message(e)
  } finally {
    adding.value = false
  }
}
async function accept() {
  adding.value = true
  try {
    const title = current.value?.draft.title
    await request(props, 'add', {
      token: 'recommend',
      ids: suggestions.value.filter((x) => x.keep).map((x) => x.id),
    })
    await reload()
    if (current.value && title) current.value.draft.title = title
    await save()
    recommend.value = false
  } catch (e) {
    notice.value = message(e)
  } finally {
    adding.value = false
  }
}
async function showPage(n: number) {
  adding.value = true
  image.value = ''
  try {
    image.value = (
      await request<{ image: string }>(props, 'preview-page', { id: preview.value?.id, page: n })
    ).image
    page.value = n
  } catch (e) {
    error.value = message(e)
  } finally {
    adding.value = false
  }
}
async function previewPaper() {
  if (!current.value) return
  if (live.value && !dirty) {
    conflict.value = null
    preview.value = { id: live.value.id, count: live.value.count }
    page.value = 1
    image.value = live.value.image
    return
  }
  if (!saved.value || dirty) await save()
  if (dirty) return
  invalidate()
  adding.value = true
  conflict.value = null
  try {
    preview.value = await request(props, 'preview', {
      subject: subject.value,
      version: current.value.version,
    })
    await showPage(1)
  } catch (e) {
    error.value = message(e)
  } finally {
    adding.value = false
  }
}
async function removeDuplicates() {
  items.value.forEach((i) => {
    if (conflict.value?.duplicates.includes(i.id)) i.selected = false
  })
  preview.value = null
  await save()
  if (checked.value && !dirty) await previewPaper()
}
async function publish(override?: string) {
  adding.value = true
  try {
    const result = await request<{ id: string; duplicates: string[]; challenge: string }>(props, 'publish', {
      subject: subject.value,
      id: preview.value?.id,
      version: current.value?.version,
      override,
      deadline: deadline.value ? new Date(deadline.value + 'T23:59:59.999').toISOString() : null,
    })
    if (result.challenge) {
      conflict.value = result
      return
    }
    changed()
    emit('published', result.id)
  } catch (e) {
    error.value = message(e)
  } finally {
    adding.value = false
  }
}
</script>
