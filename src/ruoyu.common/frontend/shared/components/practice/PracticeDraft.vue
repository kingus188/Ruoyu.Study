<template>
  <PracticeDialog
    :landscape="teacher ? 'dai' : 'qing'"
    ref="editor"
    title="待组卷"
    back="返回错题本"
    @close="close"
  >
    <template #actions
      ><span class="rp-muted rp-save" role="status">{{ saving ? '保存中…' : saved ? '已保存' : '' }}</span
      ><PracticeTrail :current="1"
    /></template>
    <div v-if="available.length > 1" ref="subjectRow" v-glide v-scroll-fade class="rp-row rp-switch" role="group" aria-label="各科待组卷">
      <button
        v-for="s in available"
        :key="s"
        :disabled="busy || dirty"
        :aria-pressed="s === subject"
        @click="s !== subject && switchTo(s)"
      >
        {{ subjects[s] }} · {{ lists.find((l) => l.subject === s)?.draft.items.length || 0 }}
      </button>
    </div>
    <p v-if="error && !preview" class="ip-alert" role="alert">
      {{ error }}
      <!-- Offer only the recovery that fits the failure; a local rule needs none. -->
      <button v-if="errorKind === 'save' && dirty" @click="save">重试保存</button>
      <button v-if="errorKind === 'save' || errorKind === 'load'" @click="refreshList">重新读取</button>
      <button v-if="errorKind === 'preview'" @click="previewPaper">重新预览</button>
    </p>
    <div v-if="current" class="rp-composer" :inert="adding">
      <aside class="ip-panel rp-card rp-stack rp-settings">
        <label class="rp-field"
          >试卷名称
          <input maxlength="100" v-model="current.draft.title" @input="save" placeholder="填写试卷名称" />
        </label>
        <label v-if="teacher" class="rp-field"
          >截止日期（可选）<input type="date" v-model="deadline"
        /></label>
        <div class="rp-row rp-muted">
          <strong class="rp-grow">A4 · 单栏</strong>
          <span :class="{ 'rp-warning': liveState === 'failed' }">{{ pageNote }}</span>
        </div>
        <!-- The last good page stays visible, dimmed, while the edited layout is being regenerated. -->
        <div
          v-if="shown || liveState !== 'idle'"
          class="rp-mini"
          :class="{ 'is-updating': updating, 'is-failed': liveState === 'failed', 'is-stacked': (shown?.count || 0) > 1 }"
          :aria-busy="updating"
        >
          <button
            class="rp-plain"
            :disabled="busy || !live"
            :aria-label="live ? '查看试卷预览' : '试卷预览更新中'"
            @click="previewPaper"
          >
            <span
              ><img v-if="shown" v-image-state :src="shown.image" alt="排版缩略图" /><i v-else class="rp-mini-blank"></i
            ></span>
            <em v-if="live" class="rp-mini-open" aria-hidden="true"><PracticeIcon name="zoomIn" /></em>
          </button>
          <p v-if="updating" class="rp-mini-status" role="status">
            <i class="global-spinner" aria-hidden="true"></i><span>{{ stale ? '正在更新预览…' : '正在生成预览…' }}</span>
          </p>
          <p v-else-if="liveState === 'failed'" class="rp-mini-status" role="alert">
            <span>预览更新失败</span>
            <button class="rp-soft" @click="retryLive">重试</button>
          </p>
        </div>
        <p class="rp-muted rp-desktop">
          {{ shown ? '点击缩略图查看完整试卷。' : '' }}拖动题目调整顺序。未选题目会保留在清单中。
        </p>
      </aside>
      <div class="rp-stack rp-questions">
        <div class="rp-row">
          <h3 class="rp-grow">
            {{ subjects[subject] }}题目 <span class="rp-muted">共 {{ items.length }} 道</span>
          </h3>
          <button class="rp-soft" @click="openRecommendations" :disabled="busy || dirty">
            <PracticeIcon name="stars" />系统推荐
          </button>
        </div>
        <div v-if="items.length" class="rp-row rp-tools">
          <button class="rp-flat" :aria-pressed="layout" @click="layout = !layout">
            <PracticeIcon name="paper" />{{ layout ? '收起排版' : '调整排版' }}
          </button>
          <span class="rp-grow"></span>
          <button class="rp-flat" :disabled="items.length < 2" @click="shuffle">
            <PracticeIcon name="shuffle" />打乱顺序
          </button>
          <button class="rp-flat rp-quiet" @click="clear"><PracticeIcon name="trash" />清空列表</button>
        </div>
        <article
          class="ip-panel rp-card rp-stack rp-item"
          :class="{
            'rp-skipped': !item.selected,
            'is-dragged': dragged === i,
            'is-drop-before': over === i && dragged > i,
            'is-drop-after': over === i && dragged >= 0 && dragged < i,
          }"
          v-for="(item, i) in items"
          :key="item.id"
          draggable="true"
          @dragstart="dragged = i"
          @dragend="dragged = over = -1"
          @dragover.prevent="over = i"
          @drop.prevent="move(dragged, i)"
        >
          <div class="rp-row">
            <label class="rp-pick rp-grow">
              <PracticeIcon name="drag" /><input
                type="checkbox"
                :checked="item.selected"
                @change="toggle(item, $event)"
                :aria-label="'选择第 ' + (i + 1) + ' 项'"
              />
              {{ item.selected ? '第 ' + numbers.get(item.id) + ' 题' : '暂不入卷' }}
            </label>
            <button class="rp-flat" aria-label="上移" :disabled="i === 0" @click="move(i, i - 1)">
              <PracticeIcon name="up" />
            </button>
            <button
              class="rp-flat"
              aria-label="下移"
              :disabled="i === items.length - 1"
              @click="move(i, i + 1)"
            >
              <PracticeIcon name="down" />
            </button>
            <button class="rp-flat rp-quiet" aria-label="移除" title="移除" @click="remove(i)">
              <PracticeIcon name="trash" />
            </button>
          </div>
          <PracticeQuestion :question="questions[item.id]" />
          <div v-if="!layout && (item.spaceMm != null || item.breakBefore)" class="rp-row rp-muted">
            <span v-if="item.spaceMm != null">留白 {{ mm(item) }} mm</span>
            <span v-if="item.breakBefore">从新的一页开始</span>
          </div>
          <template v-if="layout">
            <div v-for="(picture, index) in questions[item.id]?.pictures" :key="picture.key" class="rp-row rp-spacing">
              <span>图 {{ index + 1 }} 打印宽度</span>
              <div class="rp-stepper">
                <button class="rp-flat" :aria-label="'图 ' + (index + 1) + ' 减少 5 毫米'"
                  :disabled="widthMm(item, picture) <= 1"
                  @click="setWidth(item, picture, Math.max(1, widthMm(item, picture) - 5))">−</button>
                <input
                  :aria-label="'图 ' + (index + 1) + ' 打印宽度毫米'"
                  type="text" inputmode="decimal" autocomplete="off"
                  :aria-invalid="fieldError?.key === widthKey(item, picture)"
                  :value="widthMm(item, picture)"
                  @change="editWidth(item, picture, $event)"
                />mm
                <button class="rp-flat" :aria-label="'图 ' + (index + 1) + ' 增加 5 毫米'"
                  :disabled="widthMm(item, picture) >= 182"
                  @click="setWidth(item, picture, Math.min(182, widthMm(item, picture) + 5))">＋</button>
              </div>
              <button v-if="item.pictureWidthsMm?.[picture.key] != null" class="rp-flat"
                :aria-label="'图 ' + (index + 1) + ' 恢复默认'" @click="setWidth(item, picture, null)">恢复默认</button>
              <span v-if="fieldError?.key === widthKey(item, picture)" class="rp-field-error" role="alert">{{
                fieldError.text
              }}</span>
            </div>
          </template>
          <div v-if="layout" class="rp-row rp-spacing">
            <span>作答留白</span>
            <div class="rp-stepper">
              <button
                class="rp-flat"
                aria-label="减少 5 毫米"
                :disabled="mm(item) <= 0"
                @click="space(item, mm(item) - 5)"
              >
                −
              </button>
              <input
                aria-label="作答留白毫米"
                type="text"
                inputmode="decimal"
                autocomplete="off"
                :aria-invalid="fieldError?.key === item.id + ':space'"
                :value="mm(item)"
                @change="editSpace(item, $event)"
              />mm
              <button class="rp-flat" aria-label="增加 5 毫米" @click="space(item, mm(item) + 5)">＋</button>
            </div>
            <button v-if="item.spaceMm != null" class="rp-flat" @click="space(item, null)">恢复默认</button>
            <span v-if="fieldError?.key === item.id + ':space'" class="rp-field-error" role="alert">{{
              fieldError.text
            }}</span>
            <label class="rp-end"
              ><input type="checkbox" v-model="item.breakBefore" @change="save" />从新的一页开始</label
            >
          </div>
        </article>
        <EmptyState
          v-if="!items.length"
          icon="paper"
          :title="`还没有${subjects[subject]}题目`"
          description="试试系统推荐，或回到错题本手动选题。"
          action-text="返回选题"
          @action="close"
        />
      </div>
    </div>
    <template #footer>
      <div class="rp-grow">
        <strong>已选 {{ checked }} / 20 道</strong>
        <!-- Always on screen, so the layout status is visible while editing far down the list. -->
        <div class="rp-muted rp-footnote" :class="{ 'rp-warning': liveState === 'failed' }" aria-live="polite">
          <i v-if="updating && ready" class="global-spinner" aria-hidden="true"></i>
          {{
            !current?.draft.title.trim()
              ? '请填写试卷名称'
              : !checked
                ? '请勾选入卷题目'
                : updating
                  ? '正在按最新设置更新预览…'
                  : liveState === 'failed'
                    ? '预览更新失败，可点击“预览试卷”重试'
                    : live
                      ? '共 ' + live.count + ' 页 · 预览已是最新'
                      : '修改后会自动更新预览'
          }}
        </div>
      </div>
      <button
        class="rp-primary"
        :disabled="busy || !checked || !current?.draft.title.trim()"
        @click="previewPaper"
      >
        {{ adding ? '准备中…' : '预览试卷' }}<PracticeIcon name="next" />
      </button>
    </template>
    <PracticeDialog v-if="recommend" title="系统推荐" panel @close="!busy && (recommend = false)">
      <div class="rp-options">
        <h3>{{ subjects[subject] }} · 推荐题数</h3>
        <div class="rp-row">
          <div v-glide class="rp-row rp-switch" role="group" aria-label="推荐题数">
            <button v-for="n in [5, 10, 15, 20]" :key="n" :aria-pressed="size === n" @click="size = n">
              {{ n }} 道
            </button>
          </div>
          <label>自定义 <input class="rp-size" type="number" min="1" max="20" v-model.number="size" /></label>
        </div>
        <h3>优先推荐</h3>
        <label class="ip-pick" v-for="g in ['wrong', 'blank', 'new']" :key="g">
          <input type="checkbox" :value="g" v-model="groups" />{{ g === 'new' ? '' : '上次'
          }}{{ outcomes[g] }}
        </label>
      </div>
      <div class="rp-row">
        <select class="ip-select" v-model="order" aria-label="推荐顺序">
          <option value="oldest">最早优先</option>
          <option value="newest">最近优先</option>
          <option value="random">随机抽取</option>
        </select>
        <button class="rp-soft" :disabled="busy || !groups.length" @click="suggest()">重新推荐</button>
        <button class="rp-flat" :disabled="busy || !groups.length" @click="restart">重新开始</button>
      </div>
      <p v-if="busy" role="status">处理中…</p>
      <p v-else-if="notice" class="rp-warning" role="status">{{ notice }}</p>
      <article class="ip-panel rp-card rp-stack" v-for="(r, i) in suggestions" :key="r.id">
        <div class="rp-row">
          <label class="rp-grow">
            <input type="checkbox" v-model="r.keep" :disabled="busy" />
            <span class="rp-tag" :data-state="r.reason">{{
              r.reason === 'new' ? '未重练' : '上次' + outcomes[r.reason]
            }}</span>
          </label>
          <button class="rp-flat" :disabled="busy || !groups.length" @click="suggest(i)">换一题</button>
        </div>
        <PracticeQuestion :question="questions[r.id]" />
      </article>
      <template #footer>
        <button
          class="rp-primary rp-grow"
          :disabled="busy || !suggestions.some((r) => r.keep)"
          @click="accept"
        >
          加入待组卷 {{ suggestions.filter((r) => r.keep).length }} 道
        </button>
      </template>
    </PracticeDialog>
    <PracticeDialog
      ref="viewer"
      v-if="preview"
      title="试卷预览"
      back="编辑"
      @close="!busy && closePreview()"
      @keydown="pageByKey"
    >
      <template #actions><PracticeTrail :current="2" /></template>
      <p v-if="error" class="ip-alert" role="alert">
        {{ error }} <button v-if="!image" :disabled="busy" @click="showPage(requestedPage)">重试</button>
      </p>
      <div v-if="conflict" class="ip-panel rp-card rp-row rp-conflict" role="alert">
        <p class="rp-grow">
          <strong>第 {{ duplicateNumbers }} 题已有未完成的重练作业</strong>
          <span class="rp-muted">继续布置会让这些题重复练习。</span>
        </p>
        <div class="rp-row">
          <button :disabled="busy" @click="removeDuplicates">从本卷移除并重新预览</button>
          <button class="rp-primary" :disabled="busy" @click="publish(conflict.challenge)">继续布置</button>
        </div>
      </div>
      <!-- Keep the current page in place while the next one loads, so the sheet does not collapse. -->
      <div class="rp-viewer" :class="{ 'has-thumbs': preview.count > 1 }">
        <nav v-if="preview.count > 1" ref="thumbs" class="rp-thumbs" aria-label="试卷页面">
          <button
            v-for="n in preview.count"
            :key="n"
            class="rp-plain"
            :disabled="busy"
            :aria-label="'第 ' + n + ' 页'"
            :aria-current="n === requestedPage ? 'page' : undefined"
            @click="showPage(n)"
          >
            <img v-if="thumbOf(n)" :src="thumbOf(n)" alt="" /><i v-else class="rp-mini-blank"></i>
            <span>{{ n }}</span>
          </button>
        </nav>
        <div
          ref="stage"
          class="rp-stage"
          :class="{ 'is-zoomed': zoomed }"
          @touchstart.passive="swipeStart"
          @touchend.passive="swipeEnd"
        >
          <div v-if="image || turning" class="rp-sheet" :class="{ 'is-updating': turning }" :aria-busy="turning">
            <img
              v-if="image"
              v-image-state
              :src="image"
              :alt="'试卷预览第 ' + page + ' 页'"
              @error="previewFailed"
              @click="zoom"
            />
            <i v-else class="rp-mini-blank"></i>
            <p v-if="turning" class="rp-mini-status" role="status">
              <i class="global-spinner" aria-hidden="true"></i><span>正在加载第 {{ requestedPage }} 页…</span>
            </p>
          </div>
        </div>
        <aside class="rp-brief">
          <strong class="rp-brief-title">{{ current?.draft.title }}</strong>
          <p class="ip-facts rp-muted">
            <span>{{ checked }} 道题</span><span>{{ preview.count }} 页</span><span>A4 单栏</span
            ><span v-if="deadline">{{ dayLabel(deadline + 'T12:00:00') }}截止</span>
          </p>
          <div class="rp-next">
            <h3>确认布置后</h3>
            <ol class="rp-steps">
              <li v-for="(step, i) in after" :key="step.title">
                <i aria-hidden="true">{{ i + 1 }}</i>
                <div>
                  <strong>{{ step.title }}</strong>
                  <p class="rp-muted">{{ step.text }}</p>
                </div>
              </li>
            </ol>
          </div>
        </aside>
      </div>
      <template #footer>
        <div class="rp-row rp-page-controls">
          <button aria-label="上一页" :disabled="page <= 1 || busy" @click="showPage(page - 1)">
            <PracticeIcon name="back" />
          </button>
          <span aria-live="polite">{{ turning ? requestedPage : page }} / {{ preview.count }}</span>
          <button aria-label="下一页" :disabled="page >= preview.count || busy" @click="showPage(page + 1)">
            <PracticeIcon name="next" />
          </button>
          <button :aria-label="zoomed ? '适合窗口' : '放大'" :disabled="!image" :aria-pressed="zoomed" @click="zoom()">
            <PracticeIcon :name="zoomed ? 'zoomOut' : 'zoomIn'" />
          </button>
        </div>
        <button
          class="rp-primary rp-end"
          :class="{ 'is-working': publishing }"
          :disabled="busy || !image || !!conflict"
          :aria-busy="publishing"
          @click="publish()"
        >
          <i v-if="publishing" class="global-spinner" aria-hidden="true"></i
          >{{ publishing ? '正在生成正式试卷…' : '确认布置作业' }}
        </button>
      </template>
    </PracticeDialog>
  </PracticeDialog>
