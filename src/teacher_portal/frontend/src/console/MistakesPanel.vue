<template>
  <section>
    <div class="cx-page-head">
      <div>
        <p class="cx-eyebrow">MISTAKES</p>
        <h1>错题管理</h1>
        <p>按学生、学科、年级和审核状态查询错题，必要时修正学科或年级。数据由错题服务保存。</p>
      </div>
    </div>

    <p v-if="notice" class="cx-alert cx-alert-ok" role="status">{{ notice }}</p>
    <p v-if="error" class="cx-alert" role="alert">{{ error }}</p>

    <div class="cx-card">
      <form class="cx-toolbar" @submit.prevent="search">
        <input v-model="studentQuery" class="cx-input cx-search student-query" type="search" placeholder="学生姓名（可选）" aria-label="学生姓名" @input="findStudents">
        <select v-if="studentOptions.length" v-model="filters.studentId" class="cx-select" aria-label="选择学生">
          <option value="">全部学生</option>
          <option v-for="s in studentOptions" :key="s.id" :value="s.id">{{ s.name }} · {{ label(GRADES, s.grade) }}</option>
        </select>
        <select v-model.number="filters.subject" class="cx-select" aria-label="学科">
          <option :value="0">全部学科</option>
          <option v-for="s in SUBJECTS" :key="s.value" :value="s.value">{{ s.label }}</option>
        </select>
        <select v-model.number="filters.grade" class="cx-select" aria-label="年级">
          <option :value="0">全部年级</option>
          <option v-for="g in GRADES" :key="g.value" :value="g.value">{{ g.label }}</option>
        </select>
        <select v-model.number="filters.reviewStatus" class="cx-select" aria-label="审核状态">
          <option :value="0">全部状态</option>
          <option v-for="s in REVIEW_STATUSES" :key="s.value" :value="s.value">{{ s.label }}</option>
        </select>
        <button type="submit" class="cx-btn">查询</button>
        <span v-if="page" class="cx-toolbar-end">共 <b>{{ page.total }}</b> 道</span>
        <p v-if="studentMessage" class="cx-muted student-message" role="status">{{ studentMessage }}</p>
      </form>

      <div v-if="loading && !page" class="cx-skeleton" aria-busy="true" aria-label="正在加载"><span v-for="n in 6" :key="n"></span></div>
      <div v-else-if="page && page.items.length === 0" class="cx-state">
        <span class="cx-state-icon" aria-hidden="true"><svg width="22" height="22" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.7" stroke-linecap="round" stroke-linejoin="round"><path d="M5 4h11l3 3v13H5z"/><path d="M9 12h6M9 16h4"/></svg></span>
        <strong>没有符合条件的错题</strong>
      </div>
      <div v-else-if="page" class="cx-table-wrap">
        <table class="cx-table" :aria-busy="loading">
          <thead>
            <tr><th>学生</th><th>学科</th><th>年级</th><th>状态</th><th>图片</th><th>创建时间</th><th class="cx-actions">操作</th></tr>
          </thead>
          <tbody>
            <tr v-for="row in page.items" :key="row.id" class="cx-row-link" @click="hasTextSelection() || open(row)">
              <td class="cx-cell-main">
                <div class="cx-who">
                  <span class="cx-avatar" :class="avatarTone(row.studentId)" aria-hidden="true">{{ (row.studentName || '?').slice(0, 1) }}</span>
                  <span class="cx-who-copy">
                    <strong>{{ row.studentName || '未知学生' }}</strong>
                    <small class="cx-mono">{{ row.studentId.slice(0, 8) }}</small>
                  </span>
                </div>
              </td>
              <td data-label="学科"><span class="cx-tag">{{ label(SUBJECTS, row.subject) }}</span></td>
              <td data-label="年级">{{ label(GRADES, row.grade) }}</td>
              <td data-label="状态"><span class="cx-status" :class="reviewTone(row.reviewStatus)">{{ label(REVIEW_STATUSES, row.reviewStatus) }}</span></td>
              <td data-label="图片" class="cx-num">{{ row.images.length }} 张</td>
              <td data-label="创建时间" class="cx-muted cx-num">{{ formatTime(row.createdAt) }}</td>
              <td class="cx-actions">
                <button type="button" class="cx-link" @click.stop="open(row)">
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

    <ConsoleDialog :open="opened !== null" title="错题" width="760px" :locked="saving" @close="opened = null">
      <template v-if="opened">
        <dl class="cx-facts">
          <div><dt>学生</dt><dd>{{ opened.studentName || opened.studentId }}</dd></div>
          <div><dt>审核状态</dt><dd><span class="cx-status" :class="reviewTone(opened.reviewStatus)">{{ label(REVIEW_STATUSES, opened.reviewStatus) }}</span></dd></div>
          <div><dt>创建时间</dt><dd>{{ formatTime(opened.createdAt) }}</dd></div>
          <div v-if="opened.rootCause"><dt>错因</dt><dd>{{ opened.rootCause }}</dd></div>
        </dl>
        <h3 class="cx-section-title">图片 <em class="count">{{ opened.images.length }}</em></h3>
        <div class="images">
          <a v-for="(path, i) in opened.images" :key="path" :href="imageUrl(path, true)" target="_blank" rel="noopener noreferrer" :aria-label="`查看第 ${i + 1} 张原图`">
            <img v-image-state :src="imageUrl(path)" :alt="`第 ${i + 1} 张`" loading="lazy">
          </a>
        </div>
        <h3 class="cx-section-title">修正</h3>
        <div class="edit-row">
          <label class="cx-field">
            <span>学科</span>
            <select v-model.number="draft.subject" class="cx-select"><option v-for="s in SUBJECTS" :key="s.value" :value="s.value">{{ s.label }}</option></select>
          </label>
          <label class="cx-field">
            <span>年级</span>
            <select v-model.number="draft.grade" class="cx-select"><option v-for="g in GRADES" :key="g.value" :value="g.value">{{ g.label }}</option></select>
          </label>
        </div>
        <div class="edit-row">
          <label class="cx-field">
            <span>改到另一名学生（可选）</span>
            <input v-model="moveQuery" class="cx-input" type="search" placeholder="输入学生姓名" @input="findMoveTargets">
          </label>
          <label v-if="moveOptions.length" class="cx-field">
            <span>目标学生</span>
            <select v-model="draft.studentId" class="cx-select">
              <option value="">不更改</option>
              <option v-for="s in moveOptions" :key="s.id" :value="s.id" :disabled="s.id === opened.studentId">{{ s.name }} · {{ label(GRADES, s.grade) }}</option>
            </select>
          </label>
        </div>
        <p v-if="formError" class="cx-alert" role="alert">{{ formError }}</p>
      </template>
      <template #footer>
        <button type="button" class="cx-btn" :disabled="saving" @click="opened = null">关闭</button>
        <button
          type="button"
          class="cx-btn cx-btn-primary"
          :disabled="saving || !opened || (draft.subject === opened.subject && draft.grade === opened.grade && !draft.studentId)"
          @click="save"
        >{{ saving ? '正在保存…' : '保存修改' }}</button>
      </template>
    </ConsoleDialog>
  </section>
