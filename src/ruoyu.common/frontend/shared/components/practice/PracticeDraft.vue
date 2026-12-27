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
        {{ subjects[s] }}<i class="rp-dot"> · </i>{{ lists.find((l) => l.subject === s)?.draft.items.length || 0 }}
      </button>
    </div>
    <p v-if="error && !viewing" class="ip-alert" role="alert">
      <span>{{ error }}</span>
      <!-- Offer only the recovery that fits the failure; a local rule needs none. -->
      <button v-if="errorKind === 'save' && dirty" @click="save">重试保存</button>
      <button v-if="errorKind === 'save' || errorKind === 'load'" @click="refreshList">重新读取</button>
    </p>
    <div v-if="current" class="rp-composer" :inert="adding">
      <aside class="ip-panel rp-card rp-stack rp-settings">
        <label class="rp-field"
          >试卷名称
          <input maxlength="100" v-model="current.draft.title" @input="save" placeholder="填写试卷名称" :aria-invalid="!current.draft.title.trim() || undefined" />
          <span v-if="!current.draft.title.trim()" class="rp-field-error" role="alert">填写名称后才能预览和布置</span>
        </label>
        <label v-if="teacher" class="rp-field"
          >截止日期（可选）<input type="date" :min="today" v-model="deadline" />
          <span v-if="deadline && deadline < today" class="rp-field-error" role="alert">这个日期已经过去</span></label
        >
        <p class="ip-facts rp-muted">
          <span>A4 单栏</span><span :class="{ 'rp-warning': liveState === 'failed' }">{{ pageNote }}</span>
        </p>
        <!-- The last good page stays visible, dimmed, while the edited layout is being regenerated. -->
        <div
          v-if="shown || liveState !== 'idle'"
          class="rp-mini"
          :class="{ 'is-updating': updating, 'is-failed': liveState === 'failed', 'is-stacked': (shown?.count || 0) > 1 }"
          :aria-busy="updating"
        >
          <button
            class="rp-plain"
            :disabled="adding || !live"
            :aria-label="live ? '查看试卷预览' : ready ? '试卷预览更新中' : '填写试卷名称后可查看预览'"
            @click="previewPaper()"
          >
            <span
              ><img v-if="shown" v-image-state :src="shown.image" alt="排版缩略图" /><i v-else class="rp-mini-blank"></i
            ></span>
            <em v-if="live" class="rp-mini-open" aria-hidden="true"><PracticeIcon name="zoomIn" /></em>
          </button>
          <p v-if="updating" class="rp-mini-status" role="status">
            <i class="global-spinner" aria-hidden="true"></i><span>{{ updateNote }}</span>
          </p>
          <p v-else-if="liveState === 'failed'" class="rp-mini-status" role="alert">
            <span>{{ failNote }}</span>
            <!-- An unsaved edit has its own 重试保存 above the list. -->
            <button v-if="!dirty" class="rp-soft" @click="retryLive">重试</button>
          </p>
        </div>
        <button v-if="items.length" class="rp-soft rp-adjust" :disabled="adding || !ready" @click="previewPaper(true)">
          <PracticeIcon name="sliders" />调整排版
        </button>
        <p v-if="items.length > 1" class="rp-muted rp-desktop">拖动左侧题目，可以调整顺序。</p>
      </aside>
      <div class="rp-stack rp-questions">
        <div class="rp-row rp-tools">
          <h3 class="rp-grow">
            {{ subjects[subject] }}题目 <span class="rp-muted">共 {{ items.length }} 道</span>
          </h3>
          <template v-if="items.length">
            <button class="rp-flat" :disabled="items.length < 2" @click="shuffle">
              <PracticeIcon name="shuffle" />打乱顺序
            </button>
            <button class="rp-flat rp-quiet" @click="clear"><PracticeIcon name="trash" />清空列表</button>
          </template>
          <button class="rp-soft" @click="openRecommendations" :disabled="busy || dirty">
            <PracticeIcon name="stars" />系统推荐
          </button>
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
          <button
            v-if="item.selected"
            class="rp-plain rp-item-layout"
            :disabled="adding || !ready"
            :aria-label="'调整第 ' + numbers.get(item.id) + ' 题排版，' + layoutSummary(item, questions[item.id])"
            @click="previewPaper(true, item.id)"
          >
            <PracticeIcon name="sliders" /><span class="rp-grow ip-facts"
              ><span v-for="fact in layoutFacts(item, questions[item.id])" :key="fact.text" :class="{ 'is-adjusted': fact.adjusted }">{{ fact.text }}</span></span
            ><b>调整</b>
          </button>
        </article>
        <EmptyState
          v-if="!items.length"
          icon="paper"
          :title="`还没有${subjects[subject]}题目`"
          description="试试系统推荐，或回到错题本手动选题。"
          action-text="返回错题本"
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
                ? items.length ? '请勾选入卷题目' : '请先添加题目'
                : updating
                  ? updateNote
                  : liveState === 'failed'
                    ? dirty ? '修改未保存，请重试保存' : failNote + '，点“预览试卷”可重试'
                    : live
                      ? '共 ' + live.count + ' 页 · 预览已是最新'
                      : '修改后会自动更新预览'
          }}
        </div>
      </div>
      <button
        class="rp-primary"
        :disabled="adding || !ready"
        @click="previewPaper()"
      >
        预览试卷<PracticeIcon name="next" />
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
      v-if="viewing"
      title="试卷预览"
      back="返回选题"
      :locked="publishing"
      @close="closePreview"
      @keydown="onKey"
    >
      <template #actions><PracticeTrail :current="2" /></template>
      <div v-if="conflict" ref="overlap" class="ip-panel rp-card rp-row rp-conflict" role="alert" tabindex="-1">
        <p class="rp-grow">
          <strong>第 {{ duplicateNumbers }} 题已有未完成的重练作业</strong>
          <span class="rp-muted">继续布置会让这些题重复练习。</span>
        </p>
        <div class="rp-row">
          <button :disabled="publishing" @click="publish(conflict.challenge)">继续布置</button>
          <button class="rp-primary" :disabled="publishing" @click="removeDuplicates">从本卷移除并重新预览</button>
        </div>
      </div>
      <!-- The layout controls share the screen with the page they change: docked beside it on a wide screen,
           opened next to or under it on a smaller one. -->
      <div
        class="rp-viewer"
        :class="{ 'is-adjusting': adjusting, 'is-publishing': publishing }"
        :inert="publishing"
      >
        <!-- There from the start and for a single page too, so the paper never jumps sideways. -->
        <nav ref="thumbs" class="rp-thumbs" aria-label="试卷页面">
          <button
            v-for="n in pageCount || 1"
            :key="n"
            class="rp-plain"
            :class="{ 'is-fresh': fresh.includes(n) }"
            :aria-label="'第 ' + n + ' 页' + (fresh.includes(n) ? '，有变化' : '')"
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
          tabindex="0"
          role="region"
          aria-label="试卷页面"
          @touchstart.passive="swipeStart"
          @touchend.passive="swipeEnd"
        >
          <!-- Keep the current page in place while the next one loads, so the sheet does not collapse. -->
          <div class="rp-sheet" :class="{ 'is-updating': turning || updating, 'is-failed': liveState === 'failed' }" :aria-busy="turning || updating">
            <img
              v-if="image"
              v-image-state
              :src="image"
              :alt="'试卷预览第 ' + page + ' 页'"
              @error="previewFailed"
              @click="zoom"
            />
            <i v-else class="rp-mini-blank"></i>
          </div>
        </div>
        <!-- Beside the stage, not in it: an enlarged page scrolls away under these. -->
        <div class="rp-stage-note" role="status">
          <p v-if="turning || updating" class="rp-mini-status">
            <i class="global-spinner" aria-hidden="true"></i
            ><span>{{ turning ? '正在加载第 ' + requestedPage + ' 页…' : updateNote }}</span>
          </p>
          <!-- An edit often shows on another page only: the question moved on, or was never on this one. -->
          <button v-else-if="nextFresh" class="rp-mini-status rp-see" @click="see(nextFresh)">
            <PracticeIcon v-if="nextFresh < requestedPage" name="back" />{{ freshNote }}<PracticeIcon v-if="nextFresh > requestedPage" name="next" />
          </button>
        </div>
        <!-- Over the page rather than above it, so a failure never moves the control being used. -->
        <p v-if="error" class="ip-alert rp-viewer-alert" role="alert">
          <span>{{ error }}</span>
          <button v-if="errorKind === 'save' && dirty" @click="save">重试保存</button>
          <button v-if="errorKind === 'save' || errorKind === 'load'" @click="refreshList">重新读取</button>
          <button v-if="errorKind === 'preview'" @click="retryLive">重试</button>
          <button v-if="errorKind === 'page'" @click="showPage(requestedPage)">重试</button>
          <button v-if="errorKind === 'publish'" @click="publish()">重试</button>
        </p>
        <div class="rp-brief">
          <strong class="rp-brief-title">{{ current?.draft.title }}</strong>
          <p class="ip-facts rp-muted">
            <span>{{ checked }} 道题</span><span v-if="pageCount">{{ pageCount }} 页</span><span>A4 单栏</span
            ><span v-if="deadline">{{ dayLabel(deadline + 'T12:00:00') }}截止</span>
          </p>
        </div>
        <PracticeLayout
          ref="controls"
          v-model:open="opened"
          class="ip-panel rp-side"
          :items="printed"
          :questions="questions"
          @edit="edit"
          @reset="resetLayout"
        >
          <span :class="liveState === 'failed' ? 'rp-warning' : 'rp-muted'" role="status">{{ layoutNote }}</span>
        </PracticeLayout>
      </div>
      <template #footer>
        <div class="rp-row rp-page-controls">
          <!-- Not `disabled` at either end: that would drop the keyboard focus on the last step. -->
          <button aria-label="上一页" :aria-disabled="requestedPage <= 1" @click="turn(-1)">
            <PracticeIcon name="back" />
          </button>
          <span aria-live="polite">{{ requestedPage }} / {{ pageCount || '–' }}</span>
          <button aria-label="下一页" :aria-disabled="requestedPage >= pageCount" @click="turn(1)">
            <PracticeIcon name="next" />
          </button>
          <button :aria-label="zoomed ? '适合窗口' : '放大'" :disabled="!image" :aria-pressed="zoomed" @click="zoom()">
            <PracticeIcon :name="zoomed ? 'zoomOut' : 'zoomIn'" />
          </button>
        </div>
        <p class="rp-muted rp-publish-note" :class="{ 'is-ready': !publishNote }">
          <template v-if="publishNote">{{ publishNote }}</template>
          <template v-else>确认后生成<span class="rp-wide">带二维码的</span>正式 PDF<span class="rp-wide">，可转发微信或打印</span></template>
        </p>
        <button class="rp-soft rp-adjust-toggle" :aria-expanded="adjusting" :disabled="publishing" @click="toggleLayout">
          <PracticeIcon :name="adjusting ? 'check' : 'sliders'" />{{ adjusting ? '完成调整' : '调整排版' }}
        </button>
        <button
          class="rp-primary rp-publish"
          :class="{ 'is-working': publishing }"
          :disabled="(adding && !publishing) || !live || !image || turning || !!conflict"
          :aria-disabled="publishing || undefined"
          :aria-busy="publishing"
          @click="confirmPublish"
        >
          <i v-if="publishing" class="global-spinner" aria-hidden="true"></i
          >{{ publishing ? '正在生成…' : '确认布置作业' }}
        </button>
      </template>
    </PracticeDialog>
  </PracticeDialog>
