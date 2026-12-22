<template>
  <section :data-defer-update="adding || generating || draft || theme || candidates.length || removing ? '' : undefined">
    <div class="cx-page-head">
      <div>
        <p class="cx-eyebrow">LOGIN QUOTES</p>
        <h1>登录页激励语</h1>
        <p>{{ readers }}登录页每次打开时，从已启用的激励语里随机显示一句。</p>
      </div>
    </div>

    <div class="quotes">
      <div class="cx-card studio">
        <LoginPreview v-model:device="device" :title="pool || loadError ? landingTitleLines(staged.text) : ''" :landing="landing" :readers="readers">
          <p v-if="pool" class="stage-note">
            <span class="cx-status" :class="staged.tone">{{ staged.label }}</span>
            <button v-if="enabled.length > 1" type="button" class="cx-link" title="像访客打开登录页那样，随机显示一句" @click="shuffle">
              <svg width="14" height="14" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true"><path d="M20 11a8 8 0 0 0-14.5-3.5L4 9M4 4v5h5M4 13a8 8 0 0 0 14.5 3.5L20 15m0 5v-5h-5"/></svg>随机一句
            </button>
          </p>
        </LoginPreview>
        <QuoteComposer
          v-model:mode="mode"
          v-model:draft="draft"
          v-model:theme="theme"
          v-model:count="count"
          class="composer"
          :pooled="pooled"
          :max-length="pool?.maxLength || 40"
          :ai-configured="pool?.aiConfigured"
          :busy="adding || !pool"
          :generating="generating"
          :error="composerError"
          @add="addDraft"
          @generate="generate"
          @preview="stage = $event ? { kind: 'draft', text: $event } : null"
        />
      </div>

      <div class="lists">
        <section v-if="generating || candidates.length" ref="tray" class="cx-card tray" aria-label="AI 候选">
          <header class="tray-head">
            <h2>AI 候选<span v-if="candidates.length" class="cx-num">{{ candidates.length }}</span></h2>
            <p v-if="generating" role="status">正在写新的一批，通常不到半分钟</p>
            <p v-else>勾选满意的加入列表，其余不会保存</p>
          </header>
          <ul v-if="candidates.length" class="lines">
            <li v-for="text in candidates" :key="text" class="line" :class="{ 'is-staged': wide && isStaged('candidate', text) }" @mouseenter="wide && stageCandidate(text)">
              <label class="pick">
                <input v-model="ticked" type="checkbox" :value="text" :disabled="adding" @focus="wide && stageCandidate(text)">
                <span class="line-text">{{ text }}</span>
              </label>
              <button v-if="!wide" type="button" class="cx-icon-btn" :aria-label="`预览“${text}”`" @click="openPreview({ kind: 'candidate', text })">
                <svg width="17" height="17" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.8" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true"><path d="M2.5 12S6 5.5 12 5.5 21.5 12 21.5 12 18 18.5 12 18.5 2.5 12 2.5 12Z"/><circle cx="12" cy="12" r="2.8"/></svg>
              </button>
            </li>
          </ul>
          <div v-if="generating" class="ghosts" aria-hidden="true"><span v-for="n in 4" :key="n"></span></div>
          <p v-if="trayError" class="cx-alert tray-error" role="alert">{{ trayError }}</p>
          <footer v-if="candidates.length" class="tray-foot">
            <button type="button" class="cx-btn cx-btn-ghost" :disabled="adding || generating" @click="dropCandidates">放弃</button>
            <span class="spacer"></span>
            <button type="button" class="cx-btn cx-btn-ghost" :disabled="adding" @click="ticked = ticked.length === candidates.length ? [] : [...candidates]">
              {{ ticked.length === candidates.length ? '全不选' : '全选' }}
            </button>
            <button type="button" class="cx-btn cx-btn-primary" :disabled="adding || generating || !ticked.length" @click="addTicked">
              {{ ticked.length ? `加入 ${ticked.length} 句` : '加入' }}
            </button>
          </footer>
        </section>

        <div class="cx-card">
          <div v-if="pool?.items.length" class="cx-toolbar pool-bar">
            <input ref="searchField" v-model="keyword" class="cx-input cx-search" type="search" placeholder="搜索激励语" aria-label="搜索激励语" aria-keyshortcuts="/" @keydown.esc="keyword = ''">
            <div class="cx-chips" role="group" aria-label="按状态筛选">
              <button v-for="f in filters" :key="f.id" type="button" class="cx-chip" :aria-pressed="filter === f.id" @click="filter = f.id">
                {{ f.label }}<span class="cx-num">{{ f.count }}</span>
              </button>
            </div>
          </div>

          <div v-if="pool && loadError" class="cx-alert list-alert" role="alert">
            <span>{{ loadError }}</span>
            <button type="button" class="cx-link" :disabled="loading" @click="load">重试</button>
          </div>
          <p v-if="listError" class="cx-alert list-alert" role="alert">{{ listError }}</p>
          <p v-if="pool?.items.length && !enabled.length" class="cx-alert cx-alert-warn list-alert" role="status">没有启用的激励语，登录页现在显示默认的那句。</p>

          <div v-if="!pool && loadError" class="cx-state" role="alert">
            <strong>没有加载到激励语</strong>
            <span>{{ loadError }}</span>
            <button type="button" class="cx-btn" :disabled="loading" @click="load">重试</button>
          </div>
          <div v-else-if="!pool" class="ghosts" aria-busy="true" aria-label="正在加载"><span v-for="n in 7" :key="n"></span></div>
          <div v-else-if="!pool.items.length" class="cx-state">
            <strong>还没有激励语</strong>
            <span>登录页现在显示默认的那句。写一句加进来，它就会开始轮换。</span>
          </div>
          <div v-else-if="!shown.length" class="cx-state">
            <strong>没有符合条件的激励语</strong>
            <button type="button" class="cx-btn" @click="clearFilters">查看全部</button>
          </div>
          <ul v-else ref="poolList" class="lines">
            <li v-for="item in shown" :key="item.id" class="line" :class="{ 'is-staged': wide && isStaged('pool', item.id), 'is-off': !item.enabled, 'is-fresh': fresh.has(item.text) }">
              <button
                type="button"
                class="line-main"
                :data-line="item.id"
                :aria-current="wide && isStaged('pool', item.id) ? 'true' : undefined"
                title="在登录页上预览"
                @click="wide ? (stage = { kind: 'pool', id: item.id }) : openPreview({ kind: 'pool', id: item.id })"
                @keydown.up.prevent="focusLine(item.id, -1)"
                @keydown.down.prevent="focusLine(item.id, 1)"
              >
                <span class="line-text">{{ item.text }}</span>
                <small>{{ item.source === 'ai' ? 'AI 生成' : '手动添加' }}<template v-if="addedOn(item)"> · {{ addedOn(item) }}</template></small>
              </button>
              <button
                type="button"
                role="switch"
                class="cx-switch"
                :aria-checked="item.enabled"
                :aria-label="`启用“${item.text}”`"
                :aria-busy="pending.has(item.id) || undefined"
                :title="item.enabled ? '已启用，点击停用' : '已停用，点击启用'"
                @click="setEnabled(item, !item.enabled)"
              ></button>
              <button type="button" class="cx-icon-btn is-danger" :aria-label="`删除“${item.text}”`" title="删除" @click="askRemove(item)">
                <svg width="16" height="16" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.8" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true"><path d="M4 7h16M9.5 7V4.5h5V7M6.5 7l.8 12.5h9.4L17.5 7M10 11v5M14 11v5"/></svg>
              </button>
            </li>
          </ul>
        </div>
      </div>
    </div>

    <ConsoleDialog :open="previewing" title="登录页预览" width="640px" flush close-on-overlay @close="previewing = false">
      <LoginPreview v-model:device="device" :title="landingTitleLines(staged.text)" :landing="landing" :readers="readers">
        <span class="cx-status" :class="staged.tone">{{ staged.label }}</span>
      </LoginPreview>
      <template #footer>
        <button type="button" class="cx-btn" :disabled="!neighbour(-1)" @click="stage = neighbour(-1)">上一句</button>
        <button type="button" class="cx-btn" :disabled="!neighbour(1)" @click="stage = neighbour(1)">下一句</button>
      </template>
    </ConsoleDialog>

    <ConsoleDialog :open="removing !== null" title="删除激励语" width="440px" :locked="deleting" @close="removing = null">
      <template v-if="removing">
        <blockquote class="removing-text">{{ removing.text }}</blockquote>
        <p>删除后不能恢复。{{ removing.enabled ? '如果只是暂时不用，可以改为停用。' : '' }}</p>
        <p v-if="removeError" class="cx-alert remove-error" role="alert">{{ removeError }}</p>
      </template>
      <template #footer>
        <button type="button" class="cx-btn" :disabled="deleting" @click="removing = null">取消</button>
        <button v-if="removing?.enabled" type="button" class="cx-btn" :disabled="deleting" @click="disableInstead">改为停用</button>
        <button type="button" class="cx-btn cx-btn-danger" :disabled="deleting" @click="remove">删除</button>
      </template>
    </ConsoleDialog>

    <ConsoleToast v-model="notice" />
  </section>
