<template>
  <div class="exam-pages">
    <div v-if="annotations" class="annotation-actions">
      <slot name="actions" />
      <button v-if="$slots.editor" type="button" class="edit-page" :disabled="exporting > 0" @click="editing = true">在线批改</button>
      <button v-if="exam" type="button" :disabled="editing || exporting > 0" @click="download">
        {{ exporting ? `正在导出 ${exporting}/${count} 页` : '导出带批注 PDF' }}
      </button>
      <button v-if="exporting" type="button" @click="exportTask?.abort()">取消导出</button>
      <button v-if="marked.size" type="button" :aria-pressed="showMarks" @click="showMarks = !showMarks">
        {{ showMarks ? '隐藏批注' : '显示批注' }}
      </button>
    </div>
    <p v-if="annotationError || summaryError" role="alert" class="ip-alert">批注暂时无法读取 <button type="button" @click="refreshAnnotations">重试</button></p>
    <p v-if="exportError" role="alert" class="ip-alert">{{ exportError }}</p>
    <RecordPhotoGallery ref="gallery" v-model:index="index" paper lazy-thumbnails :images="pages" :thumbnails="thumbs"
      @thumbnail-visible="loadThumbnail" @preview="zoom = true" @reload="i => i === index ? loadCurrent(true) : loadPage(i, true).catch(() => {})" @approach="near = true">
      <template #overlay="{ index: i }">
        <HomeworkAnnotationOverlay v-if="showMarks && documents[i]" :document-json="documents[i]" :minimum-line-width="2" />
      </template>
      <template #badge="{ index: i }">
        <span v-if="marked.has(i + 1)" class="mark-dot" :aria-label="`第 ${i + 1} 页有批注`" />
      </template>
      <template #unavailable="{ index: i }">
        <div class="placeholder">
          <button v-if="failed && i === index" class="ip-alert" type="button" @click="loadCurrent()">本页读取失败，点击重试</button>
          <span v-else role="status">正在读取照片…</span>
        </div>
      </template>
    </RecordPhotoGallery>
    <section v-if="showMarks && notes.length" class="exam-notes" aria-label="本页批注">
      <h4>本页批注</h4>
      <p v-for="note in notes" :key="note.id">{{ annotationPlainText(note.text) }}</p>
    </section>
    <ImagePreview v-model:visible="zoom" v-model:index="index" gallery-gestures :initial-index="index"
      :image-urls="pages" :thumbnail-urls="thumbs" :original-urls="originals" :load-image="loadPage" :load-original="loadOriginal"
      :return-to="() => gallery?.resume()">
      <template #overlay="{ index: i, scale }">
        <HomeworkAnnotationOverlay v-if="showMarks && documents[i]" :document-json="documents[i]" :scale="scale" :minimum-line-width="2" />
      </template>
    </ImagePreview>
    <slot v-if="editing" name="editor" :page="pagePath(index)" :fetcher="fetcher" :thumbnail="pages[index] || thumbs[index]"
      :index="index" :count="count" :navigate="navigate" :close="closeEditor" />
  </div>
</template>

<script setup lang="ts">
import { computed, onBeforeUnmount, ref, watch } from 'vue'
import { annotationPlainText, parseAnnotationDocument } from '../../utils/homeworkAnnotation'
import HomeworkAnnotationOverlay from './HomeworkAnnotationOverlay.vue'
import type { Exam } from '../../utils/examArchive'
import { exportExamPdf } from '../../utils/examPdf'
import { readExamAnnotation } from '../../utils/examAnnotation'
import ImagePreview from './ImagePreview.vue'
import RecordPhotoGallery from './RecordPhotoGallery.vue'
import type { EmendaFetcher } from '../../types/emenda'

const props = defineProps<{ path: string; count: number; fetcher: EmendaFetcher; annotations?: boolean; exam?: Exam }>()
const index = defineModel<number>('index', { default: 0 })
const zoom = ref(false)
const gallery = ref<InstanceType<typeof RecordPhotoGallery> | null>(null)
const failed = ref(false)
const pages = ref<string[]>(Array(props.count).fill(''))
const thumbs = ref<string[]>(Array(props.count).fill(''))
const originals = ref<string[]>(Array(props.count).fill(''))
const life = new AbortController()
const pending = new Map<string, Promise<void>>()

