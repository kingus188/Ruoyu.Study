<template>
  <section class="students">
    <div class="cx-page-head">
      <div>
        <p class="cx-eyebrow">STUDENTS</p>
        <h1>学生管理<span v-if="totalAll !== null" class="head-count cx-num">{{ totalAll }}</span></h1>
        <p>学生档案、关联的登录账户和开放学科。数据由学生服务保存。</p>
      </div>
      <button type="button" class="cx-btn cx-btn-primary" :disabled="!options" @click="openCreate">
        <svg width="15" height="15" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2.2" stroke-linecap="round" aria-hidden="true"><path d="M12 5v14M5 12h14"/></svg>新建学生
      </button>
    </div>

    <div v-if="warning" class="cx-alert cx-alert-warn load-error" role="alert">
      <span>{{ warning }}</span>
      <button type="button" class="cx-link" @click="warning = ''">知道了</button>
    </div>

    <div v-if="error" class="cx-alert load-error" role="alert">
      <span>{{ error }}</span>
      <button type="button" class="cx-link" :disabled="loading" @click="retry">重试</button>
    </div>

    <div class="cx-card list-card" :class="{ 'is-loading': loading && page }">
      <form class="cx-toolbar list-toolbar" role="search" @submit.prevent="search">
        <span class="search-box">
          <input
            ref="searchInput"
            v-model="filters.name"
            class="cx-input cx-search name-filter"
            type="search"
            placeholder="按姓名搜索"
            aria-label="按姓名搜索"
            aria-keyshortcuts="/"
            @keydown.esc="clearName"
          >
          <button v-if="filters.name" type="button" class="search-clear" aria-label="清除姓名" @click="clearName">
            <svg width="12" height="12" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2.6" stroke-linecap="round" aria-hidden="true"><path d="M6 6l12 12M18 6 6 18"/></svg>
          </button>
          <kbd v-else class="search-key" aria-hidden="true">/</kbd>
        </span>
        <select v-model.number="filters.grade" class="cx-select grade-filter" aria-label="年级" @change="search">
          <option :value="0">全部年级</option>
          <option v-for="g in options?.grades ?? []" :key="g.value" :value="g.value">{{ g.label }}</option>
        </select>
        <span v-if="page" class="cx-toolbar-end" aria-live="polite">
          <template v-if="applied.name || applied.grade">找到 <b>{{ page.total }}</b> 名</template>
          <template v-else>共 <b>{{ page.total }}</b> 名学生</template>
        </span>
      </form>

      <div v-if="applied.name || applied.grade" class="filter-strip">
        <span class="filter-label">筛选</span>
        <button v-if="applied.name" type="button" class="filter-chip" :aria-label="`移除姓名条件：${applied.name}`" @click="clearName">
          姓名含「{{ applied.name }}」<svg width="11" height="11" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2.6" stroke-linecap="round" aria-hidden="true"><path d="M6 6l12 12M18 6 6 18"/></svg>
        </button>
        <button v-if="applied.grade" type="button" class="filter-chip" :aria-label="`移除年级条件：${gradeLabel(applied.grade)}`" @click="clearGrade">
          {{ gradeLabel(applied.grade) }}<svg width="11" height="11" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2.6" stroke-linecap="round" aria-hidden="true"><path d="M6 6l12 12M18 6 6 18"/></svg>
        </button>
        <button type="button" class="cx-link filter-reset" @click="clearFilters">清除全部</button>
      </div>

      <div v-if="loading && !page" class="cx-skeleton" aria-busy="true" aria-label="正在加载"><span v-for="n in 6" :key="n"></span></div>
      <div v-else-if="page && page.items.length === 0" class="cx-state">
        <span class="cx-state-icon" aria-hidden="true"><svg width="22" height="22" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.7" stroke-linecap="round" stroke-linejoin="round"><path d="M3 9.5 12 5l9 4.5-9 4.5z"/><path d="M7 11.5v4c1.4 1.3 3.1 2 5 2s3.6-.7 5-2v-4"/></svg></span>
        <strong>{{ applied.name || applied.grade ? '没有符合条件的学生' : '还没有学生' }}</strong>
        <span v-if="applied.name || applied.grade">换个姓名或年级再试试</span>
        <span v-else>新建第一名学生，并关联家长或学生的登录账户。</span>
        <button v-if="applied.name || applied.grade" type="button" class="cx-btn" @click="clearFilters">清除筛选</button>
        <button v-else type="button" class="cx-btn cx-btn-primary" :disabled="!options" @click="openCreate">新建学生</button>
      </div>
      <div v-else-if="page" class="cx-table-wrap">
        <table class="cx-table students-table" :aria-busy="loading">
          <thead>
            <tr>
              <th>学生</th>
              <th>年级</th>
              <th>
                <span class="th-with-hint">开放学科<small v-if="options">点击修改</small></span>
              </th>
              <th class="th-created">创建</th>
              <th class="cx-actions"><span class="sr-only">操作</span></th>
            </tr>
          </thead>
          <tbody>
            <tr v-for="row in page.items" :key="row.id">
              <td class="cx-cell-main">
                <div class="cx-who">
                  <span class="cx-avatar" :class="avatarTone(row.id)" aria-hidden="true">{{ row.name.slice(0, 1) }}</span>
                  <span class="cx-who-copy">
                    <strong class="student-name">{{ row.name }}</strong>
                    <small>
                      <button
                        type="button"
                        class="cx-copy"
                        :class="{ 'is-copied': copied === row.id, 'is-failed': failed === row.id }"
                        :title="`复制完整 ID：${row.id}`"
                        :aria-label="`复制 ${row.name} 的学生 ID`"
                        @click="copy(row.id)"
                      >{{ copied === row.id ? '已复制' : failed === row.id ? '复制失败' : row.id.slice(0, 8) }}<svg width="11" height="11" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true"><rect x="8" y="8" width="12" height="12" rx="2"/><path d="M16 8V6a2 2 0 0 0-2-2H6a2 2 0 0 0-2 2v8a2 2 0 0 0 2 2h2"/></svg></button>
                    </small>
                  </span>
                </div>
              </td>
              <td class="cell-grade">
                <span class="grade" :data-stage="gradeOf(row.grade).stage || null">
                  <i v-if="gradeOf(row.grade).stage">{{ gradeOf(row.grade).stage }}</i>{{ gradeOf(row.grade).year }}
                </span>
              </td>
              <td class="cell-subjects">
                <span v-if="row.openSubjects === null" class="cx-status cx-status--danger" title="学生服务没有返回这名学生的开放学科">读取失败</span>
                <button
                  v-else-if="options"
                  type="button"
                  class="subject-strip"
                  :aria-label="`修改 ${row.name} 的开放学科（${subjectSummary(row.openSubjects)}）`"
                  @click="openSubjects(row)"
                >
                  <span
                    v-for="s in options.subjects"
                    :key="s.value"
                    class="subject-dot"
                    :class="{ 'is-on': row.openSubjects.includes(s.value) }"
                    :title="`${s.label}：${row.openSubjects.includes(s.value) ? '已开放' : '未开放'}`"
                    aria-hidden="true"
                  >{{ subjectGlyph(s.label) }}</span>
                  <span class="subject-count cx-num" :class="{ 'is-none': row.openSubjects.length === 0 }">{{ row.openSubjects.length ? `${row.openSubjects.length} 科` : '未开放' }}</span>
                  <svg class="subject-edit" width="13" height="13" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true"><path d="M4 20h4L19 9a2.8 2.8 0 0 0-4-4L4 16z"/></svg>
                </button>
                <span v-else-if="row.openSubjects.length === 0" class="cx-muted">未开放</span>
                <span v-else class="cx-tags"><span v-for="s in row.openSubjects" :key="s" class="cx-tag">{{ subjectLabel(s) }}</span></span>
              </td>
              <td class="cell-created">
                <span class="created cx-num" :title="formatDate(row.createdAt)">
                  <span>{{ formatDate(row.createdAt) }}</span>
                  <small>{{ relativeDay(row.createdAt) }}</small>
                </span>
              </td>
              <td class="cx-actions">
                <span class="row-actions">
                  <span class="action-group">
                    <button type="button" class="action-btn" :aria-label="`编辑 ${row.name}`" title="编辑" @click="openEdit(row)">
                      <svg width="14" height="14" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true"><path d="M4 20h4L19 9a2.8 2.8 0 0 0-4-4L4 16z"/></svg><span class="action-label">编辑</span>
                    </button>
                    <button type="button" class="action-btn" :aria-label="`${row.name} 的登录账户`" title="登录账户" @click="accountsFor = row">
                      <svg width="14" height="14" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true"><circle cx="9" cy="8" r="3.5"/><path d="M2.5 20c.8-3.4 3.3-5.5 6.5-5.5s5.7 2.1 6.5 5.5"/><path d="M16 4.8a3.5 3.5 0 0 1 0 6.4M18.5 14.8c1.6.8 2.6 2.6 3 5.2"/></svg><span class="action-label">账户</span>
                    </button>
                  </span>
                  <button type="button" class="cx-icon-btn is-danger" :aria-label="`删除 ${row.name}`" title="删除" @click="deleting = row">
                    <svg width="15" height="15" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true"><path d="M4 7h16M10 11v6M14 11v6M6 7l1 12a2 2 0 0 0 2 2h6a2 2 0 0 0 2-2l1-12M9 7V4h6v3"/></svg>
                  </button>
                </span>
              </td>
            </tr>
          </tbody>
        </table>
      </div>
      <nav v-if="page && page.total > 0" class="cx-pager" aria-label="分页">
        <span class="cx-num">第 {{ rangeStart }}–{{ rangeEnd }} 名，共 {{ page.total }} 名</span>
        <span v-if="pageCount > 1" class="cx-pager-nav">
          <button type="button" class="cx-btn pager-step" :disabled="loading || page.page <= 1" aria-label="上一页" @click="load(page.page - 1)">
            <svg width="14" height="14" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2.2" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true"><path d="m15 6-6 6 6 6"/></svg>
          </button>
          <template v-for="(n, i) in pageWindow(page.page, pageCount)" :key="n || `gap-${i}`">
            <span v-if="n === 0" class="pager-gap" aria-hidden="true">…</span>
            <button
              v-else
              type="button"
              class="pager-num cx-num"
              :class="{ 'is-current': n === page.page }"
              :aria-current="n === page.page ? 'page' : undefined"
              :aria-label="`第 ${n} 页`"
              :disabled="loading"
              @click="n !== page.page && load(n)"
            >{{ n }}</button>
          </template>
          <button type="button" class="cx-btn pager-step" :disabled="loading || page.page >= pageCount" aria-label="下一页" @click="load(page.page + 1)">
            <svg width="14" height="14" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2.2" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true"><path d="m9 6 6 6-6 6"/></svg>
          </button>
        </span>
      </nav>
    </div>

    <!-- Create and edit share the profile fields; only creation links accounts and opens subjects. -->
    <ConsoleDialog :open="form !== null" :title="form?.id ? '编辑学生' : '新建学生'" :width="form?.id ? '480px' : '560px'" :locked="saving" @close="form = null">
      <template v-if="form">
        <div class="form-row">
          <label class="cx-field">
            <span>学生姓名</span>
            <input v-model="form.name" class="cx-input" maxlength="100" placeholder="例如：林知夏" autocomplete="off">
          </label>
          <label class="cx-field">
            <span>年级</span>
            <select v-model.number="form.grade" class="cx-select">
              <option :value="0" disabled>请选择年级</option>
              <option v-for="g in options?.grades ?? []" :key="g.value" :value="g.value">{{ g.label }}</option>
            </select>
          </label>
        </div>
        <template v-if="!form.id">
          <div class="cx-field">
            <span>关联的登录账户 <em class="field-note">至少一个</em></span>
            <div v-if="form.accounts.length" class="cx-list">
              <div v-for="a in form.accounts" :key="a.userId" class="cx-list-row">
                <div class="cx-who">
                  <span class="cx-avatar" :class="avatarTone(a.userId)" aria-hidden="true">{{ accountLabel(a).slice(0, 1).toUpperCase() }}</span>
                  <span class="cx-who-copy"><strong>{{ accountLabel(a) }}</strong><small>{{ a.phone || '无手机号' }}</small></span>
                </div>
                <button type="button" class="cx-link cx-link-danger" @click="form.accounts = form.accounts.filter(x => x.userId !== a.userId)">移除</button>
              </div>
            </div>
            <AccountSearch :api="api" :exclude-ids="form.accounts.map(a => a.userId)" @pick="a => form && form.accounts.push(a)" />
          </div>
          <div class="cx-field">
            <span>开放学科 <em class="field-note">可稍后再设置</em></span>
            <SubjectPicker v-model="form.subjects" :options="options?.subjects ?? []" label="开放学科" :disabled="saving" />
          </div>
        </template>
        <p v-if="formError" class="cx-alert" role="alert">{{ formError }}</p>
      </template>
      <template #footer>
        <button type="button" class="cx-btn" :disabled="saving" @click="form = null">取消</button>
        <button type="button" class="cx-btn cx-btn-primary" :disabled="saving" @click="saveForm">{{ saving ? '正在保存…' : form?.id ? '保存' : '新建' }}</button>
      </template>
    </ConsoleDialog>

    <ConsoleDialog :open="subjectsFor !== null" title="开放学科" width="560px" :locked="saving" @close="subjectsFor = null">
      <template v-if="subjectsFor">
        <div class="dialog-student">
          <span class="cx-avatar" :class="avatarTone(subjectsFor.row.id)" aria-hidden="true">{{ subjectsFor.row.name.slice(0, 1) }}</span>
          <span class="cx-who-copy">
            <strong>{{ subjectsFor.row.name }}</strong>
            <small>{{ gradeLabel(subjectsFor.row.grade) }}</small>
          </span>
        </div>
        <SubjectPicker
          v-model="subjectsFor.subjects"
          :options="options?.subjects ?? []"
          :baseline="subjectsFor.row.openSubjects"
          :label="`${subjectsFor.row.name} 的开放学科`"
          :disabled="saving"
        />
        <p class="dialog-note">新开放的学科从今天（北京时间）开始；已开放的保留原来的日期。</p>
        <p v-if="formError" class="cx-alert dialog-gap" role="alert">{{ formError }}</p>
      </template>
      <template #footer>
        <button type="button" class="cx-btn" :disabled="saving" @click="subjectsFor = null">取消</button>
        <button type="button" class="cx-btn cx-btn-primary" :disabled="saving || !subjectsChanged" @click="saveSubjects">{{ saving ? '正在保存…' : '保存' }}</button>
      </template>
    </ConsoleDialog>

    <ConsoleDialog :open="deleting !== null" title="删除学生" width="440px" :locked="saving" @close="deleting = null">
      <template v-if="deleting">
        <div class="dialog-student is-danger">
          <span class="cx-avatar" :class="avatarTone(deleting.id)" aria-hidden="true">{{ deleting.name.slice(0, 1) }}</span>
          <span class="cx-who-copy">
            <strong>{{ deleting.name }}</strong>
            <small>{{ gradeLabel(deleting.grade) }} · {{ deleting.id.slice(0, 8) }}</small>
          </span>
        </div>
        <p>确定删除学生「{{ deleting.name }}」吗？删除后无法恢复，关联的登录账户将不能再查看这名学生。</p>
      </template>
      <p v-if="formError" class="cx-alert dialog-gap" role="alert">{{ formError }}</p>
      <template #footer>
        <button type="button" class="cx-btn" :disabled="saving" @click="deleting = null">取消</button>
        <button type="button" class="cx-btn cx-btn-danger" :disabled="saving" @click="remove">{{ saving ? '正在删除…' : '删除' }}</button>
      </template>
    </ConsoleDialog>

    <StudentAccountsDialog :api="api" :student="accountsFor" @close="accountsFor = null" @changed="load(page?.page ?? 1)" />

    <Teleport to="body">
      <Transition name="students-toast">
        <div v-if="notice" class="students-toast" role="status">
          <svg width="16" height="16" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2.2" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true"><circle cx="12" cy="12" r="9"/><path d="m8 12.5 2.7 2.7L16 9.8"/></svg>
          <span>{{ notice }}</span>
          <button type="button" class="toast-close" aria-label="关闭提示" @click="notice = ''">
            <svg width="12" height="12" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2.4" stroke-linecap="round" aria-hidden="true"><path d="M6 6l12 12M18 6 6 18"/></svg>
          </button>
        </div>
      </Transition>
    </Teleport>
  </section>