</template>

<script setup lang="ts">
import { computed, nextTick, onBeforeUnmount, onMounted, reactive, ref, watch } from 'vue'
import ConsoleDialog from '../layout/ConsoleDialog.vue'
import ConsoleToast from './ConsoleToast.vue'
import LoginPreview from './LoginPreview.vue'
import QuoteComposer from './QuoteComposer.vue'
import { useMediaQuery } from '@shared/composables/useMediaQuery'
import { ConsoleApiError, consoleErrorMessage, type ConsoleApi } from '@shared/utils/consoleApi'
import { relativeDay } from '@shared/utils/consoleLists'
import { landingTitleLines } from '@shared/utils/loginQuote'
import {
  filterPool, mergeCandidates, remainingDraft,
  type DraftLine, type LandingCopy, type LoginQuote, type PoolFilter,
} from '@shared/utils/loginQuotePool'

interface Pool { items: LoginQuote[], aiConfigured: boolean, maxLength: number }
/** What the preview shows. Without one it shows the first enabled line, as a visitor might see. */
type Stage = { kind: 'draft' | 'candidate', text: string } | { kind: 'pool', id: string }

const props = withDefaults(defineProps<{
  api: ConsoleApi
  /** The words around the quote on this Portal's sign-in page, and its default line. */
  landing: LandingCopy
  /** Whose sign-in page the pool serves, for example 学生. */
  readers?: string
}>(), { readers: '学生' })

