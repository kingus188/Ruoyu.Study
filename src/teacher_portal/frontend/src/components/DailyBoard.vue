<template>
  <section class="daily-board" aria-label="日常：全班学生">
    <nav class="dz-tabs" role="tablist" aria-label="每日学习模块">
      <button
        v-for="tab in tabs"
        :key="tab.id"
        type="button"
        role="tab"
        class="dz-tab"
        :class="{ on: module === tab.id }"
        :aria-selected="module === tab.id"
        @click="setModule(tab.id)"
      >
        <b>{{ tab.label }}</b>
        <small v-if="tab.summary">{{ tab.summary }}</small>
      </button>
      <span v-if="asOf" class="dz-asof">{{ asOf }}</span>
    </nav>

    <p v-if="!hasEnglish" class="dz-state">需英语学科授权才能查看日常</p>
    <template v-else>
      <div v-if="error" class="dz-error" role="alert">
        {{ error }}<span v-if="hasRows"> · 未刷新，以下为上次成功读取的数据</span>
        <button type="button" :disabled="loading" @click="reload">重试</button>
      </div>
      <p v-if="loading && !hasRows" class="dz-state" role="status">正在读取全班情况…</p>
      <div v-if="hasRows && !entries.length" class="dz-empty">
        <h3>还没有关联学生</h3>
        <p>管理员为你关联学生后，这里会列出每名学生的日常情况。</p>
      </div>

      <template v-else-if="entries.length">
        <!-- Summary: yesterday at a glance, the class trend and three filtering numbers. -->
        <section class="dz-hero" aria-label="昨日汇总">
          <div class="dz-hero-main">
            <div>
              <div class="dz-kicker">{{ hero.kicker }}</div>
              <div class="dz-big" :class="{ 'dz-big--ok': hero.total > 0 && hero.done === hero.total }">
                <b>{{ hero.done }}</b><i>/ {{ hero.total }}</i><small>人</small>
              </div>
              <div class="dz-faces">
                <span v-for="face in hero.faces" :key="face.id" class="dz-face" :class="`s-${face.state}`" :title="`${face.name} · ${face.label}`">
                  <span class="dz-avatar">{{ face.name.slice(0, 1) }}</span>
                  <i v-if="face.state === 'done'" aria-hidden="true"><svg width="9" height="9" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="4" stroke-linecap="round" stroke-linejoin="round"><path d="m5 12 5 5 9-10"/></svg></i>
                  <i v-else-if="face.state === 'missed'" aria-hidden="true"><svg width="8" height="8" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="4" stroke-linecap="round"><path d="M6 6l12 12M18 6 6 18"/></svg></i>
                  <em>{{ face.name }}</em>
                </span>
              </div>
              <p class="dz-hero-note">
                <template v-if="hero.missed.length">
                  <b>{{ hero.missed.join('、') }}</b> {{ hero.missedText }}
                  <button type="button" class="text-link" @click="setFilter('missed')">只看{{ hero.missed.length > 1 ? '他们' : 'TA' }}</button>
                </template>
                <template v-else-if="hero.total">{{ hero.allDoneText }}</template>
                <template v-else>昨天没有需要完成的学生</template>
              </p>
            </div>
            <div class="dz-trend">
              <div class="dz-kicker">{{ hero.trendLabel }}</div>
              <div class="dz-trend-bars">
                <div v-for="day in hero.trend" :key="day.date" class="dz-tb" :class="{ 'is-today': day.today }" :title="`${day.date} ${day.done}/${day.total}`">
                  <b>{{ day.done }}</b>
                  <span class="dz-tb-track"><i :style="{ height: `${day.total ? Math.max(6, day.done / day.total * 100) : 0}%` }"></i></span>
                  <em>{{ day.today ? '今' : weekdayLabel(day.date) }}</em>
                </div>
              </div>
            </div>
          </div>
          <div class="dz-hero-stats">
            <component
              :is="stat.filter ? 'button' : 'div'"
              v-for="stat in hero.stats"
              :key="stat.label"
              :type="stat.filter ? 'button' : undefined"
              class="dz-stat"
              :class="[stat.tone ? `dz-stat--${stat.tone}` : '', { on: stat.filter && filter === stat.filter, 'dz-stat--static': !stat.filter }]"
              :aria-pressed="stat.filter ? filter === stat.filter : undefined"
              @click="stat.filter && setFilter(filter === stat.filter ? 'all' : stat.filter)"
            >
              <span class="dz-stat-label">{{ stat.label }}</span>
              <span class="dz-stat-value"><b>{{ stat.value }}</b><i v-if="stat.of !== undefined">/ {{ stat.of }}</i><small>{{ stat.unit }}</small></span>
              <span class="dz-stat-sub">{{ stat.sub }}</span>
            </component>
          </div>
        </section>

        <div class="dz-toolbar">
          <div class="dz-filters" role="group" aria-label="筛选">
            <button v-for="item in filters" :key="item.id" type="button" class="dz-filter" :class="{ on: filter === item.id }" :aria-pressed="filter === item.id" @click="setFilter(item.id)">
              {{ item.label }}<span>{{ item.count }}</span>
            </button>
          </div>
          <div class="dz-tools">
            <label class="dz-sort">
              <span>排序</span>
              <select v-model="sort" aria-label="排序方式">
                <option v-for="item in sorts" :key="item.id" :value="item.id">{{ item.label }}</option>
              </select>
              <svg width="11" height="11" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2.2" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true"><path d="m6 9 6 6 6-6"/></svg>
            </label>
            <button v-if="module === 'vocabulary'" type="button" class="dz-batch-btn" :class="{ on: selecting }" :aria-pressed="selecting" @click="toggleSelecting">
              {{ selecting ? '取消批量' : '批量设置' }}
            </button>
          </div>
        </div>

        <div class="roster" :class="{ 'roster--listen': module === 'listening' }">
          <div class="rr rr--head" aria-hidden="true">
            <span>学生</span>
            <span>提醒</span>
            <span class="wk-row"><span v-for="date in headDates" :key="date" class="wk"><em>{{ date === today ? '今' : weekdayLabel(date) }}</em></span></span>
            <span class="rr-nums">
              <template v-if="module === 'vocabulary'"><span class="rr-num">连续</span><span class="rr-num">已掌握</span><span class="rr-num">待复习</span><span class="rr-num">易错词</span><span class="rr-prog">范围进度</span></template>
              <template v-else><span class="rr-num">昨天</span><span class="rr-num">今天</span><span class="rr-num">近 7 天</span><span class="rr-num">本月</span></template>
            </span>
            <span></span>
          </div>

          <div
            v-for="entry in visible"
            :key="entry.id"
            class="rr"
            :class="{ 'is-picked': selecting && picked.includes(entry.id) }"
            role="button"
            tabindex="0"
            :aria-pressed="selecting ? picked.includes(entry.id) : undefined"
            :aria-label="selecting ? `选择 ${entry.name}` : `查看 ${entry.name}`"
            @click="activate(entry.id)"
            @keydown.enter.prevent="activate(entry.id)"
            @keydown.space.prevent="activate(entry.id)"
          >
            <div class="rr-who">
              <span v-if="selecting" class="rr-pick" aria-hidden="true"><svg width="11" height="11" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="3.5" stroke-linecap="round" stroke-linejoin="round"><path d="m5 12 5 5 9-10"/></svg></span>
              <span class="dz-avatar">{{ entry.name.slice(0, 1) }}</span>
              <span class="rr-name"><b>{{ entry.name }}</b><small>{{ entry.sub }}</small></span>
            </div>
            <div class="rr-flagcol">
              <span v-if="entry.flags.length" class="rr-flags">
                <span v-for="flag in entry.flags.slice(0, 2)" :key="flag.key" class="rr-flag" :class="`rr-flag--${flag.tone}`">{{ flag.label }}</span>
              </span>
              <span v-else class="rr-ok"><svg width="12" height="12" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="3" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true"><path d="m5 12 5 5 9-10"/></svg>正常</span>
            </div>

            <template v-if="entry.vocabulary">
              <div class="wk-row" :aria-label="`近 7 天：${entry.weekText}`">
                <span v-for="day in entry.week" :key="day.date" class="wk">
                  <span class="wk-dot" :class="`s-${day.state ?? 'unknown'}`" :title="`${day.date} ${day.label}`">
                    <svg v-if="day.state === 'checkedIn'" width="10" height="10" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="3.5" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true"><path d="m5 12 5 5 9-10"/></svg>
                  </span>
                  <em>{{ day.date === today ? '今' : weekdayLabel(day.date) }}</em>
                </span>
              </div>
              <div class="rr-nums">
                <span class="rr-num" :class="{ 'rr-num--ok': (entry.vocabulary.checkIns?.currentStreak ?? 0) >= 7 }"><b>{{ num(entry.vocabulary.checkIns?.currentStreak) }}<small>天</small></b><span>连续打卡</span></span>
                <span class="rr-num"><b>{{ num(entry.vocabulary.vocabularySize) }}<small>词</small></b><span>已掌握</span></span>
                <span class="rr-num" :class="{ 'rr-num--warn': isBacklog(entry.vocabulary) }"><b>{{ num(entry.vocabulary.dueReviews) }}<small>个</small></b><span>待复习</span></span>
                <span class="rr-num" :class="{ 'rr-num--bad': (entry.vocabulary.errorProne?.total ?? 0) >= MANY_ERRORS }"><b>{{ num(entry.vocabulary.errorProne?.total) }}<small>个</small></b><span>易错词</span></span>
                <span class="rr-prog">
                  <span class="rr-prog-label">范围进度</span>
                  <template v-if="entry.vocabulary.plan && planSegments(entry.vocabulary.plan).length && entry.vocabulary.progress">
                    <span class="rr-bar"><i :style="{ width: `${Math.min(100, entry.vocabulary.progress.learningProgress * 100)}%` }"></i></span>
                    <span class="rr-prog-text">{{ entry.vocabulary.progress.learnedWords }}/{{ entry.vocabulary.progress.totalWords }}</span>
                  </template>
                  <span v-else class="rr-prog-none">{{ progressNote(entry.vocabulary) }}</span>
                </span>
              </div>
            </template>

            <template v-else-if="entry.listening">
              <div class="wk-row wk-row--bars" :aria-label="`近 7 天：${entry.weekText}`">
                <span class="wb-line" aria-hidden="true"></span>
                <span v-for="day in entry.week" :key="day.date" class="wk" :title="`${day.date} ${day.label}`">
                  <span class="wb-track"><i :class="day.className" :style="{ height: `${day.height}%` }"></i></span>
                  <em>{{ day.date === today ? '今' : weekdayLabel(day.date) }}</em>
                </span>
              </div>
              <div class="rr-nums">
                <span class="rr-num" :class="entry.yesterdayClass"><b>{{ minutes(entry.listening, -1) }}<small>分</small></b><span>昨天</span></span>
                <span class="rr-num" :class="entry.todayClass"><b>{{ minutes(entry.listening, 0) }}<small>分</small></b><span>今天</span></span>
                <span class="rr-num"><b>{{ entry.listening.available ? weekPasses(entry.listening) : '—' }}<small>天</small></b><span>近 7 天达标</span></span>
                <span class="rr-num"><b>{{ num(entry.listening.monthCheckIns) }}<small>天</small></b><span>本月达标</span></span>
              </div>
            </template>

            <div class="rr-go">
              <button
                v-if="entry.vocabulary && !selecting"
                type="button"
                class="rr-edit"
                :aria-label="`${entry.name}的生词本`"
                @click.stop="openDrawer(entry.id, 'notebook')"
                @keydown.stop
              >生词本</button>
              <button
                v-if="entry.vocabulary?.available && !selecting"
                type="button"
                class="rr-edit"
                @click.stop="adjust(entry.id)"
                @keydown.stop
              >{{ entry.vocabulary.plan ? '调整' : '开启' }}</button>
              <svg v-if="!selecting" width="15" height="15" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true"><path d="m9 6 6 6-6 6"/></svg>
            </div>
          </div>

          <div v-if="!visible.length" class="dz-empty">
            <h3>没有符合条件的学生</h3>
            <button type="button" class="text-link" @click="setFilter('all')">查看全部</button>
          </div>

          <div v-if="selecting" class="dz-batch" role="region" aria-label="批量设置">
            <span>已选 <b>{{ picked.length }}</b> 人</span>
            <button type="button" class="text-link" @click="pickAll">{{ allPicked ? '取消全选' : '全选当前' }}</button>
            <button type="button" class="dz-primary" :disabled="!picked.length" @click="openBatch">统一设置</button>
          </div>
        </div>

        <section v-if="module === 'vocabulary'" class="dz-common" aria-label="班级共性易错词">
          <div class="dz-sec-head">
            <h3>班级共性易错词</h3>
            <span>2 名及以上学生同时易错 · 共 {{ commonWords.length }} 个</span>
          </div>
          <div v-if="commonWords.length" class="dz-common-grid">
            <article v-for="word in commonWords.slice(0, 9)" :key="word.key" class="dz-word">
              <div class="dz-word-top"><b lang="en">{{ word.word }}</b><span class="dz-word-n">{{ word.studentIds.length }}<small> 人</small></span></div>
              <p>{{ word.meaning }}</p>
              <div class="dz-word-meter" aria-hidden="true"><i v-for="index in 10" :key="index" :class="{ on: index <= Math.round(word.studentIds.length / errorReadCount * 10) }"></i></div>
              <small>{{ word.studentIds.map(nameOf).join('、') }}</small>
            </article>
          </div>
          <p v-else class="dz-state">暂时没有多名学生同时易错的词。</p>
        </section>

        <p class="dz-foot">
          <template v-if="module === 'vocabulary'">“完成”沿用学生的打卡口径：连续打卡跳过无安排的日子，今天还没完成不算中断；“复习积压”指全部到期复习不少于每组词数的 {{ BACKLOG_GROUPS }} 倍；共性易错词取每名学生最多 20 个易错词义。提醒只用于排序和查看，不写入学习记录。</template>
          <template v-else>每天有效收听严格超过 10 分钟才算达标（虚线为 10 分钟）。开始记录之前的日子不计入。教师只能查看，不能修改收听记录。</template>
        </p>
      </template>
    </template>

    <BaseDrawer :visible="!!drawerEntry" max-width="760px" drawer-class="daily-student-drawer" @close="closeDrawer">
      <template #header>
        <div v-if="drawerEntry" class="sd-head">
          <span class="dz-avatar dz-avatar--lg">{{ drawerEntry.name.slice(0, 1) }}</span>
          <div class="sd-title">
            <b>{{ drawerEntry.name }}</b>
            <small>{{ module === 'vocabulary' ? '背单词' : '听课文' }}<template v-if="drawerEntry.sub"> · {{ drawerEntry.sub }}</template></small>
          </div>
          <div class="sd-nav">
            <button type="button" aria-label="上一位学生" :disabled="drawerIndex <= 0" @click="stepDrawer(-1)">‹</button>
            <span>{{ drawerIndex + 1 }} / {{ visible.length }}</span>
            <button type="button" aria-label="下一位学生" :disabled="drawerIndex >= visible.length - 1" @click="stepDrawer(1)">›</button>
            <CloseButton @click="closeDrawer" />
          </div>
        </div>
      </template>
      <div v-if="drawerEntry" class="sd-body">
        <span v-if="drawerEntry.flags.length" class="rr-flags">
          <span v-for="flag in drawerEntry.flags" :key="flag.key" class="rr-flag" :class="`rr-flag--${flag.tone}`">{{ flag.label }}</span>
        </span>
        <template v-if="module === 'vocabulary'">
          <nav class="sd-tabs" role="tablist" aria-label="学生详情">
            <button v-for="tab in drawerTabs" :key="tab.id" type="button" role="tab" class="dz-tab" :class="{ on: drawerView === tab.id }" :aria-selected="drawerView === tab.id" @click="drawerView = tab.id"><b>{{ tab.label }}</b></button>
          </nav>
          <VocabularyNotebook v-if="drawerView === 'notebook'" :key="`notebook-${drawerEntry.id}`" :student-id="drawerEntry.id" :fetcher="apiFetch" teacher />
          <template v-else>
            <VocabularyCheckInMonth v-if="drawerEntry.vocabulary?.checkIns || drawerEntry.vocabulary?.available" :student-id="drawerEntry.id" :today="drawerEntry.vocabulary.checkIns?.today ?? drawerEntry.vocabulary.localDate ?? today" />
            <RecordList :key="drawerEntry.id" class="sd-overview" category="homework" embedded view-mode="vocabulary" />
          </template>
        </template>
        <ListeningCalendar v-else :student-id="drawerEntry.id" :fetcher="apiFetch" teacher />
      </div>
    </BaseDrawer>

    <CreateTaskModal
      :visible="createTarget !== null"
      initial-task-type="vocabulary"
      :initial-student-ids="createTarget ?? []"
      update-existing
      @close="closeCreate"
      @created="reload"
    />
  </section>
