<template>
  <section class="daily-board" :class="{ 'is-listening': module === 'listening' }" aria-label="日常：全班学生">
    <nav v-glide="'line'" class="dz-tabs" role="tablist" aria-label="每日学习模块">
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
      <p v-if="error" class="ip-alert dz-error" role="alert">
        <span>{{ error }}<template v-if="hasRows"> · 未刷新，以下为上次成功读取的数据</template></span>
        <button type="button" :disabled="loading" @click="reload">重试</button>
      </p>
      <!-- First read: the summary and the roster in outline, on the same grid as the real ones in every skin and width. -->
      <template v-if="loading && !hasRows">
        <p class="dz-spoken" role="status">正在读取全班情况…</p>
        <section class="dz-hero dz-waiting" aria-hidden="true">
          <div class="dz-hero-main">
            <div>
              <i class="ip-bone" style="--w: 96px; --h: 11px; margin-block: 4px"></i>
              <i class="ip-bone" style="--w: 104px; --h: 44px; margin-top: 12px"></i>
              <div class="dz-faces"><span v-for="n in 5" :key="n"><i class="ip-bone" style="--w: 34px; --h: 34px; --r: 50%"></i><i class="ip-bone" style="--w: 28px; --h: 9px; margin: 8px auto 2px"></i></span></div>
              <i class="ip-bone" style="--w: 58%; --h: 11px; margin-block: 24px 5px"></i>
            </div>
            <div class="dz-trend">
              <i class="ip-bone" style="--w: 84px; --h: 11px; margin-block: 4px"></i>
              <div class="dz-trend-bars"><i v-for="n in 7" :key="n" class="ip-bone dz-tb-track"></i></div>
            </div>
          </div>
          <div class="dz-hero-stats">
            <div v-for="n in 3" :key="n" class="dz-stat dz-stat--static">
              <i class="ip-bone dz-stat-label" style="--w: 60px; --h: 11px"></i>
              <i class="ip-bone dz-stat-value" style="--w: 40px; --h: 24px"></i>
              <i class="ip-bone dz-stat-sub" style="--w: 92px; --h: 9px"></i>
            </div>
          </div>
        </section>
        <div class="dz-toolbar dz-waiting" aria-hidden="true"><div class="dz-filters"><i v-for="(width, index) in [58, 70, 96, 96, 82, 70]" :key="index" class="ip-bone dz-waiting-filter" :style="{ '--w': `${width}px` }"></i></div></div>
        <div class="roster dz-waiting" :class="{ 'roster--listen': module === 'listening' }" aria-hidden="true">
          <div class="rr rr--head"><span>学生</span></div>
          <div v-for="n in 5" :key="n" class="rr">
            <div class="rr-who">
              <i class="ip-bone dz-avatar"></i>
              <span class="rr-name"><i class="ip-bone" style="--w: 58px; --h: 14px"></i><i class="ip-bone" style="--w: 92px; --h: 10px; margin-top: 5px"></i></span>
            </div>
            <div class="rr-flagcol"><span class="rr-flags"><i class="ip-bone" style="--w: 60px; --h: 20px; --r: 999px"></i></span></div>
            <div class="wk-row"><span v-for="day in 7" :key="day" class="wk"><i class="ip-bone wk-dot"></i><em>&nbsp;</em></span></div>
            <div class="rr-nums"><span v-for="cell in 4" :key="cell" class="rr-num"><i class="ip-bone" style="--w: 34px; --h: 16px"></i><span><i class="ip-bone" style="--w: 42px; --h: 9px; margin-top: 8px"></i></span></span></div>
            <div class="rr-go"><i class="ip-bone" style="--w: 46px; --h: 28px; --r: 999px"></i></div>
          </div>
        </div>
      </template>
      <EmptyState v-if="hasRows && !entries.length" icon="people" title="还没有关联学生" description="管理员为你关联学生后，这里会列出每名学生的日常情况。" />

      <template v-else-if="entries.length">
        <p v-if="unavailable && !error" class="ip-alert dz-error" role="alert">
          <span v-if="mixedDates">部分记录的日期不一致，仅统计 {{ asOf }} 的可读记录</span>
          <span v-else>{{ unavailable === entries.length ? '全班收听记录暂时无法读取' : '有 ' + unavailable + ' 位学生的记录暂时无法读取，统计仅含可读记录' }}</span>
          <button type="button" :disabled="loading" @click="reload">重试</button>
        </p>
        <!-- Summary: yesterday at a glance, the class trend and three filtering numbers. -->
        <section v-if="unavailable < entries.length" class="dz-hero" aria-label="昨日汇总">
          <div class="dz-hero-main">
            <RizhiLandscape v-if="rizhi" class="rizhi-scene" tone="dai" :width="300" :height="124" :sun-x="246" :sun-y="34" />
            <div>
              <div class="dz-kicker">
                {{ hero.kicker }}
                <time v-if="module === 'listening' && reportDay" class="dz-report-date" :datetime="reportDay">· {{ reportDayLabel }}</time>
              </div>
              <div class="dz-big" :class="{ 'dz-big--ok': hero.total > 0 && hero.done === hero.total }">
                <template v-if="module === 'listening' && !hero.total"><b class="ip-unknown">–</b></template>
                <template v-else><b>{{ hero.done }}</b><i>/ {{ hero.total }}</i><small>人</small></template>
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
                  <b>{{ missedNames }}</b> {{ hero.missedText }}
                  <button type="button" class="text-link" @click="showMatches('missed')">{{ module === 'listening' ? '查看名单' : hero.missed.length > 1 ? '只看他们' : '只看TA' }}</button>
                </template>
                <template v-else-if="hero.total">{{ hero.allDoneText }}</template>
                <template v-else>{{ module === 'listening' ? '昨天暂无收听统计' : '昨天没有需要完成的学生' }}</template>
              </p>
            </div>
            <div class="dz-trend">
              <div class="dz-kicker">{{ hero.trendLabel }}</div>
              <div class="dz-trend-bars">
                <div v-for="day in trendBars" :key="day.date" class="dz-tb" :class="{ 'is-today': day.today }" :title="day.label" role="img" :aria-label="day.label">
                  <b>{{ day.count }}</b>
                  <span class="dz-tb-track"><i :style="{ height: day.height + '%' }"></i></span>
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
              @click="stat.filter && showMatches(filter === stat.filter ? 'all' : stat.filter)"
            >
              <span class="dz-stat-label">{{ stat.label }}</span>
              <span class="dz-stat-value"><b>{{ stat.value }}</b><i v-if="stat.of !== undefined">/ {{ stat.of }}</i><small>{{ stat.unit }}</small></span>
              <span class="dz-stat-sub">{{ stat.sub }}</span>
            </component>
          </div>
        </section>

        <div ref="toolbar" class="dz-toolbar">
          <div v-glide class="dz-filters" role="group" aria-label="筛选">
            <button v-for="item in filters" :key="item.id" type="button" class="dz-filter" :class="{ on: filter === item.id }" :aria-pressed="filter === item.id" @click="setFilter(item.id)">
              {{ item.label }}<span>{{ item.count }}</span>
            </button>
          </div>
        </div>

        <p v-if="module === 'listening'" class="listen-guide">
          <span v-if="visible.length">{{ filter === 'missed' ? '选择学生，查看昨天的收听明细' : '选择学生，查看日历和逐次收听明细' }}</span>
          <span role="status">{{ visible.length }} 位学生</span>
        </p>
        <p v-else-if="visible.length" class="roster-guide">
          <span>点击词数，查看单词和复习记录</span>
          <span role="status">{{ visible.length }} 位学生</span>
        </p>
        <div class="roster" :class="{ 'roster--listen': module === 'listening' }">
          <div class="rr rr--head" aria-hidden="true">
            <span>学生</span>
            <span>提醒</span>
            <span class="wk-row"><span v-for="date in headDates" :key="date" class="wk"><em>{{ date === today ? '今' : weekdayLabel(date) }}</em></span></span>
            <span class="rr-nums">
              <template v-if="module === 'vocabulary'"><span class="rr-num">连续</span><span class="rr-num">已掌握</span><span class="rr-num">待复习</span><span class="rr-num">易错词</span><span class="rr-prog">词书进度</span></template>
              <template v-else><span class="rr-num">昨天</span><span class="rr-num">今天</span><span class="rr-num">近 7 天</span><span class="rr-num">本月</span></template>
            </span>
            <span></span>
          </div>

          <template v-for="entry in visible" :key="entry.id">
            <!-- A vocabulary card opens nothing itself: its week dots expand the month calendar inside it, 管理 opens the drawer. -->
            <div
              class="rr"
              :class="{ 'is-expanded': expandedId === entry.id, 'rr--link': !!entry.listening }"
              @click="activate(entry, $event)"
            >
              <div class="rr-who">
                <span class="dz-avatar">{{ entry.name.slice(0, 1) }}</span>
                <!-- Each " · " part stays whole, so a narrow table column wraps between parts instead of cutting the line.
                     The dot sits in the gap before its part, so a part that starts a new line drops it. -->
                <span class="rr-name">
                  <button v-if="entry.listening" type="button" class="listen-open" aria-haspopup="dialog" :aria-label="`查看 ${entry.name} 的收听明细`">{{ entry.name }}</button>
                  <b v-else>{{ entry.name }}</b><small :title="entry.sub"><span v-for="(part, index) in entry.sub.split(' · ')" :key="index" class="rr-sub-part"><span v-if="index" class="rr-sub-dot">·</span>{{ part }}</span></small></span>
              </div>
              <div class="rr-flagcol">
                <span v-if="entry.flags.length" class="rr-flags">
                  <span v-for="flag in entry.flags.slice(0, 2)" :key="flag.key" class="rr-flag ip-tag" :class="`rr-flag--${flag.tone}`" :data-tone="flag.tone === 'bad' ? 'red' : 'yellow'">{{ flag.label }}</span>
                </span>
                <span v-else class="rr-ok"><svg width="12" height="12" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="3" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true"><path d="m5 12 5 5 9-10"/></svg>正常</span>
              </div>

              <template v-if="entry.vocabulary">
                <div
                  class="wk-row wk-row--toggle"
                  role="button"
                  tabindex="0"
                  :aria-expanded="expandedId === entry.id"
                  :aria-label="`近 7 天：${entry.weekText}，${expandedId === entry.id ? '收起' : '展开'}打卡月历`"
                  @click.stop="toggleMonth(entry.id)"
                  @keydown.enter.stop.prevent="toggleMonth(entry.id)"
                  @keydown.space.stop.prevent="toggleMonth(entry.id)"
                >
                  <span v-for="day in entry.week" :key="day.date" class="wk">
                    <span class="wk-dot" :class="`s-${day.state ?? 'unknown'}`" :title="`${day.date} ${day.label}`">
                      <svg v-if="day.state === 'checkedIn'" width="10" height="10" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="3.5" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true"><path d="m5 12 5 5 9-10"/></svg>
                    </span>
                    <em>{{ day.date === today ? '今' : weekdayLabel(day.date) }}</em>
                  </span>
                </div>
                <!-- Right under the week dots on a card; the desktop table row moves it below the whole row. -->
                <div v-if="expandedId === entry.id" class="rr-month">
                  <VocabularyCheckInMonth :student-id="entry.id" :today="entry.vocabulary.checkIns?.today ?? entry.vocabulary.localDate ?? today" />
                </div>
                <div class="rr-nums">
                  <span class="rr-num" :class="{ 'rr-num--ok': (entry.vocabulary.checkIns?.currentStreak ?? 0) >= 7 }"><b>{{ num(entry.vocabulary.checkIns?.currentStreak) }}<small>天</small></b><span>连续打卡</span></span>
                  <!-- The three learning numbers open the student's 学习情况 at that list. -->
                  <component
                    :is="entry.vocabulary.available ? 'button' : 'span'"
                    v-for="stat in learningStats(entry.vocabulary)"
                    :key="stat.view"
                    :type="entry.vocabulary.available ? 'button' : undefined"
                    class="rr-num"
                    :class="[stat.className, { 'rr-num--link': entry.vocabulary.available }]"
                    :aria-label="entry.vocabulary.available ? `查看 ${entry.name} ${stat.label}的${stat.view === 'mastered' ? '单词' : '词义'}：${num(stat.value)}` : undefined"
                    @click.stop="entry.vocabulary.available && openWords($event, entry.id, stat.view)"
                  ><b>{{ num(stat.value) }}<small>{{ stat.unit }}</small></b><span>{{ stat.label }}</span></component>
                  <span class="rr-prog">
                    <span class="rr-prog-label">词书进度</span>
                    <template v-if="entry.vocabulary.plan && planSegments(entry.vocabulary.plan).length && entry.vocabulary.progress">
                      <span class="rr-bar"><i :style="{ width: `${Math.min(100, entry.vocabulary.progress.learningProgress * 100)}%` }"></i></span>
                      <span class="rr-prog-text">{{ entry.vocabulary.progress.learnedWords }}/{{ entry.vocabulary.progress.totalWords }}</span>
                    </template>
                    <span v-else class="rr-prog-none">{{ progressNote(entry.vocabulary) }}</span>
                  </span>
                </div>
              </template>

              <template v-else-if="entry.listening">
                <div class="wk-row wk-row--bars" role="img" :aria-label="entry.listening.available ? `近 7 天：${entry.weekText}` : '近 7 天暂时无法读取'">
                  <span v-if="entry.listening.available" class="wb-line" aria-hidden="true"></span>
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
                <NudgeButton v-if="entry.nudge" :request="entry.nudge" />
                <button
                  v-if="entry.vocabulary?.available"
                  type="button"
                  class="rr-edit"
                  @click.stop="openStudent(entry.id)"
                >管理</button>
                <svg v-if="entry.listening" width="15" height="15" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true"><path d="m9 6 6 6-6 6"/></svg>
              </div>
            </div>
          </template>

          <EmptyState v-if="!visible.length" plain class="dz-empty" icon="search" :title="unavailable ? '可读记录中暂无符合条件的学生' : '没有符合条件的学生'" action-text="查看全部" @action="showMatches('all')" />
        </div>
      </template>
    </template>

    <BaseDrawer :visible="!!drawerEntry" max-width="944px" dialog-label="听课文收听详情" drawer-class="teacher-task-drawer daily-student-drawer" @close="closeDrawer">
      <template #header>
        <div v-if="drawerEntry" class="sd-head">
          <span class="dz-avatar dz-avatar--lg">{{ drawerEntry.name.slice(0, 1) }}</span>
          <div class="sd-title" aria-live="polite">
            <b class="dialog-title">{{ drawerEntry.name }}</b>
            <small>听课文 · {{ studentOf(drawerEntry.id)?.gradeName || '收听详情' }}<template v-if="drawerEntry.flags.length && drawerEntry.listening?.available"> · {{ drawerEntry.flags[0]?.label }}</template></small>
          </div>
          <CloseButton variant="quiet" aria-label="关闭听课详情" @click="closeDrawer" />
        </div>
      </template>
      <div v-if="drawerEntry" ref="drawerBody" class="sd-body">
        <ListeningCalendar :student-id="drawerEntry.id" :fetcher="apiFetch" teacher @calendar-read="syncListening" @reporting-date-changed="reload"
          :initial-date="filter === 'missed' && drawerEntry.listening?.today ? shiftDate(drawerEntry.listening.today, -1) : undefined" />
      </div>
      <template #footer>
        <nav class="task-dialog-pager" aria-label="切换学生">
          <button type="button" class="task-button task-button--secondary" aria-label="上一位学生" :disabled="drawerIndex <= 0" @click="stepDrawer(-1)">
            <svg viewBox="0 0 24 24" aria-hidden="true"><path d="m14 6-6 6 6 6"/></svg>上一位
          </button>
          <span>{{ drawerIndex + 1 }} / {{ reviewIds.length }}</span>
          <button type="button" class="task-button task-button--secondary" aria-label="下一位学生" :disabled="drawerIndex >= reviewIds.length - 1" @click="stepDrawer(1)">
            下一位<svg viewBox="0 0 24 24" aria-hidden="true"><path d="m10 6 6 6-6 6"/></svg>
          </button>
        </nav>
      </template>
    </BaseDrawer>

    <!-- One student's vocabulary: notebook and settings in the settings drawer. -->
    <CreateTaskModal
      :visible="studentPanel !== null"
      initial-task-type="vocabulary"
      :initial-student-ids="studentPanel ? [studentPanel.id] : []"
      update-existing
      :initial-view="studentPanel?.view"
      :initial-status-view="studentPanel?.statusView"
      :status-counts="studentPanel?.counts"
      :student-sub="studentPanel?.sub"
      @close="closeStudent"
      @created="reload"
    />
  </section>
