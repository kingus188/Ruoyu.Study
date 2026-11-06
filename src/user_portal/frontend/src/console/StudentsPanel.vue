<template>
  <section>
    <div class="cx-page-head">
      <div>
        <h1>学生管理</h1>
        <p>学生档案、关联的登录账户和开放学科。数据由学生服务保存。</p>
      </div>
      <button type="button" class="cx-btn cx-btn-primary" :disabled="!options" @click="openCreate">新建学生</button>
    </div>

    <form class="cx-toolbar" @submit.prevent="search">
      <input v-model="filters.name" class="cx-input" type="search" placeholder="按姓名搜索" aria-label="按姓名搜索">
      <select v-model.number="filters.grade" class="cx-select" aria-label="年级" @change="search">
        <option :value="0">全部年级</option>
        <option v-for="g in options?.grades ?? []" :key="g.value" :value="g.value">{{ g.label }}</option>
      </select>
      <button type="submit" class="cx-btn">查询</button>
    </form>

    <p v-if="notice" class="cx-alert cx-alert-ok" role="status">{{ notice }}</p>
    <p v-if="error" class="cx-alert" role="alert">{{ error }}</p>

    <div class="cx-card">
      <div v-if="loading && !page" class="cx-state" aria-busy="true">正在加载…</div>
      <div v-else-if="page && page.items.length === 0" class="cx-state">没有符合条件的学生</div>
      <div v-else-if="page" class="cx-table-wrap">
        <table class="cx-table" :aria-busy="loading">
          <thead>
            <tr>
              <th>姓名</th>
              <th>年级</th>
              <th>开放学科</th>
              <th>创建日期</th>
              <th class="cx-actions">操作</th>
            </tr>
          </thead>
          <tbody>
            <tr v-for="row in page.items" :key="row.id">
              <td>
                <strong class="student-name">{{ row.name }}</strong>
                <span class="cx-mono">{{ row.id.slice(0, 8) }}</span>
              </td>
              <td>{{ gradeLabel(row.grade) }}</td>
              <td>
                <span v-if="row.openSubjects === null" class="cx-muted">读取失败</span>
                <span v-else-if="row.openSubjects.length === 0" class="cx-muted">未开放</span>
                <template v-else>
                  <span v-for="s in row.openSubjects" :key="s" class="cx-tag">{{ subjectLabel(s) }}</span>
                </template>
              </td>
              <td class="cx-muted">{{ formatDate(row.createdAt) }}</td>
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
        <span>共 {{ page.total }} 名 · 第 {{ page.page }} / {{ pageCount }} 页</span>
        <button type="button" class="cx-btn" :disabled="loading || page.page <= 1" @click="load(page.page - 1)">上一页</button>
        <button type="button" class="cx-btn" :disabled="loading || page.page >= pageCount" @click="load(page.page + 1)">下一页</button>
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
            <div v-for="a in form.accounts" :key="a.userId" class="cx-list-row">
              <div><strong>{{ accountLabel(a) }}</strong><span class="cx-muted">{{ a.phone || '无手机号' }}</span></div>
              <button type="button" class="cx-link cx-link-danger" @click="form.accounts = form.accounts.filter(x => x.userId !== a.userId)">移除</button>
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
let applied = { name: '', grade: 0 }

interface StudentForm { id: string | null, name: string, grade: number, accounts: ConsoleAccount[], subjects: number[] }
const form = ref<StudentForm | null>(null)
const subjectsFor = ref<{ row: ConsoleStudentRow, subjects: number[] } | null>(null)
const deleting = ref<ConsoleStudentRow | null>(null)
const accountsFor = ref<ConsoleStudentRow | null>(null)
const saving = ref(false)
const formError = ref('')
let loadSequence = 0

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
  applied = { name: filters.name.trim(), grade: filters.grade }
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
.cx-toolbar .cx-input {
  width: 220px;
}

.student-name {
  display: block;
  font-weight: 500;
}

.dialog-lead {
  margin-bottom: 14px;
}

.dialog-gap {
  margin-top: 14px;
}
</style>