</template>

<script setup lang="ts">
import { ref, computed, watch } from 'vue'
import BaseDrawer from '@shared/components/data/BaseDrawer.vue'
import CloseButton from '@shared/components/common/CloseButton.vue'
import ListeningCalendar from '@shared/components/data/ListeningCalendar.vue'
import { useAuth } from '@/composables/useAuth'
import { useDailyRoster } from '@/composables/useDailyRoster'
import { planSegments } from '@/composables/useVocabulary'
import type { ListeningRosterRow, VocabularyRosterRow } from '@/types/dailyRoster'
import {
  BACKLOG_GROUPS, MANY_ERRORS, LISTEN_PASS_MS, LISTENING_FILTERS, LISTENING_SORTS, VOCABULARY_FILTERS, VOCABULARY_SORTS,
  checkInState, commonErrorWords, isBacklog, listenedMinutes, listeningDay, listeningFlags, listeningSortValue, listeningTrend,
  matchesListeningFilter, matchesVocabularyFilter, recentDates, shiftDate, silentWeek, vocabularyFlags, vocabularySortValue,
  vocabularyTrend, weekdayLabel, weekPasses, type RosterFlag, type TrendDay,
} from '@/utils/dailyRoster'
import CreateTaskModal from './CreateTaskModal.vue'
import RecordList from './RecordList.vue'
import VocabularyCheckInMonth from './VocabularyCheckInMonth.vue'
import VocabularyNotebook from '@shared/components/data/VocabularyNotebook.vue'

