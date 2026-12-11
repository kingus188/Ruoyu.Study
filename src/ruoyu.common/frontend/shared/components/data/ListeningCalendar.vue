<template>
  <section class="listening-calendar" aria-label="听课文日历">
    <button type="button" class="checkin-strip" :aria-expanded="open" aria-controls="listening-checkin-calendar" @click="toggle">
      <span class="summary-mark" :class="{ completed: todayDay?.completed, progressing: todayProgress > 0 && !todayDay?.completed }"
        :style="{ '--progress': todayProgress }" aria-hidden="true">
        <svg viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.7" stroke-linecap="round" stroke-linejoin="round"><rect x="3" y="5" width="18" height="16" rx="2"/><path d="M16 3v4M8 3v4M3 11h18M8 16l3 3 5-5"/></svg>
      </span>
      <span class="checkin-copy">
        <span class="summary-total">{{ summaryMonth }}已打卡 <b>{{ calendar && !error ? checkedInDays : '—' }}</b> 天</span>
        <span class="summary-feedback">{{ feedback }}</span>
      </span>
      <span class="calendar-action"><span class="action-label">{{ open ? '收起日历' : '查看日历' }}</span>
        <svg viewBox="0 0 16 16" fill="none" stroke="currentColor" stroke-width="1.8" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true"><path d="m4 6 4 4 4-4"/></svg>
      </span>
    </button>
    <p v-if="!studentId" class="summary-status">请先选择学生</p>
    <p v-else-if="error" class="summary-status is-error" role="alert">{{ error }} <button type="button" class="text-button" :disabled="loading" @click="load()">重试</button></p>
    <p v-else-if="!calendar" class="summary-status" role="status">正在加载日历…</p>
    <div v-if="open" id="listening-checkin-calendar" class="calendar-panel">
      <header class="panel-head">
        <div><h2>听课文日历</h2><p>每日有效收听超过 {{ goalText }}即打卡 · 北京时间</p></div>
        <button type="button" class="icon-button refresh" :class="{ spinning: loading }" aria-label="刷新" title="刷新" :disabled="loading || !studentId" @click="load(calendar?.month)">
          <svg viewBox="0 0 20 20" fill="none" stroke="currentColor" stroke-width="1.7" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true"><path d="M16.5 10a6.5 6.5 0 1 1-2-4.7"/><path d="M16.5 3.5v3.6h-3.6"/></svg>
        </button>
      </header>
      <template v-if="calendar && !error">
        <div class="month-nav">
          <button type="button" class="icon-button" aria-label="上个月" :disabled="loading || calendar.month <= calendar.trackingFrom.slice(0, 7)" @click="move(-1)">
            <svg viewBox="0 0 20 20" fill="none" stroke="currentColor" stroke-width="1.8" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true"><path d="m12 5-5 5 5 5"/></svg>
          </button>
          <div class="month-title">
            <strong aria-live="polite">{{ calendar.month.slice(0, 4) }}年{{ Number(calendar.month.slice(5)) }}月</strong>
            <button v-if="viewingPast" type="button" class="this-month" :disabled="loading" @click="goToCurrent">回到本月</button>
          </div>
          <button type="button" class="icon-button" aria-label="下个月" :disabled="loading || calendar.month >= calendar.today.slice(0, 7)" @click="move(1)">
            <svg viewBox="0 0 20 20" fill="none" stroke="currentColor" stroke-width="1.8" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true"><path d="m8 5 5 5-5 5"/></svg>
          </button>
        </div>
        <div class="days" :aria-busy="loading" @keydown="moveFocus">
          <span v-for="name in weekdays" :key="name" class="weekday" aria-hidden="true">{{ name }}</span>
          <span v-for="blank in blanks" :key="'blank' + blank" aria-hidden="true"></span>
          <button v-for="day in calendar.days" :key="day.date" type="button" class="day"
            :class="[day.state, { selected: selectedDate === day.date, today: day.date === calendar.today }]" :data-date="day.date"
            :aria-label="`${day.date} ${stateLabel(day.state)} ${day.listenedMs === null ? '' : formatDuration(day.listenedMs)}`"
            :aria-pressed="selectedDate === day.date" :aria-current="day.date === calendar.today ? 'date' : undefined"
            :disabled="day.state === 'future'" @click="select(day.date)">
            <span class="day-number">{{ Number(day.date.slice(8)) }}</span>
            <small class="day-time" aria-hidden="true">{{ day.listenedMs ? shortDuration(day.listenedMs) : '' }}</small>
            <span v-if="day.state === 'missed' || day.state === 'pending'" class="day-meter" aria-hidden="true"><i :style="{ width: progress(day.listenedMs) * 100 + '%' }"></i></span>
            <svg v-if="day.completed" class="check" viewBox="0 0 12 12" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true"><path d="m3 6.2 2 2L9 4"/></svg>
          </button>
        </div>
        <p class="legend" aria-hidden="true">
          <span class="legend-item"><i class="swatch checkedIn"></i>已打卡</span>
          <span class="legend-item"><i class="swatch missed"></i>未满 {{ goalText }}</span>
          <span class="legend-item"><i class="swatch today"></i>今天</span>
          <span class="legend-item"><i class="swatch noData"></i>暂无统计</span>
        </p>
        <section v-if="selectedDate" class="details" aria-label="每日听课文明细" :aria-busy="detailLoading">
          <header class="details-head">
            <h3>{{ dayTitle(selectedDate) }}</h3>
            <span v-if="selectedStatus" class="status-pill" :class="selectedStatus.tone">{{ selectedStatus.text }}</span>
          </header>
          <p v-if="detailError" class="detail-note is-error" role="alert">{{ detailError }} <button type="button" class="text-button" @click="select(selectedDate, page)">重试</button></p>
          <div v-else-if="detailLoading" class="detail-skeleton" role="status"><span class="sr-only">正在加载收听明细…</span><i></i><i></i></div>
          <template v-else-if="details">
            <p v-if="details.listenedMs === null" class="detail-note">暂无统计数据</p>
            <template v-else>
              <div class="day-summary">
                <div class="day-total"><b>{{ formatDuration(details.listenedMs) }}</b><span>有效收听 · {{ details.totalCount }} 次</span></div>
                <div class="goal" :class="{ done: details.completed }" aria-hidden="true"><i :style="{ width: (details.completed ? 100 : progress(details.listenedMs, detailGoalMs) * 100) + '%' }"></i></div>
                <p class="goal-note">{{ goalNote }}</p>
              </div>
              <p v-if="!details.items.length" class="detail-note">当天暂无有效收听记录</p>
              <ol v-else class="passes"><li v-for="item in details.items" :key="item.id">
                <time>{{ beijingTime(item.startedAt) }}</time>
                <div class="pass-copy"><strong>{{ item.fileName.replace(/\.[^./]+$/, '') }}</strong><p>{{ itemPath(item) }}</p></div>
                <span class="pass-length">{{ formatDuration(item.listenedMs) }}</span>
              </li></ol>
              <nav v-if="details.totalCount > details.pageSize" class="pager" aria-label="收听明细分页">
                <button type="button" :disabled="page <= 1" @click="select(selectedDate, page - 1)">上一页</button><span>第{{ page }}页</span>
                <button type="button" :disabled="page * details.pageSize >= details.totalCount" @click="select(selectedDate, page + 1)">下一页</button>
              </nav>
            </template>
          </template>
        </section>
      </template>
    </div>
  </section>
