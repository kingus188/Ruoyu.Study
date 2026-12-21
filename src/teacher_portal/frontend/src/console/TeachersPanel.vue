<template>
  <section class="teachers">
    <div class="cx-page-head">
      <div>
        <p class="cx-eyebrow">TEACHERS</p>
        <h1>教师管理<span v-if="totalAll !== null" class="head-count cx-num">{{ totalAll }}</span></h1>
        <p>把若愚统一认证（SignaCore）账户设为教师，并管理他们负责的学科和学生端权限。</p>
      </div>
      <button type="button" class="cx-btn cx-btn-primary" @click="openAdd">
        <svg width="15" height="15" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2.2" stroke-linecap="round" aria-hidden="true"><path d="M12 5v14M5 12h14"/></svg>添加教师
      </button>
    </div>

    <div v-if="error" class="cx-alert load-error" role="alert">
      <span>{{ error }}</span>
      <button type="button" class="cx-link" :disabled="loading" @click="load(page?.page ?? 1)">重试</button>
    </div>

    <div class="cx-card list-card" :class="{ 'is-loading': loading && page }">
      <form class="cx-toolbar list-toolbar" role="search" @submit.prevent="search">
        <span class="search-box">
          <svg class="search-icon" width="15" height="15" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" aria-hidden="true"><circle cx="11" cy="11" r="6.5"/><path d="m16 16 4 4"/></svg>
          <input
            ref="searchInput"
            v-model="filters.keyword"
            class="cx-input keyword"
            type="search"
            placeholder="按用户名或手机号搜索"
            aria-label="搜索教师"
            aria-keyshortcuts="/"
            @keydown.esc="clearKeyword"
          >
          <button v-if="filters.keyword" type="button" class="search-clear" aria-label="清除搜索" @click="clearKeyword">
            <svg width="12" height="12" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2.6" stroke-linecap="round" aria-hidden="true"><path d="M6 6l12 12M18 6 6 18"/></svg>
          </button>
          <kbd v-else class="search-key" aria-hidden="true">/</kbd>
        </span>
        <span v-if="page" class="cx-toolbar-end" aria-live="polite">
          <template v-if="filtered">找到 <b>{{ page.total }}</b> 名<button type="button" class="cx-link reset" @click="clearFilters">清除筛选</button></template>
          <template v-else>共 <b>{{ page.total }}</b> 名教师</template>
        </span>
      </form>

      <div class="subject-filter" role="group" aria-label="按负责学科筛选">
        <span class="filter-label" aria-hidden="true">学科</span>
        <div v-scroll-fade class="subject-chips">
          <button type="button" class="cx-chip" :aria-pressed="applied.subject === 0" @click="pickSubject(0)">全部</button>
          <button
            v-for="s in SUBJECTS"
            :key="s.value"
            type="button"
            class="cx-chip"
            :aria-pressed="applied.subject === s.value"
            @click="pickSubject(s.value)"
          >{{ s.label }}</button>
        </div>
      </div>

      <div v-if="loading && !page" class="cx-skeleton" aria-busy="true" aria-label="正在加载"><span v-for="n in 6" :key="n"></span></div>
      <div v-else-if="page && page.items.length === 0" class="cx-state">
        <span class="cx-state-icon" aria-hidden="true"><svg width="22" height="22" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.7" stroke-linecap="round" stroke-linejoin="round"><circle cx="9" cy="8" r="3.5"/><path d="M2.5 20c.6-3.4 3.3-5.5 6.5-5.5s5.9 2.1 6.5 5.5"/></svg></span>
        <strong>{{ filtered ? '没有符合条件的教师' : '还没有教师' }}</strong>
        <span v-if="filtered">换个关键词或学科再试试</span>
        <span v-else>从统一认证账户中选择一位，设为教师并分配学科。</span>
        <button v-if="filtered" type="button" class="cx-btn" @click="clearFilters">清除筛选</button>
        <button v-else type="button" class="cx-btn cx-btn-primary" @click="openAdd">添加教师</button>
      </div>
      <div v-else-if="page" class="cx-table-wrap">
        <table class="cx-table teachers-table" :aria-busy="loading">
          <thead>
            <tr>
              <th>教师</th>
              <th><span class="th-with-hint">负责学科<small>点击修改</small></span></th>
              <th>学生端</th>
              <th class="th-created">添加</th>
              <th class="cx-actions"><span class="sr-only">操作</span></th>
            </tr>
          </thead>
          <tbody>
            <tr v-for="row in page.items" :key="row.id" :class="{ 'is-legacy': !row.userId }">
              <td class="cx-cell-main">
                <div class="cx-who">
                  <span class="cx-avatar" :class="avatarTone(row.userId || row.phone)" aria-hidden="true">{{ initial(row) }}</span>
                  <span class="cx-who-copy">
                    <strong class="teacher-name">{{ row.username || '未命名' }}<span v-if="!row.userId" class="legacy" title="这条教师记录还没有关联统一认证账户，不能修改学科或学生端权限；用这个手机号的账户添加教师即可关联">未关联账户</span></strong>
                    <small class="cx-num" :title="row.phone || undefined">{{ row.phone ? formatPhone(row.phone) : '无手机号' }}</small>
                  </span>
                </div>
              </td>
              <td class="cell-subjects">
                <button
                  v-if="row.userId"
                  type="button"
                  class="subject-strip"
                  :aria-label="`修改 ${nameOf(row)} 的负责学科（${subjectSummary(row.subjects)}）`"
                  @click="openSubjects(row)"
                >
                  <SubjectDots :values="row.subjects" />
                  <svg class="subject-edit" width="13" height="13" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true"><path d="M4 20h4L19 9a2.8 2.8 0 0 0-4-4L4 16z"/></svg>
                </button>
                <span v-else class="subject-strip is-static" :aria-label="subjectSummary(row.subjects)">
                  <SubjectDots :values="row.subjects" />
                </span>
              </td>
              <td class="cell-access">
                <button
                  type="button"
                  class="access"
                  role="switch"
                  :aria-checked="row.studentPortalEnabled"
                  :class="{ on: row.studentPortalEnabled }"
                  :disabled="!row.userId || saving"
                  :aria-label="`学生端权限：${row.studentPortalEnabled ? '已开通' : '未开通'}，点击更改`"
                  @click="accessRow = row"
                >
                  <span class="access-track" aria-hidden="true"></span>
                  <span class="access-text">{{ row.studentPortalEnabled ? '已开通' : '未开通' }}</span>
                </button>
              </td>
              <td class="cell-created">
                <span class="created cx-num" :title="formatTime(row.createdAt)">
                  <span>{{ formatDate(row.createdAt) }}</span>
                  <small>{{ relativeDay(row.createdAt) }}</small>
                </span>
              </td>
              <td class="cx-actions">
                <span class="row-actions">
                  <button
                    type="button"
                    class="action-btn"
                    :disabled="!row.userId"
                    :aria-label="`修改 ${nameOf(row)} 的负责学科`"
                    title="负责学科"
                    @click="openSubjects(row)"
                  >
                    <svg width="14" height="14" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true"><path d="M4 5.5A1.5 1.5 0 0 1 5.5 4H10v16H5.5A1.5 1.5 0 0 1 4 18.5z"/><path d="M14 4h4.5A1.5 1.5 0 0 1 20 5.5v13a1.5 1.5 0 0 1-1.5 1.5H14z"/></svg><span class="action-label">学科</span>
                  </button>
                  <button type="button" class="cx-icon-btn is-danger" :aria-label="`移除教师 ${nameOf(row)}`" title="移除教师" @click="removing = row">
                    <svg width="15" height="15" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true"><circle cx="9" cy="8" r="3.5"/><path d="M2.5 20c.6-3.4 3.3-5.5 6.5-5.5 1.6 0 3 .5 4.2 1.4M16 16.5h6"/></svg>
                  </button>
                </span>
              </td>
            </tr>
          </tbody>
        </table>
      </div>
      <ConsolePager
        v-if="page"
        :page="page.page"
        :page-size="PAGE_SIZE"
        :shown="page.items.length"
        :total="page.total"
        unit="名"
        :disabled="loading"
        @go="load"
      />
    </div>

    <ConsoleDialog :open="adding !== null" title="添加教师" width="560px" :locked="saving" @close="adding = null">
      <template v-if="adding">
        <ol class="steps">
          <li class="step" :class="{ done: adding.account }">
            <div class="step-head">
              <span class="step-mark" aria-hidden="true">
                <svg v-if="adding.account" width="12" height="12" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="3" stroke-linecap="round" stroke-linejoin="round"><path d="m5 12.5 4.5 4.5L19 7.5"/></svg>
                <template v-else>1</template>
              </span>
              <span class="step-title">选择账户</span>
              <span class="step-note">统一认证中已启用、带手机号的账户</span>
            </div>
            <div v-if="adding.account" class="person-card">
              <span class="cx-avatar" :class="avatarTone(adding.account.userId)" aria-hidden="true">{{ accountLabel(adding.account).slice(0, 1).toUpperCase() }}</span>
              <span class="cx-who-copy"><strong>{{ accountLabel(adding.account) }}</strong><small class="cx-num">{{ adding.account.phone ? formatPhone(adding.account.phone) : '无手机号' }}</small></span>
              <button type="button" class="cx-link" :disabled="saving" @click="adding.account = null">重新选择</button>
            </div>
            <AccountSearch v-else :api="api" :exclude-ids="[]" @pick="pick" />
          </li>
          <li class="step" :class="{ done: adding.subjects.length > 0 }">
            <div class="step-head">
              <span class="step-mark" aria-hidden="true">
                <svg v-if="adding.subjects.length" width="12" height="12" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="3" stroke-linecap="round" stroke-linejoin="round"><path d="m5 12.5 4.5 4.5L19 7.5"/></svg>
                <template v-else>2</template>
              </span>
              <span class="step-title">负责学科</span>
              <span class="step-note">至少一个</span>
            </div>
            <SubjectPicker v-model="adding.subjects" :options="SUBJECTS" label="负责学科" :disabled="saving" />
          </li>
        </ol>
        <p class="dialog-note">新教师默认不开通学生端权限，可在列表中随时开通。</p>
        <p v-if="formError" class="cx-alert dialog-gap" role="alert">{{ formError }}</p>
      </template>
      <template #footer>
        <button type="button" class="cx-btn" :disabled="saving" @click="adding = null">取消</button>
        <button type="button" class="cx-btn cx-btn-primary" :disabled="saving" @click="grant">{{ saving ? '正在保存…' : '添加教师' }}</button>
      </template>
    </ConsoleDialog>

    <ConsoleDialog :open="editing !== null" title="负责学科" width="560px" :locked="saving" @close="editing = null">
      <template v-if="editing">
        <div class="person-card">
          <span class="cx-avatar" :class="avatarTone(editing.row.userId || editing.row.phone)" aria-hidden="true">{{ initial(editing.row) }}</span>
          <span class="cx-who-copy">
            <strong>{{ nameOf(editing.row) }}</strong>
            <small class="cx-num">{{ editing.row.phone ? formatPhone(editing.row.phone) : '无手机号' }}</small>
          </span>
        </div>
        <SubjectPicker
          v-model="editing.subjects"
          :options="SUBJECTS"
          :baseline="editing.row.subjects"
          :label="`${nameOf(editing.row)} 的负责学科`"
          added-label="新增"
          removed-label="不再负责"
          :disabled="saving"
        />
        <p v-if="formError" class="cx-alert dialog-gap" role="alert">{{ formError }}</p>
      </template>
      <template #footer>
        <button type="button" class="cx-btn" :disabled="saving" @click="editing = null">取消</button>
        <button type="button" class="cx-btn cx-btn-primary" :disabled="saving || !subjectsChanged" @click="saveSubjects">{{ saving ? '正在保存…' : '保存' }}</button>
      </template>
    </ConsoleDialog>

    <ConsoleDialog :open="accessRow !== null" title="学生端权限" width="480px" :locked="saving" @close="accessRow = null">
      <template v-if="accessRow">
        <div class="person-card">
          <span class="cx-avatar" :class="avatarTone(accessRow.userId || accessRow.phone)" aria-hidden="true">{{ initial(accessRow) }}</span>
          <span class="cx-who-copy">
            <strong>{{ nameOf(accessRow) }}</strong>
            <small>学生端权限：{{ accessRow.studentPortalEnabled ? '已开通' : '未开通' }}</small>
          </span>
        </div>
        <div class="access-change" :class="accessRow.studentPortalEnabled ? 'is-off' : 'is-on'">
          <span class="access-change-icon" aria-hidden="true">
            <svg v-if="accessRow.studentPortalEnabled" width="18" height="18" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round"><rect x="5" y="11" width="14" height="9" rx="2"/><path d="M8 11V8a4 4 0 0 1 8 0v3"/></svg>
            <svg v-else width="18" height="18" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round"><rect x="5" y="11" width="14" height="9" rx="2"/><path d="M8 11V8a4 4 0 0 1 7.6-1.7"/></svg>
          </span>
          <span>
            <strong>{{ accessRow.studentPortalEnabled ? '关闭后只可进入教师端' : '开通后可切换到学生端' }}</strong>
            <small>{{ accessRow.studentPortalEnabled ? '这个账户将不能再以学生身份查看或操作关联的学生档案。' : '切换后以学生身份操作此账户关联的所有学生档案。' }}</small>
          </span>
        </div>
        <p v-if="formError" class="cx-alert dialog-gap" role="alert">{{ formError }}</p>
      </template>
      <template #footer>
        <button type="button" class="cx-btn" :disabled="saving" @click="accessRow = null">取消</button>
        <button type="button" class="cx-btn" :class="accessRow?.studentPortalEnabled ? 'cx-btn-danger' : 'cx-btn-primary'" :disabled="saving" @click="saveStudentAccess">{{ saving ? '正在保存…' : accessRow?.studentPortalEnabled ? '关闭学生端权限' : '开通学生端权限' }}</button>
      </template>
    </ConsoleDialog>

    <ConsoleDialog :open="removing !== null" title="移除教师" width="440px" :locked="saving" @close="removing = null">
      <template v-if="removing">
        <div class="person-card is-danger">
          <span class="cx-avatar" :class="avatarTone(removing.userId || removing.phone)" aria-hidden="true">{{ initial(removing) }}</span>
          <span class="cx-who-copy">
            <strong>{{ nameOf(removing) }}</strong>
            <small>{{ subjectSummary(removing.subjects) }}</small>
          </span>
        </div>
        <p>确定移除教师「{{ nameOf(removing) }}」吗？移除后这个账户不能再登录教师门户。</p>
      </template>
      <p v-if="formError" class="cx-alert dialog-gap" role="alert">{{ formError }}</p>
      <template #footer>
        <button type="button" class="cx-btn" :disabled="saving" @click="removing = null">取消</button>
        <button type="button" class="cx-btn cx-btn-danger" :disabled="saving" @click="revoke">{{ saving ? '正在移除…' : '移除' }}</button>
      </template>
    </ConsoleDialog>

    <ConsoleToast v-model="notice" />
  </section>