type Module = 'vocabulary' | 'listening'
interface WeekDay { date: string; state?: string | null; label: string; className?: string; height?: number }
interface Entry {
  id: string
  name: string
  sub: string
  flags: RosterFlag[]
  week: WeekDay[]
  weekText: string
  vocabulary?: VocabularyRosterRow
  listening?: ListeningRosterRow
  yesterdayClass?: string
  todayClass?: string
}
interface Stat { label: string; value: number | string; of?: number; unit: string; sub: string; filter?: string; tone?: 'warn' | 'bad' }

const { students, selectStudent, apiFetch } = useAuth()
const module = ref<Module>('vocabulary')
// Read only the visible module; opening Daily must not fan out both full class rosters.
const vocabulary = useDailyRoster<VocabularyRosterRow>('/api/admin/vocabulary/roster', computed(() => module.value === 'vocabulary'))
const listening = useDailyRoster<ListeningRosterRow>('/api/admin/textbook-audio/roster', computed(() => module.value === 'listening'))
const roster = computed(() => module.value === 'vocabulary' ? vocabulary : listening)
const hasEnglish = vocabulary.hasEnglish
const error = computed(() => roster.value.error.value)
const loading = computed(() => roster.value.loading.value)
const hasRows = computed(() => roster.value.rows.value !== null)
const reload = () => roster.value.load()

const filter = ref<string>('all')
const sort = ref<string>('attention')
const selecting = ref(false)
const picked = ref<string[]>([])
const drawerId = ref<string | null>(null)
const createTarget = ref<string[] | null>(null)

const STATE_LABELS: Record<string, string> = { checkedIn: '已完成', missed: '未完成', noPlan: '无安排', pending: '今天待完成', future: '未到日期' }
const studentOf = (id: string) => students.value.find(student => student.id === id)
const nameOf = (id: string) => studentOf(id)?.name || '学生'
const num = (value: number | undefined | null) => value === undefined || value === null ? '—' : value

const today = computed(() => {
  if (module.value === 'vocabulary') {
    const row = vocabulary.rows.value?.find(item => item.checkIns || item.localDate)
    return row?.checkIns?.today ?? row?.localDate ?? ''
  }
  return listening.rows.value?.find(item => item.today)?.today ?? ''
})
const headDates = computed(() => today.value ? recentDates(today.value) : [])
const asOf = computed(() => {
  if (!today.value) return ''
  const [y, m, d] = today.value.split('-').map(Number)
  return `${y}年${m}月${d}日 · 周${weekdayLabel(today.value)}`
})