</template>
<script setup lang="ts">
import { computed, onUnmounted, ref, watch } from 'vue'
interface Day { date: string; listenedMs: number | null; completed: boolean; state: string }
interface Calendar { studentId: string; today: string; trackingFrom: string; month: string; goalMs?: number; days: Day[] }
interface Entry { id: string; startedAt: string; documentTitle: string; scopePath: string; nodePath: string; fileName: string; listenedMs: number }
interface Details { studentId: string; date: string; today: string; trackingFrom: string; goalMs?: number; listenedMs: number | null; completed: boolean; page: number; pageSize: number; totalCount: number; items: Entry[] }
const props = defineProps<{ studentId: string; fetcher: (url: string, options?: RequestInit) => Promise<Response>; teacher?: boolean }>()
const calendar = ref<Calendar | null>(null), details = ref<Details | null>(null), selectedDate = ref(''), page = ref(1)
const loading = ref(false), detailLoading = ref(false), error = ref(''), detailError = ref('')
const open = ref(!!props.teacher)
const checkedInDays = computed(() => calendar.value?.days.filter(day => day.completed).length ?? 0)
const summaryMonth = computed(() => !calendar.value || calendar.value.month === calendar.value.today.slice(0, 7) ? '本月' : `${calendar.value.month.slice(0, 4)}年${Number(calendar.value.month.slice(5))}月`)
const feedback = computed(() => {
  if (!props.studentId) return '选择学生后查看打卡记录'
  if (error.value) return '暂时无法读取打卡记录'
  if (!calendar.value) return '正在加载打卡记录…'
  const today = calendar.value.days.find(day => day.date === calendar.value?.today)
  if (!today) return '每一天的坚持都算数'
  if (today.completed) return `今日已打卡 · 有效收听 ${formatDuration(today.listenedMs ?? 0)}`
  if (today.listenedMs === null) return '从今天开始积累'
  if (today.listenedMs > 0) return `今日有效收听 ${formatDuration(today.listenedMs)} · 继续加油`
  return checkedInDays.value > 0 ? '每一天的坚持都算数' : '从今天开始积累'
})
const weekdays = ['一', '二', '三', '四', '五', '六', '日']
// Studia decides check-ins (strictly more than goalMs) and returns that goal; progress and copy only display it.
// The fallback covers a Studia released before goalMs existed and is never used to decide a check-in.
const FALLBACK_GOAL_MS = 600_000
const validGoal = (ms?: number) => typeof ms === 'number' && Number.isInteger(ms) && ms > 0 ? ms : undefined
const goalMs = computed(() => validGoal(calendar.value?.goalMs) ?? FALLBACK_GOAL_MS)
const detailGoalMs = computed(() => validGoal(details.value?.goalMs) ?? goalMs.value)
const goalText = computed(() => goalLabel(goalMs.value))
const todayDay = computed(() => calendar.value?.days.find(day => day.date === calendar.value?.today))
const todayProgress = computed(() => error.value ? 0 : progress(todayDay.value?.listenedMs ?? null))
const viewingPast = computed(() => !!calendar.value && calendar.value.month < calendar.value.today.slice(0, 7))
const selectedDay = computed(() => calendar.value?.days.find(day => day.date === selectedDate.value))
const selectedStatus = computed(() => {
  const day = details.value ?? selectedDay.value
  if (!day || day.listenedMs === null) return null
  if (day.completed) return { text: '已打卡', tone: 'done' }
  return selectedDate.value === calendar.value?.today ? { text: '今日未完成', tone: 'pending' } : { text: '未打卡', tone: 'missed' }
})
const goalNote = computed(() => {
  const day = details.value
  if (!day || day.listenedMs === null) return ''
  const goal = detailGoalMs.value
  if (day.completed) return `已超过 ${goalLabel(goal)}，完成打卡`
  if (day.date !== day.today) return `当天未超过 ${goalLabel(goal)}`
  // Strictly more than the goal is needed, so round the remaining time up to whole seconds.
  const seconds = Math.ceil(Math.max(goal - day.listenedMs, 0) / 1000)
  return seconds ? `再听超过 ${Math.floor(seconds / 60)}分${seconds % 60}秒 即可打卡` : '再多听一会儿即可打卡'
})
const blanks = computed(() => calendar.value ? (new Date(calendar.value.month + '-01T00:00:00Z').getUTCDay() + 6) % 7 : 0)
let generation = 0, sequence = 0, request: AbortController | null = null, detailRequest: AbortController | null = null
let refreshTimer: ReturnType<typeof setTimeout> | undefined
const url = (date?: string) => props.teacher
  ? `api/admin/textbook-audio/students/${encodeURIComponent(props.studentId)}/${date ? 'days/' + date : 'calendar'}`
  : `/api/textbook-audio/${date ? 'listening-days/' + date : 'listening-calendar'}?studentId=${encodeURIComponent(props.studentId)}`