</template>

<script setup lang="ts">
import { computed, onBeforeUnmount, onMounted, reactive, ref, watch } from 'vue'
import ConsoleDialog from '@shared/components/layout/ConsoleDialog.vue'
import { consoleErrorMessage, type ConsoleApi } from '@shared/utils/consoleApi'
import AccountSearch from '@shared/components/console/AccountSearch.vue'
import { avatarTone, useConsoleCopy } from '@shared/composables/useConsoleCopy'
import StudentAccountsDialog from './StudentAccountsDialog.vue'
import SubjectPicker from './SubjectPicker.vue'
import {
  accountLabel, formatDate, gradeParts, optionLabel, pageWindow, relativeDay, subjectGlyph,
  type ConsoleAccount, type ConsoleOption, type ConsoleStudentPage, type ConsoleStudentRow,
} from './students'

const props = defineProps<{ api: ConsoleApi }>()

const PAGE_SIZE = 20
const SEARCH_DELAY = 300
const NOTICE_TIME = 4500
const options = ref<{ grades: ConsoleOption[], subjects: ConsoleOption[] } | null>(null)
const page = ref<ConsoleStudentPage | null>(null)
const loading = ref(false)
const error = ref('')
const notice = ref('')
// A change that only partly succeeded; it stays on the page until dismissed.
const warning = ref('')
const filters = reactive({ name: '', grade: 0 })
// The filters of the last search; paging and reloads use these, not text typed since.
const applied = reactive({ name: '', grade: 0 })
// The unfiltered total, for the count beside the title.
const totalAll = ref<number | null>(null)
const searchInput = ref<HTMLInputElement | null>(null)