</template>

<script setup lang="ts">
import { computed, defineComponent, h, onBeforeUnmount, onMounted, reactive, ref, watch } from 'vue'
import AccountSearch from '@shared/components/console/AccountSearch.vue'
import ConsolePager from '@shared/components/console/ConsolePager.vue'
import ConsoleToast from '@shared/components/console/ConsoleToast.vue'
import SubjectPicker from '@shared/components/console/SubjectPicker.vue'
import ConsoleDialog from '@shared/components/layout/ConsoleDialog.vue'
import { accountLabel, type ConsoleAccount } from '@shared/utils/consoleAccounts'
import { formatDate, formatPhone, relativeDay, subjectGlyph } from '@shared/utils/consoleLists'
import { avatarTone } from '@shared/composables/useConsoleCopy'
import { vScrollFade } from '@shared/utils/scrollFade'
import { consoleErrorMessage, type ConsoleApi } from '@shared/utils/consoleApi'
import { SUBJECTS, formatTime, label } from './options'

interface TeacherRow { id: number, userId: string | null, phone: string, username: string | null, subjects: number[], studentPortalEnabled: boolean, createdAt: number }
interface TeacherPage { items: TeacherRow[], total: number, page: number, pageSize: number }
type SearchAccount = ConsoleAccount & { isTeacher?: boolean }

