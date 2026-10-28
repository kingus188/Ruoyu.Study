<template>
  <section class="listening-calendar" aria-label="听课文日历">
    <button type="button" class="checkin-strip" :aria-expanded="open" aria-controls="listening-checkin-calendar" @click="toggle">
      <span class="summary-mark" :class="{ completed: checkedInDays > 0 }" aria-hidden="true">
        <svg viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.7" stroke-linecap="round" stroke-linejoin="round"><rect x="3" y="5" width="18" height="16" rx="2"/><path d="M16 3v4M8 3v4M3 11h18M8 16l3 3 5-5"/></svg>
      </span>
      <span class="checkin-copy">
        <span class="summary-total">{{ summaryMonth }}已打卡 <b>{{ calendar && !error ? checkedInDays : '—' }}</b> 天</span>
        <span class="summary-feedback">{{ feedback }}</span>
      </span>
      <span class="calendar-action">{{ open ? '收起日历' : '查看日历' }} <span aria-hidden="true">{{ open ? '▴' : '▾' }}</span></span>
    </button>
    <p v-if="!studentId" class="summary-status">请先选择学生</p>
    <p v-else-if="error" class="summary-status" role="alert">{{ error }} <button type="button" :disabled="loading" @click="load()">重试</button></p>
    <p v-else-if="!calendar" class="summary-status" role="status">正在加载日历…</p>
    <div v-if="open" id="listening-checkin-calendar" class="calendar-panel">
      <header><div><h2>听课文日历</h2><p>每日有效时长超过10分钟即打卡 · 北京时间</p></div>
        <button type="button" :disabled="loading || !studentId" @click="load(calendar?.month)">刷新</button>
      </header>
      <template v-if="calendar && !error">
        <div class="month-nav">
          <button aria-label="上个月" :disabled="loading || calendar.month <= calendar.trackingFrom.slice(0, 7)" @click="move(-1)">‹</button>
          <strong>{{ calendar.month.replace('-', '年') }}月</strong>
          <button aria-label="下个月" :disabled="loading || calendar.month >= calendar.today.slice(0, 7)" @click="move(1)">›</button>
        </div>
        <div class="days" :aria-busy="loading">
          <span v-for="name in weekdays" :key="name" class="weekday">{{ name }}</span>
          <span v-for="blank in blanks" :key="'blank' + blank"></span>
          <button v-for="day in calendar.days" :key="day.date" type="button" :class="[day.state, { selected: selectedDate === day.date }]"
            :aria-label="`${day.date} ${stateLabel(day.state)} ${day.listenedMs === null ? '' : formatDuration(day.listenedMs)}`"
            :aria-pressed="selectedDate === day.date" :disabled="day.state === 'future'" @click="select(day.date)">
            <span>{{ Number(day.date.slice(8)) }}</span><small>{{ day.state === 'noData' ? '暂无' : day.state === 'future' ? '' : formatDuration(day.listenedMs ?? 0) }}</small>
            <span v-if="day.completed" class="check" aria-hidden="true">✓</span>
          </button>
        </div>
        <p class="legend">✓ 已打卡 · 未启用统计的日期显示暂无数据</p>
        <section v-if="selectedDate" class="details" aria-label="每日听课文明细" :aria-busy="detailLoading">
          <h3>{{ selectedDate }} · {{ details ? details.listenedMs === null ? '暂无统计数据' : details.completed ? '已打卡' : '未打卡' : '' }}</h3>
          <p v-if="detailError" role="alert">{{ detailError }} <button @click="select(selectedDate, page)">重试</button></p>
          <p v-else-if="detailLoading" role="status">正在加载收听明细…</p>
          <template v-else-if="details">
            <p v-if="details.listenedMs === null">暂无统计数据</p>
            <template v-else>
              <p>有效收听 {{ formatDuration(details.listenedMs) }} · {{ details.totalCount }}次</p>
              <p v-if="!details.items.length">当天暂无有效收听记录</p>
              <ol v-else><li v-for="item in details.items" :key="item.id">
                <div><time>{{ beijingTime(item.startedAt) }}</time><strong>{{ item.fileName.replace(/\.[^./]+$/, '') }}</strong><span>{{ formatDuration(item.listenedMs) }}</span></div>
                <p>{{ item.documentTitle }} · {{ item.scopePath }}<span v-if="item.nodePath !== item.scopePath"> · {{ item.nodePath }}</span></p>
              </li></ol>
              <nav v-if="details.totalCount > details.pageSize" aria-label="收听明细分页">
                <button :disabled="page <= 1" @click="select(selectedDate, page - 1)">上一页</button><span>第{{ page }}页</span>
                <button :disabled="page * details.pageSize >= details.totalCount" @click="select(selectedDate, page + 1)">下一页</button>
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
interface Calendar { studentId: string; today: string; trackingFrom: string; month: string; days: Day[] }
interface Entry { id: string; startedAt: string; documentTitle: string; scopePath: string; nodePath: string; fileName: string; listenedMs: number }
interface Details { studentId: string; date: string; today: string; trackingFrom: string; listenedMs: number | null; completed: boolean; page: number; pageSize: number; totalCount: number; items: Entry[] }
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
.checkin-strip { display: flex; align-items: center; gap: 12px; width: 100%; padding: 10px 14px; text-align: left; border-radius: var(--radius-lg); box-shadow: var(--shadow-rest); }
.checkin-strip:hover { border-color: var(--color-border-hover); }
.summary-mark { display: grid; place-items: center; flex-shrink: 0; width: 36px; height: 36px; border-radius: var(--radius-full); background: var(--color-surface-subtle); color: var(--color-text-tertiary); }
.summary-mark.completed { background: var(--color-accent-green-bg); color: var(--color-accent-green); }
.summary-mark svg { width: 22px; height: 22px; }
.checkin-copy { display: flex; flex: 1; min-width: 0; flex-direction: column; gap: 2px; }
.summary-total { font-size: 14px; font-weight: 600; }
.summary-total b { font-size: 24px; font-variant-numeric: tabular-nums; }
.summary-feedback { font-size: 12px; line-height: 1.6; color: var(--color-text-tertiary); }
.calendar-action { flex-shrink: 0; font-size: 12px; color: var(--color-text-tertiary); }
.calendar-action span { margin-left: 4px; }
.summary-status { margin: 8px 0 0; }
.calendar-panel { margin-top: 8px; padding: 20px; border: 1px solid var(--color-border); border-radius: var(--radius-lg); background: var(--color-surface-elevated); }
header, .month-nav, li > div, nav { display: flex; align-items: center; justify-content: space-between; gap: 12px; }
h2, h3, p { margin: 0 0 10px; } h2 { font-size: 18px; } p, .legend { color: var(--color-text-muted); font-size: 12px; line-height: 1.6; }
button { font: inherit; cursor: pointer; border: 1px solid var(--color-border); border-radius: var(--radius-sm); padding: 7px 12px; background: var(--color-surface-elevated); color: var(--color-text-primary); }
button:disabled { opacity: .45; cursor: default; } button:focus-visible { outline: 2px solid var(--color-brand); outline-offset: 2px; }
.month-nav { margin: 20px 0 14px; } .days { display: grid; grid-template-columns: repeat(7,minmax(0,1fr)); gap: 5px; }
.days button { position: relative; min-width: 0; min-height: 60px; padding: 6px 1px; display: grid; place-items: center; gap: 4px; }
.weekday { text-align: center; font-size: 12px; padding: 6px; color: var(--color-text-muted); } small { font-size: 10px; }
.days .checkedIn { background: var(--color-accent-green-bg); border-color: var(--color-accent-green-border); } .days .selected { border: 2px solid var(--color-brand); }
.check { position: absolute; top: 2px; right: 3px; font-size: 10px; } .legend { margin: 10px 0 20px; }
.details { border-top: 1px solid var(--color-border); padding-top: 18px; } ol { list-style: none; padding: 0; margin: 0; }
li { padding: 12px 0; border-bottom: 1px solid var(--color-border); } li > div { align-items: baseline; font-size: 13px; }
li strong { flex: 1; overflow-wrap: anywhere; } li time { color: var(--color-text-muted); font-size: 11px; } li p { margin: 6px 0 0; overflow-wrap: anywhere; }
@media(max-width: 480px) { .checkin-strip { gap: 8px; padding: 8px 10px; } .summary-mark { width: 28px; height: 28px; } .summary-mark svg { width: 18px; height: 18px; } .summary-total b { font-size: 20px; } .calendar-action { font-size: 11px; } .calendar-action span { margin-left: 0; } .calendar-panel { padding: 12px; } .days { gap: 3px; } small { font-size: 9px; } }
</style>