const vocabularyEntry = (row: VocabularyRosterRow): Entry => {
  const student = studentOf(row.studentId)
  const week = headDates.value.map(date => {
    const state = checkInState(row, date)
    return { date, state, label: state ? STATE_LABELS[state] : '未读取' }
  })
  return {
    id: row.studentId,
    name: student?.name || '学生',
    sub: !row.available ? row.checkIns ? '概览暂不可用 · 打卡记录已读取' : '暂时无法读取' : row.plan ? `每组 ${row.plan.dailyNewWords} 词 · ${row.plan.controller === 'Teacher' ? '教师安排' : '学生自控'}${planSegments(row.plan).length ? '' : ' · 未设置词书'}` : '还没有学习设置',
    flags: vocabularyFlags(row),
    week,
    weekText: week.map(day => `${day.date} ${day.label}`).join('，'),
    vocabulary: row,
  }
}
const listeningEntry = (row: ListeningRosterRow): Entry => {
  const student = studentOf(row.studentId)
  const week = headDates.value.map(date => {
    const day = listeningDay(row, date)
    const ms = day?.listenedMs ?? null
    return {
      date,
      label: ms === null ? '未开始记录' : `${Math.floor(ms / 60000)} 分钟${day?.completed ? ' · 达标' : ''}`,
      className: day?.completed ? 's-checkedIn' : ms ? 's-short' : '',
      // The dashed line sits at ten minutes, two thirds up the track.
      height: ms === null ? 0 : Math.min(100, ms / LISTEN_PASS_MS * 66),
    }
  })
  const dayClass = (offset: number) => {
    if (!row.today) return ''
    const day = listeningDay(row, shiftDate(row.today, offset))
    return day?.completed ? 'rr-num--ok' : day && day.listenedMs !== null && offset < 0 ? 'rr-num--warn' : ''
  }
  return {
    id: row.studentId,
    name: student?.name || '学生',
    sub: !row.available ? '暂时无法读取' : silentWeek(row) ? '最近一周没有收听记录' : student?.gradeName || student?.grade || '听课文',
    flags: listeningFlags(row),
    week,
    weekText: week.map(day => `${day.date} ${day.label}`).join('，'),
    listening: row,
    yesterdayClass: dayClass(-1),
    todayClass: dayClass(0),
  }
}

const entries = computed<Entry[]>(() => module.value === 'vocabulary'
  ? (vocabulary.rows.value ?? []).map(vocabularyEntry)
  : (listening.rows.value ?? []).map(listeningEntry))

const matches = (entry: Entry, id: string) => entry.vocabulary
  ? matchesVocabularyFilter(entry.vocabulary, id as never)
  : matchesListeningFilter(entry.listening!, id as never)
const sortValue = (entry: Entry) => entry.vocabulary
  ? vocabularySortValue(entry.vocabulary, sort.value as never)
  : listeningSortValue(entry.listening!, sort.value as never)
const visible = computed(() => entries.value.filter(entry => matches(entry, filter.value))
  .sort((a, b) => sort.value === 'name' ? a.name.localeCompare(b.name, 'zh') : sortValue(b) - sortValue(a) || a.name.localeCompare(b.name, 'zh')))
const filters = computed(() => (module.value === 'vocabulary' ? VOCABULARY_FILTERS : LISTENING_FILTERS)
  .map(item => ({ ...item, count: entries.value.filter(entry => matches(entry, item.id)).length })))
const sorts = computed(() => module.value === 'vocabulary' ? VOCABULARY_SORTS : LISTENING_SORTS)

const hero = computed(() => {
  const yesterday = today.value ? shiftDate(today.value, -1) : ''
  if (module.value === 'vocabulary') {
    const rows = vocabulary.rows.value ?? []
    const faces = entries.value.map(entry => {
      const state = entry.vocabulary ? checkInState(entry.vocabulary, yesterday) : null
      const face = state === 'checkedIn' ? 'done' : state === 'missed' ? 'missed' : state === 'noPlan' ? 'idle' : 'unknown'
      return { id: entry.id, name: entry.name, state: face, label: state ? STATE_LABELS[state] : '未读取' }
    })
    const trend: TrendDay[] = today.value ? vocabularyTrend(rows, today.value) : []
    const todayDone = rows.filter(row => checkInState(row, today.value) === 'checkedIn').length
    const todayDue = rows.filter(row => ['checkedIn', 'pending'].includes(checkInState(row, today.value) ?? '')).length
    const backlog = rows.filter(row => row.available && isBacklog(row)).length
    const unset = rows.filter(row => row.available && !row.plan).length
    const stats: Stat[] = [
      { label: '今天已完成', value: todayDone, of: todayDue, unit: '人', sub: todayDue - todayDone > 0 ? `还有 ${todayDue - todayDone} 人没完成` : '今天的都完成了', filter: 'today' },
      { label: '复习积压', value: backlog, unit: '人', sub: `到期复习 ≥ 每组 ${BACKLOG_GROUPS} 倍`, filter: 'backlog', tone: backlog ? 'warn' : undefined },
      { label: '未设置', value: unset, unit: '人', sub: unset ? '点开后可直接开启' : '每人都有学习设置', filter: 'unset', tone: unset ? 'bad' : undefined },
    ]
    return {
      kicker: '昨天完成背单词', faces, trend, stats, trendLabel: '近 7 天完成人数',
      done: faces.filter(face => face.state === 'done').length,
      total: faces.filter(face => face.state === 'done' || face.state === 'missed').length,
      missed: faces.filter(face => face.state === 'missed').map(face => face.name),
      missedText: '昨天没有完成', allDoneText: '昨天需要完成的学生都完成了',
    }
  }
  const rows = listening.rows.value ?? []
  const faces = entries.value.map(entry => {
    const day = entry.listening ? listeningDay(entry.listening, yesterday) : null
    const face = day?.completed ? 'done' : day && day.listenedMs !== null ? 'missed' : day ? 'idle' : 'unknown'
    return { id: entry.id, name: entry.name, state: face, label: day?.completed ? '达标' : day && day.listenedMs !== null ? '未达标' : '未开始记录' }
  })
  const tracked = rows.flatMap(row => row.today ? recentDates(row.today).map(date => listeningDay(row, date)).filter(day => day && day.listenedMs !== null) : [])
  const average = tracked.length ? Math.round(tracked.reduce((sum, day) => sum + (day!.listenedMs ?? 0), 0) / tracked.length / 60000) : 0
  const todayDone = rows.filter(row => row.today && listeningDay(row, row.today)?.completed).length
  const silent = rows.filter(silentWeek).length
  const stats: Stat[] = [
    { label: '今天已达标', value: todayDone, of: rows.filter(row => row.available).length, unit: '人', sub: '有效收听超过 10 分钟', filter: 'today' },
    { label: '近 7 天没听', value: silent, unit: '人', sub: silent ? '一周都没有收听记录' : '每人最近都听过', filter: 'silent', tone: silent ? 'bad' : undefined },
    { label: '人均每天', value: average, unit: '分钟', sub: '近 7 天已记录的日子' },
  ]
  return {
    kicker: '昨天听课文达标', faces, stats, trendLabel: '近 7 天达标人数',
    trend: today.value ? listeningTrend(rows, today.value) : [],
    done: faces.filter(face => face.state === 'done').length,
    total: faces.filter(face => face.state === 'done' || face.state === 'missed').length,
    missed: faces.filter(face => face.state === 'missed').map(face => face.name),
    missedText: '昨天没听够 10 分钟', allDoneText: '昨天每人都听够了 10 分钟',
  }
})

