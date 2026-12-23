<template>
  <button v-if="!visible" type="button" class="worksheet-open" @click="open">
    <svg width="15" height="15" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.8" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true"><path d="M7 9V3h10v6"/><rect x="3" y="9" width="18" height="8" rx="2"/><path d="M7 14h10v7H7z"/></svg>
    打印试卷<span class="worksheet-open-tag">PDF</span>
  </button>
  <section v-if="visible" class="worksheet-builder" role="dialog" aria-labelledby="worksheet-builder-title">
    <div class="worksheet-builder-head">
      <div>
        <p class="worksheet-overline">PRINT WORKSHEET</p>
        <h2 id="worksheet-builder-title">重新排版打印</h2>
        <p class="worksheet-builder-help">已加载 {{ allRecords.length }} 道错题，选择要放入试卷的题目。</p>
      </div>
      <button type="button" class="worksheet-close" aria-label="关闭打印设置" @click="close">×</button>
    </div>

    <p v-if="loading" class="worksheet-status ip-loading" role="status">正在读取全部错题…</p>
    <p v-if="error" class="worksheet-status worksheet-status-error" role="alert">
      {{ error }} <button v-if="loadFailed" type="button" @click="open">重试</button>
    </p>
    <template v-if="!loading">
      <div class="worksheet-actions">
        <label class="worksheet-check-all">
          <input type="checkbox" :checked="allSelected" :disabled="printing" @change="toggleAll" />
          <span>全选</span>
        </label>
        <span class="worksheet-selected-count">已选 {{ selectedRecords.length }} / {{ allRecords.length }}</span>
        <button type="button" class="worksheet-secondary" :disabled="selectedRecords.length === 0 || printing" @click="clearSelection">清空</button>
        <button type="button" class="worksheet-primary" :disabled="selectedRecords.length === 0 || printing" @click="printWorksheet">
          {{ printing ? preparationLabel : '打印 / 保存 PDF' }}
        </button>
        <button v-if="printing" type="button" class="worksheet-secondary" @click="finishPrinting">取消准备</button>
      </div>
      <p class="worksheet-builder-help">题干和选项会重新排版，只保留必要插图。请在预览中核对题干、图形和标注。</p>

      <div v-if="allRecords.length" class="worksheet-selection-list">
        <label v-for="(record, index) in allRecords" :key="record.id" class="worksheet-selection-item">
          <input v-model="selectedIds" type="checkbox" :value="record.id" :disabled="printing" />
          <span class="worksheet-selection-number">{{ index + 1 }}</span>
          <span class="worksheet-selection-text">{{ record.questionText || '图片题目' }}</span>
          <span v-if="record.subject || record.grade" class="worksheet-selection-meta">{{ [record.subject, record.grade].filter(Boolean).join(' · ') }}</span>
        </label>
      </div>
      <p v-else class="worksheet-status">当前筛选下没有可打印的错题。</p>
    </template>
  </section>

  <Teleport to="body">
  <div v-if="printContent" ref="printRoot" class="worksheet-print-root">
    <section
      v-for="page in printPages"
      :key="page.key"
      class="worksheet-print-page"
    >
      <header class="worksheet-print-header">
        <div class="worksheet-print-heading">
          <h1>{{ page.gradeLabel }}{{ page.subjectLabel }} · 错题重练</h1>
        </div>
      </header>

      <main>
        <article v-for="record in page.records" :key="record.id" class="worksheet-question">
          <div class="worksheet-question-head">
            <span class="worksheet-question-number">第{{ questionNumber(record.id) }}题</span>
          </div>
          <p class="worksheet-question-text">{{ printContent.get(record.id)?.text }}</p>
          <div v-for="(row, index) in printContent.get(record.id)?.figureRows" :key="index" class="worksheet-figure-row">
            <img
              v-for="figure in row"
              :key="figure.url"
              class="worksheet-question-figure"
              :src="figure.url"
              :style="{ width: figure.widthMm + 'mm', height: figure.heightMm + 'mm' }"
              :data-question="questionNumber(record.id)"
              alt="题目插图"
            />
          </div>
        </article>
        <div class="worksheet-answer-space" aria-label="作答区"><span>作答区</span></div>
      </main>
    </section>
  </div>
  </Teleport>