const append = (path: string, query: string) => path + (path.includes('?') ? '&' : '?') + query
async function read<T>(path: string, signal: AbortSignal): Promise<T> {
  const response = await props.fetcher(path, { signal, cache: 'no-store' })
  if (!response.ok) throw new Error()
  const body = await response.json()
  if (body?.success !== true || typeof body.data?.studentId !== 'string' || body.data.studentId.toLowerCase() !== props.studentId.toLowerCase()) throw new Error()
  return body.data as T
}
async function load(month?: string) {
  request?.abort(); const epoch = generation, controller = request = new AbortController()
  if (!props.studentId) return
  loading.value = true; error.value = ''
  try {
    const data = await read<Calendar>(month ? append(url(), 'month=' + month) : url(), controller.signal)
    if (epoch !== generation || controller.signal.aborted) return
    calendar.value = data
    const date = selectedDate.value && selectedDate.value.slice(0, 7) === data.month ? selectedDate.value : data.today.slice(0, 7) === data.month ? data.today : data.days.find(d => d.state !== 'noData' && d.state !== 'future')?.date
    if (open.value && date) void select(date, selectedDate.value === date ? page.value : 1)
  } catch { if (epoch === generation && !controller.signal.aborted) error.value = '听课文日历暂时不可用，请重试' }
  finally { if (epoch === generation && !controller.signal.aborted) loading.value = false }
}
function toggle() {
  open.value = !open.value
  if (open.value) {
    if (calendar.value && !loading.value) void select(calendar.value.today)
  } else {
    sequence++; detailRequest?.abort(); detailLoading.value = false
    selectedDate.value = ''; details.value = null; detailError.value = ''; page.value = 1
    // Restore the server's current month for the compact summary, including after midnight.
    void load()
  }
}
async function select(date: string, nextPage = 1) {
  detailRequest?.abort(); const epoch = generation, token = ++sequence, controller = detailRequest = new AbortController()
  selectedDate.value = date; page.value = nextPage; details.value = null; detailLoading.value = true; detailError.value = ''
  try {
    const data = await read<Details>(append(url(date), `page=${nextPage}&pageSize=50`), controller.signal)
    if (epoch === generation && token === sequence && !controller.signal.aborted && data.date === date) details.value = data
  } catch { if (epoch === generation && token === sequence && !controller.signal.aborted) detailError.value = '收听明细暂时不可用，请重试' }
  finally { if (epoch === generation && token === sequence && !controller.signal.aborted) detailLoading.value = false }
}
function move(delta: number) {
  if (!calendar.value) return
  const date = new Date(calendar.value.month + '-01T00:00:00Z'); date.setUTCMonth(date.getUTCMonth() + delta)
  selectedDate.value = ''; details.value = null; detailRequest?.abort(); void load(date.toISOString().slice(0, 7))
}
function goToCurrent() {
  selectedDate.value = ''; details.value = null; detailRequest?.abort(); void load()
}
// Arrow keys move between selectable days (a week up or down), like a date picker grid.
function moveFocus(event: KeyboardEvent) {
  const step = ({ ArrowLeft: -1, ArrowRight: 1, ArrowUp: -7, ArrowDown: 7 } as Record<string, number>)[event.key]
  const from = (event.target as HTMLElement | null)?.closest?.('button[data-date]') as HTMLButtonElement | null
  if (!step || !from || !calendar.value) return
  const days = calendar.value.days, index = days.findIndex(day => day.date === from.dataset.date) + step
  const target = days[index]
  event.preventDefault()
  if (target && target.state !== 'future') (from.parentElement?.querySelector(`button[data-date="${target.date}"]`) as HTMLButtonElement | null)?.focus()
}
function progress(ms: number | null, goal = goalMs.value) { return ms ? Math.min(ms / goal, 1) : 0 }
/** "10 分钟", "7 分 30 秒" or "45 秒". */
function goalLabel(ms: number) {
  const total = Math.ceil(ms / 1000), minutes = Math.floor(total / 60), seconds = total % 60
  return minutes ? (seconds ? `${minutes} 分 ${seconds} 秒` : `${minutes} 分钟`) : `${seconds} 秒`
}
function shortDuration(ms: number) { const minutes = Math.floor(ms / 60_000); return minutes ? `${minutes}分` : `${Math.floor(ms / 1000)}秒` }
function dayTitle(date: string) {
  const weekday = weekdays[(new Date(date + 'T00:00:00Z').getUTCDay() + 6) % 7]
  return `${Number(date.slice(5, 7))}月${Number(date.slice(8))}日 周${weekday}${date === calendar.value?.today ? ' · 今天' : ''}`
}
// Node paths usually repeat the scope ("Unit 1 > Section A" inside "Unit 1"); show the scope only when it adds context.
function itemPath(item: Entry) {
  return [item.documentTitle, item.nodePath.startsWith(item.scopePath) ? item.nodePath : `${item.scopePath} · ${item.nodePath}`].filter(Boolean).join(' · ')
}
function formatDuration(ms: number) { const seconds = Math.floor(ms / 1000); return `${Math.floor(seconds / 60)}分${seconds % 60}秒` }
function beijingTime(value: string) { return new Intl.DateTimeFormat('zh-CN', { timeZone: 'Asia/Shanghai', hour: '2-digit', minute: '2-digit', second: '2-digit', hour12: false }).format(new Date(value)) }
function stateLabel(state: string) { return ({ checkedIn: '已打卡', missed: '未打卡', pending: '今日未完成', future: '未来日期', noData: '暂无统计数据' } as Record<string, string>)[state] ?? '' }
function updated() { clearTimeout(refreshTimer); refreshTimer = setTimeout(() => { void load(open.value ? calendar.value?.month : undefined) }, 500) }
watch(() => props.studentId, () => {
  generation++; request?.abort(); detailRequest?.abort(); clearTimeout(refreshTimer)
  open.value = !!props.teacher
  calendar.value = null; details.value = null; selectedDate.value = ''; error.value = ''; detailError.value = ''; detailLoading.value = false; void load()
}, { immediate: true })
// Server dates are refreshed while visible, including when a page stays open across Beijing midnight.
const interval = setInterval(() => { if (typeof document === 'undefined' || document.visibilityState === 'visible') void load(open.value ? calendar.value?.month : undefined) }, 60_000)
if (typeof window !== 'undefined') window.addEventListener('textbook-listening-updated', updated)
onUnmounted(() => { generation++; request?.abort(); detailRequest?.abort(); clearTimeout(refreshTimer); clearInterval(interval); if (typeof window !== 'undefined') window.removeEventListener('textbook-listening-updated', updated) })
</script>
<style scoped>
.listening-calendar { margin-bottom: 20px; }
button { font: inherit; cursor: pointer; padding: 0; border: 1px solid var(--color-border); border-radius: var(--radius-sm); background: var(--color-surface-elevated); color: var(--color-text-primary); }
button:disabled { cursor: default; }
button:focus-visible { outline: 2px solid var(--color-brand); outline-offset: 2px; }
h2, h3, p { margin: 0; }
.sr-only { position: absolute; width: 1px; height: 1px; overflow: hidden; clip: rect(0 0 0 0); white-space: nowrap; }

