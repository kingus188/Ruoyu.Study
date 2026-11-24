<template>
  <BaseDrawer :visible="visible" drawer-class="archive-drawer" max-width="880px" @close="previewing ? $emit('close-preview') : $emit('close')">
    <template #header>
      <header class="archive-head">
        <h2 class="record-dialog-title">错题详情</h2>
        <CloseButton variant="quiet" aria-label="关闭错题详情" @click="$emit('close')" />
      </header>
    </template>
    <p v-if="loading" role="status" class="notice">正在读取错题…</p>
    <div v-else-if="error" role="alert" class="notice">{{ error }} <button type="button" @click="$emit('retry')">重新读取</button></div>
    <article v-else-if="record" class="archive-page">
      <header class="paper-head">
        <div class="metadata">
          <span v-if="record.subject || record.grade">{{ [record.subject, record.grade].filter(Boolean).join(' · ') }}</span>
          <time :datetime="record.createdAt">{{ formatDateTime(record.createdAt) }}</time>
        </div>
        <h3 :class="{ 'image-title': !record.questionText }">{{ record.questionText || (urls.length ? '原题图片' : '错题记录') }}</h3>
        <p v-if="record.automaticCollection">根据答疑自动收录，尚未经老师审核</p>
      </header>
      <div class="sheet-body">
        <section v-if="urls.length" class="archive-photos" aria-label="题目图片">
          <figure v-for="(url, index) in urls" :key="url">
            <button type="button" :aria-label="`放大第 ${index + 1} 张题图`" title="查看大图" @click="$emit('preview', urls, index)">
              <MistakeImage :src="url" :alt="`题目图片 ${index + 1}`" loading="lazy" />
              <PhotoZoomIcon badge />
            </button>
            <figcaption v-if="urls.length > 1">{{ index + 1 }} / {{ urls.length }}</figcaption>
          </figure>
        </section>
        <div v-if="hasAnalysis || record.description || record.comments || record.knowledgePoint" class="review-notes">
          <MistakeAnswerAnalysis v-if="hasAnalysis" :student-answer="record.studentAnswer" :reference-answer="record.referenceAnswer"
            :evidence="record.evidence" :explanation="record.explanation" />
          <section v-if="record.description" class="note"><h4>错因记录</h4><p>{{ record.description }}</p></section>
          <section v-if="record.knowledgePoint" class="note"><h4>知识点</h4><p>{{ record.knowledgePoint }}</p></section>
          <section v-if="record.comments" class="note"><h4>备注</h4><p>{{ record.comments }}</p></section>
        </div>
        <p v-if="!urls.length && !hasAnalysis && !record.description && !record.questionText && !record.comments && !record.knowledgePoint" class="notice">这条记录只保留了归档信息。</p>
      </div>
    </article>
  </BaseDrawer>
</template>

<script setup lang="ts">
import PhotoZoomIcon from '@shared/components/common/PhotoZoomIcon.vue'
import { computed } from 'vue'
import CloseButton from '@shared/components/common/CloseButton.vue'
import BaseDrawer from '@shared/components/data/BaseDrawer.vue'
import MistakeImage from '@shared/components/common/MistakeImage.vue'
import MistakeAnswerAnalysis from '@shared/components/data/MistakeAnswerAnalysis.vue'
import type { RecordItem } from '@/types'
import { formatDateTime } from '@/utils/record'

const props = defineProps<{ record: RecordItem | null; visible: boolean; loading: boolean; error: string; previewing: boolean }>()
defineEmits<{ close: []; 'close-preview': []; retry: []; preview: [urls: string[], index: number] }>()
const urls = computed(() => props.record?.imageUrls ?? [])
const hasAnalysis = computed(() => [props.record?.studentAnswer, props.record?.referenceAnswer,
  props.record?.evidence, props.record?.explanation].some(value => value?.trim()))
</script>

<style scoped>
:global(.drawer-container.archive-drawer) { width: min(880px, 100%); min-width: 0; max-height: 94dvh; overflow: hidden; }
:global(.archive-drawer .drawer-header) { padding: 0; }
:global(.archive-drawer .drawer-body) { padding: 16px clamp(12px, 3vw, 28px) max(20px, env(safe-area-inset-bottom)); background: var(--paper); }
.archive-head, .metadata { display: flex; align-items: center; gap: 10px; }
.archive-head { padding: 4px 12px 4px 18px; justify-content: space-between; border-bottom: 1px solid var(--line); }
.notice button { min-width: 44px; min-height: 44px; padding: 0 12px; border: 1px solid var(--line); border-radius: 8px; background: var(--paper-high); color: var(--ink); font-size: 14px; cursor: pointer; }
.archive-page { border-radius: 14px; border: 1px solid var(--line); overflow: hidden; background: #fffdf8; }
.paper-head { border-top: 4px solid var(--color-brand); padding: 17px 18px; border-bottom: 1px solid var(--line); background: linear-gradient(120deg, #eef2e8, #fbf8ef); }
.metadata { justify-content: space-between; color: #516758; font-size: 13px; }
.metadata span { font-weight: 400; }
.paper-head h3 { margin-top: 8px; font: 400 1.125rem/1.6 var(--font-display); white-space: pre-wrap; overflow-wrap: anywhere; }
.paper-head .image-title { font: 400 .9375rem/1.5 var(--font-sans); }
.paper-head p, .notice { color: var(--color-text-secondary); font-size: 14px; }
.sheet-body, .review-notes, .archive-photos { display: grid; gap: 17px; min-width: 0; align-content: start; }
.sheet-body { padding: 16px; }
.sheet-body:empty { display: none; }
.archive-photos { grid-auto-flow: column; grid-auto-columns: min(84%, 330px); overflow-x: auto; scroll-snap-type: x proximity; gap: 8px; }
.archive-photos:has(> :only-child) { grid-auto-columns: 100%; }
.archive-photos button { position: relative; width: 100%; overflow: hidden; border: 1px solid var(--line); border-radius: 9px; background: var(--paper); cursor: zoom-in; display: block; min-height: 44px; }
.archive-photos img { width: 100%; max-height: 205px; object-fit: contain; display: block; }
.archive-photos figure { margin: 0; min-width: 0; scroll-snap-align: start; }
.archive-photos figcaption { padding-top: 3px; color: var(--ink-muted); font-size: .75rem; font-variant-numeric: tabular-nums; }
.note { border-top: 1px dashed var(--line); padding-top: 12px; }
.note:first-child { border-top: 0; padding-top: 0; }
.note h4 { font: 600 .8125rem/1.5 var(--font-sans); color: var(--ink-soft); }
.note p { white-space: pre-wrap; overflow-wrap: anywhere; margin-top: 4px; line-height: 1.65; }
@media (min-width: 768px) {
  .sheet-body:has(.archive-photos):has(.review-notes) { grid-template-columns: minmax(0, 5fr) minmax(0, 6fr); align-items: start; }
  .paper-head h3 { font-size: 1.25rem; }
  .paper-head { padding: 18px 26px; }
  .sheet-body { padding: 22px 26px; }
  .archive-photos img { max-height: 340px; }
}
</style>