const props = defineProps<{ api: ConsoleApi }>()

const PAGE_SIZE = 20
const SEARCH_DELAY = 300
const page = ref<TeacherPage | null>(null)
const loading = ref(false)
const error = ref('')
const notice = ref('')
const filters = reactive({ keyword: '' })
// The filters of the last search; paging and reloads use these, not text typed since.
const applied = reactive({ keyword: '', subject: 0 })
// The unfiltered total, for the count beside the title.
const totalAll = ref<number | null>(null)
const searchInput = ref<HTMLInputElement | null>(null)
const adding = ref<{ account: SearchAccount | null, subjects: number[] } | null>(null)
const editing = ref<{ row: TeacherRow, subjects: number[] } | null>(null)
const removing = ref<TeacherRow | null>(null)
const accessRow = ref<TeacherRow | null>(null)
const saving = ref(false)
const formError = ref('')
let sequence = 0
let searchTimer: ReturnType<typeof setTimeout> | undefined

/** Nine subject glyphs in a fixed order, the assigned ones lit, then the count. */
const SubjectDots = defineComponent({
  props: { values: { type: Array as () => number[], required: true } },
  setup: (dots) => () => [
    ...SUBJECTS.map(s => h('span', {
      class: ['subject-dot', { 'is-on': dots.values.includes(s.value) }],
      title: `${s.label}：${dots.values.includes(s.value) ? '负责' : '不负责'}`,
      'aria-hidden': 'true',
    }, subjectGlyph(s.label))),
    h('span', { class: 'subject-count cx-num', 'aria-hidden': 'true' }, `${dots.values.length} 科`),
  ],
})