</template>

<script setup lang="ts">
import EmptyState from '../data/EmptyState.vue'
import { computed, nextTick, reactive, ref, onBeforeUnmount, watch } from 'vue'
import PracticeIcon from './PracticeIcon.vue'
import PracticeQuestion from './PracticeQuestion.vue'
import { vGlide } from '@shared/utils/glide'
import { vScrollFade } from '@shared/utils/scrollFade'
import { vImageState } from '@shared/utils/imageState'
import { dayLabel } from '@shared/utils/dateTime'
import PracticeDialog from './PracticeDialog.vue'
import PracticeTrail from './PracticeTrail.vue'
import {
  changed,
  day,
  message,
  outcomes,
  request,
  subjects,
  type Book,
  type Choice,
  type Picture,
  type Context,
  type List,
} from './practice'
const props = defineProps<Context & { book: Book; initial: number }>()
const emit = defineEmits<{ close: []; published: [id: string, cover: string] }>()
const editor = ref<InstanceType<typeof PracticeDialog>>()
const viewer = ref<InstanceType<typeof PracticeDialog>>()
const requestedPage = ref(1)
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
const layout = ref(false)
const adding = ref(false),
  saving = ref(false),
  saved = ref(false),
  error = ref(''),
  /** Which recovery the editor alert offers: none for a local rule, retry/reload for the server. */
  errorKind = ref<'' | 'local' | 'save' | 'load' | 'preview'>(''),
  deadline = ref('')