</template>

<script setup lang="ts">
import EmptyState from '../data/EmptyState.vue'
import { computed, nextTick, reactive, ref, onBeforeUnmount, watch } from 'vue'
import PracticeIcon from './PracticeIcon.vue'
import PracticeLayout from './PracticeLayout.vue'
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
  layoutFacts,
  layoutSummary,
  message,
  outcomes,
  request,
  samePage,
  subjects,
  type Book,
  type Choice,
  type Context,
  type List,
} from './practice'
const props = defineProps<Context & { book: Book; initial: number }>()
const emit = defineEmits<{ close: []; published: [id: string, cover: string] }>()
const editor = ref<InstanceType<typeof PracticeDialog>>()
const viewer = ref<InstanceType<typeof PracticeDialog>>()
const controls = ref<InstanceType<typeof PracticeLayout>>()
/** The dialog in front, where messages and confirmations belong. */
const surface = () => viewer.value || editor.value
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
const adding = ref(false),
  saving = ref(false),
  saved = ref(false),
  error = ref(''),
  /** Which recovery the editor alert offers: none for a local rule, retry/reload for the server. */
  errorKind = ref<'' | 'local' | 'save' | 'load' | 'preview' | 'page' | 'publish'>(''),
  deadline = ref('')
const today = day(new Date().toISOString())
const busy = computed(() => adding.value || saving.value)
const current = computed(() => lists.value.find((x) => x.subject === subject.value))
const items = computed(() => current.value?.draft.items || [])
const numbers = computed(() => new Map(items.value.filter((x) => x.selected).map((x, i) => [x.id, i + 1])))
const checked = computed(() => numbers.value.size)
const ready = computed(() => !!checked.value && !!current.value?.draft.title.trim())
/** The paper as it will be printed: the questions the preview lays out and the layout panel adjusts. */
const printed = computed(() => items.value.filter((x) => x.selected))
/** The preview is open. It follows `live`, so an edit made there redraws the page the reader is on. */
const viewing = ref(false),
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
const pageCount = computed(() => shown.value?.count || 0)
const updating = computed(() => liveState.value === 'pending' || liveState.value === 'loading')
const updateNote = computed(() => (shown.value ? '正在更新预览…' : '正在生成预览…'))
const failNote = computed(() => (dirty.value ? '修改未保存' : shown.value ? '预览更新失败' : '预览生成失败'))
const pageNote = computed(() =>
  liveState.value === 'failed'
    ? dirty.value ? '修改未保存' : stale.value ? '预览未更新' : '预览未生成'
    : updating.value
      ? stale.value
        ? '共 ' + stale.value.count + ' 页 · 更新中'
        : '排版中…'
      : shown.value
        ? '共 ' + shown.value.count + ' 页'
        : '自动排版',
)
/**
 * Pages already rendered for the current paper, so paging back is instant. After an edit the previous
 * paper's pages stand in until the new ones arrive, so neither the rail nor the sheet goes blank.
 */