interface StudentForm { id: string | null, name: string, grade: number, accounts: ConsoleAccount[], subjects: number[] }
const form = ref<StudentForm | null>(null)
const subjectsFor = ref<{ row: ConsoleStudentRow, subjects: number[] } | null>(null)
const deleting = ref<ConsoleStudentRow | null>(null)
const accountsFor = ref<ConsoleStudentRow | null>(null)
const saving = ref(false)
const formError = ref('')
let loadSequence = 0
let searchTimer: ReturnType<typeof setTimeout> | undefined
let noticeTimer: ReturnType<typeof setTimeout> | undefined

const { copied, failed, copy } = useConsoleCopy()
const pageCount = computed(() => Math.max(1, Math.ceil((page.value?.total ?? 0) / PAGE_SIZE)))
const rangeStart = computed(() => page.value ? (page.value.page - 1) * PAGE_SIZE + 1 : 0)
const rangeEnd = computed(() => page.value ? rangeStart.value + page.value.items.length - 1 : 0)
const gradeLabel = (value: number) => optionLabel(options.value?.grades ?? [], value)
const gradeOf = (value: number) => gradeParts(gradeLabel(value))
const subjectLabel = (value: number) => optionLabel(options.value?.subjects ?? [], value)
const subjectSummary = (values: number[]) => values.length ? `已开放：${values.map(subjectLabel).join('、')}` : '未开放'