const showMarks = ref(true)
const editing = ref(false)
const exporting = ref(0)
const exportError = ref('')
let exportTask: AbortController | undefined
async function download() {
  if (!props.exam || exporting.value || editing.value) return
  exportError.value = ''
  const task = exportTask = new AbortController()
  try {
    await exportExamPdf({ ...props.exam }, props.path, props.fetcher, task.signal, i => { exporting.value = i })
  } catch {
    if (!task.signal.aborted) exportError.value = `第 ${exporting.value} 页导出失败，请检查原图和批注后重新导出。`
  } finally {
    exporting.value = 0
    exportTask = undefined
  }
}
const marked = ref(new Set<number>())
/** Marks by page. A page seen before shows its last ones at once while they are read again. */
const documents = ref<Record<number, string>>({})
const currentDocument = computed(() => documents.value[index.value] || '')
const notes = computed(() => parseAnnotationDocument(currentDocument.value).marks
  .filter(mark => mark.type === 'text' && mark.text?.trim()))
const annotationError = ref(false)
const summaryError = ref(false)
const pagePath = (i: number) => props.path + '/pages/' + (i + 1)
const revisions = new Map<number, number>()
let summaryRevision = 0
function navigate(i: number) { index.value = i }
defineExpose({
  showPage(position: number) {
    if (position < 1 || position > props.count) return
    showMarks.value = true
    navigate(position - 1)
  },
})
function closeEditor() {
  editing.value = false
  showMarks.value = true
  documents.value = {}
  void refreshAnnotations()
}
async function refreshAnnotations() {
  if (!props.annotations) return
  // A slow or failed badge request must not block the visible page.
  const ticket = ++summaryRevision
  summaryError.value = false
  void loadMarks(index.value)
  try {
    const response = await props.fetcher(props.path + '/annotations/summary', { signal: life.signal })
    if (!response.ok) throw new Error('Annotation summary unavailable')
    const { data } = await response.json()
    if (ticket !== summaryRevision) return
    if (!Array.isArray(data?.positions)) throw new Error('Invalid summary')
    const positions = new Set<number>(data.positions)
    if (currentDocument.value) positions.add(index.value + 1)
    marked.value = positions
  } catch {
    if (ticket === summaryRevision) summaryError.value = true
  }
}
async function loadMarks(i: number) {
  const ticket = (revisions.get(i) ?? 0) + 1
  revisions.set(i, ticket)
  if (i === index.value) annotationError.value = false
  try {
    const page = await readExamAnnotation(props.fetcher, pagePath(i), life.signal)
    if (ticket !== revisions.get(i)) return
    documents.value[i] = page.marked ? page.documentJson : ''
    if (page.marked) marked.value.add(i + 1)
    else marked.value.delete(i + 1)
  } catch {
    if (ticket === revisions.get(i) && i === index.value) annotationError.value = true
  }
}
void refreshAnnotations()
watch(index, i => {
  annotationError.value = false
  if (props.annotations && !editing.value) void loadMarks(i)
})

// Each mounted gallery belongs to one paper. Zoom and inline paging share the same index and display bytes.
// `again` replaces bytes that arrived but could not be shown.
async function load(target: string[], i: number, suffix: string, again = false) {
  if (i < 0 || i >= target.length || (target[i] && !again)) return
  if (target[i]) { URL.revokeObjectURL(target[i]!); target[i] = '' }
  const path = pagePath(i) + suffix
  if (pending.has(path)) return pending.get(path)
  const request = props.fetcher(path, { signal: life.signal }).then(async response => {
    if (!response.ok) throw new Error('Page unavailable')
    const blob = await response.blob()
    if (!blob.size) throw new Error('Empty page')
    if (!life.signal.aborted) target[i] = URL.createObjectURL(blob)
  }).finally(() => pending.delete(path))
  pending.set(path, request)
  return request
}
function loadThumbnail(i: number) {
  if (!pages.value[i]) void load(thumbs.value, i, '?size=thumbnail').catch(() => {})
}
function loadOriginal(i: number) {
  return load(originals.value, i, '')
}
const loadPage = (i: number, again = false) => load(pages.value, i, '?size=medium', again)
async function loadCurrent(again = false) {
  failed.value = false
  const page = index.value
  try { await loadPage(page, again) }
  catch {
    if (page === index.value) failed.value = true
  }
}
watch(index, () => loadCurrent(), { immediate: true })
/** Somebody is paging by hand, so the pages on either side are about to be seen, with their marks. */
const near = ref(false)
watch([index, near, zoom], ([i, paging, open]) => {
  if (paging || open) for (const n of [i - 1, i + 1]) {
    if (n < 0 || n >= props.count) continue
    void loadPage(n).catch(() => {})
    if (props.annotations && !editing.value && marked.value.has(n + 1) && !documents.value[n]) void loadMarks(n)
  }
})
onBeforeUnmount(() => {
  exportTask?.abort()
  life.abort()
  for (const url of [...pages.value, ...thumbs.value, ...originals.value]) if (url) URL.revokeObjectURL(url)
})
</script>

