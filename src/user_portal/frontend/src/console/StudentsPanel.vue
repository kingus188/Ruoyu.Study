<template>
  <section>
    <div class="cx-page-head">
      <div>
        <p class="cx-eyebrow">STUDENTS</p>
        <h1>学生管理</h1>
        <p>学生档案、关联的登录账户和开放学科。数据由学生服务保存。</p>
      </div>
      <button type="button" class="cx-btn cx-btn-primary" :disabled="!options" @click="openCreate">
        <svg width="15" height="15" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2.2" stroke-linecap="round" aria-hidden="true"><path d="M12 5v14M5 12h14"/></svg>新建学生
      </button>
    </div>

    <p v-if="notice" class="cx-alert cx-alert-ok" role="status">{{ notice }}</p>
    <p v-if="error" class="cx-alert" role="alert">{{ error }}</p>

    <div class="cx-card">
      <form class="cx-toolbar" @submit.prevent="search">
        <input v-model="filters.name" class="cx-input cx-search name-filter" type="search" placeholder="按姓名搜索" aria-label="按姓名搜索">
        <select v-model.number="filters.grade" class="cx-select" aria-label="年级" @change="search">
          <option :value="0">全部年级</option>
          <option v-for="g in options?.grades ?? []" :key="g.value" :value="g.value">{{ g.label }}</option>
        </select>
        <button type="submit" class="cx-btn">查询</button>
        <span v-if="page" class="cx-toolbar-end">共 <b>{{ page.total }}</b> 名学生</span>
      </form>

      <div v-if="loading && !page" class="cx-skeleton" aria-busy="true" aria-label="正在加载"><span v-for="n in 6" :key="n"></span></div>
      <div v-else-if="page && page.items.length === 0" class="cx-state">
        <span class="cx-state-icon" aria-hidden="true"><svg width="22" height="22" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.7" stroke-linecap="round" stroke-linejoin="round"><path d="M3 9.5 12 5l9 4.5-9 4.5z"/><path d="M7 11.5v4c1.4 1.3 3.1 2 5 2s3.6-.7 5-2v-4"/></svg></span>
        <strong>没有符合条件的学生</strong>
        <span v-if="applied.name || applied.grade">换个姓名或年级再试试</span>
      </div>
      <div v-else-if="page" class="cx-table-wrap">
        <table class="cx-table" :aria-busy="loading">
          <thead>
            <tr>
              <th>学生</th>
              <th>年级</th>
              <th>开放学科</th>
              <th>创建日期</th>
              <th class="cx-actions">操作</th>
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
              <td data-label="年级">{{ gradeLabel(row.grade) }}</td>
              <td data-label="开放学科">
                <span v-if="row.openSubjects === null" class="cx-status cx-status--danger">读取失败</span>
                <span v-else-if="row.openSubjects.length === 0" class="cx-muted">未开放</span>
                <span v-else class="cx-tags"><span v-for="s in row.openSubjects" :key="s" class="cx-tag">{{ subjectLabel(s) }}</span></span>
              </td>
              <td data-label="创建日期" class="cx-muted cx-num">{{ formatDate(row.createdAt) }}</td>
              <td class="cx-actions">
                <button type="button" class="cx-link" @click="openEdit(row)">编辑</button>
                <button type="button" class="cx-link" :disabled="row.openSubjects === null" @click="openSubjects(row)">学科</button>
                <button type="button" class="cx-link" @click="accountsFor = row">账户</button>
                <button type="button" class="cx-link cx-link-danger" @click="deleting = row">删除</button>
              </td>
            </tr>
          </tbody>
        </table>
      </div>
      <div v-if="page && page.total > 0" class="cx-pager">
        <span>第 {{ page.page }} / {{ pageCount }} 页</span>
        <span class="cx-pager-nav">
          <button type="button" class="cx-btn" :disabled="loading || page.page <= 1" @click="load(page.page - 1)">
            <svg width="14" height="14" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2.2" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true"><path d="m15 6-6 6 6 6"/></svg>上一页
          </button>
          <button type="button" class="cx-btn" :disabled="loading || page.page >= pageCount" @click="load(page.page + 1)">
            下一页<svg width="14" height="14" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2.2" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true"><path d="m9 6 6 6-6 6"/></svg>
          </button>
        </span>
      </div>
    </div>

    <!-- Create and edit share the profile fields; only creation links accounts and opens subjects. -->
    <ConsoleDialog :open="form !== null" :title="form?.id ? '编辑学生' : '新建学生'" :locked="saving" @close="form = null">
      <template v-if="form">
        <label class="cx-field">
          <span>学生姓名</span>
          <input v-model="form.name" class="cx-input" maxlength="100">
        </label>
        <label class="cx-field">
          <span>年级</span>
          <select v-model.number="form.grade" class="cx-select">
            <option :value="0" disabled>请选择年级</option>
            <option v-for="g in options?.grades ?? []" :key="g.value" :value="g.value">{{ g.label }}</option>
          </select>
        </label>
        <template v-if="!form.id">
          <div class="cx-field">
            <span>关联的登录账户（至少一个）</span>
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
            <span>开放学科</span>
            <div class="cx-checks">
              <label v-for="s in options?.subjects ?? []" :key="s.value" class="cx-check">
                <input v-model="form.subjects" type="checkbox" :value="s.value">{{ s.label }}
              </label>
            </div>
          </div>
        </template>
        <p v-if="formError" class="cx-alert" role="alert">{{ formError }}</p>
      </template>
      <template #footer>
        <button type="button" class="cx-btn" :disabled="saving" @click="form = null">取消</button>
        <button type="button" class="cx-btn cx-btn-primary" :disabled="saving" @click="saveForm">{{ saving ? '正在保存…' : '保存' }}</button>
      </template>
    </ConsoleDialog>

    <ConsoleDialog :open="subjectsFor !== null" title="开放学科" :locked="saving" @close="subjectsFor = null">
      <template v-if="subjectsFor">
        <p class="cx-muted dialog-lead">{{ subjectsFor.row.name }} · 新开放的学科从今天（北京时间）开始，已开放的保留原来的日期。</p>
        <div class="cx-checks">
          <label v-for="s in options?.subjects ?? []" :key="s.value" class="cx-check">
            <input v-model="subjectsFor.subjects" type="checkbox" :value="s.value">{{ s.label }}
          </label>
        </div>
        <p v-if="formError" class="cx-alert dialog-gap" role="alert">{{ formError }}</p>
      </template>
      <template #footer>
        <button type="button" class="cx-btn" :disabled="saving" @click="subjectsFor = null">取消</button>
        <button type="button" class="cx-btn cx-btn-primary" :disabled="saving" @click="saveSubjects">{{ saving ? '正在保存…' : '保存' }}</button>
      </template>
    </ConsoleDialog>

    <ConsoleDialog :open="deleting !== null" title="删除学生" width="440px" :locked="saving" @close="deleting = null">
      <p v-if="deleting">确定删除学生「{{ deleting.name }}」吗？删除后无法恢复，关联的登录账户将不能再查看这名学生。</p>
      <p v-if="formError" class="cx-alert dialog-gap" role="alert">{{ formError }}</p>
      <template #footer>
        <button type="button" class="cx-btn" :disabled="saving" @click="deleting = null">取消</button>
        <button type="button" class="cx-btn cx-btn-danger" :disabled="saving" @click="remove">{{ saving ? '正在删除…' : '删除' }}</button>
      </template>
    </ConsoleDialog>

    <StudentAccountsDialog :api="api" :student="accountsFor" @close="accountsFor = null" @changed="load(page?.page ?? 1)" />
  </section>