/** An invalid width or answer space is reported beside its own field, where the user is looking. */
const fieldError = ref<{ key: string; text: string }>()
const busy = computed(() => adding.value || saving.value)
const current = computed(() => lists.value.find((x) => x.subject === subject.value))
const items = computed(() => current.value?.draft.items || [])
const numbers = computed(() => new Map(items.value.filter((x) => x.selected).map((x, i) => [x.id, i + 1])))
const checked = computed(() => numbers.value.size)
const ready = computed(() => !!checked.value && !!current.value?.draft.title.trim())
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
type Live = { id: string; count: number; image: string }
const live = ref<Live>()
/** The last good thumbnail, kept (dimmed) while an edit is saved and the layout regenerated. */
const stale = ref<Live>()
/** pending: saving or waiting out the debounce; loading: the layout is being generated. */
const liveState = ref<'idle' | 'pending' | 'loading' | 'failed'>('idle')
const shown = computed(() => live.value || stale.value)
const updating = computed(() => liveState.value === 'pending' || liveState.value === 'loading')
const pageNote = computed(() =>
  liveState.value === 'failed'
    ? '预览未更新'
    : updating.value
      ? stale.value
        ? '共 ' + stale.value.count + ' 页 · 更新中'
        : '排版中…'
      : live.value
        ? '共 ' + live.value.count + ' 页'
        : '自动排版',
)
let revision = 0,
  refreshTimer: number | undefined