</template>

<script setup lang="ts">
import { vImageState } from '@shared/utils/imageState'
import { computed, onBeforeUnmount, onMounted, reactive, ref } from 'vue'
import ConsoleDialog from '@shared/components/layout/ConsoleDialog.vue'
import { consoleErrorMessage, type ConsoleApi } from '@shared/utils/consoleApi'
import { avatarTone, hasTextSelection } from '@shared/composables/useConsoleCopy'
import { GRADES, REVIEW_STATUSES, SUBJECTS, formatTime, imageUrl, label } from './options'

interface MistakeRow {
  id: string
  studentId: string
  studentName: string | null
  subject: number
  grade: number
  reviewStatus: number
  rootCause: string | null
  images: string[]
  createdAt: string | null
}
interface MistakePage { items: MistakeRow[], total: number, page: number, pageSize: number }

const props = defineProps<{ api: ConsoleApi }>()

const PAGE_SIZE = 20
const page = ref<MistakePage | null>(null)
const loading = ref(false)
const error = ref('')
const notice = ref('')
const filters = reactive({ studentId: '', subject: 0, grade: 0, reviewStatus: 0 })
let applied = { ...filters }
const studentQuery = ref('')
const studentOptions = ref<Array<{ id: string, name: string, grade: number }>>([])
const opened = ref<MistakeRow | null>(null)
const draft = reactive({ subject: 0, grade: 0, studentId: '' })
const studentMessage = ref('')
const moveQuery = ref('')
const moveOptions = ref<Array<{ id: string, name: string, grade: number }>>([])
const saving = ref(false)
const formError = ref('')
let sequence = 0
let studentSequence = 0
let studentTimer: ReturnType<typeof setTimeout> | undefined
let moveTimer: ReturnType<typeof setTimeout> | undefined
let moveSequence = 0

const REVIEW_TONES: Record<number, string> = { 1: 'cx-status--warn', 2: 'cx-status--ok', 3: 'cx-status--muted' }
const reviewTone = (status: number) => REVIEW_TONES[status] ?? 'cx-status--muted'
const pageCount = computed(() => Math.max(1, Math.ceil((page.value?.total ?? 0) / PAGE_SIZE)))