</template>

<script setup lang="ts">
import EmptyState from '@shared/components/data/EmptyState.vue'
import { ref, computed, watch, nextTick } from 'vue'
import BaseDrawer from '@shared/components/data/BaseDrawer.vue'
import CloseButton from '@shared/components/common/CloseButton.vue'
import ListeningCalendar from '@shared/components/data/ListeningCalendar.vue'
import { vGlide } from '@shared/utils/glide'
import { useAuth } from '@/composables/useAuth'
import { useDailyRoster } from '@/composables/useDailyRoster'
import { planSegments } from '@/composables/useVocabulary'
import type { ListeningRosterDay, ListeningRosterRow, VocabularyRosterRow } from '@/types/dailyRoster'
import type { LearningStatusView } from '@/types/vocabularyWords'
import {
  BACKLOG_GROUPS, MANY_ERRORS, listenGoalLabel, listenGoalMs, LISTENING_FILTERS, VOCABULARY_FILTERS,
  checkInState, isBacklog, listenedMinutes, listeningAttention, listeningDay, listeningFlags, listeningTrend,
  matchesListeningFilter, matchesVocabularyFilter, recentDates, shiftDate, silentWeek, vocabularyAttention, vocabularyFlags,
  vocabularyTrend, weekdayLabel, weekPasses, type RosterFlag, type TrendDay,
} from '@/utils/dailyRoster'
import { listeningNudge, nudgeKey, vocabularyNudge } from '@/utils/nudge'
import { studentLink, type NudgeRequest } from '@/composables/useNudge'
import CreateTaskModal from './CreateTaskModal.vue'
import NudgeButton from './NudgeButton.vue'
import VocabularyCheckInMonth from './VocabularyCheckInMonth.vue'
import RizhiLandscape from '@shared/components/layout/RizhiLandscape.vue'
import { usePortalSkin } from '@shared/composables/usePortalSkin'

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
  /** 催一下 for a student who has not finished today; absent otherwise. */
  nudge?: NudgeRequest | null
}
interface Stat { label: string; value: number | string; of?: number; unit: string; sub: string; filter?: string; tone?: 'warn' | 'bad' }