const yesterdaySummary = (rows: { done: number; total: number } | null) => rows && rows.total ? `昨天 ${rows.done}/${rows.total}` : ''
const tabs = computed(() => {
  const vocabularyDay = vocabulary.rows.value && today.value ? vocabularyTrend(vocabulary.rows.value, today.value)[5] ?? null : null
  const listeningRows = listening.rows.value
  const listeningToday = listeningRows?.find(row => row.today)?.today
  const listeningDayTrend = listeningRows && listeningToday ? listeningTrend(listeningRows, listeningToday)[5] ?? null : null
  return [
    { id: 'vocabulary' as const, label: '背单词', summary: yesterdaySummary(vocabularyDay) },
    { id: 'listening' as const, label: '听课文', summary: yesterdaySummary(listeningDayTrend) },
  ]
})

const commonWords = computed(() => commonErrorWords(vocabulary.rows.value ?? []))
const errorReadCount = computed(() => Math.max(1, (vocabulary.rows.value ?? []).filter(row => row.errorProne).length))

const progressNote = (row: VocabularyRosterRow) => {
  if (!row.available) return '—'
  if (!row.plan) return '未设置'
  if (!planSegments(row.plan).length) return '未设置词书'
  return '进度暂不可用'
}
const minutes = (row: ListeningRosterRow, offset: number) => row.today ? num(listenedMinutes(row, shiftDate(row.today, offset))) : '—'

const setModule = (id: Module) => {
  if (module.value === id) return
  module.value = id
  filter.value = 'all'
  sort.value = 'attention'
  selecting.value = false
  picked.value = []
}
const setFilter = (id: string) => { filter.value = id }
const toggleSelecting = () => { selecting.value = !selecting.value; picked.value = [] }
const allPicked = computed(() => visible.value.length > 0 && visible.value.every(entry => picked.value.includes(entry.id)))
const pickAll = () => { picked.value = allPicked.value ? [] : visible.value.map(entry => entry.id) }
const activate = (id: string) => {
  if (!selecting.value) { openDrawer(id); return }
  picked.value = picked.value.includes(id) ? picked.value.filter(item => item !== id) : [...picked.value, id]
}
const openBatch = () => { if (picked.value.length) createTarget.value = picked.value.slice() }
const closeCreate = () => {
  createTarget.value = null
  selecting.value = false
  picked.value = []
}
// 开启、调整与批量设置共用同一个设置表单；已有设置的学生从当前设置开始修改。
const adjust = (id: string) => { createTarget.value = [id] }

// The drawer reuses the per-student vocabulary view, which follows the current student.
const drawerEntry = computed(() => entries.value.find(entry => entry.id === drawerId.value) ?? null)
const drawerIndex = computed(() => visible.value.findIndex(entry => entry.id === drawerId.value))
// The row's 生词本 button opens the drawer on the notebook; stepping keeps the current view.
type DrawerView = 'overview' | 'notebook'
const drawerTabs: { id: DrawerView; label: string }[] = [{ id: 'overview', label: '学习概览' }, { id: 'notebook', label: '生词本' }]
const drawerView = ref<DrawerView>('overview')
const openDrawer = (id: string, view?: DrawerView) => {
  const student = studentOf(id)
  if (module.value === 'vocabulary' && student) selectStudent(student)
  if (view) drawerView.value = view
  else if (!drawerId.value) drawerView.value = 'overview'
  drawerId.value = id
}
const stepDrawer = (step: number) => {
  const next = visible.value[drawerIndex.value + step]
  if (next) openDrawer(next.id)
}
const closeDrawer = () => {
  const changed = module.value === 'vocabulary'
  drawerId.value = null
  if (changed) void reload()
}
watch(module, () => { drawerId.value = null })
</script>

<style scoped>
.daily-board { color: var(--color-text-primary); }
.text-link { padding: 0; border: 0; background: none; font: inherit; color: var(--color-brand); text-decoration: underline; text-underline-offset: 3px; cursor: pointer; }
.dz-state { margin: 12px 0; font-size: 13px; color: var(--color-text-tertiary); }
.dz-error { display: flex; flex-wrap: wrap; align-items: center; gap: 8px; margin-bottom: 14px; padding: 10px 12px; border: 1px solid var(--color-accent-red-border); border-radius: var(--radius-md); background: var(--color-accent-red-bg); color: var(--color-accent-red); font-size: 13px; }
.dz-error button { padding: 4px 10px; border: 1px solid currentColor; border-radius: var(--radius-full); background: transparent; color: inherit; font: inherit; font-size: 12px; cursor: pointer; }

.dz-avatar { display: inline-grid; place-items: center; flex: none; width: 34px; height: 34px; border-radius: 50%; background: var(--color-accent-green-bg); color: var(--color-brand); font-family: var(--font-display); font-size: 14px; font-weight: 600; }
.dz-avatar--lg { width: 44px; height: 44px; font-size: 18px; }

/* module tabs */
.dz-tabs { display: flex; align-items: flex-end; gap: 26px; margin: 12px 0 18px; border-bottom: 1px solid var(--color-border); }
.dz-tab { position: relative; display: inline-flex; align-items: center; gap: 7px; padding: 8px 2px 12px; border: 0; background: none; font: inherit; color: var(--color-text-tertiary); cursor: pointer; white-space: nowrap; }
.dz-tab b { font-family: var(--font-display); font-size: 18px; font-weight: 600; letter-spacing: .02em; }
.dz-tab small { font-family: var(--font-mono); font-size: 11px; color: var(--color-text-muted); }
.dz-tab:hover { color: var(--color-text-secondary); }
.dz-tab.on { color: var(--color-text-primary); }
.dz-tab.on small { color: var(--color-brand); }
.dz-tab.on::after { content: ""; position: absolute; left: 0; right: 0; bottom: -1px; height: 2px; border-radius: 2px; background: var(--color-brand); }
.dz-tab:focus-visible { outline: 2px solid var(--color-brand); outline-offset: 2px; }
.dz-asof { margin-left: auto; padding-bottom: 13px; font-size: 12px; color: var(--color-text-tertiary); white-space: nowrap; }

