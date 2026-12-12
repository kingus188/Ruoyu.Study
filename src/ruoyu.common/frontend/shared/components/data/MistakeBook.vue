<template>
  <div class="ip-page mistake-book" :class="{ 'student-book': !reviewer }">
    <div v-if="!hideOverline" class="page-overline"><span class="cn">错题本</span><span lang="en">MISTAKES</span></div>
    <slot name="select-student" />
    <EmendaWorkspace ref="workspace" v-if="!reviewer" :key="studentId + ':' + sessionKey" :student-id="studentId" :session-key="sessionKey"
      :fetcher="fetcher" :reviewer="reviewer" @saved="archiveRevision++" @reupload="emit('reupload', $event)">
      <template #upload="upload"><slot name="upload" v-bind="upload" /></template>
      <template #records="records">
        <section class="workspace-section workspace-section--records" aria-labelledby="processing-heading">
          <div class="workspace-section-head">
            <h2 id="processing-heading">上传记录</h2>
            <button type="button" class="jump-archive" @click="jumpToArchive">
              查看已收录错题
              <svg width="15" height="15" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.8" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true">
                <path d="M12 4v16m-7-7 7 7 7-7"/>
              </svg>
            </button>
          </div>
          <p v-if="records.listError" class="ip-alert" role="alert">
            {{ records.listError }} <button type="button" @click="records.refresh()">重试</button>
          </p>
          <p v-if="records.startError" class="ip-alert" role="alert">{{ records.startError }}</p>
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
        </section>
      </template>
    </EmendaWorkspace>
    <section ref="archive" class="workspace-section" aria-labelledby="confirmed-heading" :tabindex="reviewer ? undefined : -1">
      <!-- The student list places this heading next to its count and print action. -->
      <h2 v-if="reviewer" class="visually-hidden" id="confirmed-heading">错题本</h2>
      <slot name="archive" :revision="archiveRevision" heading-id="confirmed-heading" />
    </section>
  </div>
</template>

<script setup lang="ts">
import { ref } from 'vue'
import EmendaWorkspace from './EmendaWorkspace.vue'
import UploadRecordCard from './UploadRecordCard.vue'
import { extractionCard } from '../../utils/extractionCard'
import type { EmendaFetcher } from '../../types/emenda'
defineProps<{
  studentId: string; sessionKey: string; fetcher: EmendaFetcher; reviewer?: boolean
  /** The host page already shows its own eyebrow above this book. */
  hideOverline?: boolean
}>()
const emit = defineEmits<{ reupload: [status: string] }>()
const archiveRevision = ref(0)
const archive = ref<HTMLElement | null>(null)
function jumpToArchive() {
  archive.value?.focus({ preventScroll: true })
  archive.value?.scrollIntoView({ block: 'start' })
}
const workspace = ref<InstanceType<typeof EmendaWorkspace> | null>(null)
defineExpose({ refreshUploads: () => workspace.value?.refreshUploads(), openUpload: (id: string) => workspace.value?.openUpload(id) })
</script>

<style scoped>
.mistake-book:has(> .extraction-dialog[open]) { max-width: none; height: 100%; }
.mistake-book:has(> .extraction-dialog[open]) > :deep(:not(.extraction-dialog)) { display: none; }
:global(.portal-view:has(.mistake-book > .extraction-dialog[open])) { padding: 0 clamp(12px, 2vw, 32px); }
.visually-hidden { position: absolute; width: 1px; height: 1px; margin: -1px; padding: 0; overflow: hidden; clip-path: inset(50%); white-space: nowrap; border: 0; }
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

.student-book:not(:has(> .extraction-dialog[open])) {
  container: book / inline-size;
  flex-flow: row wrap;
  align-items: flex-start;
  gap: 24px 28px;
}

.student-book > :deep(:not(.workspace-section, .extraction-dialog)) { width: 100%; }
.student-book > .workspace-section { flex: 3 1 430px; min-width: 0; }
.student-book > .workspace-section--records { flex: 2 1 360px; }
.student-book :deep(.list-pagination-summary) { position: static; flex-basis: 100%; text-align: center; }
.jump-archive {
  display: none;
  align-items: center;
  gap: 4px;
  margin-left: auto;
  min-height: 44px;
  border: 0;
  background: transparent;
  color: var(--color-brand);
  font: 600 13px var(--font-sans);
  cursor: pointer;
}

/* The columns wrap below their combined flex bases plus the gutter. */
@container book (width < 818px) {
  .workspace-section--records:has(.upload-card + .upload-card) .jump-archive { display: flex; }
}

.workspace-section-head,
.student-book :deep(.list-stats) {
  min-height: 36px;
  display: flex;
  align-items: center;
  padding-inline: 2px;
}

.student-book :deep(h2:is(#processing-heading, #confirmed-heading)) {
  display: flex;
  align-items: center;
  gap: 10px;
  font: 600 20px/1.35 var(--font-display);
  letter-spacing: 0.03em;
  color: var(--ink);
}

.student-book :deep(h2:is(#processing-heading, #confirmed-heading)::before) {
  content: "";
  width: 4px;
  height: 18px;
  border-radius: var(--radius-full);
  background: var(--color-brand);
}

@media (max-width: 600px) {
  .student-book:not(:has(> .extraction-dialog[open])) { row-gap: 16px; }
  .student-book :deep(h2:is(#processing-heading, #confirmed-heading)) { font-size: 18px; gap: 7px; }
}

</style>
