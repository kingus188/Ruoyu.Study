<template>
  <section v-if="!coveredJobs || active || error || visibleRows.length || pages > 1" class="pending-list" aria-label="待确认错题">
    <div v-if="!coveredJobs" class="filters">
      <span aria-live="polite">{{ loading ? '正在读取…' : error ? '读取失败' : total + ' 道待确认' }}</span>
      <select v-if="subjects && subjects.length > 1" v-model="subject" aria-label="按学科筛选">
        <option value="">全部学科</option>
        <option v-for="id in subjects" :key="id" :value="id">{{ subjectNames[id] || id }}</option>
      </select>
    </div>
    <p v-if="error" role="alert">待确认错题暂时无法读取。<button type="button" @click="refresh++">重试</button></p>
    <p v-else-if="!loading && !rows.length">暂无待确认错题。</p>
    <div v-else class="rows" :aria-busy="loading">
      <button v-for="row in visibleRows" :key="row.id" class="pending-question" type="button" @click="active = row">
        <span class="owner">{{ nameOf(row.studentId) }}</span>
        <span class="question"><small>{{ row.subjectName }}</small><strong>{{ row.description || '查看上传的错题' }}</strong></span>
        <span class="action">{{ row.sourceUploadId.startsWith('extract:') || reviewer ? '去核对' : '查看' }} ›</span>
      </button>
    </div>
    <nav v-if="pages > 1" class="paging" aria-label="待确认错题分页">
      <button :disabled="page === 1 || loading" @click="page--">上一页</button><span>{{ page }} / {{ pages }}</span>
      <button :disabled="page >= pages || loading" @click="page++">下一页</button>
    </nav>
    <EmendaWorkspace v-if="active && target" :key="active.id" :student-id="active.studentId" :reviewer="reviewer"
      :session-key="sessionKey" :fetcher="fetcher" :target="target" @closed="finish" @saved="emit('reviewed')" />
    <slot v-else-if="active && reviewer" name="legacy" :item-id="active.id" :close="finish" :saved="() => emit('reviewed')" />
    <dialog v-else-if="active" ref="legacyDialog" aria-label="历史错题" @close="active = null">
      <h3>{{ nameOf(active.studentId) }} · {{ active.subjectName }}</h3>
      <MistakeImage v-if="active.imageUrl" :src="resolveImageUrl(active.imageUrl)" alt="错题图片" />
      <p>{{ active.description || '历史上传记录' }}</p><p>待教师确认</p>
      <button autofocus @click="legacyDialog?.close()">关闭</button>
    </dialog>
  </section>
</template>

<script setup lang="ts">
import { computed, ref, watch } from 'vue'
import EmendaWorkspace from './EmendaWorkspace.vue'
import MistakeImage from '../common/MistakeImage.vue'
import { resolveImageUrl } from '../../utils/url'
import type { EmendaFetcher } from '../../types/emenda'
interface PendingItem {
  id: string; studentId: string; subjectName: string; sourceUploadId: string
  questionId?: string; description?: string; imageUrl?: string
}
const props = defineProps<{
  students: { id: string; name: string }[]; subjects?: number[]; reviewer?: boolean
  studentId: string; coveredJobs?: { id: string }[]
  sessionKey: string; fetcher: EmendaFetcher
}>()
const emit = defineEmits<{ count: [value: number]; reviewed: [] }>()
const subjectNames: Record<number,string> = {1:'语文',2:'数学',3:'英语',4:'物理',5:'化学',6:'生物',7:'历史',8:'地理',9:'政治'}
const subject = ref(''), page = ref(1), refresh = ref(0)
const total = ref(0), pages = ref(0), loading = ref(true), error = ref(false)
const rows = ref<PendingItem[]>([]), active = ref<PendingItem | null>(null)
// A visible upload card already opens every pending question in that extraction.
const visibleRows = computed(() => {
  if (!props.coveredJobs) return rows.value
  const uploadIds = new Set(props.coveredJobs.map(job => 'extract:' + job.id.replace(/-/g, '').toLowerCase()))
  return rows.value.filter(row => !uploadIds.has(row.sourceUploadId.replace(/-/g, '').toLowerCase()))
})
const legacyDialog = ref<HTMLDialogElement>()
const nameOf = (id: string) => props.students.find(s => s.id.toLowerCase() === id.toLowerCase())?.name || '学生'
const target = computed(() => active.value?.sourceUploadId.startsWith('extract:') ? {
  job: active.value.sourceUploadId.slice(8), question:active.value.questionId || '', studentName:nameOf(active.value.studentId)
} : null)
function finish() {
  active.value = null
  refresh.value++
}
watch(legacyDialog, dialog => dialog?.showModal(), { flush:'post' })
watch([() => props.studentId, subject], () => { page.value = 1; active.value = null }, { flush:'sync' })
const roster = computed(() => props.students.map(s => s.id).join(','))
watch(roster, () => {
  active.value = null
})
watch([() => props.studentId, subject, page, refresh, roster, () => props.sessionKey], async (_, __, onCleanup) => {
  const controller = new AbortController()
  onCleanup(() => controller.abort())
  loading.value = true; error.value = false; rows.value = []
  const query = new URLSearchParams({page:String(page.value), pageSize:'12'})
  if (props.studentId) query.set('studentId', props.studentId)
  if (subject.value) query.set('subjects',String(subject.value))
  try {
    const res = await props.fetcher('/api/mistake/pending-items?' + query, { signal:controller.signal })
    const body = await res.json()
    if (controller.signal.aborted) return
    if (!res.ok || !body.success || !Array.isArray(body.data)) throw new Error('Queue unavailable')
    rows.value = body.data; total.value = body.total; pages.value = body.totalPages
    if (typeof body.allSubjectsTotal === 'number') emit('count',body.allSubjectsTotal)
    if (page.value > Math.max(1,pages.value)) page.value = Math.max(1,pages.value)
  } catch { if (!controller.signal.aborted) error.value = true }
  finally { if (!controller.signal.aborted) loading.value = false }
}, { immediate:true })
</script>

<style scoped>
.pending-list { display:grid; gap:10px; min-width:0; }
.filters,.paging { display:flex; align-items:center; flex-wrap:wrap; gap:8px; font-size:13px; color:var(--color-text-secondary); }
.filters>span { margin-right:auto; }
select,.paging button,dialog button { max-width:100%; min-height:36px; padding:4px 10px; border:1px solid var(--color-border); border-radius:var(--radius-sm); background:var(--color-surface-elevated); color:var(--ink); }
.rows { display:grid; gap:8px; }
.pending-question { display:flex; align-items:center; gap:14px; text-align:left; background:var(--color-surface-elevated); border:1px solid var(--color-border); border-radius:var(--radius-md); padding:12px 16px; color:var(--ink); font:inherit; cursor:pointer; min-width:0; }
.owner { color:var(--color-text-secondary); font-size:13px; overflow-wrap:anywhere; max-width:24%; }
.question { display:grid; gap:4px; flex:1; min-width:0; overflow-wrap:anywhere; }
.question small { color:var(--color-text-secondary); }
.question strong { font-size:14px; font-weight:500; }
.action { white-space:nowrap; font-size:13px; color:var(--color-brand); }
.paging { justify-content:center; }
p { color:var(--color-text-secondary); font-size:14px; }
dialog { margin:auto; padding:20px; width:min(420px,92vw); border:1px solid var(--line); border-radius:var(--radius-md); background:var(--paper-high); }
dialog img { max-width:100%; max-height:45dvh; } dialog p { margin-block:12px; }
</style>