</template>

<script setup lang="ts">
import { computed, onMounted, reactive, ref, watch } from 'vue'
import ConsoleDialog from '@shared/components/layout/ConsoleDialog.vue'
import { consoleErrorMessage, type ConsoleApi } from '@shared/utils/consoleApi'
import AccountSearch from '@shared/components/console/AccountSearch.vue'
import { avatarTone, useConsoleCopy } from '@shared/composables/useConsoleCopy'
import StudentAccountsDialog from './StudentAccountsDialog.vue'
import {
  accountLabel, formatDate, optionLabel,
  type ConsoleAccount, type ConsoleOption, type ConsoleStudentPage, type ConsoleStudentRow,
} from './students'

const props = defineProps<{ api: ConsoleApi }>()

const PAGE_SIZE = 20
const options = ref<{ grades: ConsoleOption[], subjects: ConsoleOption[] } | null>(null)
const page = ref<ConsoleStudentPage | null>(null)
const loading = ref(false)
const error = ref('')
const notice = ref('')
const filters = reactive({ name: '', grade: 0 })
// The filters of the last search; paging and reloads use these, not text typed since.
const applied = reactive({ name: '', grade: 0 })

interface StudentForm { id: string | null, name: string, grade: number, accounts: ConsoleAccount[], subjects: number[] }
const form = ref<StudentForm | null>(null)
const subjectsFor = ref<{ row: ConsoleStudentRow, subjects: number[] } | null>(null)
const deleting = ref<ConsoleStudentRow | null>(null)
const accountsFor = ref<ConsoleStudentRow | null>(null)
const saving = ref(false)
const formError = ref('')
let loadSequence = 0

const { copied, failed, copy } = useConsoleCopy()
const pageCount = computed(() => Math.max(1, Math.ceil((page.value?.total ?? 0) / PAGE_SIZE)))
const gradeLabel = (value: number) => optionLabel(options.value?.grades ?? [], value)
const subjectLabel = (value: number) => optionLabel(options.value?.subjects ?? [], value)

watch([form, subjectsFor, deleting], () => { formError.value = '' })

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
    error.value = ''
  } catch (e) {
    if (current !== loadSequence) return
    error.value = consoleErrorMessage(e)
  } finally {
    if (current === loadSequence) loading.value = false
  }
}

function search() {
  notice.value = ''
  Object.assign(applied, { name: filters.name.trim(), grade: filters.grade })
  void load(1)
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
    notice.value = await action()
    await load(page.value?.page ?? 1)
  } catch (e) {
    formError.value = consoleErrorMessage(e)
  } finally {
    saving.value = false
  }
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
    return created.subjectsSaved
      ? `已新建「${current.name.trim()}」`
      : `已新建「${current.name.trim()}」，但开放学科没有保存成功，请在“学科”里重新设置`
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
    return `已删除「${current.name}」`
  })
}

onMounted(() => {
  void loadOptions()
  void load(1)
})
</script>

<style scoped>
.name-filter {
  width: 240px;
}

.dialog-lead {
  margin-bottom: 14px;
}

.dialog-gap {
  margin-top: 14px;
}
</style>
