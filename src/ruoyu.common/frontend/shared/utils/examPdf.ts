import type { EmendaFetcher } from '../types/emenda'
import { readExamAnnotation } from './examAnnotation'
import { drawAnnotationMark, parseAnnotationDocument } from './homeworkAnnotation'
import { scoreText, sectionText, type Exam } from './examArchive'

// Each page contains one opaque JPEG. Keep compressed blobs, never a stack of decoded canvases.
class PhotoPdf {
  private parts: BlobPart[] = []
  private offsets: number[] = [0]
  private length = 0
  private pages: number[] = []

  constructor() {
    this.write('%PDF-1.4\n%âãÏÓ\n')
  }

  private write(data: string | Blob) {
    const part = typeof data === 'string' ? new TextEncoder().encode(data) : data
    this.parts.push(part)
    this.length += part instanceof Blob ? part.size : part.byteLength
  }

  private object(id: number, dictionary: string, stream?: Blob) {
    this.offsets[id] = this.length
    this.write(`${id} 0 obj\n<< ${dictionary}`)
    if (stream) {
      this.write(` /Length ${stream.size} >>\nstream\n`)
      this.write(stream)
      this.write('\nendstream')
    } else this.write(' >>')
    this.write('\nendobj\n')
  }

  add(photo: Blob, width: number, height: number) {
    const page = 3 + this.pages.length * 3
    this.pages.push(page)
    const [w, h] = width > height ? [842, 595] : [595, 842]
    this.object(page, `/Type /Page /Parent 2 0 R /MediaBox [0 0 ${w} ${h}] /Resources << /XObject << /Photo ${page + 1} 0 R >> >> /Contents ${page + 2} 0 R`)
    this.object(page + 1, `/Type /XObject /Subtype /Image /Width ${width} /Height ${height} /ColorSpace /DeviceRGB /BitsPerComponent 8 /Filter /DCTDecode`, photo)
    this.object(page + 2, '', new Blob([`q ${w} 0 0 ${h} 0 0 cm /Photo Do Q`]))
  }

  finish() {
    this.object(1, '/Type /Catalog /Pages 2 0 R')
    this.object(2, `/Type /Pages /Count ${this.pages.length} /Kids [${this.pages.map(id => id + ' 0 R').join(' ')}]`)
    const start = this.length
    this.write(`xref\n0 ${this.offsets.length}\n0000000000 65535 f \n`)
    for (const offset of this.offsets.slice(1)) this.write(String(offset).padStart(10, '0') + ' 00000 n \n')
    this.write(`trailer\n<< /Size ${this.offsets.length} /Root 1 0 R >>\nstartxref\n${start}\n%%EOF\n`)
    return new Blob(this.parts, { type: 'application/pdf' })
  }
}

// A4 at 216 dpi. Reserve the header outside the paper and keep the original aspect ratio.
async function renderPage(exam: Exam, page: number, photo: Blob, documentJson: string) {
  const image = new Image()
  const canvas = document.createElement('canvas')
  image.src = URL.createObjectURL(photo)
  try {
    await image.decode()
    const wide = image.naturalWidth > image.naturalHeight
    canvas.width = wide ? 2526 : 1785
    canvas.height = wide ? 1785 : 2526
    const ctx = canvas.getContext('2d')
    if (!ctx) throw new Error('Canvas unavailable')
    ctx.fillStyle = '#fff'
    ctx.fillRect(0, 0, canvas.width, canvas.height)
    const margin = 54
    const top = 132
    const inner = canvas.width - 2 * margin
    const available = canvas.height - top - margin
    const scale = Math.min(inner / image.naturalWidth, available / image.naturalHeight)
    const w = image.naturalWidth * scale
    const h = image.naturalHeight * scale
    const x = (canvas.width - w) / 2
    const y = top + (available - h) / 2
    ctx.fillStyle = '#182b35'
    ctx.font = '600 36px sans-serif'
    ctx.fillText(exam.title || '未命名试卷', margin, 64, inner - 260)
    ctx.font = '29px sans-serif'
    ctx.textAlign = 'right'
    ctx.fillText(`第 ${page} / ${exam.pageCount} 页`, canvas.width - margin, 64)
    ctx.textAlign = 'left'
    ctx.fillStyle = '#455867'
    ctx.fillText([exam.examDate, sectionText(exam), '总分 ' + scoreText(exam)].filter(Boolean).join('    '), margin, 108, inner)
    ctx.drawImage(image, x, y, w, h)
    for (const mark of parseAnnotationDocument(documentJson).marks) {
      drawAnnotationMark(ctx, mark, w, h, { offsetX: x, offsetY: y, minimumFontSize: 0, minimumLineWidth: 2, textHalo: true })
    }
    const jpeg = await new Promise<Blob | null>(resolve => canvas.toBlob(resolve, 'image/jpeg', .94))
    if (jpeg?.type !== 'image/jpeg') throw new Error('Could not encode page')
    return { jpeg, width: canvas.width, height: canvas.height }
  } finally {
    URL.revokeObjectURL(image.src)
    canvas.width = canvas.height = 0
  }
}

export async function exportExamPdf(exam: Exam, base: string, fetcher: EmendaFetcher, signal: AbortSignal, progress: (page: number) => void) {
  const pdf = new PhotoPdf()
  for (let i = 1; i <= exam.pageCount; i++) {
    signal.throwIfAborted()
    progress(i)
    const path = base + '/pages/' + i
    const response = await fetcher(path, { signal })
    if (!response.ok) throw new Error('Page unavailable')
    const photo = await response.blob()
    const annotation = await readExamAnnotation(fetcher, path, signal)
    signal.throwIfAborted()
    const { jpeg, width, height } = await renderPage(exam, i, photo, annotation.documentJson)
    pdf.add(jpeg, width, height)
  }
  signal.throwIfAborted()
  const link = document.createElement('a')
  link.download = (exam.title || '未命名试卷').replace(/[\\/:*?"<>|]/g, '_') + '-带批注.pdf'
  link.href = URL.createObjectURL(pdf.finish())
  link.click()
  setTimeout(() => URL.revokeObjectURL(link.href), 60_000)
}
