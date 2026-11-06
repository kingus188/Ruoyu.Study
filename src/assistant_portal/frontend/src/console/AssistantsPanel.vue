<template>
  <section>
    <div class="cx-page-head">
      <div>
        <h1>助教管理</h1>
        <p>把若愚统一认证（SignaCore）账户设为助教，并管理他们负责的学科。</p>
      </div>
      <button type="button" class="cx-btn cx-btn-primary" @click="adding = { account: null, subjects: [] }">添加助教</button>
    </div>

    <form class="cx-toolbar" @submit.prevent="search">
      <input v-model="filters.keyword" class="cx-input" type="search" placeholder="按用户名或手机号搜索" aria-label="搜索助教">
      <select v-model.number="filters.subject" class="cx-select" aria-label="学科" @change="search">
        <option :value="0">全部学科</option>
        <option v-for="s in SUBJECTS" :key="s.value" :value="s.value">{{ s.label }}</option>
      </select>
      <button type="submit" class="cx-btn">查询</button>
    </form>

    <p v-if="notice" class="cx-alert cx-alert-ok" role="status">{{ notice }}</p>
    <p v-if="error" class="cx-alert" role="alert">{{ error }}</p>

    <div class="cx-card">
      <div v-if="loading && !page" class="cx-state" aria-busy="true">正在加载…</div>
      <div v-else-if="page && page.items.length === 0" class="cx-state">没有符合条件的助教</div>
      <div v-else-if="page" class="cx-table-wrap">
        <table class="cx-table" :aria-busy="loading">
          <thead>
            <tr><th>助教</th><th>手机号</th><th>学科</th><th>添加时间</th><th class="cx-actions">操作</th></tr>
          </thead>
          <tbody>
            <tr v-for="row in page.items" :key="row.id">
              <td><strong>{{ row.username || '未命名' }}</strong><span v-if="row.isActive === false" class="cx-tag inactive">已停用</span></td>
              <td class="cx-muted">{{ row.phone || '—' }}</td>
              <td><span v-for="s in row.subjects" :key="s" class="cx-tag">{{ label(SUBJECTS, s) }}</span></td>
              <td class="cx-muted">{{ formatTime(row.createdAt) }}</td>
              <td class="cx-actions">
                <button type="button" class="cx-link" :disabled="!row.userId" @click="editing = { row, subjects: [...row.subjects] }">学科</button>
                <button type="button" class="cx-link cx-link-danger" @click="removing = row">移除</button>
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

    <ConsoleDialog :open="adding !== null" title="添加助教" :locked="saving" @close="adding = null">
      <template v-if="adding">
        <div v-if="adding.account" class="cx-list-row picked">
          <div><strong>{{ accountLabel(adding.account) }}</strong><span class="cx-muted">{{ adding.account.phone || '无手机号' }}</span></div>
          <button type="button" class="cx-link" @click="adding.account = null">重新选择</button>
        </div>
        <div v-else class="cx-field">
          <span>选择账户</span>
          <AccountSearch :api="api" :exclude-ids="[]" @pick="pick" />
        </div>
        <div class="cx-field">
          <span>负责学科</span>
          <div class="cx-checks">
            <label v-for="s in SUBJECTS" :key="s.value" class="cx-check"><input v-model="adding.subjects" type="checkbox" :value="s.value">{{ s.label }}</label>
          </div>
        </div>
        <p v-if="formError" class="cx-alert" role="alert">{{ formError }}</p>
      </template>
      <template #footer>
        <button type="button" class="cx-btn" :disabled="saving" @click="adding = null">取消</button>
        <button type="button" class="cx-btn cx-btn-primary" :disabled="saving" @click="grant">{{ saving ? '正在保存…' : '添加' }}</button>
      </template>
    </ConsoleDialog>

    <ConsoleDialog :open="editing !== null" title="负责学科" :locked="saving" @close="editing = null">
      <template v-if="editing">
        <p class="cx-muted lead">{{ editing.row.username || editing.row.phone }}</p>
        <div class="cx-checks">
          <label v-for="s in SUBJECTS" :key="s.value" class="cx-check"><input v-model="editing.subjects" type="checkbox" :value="s.value">{{ s.label }}</label>
        </div>
        <p v-if="formError" class="cx-alert gap" role="alert">{{ formError }}</p>
      </template>
      <template #footer>
        <button type="button" class="cx-btn" :disabled="saving" @click="editing = null">取消</button>
        <button type="button" class="cx-btn cx-btn-primary" :disabled="saving" @click="saveSubjects">{{ saving ? '正在保存…' : '保存' }}</button>
      </template>
    </ConsoleDialog>

    <ConsoleDialog :open="removing !== null" title="移除助教" width="420px" :locked="saving" @close="removing = null">
      <p v-if="removing">确定移除助教「{{ removing.username || removing.phone }}」吗？移除后这个账户不能再登录助教门户。</p>
      <p v-if="formError" class="cx-alert gap" role="alert">{{ formError }}</p>
      <template #footer>
        <button type="button" class="cx-btn" :disabled="saving" @click="removing = null">取消</button>
        <button type="button" class="cx-btn cx-btn-danger" :disabled="saving" @click="revoke">{{ saving ? '正在移除…' : '移除' }}</button>
      </template>
    </ConsoleDialog>
  </section>
