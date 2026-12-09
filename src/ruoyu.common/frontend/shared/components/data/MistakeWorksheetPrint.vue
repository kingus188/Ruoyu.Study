<template>
  <button v-if="!visible" type="button" class="worksheet-open" @click="open">打印试卷（PDF）</button>
  <section v-if="visible" class="worksheet-builder" role="dialog" aria-labelledby="worksheet-builder-title">
    <div class="worksheet-builder-head">
      <div>
        <p class="worksheet-overline">PRINT WORKSHEET</p>
        <h2 id="worksheet-builder-title">重新排版打印</h2>
        <p class="worksheet-builder-help">已加载 {{ allRecords.length }} 道错题，选择要放入试卷的题目。</p>
      </div>
      <button type="button" class="worksheet-close" aria-label="关闭打印设置" @click="close">×</button>
    </div>

    <p v-if="loading" class="worksheet-status" role="status">正在读取全部错题…</p>
    <p v-else-if="error" class="worksheet-status worksheet-status-error" role="alert">
      {{ error }} <button type="button" @click="open">重试</button>
    </p>
    <template v-else>
      <div class="worksheet-actions">
        <label class="worksheet-check-all">
          <input type="checkbox" :checked="allSelected" @change="toggleAll" />
          <span>全选</span>
        </label>
        <span class="worksheet-selected-count">已选 {{ selectedRecords.length }} / {{ allRecords.length }}</span>
        <button type="button" class="worksheet-secondary" :disabled="selectedRecords.length === 0" @click="clearSelection">清空</button>
        <button type="button" class="worksheet-primary" :disabled="selectedRecords.length === 0 || printing" @click="printWorksheet">
          {{ printing ? '正在准备…' : '打印 / 保存 PDF' }}
        </button>
      </div>

      <div v-if="allRecords.length" class="worksheet-selection-list">
        <label v-for="(record, index) in allRecords" :key="record.id" class="worksheet-selection-item">
          <input v-model="selectedIds" type="checkbox" :value="record.id" />
          <span class="worksheet-selection-number">{{ index + 1 }}</span>
          <span class="worksheet-selection-text">{{ record.questionText || '图片题目' }}</span>
          <span v-if="record.subject || record.grade" class="worksheet-selection-meta">{{ [record.subject, record.grade].filter(Boolean).join(' · ') }}</span>
        </label>
      </div>
      <p v-else class="worksheet-status">当前筛选下没有可打印的错题。</p>
    </template>
  </section>

  <div ref="printRoot" class="worksheet-print-root" :class="{ 'is-printing': printing }" aria-hidden="true">
    <section
      v-for="(page, pageIndex) in printPages"
      :key="page.key"
      class="worksheet-print-page"
    >
      <header class="worksheet-print-header">
        <div class="worksheet-print-heading">
          <h1>{{ page.gradeLabel }}{{ page.subjectLabel }} · 错题重练</h1>
          <span>打印样张 {{ pageIndex + 1 }} / {{ printPages.length }}</span>
        </div>
      </header>

      <main>
        <article v-for="record in page.records" :key="record.id" class="worksheet-question">
          <div class="worksheet-question-head">
            <span class="worksheet-question-number">第{{ questionNumber(record.id) }}题</span>
          </div>
          <p class="worksheet-question-text">{{ cleanQuestionText(record.questionText) || '请根据题图作答。' }}</p>
          <div v-if="recordPrintImages(record).length" class="worksheet-question-images">
            <img
              v-for="(url, imageIndex) in recordPrintImages(record)"
              :key="`${record.id}:${imageIndex}`"
              :src="url"
              alt="题目图片"
              @error="hideBrokenImage"
            />
          </div>
        </article>
        <div class="worksheet-answer-space" aria-label="作答区"><span>作答区</span></div>
      </main>
    </section>
  </div>
</template>

<script setup lang="ts">
import { computed, nextTick, ref } from 'vue'

export interface MistakeWorksheetRecord {
  id: string
  questionText?: string
  subject?: string | number
  grade?: string | number
  imageUrl?: string
  imageUrls?: string[]
  fullscreenUrls?: string[]
}