const { students, selectStudent, apiFetch } = useAuth()
const module = ref<Module>('vocabulary')
const { skin } = usePortalSkin()
const rizhi = computed(() => skin.value === 'rizhi')
// Read only the visible module; opening Daily must not fan out both full class rosters.
const vocabulary = useDailyRoster<VocabularyRosterRow>('/api/admin/vocabulary/roster', computed(() => module.value === 'vocabulary'))
// Listening reports partial availability from live rows, including recoveries from the drawer.
const listening = useDailyRoster<ListeningRosterRow>('/api/admin/textbook-audio/roster', computed(() => module.value === 'listening'), { reportPartial: false })
const mixedDates = ref(false)
watch(listening.rows, rows => {
  // A batch of individual reads can straddle Beijing midnight. Never mix two definitions of yesterday.
  const latest = rows?.reduce((date, row) => row.available && row.today && row.today > date ? row.today : date, '')
  const retry = !mixedDates.value
  mixedDates.value = false
  if (!latest || !rows) return
  rows.forEach((row, index) => {
    if (row.available && row.today !== latest) {
      rows[index] = { studentId: row.studentId, available: false }
      mixedDates.value = true
    }
  })
  if (mixedDates.value && retry) void listening.load()
})
const roster = computed(() => module.value === 'vocabulary' ? vocabulary : listening)
const hasEnglish = vocabulary.hasEnglish
const error = computed(() => roster.value.error.value)
const loading = computed(() => roster.value.loading.value)
const hasRows = computed(() => roster.value.rows.value !== null)
const reload = () => roster.value.load()
defineExpose({ refresh: reload })

const unavailable = computed(() => module.value === 'listening' ? listening.rows.value?.filter(row => !row.available).length ?? 0 : 0)
const toolbar = ref<HTMLElement>()
const filter = ref<string>('all')
const drawerId = ref<string | null>(null)
type StudentView = 'settings' | 'status'
const studentPanel = ref<{ id: string; view: StudentView; sub?: string; statusView?: LearningStatusView; counts?: StatusCounts } | null>(null)
// The card's week dots expand the month calendar inside the card.
const expandedId = ref<string | null>(null)
const toggleMonth = (id: string) => { expandedId.value = expandedId.value === id ? null : id }

const STATE_LABELS: Record<string, string> = { checkedIn: '已完成', missed: '未完成', noPlan: '无安排', pending: '今天待完成', future: '未到日期' }
const studentOf = (id: string) => students.value.find(student => student.id === id)
const num = (value: number | undefined | null) => value === undefined || value === null ? '—' : value

const today = computed(() => {
  if (module.value === 'vocabulary') {
    const row = vocabulary.rows.value?.find(item => item.checkIns || item.localDate)
    return row?.checkIns?.today ?? row?.localDate ?? ''
  }
  return listening.rows.value?.find(item => item.today)?.today ?? ''
})
const headDates = computed(() => today.value ? recentDates(today.value) : [])
const reportDay = computed(() => today.value ? shiftDate(today.value, -1) : '')
const reportDayLabel = computed(() => {
  const [, month, day] = reportDay.value.split('-').map(Number)
  return `${month}月${day}日 周${weekdayLabel(reportDay.value)}`
})
const asOf = computed(() => {
  if (!today.value) return ''
  const [y, m, d] = today.value.split('-').map(Number)
  return `${y}年${m}月${d}日 · 周${weekdayLabel(today.value)}`
})

// Only a student whose name is known gets a reminder; the text addresses them by full name.
const nudgeRequest = (name: string | undefined, kind: 'vocabulary' | 'listening', studentId: string, build: (name: string) => string | null): NudgeRequest | null => {
  const text = name ? build(name) : null
  return text && name ? { key: nudgeKey(kind, studentId), studentName: name, text } : null
}