/* Folded summary: the same strip as the 背单词 check-ins (badge, count, pill toggle), so both 日常 modules match. */
.checkin-strip { display: flex; align-items: center; gap: 16px; width: 100%; padding: 14px 18px; text-align: left; border-radius: var(--radius-lg); box-shadow: var(--shadow-rest); transition: border-color .2s var(--ease-out-quart), box-shadow .2s var(--ease-out-quart); }
.checkin-strip:hover { border-color: var(--color-border-hover); box-shadow: var(--shadow-hover); }
.checkin-strip[aria-expanded="true"] { border-bottom-left-radius: var(--radius-md); border-bottom-right-radius: var(--radius-md); }
/* Today's progress towards the goal rings the mark; a finished day turns it green. */
.summary-mark { position: relative; display: grid; place-items: center; flex-shrink: 0; width: 44px; height: 44px; border-radius: var(--radius-full); background: var(--color-surface-subtle); color: var(--color-text-tertiary); }
.summary-mark.progressing { color: var(--color-brand); background: radial-gradient(closest-side, var(--color-surface-subtle) calc(100% - 3px), transparent calc(100% - 2.5px)), conic-gradient(var(--color-brand) calc(var(--progress) * 360deg), var(--color-border-subtle) 0); }
.summary-mark.completed { background: var(--color-accent-green-bg); color: var(--color-accent-green); box-shadow: inset 0 0 0 1px var(--color-accent-green-border); }
.summary-mark svg { width: 20px; height: 20px; }
.checkin-copy { display: flex; flex: 1; min-width: 0; flex-direction: column; gap: 2px; }
.summary-total { font-size: 14px; font-weight: 600; letter-spacing: .02em; }
.summary-total b { margin-inline: 2px; font-family: var(--font-display); font-size: 26px; font-weight: 600; line-height: 1.1; color: var(--color-brand); font-variant-numeric: tabular-nums; }
.summary-feedback { font-size: 12px; line-height: 1.6; color: var(--color-text-tertiary); }
.calendar-action { display: inline-flex; flex-shrink: 0; align-items: center; gap: 6px; min-height: 34px; padding: 0 12px; border-radius: var(--radius-full); font-size: 12px; color: var(--color-text-secondary); background: var(--color-surface-subtle); transition: background-color .2s var(--ease-out-quart), color .2s var(--ease-out-quart); }
.checkin-strip:hover .calendar-action { color: var(--color-text-primary); background: var(--color-border-subtle); }
.calendar-action svg { width: 14px; height: 14px; transition: transform .25s var(--ease-out-quart); }
.checkin-strip[aria-expanded="true"] .calendar-action svg { transform: rotate(180deg); }
.summary-status { margin-top: 8px; font-size: 12px; line-height: 1.6; color: var(--color-text-tertiary); }
.is-error { color: var(--color-accent-red); }
.text-button { margin-left: 6px; padding: 0; border: none; background: none; color: var(--color-brand); font-weight: 600; text-decoration: underline; text-underline-offset: 3px; }
.text-button:disabled { opacity: .45; }