</template>

<script setup lang="ts">
import { computed, nextTick, onBeforeUnmount, ref, shallowRef, watch } from 'vue'

export interface MistakeWorksheetRecord {
  id: string
  questionText?: string
  subject?: string | number
  grade?: string | number
  gradeName?: string
  subjectName?: string
  imageUrl?: string
  imageUrls?: string[]
  fullscreenUrls?: string[]
}

const props = withDefaults(defineProps<{
  records: MistakeWorksheetRecord[]
  studentName?: string
  subjectName?: string
  loadAll?: () => Promise<MistakeWorksheetRecord[]>
  fetcher: (url: string, init?: RequestInit) => Promise<Response>
  studentId: string
}>(), {
  studentName: '',
  subjectName: '',
})

const visible = ref(false)
const loading = ref(false)
const printing = ref(false)
const preparationLabel = ref('正在准备…')
const error = ref('')
const loadFailed = ref(false)
const allRecords = ref<MistakeWorksheetRecord[]>([])
const selectedIds = ref<string[]>([])
const printRoot = ref<HTMLElement | null>(null)
interface PrintFigure { url: string; widthMm: number; heightMm: number }
interface PrintQuestion { text: string; figureRows: PrintFigure[][] }
const printContent = shallowRef<Map<string, PrintQuestion> | null>(null)
const objectUrls = new Set<string>()
let printRequest: AbortController | undefined
let disposed = false
let loadGeneration = 0
const figureBytesLimit = 16 * 1024 * 1024
const figurePageWidthMm = 182
const figurePageHeightMm = 230
const figureGapMm = 8

const selectedRecords = computed(() => allRecords.value.filter(record => selectedIds.value.includes(record.id)))
const allSelected = computed(() => allRecords.value.length > 0 && selectedRecords.value.length === allRecords.value.length)
const subjectLabels: Record<string, string> = {
  '1': '语文', '2': '数学', '3': '英语', '4': '物理', '5': '化学',
  '6': '生物', '7': '历史', '8': '地理', '9': '政治',
}
const gradeLabels: Record<string, string> = {
  '1': '一年级', '2': '二年级', '3': '三年级', '4': '四年级', '5': '五年级',
  '6': '六年级', '7': '七年级', '8': '八年级', '9': '九年级',
}
const gradeLabel = (grade: string | number | undefined) => gradeLabels[String(grade)] || (grade == null || grade === '' ? '全部年级' : String(grade))
const subjectLabel = (subject: string | number | undefined) => subjectLabels[String(subject)] || String(subject || '综合')
const figurePlaceholder = /\[[图表](?:[：:][^\]\r\n]*)?\]|【[图表](?:[：:][^】\r\n]*)?】/
const figureReference = /(?:如|见|下|上|左|右|附|各选项的)[图表](?:[\s\dA-D一二三四（(所示，。、：:；;]|$)|[图表]\s*[1-9一二三四甲乙丙丁]|图中|(?<!列)表中/i
const cleanQuestionText = (text: string) => text
  .replace(new RegExp(figurePlaceholder, 'g'), '')
  .replace(/^\s*(?:第\s*[0-9０-９]+\s*题[：:]?|[0-9０-９]+\s*(?:[、)）]|[.．](?![0-9０-９])))\s*/, '')
  .replace(/\n{3,}/g, '\n\n')
  .trim()