const vocabularyEntry = (row: VocabularyRosterRow): Entry => {
  const student = studentOf(row.studentId)
  const week = headDates.value.map(date => {
    const state = checkInState(row, date)
    return { date, state, label: state ? STATE_LABELS[state] : '未读取' }
  })
  return {
    id: row.studentId,
    name: student?.name || '学生',
    sub: !row.available ? row.checkIns ? '概览暂不可用 · 打卡记录已读取' : '暂时无法读取' : row.plan ? `每日 ${row.plan.dailyNewWords * 2} 词 · ${row.plan.controller === 'Teacher' ? '教师安排' : '学生自控'}${planSegments(row.plan).length ? '' : ' · 未设置词书'}` : '还没有学习设置',
    flags: vocabularyFlags(row),
    week,
    weekText: week.map(day => `${day.date} ${day.label}`).join('，'),
    vocabulary: row,
    nudge: nudgeRequest(student?.name, 'vocabulary', row.studentId, name => vocabularyNudge(row, name, studentLink({ go: 'vocabulary', student: row.studentId }))),
  }
}
const listeningEntry = (row: ListeningRosterRow): Entry => {
  const student = studentOf(row.studentId)
  const week = headDates.value.map(date => {
    const day = listeningDay(row, date)
    const ms = day?.listenedMs ?? null
    return {
      date,
      label: !row.available ? '暂时无法读取' : ms === null ? '未开始记录' : `${ms > 0 && ms < 60000 ? '不足 1' : Math.floor(ms / 60000)} 分钟${day?.completed ? ' · 达标' : ''}`,
      className: day?.completed ? 's-checkedIn' : ms ? 's-short' : '',
      // The dashed line sits at the check-in goal, two thirds up the track.
      height: ms === null ? 0 : Math.min(100, ms / listenGoalMs(row) * 66),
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
    sub: student?.gradeName || String(student?.grade || '听课文'),
    flags: listeningFlags(row),
    week,
    weekText: week.map(day => `${day.date} ${day.label}`).join('，'),
    listening: row,
    yesterdayClass: dayClass(-1),
    todayClass: dayClass(0),
    nudge: nudgeRequest(student?.name, 'listening', row.studentId, name => listeningNudge(row, name, studentLink({ go: 'listening', student: row.studentId }))),
  }
}

const entries = computed<Entry[]>(() => module.value === 'vocabulary'
  ? (vocabulary.rows.value ?? []).map(vocabularyEntry)
  : (listening.rows.value ?? []).map(listeningEntry))

const matches = (entry: Entry, id: string) => entry.vocabulary
  ? matchesVocabularyFilter(entry.vocabulary, id as never)
  : matchesListeningFilter(entry.listening!, id as never)
// Students needing attention first, then by name.
const attention = (entry: Entry) => entry.vocabulary ? vocabularyAttention(entry.vocabulary) : listeningAttention(entry.listening!)
const visible = computed(() => entries.value.filter(entry => matches(entry, filter.value))
  .sort((a, b) => attention(b) - attention(a) || a.name.localeCompare(b.name, 'zh')))
const filters = computed(() => (module.value === 'vocabulary' ? VOCABULARY_FILTERS : LISTENING_FILTERS)
  .map(item => ({ ...item, count: entries.value.filter(entry => matches(entry, item.id)).length })))

const hero = computed(() => {
  const yesterday = reportDay.value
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
      { label: '未设置', value: unset, unit: '人', sub: unset ? '点「管理」为学生开启' : '每人都有学习设置', filter: 'unset', tone: unset ? 'bad' : undefined },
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
    return { id: entry.id, name: entry.name, state: face, label: !day ? '暂时无法读取' : day.completed ? '达标' : day && day.listenedMs !== null ? '未达标' : '未开始记录' }
  })
  const tracked = rows.flatMap(row => row.today ? recentDates(row.today).map(date => listeningDay(row, date)).filter(day => day && day.listenedMs !== null) : [])
  const average = tracked.length ? tracked.reduce((sum, day) => sum + (day!.listenedMs ?? 0), 0) / tracked.length / 60000 : 0
  const todayDone = rows.filter(row => row.today && listeningDay(row, row.today)?.completed).length
  const silent = rows.filter(silentWeek).length
  const goals = new Set(rows.filter(row => row.available).map(row => listenGoalMs(row)))
  const goal = listenGoalLabel(listenGoalMs(rows.find(row => row.available)))
  const stats: Stat[] = [
    { label: '今天已达标', value: todayDone, of: rows.filter(row => row.available).length, unit: '人', sub: goals.size > 1 ? '按个人目标统计' : `收听超过 ${goal}`, filter: 'today' },
    { label: '近 7 天没听', value: silent, unit: '人', sub: '无有效收听', filter: 'silent', tone: silent ? 'bad' : undefined },
    { label: '人均每天', value: tracked.length ? compactMinutes(average) : '—', unit: '分钟', sub: '近 7 天统计' },
  ]
  return {
    kicker: '昨天听课文达标', faces, stats, trendLabel: '近 7 天达标人数',
    trend: today.value ? listeningTrend(rows, today.value) : [],
    done: faces.filter(face => face.state === 'done').length,
    total: faces.filter(face => face.state === 'done' || face.state === 'missed').length,
    missed: faces.filter(face => face.state === 'missed').map(face => face.name),
    missedText: '昨天未达标', allDoneText: '昨天有统计的学生均已达标',
  }
})

const trendBars = computed(() => {
  const days = hero.value.trend
  // Compare counts on one scale even if students started tracking on different days.
  const listening = module.value === 'listening'
  const maximum = Math.max(1, ...days.map(day => day.total))
  return days.map(day => {
    const missing = listening && !day.total
    const result = missing ? '暂无统计' : `${day.done}/${day.total}`
    return {
      date: day.date, today: day.today, count: missing ? '—' : day.done,
      label: `${day.date} ${result}`,
      height: listening ? day.done / maximum * 100 : day.total ? Math.max(6, day.done / day.total * 100) : 0,
    }
  })
})