const URL = '/api/console/login-quotes'

const pool = ref<Pool | null>(null)
const loading = ref(false)
const loadError = ref('')
const listError = ref('')
const composerError = ref('')
const trayError = ref('')
const removeError = ref('')
const notice = ref('')

const mode = ref<'write' | 'ai'>('write')
const draft = ref('')
const theme = ref('')
const count = ref(10)
const adding = ref(false)
const generating = ref(false)
const candidates = ref<string[]>([])
const ticked = ref<string[]>([])

const keyword = ref('')
const filter = ref<PoolFilter>('all')
const pending = reactive(new Map<string, boolean>())
const fresh = ref<ReadonlySet<string>>(new Set())
const removing = ref<LoginQuote | null>(null)
const deleting = ref(false)

// Beside the list the preview is always in view; below that width a line opens it in a dialog.
const wide = useMediaQuery('(min-width: 1160px)')
const device = ref<'desktop' | 'phone'>('desktop')
const stage = ref<Stage | null>(null)
const previewing = ref(false)

const searchField = ref<HTMLInputElement | null>(null)
const poolList = ref<HTMLElement | null>(null)
const tray = ref<HTMLElement | null>(null)

const items = computed(() => pool.value?.items ?? [])
const enabled = computed(() => items.value.filter(item => item.enabled))
const pooled = computed(() => new Set(items.value.map(item => item.text)))
const shown = computed(() => filterPool(items.value, filter.value, keyword.value))
const filters = computed(() => [
  { id: 'all' as const, label: '全部', count: items.value.length },
  { id: 'on' as const, label: '已启用', count: enabled.value.length },
  { id: 'off' as const, label: '已停用', count: items.value.length - enabled.value.length },
])