const subjectsChanged = computed(() => {
  const current = subjectsFor.value
  if (!current) return false
  const before = current.row.openSubjects ?? []
  return before.length !== current.subjects.length || before.some(v => !current.subjects.includes(v))
})

watch([form, subjectsFor, deleting], () => { formError.value = '' })

// Typing searches by itself after a short pause; Enter searches at once.
watch(() => filters.name, (value) => {
  clearTimeout(searchTimer)
  if (value.trim() === applied.name) return
  searchTimer = setTimeout(search, SEARCH_DELAY)
})

watch(notice, (value) => {
  clearTimeout(noticeTimer)
  if (value) noticeTimer = setTimeout(() => { notice.value = '' }, NOTICE_TIME)
})

async function loadOptions() {
  try {
    options.value = await props.api.get('/api/console/students/options')
  } catch (e) {
    error.value = consoleErrorMessage(e)
  }
}

async function load(target = 1) {
  const current = ++loadSequence
  loading.value = true
  const query = new URLSearchParams({ page: String(target), pageSize: String(PAGE_SIZE) })
  if (applied.name) query.set('name', applied.name)
  if (applied.grade) query.set('grade', String(applied.grade))
  try {
    const result = await props.api.get<ConsoleStudentPage>(`/api/console/students?${query}`)
    if (current !== loadSequence) return
    // Deleting the last row of the last page leaves an empty page behind; show the one before.
    if (result.items.length === 0 && result.total > 0 && target > 1) {
      void load(Math.min(target - 1, Math.ceil(result.total / PAGE_SIZE)))
      return
    }
    page.value = result
    if (!applied.name && !applied.grade) totalAll.value = result.total
    error.value = ''
  } catch (e) {
    if (current !== loadSequence) return
    error.value = consoleErrorMessage(e)
  } finally {
    if (current === loadSequence) loading.value = false
  }
}