function invalidate(keep = true) {
  revision++
  clearTimeout(refreshTimer)
  if (live.value) stale.value = live.value
  if (!keep) stale.value = undefined
  live.value = undefined
  liveState.value = 'idle'
}
onBeforeUnmount(() => invalidate(false))
function schedulePreview(delay = 850) {
  if (!ready.value || !current.value) {
    stale.value = undefined
    liveState.value = 'idle'
    return
  }
  const version = current.value.version,
    s = subject.value,
    turn = revision
  liveState.value = 'pending'
  refreshTimer = window.setTimeout(async () => {
    if (turn === revision) liveState.value = 'loading'
    try {
      const pdf = await request<{ id: string; count: number }>(props, 'preview', { subject: s, version })
      if (turn !== revision) return
      const first = await request<{ image: string }>(props, 'preview-page', { id: pdf.id, page: 1 })
      if (turn !== revision) return
      live.value = { ...pdf, ...first }
      stale.value = undefined
      liveState.value = 'idle'
    } catch {
      /* The thumbnail and footer show the failure; explicit preview reports the reason. */
      if (turn === revision) liveState.value = 'failed'
    }
  }, delay)
}
function retryLive() {
  if (dirty.value) void save()
  else {
    invalidate()
    schedulePreview(0)
  }
}
/** The row being dragged, and the row it is over, which shows where it would land. */
const dragged = ref(-1),
  over = ref(-1)