const stagedItem = computed(() => {
  const current = stage.value
  if (current && current.kind !== 'pool') return null
  return items.value.find(item => item.id === current?.id) ?? enabled.value[0] ?? null
})
const staged = computed(() => {
  if (stage.value && stage.value.kind !== 'pool') {
    return { text: stage.value.text, label: stage.value.kind === 'draft' ? '草稿，还没加入' : '候选，还没加入', tone: 'cx-status--warn' }
  }
  const item = stagedItem.value
  if (!item) return { text: props.landing.title, label: '默认的那句', tone: 'cx-status--muted' }
  return item.enabled
    ? { text: item.text, label: enabled.value.length > 1 ? `轮换中，${enabled.value.length} 句之一` : '每次都显示这句', tone: 'cx-status--ok' }
    : { text: item.text, label: '已停用，不会显示', tone: 'cx-status--muted' }
})

function isStaged(kind: Stage['kind'], key: string): boolean {
  if (kind === 'pool') return stagedItem.value?.id === key
  return stage.value !== null && stage.value.kind === kind && 'text' in stage.value && stage.value.text === key
}

function addedOn(item: LoginQuote): string {
  const time = Date.parse(item.createdAt ?? '')
  return Number.isNaN(time) ? '' : relativeDay(time / 1000)
}

// ---------- Loading ----------

let sequence = 0
let switched = 0

/** Reads the pool. Switches still being saved keep the position the administrator gave them. */
async function load() {
  const current = ++sequence
  loading.value = true
  try {
    let next: Pool
    let before: number
    // A switch saved while the list was on its way may be missing from the answer, so it is read again.
    do {
      before = switched
      next = await props.api.get<Pool>(URL)
      if (current !== sequence) return
    } while (before !== switched)
    for (const item of next.items) item.enabled = pending.get(item.id) ?? item.enabled
    pool.value = next
    loadError.value = ''
  } catch (e) {
    if (current === sequence) loadError.value = consoleErrorMessage(e)
  } finally {
    if (current === sequence) loading.value = false
  }
}

// ---------- Adding ----------

let freshTimer: ReturnType<typeof setTimeout> | undefined

/** Sends lines to the pool, shows them at the top of the list and answers what to tell the administrator. */
async function add(texts: string[], source: 'ai' | 'manual'): Promise<string> {
  adding.value = true
  listError.value = ''
  try {
    const result = await props.api.post<{ added: unknown[], skipped: number }>(URL, { texts, source })
    clearFilters()
    await load()
    fresh.value = new Set(texts)
    clearTimeout(freshTimer)
    freshTimer = setTimeout(() => { fresh.value = new Set() }, 2600)
    return result.skipped ? `已加入 ${result.added.length} 句，${result.skipped} 句已在列表里` : `已加入 ${result.added.length} 句`
  } finally {
    adding.value = false
  }
}

function stageText(text: string) {
  const item = items.value.find(i => i.text === text)
  stage.value = item ? { kind: 'pool', id: item.id } : null
}

async function addDraft(lines: DraftLine[]) {
  const texts = lines.filter(line => !line.issue).map(line => line.text)
  const sent = draft.value
  const rest = remainingDraft(lines)
  composerError.value = ''
  try {
    const message = await add(texts, 'manual')
    // Words typed while the request ran stay; added rows among them then show as already in the list.
    if (draft.value === sent) draft.value = rest
    notice.value = rest ? `${message}，还有几行需要修改` : message
    stageText(texts[0])
  } catch (e) {
    composerError.value = consoleErrorMessage(e)
  }
}