const filtered = computed(() => Boolean(applied.keyword || applied.subject))
const nameOf = (row: TeacherRow) => row.username || (row.phone ? formatPhone(row.phone) : '未命名')
const initial = (row: TeacherRow) => (row.username || '师').slice(0, 1).toUpperCase()
const subjectSummary = (values: number[]) => values.length ? `负责${values.map(v => label(SUBJECTS, v)).join('、')}` : '没有负责学科'

const subjectsChanged = computed(() => {
  const current = editing.value
  if (!current) return false
  const before = current.row.subjects
  return before.length !== current.subjects.length || before.some(v => !current.subjects.includes(v))
})

watch([adding, editing, removing, accessRow], () => { formError.value = '' })

// Typing searches by itself after a short pause; Enter searches at once.
watch(() => filters.keyword, (value) => {
  clearTimeout(searchTimer)
  if (value.trim() === applied.keyword) return
  searchTimer = setTimeout(search, SEARCH_DELAY)
})

async function load(target = 1) {
  const current = ++sequence
  loading.value = true
  const query = new URLSearchParams({ page: String(target), pageSize: String(PAGE_SIZE) })
  if (applied.keyword) query.set('keyword', applied.keyword)
  if (applied.subject) query.set('subject', String(applied.subject))
  try {
    const result = await props.api.get<TeacherPage>(`/api/console/teachers?${query}`)
    if (current !== sequence) return
    // Removing the last row of the last page leaves an empty page behind; show the one before.
    if (result.items.length === 0 && result.total > 0 && target > 1) {
      void load(Math.min(target - 1, Math.ceil(result.total / PAGE_SIZE)))
      return
    }
    page.value = result
    if (!filtered.value) totalAll.value = result.total
    error.value = ''
  } catch (e) {
    if (current === sequence) error.value = consoleErrorMessage(e)
  } finally {
    if (current === sequence) loading.value = false
  }
}