const props = withDefaults(defineProps<{
  records: MistakeWorksheetRecord[]
  studentName?: string
  subjectName?: string
  loadAll?: () => Promise<MistakeWorksheetRecord[]>
}>(), {
  studentName: '',
  subjectName: '',
})

const visible = ref(false)
const loading = ref(false)
const printing = ref(false)
const error = ref('')
const allRecords = ref<MistakeWorksheetRecord[]>([])
const selectedIds = ref<string[]>([])
const printRoot = ref<HTMLElement | null>(null)

const selectedRecords = computed(() => allRecords.value.filter(record => selectedIds.value.includes(record.id)))
const allSelected = computed(() => allRecords.value.length > 0 && selectedRecords.value.length === allRecords.value.length)
const printDate = computed(() => new Intl.DateTimeFormat('zh-CN', {
  year: 'numeric', month: 'long', day: 'numeric',
}).format(new Date()))
const subjectLabels: Record<string, string> = {
  '1': '语文', '2': '数学', '3': '英语', '4': '物理', '5': '化学',
  '6': '生物', '7': '历史', '8': '地理', '9': '政治',
}
const gradeLabels: Record<string, string> = {
  '1': '一年级', '2': '二年级', '3': '三年级', '4': '四年级', '5': '五年级',
  '6': '六年级', '7': '七年级', '8': '八年级', '9': '九年级',
}
const gradeLabel = (grade: string | number | undefined) => gradeLabels[String(grade)] || (grade == null || grade === '' ? '全部年级' : `${grade}年级`)
const subjectLabel = (subject: string | number | undefined) => subjectLabels[String(subject)] || String(subject || '综合')
const cleanQuestionText = (text?: string) => String(text || '')
  .replace(/\[图[：:][^\]]*\]/g, '')
  .replace(/^\s*(?:第\s*)?\d+\s*[.．、:：)]\s*/, '')
  .replace(/^\s*\d{1,3}\s+(?=[A-Za-z\u4e00-\u9fff（(])/, '')
  .replace(/\n{3,}/g, '\n\n')
  .trim()


const printPages = computed(() => {
  const grouped = new Map<string, { gradeLabel: string; subjectLabel: string; records: MistakeWorksheetRecord[] }>()
  for (const record of selectedRecords.value) {
    const key = `${record.grade ?? ''}:${record.subject ?? ''}`
    const group = grouped.get(key) || { gradeLabel: gradeLabel(record.grade), subjectLabel: subjectLabel(record.subject), records: [] }
    group.records.push(record)
    grouped.set(key, group)
  }

  const pages: { key: string; gradeLabel: string; subjectLabel: string; records: MistakeWorksheetRecord[] }[] = []
  for (const group of grouped.values()) {
    let records: MistakeWorksheetRecord[] = []
    let units = 0
    let pageIndex = 0
    for (const record of group.records) {
      const cost = Math.max(1, Math.ceil(cleanQuestionText(record.questionText).length / 420)) + recordPrintImages(record).length * 2
      if (records.length && (units + cost > 6 || records.length >= 3)) {
        pages.push({ key: `${group.gradeLabel}:${group.subjectLabel}:${pageIndex++}`, gradeLabel: group.gradeLabel, subjectLabel: group.subjectLabel, records })
        records = []
        units = 0
      }
      records.push(record)
      units += cost
    }
    if (records.length) pages.push({ key: `${group.gradeLabel}:${group.subjectLabel}:${pageIndex}`, gradeLabel: group.gradeLabel, subjectLabel: group.subjectLabel, records })
  }
  return pages
})

const questionNumber = (id: string) => selectedRecords.value.findIndex(record => record.id === id) + 1

const uniqueRecords = (records: MistakeWorksheetRecord[]) => {
  const seen = new Set<string>()
  return records.filter(record => {
    if (!record.id || seen.has(record.id)) return false
    seen.add(record.id)
    return true
  })
}

const open = async () => {
  visible.value = true
  loading.value = true
  error.value = ''
  try {
    const records = props.loadAll ? await props.loadAll() : props.records
    allRecords.value = uniqueRecords(records)
    selectedIds.value = allRecords.value.map(record => record.id)
  } catch {
    allRecords.value = []
    selectedIds.value = []
    error.value = '错题读取失败，请稍后重试。'
  } finally {
    loading.value = false
  }
}

const close = () => {
  if (printing.value) return
  visible.value = false
}

const toggleAll = () => {
  selectedIds.value = allSelected.value ? [] : allRecords.value.map(record => record.id)
}

const clearSelection = () => {
  selectedIds.value = []
}

const recordPrintImages = (record: MistakeWorksheetRecord) => {
  const images = record.fullscreenUrls?.length ? record.fullscreenUrls : record.imageUrls?.length ? record.imageUrls : record.imageUrl ? [record.imageUrl] : []
  return images.filter(Boolean)
}

const hideBrokenImage = (event: Event) => {
  ;(event.target as HTMLImageElement).hidden = true
}

const waitForImages = async () => {
  await nextTick()
  const images = Array.from(printRoot.value?.querySelectorAll('img') ?? [])
  await Promise.all(images.map(image => image.complete
    ? Promise.resolve()
    : new Promise<void>(resolve => {
      const timeout = window.setTimeout(resolve, 5000)
      image.addEventListener('load', () => { window.clearTimeout(timeout); resolve() }, { once: true })
      image.addEventListener('error', () => { window.clearTimeout(timeout); resolve() }, { once: true })
    })))
}

const finishPrinting = () => {
  printing.value = false
  window.removeEventListener('afterprint', finishPrinting)
}

const printWorksheet = async () => {
  if (!selectedRecords.value.length || printing.value) return
  printing.value = true
  await waitForImages()
  if ('fonts' in document) await document.fonts.ready
  window.addEventListener('afterprint', finishPrinting, { once: true })
  window.print()
}

defineExpose({ open })
</script>

<style scoped>
.worksheet-open {
  align-self: flex-start;
  padding: 9px 14px;
  border: 1px solid var(--color-brand);
  border-radius: var(--radius-md);
  background: transparent;
  color: var(--color-brand);
  font-size: 13px;
  cursor: pointer;
}

.worksheet-open:hover {
  background: var(--color-surface-subtle);
}

.worksheet-builder {
  display: flex;
  flex-direction: column;
  gap: 14px;
  padding: 18px;
  border: 1px solid var(--color-border);
  border-radius: var(--radius-lg);
  background: var(--color-surface-elevated);
  box-shadow: var(--shadow-rest);
}

.worksheet-builder-head,
.worksheet-actions {
  display: flex;
  align-items: center;
  gap: 12px;
}

.worksheet-builder-head {
  justify-content: space-between;
  align-items: flex-start;
}

.worksheet-overline {
  margin: 0 0 4px;
  color: var(--color-text-muted);
  font-family: var(--font-mono);
  font-size: 10px;
  letter-spacing: .12em;
}

.worksheet-builder h2 {
  margin: 0;
  font-size: 17px;
}

.worksheet-builder-help,
.worksheet-status {
  margin: 4px 0 0;
  color: var(--color-text-tertiary);
  font-size: 13px;
}

.worksheet-close {
  width: 32px;
  height: 32px;
  border: 0;
  border-radius: 50%;
  background: var(--color-surface-subtle);
  color: var(--color-text-secondary);
  font-size: 22px;
  line-height: 1;
  cursor: pointer;
}

.worksheet-actions {
  flex-wrap: wrap;
  padding-top: 4px;
}

.worksheet-check-all,
.worksheet-selection-item {
  display: flex;
  align-items: center;
  gap: 8px;
  cursor: pointer;
}

.worksheet-selected-count {
  margin-right: auto;
  color: var(--color-text-tertiary);
  font-size: 12px;
}

.worksheet-primary,
.worksheet-secondary {
  padding: 8px 13px;
  border-radius: var(--radius-md);
  font-size: 13px;
  cursor: pointer;
}

.worksheet-primary {
  border: 1px solid var(--color-brand);
  background: var(--color-brand);
  color: var(--color-surface-elevated);
}

.worksheet-secondary {
  border: 1px solid var(--color-border);
  background: transparent;
  color: var(--color-text-secondary);
}

.worksheet-primary:disabled,
.worksheet-secondary:disabled {
  cursor: not-allowed;
  opacity: .45;
}

.worksheet-selection-list {
  display: grid;
  gap: 2px;
  max-height: 280px;
  overflow: auto;
  padding: 8px 0;
  border-top: 1px solid var(--color-border);
  border-bottom: 1px solid var(--color-border);
}

.worksheet-selection-item {
  min-width: 0;
  padding: 8px 4px;
  border-radius: var(--radius-sm);
}

.worksheet-selection-item:hover {
  background: var(--color-surface-subtle);
}

.worksheet-selection-number {
  width: 24px;
  color: var(--color-text-muted);
  font-family: var(--font-mono);
  font-size: 12px;
  text-align: right;
}

.worksheet-selection-text {
  min-width: 0;
  overflow: hidden;
  color: var(--color-text-secondary);
  text-overflow: ellipsis;
  white-space: nowrap;
}

.worksheet-selection-meta {
  margin-left: auto;
  color: var(--color-text-muted);
  font-size: 11px;
  white-space: nowrap;
}

.worksheet-status-error {
  color: var(--color-accent-orange);
}

.worksheet-status-error button {
  margin-left: 6px;
  border: 0;
  background: none;
  color: inherit;
  text-decoration: underline;
  cursor: pointer;
}

.worksheet-print-root {
  display: none;
}

.worksheet-print-root.is-printing {
  display: block;
  position: fixed;
  top: 0;
  left: -10000px;
  width: 182mm;
  color: #111;
  background: #fff;
}

.worksheet-print-page {
  break-after: page;
}

.worksheet-print-page:last-child {
  break-after: auto;
}

.worksheet-print-header {
  padding-bottom: 4mm;
  border-bottom: 1px solid #222;
}

.worksheet-print-heading {
  display: flex;
  align-items: baseline;
  justify-content: space-between;
  gap: 10mm;
}

.worksheet-print-heading h1 {
  margin: 0;
  font-size: 15pt;
  font-weight: 600;
  text-align: left;
}

.worksheet-print-heading span {
  flex: none;
  font-size: 9pt;
  white-space: nowrap;
}

.worksheet-question {
  padding: 5mm 0 0;
  break-inside: avoid;
}

.worksheet-question-head {
  display: block;
}

.worksheet-question-number {
  font-size: 11pt;
  font-weight: 700;
}

.worksheet-question-text {
  margin: 2mm 0;
  white-space: pre-wrap;
  font-size: 10.5pt;
  line-height: 1.6;
}

.worksheet-question-images {
  display: grid;
  gap: 2mm;
  margin: 2mm 0;
}

.worksheet-question-images img {
  display: block;
  max-width: 100%;
  max-height: 70mm;
  object-fit: contain;
}

.worksheet-answer-space {
  min-height: 48mm;
  margin-top: 8mm;
  padding-top: 3mm;
  border-top: 1px solid #222;
  color: #444;
  font-size: 9pt;
  text-align: left;
}
@media print {
  :global(body > *) {
    visibility: hidden !important;
  }

  :global(body) {
    margin: 0;
    background: #fff;
  }

  .worksheet-print-root,
  .worksheet-print-root.is-printing {
    visibility: visible !important;
    position: absolute;
    inset: 0;
    display: block;
    width: auto;
    padding: 0;
    color: #111;
    background: #fff;
  }

  .worksheet-builder {
    display: none !important;
  }
}

@page {
  size: A4;
  margin: 14mm;
}

@media (max-width: 560px) {
  .worksheet-selected-count {
    width: 100%;
    margin-right: 0;
  }

  .worksheet-selection-meta {
    display: none;
  }
}
</style>