function search() {
  clearTimeout(searchTimer)
  Object.assign(applied, { name: filters.name.trim(), grade: filters.grade })
  void load(1)
}

function retry() {
  if (!options.value) void loadOptions()
  void load(page.value?.page ?? 1)
}

function clearName() {
  if (!filters.name && !applied.name) return
  filters.name = ''
  search()
}

function clearGrade() {
  filters.grade = 0
  search()
}

function clearFilters() {
  filters.name = ''
  filters.grade = 0
  search()
}

function openCreate() {
  form.value = { id: null, name: '', grade: 0, accounts: [], subjects: [] }
}

function openEdit(row: ConsoleStudentRow) {
  form.value = { id: row.id, name: row.name, grade: row.grade, accounts: [], subjects: [] }
}

function openSubjects(row: ConsoleStudentRow) {
  subjectsFor.value = { row, subjects: [...(row.openSubjects ?? [])] }
}

async function run(action: () => Promise<string>) {
  saving.value = true
  formError.value = ''
  try {
    const message = await action()
    if (message) {
      notice.value = message
      warning.value = ''
    }
    await load(page.value?.page ?? 1)
  } catch (e) {
    formError.value = consoleErrorMessage(e)
  } finally {
    saving.value = false
  }
}

/** Keeps the count beside the title right while a filter hides the unfiltered total. */
function countChange(delta: number) {
  if (totalAll.value !== null && (applied.name || applied.grade)) totalAll.value = Math.max(0, totalAll.value + delta)
}