function search() {
  clearTimeout(searchTimer)
  applied.keyword = filters.keyword.trim()
  void load(1)
}

function pickSubject(value: number) {
  if (applied.subject === value) return
  applied.subject = value
  search()
}

function clearKeyword() {
  if (!filters.keyword && !applied.keyword) return
  filters.keyword = ''
  search()
}

function clearFilters() {
  filters.keyword = ''
  applied.subject = 0
  search()
}

function openAdd() {
  adding.value = { account: null, subjects: [] }
}

function openSubjects(row: TeacherRow) {
  if (!row.userId) return
  editing.value = { row, subjects: [...row.subjects] }
}

function pick(account: SearchAccount) {
  if (!adding.value) return
  if (account.isTeacher) { formError.value = '这个账户已经是教师'; return }
  formError.value = ''
  adding.value.account = account
}

async function run(action: () => Promise<string>) {
  saving.value = true
  formError.value = ''
  try {
    notice.value = await action()
    await load(page.value?.page ?? 1)
  } catch (e) {
    formError.value = consoleErrorMessage(e)
  } finally {
    saving.value = false
  }
}

/** Keeps the count beside the title right while a filter hides the unfiltered total. */
function countChange(delta: number) {
  if (totalAll.value !== null && filtered.value) totalAll.value = Math.max(0, totalAll.value + delta)
}

function grant() {
  const current = adding.value
  if (!current) return
  if (!current.account) { formError.value = '请先选择账户'; return }
  if (current.subjects.length === 0) { formError.value = '请至少选择一个学科'; return }
  const account = current.account
  void run(async () => {
    await props.api.post('/api/console/teachers', { userId: account.userId, subjects: current.subjects })
    adding.value = null
    countChange(1)
    return `已添加教师「${accountLabel(account)}」`
  })
}

function saveSubjects() {
  const current = editing.value
  if (!current?.row.userId) return
  if (current.subjects.length === 0) { formError.value = '请至少选择一个学科'; return }
  void run(async () => {
    await props.api.put(`/api/console/teachers/${current.row.userId}/subjects`, { subjects: current.subjects })
    editing.value = null
    return `已更新「${nameOf(current.row)}」的学科`
  })
}

function saveStudentAccess() {
  const row = accessRow.value
  if (!row?.userId || saving.value) return
  void run(async () => {
    await props.api.put(`/api/console/teachers/${row.userId}/student-access`, { enabled: !row.studentPortalEnabled })
    accessRow.value = null
    return `已${row.studentPortalEnabled ? '关闭' : '开通'}「${nameOf(row)}」的学生端权限`
  })
}

function revoke() {
  const row = removing.value
  if (!row) return
  void run(async () => {
    await props.api.del(row.userId ? `/api/console/teachers/${row.userId}` : `/api/console/teachers/by-phone/${row.phone}`)
    removing.value = null
    countChange(-1)
    return `已移除教师「${nameOf(row)}」`
  })
}

/** "/" jumps to the search, unless the reader is typing or a dialog is open. */
function onKeydown(event: KeyboardEvent) {
  if (event.key !== '/' || event.ctrlKey || event.metaKey || event.altKey) return
  const target = event.target as HTMLElement | null
  if (target?.closest('input, textarea, select, [contenteditable="true"], [role="dialog"]')) return
  if (adding.value || editing.value || removing.value || accessRow.value) return
  event.preventDefault()
  searchInput.value?.focus()
  searchInput.value?.select()
}

onMounted(() => {
  window.addEventListener('keydown', onKeydown)
  void load(1)
})

onBeforeUnmount(() => {
  window.removeEventListener('keydown', onKeydown)
  clearTimeout(searchTimer)
})
</script>

<style scoped>
.head-count {
  display: inline-grid;
  place-items: center;
  min-width: 30px;
  height: 24px;
  margin-left: 10px;
  padding: 0 9px;
  border-radius: var(--radius-full);
  background: color-mix(in srgb, var(--color-brand) 10%, var(--paper-high));
  color: var(--color-brand);
  font-family: var(--font-sans);
  font-size: 13px;
  font-weight: 600;
  letter-spacing: 0;
  vertical-align: 4px;
}

.sr-only {
  position: absolute;
  width: 1px;
  height: 1px;
  overflow: hidden;
  clip: rect(0 0 0 0);
  white-space: nowrap;
}

/* ---------- Load error with retry ---------- */

.load-error {
  align-items: center;
}

.load-error > span {
  flex: 1;
}

.load-error .cx-link {
  height: 26px;
  margin: -4px -6px -4px 0;
  color: inherit;
  font-weight: 600;
}

/* ---------- List card and loading bar ---------- */

.list-card {
  position: relative;
}

.list-card::before {
  content: "";
  position: absolute;
  top: 0;
  left: 0;
  z-index: 2;
  width: 40%;
  height: 2px;
  background: var(--color-brand);
  opacity: 0;
  transform: translateX(-100%);
  pointer-events: none;
}

.list-card.is-loading::before {
  opacity: 1;
  animation: teachers-progress 1s var(--ease-in-out-quart, ease-in-out) infinite;
}

