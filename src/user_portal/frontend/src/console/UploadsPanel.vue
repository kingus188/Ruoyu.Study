<template>
  <section>
    <div class="cx-page-head">
      <div>
        <h1>上传记录</h1>
        <p>学生拍照上传的错题记录。可以预览、旋转或删除图片，重置状态，或把图片分配成错题。</p>
      </div>
    </div>

    <form class="cx-toolbar" @submit.prevent="search">
      <select v-model.number="filters.status" class="cx-select" aria-label="状态" @change="search">
        <option :value="0">全部状态</option>
        <option v-for="s in UPLOAD_STATUSES" :key="s.value" :value="s.value">{{ s.label }}</option>
      </select>
      <input v-model="filters.studentId" class="cx-input student-filter" placeholder="学生 ID（可选）" aria-label="学生 ID">
      <button type="submit" class="cx-btn">查询</button>
    </form>

    <p v-if="notice" class="cx-alert cx-alert-ok" role="status">{{ notice }}</p>
    <p v-if="error" class="cx-alert" role="alert">{{ error }}</p>

    <div class="cx-card">
      <div v-if="loading && !page" class="cx-state" aria-busy="true">正在加载…</div>
      <div v-else-if="page && page.items.length === 0" class="cx-state">没有符合条件的上传记录</div>
      <div v-else-if="page" class="cx-table-wrap">
        <table class="cx-table" :aria-busy="loading">
          <thead>
            <tr>
              <th>学生</th>
              <th>状态</th>
              <th>图片</th>
              <th>备注</th>
              <th>上传时间</th>
              <th class="cx-actions">操作</th>
            </tr>
          </thead>
          <tbody>
            <tr v-for="row in page.items" :key="row.id">
              <td>
                <strong class="row-name">{{ row.studentName || '未知学生' }}</strong>
                <span class="cx-mono">{{ row.studentId.slice(0, 8) }}</span>
              </td>
              <td><span class="cx-tag" :class="`status-${row.status}`">{{ uploadStatusLabel(row.status) }}</span></td>
              <td>{{ row.imageCount }} 张</td>
              <td class="comment-cell">{{ row.comments || row.returnReason || '—' }}</td>
              <td class="cx-muted">{{ formatDateTime(row.createdAt) }}</td>
              <td class="cx-actions">
                <button type="button" class="cx-link" @click="opened = row">查看</button>
              </td>
            </tr>
          </tbody>
        </table>
      </div>
      <div v-if="page && page.total > 0" class="cx-pager">
        <span>共 {{ page.total }} 条 · 第 {{ page.page }} / {{ pageCount }} 页</span>
        <button type="button" class="cx-btn" :disabled="loading || page.page <= 1" @click="load(page.page - 1)">上一页</button>
        <button type="button" class="cx-btn" :disabled="loading || page.page >= pageCount" @click="load(page.page + 1)">下一页</button>
      </div>
    </div>

    <UploadDetailDialog :api="api" :record="opened" @close="opened = null" @changed="onChanged" />
  </section>
</template>

<script setup lang="ts">
import { computed, onMounted, reactive, ref } from 'vue'
import { consoleErrorMessage, type ConsoleApi } from '@shared/utils/consoleApi'
import UploadDetailDialog from './UploadDetailDialog.vue'
import { UPLOAD_STATUSES, formatDateTime, uploadStatusLabel, type ConsoleUploadPage, type ConsoleUploadRow } from './uploads'

const props = defineProps<{ api: ConsoleApi }>()

const PAGE_SIZE = 20
const GUID = /^[0-9a-f]{8}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{12}$/i
const page = ref<ConsoleUploadPage | null>(null)
const loading = ref(false)
const error = ref('')
const notice = ref('')
const filters = reactive({ status: 0, studentId: '' })
let applied = { status: 0, studentId: '' }
const opened = ref<ConsoleUploadRow | null>(null)
let sequence = 0

const pageCount = computed(() => Math.max(1, Math.ceil((page.value?.total ?? 0) / PAGE_SIZE)))

async function load(target = 1) {
  const current = ++sequence
  loading.value = true
  const query = new URLSearchParams({ page: String(target), pageSize: String(PAGE_SIZE) })
  if (applied.status) query.set('status', String(applied.status))
  if (applied.studentId) query.set('studentId', applied.studentId)
  try {
    const result = await props.api.get<ConsoleUploadPage>(`/api/console/uploads?${query}`)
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
  const studentId = filters.studentId.trim()
  if (studentId && !GUID.test(studentId)) {
    error.value = '学生 ID 格式不正确，可以在“学生”页复制'
    return
  }
  notice.value = ''
  applied = { status: filters.status, studentId }
  void load(1)
}

function onChanged(message: string, closed: boolean) {
  notice.value = message
  if (closed) opened.value = null
  void load(page.value?.page ?? 1)
}

onMounted(() => { void load(1) })
</script>

<style scoped>
.student-filter {
  width: 300px;
}

.row-name {
  display: block;
  font-weight: 500;
}

.comment-cell {
  max-width: 220px;
  overflow: hidden;
  color: var(--color-text-secondary);
  text-overflow: ellipsis;
  white-space: nowrap;
}

.status-1 { border-color: var(--color-accent-yellow-border); background: var(--color-accent-yellow-bg); color: var(--color-accent-yellow); }
.status-4 { border-color: var(--color-accent-red-border); background: var(--color-accent-red-bg); color: var(--color-accent-red); }
.status-5 { border-color: var(--color-border); background: var(--color-surface-subtle); color: var(--color-text-tertiary); }
</style>