<style scoped>
.exam-pages { min-width: 0; }
.exam-notes { margin-top: 14px; padding: 12px 16px; background: var(--paper-high); border: 1px solid var(--line); border-radius: var(--radius-lg); }
.exam-notes h4 { margin: 0; font-size: 14px; color: var(--ink-muted); }
.exam-notes p { margin: 6px 0 0; line-height: 1.65; overflow-wrap: anywhere; white-space: pre-wrap; }
.exam-pages > .ip-alert { margin-bottom: 10px; }
.annotation-actions { display: flex; align-items: center; gap: 8px; flex-wrap: wrap; margin-bottom: 10px; }
.annotation-actions:empty { display: none; }
.annotation-actions button { min-height: 38px; border: 1px solid var(--line); background: var(--paper-high); color: var(--ink-soft); font-size: 14px; padding: 0 14px; border-radius: var(--radius-full); cursor: pointer; }
.annotation-actions .edit-page { background: var(--color-brand); color: white; border-color: var(--color-brand); }
.mark-dot { position: absolute; right: 3px; top: 4px; width: 9px; height: 9px; background: #dc2626; border: 1px solid white; border-radius: 50%; pointer-events: none; }
.record-photos { margin: 0; }
.record-photos :deep(.detail-image-wrapper) { aspect-ratio: auto; height: clamp(230px, 47svh, 540px); max-height: none; background: var(--paper-deep); border-radius: var(--radius-lg); }
.record-photos :deep(.preview-photo) { padding: 12px; }
.record-photos :deep(.preview-photo img) { filter: drop-shadow(0 2px 4px rgb(32 43 38 / 14%)); }
.record-photos :deep(.gallery-controls) { margin-top: 10px; }
.record-photos :deep(.image-navigation) { gap: 6px; }
.record-photos :deep(.nav-btn) { width: 40px; height: 44px; }
.record-photos :deep(.nav-btn svg) { width: 20px; height: 20px; }
.record-photos :deep(.image-counter) { font-size: 13px; }
.record-photos :deep(.thumbnail-item) { width: 44px; height: 48px; }
.record-photos :deep(.thumbnail-item img) { object-position: top; }
.placeholder { height: 100%; display: grid; place-items: center; color: var(--ink-muted); font-size: 14px; }
@media (max-height: 700px) and (max-width: 767px) {
  .record-photos :deep(.detail-image-wrapper) { height: clamp(220px, 43svh, 300px); }
}
/* One row on a phone: tighter pills, so recording a score and marking stay side by side. */
@media (max-width: 480px) {
  .annotation-actions { gap: 6px; }
  .annotation-actions button { padding: 0 12px; font-size: 13px; }
}
@media (min-width: 768px) {
  /* Leaves room for the heading above and the page numbers below, so both are on the first screen. */
  .record-photos :deep(.detail-image-wrapper) { height: clamp(320px, min(66svh, 100svh - 463px), 800px); }
}
/* The portal's bottom bar is gone here. */
@media (min-width: 1024px) {
  .record-photos :deep(.detail-image-wrapper) { height: clamp(320px, min(66svh, 100svh - 418px), 800px); }
}
</style>
