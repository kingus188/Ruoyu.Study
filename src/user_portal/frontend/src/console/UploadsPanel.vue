<template>
  <section>
    <div class="cx-page-head">
      <div>
        <p class="cx-eyebrow">UPLOAD RECORDS</p>
        <h1>上传记录</h1>
        <p>学生拍照上传的错题记录。可以预览、旋转或删除图片，重置状态，或把图片分配成错题。</p>
      </div>
    </div>

    <p v-if="notice" class="cx-alert cx-alert-ok" role="status">{{ notice }}</p>
    <p v-if="error" class="cx-alert" role="alert">{{ error }}</p>

    <div class="cx-card">
      <form class="cx-toolbar uploads-toolbar" @submit.prevent="search">
        <div class="cx-chips" role="group" aria-label="状态">
          <button
            v-for="s in statusFilters"
            :key="s.value"
            type="button"
            class="cx-chip"
            :aria-pressed="filters.status === s.value"
            @click="setStatus(s.value)"
          >{{ s.label }}</button>
        </div>
        <span class="student-filter-row">
          <input v-model="filters.studentId" class="cx-input cx-search student-filter" type="search" placeholder="学生 ID（可在“学生”页复制）" aria-label="学生 ID">
          <button type="submit" class="cx-btn">查询</button>
        </span>
        <span v-if="page" class="cx-toolbar-end">共 <b>{{ page.total }}</b> 条</span>
      </form>

      <div v-if="loading && !page" class="cx-skeleton" aria-busy="true" aria-label="正在加载"><span v-for="n in 6" :key="n"></span></div>
      <div v-else-if="page && page.items.length === 0" class="cx-state">
        <span class="cx-state-icon" aria-hidden="true"><svg width="22" height="22" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.7" stroke-linecap="round" stroke-linejoin="round"><rect x="3" y="4" width="18" height="16" rx="2.5"/><circle cx="9" cy="10" r="2"/><path d="m21 16-5.5-5.5L6 20"/></svg></span>
        <strong>没有符合条件的上传记录</strong>
        <span v-if="applied.status || applied.studentId">换个状态或清空学生 ID 再试试</span>
      </div>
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
            <tr v-for="row in page.items" :key="row.id" class="cx-row-link" @click="hasTextSelection() || (opened = row)">
              <td class="cx-cell-main">
                <div class="cx-who">
                  <span class="cx-avatar" :class="avatarTone(row.studentId)" aria-hidden="true">{{ (row.studentName || '?').slice(0, 1) }}</span>
                  <span class="cx-who-copy">
                    <strong class="row-name">{{ row.studentName || '未知学生' }}</strong>
                    <small class="cx-mono">{{ row.studentId.slice(0, 8) }}</small>
                  </span>
                </div>
              </td>
              <td data-label="状态"><span class="cx-status" :class="statusTone(row.status)">{{ uploadStatusLabel(row.status) }}</span></td>
              <td data-label="图片" class="cx-num">
                <span class="image-count"><svg width="14" height="14" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.8" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true"><rect x="3" y="4" width="18" height="16" rx="2.5"/><circle cx="9" cy="10" r="2"/><path d="m21 16-5.5-5.5L6 20"/></svg>{{ row.imageCount }} 张</span>
              </td>
              <td data-label="备注" class="comment-cell">
                <span v-if="row.comments">{{ row.comments }}</span>
                <span v-else-if="row.returnReason" class="return-reason">退回：{{ row.returnReason }}</span>
                <span v-else class="cx-muted">—</span>
              </td>
              <td data-label="上传时间" class="cx-muted cx-num">{{ formatDateTime(row.createdAt) }}</td>
              <td class="cx-actions">
                <button type="button" class="cx-link" @click.stop="opened = row">
                  查看<svg width="13" height="13" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2.2" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true"><path d="m9 6 6 6-6 6"/></svg>
                </button>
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

    <UploadDetailDialog :api="api" :record="opened" @close="opened = null" @changed="onChanged" />
  </section>
</template>

<script setup lang="ts">
import { computed, onMounted, reactive, ref } from 'vue'
import { consoleErrorMessage, type ConsoleApi } from '@shared/utils/consoleApi'
import { avatarTone, hasTextSelection } from '@shared/composables/useConsoleCopy'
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
const applied = reactive({ status: 0, studentId: '' })
const opened = ref<ConsoleUploadRow | null>(null)
let sequence = 0

const statusFilters = [{ value: 0, label: '全部' }, ...UPLOAD_STATUSES]
const STATUS_TONES: Record<number, string> = { 1: 'cx-status--warn', 2: 'cx-status--info', 3: 'cx-status--info', 4: 'cx-status--danger', 5: 'cx-status--muted' }
const statusTone = (status: number) => STATUS_TONES[status] ?? 'cx-status--muted'

function setStatus(value: number) {
  if (filters.status === value) return
  filters.status = value
  search()
}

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
  Object.assign(applied, { status: filters.status, studentId })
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
.student-filter-row {
  display: flex;
  flex: 1 1 320px;
  gap: 8px;
  max-width: 420px;
}

.student-filter {
  flex: 1;
}

.row-name {
  display: block;
}

.image-count {
  display: inline-flex;
  align-items: center;
  gap: 6px;
  color: var(--color-text-secondary);
}

.image-count svg {
  color: var(--color-text-muted);
}

.comment-cell {
  max-width: 260px;
  overflow: hidden;
  color: var(--color-text-secondary);
  text-overflow: ellipsis;
  white-space: nowrap;
}

.return-reason {
  color: var(--color-accent-orange);
}

@media (max-width: 640px) {
  .student-filter-row {
    max-width: none;
  }

  .comment-cell {
    max-width: none;
    white-space: normal;
  }
}
</style>