// An error belongs to the form that caused it.
watch(mode, () => { composerError.value = '' })

async function generate() {
  if (generating.value) return
  generating.value = true
  composerError.value = ''
  trayError.value = ''
  if (!wide.value) void nextTick(() => tray.value?.scrollIntoView({ block: 'nearest', behavior: 'smooth' }))
  try {
    const result = await props.api.post<{ candidates: string[] }>(`${URL}/generate`, { count: count.value, theme: theme.value.trim() || null })
    if (result.candidates.length) candidates.value = mergeCandidates(ticked.value, result.candidates)
    else composerError.value = '这次没有写出新的句子，换个主题再试试'
  } catch (e) {
    composerError.value = consoleErrorMessage(e)
  } finally {
    generating.value = false
  }
}

async function addTicked() {
  // The ticks are frozen while the request runs; the copy decides what leaves the candidate list.
  const chosen = candidates.value.filter(text => ticked.value.includes(text))
  trayError.value = ''
  try {
    notice.value = await add(chosen, 'ai')
    candidates.value = candidates.value.filter(text => !chosen.includes(text))
    ticked.value = []
    stageText(chosen[0])
  } catch (e) {
    trayError.value = consoleErrorMessage(e)
  }
}

function dropCandidates() {
  candidates.value = []
  ticked.value = []
  trayError.value = ''
  if (stage.value?.kind === 'candidate') stage.value = null
}

// ---------- Switching and deleting ----------

/** Moves the switch at once and puts it back when saving fails. */
async function setEnabled(item: LoginQuote, value: boolean) {
  if (pending.has(item.id)) return
  const show = (state: boolean) => {
    const target = items.value.find(i => i.id === item.id)
    if (target) target.enabled = state
  }
  pending.set(item.id, value)
  listError.value = ''
  show(value)
  try {
    await props.api.put(`${URL}/${item.id}`, { enabled: value })
    pending.delete(item.id)
    switched++
  } catch (e) {
    pending.delete(item.id)
    show(!value)
    listError.value = consoleErrorMessage(e)
    if (isGone(e)) void load()
  }
}

/** Another administrator deleted the line first. */
const isGone = (e: unknown) => e instanceof ConsoleApiError && e.status === 404

function askRemove(item: LoginQuote) {
  removeError.value = ''
  listError.value = ''
  removing.value = item
}

function disableInstead() {
  const item = removing.value
  removing.value = null
  if (item) void setEnabled(item, false)
}

async function remove() {
  const item = removing.value
  if (!item) return
  deleting.value = true
  removeError.value = ''
  try {
    await props.api.del(`${URL}/${item.id}`)
  } catch (e) {
    if (!isGone(e)) {
      removeError.value = consoleErrorMessage(e)
      deleting.value = false
      return
    }
  }
  const index = shown.value.findIndex(i => i.id === item.id)
  if (pool.value) pool.value.items = pool.value.items.filter(i => i.id !== item.id)
  deleting.value = false
  removing.value = null
  notice.value = '已删除'
  // The button that opened the dialog is gone, so focus goes to the line that took its place.
  const next = shown.value[Math.min(index, shown.value.length - 1)]
  if (stage.value?.kind === 'pool' && stage.value.id === item.id) stage.value = next ? { kind: 'pool', id: next.id } : null
  await nextTick()
  if (next) lineButton(next.id)?.focus()
  void load()
}

// ---------- Finding and previewing ----------

function clearFilters() {
  keyword.value = ''
  filter.value = 'all'
}

const lineButton = (id: string) => poolList.value?.querySelector<HTMLElement>(`[data-line="${id}"]`)

/** ↑ and ↓ walk the list; beside it, the preview follows. */
function focusLine(id: string, offset: number) {
  const next = shown.value[shown.value.findIndex(item => item.id === id) + offset]
  if (!next) return
  if (wide.value) stage.value = { kind: 'pool', id: next.id }
  lineButton(next.id)?.focus()
}