/* Month panel */
.calendar-panel { container-type: inline-size; margin-top: 8px; padding: 20px; border: 1px solid var(--color-border); border-radius: var(--radius-lg); background: var(--color-surface-elevated); box-shadow: var(--shadow-rest); }
.panel-head { display: flex; align-items: flex-start; justify-content: space-between; gap: 12px; }
.panel-head h2 { font-family: var(--font-display); font-size: 18px; font-weight: 600; letter-spacing: .02em; }
.panel-head p { margin-top: 4px; font-size: 12px; line-height: 1.6; color: var(--color-text-tertiary); }
.icon-button { display: grid; place-items: center; flex-shrink: 0; width: 36px; height: 36px; padding: 0; border: none; border-radius: var(--radius-full); background: transparent; color: var(--color-text-secondary); transition: background-color .2s var(--ease-out-quart), color .2s var(--ease-out-quart); }
.icon-button:hover:not(:disabled) { background: var(--color-surface-subtle); color: var(--color-text-primary); }
.icon-button:disabled { opacity: .3; }
.icon-button svg { width: 18px; height: 18px; }
.refresh { margin: -6px -6px 0 0; }
.refresh:disabled { opacity: .55; }
.refresh.spinning svg { animation: spin .9s linear infinite; }
@keyframes spin { to { transform: rotate(360deg); } }
.month-nav { display: grid; grid-template-columns: 36px minmax(0, 1fr) 36px; align-items: center; gap: 8px; margin: 16px 0 12px; }
.month-title { display: flex; flex-wrap: wrap; align-items: center; justify-content: center; gap: 4px 8px; min-width: 0; text-align: center; }
.month-title strong { font-family: var(--font-display); font-size: 17px; font-weight: 600; letter-spacing: .04em; font-variant-numeric: tabular-nums; }
.this-month { min-height: 24px; padding: 0 10px; font-size: 12px; color: var(--color-brand); background: var(--color-surface-elevated); border: 1px solid var(--color-border); border-radius: var(--radius-full); }
.this-month:hover:not(:disabled) { border-color: var(--color-border-hover); background: var(--color-surface-subtle); }

