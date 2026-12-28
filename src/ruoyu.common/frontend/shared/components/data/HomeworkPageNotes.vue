<template>
  <template v-if="notes.length">
    <button class="notes-trigger" type="button" aria-haspopup="dialog" @click="panel?.showModal()">
      本页批注 <span>{{ notes.length }}</span>
    </button>
    <dialog ref="panel" class="page-notes" aria-label="本页批注" @click.self="panel?.close()">
      <header>
        <h2 class="dialog-title">本页批注 <small>{{ notes.length }} 条文字</small></h2>
        <CloseButton variant="quiet" aria-label="关闭本页批注" @click="panel?.close()" />
      </header>
      <ol tabindex="0">
        <li v-for="note in notes" :key="note.id">{{ annotationPlainText(note.text) }}</li>
      </ol>
    </dialog>
  </template>
</template>

<script setup lang="ts">
import { computed, ref } from 'vue'
import CloseButton from '@shared/components/common/CloseButton.vue'
import { annotationPlainText, parseAnnotationDocument, type AnnotationMark } from '@shared/utils/homeworkAnnotation'

const props = defineProps<{
  marks?: AnnotationMark[]
  documentJson?: string | null
}>()
const panel = ref<HTMLDialogElement | null>(null)
const notes = computed(() => {
  const marks = props.marks ?? parseAnnotationDocument(props.documentJson).marks
  return marks.filter(mark => mark.type === 'text' && mark.text?.trim())
})
</script>

<style scoped>
.notes-trigger {
  flex: none;
  margin-left: auto;
  padding: 0 12px;
  min-height: 44px;
  border: 0;
  border-radius: var(--radius-full);
  background: var(--control);
  box-shadow: var(--rim);
  color: #faf9f6;
  font: inherit;
  font-size: 13px;
  white-space: nowrap;
  cursor: pointer;
}
.notes-trigger span { margin-left: 3px; font-variant-numeric: tabular-nums; }
.page-notes {
  width: min(440px, calc(100vw - 32px));
  margin: auto;
  padding: 0;
  border: 0;
  border-radius: var(--radius-lg);
  background: var(--color-surface);
  color: var(--color-text-primary);
}
.page-notes::backdrop { background: rgb(0 0 0 / 45%); }
header { border-bottom: 1px solid var(--color-border); display: flex; align-items: center; justify-content: space-between; padding: 6px 8px 6px 20px; }
h2 { margin: 0; }
small { margin-left: 6px; font-size: 13px; font-weight: 400; color: var(--color-text-secondary); }
ol {
  max-height: min(64dvh, 540px);
  overflow: auto;
  overscroll-behavior: contain;
  margin: 0;
  padding: 0 20px 12px 44px;
  list-style: decimal;
  text-align: left;
  font-size: 16px;
  line-height: 1.6;
}
li + li { border-top: 1px solid var(--color-border); }
li { padding: 10px 0; white-space: pre-wrap; overflow-wrap: anywhere; }
li::marker { color: var(--color-text-secondary); font-size: 14px; }
@media (max-width: 720px) { .notes-trigger { font-size: 12px; } }
@media (max-width: 360px) {
  .notes-trigger { padding: 0 8px; }
  .notes-trigger span { display: none; }
}
</style>