function stageCandidate(text: string) {
  stage.value = { kind: 'candidate', text }
}

/** One draw, as opening the sign-in page makes, but never the line already shown. */
function shuffle() {
  const others = enabled.value.filter(item => stage.value?.kind === 'draft' || item.id !== stagedItem.value?.id)
  const pick = others[Math.floor(Math.random() * others.length)]
  if (pick) stage.value = { kind: 'pool', id: pick.id }
}

function openPreview(target: Stage) {
  stage.value = target
  previewing.value = true
}

/** The line before or after the previewed one in its own list. */
function neighbour(offset: number): Stage | null {
  if (stage.value?.kind === 'candidate') {
    const text = candidates.value[candidates.value.indexOf(stage.value.text) + offset]
    return text ? { kind: 'candidate', text } : null
  }
  const index = shown.value.findIndex(item => item.id === stagedItem.value?.id)
  const item = index < 0 ? undefined : shown.value[index + offset]
  return item ? { kind: 'pool', id: item.id } : null
}

function onKeydown(event: KeyboardEvent) {
  if (event.key !== '/' || event.metaKey || event.ctrlKey || event.altKey || removing.value || previewing.value) return
  if (event.target instanceof HTMLElement && event.target.closest('input, textarea, select, [contenteditable]')) return
  if (!searchField.value) return
  event.preventDefault()
  searchField.value.focus()
}

onMounted(() => {
  window.addEventListener('keydown', onKeydown)
  void load()
})
onBeforeUnmount(() => {
  window.removeEventListener('keydown', onKeydown)
  clearTimeout(freshTimer)
})
</script>

<style scoped>
.quotes,
.lists {
  display: grid;
  gap: 16px;
  align-content: start;
  min-width: 0;
}

.lists .cx-card + .cx-card {
  margin-top: 0;
}

/* ---------- Preview and composer ---------- */

.stage-note {
  display: flex;
  flex-wrap: wrap;
  align-items: center;
  gap: 4px 6px;
}

.studio .composer {
  border-top: 1px solid var(--color-border-subtle);
}

/* ---------- Lines ---------- */

.lines {
  margin: 0;
  padding: 0;
  list-style: none;
}

.line {
  position: relative;
  display: flex;
  align-items: center;
  gap: 8px;
  padding-right: 12px;
  border-bottom: 1px solid var(--color-border-subtle);
  transition: background 0.15s ease;
}

.line:last-child { border-bottom: 0; }
.line:hover { background: color-mix(in srgb, var(--color-brand) 4%, transparent); }
.line.is-staged { background: color-mix(in srgb, var(--color-brand) 9%, transparent); }

.line-main {
  flex: 1;
  min-width: 0;
  padding: 13px 8px 13px 18px;
  border: 0;
  background: transparent;
  color: inherit;
  font: inherit;
  text-align: left;
  cursor: pointer;
}

.line-main:focus-visible {
  border-radius: 8px;
  outline: 2px solid var(--color-brand);
  outline-offset: -3px;
}

.line-text {
  display: block;
  font-family: var(--font-display);
  font-size: 16px;
  line-height: 1.6;
  letter-spacing: 0.02em;
  overflow-wrap: anywhere;
  text-wrap: pretty;
}

.line-main small {
  display: block;
  margin-top: 2px;
  color: var(--color-text-tertiary);
  font-size: 12px;
}

.is-off .line-text { color: var(--color-text-tertiary); }

.is-fresh { animation: line-fresh 2.4s ease-out; }

@keyframes line-fresh {
  from, 35% { background: color-mix(in srgb, var(--color-accent-green) 18%, transparent); }
}

.pool-bar .cx-search { flex: 1 1 180px; }

.pool-bar .cx-chip span {
  color: color-mix(in srgb, currentColor 62%, transparent);
}

.list-alert {
  align-items: center;
  margin: 12px 14px;
}

