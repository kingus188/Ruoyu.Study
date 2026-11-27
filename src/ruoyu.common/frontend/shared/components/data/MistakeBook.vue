<template>
  <div class="ip-page">
    <div class="page-overline"><span class="cn">错题本</span><span lang="en">MISTAKES</span></div>
    <slot v-if="!allStudents" name="select-student" />
    <EmendaWorkspace :key="studentId + ':' + sessionKey" :student-id="studentId" :session-key="sessionKey"
      :fetcher="fetcher" :reviewer="reviewer" @saved="archiveRevision++; emit('saved')" @reupload="emit('reupload', $event)">
      <template #upload="upload"><slot name="upload" v-bind="upload" /></template>
      <template #records="records">
        <section class="workspace-section" aria-labelledby="processing-heading">
          <div class="workspace-section-head">
            <h2 id="processing-heading">{{ allStudents ? '待确认错题' : '处理中' }}</h2>
          </div>
          <template v-if="!allStudents">
            <p v-if="records.listError" class="compact-empty" role="alert">
              {{ records.listError }} <button type="button" @click="records.refresh()">重试</button>
            </p>
            <slot name="processing" v-bind="records">
              <div v-if="records.jobs.length" class="upload-grid">
                <UploadRecordCard v-for="job in records.jobs" :key="job.id" reviewer
                  :record="extractionCard(job, records.options?.canReadOriginals ? studentId : undefined)"
                  @view-images="records.openJob(job.id)" @view-detail="records.openJob(job.id)" />
              </div>
              <p v-else-if="!records.listError" class="compact-empty">{{ records.listing ? '正在读取处理进度…' : '暂无上传记录。' }}</p>
              <nav v-if="records.page > 1 || records.hasMore" class="paging" aria-label="上传记录分页">
                <button :disabled="records.listing || records.page === 1" @click="records.previousPage()">上一页</button>
                <span>第 {{ records.page }} 页</span>
                <button :disabled="records.listing || !records.hasMore" @click="records.loadMore()">下一页</button>
              </nav>
            </slot>
          </template>
          <PendingMistakes v-if="allStudents || reviewer || students.length > 1" :students="students"
            :student-id="studentId" :covered-jobs="allStudents ? undefined : records.jobs" :subjects="allStudents ? subjects : undefined"
            :reviewer="reviewer" :fetcher="fetcher" :session-key="sessionKey" @count="emit('count', $event)" @reviewed="archiveRevision++">
            <template #legacy="detail"><slot name="legacy" v-bind="detail" /></template>
          </PendingMistakes>
        </section>
      </template>
    </EmendaWorkspace>
    <section v-if="!allStudents" class="workspace-section" aria-labelledby="confirmed-heading">
      <div class="workspace-section-head"><div><h2 id="confirmed-heading">已确认错题</h2></div></div>
      <slot name="archive" :revision="archiveRevision" />
    </section>
  </div>
</template>

<script setup lang="ts">
import { ref } from 'vue'
import EmendaWorkspace from './EmendaWorkspace.vue'
import PendingMistakes from './PendingMistakes.vue'
import UploadRecordCard from './UploadRecordCard.vue'
import { extractionCard } from '../../utils/extractionCard'
import type { EmendaFetcher } from '../../types/emenda'
defineProps<{
  students: { id: string; name: string }[]; studentId: string; sessionKey: string
  fetcher: EmendaFetcher; reviewer?: boolean; allStudents?: boolean; subjects?: number[]
}>()
const emit = defineEmits<{ reupload: [status: string]; count: [value: number]; saved: [] }>()
const archiveRevision = ref(0)
</script>

<style scoped>
.workspace-section:has(.pending-list .pending-question) :deep(.compact-empty:not([role="alert"])) { display: none; }
.upload-grid { display:grid; gap:12px; }
.paging { display:flex; justify-content:center; gap:12px; align-items:center; }
.paging button { padding:6px 10px; }
@media(min-width:1024px){ .upload-grid { grid-template-columns:repeat(2,minmax(0,1fr)); } }
.workspace-section {
  display: flex;
  flex-direction: column;
  gap: 12px;
  scroll-margin-top: 16px;
}

.workspace-section-head {
  display: flex;
  align-items: flex-end;
  justify-content: space-between;
  gap: 16px;
  padding: 4px 2px 0;
}

.workspace-section-head h2 {
  font-family: var(--font-display);
  font-size: 19px;
  font-weight: 600;
  letter-spacing: 0.03em;
}

.page-overline {
  display: flex;
  align-items: center;
  gap: 8px;
  padding-top: 4px;
  font-family: var(--font-mono);
  font-size: 9px;
  line-height: 1.2;
  letter-spacing: 0.14em;
  text-transform: uppercase;
  color: var(--color-text-muted);
}

.page-overline::before {
  content: "";
  width: 18px;
  height: 1px;
  background: var(--color-brand);
  opacity: 0.7;
}

.page-overline .cn {
  color: var(--color-text-tertiary);
  letter-spacing: 0.08em;
}

</style>