const missedNames = computed(() => {
  const names = hero.value.missed
  const text = names.join('、')
  return module.value === 'listening' && (names.length > 4 || text.length > 18) ? `${names.length} 位学生` : text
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


const progressNote = (row: VocabularyRosterRow) => {
  if (!row.available) return '—'
  if (!row.plan) return '未设置'
  if (!planSegments(row.plan).length) return '未设置词书'
  return '进度暂不可用'
}
const compactMinutes = (value: number) => value > 0 && value < 1 ? '<1' : Math.round(value)
function minutes(row: ListeningRosterRow, offset: number) {
  if (!row.today) return '—'
  const date = shiftDate(row.today, offset)
  const value = listenedMinutes(row, date)
  return value === 0 && listeningDay(row, date)?.listenedMs ? '<1' : num(value)
}

const setModule = (id: Module) => {
  if (module.value === id) return
  module.value = id
  filter.value = 'all'
}
const setFilter = (id: string) => { filter.value = id }
async function showMatches(id: string) {
  setFilter(id)
  await nextTick()
  const bar = toolbar.value
  bar?.querySelector<HTMLButtonElement>('button.on')?.focus({ preventScroll: true })
  if (bar && module.value === 'vocabulary') {
    const first = bar.parentElement?.querySelector('.roster .rr:not(.rr--head)')
    if (first && bar.getBoundingClientRect().top >= 80 && first.getBoundingClientRect().bottom <= window.innerHeight - 80) return
  }
  bar?.scrollIntoView({ block: 'start' })
}

function activate(entry: Entry, event: MouseEvent) {
  if (!entry.listening) return
  // The reminder and the detail trigger are siblings. Clicking elsewhere on the row uses the same focus return target.
  const row = event.currentTarget as HTMLElement
  row.querySelector<HTMLButtonElement>('.listen-open')?.focus({ preventScroll: true })
  // New listening data can change a student's sort order or filter membership during this review.
  reviewIds.value = visible.value.map(item => item.id)
  drawerId.value = entry.id
}

// 背单词：管理打开学生抽屉的学习计划；打开时先选中该学生。
const openStudent = (id: string, view: StudentView = 'settings', statusView?: LearningStatusView) => {
  const student = studentOf(id)
  if (student) selectStudent(student)
  const entry = entries.value.find(item => item.id === id)
  const vocabulary = entry?.vocabulary
  studentPanel.value = {
    id, view, sub: student?.gradeName || student?.grade, statusView,
    counts: vocabulary ? { mastered: vocabulary.vocabularySize, due: vocabulary.dueReviews, errorProne: vocabulary.errorProne?.total } : undefined,
  }
}
type StatusCounts = { mastered?: number | null; due?: number | null; errorProne?: number | null }
function openWords(event: MouseEvent, id: string, view: LearningStatusView) {
  // A tap in Safari does not focus the button that should regain focus on close.
  if (event.currentTarget instanceof HTMLButtonElement) event.currentTarget.focus({ preventScroll: true })
  openStudent(id, 'status', view)
}
// The mastered, due and error-prone numbers on a vocabulary card, each opening that list.
const learningStats = (row: VocabularyRosterRow) => [
  { view: 'mastered' as const, label: '已掌握', unit: '词', value: row.vocabularySize, className: '' },
  { view: 'due' as const, label: '待复习', unit: '个', value: row.dueReviews, className: isBacklog(row) ? 'rr-num--warn' : '' },
  { view: 'errorProne' as const, label: '易错词', unit: '个', value: row.errorProne?.total, className: (row.errorProne?.total ?? 0) >= MANY_ERRORS ? 'rr-num--bad' : '' },
]
// Closing re-reads the roster: settings, hand-back or notebook changes may alter the row.
const closeStudent = async () => {
  studentPanel.value = null
  await reload()
  await nextTick()
  // The student may no longer match the active filter after completing reviews.
  if (!studentPanel.value && module.value === 'vocabulary' && document.activeElement === document.body) {
    toolbar.value?.querySelector<HTMLButtonElement>('button.on')?.focus({ preventScroll: true })
    toolbar.value?.scrollIntoView({ block: 'nearest' })
  }
}

// 听课文详情抽屉：上一位 / 下一位翻看当前筛选结果。
const drawerEntry = computed(() => entries.value.find(entry => entry.id === drawerId.value) ?? null)
const reviewIds = ref<string[]>([])
const drawerIndex = computed(() => reviewIds.value.findIndex(id => id === drawerId.value))
function syncListening(calendar: { studentId: string; today: string; month: string; trackingFrom: string; goalMs?: number; days: ListeningRosterDay[] }) {
  const row = drawerEntry.value?.listening
  if (!row || row.studentId.toLowerCase() !== calendar.studentId.toLowerCase()) return
  if (today.value && today.value !== calendar.today) {
    if (!loading.value) void reload()
    return
  }
  if (!row.available && calendar.month === calendar.today.slice(0, 7)) {
    // A recovered calendar can supply the full roster window unless it spans two months.
    const dates = [shiftDate(calendar.today, -7), ...recentDates(calendar.today)]
    const days = dates.map(date => calendar.days.find(day => day.date === date))
    if (days.every((day): day is ListeningRosterDay => !!day)) {
      row.days = days.map(day => ({ ...day }))
      row.available = true
      row.today = calendar.today
      row.trackingFrom = calendar.trackingFrom
    }
  }
  if (!row.available || !row.days || row.today !== calendar.today) {
    if (!loading.value) void reload()
    return
  }
  if (calendar.goalMs !== undefined) row.goalMs = calendar.goalMs
  for (const day of row.days) {
    const fresh = calendar.days.find(item => item.date === day.date)
    if (fresh) Object.assign(day, fresh)
  }
  if (calendar.month === row.today.slice(0, 7)) row.monthCheckIns = calendar.days.filter(day => day.completed).length
}
const drawerBody = ref<HTMLElement>()
const stepDrawer = async (step: number) => {
  const next = reviewIds.value[drawerIndex.value + step]
  if (!next) return
  drawerId.value = next
  await nextTick()
  drawerBody.value?.parentElement?.scrollTo({ top: 0 })
  const pager = drawerBody.value?.closest('.drawer-container')?.querySelector('.task-dialog-pager')
  if (pager && !pager.querySelector('button:enabled:focus')) pager.querySelector<HTMLButtonElement>('button:enabled')?.focus({ preventScroll: true })
}
async function closeDrawer() {
  drawerId.value = null
  await nextTick()
  if (document.activeElement === document.body) toolbar.value?.querySelector<HTMLButtonElement>('button.on')?.focus()
  // The original row may have moved after a fresh check-in changed the sort order.
  const trigger = document.activeElement
  if (trigger?.matches('.listen-open')) trigger.scrollIntoView({ block: 'nearest' })
}
watch(module, () => { drawerId.value = null; expandedId.value = null })
</script>

<style scoped>
/* The roster lays out by the board's own width: the rail beside it takes ~290px of a laptop screen. */
.daily-board { container: daily-board / inline-size; color: var(--color-text-primary); }
.text-link { padding: 0; border: 0; background: none; font: inherit; color: var(--color-brand); text-decoration: underline; text-underline-offset: 3px; cursor: pointer; }
.dz-state { margin: 12px 0; font-size: 13px; color: var(--color-text-tertiary); }
.dz-error { margin-bottom: 14px; }
.dz-spoken { position: absolute; width: 1px; height: 1px; margin: 0; overflow: hidden; clip-path: inset(50%); white-space: nowrap; }
/* Bones take their size and tint from `.ip-bone`, over the real cell's own background and font. */
.dz-waiting .ip-bone.dz-avatar { width: 34px; height: 34px; border-radius: 50%; }
.dz-waiting .ip-bone.wk-dot { width: 18px; height: 18px; border-radius: 50%; }
.daily-board .dz-waiting .ip-bone:is(.dz-avatar, .wk-dot, .dz-tb-track) { background-color: color-mix(in srgb, currentColor 8%, transparent); }
.dz-waiting .rr .ip-bone { color: var(--color-text-primary); }
.dz-waiting .dz-stat { gap: 7px; }
.dz-waiting .rr-go { min-height: 28px; }
/* Room for the numbers above and the weekdays below the bars. */
.dz-waiting .dz-trend-bars { padding-block: 18px 17px; }
.dz-waiting .ip-bone.dz-waiting-filter { --h: 28px; --r: var(--radius-full); margin: 4px 6px 4px 0; color: var(--color-text-tertiary); }

.dz-avatar { display: inline-grid; place-items: center; flex: none; width: 34px; height: 34px; border-radius: 50%; background: var(--color-accent-green-bg); color: var(--color-brand); font-family: var(--font-display); font-size: 14px; font-weight: 600; }
.dz-avatar--lg { width: 44px; height: 44px; font-size: 18px; }

/* module tabs */
.dz-tabs { display: flex; align-items: flex-end; gap: 26px; margin: 12px 0 18px; border-bottom: 1px solid var(--color-border); }
.dz-tab { position: relative; display: inline-flex; align-items: center; gap: 7px; min-height: 44px; padding: 8px 2px 12px; border: 0; background: none; font: inherit; color: var(--color-text-tertiary); cursor: pointer; white-space: nowrap; }
.dz-tab b { font-family: var(--font-display); font-size: 18px; font-weight: 600; letter-spacing: .02em; }
.dz-tab small { font-variant-numeric: tabular-nums; font-size: 11px; color: var(--color-text-muted); }
.dz-tab:hover { color: var(--color-text-secondary); }
.dz-tab.on { color: var(--color-text-primary); }
.dz-tab.on small { color: var(--color-brand); }
.dz-tabs:not([data-glide]) .dz-tab.on::after { content: ""; position: absolute; left: 0; right: 0; bottom: -1px; height: 2px; border-radius: 2px; background: var(--color-brand); }
.dz-tab:focus-visible { outline: 2px solid var(--color-brand); outline-offset: 2px; }
.dz-asof { margin-left: auto; padding-bottom: 13px; font-size: 12px; color: var(--color-text-tertiary); white-space: nowrap; }

/* summary band */
.dz-hero { display: grid; grid-template-columns: minmax(0, 1fr); margin-bottom: 24px; border: 1px solid var(--color-border); border-radius: var(--radius-lg); background: var(--color-surface-elevated); box-shadow: var(--shadow-rest); overflow: hidden; }
.dz-hero-main { display: grid; grid-template-columns: minmax(0, 1fr); gap: 18px; padding: 20px 22px 18px; background: radial-gradient(520px 260px at -6% -20%, var(--color-accent-green-bg), transparent 70%); }
.dz-kicker { font-size: 12.5px; color: var(--color-text-secondary); letter-spacing: .04em; }
.dz-report-date { display: none; }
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
/* Six short filters: a narrow board wraps them, a phone sets them in three columns, so none hides past the edge. */
.dz-filters { display: flex; flex-wrap: wrap; gap: 4px 2px; min-width: 0; --glide-bg: var(--color-brand); }
.dz-filter { display: inline-flex; flex: none; align-items: center; gap: 6px; height: 36px; padding: 0 12px; border: 0; border-radius: var(--radius-full); background: transparent; font: inherit; font-size: 13px; color: var(--color-text-secondary); white-space: nowrap; cursor: pointer; transition: color var(--glide-duration, .2s) var(--ease-out-expo), background-color .2s var(--ease-out-quart); }
.dz-filter span { font-variant-numeric: tabular-nums; font-size: 11px; color: var(--color-text-muted); }
.dz-filter:hover { background: var(--color-surface-subtle); }
.dz-filter.on { background: var(--color-brand); color: var(--paper-high); }
.dz-filter.on span { color: var(--paper-high); opacity: .75; }
/* The ink pill glides to the chosen filter (ink-paper.css); the label turns light in step with it. */
.dz-filters[data-glide] .dz-filter.on { background: transparent; }
.dz-filter span { transition: color var(--glide-duration, .2s) var(--ease-out-expo); }

/* roster: cards on a narrow board, a table once the board itself is 884px wide */
.roster { display: grid; grid-template-columns: minmax(0, 1fr); align-items: start; gap: 10px; }
.rr { display: grid; grid-template-columns: minmax(0, 1fr) auto; gap: 12px; min-width: 0; padding: 14px 16px; border: 1px solid var(--color-border); border-radius: var(--radius-md); background: var(--color-surface-elevated); box-shadow: var(--shadow-rest); transition: border-color .2s var(--ease-out-quart), background .2s var(--ease-out-quart); }
.rr--link { cursor: pointer; }
.rr--link:hover, .rr.is-expanded { border-color: var(--color-border-hover); }
.rr:focus-visible { outline: 2px solid var(--color-brand); outline-offset: 2px; }
.rr > * { grid-column: 1 / -1; min-width: 0; }
.rr > .rr-who { grid-column: 1; grid-row: 1; }
.rr > .rr-go { grid-column: 2; grid-row: 1; }
.rr--head { display: none; }
.rr-who { display: flex; align-items: center; gap: 10px; }
.rr-name { min-width: 0; display: flex; flex-direction: column; gap: 1px; }
.rr-name b { font-size: 15px; font-weight: 600; }
/* A plan line too long for the card wraps between its parts (每日 30 词 / 教师安排), never cutting off
   who set the plan; only a single part wider than the whole column ends in an ellipsis. Every part opens
   with a 1em lead that holds its dot; the line starts 1em left of the column and that strip is clipped,
   so whichever part starts a line, the first or a wrapped one, sits flush without a dot or an indent. */
.rr-name small { display: flex; flex-wrap: wrap; min-width: 0; margin-left: -1em; clip-path: inset(-2px -2px -2px 1em); font-size: 11.5px; line-height: 1.35; color: var(--color-text-tertiary); }
.rr-sub-part { position: relative; max-width: 100%; padding-left: 1em; white-space: nowrap; overflow: hidden; text-overflow: ellipsis; }
.rr-sub-dot { position: absolute; left: 0; width: 1em; text-align: center; }
.rr-flagcol { margin-top: -4px; }
.rr-flagcol:not(:has(.rr-flags)) { display: none; }
.rr-flags { display: flex; flex-wrap: wrap; gap: 4px; }
.rr-ok { display: inline-flex; align-items: center; gap: 4px; font-size: 12px; color: var(--color-accent-green); }
.rr-go { display: flex; align-items: center; gap: 6px; color: var(--color-text-muted); }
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
/* Learning numbers are buttons: a full-height tap target on phones, a quiet underline cue on desktop. */
button.rr-num { align-items: flex-start; min-height: 44px; margin: -6px -3px; padding: 6px 3px; border: 0; border-radius: var(--radius-sm); background: transparent; color: inherit; font: inherit; text-align: left; cursor: pointer; -webkit-tap-highlight-color: transparent; scroll-margin-block: 86px; }
button.rr-num:active { background: var(--color-surface-subtle); }
button.rr-num:focus-visible { outline: 2px solid var(--color-brand); outline-offset: 0; }
button.rr-num > span { display: inline-flex; align-items: center; gap: 2px; font-size: 12px; color: var(--color-brand); }
button.rr-num > span::after { content: ''; width: 12px; height: 12px; background: currentColor; mask: var(--ip-chevron-down) center / contain no-repeat; transform: rotate(-90deg); }
@media (hover: hover) { button.rr-num:hover { background: var(--color-surface-subtle); } }
.rr-prog { grid-column: 1 / -1; display: flex; align-items: center; gap: 10px; min-width: 0; }
.rr-prog-label { font-size: 11px; color: var(--color-text-tertiary); flex: none; }
.rr-bar { flex: 1; height: 4px; min-width: 40px; border-radius: 2px; background: var(--color-surface-subtle); overflow: hidden; }
.rr-bar i { display: block; height: 100%; border-radius: inherit; background: var(--color-brand); }
.rr-prog-text { flex: none; min-width: 62px; text-align: right; font-variant-numeric: tabular-nums; font-size: 11px; color: var(--color-text-secondary); white-space: nowrap; }
.rr-prog-none { font-size: 11.5px; color: var(--color-text-tertiary); }

/* last seven days */
.wk-row--toggle { min-height: 44px; margin: -6px; padding: 6px; cursor: pointer; border-radius: var(--radius-sm); }
.wk-row--toggle:hover .wk-dot { filter: brightness(0.96); }
.wk-row--toggle:focus-visible { outline: 2px solid var(--color-brand); outline-offset: 4px; }
.rr-month { grid-column: 1 / -1; margin-top: -4px; }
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
.dz-empty { grid-column: 1 / -1; }

/* student drawer */
.sd-head { display: flex; align-items: center; gap: 12px; width: 100%; }
.sd-title { min-width: 0; flex: 1; }
.sd-title b { display: block; overflow-wrap: anywhere; max-height: 18vh; overflow: auto; }
.sd-title small { display: block; font-size: 12px; color: var(--color-text-tertiary); }
.sd-body { width: min(896px, calc(100vw - 96px)); max-width: 100%; }
:global(.daily-student-drawer > .drawer-handle) { order: -1; margin-top: 10px; }
@media (max-width: 767px) { .sd-body { width: 100%; } }
.listen-open { display: block; padding: 0; border: none; background: transparent; text-align: left; color: var(--color-brand); font: inherit; font-size: 15px; font-weight: 600; cursor: pointer; overflow-wrap: anywhere; }
.rr--link:has(.listen-open:focus-visible) { outline: 2px solid var(--color-brand); outline-offset: -2px; }
.listen-open:focus-visible { outline: none; }
.listen-open { scroll-margin-block: 88px; }
.listen-guide, .roster-guide { display: flex; flex-wrap: wrap; justify-content: space-between; gap: 4px 12px; margin: 0 0 10px; color: var(--color-text-secondary); font-size: 13px; }
.listen-guide span:last-child, .roster-guide span:last-child { font-variant-numeric: tabular-nums; }
.is-listening .dz-faces { column-gap: 8px; max-height: 156px; overflow-y: auto; padding: 4px; margin: 12px -4px -4px; }
.is-listening .dz-face { flex: 0 0 auto; min-width: 38px; }
.is-listening .dz-face i { left: calc(50% + 5px); }
.is-listening .dz-face em { font-size: 12px; }
.dz-toolbar { scroll-margin-top: 80px; }
.is-listening .dz-hero-note { overflow-wrap: anywhere; }
.is-listening .dz-hero-note .text-link { display: inline-flex; align-items: center; min-height: 36px; margin: 0 0 0 6px; font-size: 13px; }
.is-listening .dz-stat-sub { white-space: normal; text-wrap: pretty; }
.is-listening .dz-filter { min-height: 40px; }
.is-listening .dz-filter:not(.on) span { color: var(--color-text-secondary); }
.is-listening .dz-filter.on span { opacity: 1; }
.is-listening .roster--listen { align-items: stretch; }
.is-listening .rr--link .rr-nums { align-self: center; }
@media (min-width: 560px) {
  .is-listening .rr--link .rr-flagcol:not(:has(.rr-flags)) { display: block; }
}
.is-listening .rr--link .rr-go { color: var(--color-brand); }
@media (pointer: coarse) { .rr--link .rr-go :deep(.nudge-chip) { min-height: 40px; } }

@container daily-board (min-width: 620px) {
  .roster { grid-template-columns: repeat(2, minmax(0, 1fr)); }
}
/* A tablet in portrait: the summary spans the full width, so yesterday's result and the seven-day trend sit
   side by side as on a wide screen instead of stacking into the left half and leaving the right half empty. */
@media (min-width: 600px) and (max-width: 899px) {
  .dz-hero-main { grid-template-columns: minmax(0, 1fr) minmax(220px, 300px); align-items: end; column-gap: 28px; padding: 22px 26px 20px; }
  .dz-trend { padding-left: 24px; border-left: 1px dashed var(--color-border); }
  .dz-tb-track { height: 72px; }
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
}
@media (min-width: 1180px) {
  .dz-hero { grid-template-columns: minmax(0, 2.1fr) minmax(250px, 1fr); }
  .dz-hero-main { grid-template-columns: minmax(0, 1fr) minmax(200px, 250px); align-items: end; column-gap: 28px; }
  .dz-trend { padding-left: 24px; border-left: 1px dashed var(--color-border); }
  .dz-tb-track { height: 72px; }
}
/* Table, compact columns: a 1280–1439px screen with the rail open. Every row is its own grid, so the
   tracks are fixed widths that line up row to row; 催一下 and 管理 sit side by side in the last one. */
@container daily-board (min-width: 884px) {
  .roster { display: block; border: 1px solid var(--color-border); border-radius: var(--radius-lg); background: var(--color-surface-elevated); box-shadow: var(--shadow-rest); overflow: hidden; }
  .rr { grid-template-columns: minmax(124px, 1fr) 108px 138px minmax(308px, 2.2fr) 126px; column-gap: 10px; align-items: center; padding: 12px 16px; border: 0; border-bottom: 1px solid var(--color-border-subtle); border-radius: 0; box-shadow: none; }
  .roster--listen .rr { grid-template-columns: minmax(124px, 1fr) 108px 138px minmax(216px, 2.2fr) 96px; }
  /* The initial avatar only decorates; the dense table gives its room to the student's plan line. */
  .rr-who .dz-avatar { display: none; }
  /* The tap targets are taller than what they show, so each centres its content on the row's one line. */
  .wk-row { gap: 3px; align-content: center; }
  .rr:last-of-type { border-bottom: 0; }
  .rr.is-expanded { border-color: var(--color-border-subtle); }
  .rr > *, .rr > .rr-who, .rr > .rr-go { grid-column: auto; grid-row: auto; }
  .rr > .rr-month { order: 1; grid-column: 1 / -1; margin-top: 6px; padding: 12px 0 4px; border-top: 1px dashed var(--color-border); }
  .rr--link:hover { background: var(--color-surface); }
  .rr-flagcol, .rr-flagcol:not(:has(.rr-flags)) { display: block; margin: 0; }
  .rr:not(.rr--head) .wk em { display: none; }
  .wk-dot { width: 17px; height: 17px; }
  /* Numbers sit right-aligned in tracks wide enough for four digits and a unit, so columns never run together. */
  .rr-nums { grid-template-columns: minmax(40px, .8fr) minmax(56px, 1.1fr) minmax(48px, 1fr) minmax(44px, .9fr) minmax(96px, 1.4fr); column-gap: 6px; align-items: center; padding: 0; border: 0; }
  .rr-num, button.rr-num { align-items: flex-end; justify-content: center; text-align: right; }
  /* The figure sits over its bar, so every bar in the column has the same length and rows compare at a glance. */
  .rr-prog { flex-direction: column; align-items: stretch; gap: 5px; padding-left: 10px; }
  .rr-prog-text { order: -1; min-width: 0; text-align: left; line-height: 1.3; }
  .rr-bar { flex: none; min-width: 0; }
  .roster--listen .rr-nums { grid-template-columns: repeat(4, minmax(48px, 1fr)); }
  .rr-go { justify-content: flex-end; flex-wrap: nowrap; }
  /* Keep 催一下 and 管理 inside the action column of the table. */
  .rr-go :deep(.nudge-chip) { padding: 0 8px; font-size: 12px; }
  .rr-num > span, button.rr-num > span { display: none; }
  button.rr-num b { text-decoration: underline dotted color-mix(in srgb, currentColor 55%, transparent); text-underline-offset: 4px; }
  .rr--link .rr-num > span { display: block; position: absolute; width: 1px; height: 1px; overflow: hidden; clip-path: inset(50%); white-space: nowrap; }
  .rr-num b { font-size: 17px; }
  .rr-prog { grid-column: auto; }
  .rr-prog-label { display: none; }
  .rr-go { justify-content: flex-end; }
  .rr--head { display: grid; padding-top: 10px; padding-bottom: 9px; background: var(--color-surface); font-size: 11.5px; color: var(--color-text-tertiary); cursor: default; }
  .rr--head:hover { border-color: transparent; }
  .rr--head .wk em { font-size: 10.5px; }
}
/* Table, roomy columns: a 1440px+ screen. */
@container daily-board (min-width: 1020px) {
  .rr { grid-template-columns: minmax(176px, 1.2fr) 120px 150px minmax(332px, 2.4fr) 136px; column-gap: 14px; padding: 12px 20px; }
  .roster--listen .rr { grid-template-columns: minmax(176px, 1.2fr) 120px 150px minmax(220px, 2.4fr) 104px; }
  .rr-who .dz-avatar { display: inline-grid; }
  .rr-nums { grid-template-columns: minmax(44px, .8fr) minmax(60px, 1.1fr) minmax(52px, 1fr) minmax(48px, .9fr) minmax(96px, 1.4fr); column-gap: 8px; }
  .roster--listen .rr-nums { grid-template-columns: repeat(4, minmax(48px, 1fr)); }
  .wk-row { gap: 4px; }
}
@media (max-width: 599px) {
  .dz-filters { flex: 1; display: grid; grid-template-columns: repeat(6, minmax(0, 1fr)); gap: 4px; padding: 4px; border-radius: var(--radius-lg); background: var(--color-surface-subtle); }
  .dz-filter, .dz-waiting-filter { grid-column: span 2; }
  /* Five filters fill the second row with two. */
  .dz-filter:nth-child(4):nth-last-child(2), .dz-filter:nth-child(5):last-child { grid-column: span 3; }
  .dz-filter { justify-content: center; padding: 0 4px; border-radius: var(--radius-md); }
}
@media (pointer: coarse) {
  .dz-filter { height: 40px; }
  .rr-edit { min-height: 40px; }
}
/* Narrow phones: tighter actions so the student's plan line is not cut short. */
@media (max-width: 399px) {
  .rr { column-gap: 8px; padding: 14px; }
  .rr-go { gap: 4px; }
  .rr-go :deep(.nudge-chip) { gap: 3px; padding: 0 9px; }
  .rr-edit { padding: 0 10px; }
}
/* ---------- 日知 skin ----------
   The roster stays a wall of student cards at every width (no container table), each card that needs
   attention topped with a cinnabar or amber bar. Yesterday's summary is a 黛蓝 landscape card; on a
   wide desktop it moves into a context column on the right. */
:root[data-skin="rizhi"] .daily-board { container: none; }
:root[data-skin="rizhi"] .dz-hero { border-color: var(--color-border-subtle); border-radius: var(--radius-xl); }
:root[data-skin="rizhi"] .dz-hero-main { position: relative; isolation: isolate; overflow: hidden; background: transparent; }
:root[data-skin="rizhi"] .rizhi-scene { z-index: -2; top: auto; height: 132px; }
/* In the bottom band the sun would sit on the last bar of the week chart. */
@media (max-width: 1279px) { :root[data-skin="rizhi"] .rizhi-scene :deep(.rizhi-sun) { display: none; } }
:root[data-skin="rizhi"] .dz-hero-main::after { content: ""; position: absolute; inset: 0; z-index: -1; pointer-events: none; background: linear-gradient(90deg, rgba(255, 255, 255, .94) 0, rgba(255, 255, 255, .82) 45%, rgba(255, 255, 255, .35) 100%); }
:root[data-skin="rizhi"] .dz-big b { color: var(--color-brand); }
:root[data-skin="rizhi"] .dz-big--ok b { color: var(--color-accent-green); }
:root[data-skin="rizhi"] .dz-avatar { background: var(--role-accent-soft); color: var(--color-brand); }
:root[data-skin="rizhi"] .dz-tb-track { background: rgba(255, 255, 255, .7); }
:root[data-skin="rizhi"] .dz-tb-track i { background: var(--color-brand-lighter); }
:root[data-skin="rizhi"] .dz-stat.on { background: var(--role-accent-soft); }
:root[data-skin="rizhi"] .dz-stat-value b { color: var(--color-text-primary); }
:root[data-skin="rizhi"] .dz-stat--warn b { color: var(--color-accent-yellow); }
:root[data-skin="rizhi"] .dz-stat--bad b { color: var(--color-accent-red); }
:root[data-skin="rizhi"] .roster { display: grid; grid-template-columns: minmax(0, 1fr); gap: 14px; }
:root[data-skin="rizhi"] .rr { border-color: var(--color-border-subtle); border-radius: var(--radius-lg); padding: 16px 18px; }
:root[data-skin="rizhi"] .rr:has(.rr-flag--bad) { box-shadow: inset 0 3px 0 var(--color-accent-red), var(--shadow-rest); }
:root[data-skin="rizhi"] .rr:has(.rr-flag--warn):not(:has(.rr-flag--bad)) { box-shadow: inset 0 3px 0 var(--gold), var(--shadow-rest); }
:root[data-skin="rizhi"] .rr-name b { font-family: var(--font-display); font-size: 16px; }
:root[data-skin="rizhi"] .rr-nums { border-top-style: solid; border-top-color: var(--color-border-subtle); }
:root[data-skin="rizhi"] .rr-num b { color: var(--color-text-primary); }
:root[data-skin="rizhi"] .rr-num--ok b { color: var(--color-accent-green); }
:root[data-skin="rizhi"] .rr-num--warn b { color: var(--color-accent-yellow); }
:root[data-skin="rizhi"] .rr-num--bad b { color: var(--color-accent-red); }
:root[data-skin="rizhi"] .rr-bar { height: 6px; border-radius: 3px; }
:root[data-skin="rizhi"] .rr-edit { border-color: color-mix(in srgb, var(--color-brand) 28%, var(--color-border)); }
:root[data-skin="rizhi"] .rr-edit:hover { border-color: var(--color-brand); background: var(--role-accent-soft); }
@media (min-width: 560px) {
  :root[data-skin="rizhi"] .roster { grid-template-columns: repeat(2, minmax(0, 1fr)); }
}
@media (min-width: 1280px) {
  :root[data-skin="rizhi"] .daily-board { display: grid; grid-template-columns: minmax(0, 1fr) 300px; grid-template-rows: auto auto auto auto auto 1fr; column-gap: 26px; align-items: start; }
  :root[data-skin="rizhi"] .daily-board > * { grid-column: 1; }
  :root[data-skin="rizhi"] .is-listening:not(:has(.dz-hero)) { grid-template-columns: minmax(0, 1fr); }
  :root[data-skin="rizhi"] .daily-board > .dz-tabs { grid-column: 1 / -1; }
  :root[data-skin="rizhi"] .daily-board > .dz-hero { grid-column: 2; grid-row: 2 / -1; position: sticky; top: 0; margin-bottom: 0; }
  :root[data-skin="rizhi"] .dz-hero,
  :root[data-skin="rizhi"] .dz-hero-main { grid-template-columns: minmax(0, 1fr); }
  :root[data-skin="rizhi"] .is-listening .dz-faces { column-gap: 5px; }
  :root[data-skin="rizhi"] .dz-hero-main { padding: 22px 22px 20px; }
  :root[data-skin="rizhi"] .dz-hero-main::after { background: linear-gradient(180deg, rgba(255, 255, 255, .45) 0, rgba(255, 255, 255, .25) 64px, rgba(255, 255, 255, .7) 100px, #fff 124px); }
  :root[data-skin="rizhi"] .dz-hero-main .rizhi-scene { top: 0; height: 124px; bottom: auto; }
  :root[data-skin="rizhi"] .dz-big b { font-size: 50px; }
  :root[data-skin="rizhi"] .is-listening .dz-hero-note .text-link { display: flex; margin-left: 0; }
  :root[data-skin="rizhi"] .dz-trend { padding-left: 0; border-left: 0; padding-top: 14px; border-top: 1px dashed var(--color-border); }
  :root[data-skin="rizhi"] .dz-tb-track { height: 56px; background: var(--color-surface-subtle); }
  :root[data-skin="rizhi"] .dz-hero-stats { border-left: 0; border-top: 1px solid var(--color-border-subtle); }
  :root[data-skin="rizhi"] .dz-stat { padding: 12px 22px; }
}
@media (min-width: 1560px) {
  :root[data-skin="rizhi"] .roster { grid-template-columns: repeat(3, minmax(0, 1fr)); }
}

@media (max-width: 559px) {
  .dz-tabs { gap: 20px; }
  .dz-asof { display: none; }
  .dz-report-date { display: inline; white-space: nowrap; }
  .dz-hero-main { padding: 16px 16px 14px; }
  .dz-big b { font-size: 44px; }
  .dz-faces { gap: 8px 10px; }
  .dz-stat { padding: 12px; }
  .dz-stat-value b { font-size: 22px; }
  .dz-stat-sub { overflow: visible; margin-top: 2px; line-height: 1.45; white-space: normal; text-overflow: clip; text-wrap: pretty; }
}

/* ---------- 明窗 (mingchuang) ----------
   The summary: yesterday's count and the week's bars on a full-width indigo banner, the three
   filtering numbers as separate white cards below it, and the module tabs as pills on the canvas. */
:root[data-skin="mingchuang"] .dz-tabs { width: 100%; align-items: center; padding: 0; background: transparent; }
:root[data-skin="mingchuang"] .dz-tabs > .dz-tab { flex: none; min-height: 40px; padding: 0 16px; }
:root[data-skin="mingchuang"] .dz-tab b { font-size: 15px; font-weight: 700; }
:root[data-skin="mingchuang"] .dz-asof { padding-bottom: 0; }

:root[data-skin="mingchuang"] .dz-hero { grid-template-columns: minmax(0, 1fr); gap: 14px; border: 0; border-radius: 0; background: transparent; box-shadow: none; overflow: visible; }
:root[data-skin="mingchuang"] .dz-hero-main { position: relative; overflow: hidden; isolation: isolate; border-radius: var(--radius-lg); color: #fff; background: var(--mingchuang-gradient); box-shadow: 0 18px 36px -22px color-mix(in srgb, var(--color-brand) 85%, transparent); }
:root[data-skin="mingchuang"] .dz-hero-main::after { content: ""; position: absolute; z-index: -1; right: -60px; top: -90px; width: 280px; height: 280px; border-radius: 50%; background: rgba(255, 255, 255, .07); pointer-events: none; }
:root[data-skin="mingchuang"] .dz-hero-main .dz-kicker { color: rgba(255, 255, 255, .8); }
:root[data-skin="mingchuang"] .dz-big b { font-weight: 800; color: #fff; }
:root[data-skin="mingchuang"] .dz-big i,
:root[data-skin="mingchuang"] .dz-big small { color: rgba(255, 255, 255, .75); }
:root[data-skin="mingchuang"] .dz-hero-main .dz-avatar { background: rgba(255, 255, 255, .18); color: #fff; }
:root[data-skin="mingchuang"] .dz-face i { box-shadow: 0 0 0 2px var(--color-brand); }
:root[data-skin="mingchuang"] .dz-face.s-done i { background: #34d399; }
:root[data-skin="mingchuang"] .dz-face.s-missed i { background: #fb7185; }
:root[data-skin="mingchuang"] .dz-face.s-missed .dz-avatar { box-shadow: 0 0 0 2px var(--color-brand), 0 0 0 3.5px #fda4af; }
:root[data-skin="mingchuang"] .dz-face em { color: rgba(255, 255, 255, .78); }
:root[data-skin="mingchuang"] .dz-hero-note { color: rgba(255, 255, 255, .88); }
:root[data-skin="mingchuang"] .dz-hero-note b { color: #fff; }
:root[data-skin="mingchuang"] .dz-hero-note .text-link { color: #fff; text-decoration: underline; text-underline-offset: 3px; }
:root[data-skin="mingchuang"] .dz-tb b { color: #fff; }
:root[data-skin="mingchuang"] .dz-tb em { color: rgba(255, 255, 255, .72); }
:root[data-skin="mingchuang"] .dz-tb-track { background: rgba(255, 255, 255, .16); }
:root[data-skin="mingchuang"] .dz-tb-track i { background: rgba(255, 255, 255, .88); }
:root[data-skin="mingchuang"] .dz-tb.is-today b,
:root[data-skin="mingchuang"] .dz-tb.is-today em { color: #fff; }
:root[data-skin="mingchuang"] .dz-tb.is-today .dz-tb-track i { background: repeating-linear-gradient(135deg, rgba(255, 255, 255, .95) 0 3px, rgba(255, 255, 255, .45) 3px 6px); }
:root[data-skin="mingchuang"] .dz-hero-main :focus-visible { outline-color: #fff; }

:root[data-skin="mingchuang"] .dz-hero-stats { grid-template-columns: repeat(3, minmax(0, 1fr)); gap: 14px; border: 0; background: transparent; }
:root[data-skin="mingchuang"] .dz-stat { padding: 16px 18px; border: 1px solid var(--color-border); border-radius: var(--radius-lg); background: var(--color-surface-elevated); box-shadow: var(--shadow-rest); }
:root[data-skin="mingchuang"] .dz-stat + .dz-stat { border-left: 1px solid var(--color-border); }
:root[data-skin="mingchuang"] .dz-stat:not(.dz-stat--static):hover { border-color: color-mix(in srgb, var(--color-brand) 30%, var(--color-border)); box-shadow: var(--shadow-hover); background: var(--color-surface-elevated); }
:root[data-skin="mingchuang"] .dz-stat.on { border-color: var(--color-brand); background: var(--tint-brand); }
:root[data-skin="mingchuang"] .dz-stat.on::after { display: none; }
:root[data-skin="mingchuang"] .dz-stat-value b { font-weight: 800; }
:root[data-skin="mingchuang"] .dz-filters { --glide-bg: var(--color-brand); }
:root[data-skin="mingchuang"] .dz-avatar { background: var(--role-accent-soft); color: var(--color-brand); }

@media (min-width: 900px) {
  :root[data-skin="mingchuang"] .dz-hero-main { grid-template-columns: minmax(0, 1fr) minmax(220px, 300px); align-items: end; column-gap: 28px; padding: 24px 28px 22px; }
}

@media (max-width: 559px) {
  :root[data-skin="mingchuang"] .dz-hero-stats { gap: 8px; }
  :root[data-skin="mingchuang"] .dz-stat { padding: 12px; border-radius: var(--radius-md); }
}
</style>