.list-alert > span { flex: 1; }
.list-alert .cx-link { color: inherit; }

/* ---------- Candidates ---------- */

.tray {
  border-color: color-mix(in srgb, var(--color-brand) 36%, var(--color-border));
}

.tray-head {
  padding: 14px 18px 12px;
  border-bottom: 1px solid var(--color-border-subtle);
  background: color-mix(in srgb, var(--color-brand) 6%, var(--paper-high));
}

.tray-head h2 {
  display: flex;
  align-items: baseline;
  gap: 8px;
  font-family: var(--font-sans);
  font-size: 14.5px;
  font-weight: 600;
  letter-spacing: 0;
}

.tray-head h2 span {
  color: var(--color-text-tertiary);
  font-weight: 400;
}

.tray-head p {
  margin-top: 2px;
  color: var(--color-text-tertiary);
  font-size: 12.5px;
}

.pick {
  display: flex;
  flex: 1;
  min-width: 0;
  align-items: flex-start;
  gap: 12px;
  padding: 11px 6px 11px 18px;
  cursor: pointer;
}

.pick input {
  width: 16px;
  height: 16px;
  flex: none;
  margin: 5px 0 0;
  accent-color: var(--color-brand);
}

.tray-foot {
  display: flex;
  align-items: center;
  gap: 8px;
  padding: 10px 14px 10px 8px;
  border-top: 1px solid var(--color-border-subtle);
}

.tray-error { margin: 12px 14px; }
.spacer { flex: 1; }

/* ---------- Placeholders ---------- */

.ghosts span {
  display: block;
  height: 67px;
  border-bottom: 1px solid var(--color-border-subtle);
  background:
    linear-gradient(var(--color-surface-subtle), var(--color-surface-subtle)) 18px 18px / 46% 13px no-repeat,
    linear-gradient(var(--color-surface-subtle), var(--color-surface-subtle)) 18px 42px / 92px 9px no-repeat;
  animation: ghost 1.6s ease-in-out infinite;
}

.ghosts span:nth-child(3n + 2) { background-size: 62% 13px, 92px 9px; }
.ghosts span:nth-child(3n) { background-size: 38% 13px, 92px 9px; }
.ghosts span:last-child { border-bottom: 0; }

@keyframes ghost { 50% { opacity: 0.5; } }

/* ---------- Dialogs ---------- */

.removing-text {
  margin: 0 0 14px;
  font-family: var(--font-display);
  font-size: 18px;
  line-height: 1.6;
}

.remove-error { margin: 14px 0 0; }

/* ---------- Widths ---------- */

@media (min-width: 720px) and (max-width: 1159px) {
  .studio {
    display: grid;
    grid-template-columns: minmax(0, 1.15fr) minmax(0, 1fr);
    align-items: start;
  }

  .studio .composer {
    height: 100%;
    border-top: 0;
    border-left: 1px solid var(--color-border-subtle);
  }
}

@media (min-width: 1160px) {
  .quotes {
    grid-template-columns: minmax(0, 0.92fr) minmax(0, 1fr);
    align-items: start;
  }
}

/* The preview stays beside a long list, unless the window is too short to show it whole. */
@media (min-width: 1160px) and (min-height: 700px) {
  .studio {
    position: sticky;
    top: 24px;
  }
}

@media (max-width: 640px) {
  .stage-note .cx-link { padding: 0 5px; }
  .line { gap: 4px; padding-right: 8px; }
  .line-main { padding-left: 16px; }
  .line .cx-icon-btn { width: 40px; height: 40px; }
  .pick { padding-left: 16px; }
  .pool-bar .cx-chip { height: 36px; }
  .tray-foot .cx-btn { height: 42px; }
  /* A taller hit area around the switch. */
  .line .cx-switch::before { content: ""; position: absolute; inset: -11px -6px; }
}

@media (prefers-reduced-motion: reduce) {
  .is-fresh, .ghosts span { animation: none; }
}
</style>