@keyframes teachers-progress {
  to { transform: translateX(250%); }
}

/* ---------- Search ---------- */

.list-toolbar {
  border-bottom: 0;
  padding-bottom: 6px;
}

.search-box {
  position: relative;
  display: inline-flex;
  flex: 0 1 320px;
  min-width: 0;
}

.search-icon {
  position: absolute;
  top: 50%;
  left: 11px;
  color: var(--color-text-muted);
  transform: translateY(-50%);
  pointer-events: none;
}

.keyword {
  width: 100%;
  padding-left: 33px;
  padding-right: 36px;
}

/* The native clear button is replaced by one that also clears the applied search. */
.keyword::-webkit-search-cancel-button {
  display: none;
}

.search-clear,
.search-key {
  position: absolute;
  top: 50%;
  right: 8px;
  transform: translateY(-50%);
}

.search-clear {
  width: 22px;
  height: 22px;
  display: grid;
  place-items: center;
  padding: 0;
  border: 0;
  border-radius: 50%;
  background: color-mix(in srgb, var(--ink) 8%, transparent);
  color: var(--color-text-secondary);
  cursor: pointer;
}

.search-clear:hover {
  background: color-mix(in srgb, var(--ink) 14%, transparent);
  color: var(--color-text-primary);
}

.search-clear:focus-visible {
  outline: 2px solid var(--color-brand);
  outline-offset: 1px;
}

.search-key {
  min-width: 20px;
  height: 20px;
  display: grid;
  place-items: center;
  border: 1px solid var(--color-border);
  border-bottom-width: 2px;
  border-radius: 5px;
  background: var(--paper);
  color: var(--color-text-muted);
  font-family: var(--font-mono);
  font-size: 11px;
  line-height: 1;
  pointer-events: none;
}

.search-box:focus-within .search-key {
  opacity: 0;
}

.cx-toolbar-end {
  display: inline-flex;
  align-items: center;
  gap: 4px;
}

.reset {
  height: 24px;
  margin-left: 8px;
  font-size: 12.5px;
}

/* ---------- Subject filter ---------- */

.subject-filter {
  display: flex;
  align-items: center;
  gap: 12px;
  padding: 4px 14px 12px 16px;
  border-bottom: 1px solid var(--color-border-subtle);
  background: color-mix(in srgb, var(--paper) 45%, var(--paper-high));
}

.filter-label {
  flex: none;
  color: var(--color-text-muted);
  font-size: 12px;
}

.subject-chips {
  display: flex;
  gap: 6px;
  min-width: 0;
  overflow-x: auto;
  scrollbar-width: none;
}

.subject-chips::-webkit-scrollbar {
  display: none;
}

.subject-chips .cx-chip {
  height: 28px;
  padding: 0 11px;
}

.subject-chips .cx-chip:focus-visible {
  outline: 2px solid var(--color-brand);
  outline-offset: 1px;
}

/* ---------- Table cells ---------- */

.th-with-hint {
  display: inline-flex;
  align-items: baseline;
  gap: 8px;
}

.th-with-hint small {
  color: var(--color-text-muted);
  font-size: 11px;
  font-weight: 400;
  letter-spacing: 0;
}

.teachers-table td {
  padding-top: 11px;
  padding-bottom: 11px;
}

.teachers-table .teacher-name {
  font-size: 14px;
}

.cell-subjects,
.cell-access,
.cell-created {
  white-space: nowrap;
}

.teachers-table .cx-who-copy small {
  white-space: nowrap;
}

.legacy {
  display: inline-block;
  height: 18px;
  margin-left: 8px;
  padding: 0 6px;
  border: 1px dashed color-mix(in srgb, var(--color-accent-orange) 45%, transparent);
  border-radius: 5px;
  color: var(--color-accent-orange);
  font-size: 11px;
  font-weight: 400;
  line-height: 16px;
  vertical-align: 1px;
  white-space: nowrap;
  cursor: help;
}

.is-legacy .cx-who-copy strong {
  color: var(--color-text-tertiary);
  font-weight: 500;
}

/* The subject grid: every subject keeps its place, so rows compare at a glance. */
.subject-strip {
  display: inline-flex;
  align-items: center;
  gap: 4px;
  margin: -5px -8px;
  padding: 5px 8px;
  border: 1px solid transparent;
  border-radius: 10px;
  background: transparent;
  color: inherit;
  font: inherit;
  cursor: pointer;
  transition: background 0.15s ease, border-color 0.15s ease;
}

.subject-strip:hover {
  border-color: var(--color-border);
  background: var(--paper-high);
}

.subject-strip:focus-visible {
  outline: 2px solid var(--color-brand);
  outline-offset: 1px;
}

.subject-strip.is-static {
  cursor: default;
}

.subject-strip.is-static:hover {
  border-color: transparent;
  background: transparent;
}