/* summary band */
.dz-hero { display: grid; grid-template-columns: minmax(0, 1fr); margin-bottom: 24px; border: 1px solid var(--color-border); border-radius: var(--radius-lg); background: var(--color-surface-elevated); box-shadow: var(--shadow-rest); overflow: hidden; }
.dz-hero-main { display: grid; grid-template-columns: minmax(0, 1fr); gap: 18px; padding: 20px 22px 18px; background: radial-gradient(520px 260px at -6% -20%, var(--color-accent-green-bg), transparent 70%); }
.dz-kicker { font-size: 12.5px; color: var(--color-text-secondary); letter-spacing: .04em; }
.dz-big { display: flex; align-items: baseline; gap: 6px; margin-top: 6px; font-family: var(--font-display); }
.dz-big b { font-size: 54px; line-height: .95; font-weight: 600; letter-spacing: -.03em; }
.dz-big--ok b { color: var(--color-accent-green); }
.dz-big i { font-style: normal; font-size: 22px; color: var(--color-text-tertiary); }
.dz-big small { font-family: var(--font-sans); font-size: 13px; color: var(--color-text-tertiary); margin-left: 2px; }
.dz-faces { display: flex; flex-wrap: wrap; gap: 10px 14px; margin-top: 16px; }
.dz-face { position: relative; display: flex; flex-direction: column; align-items: center; gap: 4px; }
.dz-face i { position: absolute; top: 22px; left: 22px; display: grid; place-items: center; width: 16px; height: 16px; border-radius: 50%; color: var(--paper-high); box-shadow: 0 0 0 2px var(--color-surface-elevated); }
.dz-face.s-done i { background: var(--color-accent-green); }
.dz-face.s-missed i { background: var(--color-accent-red); }
.dz-face.s-missed .dz-avatar { box-shadow: 0 0 0 2px var(--color-surface-elevated), 0 0 0 3.5px var(--color-accent-red-border); }
.dz-face.s-idle .dz-avatar, .dz-face.s-unknown .dz-avatar { opacity: .45; }
.dz-face em { max-width: 4.5em; overflow: hidden; text-overflow: ellipsis; white-space: nowrap; font-style: normal; font-size: 10.5px; color: var(--color-text-tertiary); }
.dz-hero-note { margin: 14px 0 0; font-size: 13px; line-height: 1.6; color: var(--color-text-secondary); }
.dz-hero-note b { color: var(--color-accent-red); font-weight: 600; }
.dz-hero-note .text-link { margin-left: 4px; font-size: 12.5px; }
.dz-trend { display: flex; flex-direction: column; gap: 10px; min-width: 0; }
.dz-trend-bars { display: grid; grid-template-columns: repeat(7, minmax(0, 1fr)); gap: 8px; max-width: 320px; }
.dz-tb { display: flex; flex-direction: column; align-items: center; gap: 5px; }
.dz-tb b { font-family: var(--font-display); font-size: 13px; font-weight: 600; color: var(--color-text-secondary); }
.dz-tb-track { display: flex; align-items: flex-end; width: 100%; max-width: 22px; height: 36px; border-radius: 5px; background: var(--color-surface-subtle); overflow: hidden; }
.dz-tb-track i { display: block; width: 100%; border-radius: 5px 5px 0 0; background: var(--color-brand-lighter); }
.dz-tb em { font-style: normal; font-size: 10.5px; color: var(--color-text-muted); }
.dz-tb.is-today b, .dz-tb.is-today em { color: var(--color-brand); font-weight: 600; }
.dz-tb.is-today .dz-tb-track i { background: repeating-linear-gradient(135deg, var(--color-brand) 0 4px, var(--color-brand-lighter) 4px 8px); }
.dz-hero-stats { display: grid; grid-template-columns: repeat(3, minmax(0, 1fr)); border-top: 1px solid var(--color-border); background: var(--color-surface); }
.dz-stat { position: relative; display: flex; flex-direction: column; gap: 2px; min-width: 0; padding: 14px 16px; border: 0; background: transparent; font: inherit; color: var(--color-text-primary); text-align: left; cursor: pointer; transition: background .2s var(--ease-out-quart); }
.dz-stat + .dz-stat { border-left: 1px solid var(--color-border); }
.dz-stat:hover { background: var(--color-surface-elevated); }
.dz-stat--static { cursor: default; }
.dz-stat--static:hover { background: transparent; }
.dz-stat.on { background: var(--color-accent-green-bg); }
.dz-stat.on::after { content: ""; position: absolute; left: 16px; right: 16px; bottom: 0; height: 2px; background: var(--color-brand); }
.dz-stat:focus-visible { outline: 2px solid var(--color-brand); outline-offset: -2px; }
.dz-stat-label { font-size: 12px; color: var(--color-text-tertiary); }
.dz-stat-value { display: flex; align-items: baseline; gap: 3px; font-family: var(--font-display); }
.dz-stat-value b { font-size: 26px; line-height: 1.1; font-weight: 600; }
.dz-stat-value i { font-style: normal; font-size: 14px; color: var(--color-text-tertiary); }
.dz-stat-value small { font-family: var(--font-sans); font-size: 12px; color: var(--color-text-tertiary); margin-left: 2px; }
.dz-stat--warn b { color: var(--color-accent-yellow); }
.dz-stat--bad b { color: var(--color-accent-red); }
.dz-stat-sub { font-size: 11.5px; color: var(--color-text-tertiary); white-space: nowrap; overflow: hidden; text-overflow: ellipsis; }

/* toolbar */
.dz-toolbar { display: flex; flex-wrap: wrap; align-items: center; gap: 10px 12px; margin-bottom: 12px; }
.dz-filters { display: flex; gap: 2px; min-width: 0; overflow-x: auto; scrollbar-width: none; }
.dz-filter { display: inline-flex; flex: none; align-items: center; gap: 6px; height: 32px; padding: 0 12px; border: 0; border-radius: var(--radius-full); background: transparent; font: inherit; font-size: 13px; color: var(--color-text-secondary); white-space: nowrap; cursor: pointer; }
.dz-filter span { font-family: var(--font-mono); font-size: 11px; color: var(--color-text-muted); }
.dz-filter:hover { background: var(--color-surface-subtle); }
.dz-filter.on { background: var(--color-brand); color: var(--paper-high); }
.dz-filter.on span { color: var(--paper-high); opacity: .75; }
.dz-tools { display: flex; align-items: center; gap: 8px; margin-left: auto; }
.dz-sort, .dz-batch-btn { position: relative; display: inline-flex; align-items: center; gap: 6px; height: 32px; padding: 0 12px; border: 1px solid var(--color-border); border-radius: var(--radius-full); background: var(--color-surface-elevated); font: inherit; font-size: 12.5px; color: var(--color-text-secondary); white-space: nowrap; }
.dz-sort span { color: var(--color-text-tertiary); }
.dz-sort select { appearance: none; -webkit-appearance: none; border: 0; background: transparent; font: inherit; color: var(--color-text-primary); padding: 0 16px 0 0; cursor: pointer; }
.dz-sort select:focus-visible { outline: none; }
.dz-sort:focus-within { border-color: var(--color-brand); }
.dz-sort svg { position: absolute; right: 11px; color: var(--color-text-tertiary); pointer-events: none; }
.dz-batch-btn { cursor: pointer; }
.dz-batch-btn:hover { border-color: var(--color-border-hover); }
.dz-batch-btn.on { border-color: var(--color-accent-green-border); background: var(--color-accent-green-bg); color: var(--color-brand); }