function saveForm() {
  const current = form.value
  if (!current) return
  if (!current.name.trim()) { formError.value = '请填写学生姓名'; return }
  if (!current.grade) { formError.value = '请选择年级'; return }
  if (!current.id && current.accounts.length === 0) { formError.value = '请至少关联一个登录账户'; return }

  void run(async () => {
    if (current.id) {
      await props.api.put(`/api/console/students/${current.id}`, { name: current.name.trim(), grade: current.grade })
      form.value = null
      return `已保存「${current.name.trim()}」`
    }
    const created = await props.api.post<{ subjectsSaved: boolean }>('/api/console/students', {
      name: current.name.trim(),
      grade: current.grade,
      identityAccountIds: current.accounts.map(a => a.userId),
      openSubjects: current.subjects,
    })
    form.value = null
    countChange(1)
    if (created.subjectsSaved) return `已新建「${current.name.trim()}」`
    notice.value = ''
    warning.value = `已新建「${current.name.trim()}」，但开放学科没有保存成功，请点击这名学生的开放学科重新设置`
    return ''
  })
}

function saveSubjects() {
  const current = subjectsFor.value
  if (!current) return
  void run(async () => {
    await props.api.put(`/api/console/students/${current.row.id}/subjects`, { subjects: current.subjects })
    subjectsFor.value = null
    return `已更新「${current.row.name}」的开放学科`
  })
}

function remove() {
  const current = deleting.value
  if (!current) return
  void run(async () => {
    await props.api.del(`/api/console/students/${current.id}`)
    deleting.value = null
    countChange(-1)
    return `已删除「${current.name}」`
  })
}

/** "/" jumps to the name search, unless the reader is typing or a dialog is open. */
function onKeydown(event: KeyboardEvent) {
  if (event.key !== '/' || event.ctrlKey || event.metaKey || event.altKey) return
  const target = event.target as HTMLElement | null
  if (target?.closest('input, textarea, select, [contenteditable="true"], [role="dialog"]')) return
  if (form.value || subjectsFor.value || deleting.value || accountsFor.value) return
  event.preventDefault()
  searchInput.value?.focus()
  searchInput.value?.select()
}

onMounted(() => {
  window.addEventListener('keydown', onKeydown)
  void loadOptions()
  void load(1)
})