/* Day grid */
.days { display: grid; grid-template-columns: repeat(7, minmax(0, 1fr)); gap: 6px; transition: opacity .2s var(--ease-out-quart); }
.days[aria-busy="true"] { opacity: .5; pointer-events: none; }
.weekday { padding: 2px 0 4px; text-align: center; font-size: 12px; color: var(--color-text-tertiary); }
.day { position: relative; display: flex; flex-direction: column; align-items: center; justify-content: center; gap: 3px; min-width: 0; height: 54px; padding: 0 2px 6px; border: 1px solid transparent; border-radius: 12px; background: color-mix(in srgb, var(--color-surface-subtle) 55%, transparent); transition: background-color .2s var(--ease-out-quart), box-shadow .2s var(--ease-out-quart), transform .15s var(--ease-out-quart); }
.day:hover:not(:disabled) { border-color: var(--color-border-hover); }
.day:active:not(:disabled) { transform: scale(.96); }
.day-number { font-size: 14px; font-weight: 500; line-height: 1; color: var(--color-text-primary); font-variant-numeric: tabular-nums; }
.day-time { min-height: 12px; font-size: 10px; line-height: 12px; color: var(--color-text-tertiary); font-variant-numeric: tabular-nums; white-space: nowrap; }
.day-meter { position: absolute; left: 8px; right: 8px; bottom: 6px; height: 3px; border-radius: var(--radius-full); background: var(--color-border-subtle); overflow: hidden; }
.day-meter i { display: block; height: 100%; border-radius: inherit; background: var(--color-text-muted); }
.check { position: absolute; top: 4px; right: 4px; width: 14px; height: 14px; padding: 1px; border-radius: var(--radius-full); background: var(--color-accent-green); color: var(--color-surface-elevated); }
.day.checkedIn { background: var(--color-accent-green-bg); border-color: var(--color-accent-green-border); }
.day.checkedIn .day-number { font-weight: 700; color: var(--color-brand); }
.day.checkedIn .day-time { color: var(--color-accent-green); }
.day.missed .day-number { color: var(--color-text-secondary); }
.day.pending { background: var(--color-surface-elevated); }
.day.pending .day-meter i { background: var(--color-brand); }
.day.noData { background: transparent; border: 1px dashed var(--color-border); }
.day.noData .day-number, .day.future .day-number { color: var(--color-text-tertiary); }
.day.future { background: transparent; }
.day.future .day-number { opacity: .6; }
/* Today keeps a brand ring; the selected day gets an outer brand outline instead. */
.day.today:not(.selected) { box-shadow: inset 0 0 0 2px var(--color-brand); }
.day.today .day-number { font-weight: 700; color: var(--color-brand); }
.day.selected { box-shadow: 0 0 0 2px var(--color-surface-elevated), 0 0 0 4px var(--color-brand); z-index: 1; }
.day:focus-visible { outline-offset: 4px; }
.legend { display: flex; flex-wrap: wrap; justify-content: center; gap: 6px 16px; margin-top: 14px; padding-top: 12px; border-top: 1px solid var(--color-border-subtle); font-size: 12px; color: var(--color-text-secondary); }
.legend-item { display: inline-flex; align-items: center; gap: 6px; }
.swatch { position: relative; width: 14px; height: 14px; border-radius: 4px; background: color-mix(in srgb, var(--color-surface-subtle) 55%, transparent); }
.swatch.checkedIn { background: var(--color-accent-green-bg); box-shadow: inset 0 0 0 1px var(--color-accent-green-border); }
.swatch.missed::after { content: ''; position: absolute; left: 3px; right: 3px; bottom: 3px; height: 2px; border-radius: 1px; background: linear-gradient(90deg, var(--color-text-muted) 55%, var(--color-border-subtle) 0); }
.swatch.today { background: var(--color-surface-elevated); box-shadow: inset 0 0 0 2px var(--color-brand); }
.swatch.noData { background: transparent; border: 1px dashed var(--color-border); }