const dirty = ref(false)
function switchTo(s: number) {
  invalidate(false)
  saved.value = false
  if (subject.value !== s) deadline.value = ''
  subject.value = s
  error.value = ''
  if (!current.value) lists.value.push({ subject: s, version: 0, draft: { title: '', items: [] } })
  if (current.value?.draft.title && current.value.version) schedulePreview()
  if (current.value && !current.value.draft.title)
    current.value.draft.title = subjects[s] + '错题重练 ' + day(new Date().toISOString())
}
switchTo(props.initial)
// On a phone the subject row scrolls sideways: keep the open subject in sight, first of all when it is the last one.
const subjectRow = ref<HTMLElement>()
watch([subject, subjectRow], () => subjectRow.value?.querySelector('[aria-pressed="true"]')?.scrollIntoView?.({ block: 'nearest', inline: 'nearest' }), { flush: 'post' })
async function save() {
  invalidate()
  fieldError.value = undefined
  dirty.value = true
  if (ready.value) liveState.value = 'pending'
  if (saving.value) return
  const list = current.value
  if (!list) return
  saving.value = true
  saved.value = false
  error.value = ''
  try {
    while (dirty.value) {
      dirty.value = false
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
    editor.value?.top()
    error.value = message(e)
    errorKind.value = 'save'
    dirty.value = true
    if (ready.value) liveState.value = 'failed'
  } finally {
    saving.value = false
  }
}
async function close() {
  if (
    !busy.value &&
    (!dirty.value ||
      (await editor.value?.confirmAction(
        '放弃未保存的更改？',
        '离开后本次未保存的编辑会丢失。',
        '放弃并离开',
      )))
  )
    emit('close')
}
async function refreshList() {
  if (
    dirty.value &&
    !(await editor.value?.confirmAction('重新读取列表？', '本次未保存的编辑将丢失。', '重新读取'))
  )
    return
  adding.value = true
  await reload()
  adding.value = false
}
async function reload() {
  try {
    lists.value = (await request<Book>(props, 'book')).lists
    dirty.value = false
    switchTo(subject.value)
    error.value = ''
  } catch (e) {
    error.value = message(e)
    errorKind.value = 'load'
  }
}
function move(from: number, to: number) {
  if (from < 0 || to < 0 || from >= items.value.length || to >= items.value.length) return
  items.value.splice(to, 0, items.value.splice(from, 1)[0]!)
  dragged.value = over.value = -1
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
async function clear() {
  if (
    await editor.value?.confirmAction(
      '清空' + subjects[subject.value] + '列表？',
      '将移除这个学科的全部待组卷题目，错题本中的记录会保留。',
      '清空列表',
    )
  ) {
    items.value.splice(0)
    void save()
  }
}
function toggle(i: Choice, event: Event) {
  if (!i.selected && checked.value >= 20) {
    ;(event.target as HTMLInputElement).checked = false
    editor.value?.top()
    error.value = '每份试卷最多 20 道题，请先取消勾选其他题目'
    errorKind.value = 'local'
    return
  }
  i.selected = !i.selected
  void save()
}
function widthMm(item: Choice, picture: Picture) {
  return item.pictureWidthsMm?.[picture.key] ?? picture.printWidthMm
}
function widthKey(item: Choice, picture: Picture) {
  return item.id + ':' + picture.key
}
/**
 * Reads a typed millimetre value. The fields are text inputs (numeric keypad via inputmode) so a mouse
 * wheel or trackpad over a focused field cannot change the value behind the user's back and trigger a
 * save and a new layout. An empty or invalid entry is rejected rather than read as 0.
 */
function typedMm(input: HTMLInputElement) {
  const raw = input.value.trim().replace(/[０-９．]/g, (c) => String.fromCharCode(c.charCodeAt(0) - 0xfee0))
  return /^\d+(\.\d+)?$|^\.\d+$/.test(raw) ? Number(raw) : NaN
}
function rejectMm(input: HTMLInputElement, key: string, current: number, rule: string) {
  input.value = String(current)
  fieldError.value = { key, text: rule + '，已恢复为 ' + current + ' mm' }
}
function editWidth(item: Choice, picture: Picture, event: Event) {
  const input = event.target as HTMLInputElement
  const width = typedMm(input),
    current = widthMm(item, picture)
  if (!Number.isFinite(width) || width < 1 || width > 182)
    return rejectMm(input, widthKey(item, picture), current, '请输入 1 至 182 毫米')
  input.value = String(width)
  fieldError.value = undefined
  // The same value written another way (80.0, ０８０) changes nothing, so nothing is saved or regenerated.
  if (width !== current) setWidth(item, picture, width)
}
function editSpace(item: Choice, event: Event) {
  const input = event.target as HTMLInputElement
  const n = typedMm(input),
    current = mm(item)
  if (!Number.isFinite(n)) return rejectMm(input, item.id + ':space', current, '请输入 0 或更大的毫米数')
  input.value = String(n)
  fieldError.value = undefined
  if (n !== current) space(item, n)
}
function setWidth(item: Choice, picture: Picture, width: number | null) {
  const widths = { ...item.pictureWidthsMm }
  if (width === null || width === picture.printWidthMm) delete widths[picture.key]
  else widths[picture.key] = width
  item.pictureWidthsMm = Object.keys(widths).length ? widths : null
  void save()
}
function mm(i: Choice) {
  return i.spaceMm ?? questions.value[i.id]?.answerSpaceMm ?? 0
}
function remove(index: number) {
  items.value.splice(index, 1)
  void save()
}
function previewFailed() {
  pageCache().delete(page.value)
  image.value = ''
  error.value = '试卷预览加载失败'
}
function space(i: Choice, n: number | null) {
  i.spaceMm = n === null ? null : Math.max(0, n || 0)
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
function openRecommendations() {
  recommend.value = true
  restart()
}
function restart() {
  seen.clear()
  suggestions.value = []
  void suggest()
}
async function suggest(index?: number) {
  if (!groups.value.length) {
    notice.value = '请至少选择一种重练状态'
    return
  }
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
    recommend.value = false
    await reload()
    if (error.value) return
    if (current.value && title) current.value.draft.title = title
    await save()
  } catch (e) {
    notice.value = message(e)
  } finally {
    adding.value = false
  }
}
/** Pages already rendered for the open preview, so paging back is instant. */
const pages = { id: '', images: reactive(new Map<number, string>()), loading: new Map<number, Promise<string>>() }
function pageCache() {
  const id = preview.value?.id || ''
  if (pages.id !== id) {
    pages.id = id
    pages.images.clear()
    pages.loading.clear()
  }
  return pages.images
}
/** A page already being fetched ahead is waited for, not asked for twice. */
function loadPage(id: string, n: number) {
  const images = pageCache()
  const known = pages.loading.get(n)
  if (known) return known
  const loading = request<{ image: string }>(props, 'preview-page', { id, page: n })
    .then(({ image }) => {
      if (pages.id === id) images.set(n, image)
      return image
    })
    .finally(() => {
      if (pages.loading.get(n) === loading) pages.loading.delete(n)
    })
  pages.loading.set(n, loading)
  return loading
}
let aheadTimer: number | undefined
/** Once the open page is on screen, the others follow one by one for the page rail and instant paging. */
watch([preview, image], ([paper, shownPage]) => {
  clearTimeout(aheadTimer)
  if (!paper || paper.count < 2 || !shownPage) return
  aheadTimer = window.setTimeout(async () => {
    for (let n = 1; n <= paper.count; n++) {
      if (preview.value?.id !== paper.id) return
      if (pageCache().has(n)) continue
      try {
        await loadPage(paper.id, n)
      } catch {
        return // Opening that page reports the failure and offers a retry.
      }
    }
  }, 150)
})
onBeforeUnmount(() => clearTimeout(aheadTimer))
const thumbOf = (n: number) => pages.images.get(n)

const stage = ref<HTMLElement>(),
  thumbs = ref<HTMLElement>(),
  zoomed = ref(false)
watch(
  requestedPage,
  () => thumbs.value?.querySelector('[aria-current]')?.scrollIntoView?.({ block: 'nearest', inline: 'nearest' }),
  { flush: 'post' },
)
/** Enlarges around the point that was clicked; from the button, at the page's top left corner, where reading starts. */
async function zoom(event?: MouseEvent) {
  if (turning.value) return
  const box = (event?.currentTarget as HTMLElement | undefined)?.getBoundingClientRect()
  const x = box && event ? (event.clientX - box.left) / box.width : 0,
    y = box && event ? (event.clientY - box.top) / box.height : 0
  zoomed.value = !zoomed.value
  await nextTick()
  const view = stage.value
  if (zoomed.value) view?.scrollTo?.(x * view.scrollWidth - view.clientWidth / 2, y * view.scrollHeight - view.clientHeight / 2)
}
function pageByKey(event: KeyboardEvent) {
  const step = { ArrowLeft: -1, PageUp: -1, ArrowRight: 1, PageDown: 1 }[event.key]
  if (!step || busy.value || event.altKey || event.ctrlKey || event.metaKey) return
  if (zoomed.value) return // The keys scroll the enlarged page.
  const next = requestedPage.value + step
  if (next < 1 || next > (preview.value?.count || 0)) return
  event.preventDefault()
  void showPage(next)
}
let touch: { x: number; y: number } | undefined
function swipeStart(event: TouchEvent) {
  const t = event.touches[0]
  // The screen edge belongs to the browser's own back gesture.
  touch = event.touches.length === 1 && t && !zoomed.value && t.clientX > 24 ? { x: t.clientX, y: t.clientY } : undefined
}
function swipeEnd(event: TouchEvent) {
  const t = event.changedTouches[0]
  if (!touch || !t || busy.value) return
  const dx = t.clientX - touch.x,
    dy = t.clientY - touch.y
  touch = undefined
  if (Math.abs(dx) < 48 || Math.abs(dx) < Math.abs(dy) * 1.5) return
  const next = page.value + (dx < 0 ? 1 : -1)
  if (next >= 1 && next <= (preview.value?.count || 0)) void showPage(next)
}
function closePreview() {
  preview.value = null
  zoomed.value = false
}
const after = computed(() => [
  { title: '生成正式 PDF', text: '每页页眉带专属二维码。' },
  { title: '转发到微信或打印', text: props.teacher ? '发给学生、家长，或直接打印。' : '发给家长、打印店，或直接打印。' },
  { title: '纸上作答，拍照提交', text: '照片按二维码自动归页，再开始批改。' },
])
const turning = ref(false)
async function showPage(n: number) {
  requestedPage.value = n
  viewer.value?.top()
  stage.value?.scrollTo?.(0, 0)
  error.value = ''
  const cached = pageCache().get(n)
  if (cached) {
    image.value = cached
    page.value = n
    return
  }
  adding.value = true
  turning.value = true
  try {
    const next = await loadPage(preview.value?.id || '', n)
    image.value = next
    page.value = n
  } catch (e) {
    image.value = ''
    error.value = message(e)
  } finally {
    adding.value = false
    turning.value = false
  }
}
async function previewPaper() {
  if (!current.value || busy.value) return
  error.value = ''
  requestedPage.value = page.value = 1
  if (live.value && !dirty.value) {
    conflict.value = null
    preview.value = { id: live.value.id, count: live.value.count }
    page.value = 1
    image.value = live.value.image
    pageCache().set(1, live.value.image)
    return
  }
  if (!saved.value || dirty.value) await save()
  if (dirty.value) return
  invalidate()
  const turn = revision
  if (ready.value) liveState.value = 'loading'
  adding.value = true
  image.value = ''
  conflict.value = null
  try {
    preview.value = await request(props, 'preview', {
      subject: subject.value,
      version: current.value.version,
    })
    await showPage(1)
    // The explicit preview is also the freshest thumbnail for the editor.
    if (turn === revision && image.value && preview.value) {
      live.value = { ...preview.value, image: image.value }
      stale.value = undefined
      liveState.value = 'idle'
    } else if (turn === revision) liveState.value = 'failed'
  } catch (e) {
    editor.value?.top()
    error.value = message(e)
    errorKind.value = 'preview'
    if (turn === revision && ready.value) liveState.value = 'failed'
  } finally {
    adding.value = false
  }
}
async function removeDuplicates() {
  items.value.forEach((i) => {
    if (conflict.value?.duplicates.includes(i.id)) i.selected = false
  })
  closePreview()
  await save()
  if (checked.value && !dirty.value) await previewPaper()
}
const publishing = ref(false)
async function publish(override?: string) {
  adding.value = publishing.value = true
  error.value = ''
  try {
    const result = await request<{ id: string; duplicates: string[]; challenge: string }>(props, 'publish', {
      subject: subject.value,
      id: preview.value?.id,
      version: current.value?.version,
      override,
      deadline: deadline.value ? new Date(deadline.value + 'T23:59:59.999').toISOString() : null,
    })
    if (result.challenge) {
      viewer.value?.top()
      conflict.value = result
      return
    }
    changed()
    emit('published', result.id, pages.images.get(1) || '')
  } catch (e) {
    error.value = message(e)
  } finally {
    adding.value = publishing.value = false
  }
}
</script>