async function load(target = 1) {
  const current = ++sequence
  loading.value = true
  const query = new URLSearchParams({ page: String(target), pageSize: String(PAGE_SIZE) })
  if (applied.studentId) query.set('studentId', applied.studentId)
  for (const key of ['subject', 'grade', 'reviewStatus'] as const) if (applied[key]) query.set(key, String(applied[key]))
  try {
    const result = await props.api.get<MistakePage>(`/api/console/mistakes?${query}`)
    if (current !== sequence) return
    // A save that moved the last row of the last page out of the filter leaves an empty page.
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
  // A typed name must pick a student; otherwise the query would silently cover everyone.
  if (studentQuery.value.trim() && !filters.studentId) {
    studentMessage.value = studentOptions.value.length ? '请在右侧选择一名学生，或清空姓名' : '没有找到这个学生，请修改姓名或清空'
    return
  }
  notice.value = ''
  applied = { ...filters }
  void load(1)
}

function findStudents() {
  clearTimeout(studentTimer)
  studentTimer = setTimeout(async () => {
    const name = studentQuery.value.trim()
    const current = ++studentSequence
    studentMessage.value = ''
    filters.studentId = ''
    if (!name) {
      studentOptions.value = []
      return
    }
    try {
      const result = await props.api.get<{ items: Array<{ id: string, name: string, grade: number }> }>(`/api/console/students?name=${encodeURIComponent(name)}`)
      if (current !== studentSequence) return
      studentOptions.value = result.items
      filters.studentId = result.items.length === 1 ? result.items[0].id : ''
      if (result.items.length === 0) studentMessage.value = '没有找到这个学生'
    } catch (e) {
      if (current === studentSequence) studentMessage.value = consoleErrorMessage(e)
    }
  }, 300)
}

function open(row: MistakeRow) {
  opened.value = row
  draft.subject = row.subject
  draft.grade = row.grade
  draft.studentId = ''
  moveQuery.value = ''
  moveOptions.value = []
  formError.value = ''
}

function findMoveTargets() {
  clearTimeout(moveTimer)
  moveTimer = setTimeout(async () => {
    const name = moveQuery.value.trim()
    const current = ++moveSequence
    draft.studentId = ''
    if (!name) { moveOptions.value = []; return }
    try {
      const result = await props.api.get<{ items: Array<{ id: string, name: string, grade: number }> }>(`/api/console/students?name=${encodeURIComponent(name)}`)
      if (current === moveSequence) moveOptions.value = result.items
    } catch (e) {
      if (current === moveSequence) formError.value = consoleErrorMessage(e)
    }
  }, 300)
}

async function save() {
  const row = opened.value
  if (!row) return
  saving.value = true
  formError.value = ''
  try {
    const updated = await props.api.put<MistakeRow>(`/api/console/mistakes/${row.id}`, {
      subject: draft.subject,
      grade: draft.grade,
      ...(draft.studentId ? { studentId: draft.studentId } : {}),
    })
    opened.value = null
    notice.value = `已把错题改为${updated.studentName ? `${updated.studentName}的` : ''}${label(SUBJECTS, updated.subject)} · ${label(GRADES, updated.grade)}`
    await load(page.value?.page ?? 1)
  } catch (e) {
    formError.value = consoleErrorMessage(e)
  } finally {
    saving.value = false
  }
}

onMounted(() => { void load(1) })
onBeforeUnmount(() => {
  clearTimeout(studentTimer)
  clearTimeout(moveTimer)
})
</script>

<style scoped>
.student-query {
  width: 200px;
}

.student-message {
  flex-basis: 100%;
  margin: 0;
  font-size: 12.5px;
}

.count {
  margin-left: 4px;
  color: var(--color-text-muted);
  font-style: normal;
  font-weight: 500;
}

.images {
  display: grid;
  grid-template-columns: repeat(auto-fill, minmax(160px, 1fr));
  gap: 10px;
  margin-bottom: 4px;
}

.images a {
  display: block;
  border-radius: 12px;
  overflow: hidden;
  border: 1px solid var(--color-border);
  transition: border-color 0.15s ease, box-shadow 0.15s ease;
}

.images a:hover {
  border-color: var(--color-border-hover);
  box-shadow: var(--shadow-hover);
}

.images a:focus-visible {
  outline: 2px solid var(--color-brand);
  outline-offset: 2px;
}

.images img {
  display: block;
  width: 100%;
  height: 160px;
  object-fit: contain;
  background: var(--color-surface-subtle);
}

.edit-row {
  display: grid;
  grid-template-columns: repeat(auto-fit, minmax(200px, 1fr));
  gap: 0 12px;
}

@media (max-width: 640px) {
  .images {
    grid-template-columns: repeat(2, minmax(0, 1fr));
  }

  .images img {
    height: 130px;
  }
}
</style>