/* Selected day's details */
.details { margin-top: 18px; padding-top: 16px; border-top: 1px solid var(--color-border); }
.details-head { display: flex; flex-wrap: wrap; align-items: center; justify-content: space-between; gap: 6px 12px; margin-bottom: 12px; }
.details-head h3 { font-size: 16px; font-weight: 600; }
.status-pill { display: inline-flex; align-items: center; min-height: 24px; padding: 0 10px; border-radius: var(--radius-full); font-size: 12px; font-weight: 600; background: var(--color-surface-subtle); color: var(--color-text-secondary); }
.status-pill.done { background: var(--color-accent-green-bg); color: var(--color-accent-green); box-shadow: inset 0 0 0 1px var(--color-accent-green-border); }
.status-pill.pending { background: color-mix(in srgb, var(--color-brand) 10%, transparent); color: var(--color-brand); }
.detail-note { font-size: 13px; line-height: 1.6; color: var(--color-text-tertiary); }
.detail-skeleton { display: grid; gap: 8px; }
.detail-skeleton i { height: 44px; border-radius: var(--radius-md); background: linear-gradient(90deg, var(--color-surface-subtle) 0%, color-mix(in srgb, var(--color-surface-subtle) 40%, transparent) 50%, var(--color-surface-subtle) 100%); background-size: 200% 100%; animation: shimmer 1.4s linear infinite; }
.detail-skeleton i + i { width: 72%; }
@keyframes shimmer { from { background-position: 100% 0; } to { background-position: -100% 0; } }
.day-summary { display: grid; grid-template-columns: minmax(0, 1fr); gap: 8px; margin-bottom: 8px; padding: 14px 16px; border-radius: var(--radius-md); background: var(--color-surface-subtle); }
.day-total { display: flex; flex-wrap: wrap; align-items: baseline; gap: 4px 10px; }
.day-total b { font-size: 20px; font-weight: 700; font-variant-numeric: tabular-nums; }
.day-total span, .goal-note { font-size: 12px; color: var(--color-text-tertiary); }
.goal { height: 6px; border-radius: var(--radius-full); background: var(--color-border-subtle); overflow: hidden; }
.goal i { display: block; height: 100%; border-radius: inherit; background: var(--color-brand); transition: width .4s var(--ease-out-quart); }
.goal.done i { background: var(--color-accent-green); }
.passes { list-style: none; margin: 0; padding: 0; }
.passes li { display: grid; grid-template-columns: auto minmax(0, 1fr) auto; align-items: baseline; gap: 4px 12px; padding: 12px 0; border-bottom: 1px solid var(--color-border-subtle); }
.passes li:last-child { border-bottom: none; }
.passes time { font-size: 12px; color: var(--color-text-tertiary); font-variant-numeric: tabular-nums; }
.pass-copy strong { display: block; font-size: 14px; font-weight: 600; overflow-wrap: anywhere; }
.pass-copy p { margin-top: 4px; font-size: 12px; line-height: 1.6; color: var(--color-text-tertiary); overflow-wrap: anywhere; }
.pass-length { font-size: 13px; font-weight: 600; color: var(--color-text-secondary); font-variant-numeric: tabular-nums; white-space: nowrap; }
.pager { display: flex; align-items: center; justify-content: center; gap: 12px; margin-top: 12px; font-size: 12px; color: var(--color-text-tertiary); }
.pager button { min-height: 32px; padding: 0 14px; border: 1px solid var(--color-border); border-radius: var(--radius-full); background: var(--color-surface-elevated); font-size: 12px; }
.pager button:hover:not(:disabled) { border-color: var(--color-border-hover); }
.pager button:disabled { opacity: .45; }