.subject-strip :deep(.subject-dot) {
  width: 22px;
  height: 22px;
  flex: none;
  display: grid;
  place-items: center;
  border-radius: 6px;
  background: color-mix(in srgb, var(--ink) 3.5%, transparent);
  color: color-mix(in srgb, var(--ink) 26%, transparent);
  font-family: var(--font-display);
  font-size: 11.5px;
  line-height: 1;
}

.subject-strip :deep(.subject-dot.is-on) {
  background: color-mix(in srgb, var(--color-brand) 14%, var(--paper-high));
  color: var(--color-brand);
  font-weight: 600;
}

.subject-strip :deep(.subject-count) {
  min-width: 30px;
  margin-left: 6px;
  color: var(--color-text-tertiary);
  font-size: 12px;
  text-align: left;
  white-space: nowrap;
}

.subject-edit {
  color: var(--color-text-tertiary);
  opacity: 0;
  transition: opacity 0.15s ease;
}

.subject-strip:hover .subject-edit,
.subject-strip:focus-visible .subject-edit {
  opacity: 1;
}

/* Student access reads as a switch; it confirms before anything changes. */
.access {
  display: inline-flex;
  align-items: center;
  gap: 8px;
  height: 30px;
  margin: -4px -8px;
  padding: 0 10px 0 8px;
  border: 1px solid transparent;
  border-radius: var(--radius-full);
  background: transparent;
  color: var(--color-text-tertiary);
  font: inherit;
  font-size: 12.5px;
  white-space: nowrap;
  cursor: pointer;
  transition: background 0.15s ease, border-color 0.15s ease, color 0.15s ease;
}

.access-track {
  position: relative;
  width: 30px;
  height: 18px;
  flex: none;
  border-radius: var(--radius-full);
  background: color-mix(in srgb, var(--ink) 16%, transparent);
  transition: background 0.2s var(--ease-out-quart, ease);
}

.access-track::after {
  content: "";
  position: absolute;
  top: 2px;
  left: 2px;
  width: 14px;
  height: 14px;
  border-radius: 50%;
  background: #fff;
  box-shadow: 0 1px 2px rgba(24, 34, 28, 0.28);
  transition: transform 0.22s var(--ease-out-quart, ease);
}

.access.on {
  color: var(--color-accent-green);
  font-weight: 500;
}

.access.on .access-track {
  background: var(--color-accent-green);
}

.access.on .access-track::after {
  transform: translateX(12px);
}

.access:hover:not(:disabled) {
  border-color: var(--color-border);
  background: var(--paper-high);
}

.access:disabled {
  cursor: not-allowed;
  opacity: 0.45;
}

.access:focus-visible {
  outline: 2px solid var(--color-brand);
  outline-offset: 1px;
}

.created {
  display: inline-flex;
  flex-direction: column;
  line-height: 1.35;
}

.created > span {
  font-size: 13px;
}

.created small {
  color: var(--color-text-muted);
  font-size: 11.5px;
}

/* ---------- Row actions ---------- */

.row-actions {
  display: inline-flex;
  align-items: center;
  gap: 6px;
}

.action-btn {
  display: inline-flex;
  align-items: center;
  gap: 5px;
  height: 30px;
  padding: 0 11px;
  border: 1px solid var(--color-border);
  border-radius: 9px;
  background: var(--paper-high);
  color: var(--color-text-secondary);
  font: inherit;
  font-size: 12.5px;
  font-weight: 500;
  white-space: nowrap;
  cursor: pointer;
  transition: background 0.15s ease, color 0.15s ease, border-color 0.15s ease, box-shadow 0.15s ease;
}

.action-btn svg {
  color: var(--color-text-tertiary);
  transition: color 0.15s ease;
}

.teachers-table tbody tr:hover .action-btn:not(:disabled) {
  border-color: var(--color-border-hover);
  box-shadow: var(--shadow-rest);
}

.action-btn:hover:not(:disabled) {
  background: color-mix(in srgb, var(--color-brand) 7%, var(--paper-high));
  color: var(--color-brand);
}

.action-btn:hover:not(:disabled) svg {
  color: var(--color-brand);
}

.action-btn:disabled {
  cursor: not-allowed;
  opacity: 0.45;
}

.action-btn:focus-visible {
  outline: 2px solid var(--color-brand);
  outline-offset: 1px;
}

/* ---------- Dialogs ---------- */

.steps {
  display: grid;
  gap: 18px;
  margin: 0;
  padding: 0;
  list-style: none;
}

.step-head {
  display: flex;
  align-items: center;
  gap: 9px;
  margin-bottom: 10px;
}

.step-mark {
  width: 22px;
  height: 22px;
  flex: none;
  display: grid;
  place-items: center;
  border: 1px solid var(--color-border-hover);
  border-radius: 50%;
  color: var(--color-text-secondary);
  font-size: 11.5px;
  font-weight: 600;
  transition: background 0.2s ease, border-color 0.2s ease, color 0.2s ease;
}

.step.done .step-mark {
  border-color: var(--color-brand);
  background: var(--color-brand);
  color: var(--paper-high);
}

.step-title {
  color: var(--color-text-primary);
  font-size: 13.5px;
  font-weight: 600;
}