const printPages = computed(() => {
  const grouped = new Map<string, { gradeLabel: string; subjectLabel: string; records: MistakeWorksheetRecord[] }>()
  for (const record of selectedRecords.value) {
    const grade = record.gradeName || record.grade
    const subject = record.subjectName || record.subject
    const key = `${grade ?? ''}:${subject ?? ''}`
    const group = grouped.get(key) || { gradeLabel: gradeLabel(grade), subjectLabel: subjectLabel(subject), records: [] }
    group.records.push(record)
    grouped.set(key, group)
  }

  return [...grouped].map(([key, group]) => ({ key, ...group }))
})

const questionNumbers = computed(() => {
  const numbers = new Map<string, number>()
  for (const page of printPages.value) {
    for (const record of page.records) numbers.set(record.id, numbers.size + 1)
  }
  return numbers
})
const questionNumber = (id: string) => questionNumbers.value.get(id)

const uniqueRecords = (records: MistakeWorksheetRecord[]) => {
  const seen = new Set<string>()
  return records.filter(record => {
    if (!record.id || seen.has(record.id)) return false
    seen.add(record.id)
    return true
  })
}

const open = async () => {
  const generation = ++loadGeneration
  visible.value = true
  loading.value = true
  error.value = ''
  loadFailed.value = false
  try {
    const records = props.loadAll ? await props.loadAll() : props.records
    if (disposed || generation !== loadGeneration) return
    allRecords.value = uniqueRecords(records)
    selectedIds.value = allRecords.value.map(record => record.id)
  } catch {
    if (disposed || generation !== loadGeneration) return
    allRecords.value = []
    selectedIds.value = []
    loadFailed.value = true
    error.value = '错题读取失败，请稍后重试。'
  } finally {
    if (generation === loadGeneration) loading.value = false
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

const imageCount = (record: MistakeWorksheetRecord) =>
  record.fullscreenUrls?.length || record.imageUrls?.length || (record.imageUrl ? 1 : 0)

const contentError = (number: number | undefined) => new Error(`第 ${number} 题缺少完整题干，请核对错题或取消勾选该题。`)
const figureError = (number: string | number | undefined) => new Error(`第 ${number} 题的插图准备失败，请重试或取消勾选该题。`)

const inspectFigure = async (blob: Blob) => {
  const bitmap = await createImageBitmap(blob)
  const canvas = document.createElement('canvas')
  try {
    const scale = Math.min(1, 1024 / Math.max(bitmap.width, bitmap.height))
    canvas.width = Math.max(1, Math.round(bitmap.width * scale))
    canvas.height = Math.max(1, Math.round(bitmap.height * scale))
    const ctx = canvas.getContext('2d')
    if (!ctx) throw new Error('Worksheet figure inspection unavailable.')
    ctx.fillStyle = '#fff'
    ctx.fillRect(0, 0, canvas.width, canvas.height)
    ctx.drawImage(bitmap, 0, 0, canvas.width, canvas.height)
    const pixels = ctx.getImageData(0, 0, canvas.width, canvas.height).data
    for (let i = 0; i < pixels.length; i += 4) {
      if (pixels[i]! < 250 || pixels[i + 1]! < 250 || pixels[i + 2]! < 250) {
        // Keep each crop at CSS-pixel scale unless it exceeds one printable page.
        const mmPerPixel = Math.min(25.4 / 96, figurePageWidthMm / bitmap.width, figurePageHeightMm / bitmap.height)
        return {
          widthMm: Math.min(figurePageWidthMm, bitmap.width * mmPerPixel),
          heightMm: Math.min(figurePageHeightMm, bitmap.height * mmPerPixel),
        }
      }
    }
    throw new Error('Worksheet figure is blank.')
  } finally {
    bitmap.close()
    canvas.width = canvas.height = 0
  }
}

const decodeFigures = async (response: Response, signal: AbortSignal): Promise<PrintFigure[]> => {
  if (response.status !== 200 || response.headers.get('Content-Type')?.split(';')[0]?.trim().toLowerCase() !== 'application/json') {
    throw new Error('Worksheet figure response requires JSON.')
  }
  const payload: unknown = await response.json()
  signal.throwIfAborted()
  if (!payload || typeof payload !== 'object' || !('figures' in payload) ||
      !Array.isArray(payload.figures) || payload.figures.length < 1 || payload.figures.length > 8) {
    throw new Error('Worksheet figure response requires 1–8 PNGs.')
  }
  const encodedFigures: unknown[] = payload.figures
  let totalBytes = 0
  for (const encoded of encodedFigures) {
    if (typeof encoded !== 'string' || !encoded.length || encoded.length % 4 !== 0 || /[^A-Za-z0-9+/=]/.test(encoded)) {
      throw new Error('Worksheet figure is not base64.')
    }
    totalBytes += encoded.length / 4 * 3 - (encoded.endsWith('==') ? 2 : encoded.endsWith('=') ? 1 : 0)
    if (totalBytes > figureBytesLimit) throw new Error('Worksheet figures exceed the size limit.')
  }
  const figures: PrintFigure[] = []
  for (const encoded of encodedFigures) {
    signal.throwIfAborted()
    const binary = atob(encoded as string)
    const bytes = new Uint8Array(binary.length)
    for (let index = 0; index < binary.length; index++) bytes[index] = binary.charCodeAt(index)
    if (bytes.length < 8 || bytes[0] !== 137 || bytes[1] !== 80 || bytes[2] !== 78 || bytes[3] !== 71 ||
        bytes[4] !== 13 || bytes[5] !== 10 || bytes[6] !== 26 || bytes[7] !== 10) {
      throw new Error('Worksheet figure is not a PNG.')
    }
    const blob = new Blob([bytes], { type: 'image/png' })
    const dimensions = await inspectFigure(blob)
    signal.throwIfAborted()
    const url = URL.createObjectURL(blob)
    objectUrls.add(url)
    figures.push({ url, ...dimensions })
  }
  return figures
}

const layoutFigures = (figures: PrintFigure[]) => {
  const rows: PrintFigure[][] = []
  for (const figure of figures) {
    const row = rows[rows.length - 1]
    if (row?.length === 1 && row[0]!.widthMm + figureGapMm + figure.widthMm <= figurePageWidthMm) row.push(figure)
    else rows.push([figure])
  }
  return rows
}

const runPreparation = async <T,>(items: readonly T[], process: (item: T) => Promise<void>, signal: AbortSignal) => {
  let next = 0
  await Promise.all(Array.from({ length: Math.min(2, items.length) }, async () => {
    while (next < items.length) {
      signal.throwIfAborted()
      await process(items[next++]!)
    }
  }))
}

const prepareWorksheet = async (signal: AbortSignal) => {
  const questions = new Map<string, PrintQuestion>()
  const cropFigures = new Map<string, PrintFigure[][]>()
  const queue: { id: string; index: number; figures: PrintFigure[][] }[] = []
  const requiredFigures = new Set<string>()
  const params = new URLSearchParams({ studentId: props.studentId })
  const options = { signal, cache: 'no-store', redirect: 'error' } as const
  const records = printPages.value.flatMap(page => page.records)
  preparationLabel.value = '正在准备题干…'
  await runPreparation(records, async record => {
    const number = questionNumber(record.id)
    let text = record.questionText
    if (!text?.trim() && props.studentId) {
      try {
        const response = await props.fetcher('/api/mistake/' + encodeURIComponent(record.id) + '?' + params, options)
        if (!response.ok) throw contentError(number)
        const detail = await response.json()
        if (detail?.success === true && typeof detail.data?.questionText === 'string') text = detail.data.questionText
      } catch { throw contentError(number) }
    }
    signal.throwIfAborted()
    const statement = cleanQuestionText(text ?? '')
    if (!statement || /\[\s*(?:illegible|unreadable)\s*\]/i.test(statement)) throw contentError(number)
    if (text && (figurePlaceholder.test(text) || figureReference.test(text))) requiredFigures.add(record.id)
    questions.set(record.id, { text: statement, figureRows: [] })
  }, signal)

  for (const record of records) {
    const count = imageCount(record)
    if (!count && requiredFigures.has(record.id)) throw figureError(questionNumber(record.id))
    const figures: PrintFigure[][] = []
    cropFigures.set(record.id, figures)
    for (let index = 0; index < count; index++) queue.push({ id: record.id, index, figures })
  }

  params.set('size', 'medium')
  let completed = 0
  if (queue.length) preparationLabel.value = '正在提取插图 0 / ' + queue.length
  await runPreparation(queue, async ({ id, index, figures }) => {
    const number = questionNumber(id)
    try {
      if (!props.studentId) throw figureError(number)
      const endpoint = '/api/mistake/' + encodeURIComponent(id) + '/images/' + index + '/print-figures?' + params
      const response = await props.fetcher(endpoint, {
        ...options, method: 'POST', headers: { 'Content-Type': 'application/json' }, body: '{}',
      })
      figures[index] = response.status === 204 ? [] : await decodeFigures(response, signal)
      signal.throwIfAborted()
      preparationLabel.value = '正在提取插图 ' + (++completed) + ' / ' + queue.length
    } catch { throw figureError(number) }
  }, signal)

  signal.throwIfAborted()
  for (const [id, question] of questions) {
    question.figureRows = layoutFigures(cropFigures.get(id)!.flat())
    if (requiredFigures.has(id) && !question.figureRows.length) throw figureError(questionNumber(id))
  }
  printContent.value = questions
  await nextTick()
  signal.throwIfAborted()
  if (!printRoot.value) throw new Error('打印内容未能就绪，请重试。')
  const images = Array.from(printRoot.value.querySelectorAll('img'))
  await Promise.all(images.map(image => image.decode().catch(() => { throw figureError(image.dataset.question) })))
  if ('fonts' in document) await document.fonts.ready
  signal.throwIfAborted()
  preparationLabel.value = '正在准备打印…'
}

const finishPrinting = () => {
  printing.value = false
  window.removeEventListener('afterprint', finishPrinting)
  printRequest?.abort()
  printRequest = undefined
  for (const url of objectUrls) URL.revokeObjectURL(url)
  objectUrls.clear()
  printContent.value = null
}

const printWorksheet = async () => {
  if (!selectedRecords.value.length || printing.value) return
  error.value = ''
  printing.value = true
  const own = printRequest = new AbortController()
  const { signal } = own
  let timeout: number | undefined
  const totalImages = selectedRecords.value.reduce((sum, record) => sum + imageCount(record), 0)
  try {
    await Promise.race([
      prepareWorksheet(signal),
      new Promise<never>((_, reject) => {
        timeout = window.setTimeout(() => reject(new Error('试卷准备超时，请重试。')),
          60000 + Math.ceil(totalImages / 2) * 180000)
      }),
    ])
    signal.throwIfAborted()
    window.addEventListener('afterprint', finishPrinting, { once: true })
    window.print()
  } catch (cause) {
    if (printRequest === own) {
      if (!disposed && !signal.aborted) error.value = cause instanceof Error ? cause.message : '打印准备失败，请重试。'
      finishPrinting()
    }
  } finally {
    window.clearTimeout(timeout)
  }
}

watch([() => props.studentId, () => props.subjectName, () => props.fetcher], () => {
  ++loadGeneration
  finishPrinting()
  visible.value = loading.value = loadFailed.value = false
  allRecords.value = []
  selectedIds.value = []
  error.value = ''
}, { flush: 'sync' })

onBeforeUnmount(() => { disposed = true; finishPrinting() })
defineExpose({ open })
</script>

<style scoped>
/* A compact tool button: the host list may place it at the end of its count row. */
.worksheet-open {
  align-self: flex-start;
  display: inline-flex;
  align-items: center;
  gap: 6px;
  flex: none;
  min-height: 34px;
  padding: 0 12px 0 11px;
  border: 1px solid var(--color-border);
  border-radius: var(--radius-full);
  background: var(--color-surface-elevated);
  color: var(--color-brand);
  font-size: 13px;
  font-weight: 600;
  cursor: pointer;
  transition: border-color .2s var(--ease-out-quart), background-color .2s var(--ease-out-quart);
}

.worksheet-open:hover {
  border-color: color-mix(in srgb, var(--color-brand) 45%, var(--color-border));
  background: color-mix(in srgb, var(--role-accent-soft, var(--color-surface-subtle)) 60%, var(--color-surface-elevated));
}

.worksheet-open:focus-visible {
  outline: 2px solid var(--color-brand);
  outline-offset: 2px;
}

.worksheet-open-tag {
  padding: 1px 5px;
  border-radius: 4px;
  background: var(--color-surface-subtle);
  color: var(--color-text-tertiary);
  font-family: var(--font-mono);
  font-size: 10px;
  font-weight: 500;
  letter-spacing: .06em;
}

.worksheet-builder {
  flex: 1 0 100%;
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
  gap: 10px;
  cursor: pointer;
}

.worksheet-builder input[type="checkbox"] {
  flex: none;
  width: 17px;
  height: 17px;
  margin: 0;
  accent-color: var(--color-brand);
  cursor: pointer;
}

.worksheet-selected-count {
  margin-right: auto;
  color: var(--color-text-tertiary);
  font-size: 12px;
}

.worksheet-primary,
.worksheet-secondary {
  min-height: 36px;
  padding: 0 16px;
  border-radius: var(--radius-full);
  font-size: 13px;
  font-weight: 500;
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
  flex: none;
  width: 22px;
  color: var(--color-text-muted);
  font-variant-numeric: tabular-nums;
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
  display: block;
  position: fixed;
  top: 0;
  left: -10000px;
  width: 182mm;
  color: #111;
  background: #fff;
  color-scheme: light;
  font: 10.5pt/1.6 'Noto Serif SC', 'Songti SC', SimSun, serif;
}

.worksheet-print-page + .worksheet-print-page {
  break-before: page;
}

.worksheet-print-header {
  padding-bottom: 4mm;
  border-bottom: 1px solid #222;
  break-after: avoid;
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
  overflow-wrap: anywhere;
  orphans: 2;
  widows: 2;
}

.worksheet-figure-row {
  display: flex;
  align-items: flex-start;
  gap: 8mm;
  margin: 3mm 0;
  break-inside: avoid;
}

.worksheet-question-figure {
  display: block;
  flex: none;
  object-fit: contain;
  break-inside: avoid;
}

.worksheet-answer-space {
  min-height: 48mm;
  margin-top: 8mm;
  padding-top: 3mm;
  border-top: 1px solid #222;
  color: #444;
  font-size: 9pt;
  text-align: left;
  break-inside: avoid;
}
@media print {
  :global(body:has(> .worksheet-print-root) > :not(.worksheet-print-root)) {
    display: none !important;
  }

  :global(html:has(.worksheet-print-root)),
  :global(body:has(> .worksheet-print-root)) {
    display: block !important;
    position: static !important;
    width: auto !important;
    height: auto !important;
    min-height: 0 !important;
    overflow: visible !important;
    margin: 0;
    padding: 0;
    background: #fff !important;
    background-image: none !important;
    color-scheme: light;
  }

  .worksheet-print-root {
    position: static;
    display: block;
    page: mistake-worksheet;
    width: auto;
    padding: 0;
    color: #111;
    background: #fff;
    print-color-adjust: exact;
    -webkit-print-color-adjust: exact;
  }

  .worksheet-print-root * {
    color: #111;
    background-color: #fff;
    background-image: none;
    box-shadow: none;
    text-shadow: none;
  }
}

@page mistake-worksheet {
  size: A4;
  margin: 14mm;
  background: #fff;
  @bottom-right {
    content: counter(page) ' / ' counter(pages);
    color: #444;
    font: 9pt sans-serif;
  }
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