/* roster: cards below 1280px, a table above */
.roster { display: grid; grid-template-columns: minmax(0, 1fr); gap: 10px; }
.rr { display: grid; grid-template-columns: minmax(0, 1fr) auto; gap: 12px; min-width: 0; padding: 14px 16px; border: 1px solid var(--color-border); border-radius: var(--radius-md); background: var(--color-surface-elevated); box-shadow: var(--shadow-rest); cursor: pointer; transition: border-color .2s var(--ease-out-quart), background .2s var(--ease-out-quart); }
.rr:hover { border-color: var(--color-border-hover); }
.rr:focus-visible { outline: 2px solid var(--color-brand); outline-offset: 2px; }
.rr > * { grid-column: 1 / -1; min-width: 0; }
.rr > .rr-who { grid-column: 1; grid-row: 1; }
.rr > .rr-go { grid-column: 2; grid-row: 1; }
.rr--head { display: none; }
.rr-who { display: flex; align-items: center; gap: 10px; }
.rr-name { min-width: 0; display: flex; flex-direction: column; gap: 1px; }
.rr-name b { font-size: 15px; font-weight: 600; }
.rr-name small { font-size: 11.5px; color: var(--color-text-tertiary); white-space: nowrap; overflow: hidden; text-overflow: ellipsis; }
.rr-flagcol { margin-top: -4px; }
.rr-flagcol:not(:has(.rr-flags)) { display: none; }
.rr-flags { display: flex; flex-wrap: wrap; gap: 4px; }
.rr-flag { display: inline-flex; align-items: center; height: 20px; padding: 0 8px; border-radius: var(--radius-full); font-size: 11px; font-weight: 600; white-space: nowrap; }
.rr-flag--bad { background: var(--color-accent-red-bg); color: var(--color-accent-red); }
.rr-flag--warn { background: var(--color-accent-yellow-bg); color: var(--color-accent-yellow); }
.rr-ok { display: inline-flex; align-items: center; gap: 4px; font-size: 12px; color: var(--color-accent-green); }
.rr-go { display: flex; align-items: center; gap: 4px; color: var(--color-text-muted); }
.rr-edit { height: 28px; padding: 0 11px; border: 1px solid var(--color-border); border-radius: var(--radius-full); background: var(--color-surface-elevated); font: inherit; font-size: 12.5px; font-weight: 600; color: var(--color-brand); cursor: pointer; }
.rr-edit:hover { border-color: var(--color-accent-green-border); background: var(--color-accent-green-bg); }
.rr-nums { display: grid; grid-template-columns: repeat(4, minmax(0, 1fr)); gap: 10px 8px; padding-top: 12px; border-top: 1px dashed var(--color-border); }
.rr-num { display: flex; flex-direction: column; gap: 1px; min-width: 0; }
.rr-num b { font-family: var(--font-display); font-size: 20px; font-weight: 600; line-height: 1.1; white-space: nowrap; font-variant-numeric: tabular-nums; }
.rr-num b small { font-family: var(--font-sans); font-size: 10.5px; font-weight: 400; color: var(--color-text-tertiary); margin-left: 2px; }
.rr-num > span { font-size: 11px; color: var(--color-text-tertiary); }
.rr-num--ok b { color: var(--color-accent-green); }
.rr-num--warn b { color: var(--color-accent-yellow); }
.rr-num--bad b { color: var(--color-accent-red); }
.rr-prog { grid-column: 1 / -1; display: flex; align-items: center; gap: 10px; min-width: 0; }
.rr-prog-label { font-size: 11px; color: var(--color-text-tertiary); flex: none; }
.rr-bar { flex: 1; height: 4px; min-width: 40px; border-radius: 2px; background: var(--color-surface-subtle); overflow: hidden; }
.rr-bar i { display: block; height: 100%; border-radius: inherit; background: var(--color-brand); }
.rr-prog-text { font-family: var(--font-mono); font-size: 11px; color: var(--color-text-secondary); white-space: nowrap; }
.rr-prog-none { font-size: 11.5px; color: var(--color-text-tertiary); }
.rr-pick { display: grid; place-items: center; width: 20px; height: 20px; border-radius: 6px; border: 1.5px solid var(--color-border-hover); color: transparent; flex: none; background: var(--color-surface-elevated); }
.rr.is-picked { border-color: var(--color-brand); background: var(--color-accent-green-bg); }
.rr.is-picked .rr-pick { background: var(--color-brand); border-color: var(--color-brand); color: var(--paper-high); }
.dz-batch { position: sticky; bottom: 76px; z-index: 5; display: flex; flex-wrap: wrap; align-items: center; gap: 12px; margin-top: 12px; padding: 10px 12px 10px 16px; border: 1px solid var(--color-accent-green-border); border-radius: var(--radius-md); background: var(--color-surface-elevated); box-shadow: var(--shadow-elevated); font-size: 13px; }
.dz-batch b { font-family: var(--font-display); font-size: 17px; color: var(--color-brand); }
.dz-primary { margin-left: auto; height: 34px; padding: 0 16px; border: 1px solid var(--color-brand); border-radius: var(--radius-sm); background: var(--color-brand); color: var(--paper-high); font: inherit; font-size: 13px; font-weight: 600; cursor: pointer; }
.dz-primary:disabled { opacity: .5; cursor: default; }

/* last seven days */
.wk-row { position: relative; display: grid; grid-template-columns: repeat(7, minmax(0, 1fr)); max-width: 270px; gap: 4px; }
.wk { display: flex; flex-direction: column; align-items: center; gap: 4px; }
.wk em { font-style: normal; font-size: 10px; line-height: 1; color: var(--color-text-muted); }
.wk:last-child em { color: var(--color-brand); font-weight: 600; }
.wk-dot { display: grid; place-items: center; width: 20px; height: 20px; border-radius: 50%; background: var(--color-surface-subtle); color: var(--paper-high); }
.wk-dot.s-checkedIn { background: var(--color-accent-green); }
.wk-dot.s-missed { background: var(--color-accent-red-bg); box-shadow: inset 0 0 0 1.5px var(--color-accent-red-border); }
.wk-dot.s-pending { background: var(--color-surface-elevated); box-shadow: inset 0 0 0 1.5px var(--color-brand); }
.wk-dot.s-noPlan, .wk-dot.s-future { background: transparent; box-shadow: inset 0 0 0 1px var(--color-border); }
.wb-track { display: flex; align-items: flex-end; width: 12px; height: 28px; border-radius: 3px; background: var(--color-surface-subtle); overflow: hidden; }
.wb-track i { display: block; width: 100%; border-radius: 3px 3px 0 0; background: var(--color-border-hover); }
.wb-track i.s-checkedIn { background: var(--color-accent-green); }
.wb-track i.s-short { background: var(--color-accent-yellow); }
.wb-line { position: absolute; left: 0; right: 0; top: 9.5px; border-top: 1px dashed var(--color-text-muted); opacity: .6; pointer-events: none; z-index: 1; }