.step-note {
  color: var(--color-text-muted);
  font-size: 12px;
}

.person-card {
  display: flex;
  align-items: center;
  gap: 11px;
  margin-bottom: 16px;
  padding: 10px 12px;
  border: 1px solid var(--color-border-subtle);
  border-radius: 12px;
  background: color-mix(in srgb, var(--paper) 45%, var(--paper-high));
}

.step .person-card {
  margin-bottom: 0;
}

.person-card .cx-who-copy {
  flex: 1;
}

.person-card small {
  color: var(--color-text-tertiary);
  font-size: 12px;
}

.person-card .cx-link {
  margin-right: -6px;
}

.person-card.is-danger {
  border-color: var(--color-accent-red-border);
  background: var(--color-accent-red-bg);
}

.access-change {
  --tone: var(--color-accent-green);
  display: flex;
  align-items: flex-start;
  gap: 12px;
  padding: 12px 14px;
  border: 1px solid color-mix(in srgb, var(--tone) 28%, transparent);
  border-radius: 12px;
  background: color-mix(in srgb, var(--tone) 7%, var(--paper-high));
}

.access-change.is-off {
  --tone: var(--color-accent-orange);
}

.access-change-icon {
  width: 34px;
  height: 34px;
  flex: none;
  display: grid;
  place-items: center;
  border-radius: 10px;
  background: color-mix(in srgb, var(--tone) 14%, var(--paper-high));
  color: var(--tone);
}

.access-change strong {
  display: block;
  color: var(--color-text-primary);
  font-size: 13.5px;
  font-weight: 600;
  line-height: 1.5;
}

.access-change small {
  display: block;
  margin-top: 2px;
  color: var(--color-text-secondary);
  font-size: 12.5px;
  line-height: 1.6;
}

.dialog-note {
  margin-top: 16px;
  color: var(--color-text-tertiary);
  font-size: 12.5px;
  line-height: 1.6;
}

.dialog-gap {
  margin-top: 14px;
}

/* ---------- Narrow screens ---------- */

@media (max-width: 1100px) {
  .th-with-hint small {
    display: none;
  }
}

/* Beside the console sidebar on laptops and tablets: drop the date column and the action
   label so the subject grid and the actions stay in view without sideways scrolling. */
@media (min-width: 641px) and (max-width: 1180px) {
  .teachers-table th,
  .teachers-table td {
    padding-left: 12px;
    padding-right: 12px;
  }

  .teachers-table .th-created,
  .teachers-table .cell-created {
    display: none;
  }

  .action-label {
    position: absolute;
    width: 1px;
    height: 1px;
    overflow: hidden;
    clip: rect(0 0 0 0);
  }

  .action-btn {
    width: 32px;
    justify-content: center;
    padding: 0;
  }

  .subject-strip {
    gap: 3px;
  }

  .subject-strip :deep(.subject-dot) {
    width: 20px;
    height: 20px;
    font-size: 11px;
  }
}

@media (max-width: 640px) {
  .search-box {
    flex: 1 1 100%;
  }

  .keyword {
    height: 40px;
  }

  .search-key {
    display: none;
  }

  .list-toolbar .cx-toolbar-end {
    width: auto;
  }

  .subject-filter {
    padding: 2px 0 12px 14px;
  }

  .subject-chips {
    padding-right: 14px;
  }

  /* A row is a compact card: who and access, the subject grid, then date and actions. */
  .teachers-table tbody tr {
    grid-template-columns: minmax(0, 1fr) auto;
    gap: 12px;
    padding: 14px;
  }

  .teachers-table td {
    padding: 0;
  }

  .teachers-table td.cx-cell-main {
    grid-area: 1 / 1;
    margin-bottom: 0;
  }

  .teachers-table td.cell-access {
    grid-area: 1 / 2;
    justify-content: flex-end;
  }

  .access {
    margin: 0 -6px 0 0;
  }

  .teachers-table td.cell-subjects {
    grid-area: 2 / 1 / 3 / -1;
    justify-content: flex-start;
    overflow-x: auto;
    scrollbar-width: none;
  }

  .subject-strip {
    margin: 0;
    padding: 0;
  }

  .subject-strip:hover {
    border-color: transparent;
    background: transparent;
  }

  .subject-edit {
    opacity: 1;
  }

  .teachers-table td.cell-created {
    grid-area: 3 / 1;
    justify-content: flex-start;
  }

  .created {
    flex-direction: row;
    align-items: baseline;
    gap: 6px;
  }

  .teachers-table td.cx-actions {
    grid-area: 3 / 2;
    margin-top: 0;
    padding: 0;
    border-top: 0;
  }

  .teachers-table td.cell-created,
  .teachers-table td.cx-actions {
    align-self: center;
  }

  .action-btn {
    height: 34px;
  }

  .step-note {
    display: none;
  }
}

@media (prefers-reduced-motion: reduce) {
  .list-card.is-loading::before {
    animation: none;
    width: 100%;
    transform: none;
    opacity: 0.5;
  }

  .access-track,
  .access-track::after {
    transition: none;
  }
}
</style>