@container (min-width: 520px) {
  .day { height: 62px; border-radius: 14px; }
  .day-number { font-size: 15px; }
  .day-time { font-size: 11px; }
}
/* Phones and the teacher drawer: the corner badge would touch two-digit dates, so the check moves before the time. */
@container (max-width: 420px) {
  .days { gap: 4px; }
  .day { height: 50px; border-radius: 10px; }
  .day-meter { left: 6px; right: 6px; bottom: 5px; }
  .check { display: none; }
  .day.checkedIn .day-time::before { content: '✓'; margin-right: 1px; font-weight: 700; }
}
@media (max-width: 480px) {
  .checkin-strip { gap: 12px; padding: 12px 14px; }
  .summary-mark { width: 40px; height: 40px; }
  .summary-mark svg { width: 18px; height: 18px; }
  .summary-total b { font-size: 22px; }
  /* Like the 背单词 strip, phones keep only the chevron; the words stay in the button's accessible name. */
  .calendar-action { position: relative; min-height: 28px; padding: 0 7px; }
  .action-label { position: absolute; width: 1px; height: 1px; overflow: hidden; clip-path: inset(50%); white-space: nowrap; }
  .calendar-panel { padding: 14px 12px; }
  .passes li { grid-template-columns: minmax(0, 1fr) auto; }
  .passes time { grid-column: 1 / -1; }
}
@media (prefers-reduced-motion: reduce) {
  .refresh.spinning svg, .detail-skeleton i { animation: none; }
  .checkin-strip, .calendar-action svg, .days, .day, .goal i { transition: none; }
}
</style>