const pages = { id: '', images: reactive(new Map<number, string>()), old: reactive(new Map<number, string>()), loading: new Map<number, Promise<string>>() }
function renewPages(id: string, count: number, first: string) {
  if (pages.id !== id) {
    pages.old.clear()
    pages.images.forEach((picture, n) => pages.old.set(n, picture))
    pages.images.clear()
    pages.loading.clear()
    pages.id = id
  }
  if (!baseline) baseline = { id, count }
  changedPages.clear()
  store(id, 1, first)
}
function store(id: string, n: number, picture: string) {
  pages.images.set(n, picture)
  if (baseline?.id === id) looked.set(n, picture)
  else void judge(id, n, picture)
}
/**
 * What each page looked like when the reader last saw it: the paper the preview opened with, then every
 * page looked at since. A page that differs has something new on it. The service only returns a page count,
 * so this is also the one way to say where an edited question went.
 */
const looked = new Map<number, string>(),
  changedPages = reactive(new Set<number>())
let baseline: { id: string; count: number } | undefined
const freshNote = computed(() =>
  fresh.value.length > 2 ? fresh.value.length + ' 页有变化，先看第 ' + nextFresh.value + ' 页' : '第 ' + fresh.value.join('、') + ' 页有变化',
)
function startReading() {
  looked.clear()
  changedPages.clear()
  baseline = live.value && { id: live.value.id, count: live.value.count }
  if (live.value) pages.images.forEach((picture, n) => looked.set(n, picture))
}
async function judge(id: string, n: number, picture: string) {
  const before = looked.get(n)
  if (before ? await samePage(before, picture) : n <= baseline!.count) return
  if (pages.id === id && looked.get(n) !== picture) changedPages.add(n)
}
function look(n: number, picture: string) {
  looked.set(n, picture)
  changedPages.delete(n)
}
const fresh = computed(() => (live.value ? [...changedPages].filter((n) => n !== requestedPage.value).sort((a, b) => a - b) : []))
/** The page to look at next: the first changed one further on, where an edit pushes a question, else the first. */
const nextFresh = computed(() => fresh.value.find((n) => n > requestedPage.value) ?? fresh.value[0])
function forgetPages() {
  pages.id = ''
  pages.images.clear()
  pages.old.clear()
  pages.loading.clear()
}
/** An edit can push a question off the page in view, so a changed page count is said beside the controls. */
const formerCount = ref(0)
/** Whether anything was changed since the preview was opened; before that there is no update to report. */
const edited = ref(false)
const layoutNote = computed(() =>
  saving.value
    ? '保存中…'
    : liveState.value === 'failed'
      ? dirty.value ? '保存失败' : shown.value ? '更新失败' : '生成失败'
    : updating.value
      ? shown.value ? '更新中…' : '生成中…'
      : !edited.value || !live.value
        ? ''
        : formerCount.value && formerCount.value !== live.value.count
          ? '已更新 · ' + formerCount.value + ' 页变 ' + live.value.count + ' 页'
          : '已更新 · 共 ' + live.value.count + ' 页',
)
/** Why 确认布置作业 has to wait; empty when it is ready, and the line says what it will do. */
const publishNote = computed(() =>
  publishing.value
    ? '正在生成正式试卷，请稍候'
    : conflict.value
      ? '请先处理上方的重复题目'
      : updating.value
        ? '预览更新完成后即可布置'
        : liveState.value === 'failed'
          ? '预览更新成功后才能布置'
          : '',
)
let revision = 0,
  refreshTimer: number | undefined
