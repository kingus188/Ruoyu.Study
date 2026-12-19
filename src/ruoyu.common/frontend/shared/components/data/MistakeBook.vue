<template>
  <div class="ip-page mistake-book">
    <div v-if="!hideOverline" class="page-overline"><span class="cn">错题本</span><span lang="en">MISTAKES</span></div>
    <slot name="select-student" />
    <EmendaWorkspace ref="workspace" v-if="!reviewer" :key="studentId + ':' + sessionKey" :student-id="studentId" :session-key="sessionKey"
      :fetcher="fetcher" :reviewer="reviewer" @saved="archiveRevision++" @reupload="emit('reupload', $event)">
      <template #upload="upload"><slot name="upload" v-bind="upload" /></template>
      <template #records="records">
        <section class="workspace-section workspace-section--records" aria-labelledby="processing-heading">
          <div class="workspace-section-head">
            <h2 id="processing-heading">上传记录</h2>
          </div>
          <p v-if="records.listError" class="compact-empty" role="alert">
            {{ records.listError }} <button type="button" @click="records.refresh()">重试</button>
          </p>
          <p v-if="records.startError" class="compact-empty" role="alert">{{ records.startError }}</p>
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
    <section class="workspace-section" aria-labelledby="confirmed-heading">
      <!-- The teacher page holds only this archive, so the page eyebrow already names it; the heading stays for assistive technology. -->
      <div class="workspace-section-head" :class="{ 'visually-hidden': reviewer }"><div><h2 id="confirmed-heading">错题本</h2></div></div>
      <slot name="archive" :revision="archiveRevision" />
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
const workspace = ref<InstanceType<typeof EmendaWorkspace> | null>(null)
defineExpose({ refreshUploads: () => workspace.value?.refreshUploads(), openUpload: (id: string) => workspace.value?.openUpload(id) })
</script>

<style scoped>
.mistake-book:has(> .sheet-detail[open]) > .workspace-section--records { display: none; }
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
  margin-top: 6px;
  scroll-margin-top: 16px;
}

.workspace-section-head {
  display: flex;
  align-items: center;
  justify-content: space-between;
  gap: 16px;
  padding: 2px 2px 10px;
  border-bottom: 1px solid var(--color-border-subtle);
}

.workspace-section-head h2 {
  display: flex;
  align-items: center;
  gap: 10px;
  font-family: var(--font-display);
  font-size: 20px;
  font-weight: 600;
  letter-spacing: 0.03em;
}

/* Both sections share one heading treatment: a short brand tick, the title and a hairline rule. */
.workspace-section-head h2::before {
  content: "";
  width: 3px;
  height: 16px;
  border-radius: 2px;
  background: var(--color-brand);
  opacity: 0.85;
}

.workspace-section--records {
  gap: 14px;
}


/* 明窗: section titles are plain bold sans, without the brand bar or the hairline under them. */
:root[data-skin="mingchuang"] .workspace-section-head { padding-bottom: 2px; border-bottom: 0; }
:root[data-skin="mingchuang"] .workspace-section-head h2 { font-size: 16px; font-weight: 700; letter-spacing: 0; }
:root[data-skin="mingchuang"] .workspace-section-head h2::before { display: none; }
</style>