onBeforeUnmount(() => {
  window.removeEventListener('keydown', onKeydown)
  clearTimeout(searchTimer)
  clearTimeout(noticeTimer)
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
  animation: students-progress 1s var(--ease-in-out-quart, ease-in-out) infinite;
}

@keyframes students-progress {
  to { transform: translateX(250%); }
}

/* ---------- Toolbar ---------- */

.search-box {
  position: relative;
  display: inline-flex;
  flex: 0 1 300px;
  min-width: 0;
}

.name-filter {
  width: 100%;
  padding-right: 36px;
}

/* The native clear button is replaced by one that also clears the applied search. */
.name-filter::-webkit-search-cancel-button {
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

.grade-filter {
  min-width: 132px;
}

/* ---------- Applied filters ---------- */

.filter-strip {
  display: flex;
  flex-wrap: wrap;
  align-items: center;
  gap: 6px;
  padding: 9px 14px;
  border-bottom: 1px solid var(--color-border-subtle);
  animation: cx-fade-in 0.2s ease both;
}

.filter-label {
  margin-right: 2px;
  color: var(--color-text-muted);
  font-size: 12px;
}

.filter-chip {
  display: inline-flex;
  align-items: center;
  gap: 6px;
  height: 26px;
  padding: 0 8px 0 10px;
  border: 1px solid color-mix(in srgb, var(--color-brand) 30%, transparent);
  border-radius: var(--radius-full);
  background: color-mix(in srgb, var(--color-brand) 7%, var(--paper-high));
  color: var(--color-brand);
  font: inherit;
  font-size: 12.5px;
  cursor: pointer;
  transition: background 0.15s ease;
}

.filter-chip svg {
  opacity: 0.7;
}

.filter-chip:hover {
  background: color-mix(in srgb, var(--color-brand) 13%, var(--paper-high));
}

.filter-chip:focus-visible {
  outline: 2px solid var(--color-brand);
  outline-offset: 2px;
}

.filter-reset {
  height: 26px;
  font-size: 12.5px;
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

.students-table td {
  padding-top: 11px;
  padding-bottom: 11px;
}

.students-table .student-name {
  font-size: 14px;
}

.cell-grade,
.cell-created {
  white-space: nowrap;
}

.grade {
  display: inline-flex;
  align-items: center;
  gap: 6px;
  color: var(--color-text-primary);
  white-space: nowrap;
}

.grade i {
  --tone: var(--color-accent-green);
  display: inline-grid;
  place-items: center;
  height: 20px;
  padding: 0 6px;
  border-radius: 5px;
  background: color-mix(in srgb, var(--tone) 11%, var(--paper-high));
  color: var(--tone);
  font-size: 11px;
  font-style: normal;
  font-weight: 600;
  letter-spacing: 0.04em;
}

.grade[data-stage="初中"] i { --tone: var(--color-accent-blue); }
.grade[data-stage="高中"] i { --tone: var(--color-accent-plum, var(--seal)); }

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

.subject-dot {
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

.subject-dot.is-on {
  background: color-mix(in srgb, var(--color-brand) 14%, var(--paper-high));
  color: var(--color-brand);
  font-weight: 600;
}

.subject-count {
  min-width: 42px;
  margin-left: 6px;
  color: var(--color-text-tertiary);
  font-size: 12px;
  text-align: left;
  white-space: nowrap;
}

.subject-count.is-none {
  color: var(--color-accent-orange);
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

.action-group {
  display: inline-flex;
  border: 1px solid var(--color-border);
  border-radius: 9px;
  background: var(--paper-high);
  overflow: hidden;
  transition: border-color 0.15s ease, box-shadow 0.15s ease;
}

.students-table tbody tr:hover .action-group {
  border-color: var(--color-border-hover);
  box-shadow: var(--shadow-rest);
}

.action-btn {
  display: inline-flex;
  align-items: center;
  gap: 5px;
  height: 30px;
  padding: 0 11px;
  border: 0;
  background: transparent;
  color: var(--color-text-secondary);
  font: inherit;
  font-size: 12.5px;
  font-weight: 500;
  white-space: nowrap;
  cursor: pointer;
  transition: background 0.15s ease, color 0.15s ease;
}

.action-btn + .action-btn {
  border-left: 1px solid var(--color-border-subtle);
}

.action-btn svg {
  color: var(--color-text-tertiary);
  transition: color 0.15s ease;
}

.action-btn:hover {
  background: color-mix(in srgb, var(--color-brand) 7%, transparent);
  color: var(--color-brand);
}

.action-btn:hover svg {
  color: var(--color-brand);
}

.action-btn:focus-visible {
  outline: 2px solid var(--color-brand);
  outline-offset: -2px;
}

/* ---------- Pager ---------- */

.cx-pager-nav {
  gap: 4px;
}

.pager-step {
  width: 30px;
  padding: 0;
}

.pager-num {
  min-width: 30px;
  height: 30px;
  padding: 0 6px;
  border: 1px solid transparent;
  border-radius: var(--radius-sm);
  background: transparent;
  color: var(--color-text-secondary);
  font: inherit;
  font-size: 12.5px;
  cursor: pointer;
  transition: background 0.15s ease, color 0.15s ease;
}

.pager-num:hover:not(:disabled):not(.is-current) {
  background: color-mix(in srgb, var(--ink) 6%, transparent);
  color: var(--color-text-primary);
}

.pager-num.is-current {
  border-color: var(--ink);
  background: var(--ink);
  color: var(--paper-high);
  font-weight: 600;
  cursor: default;
}

.pager-num:focus-visible {
  outline: 2px solid var(--color-brand);
  outline-offset: 2px;
}

.pager-gap {
  min-width: 18px;
  color: var(--color-text-muted);
  text-align: center;
}

/* ---------- Dialogs ---------- */

.form-row {
  display: grid;
  grid-template-columns: minmax(0, 1fr) minmax(0, 1fr);
  gap: 0 14px;
}

.field-note {
  margin-left: 6px;
  color: var(--color-text-muted);
  font-size: 12px;
  font-style: normal;
  font-weight: 400;
}

.dialog-student {
  display: flex;
  align-items: center;
  gap: 11px;
  margin-bottom: 16px;
  padding: 10px 12px;
  border: 1px solid var(--color-border-subtle);
  border-radius: 12px;
  background: color-mix(in srgb, var(--paper) 45%, var(--paper-high));
}

.dialog-student small {
  color: var(--color-text-tertiary);
  font-size: 12px;
}

.dialog-student.is-danger {
  border-color: var(--color-accent-red-border);
  background: var(--color-accent-red-bg);
}

.dialog-note {
  margin-top: 12px;
  color: var(--color-text-tertiary);
  font-size: 12.5px;
  line-height: 1.6;
}

.dialog-gap {
  margin-top: 14px;
}

/* ---------- Toast ---------- */

.students-toast {
  position: fixed;
  bottom: max(24px, env(safe-area-inset-bottom));
  left: 50%;
  z-index: 1200;
  display: flex;
  align-items: center;
  gap: 10px;
  max-width: min(520px, calc(100vw - 32px));
  padding: 10px 10px 10px 14px;
  border: 1px solid color-mix(in srgb, var(--paper-high) 14%, transparent);
  border-radius: 12px;
  background: var(--ink);
  box-shadow: var(--shadow-elevated);
  color: var(--paper-high);
  font-size: 13.5px;
  line-height: 1.5;
  transform: translateX(-50%);
}

.students-toast > svg {
  flex: none;
  color: color-mix(in srgb, var(--color-accent-green) 55%, var(--paper-high));
}

.toast-close {
  width: 26px;
  height: 26px;
  flex: none;
  display: grid;
  place-items: center;
  margin-left: 4px;
  padding: 0;
  border: 0;
  border-radius: 7px;
  background: transparent;
  color: color-mix(in srgb, var(--paper-high) 70%, transparent);
  cursor: pointer;
}

.toast-close:hover {
  background: color-mix(in srgb, var(--paper-high) 12%, transparent);
  color: var(--paper-high);
}

.toast-close:focus-visible {
  outline: 2px solid var(--paper-high);
  outline-offset: 1px;
}

.students-toast-enter-active,
.students-toast-leave-active {
  transition: opacity 0.22s ease, transform 0.3s var(--ease-out-quart, ease);
}

.students-toast-enter-from,
.students-toast-leave-to {
  opacity: 0;
  transform: translate(-50%, 12px);
}

/* ---------- Narrow screens ---------- */

@media (max-width: 1100px) {
  .th-with-hint small {
    display: none;
  }
}

/* Beside the console sidebar on laptops and tablets: drop the date column and the action
   labels so the subject grid and the actions stay in view without sideways scrolling. */
@media (min-width: 641px) and (max-width: 1180px) {
  .students-table th,
  .students-table td {
    padding-left: 12px;
    padding-right: 12px;
  }

  .students-table .th-created,
  .students-table .cell-created {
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

  .subject-dot {
    width: 20px;
    height: 20px;
    font-size: 11px;
  }

  .subject-count {
    min-width: 0;
  }
}

@media (max-width: 640px) {
  .search-box {
    flex: 1 1 100%;
  }

  .name-filter {
    height: 40px;
  }

  .search-key {
    display: none;
  }

  .grade-filter {
    flex: 1 1 auto;
  }

  .list-toolbar .cx-toolbar-end {
    width: auto;
    margin-left: auto;
  }

  /* A row is a compact card: name and grade, the subject grid, then date and actions. */
  .students-table tbody tr {
    grid-template-columns: minmax(0, 1fr) auto;
    gap: 12px;
    padding: 14px;
  }

  .students-table td {
    padding: 0;
  }

  .students-table td.cx-cell-main {
    grid-column: 1;
    margin-bottom: 0;
  }

  .students-table td.cell-grade {
    grid-column: 2;
    justify-content: flex-end;
  }

  .students-table td.cell-subjects {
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

  .students-table td.cell-created {
    grid-column: 1;
    justify-content: flex-start;
  }

  .created {
    flex-direction: row;
    align-items: baseline;
    gap: 6px;
  }

  .students-table td.cx-actions {
    grid-column: 2;
    margin-top: 0;
    padding: 0;
    border-top: 0;
  }

  .students-table td.cell-created,
  .students-table td.cx-actions {
    align-self: center;
  }

  .action-btn {
    height: 34px;
  }

  .form-row {
    grid-template-columns: 1fr;
  }

  .cx-pager {
    flex-direction: column;
    gap: 8px;
  }
}

@media (prefers-reduced-motion: reduce) {
  .list-card.is-loading::before {
    animation: none;
    width: 100%;
    transform: none;
    opacity: 0.5;
  }

  .students-toast-enter-active,
  .students-toast-leave-active,
  .filter-strip {
    transition: none;
    animation: none;
  }
}
</style>