function invalidate(keep = true) {
  revision++
  clearTimeout(refreshTimer)
  if (live.value) stale.value = live.value
  if (!keep) {
    stale.value = undefined
    forgetPages()
  }
  // An edited paper is a new question to the server: an earlier overlap warning no longer describes it.
  conflict.value = null
  live.value = undefined
  liveState.value = 'idle'
}
onBeforeUnmount(() => invalidate(false))
function schedulePreview(delay = 850) {
  if (!ready.value || !current.value) {
    // Only the name is missing: the pages themselves are still right.
    if (!checked.value) stale.value = undefined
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
      renewPages(pdf.id, pdf.count, first.image)
      formerCount.value = stale.value?.count || 0
      live.value = { ...pdf, ...first }
      stale.value = undefined
      liveState.value = 'idle'
      if (errorKind.value === 'preview') error.value = ''
      if (viewing.value) void showPage(Math.min(requestedPage.value, pdf.count))
    } catch (e) {
      if (turn !== revision) return
      liveState.value = 'failed'
      // The composer shows the failure on the thumbnail and in the footer; the open preview says why.
      if (viewing.value) fail(e, 'preview')
    }
  }, delay)
}
function fail(e: unknown, kind: typeof errorKind.value) {
  error.value = message(e)
  errorKind.value = kind // The alert sticks to the top edge, so the reader keeps their place in the list.
}
function retryLive() {
  error.value = ''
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
    fail(e, 'save')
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
    !(await surface()?.confirmAction('重新读取列表？', '本次未保存的编辑将丢失。', '重新读取'))
  )
    return
  adding.value = true
  await reload()
  adding.value = false
  if (viewing.value && !ready.value) closePreview()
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
    error.value = '每份试卷最多 20 道题，请先取消勾选其他题目'
    errorKind.value = 'local'
    return
  }
  i.selected = !i.selected
  void save()
}
function edit(item: Choice, change: Partial<Choice>) {
  if (publishing.value) return
  edited.value = true
  Object.assign(item, change)
  void save()
}
async function resetLayout() {
  if (!(await surface()?.confirmAction('全部恢复默认？', '每道题的留白、图片宽度和分页都会回到默认设置。', '全部恢复', true))) return
  edited.value = true
  printed.value.forEach((item) => Object.assign(item, { spaceMm: null, pictureWidthsMm: null, breakBefore: false }))
  void save()
}
function remove(index: number) {
  items.value.splice(index, 1)
  void save()
}
function previewFailed() {
  pages.images.delete(page.value)
  image.value = ''
  fail(new Error('试卷预览加载失败'), 'page')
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
/** A page already being fetched ahead is waited for, not asked for twice. */
function loadPage(id: string, n: number) {
  const known = pages.loading.get(n)
  if (known) return known
  const loading = request<{ image: string }>(props, 'preview-page', { id, page: n })
    .then(({ image }) => {
      if (pages.id === id) store(id, n, image)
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
watch([live, viewing, image], ([paper, open, shownPage]) => {
  clearTimeout(aheadTimer)
  if (!paper || !open || paper.count < 2 || !shownPage) return
  aheadTimer = window.setTimeout(async () => {
    for (let n = 1; n <= paper.count; n++) {
      if (!viewing.value || live.value?.id !== paper.id) return
      if (pages.images.has(n)) continue
      try {
        await loadPage(paper.id, n)
      } catch {
        return // Opening that page reports the failure and offers a retry.
      }
    }
  }, 150)
})
onBeforeUnmount(() => clearTimeout(aheadTimer))
const thumbOf = (n: number) => pages.images.get(n) || pages.old.get(n)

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
  if (zoomed.value) view?.focus?.({ preventScroll: true }) // The arrow keys scroll it from here.
  if (zoomed.value) view?.scrollTo?.(x * view.scrollWidth - view.clientWidth / 2, y * view.scrollHeight - view.clientHeight / 2)
}
function turn(step: number) {
  const next = requestedPage.value + step
  if (next < 1 || next > pageCount.value) return false
  void showPage(next)
  return true
}
/** The offer goes with the last changed page; the keyboard stays on the paper. */
async function see(n: number) {
  await showPage(n)
  await nextTick()
  if (!nextFresh.value) stage.value?.focus?.({ preventScroll: true })
}
/** Escape undoes one thing at a time: the enlargement, then the opened controls, and only then the preview. */
function stepBack() {
  if (zoomed.value) zoomed.value = false
  else if (adjusting.value && window.matchMedia?.('(max-width: 959px)').matches) toggleLayout()
  else return false
  return true
}
function onKey(event: KeyboardEvent) {
  if (event.defaultPrevented || event.altKey || event.ctrlKey || event.metaKey) return
  if (event.key === 'Escape') {
    if (stepBack()) event.preventDefault()
    return
  }
  const step = { ArrowLeft: -1, PageUp: -1, ArrowRight: 1, PageDown: 1 }[event.key]
  const target = event.target as HTMLElement
  if (!step || target.closest?.('input')) return
  if (event.key.startsWith('Page') && target.closest?.('.rp-side')) return // They scroll the question list.
  if (zoomed.value) return // The keys scroll the enlarged page.
  if (turn(step)) event.preventDefault()
}
let touch: { x: number; y: number } | undefined
function swipeStart(event: TouchEvent) {
  const t = event.touches[0]
  // The screen edge belongs to the browser's own back gesture.
  touch = event.touches.length === 1 && t && !zoomed.value && t.clientX > 24 ? { x: t.clientX, y: t.clientY } : undefined
}
function swipeEnd(event: TouchEvent) {
  const t = event.changedTouches[0]
  if (!touch || !t) return
  const dx = t.clientX - touch.x,
    dy = t.clientY - touch.y
  touch = undefined
  if (Math.abs(dx) < 48 || Math.abs(dx) < Math.abs(dy) * 1.5) return
  turn(dx < 0 ? 1 : -1)
}
/** The questions whose controls are open, and whether the panel is up on a screen too narrow to dock it. */
const opened = ref<string[]>([]),
  adjusting = ref(false)
function toggleLayout() {
  dropPublishError()
  adjusting.value = !adjusting.value
  zoomed.value = false
  settledAt = Date.now()
}
/**
 * 确认布置作业 appears where 预览试卷 or 完成调整 was just pressed. The second half of a double click there
 * must not assign a paper nobody has looked at.
 */
let settledAt = 0
/** A failed 确认布置作业 is over once the reader moves on; it must not keep covering the paper. */
function dropPublishError() {
  if (errorKind.value === 'publish') error.value = ''
}
/** A message or a button that goes away takes the keyboard focus with it; pass it on to what matters next. */
const overlap = ref<HTMLElement>()
watch([error, conflict], () => {
  if (conflict.value) overlap.value?.focus?.()
  else if (viewing.value && typeof document !== 'undefined' && document.activeElement === document.body) stage.value?.focus({ preventScroll: true })
}, { flush: 'post' })
function confirmPublish(event?: MouseEvent) {
  if (publishing.value || (event?.detail || 0) > 1 || Date.now() - settledAt < 600) return
  void publish()
}
function closePreview(dismissed = false) {
  if (publishing.value || (dismissed && stepBack())) return
  viewing.value = zoomed.value = adjusting.value = false
  conflict.value = null
  // A failed save concerns the list behind as well; the other messages end with the preview.
  if (errorKind.value !== 'save' && errorKind.value !== 'load') error.value = ''
}
const turning = ref(false)
async function showPage(n: number) {
  if (n !== requestedPage.value) stage.value?.scrollTo?.(0, 0)
  if (n !== requestedPage.value) dropPublishError()
  requestedPage.value = n
  turning.value = false
  if (errorKind.value === 'page') error.value = ''
  const paper = live.value
  // While the paper is being laid out again its last pages can still be read; the new one opens on this page.
  const known = paper ? pages.images.get(n) : thumbOf(n)
  if (known) {
    image.value = known
    page.value = n
    if (paper) look(n, known)
  }
  if (known || !paper) return
  turning.value = true
  const isCurrent = () => requestedPage.value === n && live.value?.id === paper.id
  try {
    const next = await loadPage(paper.id, n)
    if (!isCurrent()) return
    image.value = next
    page.value = n
    look(n, next)
  } catch (e) {
    if (!isCurrent()) return
    image.value = ''
    fail(e, 'page')
  } finally {
    if (requestedPage.value === n) turning.value = false
  }
}
/** Opens the preview at once, on the last good page if the new layout is still on its way. */
function previewPaper(adjust = false, question = '') {
  if (!current.value || adding.value || !ready.value) return
  error.value = ''
  conflict.value = null
  viewing.value = true
  settledAt = Date.now()
  startReading()
  edited.value = false
  adjusting.value = adjust
  opened.value = question ? [question] : opened.value.filter((id) => numbers.value.has(id))
  if (!opened.value.length) opened.value = [printed.value[0]!.id]
  image.value = ''
  void showPage(1)
  if (adjust) void showControls()
  if (live.value || saving.value || liveState.value === 'loading') return
  // Nothing was asked for yet: the list still carries its suggested name, which the paper needs saved.
  if (liveState.value === 'idle') void save()
  else retryLive()
}
/** Whoever asked for one question's controls starts on them, not back at the top of the dialog. */
async function showControls() {
  await nextTick()
  await nextTick() // The dialog takes the focus as it opens.
  controls.value?.focus()
}
function removeDuplicates() {
  const duplicates = conflict.value?.duplicates || []
  items.value.forEach((i) => {
    if (duplicates.includes(i.id)) i.selected = false
  })
  if (!checked.value) closePreview()
  void save()
}
const publishing = ref(false)
async function publish(override?: string) {
  if (!live.value) return
  adding.value = publishing.value = true
  error.value = ''
  try {
    const result = await request<{ id: string; duplicates: string[]; challenge: string }>(props, 'publish', {
      subject: subject.value,
      id: live.value.id,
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
    fail(e, 'publish')
  } finally {
    adding.value = publishing.value = false
  }
}
</script>