/* class-wide error-prone words */
.dz-common { margin-top: 32px; }
.dz-sec-head { display: flex; flex-wrap: wrap; align-items: baseline; gap: 4px 12px; margin-bottom: 12px; }
.dz-sec-head h3 { margin: 0; font-family: var(--font-display); font-size: 17px; font-weight: 600; }
.dz-sec-head span { font-size: 12px; color: var(--color-text-tertiary); }
.dz-common-grid { display: grid; grid-template-columns: minmax(0, 1fr); gap: 10px; }
.dz-word { display: flex; flex-direction: column; gap: 6px; padding: 14px 16px; border: 1px solid var(--color-border); border-radius: var(--radius-md); background: var(--color-surface-elevated); }
.dz-word-top { display: flex; align-items: baseline; justify-content: space-between; gap: 10px; }
.dz-word-top b { min-width: 0; overflow-wrap: anywhere; font-family: var(--font-sans); font-size: 20px; font-weight: 600; }
.dz-word-n { font-family: var(--font-display); font-size: 20px; font-weight: 600; color: var(--color-accent-red); white-space: nowrap; }
.dz-word-n small { font-family: var(--font-sans); font-size: 11.5px; font-weight: 400; color: var(--color-text-tertiary); }
.dz-word p { margin: 0; font-size: 12.5px; color: var(--color-text-secondary); }
.dz-word-meter { display: flex; gap: 3px; margin-top: 2px; }
.dz-word-meter i { flex: 1; height: 4px; border-radius: 2px; background: var(--color-surface-subtle); }
.dz-word-meter i.on { background: var(--color-accent-red); opacity: .7; }
.dz-word > small { font-size: 11px; color: var(--color-text-tertiary); }
.dz-foot { margin-top: 20px; font-size: 11.5px; line-height: 1.7; color: var(--color-text-tertiary); }
.dz-empty { grid-column: 1 / -1; padding: 40px 16px; text-align: center; color: var(--color-text-tertiary); }
.dz-empty h3 { margin: 0 0 4px; font-size: 15px; color: var(--color-text-secondary); }
.dz-empty p { margin: 0 0 8px; font-size: 12.5px; }

/* student drawer */
.sd-head { display: flex; align-items: center; gap: 12px; width: 100%; }
.sd-title { min-width: 0; flex: 1; }
.sd-title b { display: block; font-family: var(--font-display); font-size: 19px; font-weight: 600; }
.sd-title small { display: block; font-size: 12px; color: var(--color-text-tertiary); }
.sd-nav { display: flex; align-items: center; gap: 6px; font-family: var(--font-mono); font-size: 11px; color: var(--color-text-tertiary); }
.sd-nav > button { width: 30px; height: 30px; border: 1px solid var(--color-border); border-radius: var(--radius-full); background: var(--color-surface-elevated); color: var(--color-text-secondary); font: inherit; font-size: 15px; line-height: 1; cursor: pointer; }
.sd-nav > button:disabled { opacity: .35; cursor: default; }
.sd-body { display: flex; flex-direction: column; gap: 16px; }
.sd-tabs { display: flex; gap: 22px; border-bottom: 1px solid var(--color-border-subtle); }
.sd-tabs .dz-tab b { font-size: 15px; }
/* The per-student overview keeps its own layout but stacks inside the drawer. */
.sd-overview :deep(.overview-layout) { grid-template-columns: minmax(0, 1fr); }
.sd-overview :deep(.overview-aside) { display: none; }

@media (min-width: 560px) {
  .dz-common-grid { grid-template-columns: repeat(2, minmax(0, 1fr)); }
}
@media (min-width: 760px) {
  .roster { grid-template-columns: repeat(2, minmax(0, 1fr)); }
  .dz-batch { grid-column: 1 / -1; }
}
@media (min-width: 900px) {
  .dz-hero { grid-template-columns: minmax(0, 1.2fr) minmax(260px, 1fr); }
  .dz-hero-main { padding: 22px 26px 20px; }
  .dz-hero-stats { grid-template-columns: minmax(0, 1fr); border-top: 0; border-left: 1px solid var(--color-border); }
  .dz-stat { display: grid; grid-template-columns: minmax(0, 1fr) auto; grid-template-areas: "label value" "sub value"; align-items: center; column-gap: 12px; padding: 14px 22px; }
  .dz-stat + .dz-stat { border-left: 0; border-top: 1px solid var(--color-border); }
  .dz-stat-label { grid-area: label; font-size: 12.5px; color: var(--color-text-secondary); }
  .dz-stat-sub { grid-area: sub; }
  .dz-stat-value { grid-area: value; }
  .dz-stat-value b { font-size: 28px; }
  .dz-stat.on::after { left: 0; right: auto; top: 12px; bottom: 12px; width: 3px; height: auto; border-radius: 0 3px 3px 0; }
}
@media (min-width: 1024px) {
  .dz-common-grid { grid-template-columns: repeat(3, minmax(0, 1fr)); }
  .dz-batch { bottom: 12px; }
}
@media (min-width: 1180px) {
  .dz-hero { grid-template-columns: minmax(0, 2.1fr) minmax(250px, 1fr); }
  .dz-hero-main { grid-template-columns: minmax(0, 1fr) minmax(200px, 250px); align-items: end; column-gap: 28px; }
  .dz-trend { padding-left: 24px; border-left: 1px dashed var(--color-border); }
  .dz-tb-track { height: 72px; }
}
@media (min-width: 1280px) {
  .roster { display: block; border: 1px solid var(--color-border); border-radius: var(--radius-lg); background: var(--color-surface-elevated); box-shadow: var(--shadow-rest); overflow: hidden; }
  .rr { grid-template-columns: minmax(160px, 1.1fr) 156px 150px minmax(282px, 2.4fr) 136px; column-gap: 14px; align-items: center; padding: 12px 20px; border: 0; border-bottom: 1px solid var(--color-border-subtle); border-radius: 0; box-shadow: none; }
  .rr:last-of-type { border-bottom: 0; }
  .rr > *, .rr > .rr-who, .rr > .rr-go { grid-column: auto; grid-row: auto; }
  .rr:not(.rr--head):hover { background: var(--color-surface); }
  .rr.is-picked { background: var(--color-accent-green-bg); }
  .rr-flagcol, .rr-flagcol:not(:has(.rr-flags)) { display: block; margin: 0; }
  .rr:not(.rr--head) .wk em { display: none; }
  .wk-dot { width: 17px; height: 17px; }
  .rr-nums { grid-template-columns: repeat(4, minmax(48px, 1fr)) minmax(90px, 1.3fr); align-items: center; padding: 0; border: 0; }
  .roster--listen .rr-nums { grid-template-columns: repeat(4, minmax(48px, 1fr)); }
  .roster--listen .rr { grid-template-columns: minmax(160px, 1.1fr) 156px 150px minmax(282px, 2.4fr) 76px; }
  .rr-go { justify-content: flex-end; }
  .rr-num > span { display: none; }
  .rr-num b { font-size: 17px; }
  .rr-prog { grid-column: auto; }
  .rr-prog-label { display: none; }
  .rr-go { justify-content: flex-end; }
  .rr--head { display: grid; padding-top: 10px; padding-bottom: 9px; background: var(--color-surface); font-size: 11.5px; color: var(--color-text-tertiary); cursor: default; }
  .rr--head:hover { border-color: transparent; }
  .rr--head .wk em { font-size: 10.5px; }
  .dz-batch { margin-top: 0; border-radius: 0; border-width: 1px 0 0; box-shadow: none; }
}
@media (max-width: 559px) {
  .dz-tabs { gap: 20px; }
  .dz-asof { display: none; }
  .dz-hero-main { padding: 16px 16px 14px; }
  .dz-big b { font-size: 44px; }
  .dz-faces { gap: 8px 10px; }
  .dz-stat { padding: 12px; }
  .dz-stat-value b { font-size: 22px; }
  .dz-tools { width: 100%; margin-left: 0; }
  .dz-tools .dz-batch-btn { margin-left: auto; }
}
</style>