</template>

<script setup lang="ts">
import { computed, onMounted, reactive, ref, watch } from 'vue'
import AccountSearch from '@shared/components/console/AccountSearch.vue'
import ConsoleDialog from '@shared/components/layout/ConsoleDialog.vue'
import { accountLabel, type ConsoleAccount } from '@shared/utils/consoleAccounts'
import { consoleErrorMessage, type ConsoleApi } from '@shared/utils/consoleApi'
import { SUBJECTS, formatTime, label } from './options'

interface AssistantRow { id: number, userId: string | null, phone: string, username: string | null, subjects: number[], createdAt: number, isActive: boolean }
interface AssistantPage { items: AssistantRow[], total: number, page: number, pageSize: number }
type SearchAccount = ConsoleAccount & { isAssistant?: boolean }

const props = defineProps<{ api: ConsoleApi }>()

const PAGE_SIZE = 20
const page = ref<AssistantPage | null>(null)
const loading = ref(false)
const error = ref('')
const notice = ref('')
const filters = reactive({ keyword: '', subject: 0 })
let applied = { keyword: '', subject: 0 }
const adding = ref<{ account: SearchAccount | null, subjects: number[] } | null>(null)
const editing = ref<{ row: AssistantRow, subjects: number[] } | null>(null)
const removing = ref<AssistantRow | null>(null)
const saving = ref(false)
const formError = ref('')
let sequence = 0

const pageCount = computed(() => Math.max(1, Math.ceil((page.value?.total ?? 0) / PAGE_SIZE)))
watch([adding, editing, removing], () => { formError.value = '' })

async function load(target = 1) {
  const current = ++sequence
  loading.value = true
  const query = new URLSearchParams({ page: String(target), pageSize: String(PAGE_SIZE) })
  if (applied.keyword) query.set('keyword', applied.keyword)
  if (applied.subject) query.set('subject', String(applied.subject))
  try {
    const result = await props.api.get<AssistantPage>(`/api/console/assistants?${query}`)
    if (current !== sequence) return
    if (result.items.length === 0 && result.total > 0 && target > 1) {
      void load(Math.min(target - 1, Math.ceil(result.total / PAGE_SIZE)))
      return
    }
    page.value = result
    error.value = ''
  } catch (e) {
    if (current === sequence) error.value = consoleErrorMessage(e)
  } finally {
    if (current === sequence) loading.value = false
  }
}

function search() {
  notice.value = ''
  applied = { keyword: filters.keyword.trim(), subject: filters.subject }
  void load(1)
}

function pick(account: SearchAccount) {
  if (!adding.value) return
  if (account.isAssistant) { formError.value = '这个账户已经是助教'; return }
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

function grant() {
  const current = adding.value
  if (!current) return
  if (!current.account) { formError.value = '请先选择账户'; return }
  if (current.subjects.length === 0) { formError.value = '请至少选择一个学科'; return }
  const account = current.account
  void run(async () => {
    await props.api.post('/api/console/assistants', { userId: account.userId, subjects: current.subjects })
    adding.value = null
    return `已添加助教「${accountLabel(account)}」`
  })
}

function saveSubjects() {
  const current = editing.value
  if (!current?.row.userId) return
  if (current.subjects.length === 0) { formError.value = '请至少选择一个学科'; return }
  void run(async () => {
    await props.api.put(`/api/console/assistants/${current.row.userId}/subjects`, { subjects: current.subjects })
    editing.value = null
    return `已更新「${current.row.username || current.row.phone}」的学科`
  })
}

function revoke() {
  const row = removing.value
  if (!row) return
  void run(async () => {
    await props.api.del(row.userId ? `/api/console/assistants/${row.userId}` : `/api/console/assistants/by-phone/${row.phone}`)
    removing.value = null
    return `已移除助教「${row.username || row.phone}」`
  })
}

onMounted(() => { void load(1) })
</script>

<style scoped>
.cx-toolbar .cx-input {
  width: 240px;
}

.inactive {
  margin-left: 6px;
}

.picked {
  margin-bottom: 14px;
}

.lead {
  margin-bottom: 12px;
}

.gap {
  margin-top: 14px;
}
</style>
