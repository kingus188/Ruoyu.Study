export type AnnotationPoint = { x: number; y: number }

export interface AnnotationMark {
  id: string
  batchId: string
  type: 'pen' | 'check' | 'text'
  color: string
  width: number
  points?: AnnotationPoint[]
  x?: number
  y?: number
  size?: number
  text?: string
  fontSize?: number
  createdAt?: string
}

export interface AnnotationDocument {
  version: 1
  marks: AnnotationMark[]
}

export interface AnnotationRenderOptions {
  offsetX?: number
  offsetY?: number
  minimumLineWidth?: number
  textHalo?: boolean
}


/** Version 4 UUID layout used by the annotation ID fallback. */
const UUID_BYTE_LENGTH = 16
const VERSION_BYTE_INDEX = 6
const VARIANT_BYTE_INDEX = 8
const VERSION_NIBBLE_MASK = 0x0f
const VERSION_4_NIBBLE = 0x40
const VARIANT_MASK = 0x3f
const VARIANT_10 = 0x80

/**
 * UUIDs for annotation marks. `crypto.randomUUID` is only available in secure
 * contexts (HTTPS/localhost); test and LAN deployments are commonly served over
 * plain HTTP, so keep a getRandomValues fallback and a last-resort ID.
 */
export const newAnnotationId = (): string => {
  const source = globalThis.crypto
  if (source && typeof source.randomUUID === 'function') return source.randomUUID()
  if (source && typeof source.getRandomValues === 'function') {
    const bytes = new Uint8Array(UUID_BYTE_LENGTH)
    source.getRandomValues(bytes)
    bytes[VERSION_BYTE_INDEX] = (bytes[VERSION_BYTE_INDEX] & VERSION_NIBBLE_MASK) | VERSION_4_NIBBLE
    bytes[VARIANT_BYTE_INDEX] = (bytes[VARIANT_BYTE_INDEX] & VARIANT_MASK) | VARIANT_10
    const hex = Array.from(bytes, byte => byte.toString(16).padStart(2, '0')).join('')
    return `${hex.slice(0, 8)}-${hex.slice(8, 12)}-${hex.slice(12, 16)}-${hex.slice(16, 20)}-${hex.slice(20)}`
  }
  return `annotation-${Date.now()}-${Math.random().toString(16).slice(2)}`
}

export const parseAnnotationDocument = (documentJson?: string | null): AnnotationDocument => {
  if (!documentJson) return { version: 1, marks: [] }
  try {
    const value = JSON.parse(documentJson) as Partial<AnnotationDocument>
    return { version: 1, marks: Array.isArray(value.marks) ? value.marks : [] }
  } catch {
    return { version: 1, marks: [] }
  }
}

/** Undoing the last mark leaves an empty record behind, which is not an annotated picture. */
export const hasAnnotationMarks = (documentJson?: string | null) => parseAnnotationDocument(documentJson).marks.length > 0
const canonical = (value: unknown): unknown => Array.isArray(value) ? value.map(canonical)
  : value && typeof value === 'object' ? Object.entries(value).sort(([a], [b]) => a < b ? -1 : 1).map(([key, item]) => [key, canonical(item)])
  : value
/** The same marks, however the stored JSON is spaced and ordered. */
export const sameAnnotationDocument = (a?: string | null, b?: string | null) =>
  JSON.stringify(canonical(parseAnnotationDocument(a).marks)) === JSON.stringify(canonical(parseAnnotationDocument(b).marks))

export const defaultAnnotationFontSize = .035
export const annotationFont = (size: number) => `600 ${size}px sans-serif`

/** Lines of a text mark sit this far apart, as a share of the font size. */
export const annotationLineHeight = 1.25
/** The lines a text mark is drawn in; a break is stored as a newline that adds nothing to the words. */
export const annotationTextLines = (text?: string) => (text ?? '').split('\n')
/** The words of a text mark for reading, without the breaks that keep it on the picture. */
export const annotationPlainText = (text?: string) => annotationTextLines(text).join('')
/**
 * Breaks a note into lines that fit. Latin words stay whole while they fit a line, and closing
 * punctuation never starts one. Joining the lines gives the text back unchanged.
 */
export const wrapAnnotationText = (text: string, fits: (line: string) => boolean): string[] => {
  const closing = '，。！？；：、）》」』”’…'
  const lines: string[] = []
  let line = ''
  const add = (part: string) => {
    if (!line || fits((line + part).trimEnd())) line += part
    else { lines.push(line); line = part }
  }
  for (const part of text.match(new RegExp(`(?:[!-~]+ *|[^!-~])[${closing}]*`, 'gu')) ?? []) {
    if (fits(part.trimEnd())) add(part)
    else for (const char of part) add(char)
  }
  if (line) lines.push(line)
  return lines
}

export const drawAnnotationMark = (
  ctx: CanvasRenderingContext2D,
  mark: AnnotationMark,
  imageWidth: number,
  imageHeight: number,
  options: AnnotationRenderOptions = {},
) => {
  const offsetX = options.offsetX ?? 0
  const offsetY = options.offsetY ?? 0
  ctx.save()
  ctx.strokeStyle = mark.color
  ctx.fillStyle = mark.color
  ctx.lineWidth = Math.max(options.minimumLineWidth ?? 0, mark.width * imageWidth)
  ctx.lineCap = 'round'
  ctx.lineJoin = 'round'

  if (mark.type === 'pen' && mark.points?.length) {
    ctx.beginPath()
    ctx.moveTo(offsetX + mark.points[0].x * imageWidth, offsetY + mark.points[0].y * imageHeight)
    mark.points.slice(1).forEach(point => {
      ctx.lineTo(offsetX + point.x * imageWidth, offsetY + point.y * imageHeight)
    })
    ctx.stroke()
  } else if (mark.type === 'check') {
    const x = offsetX + (mark.x ?? 0) * imageWidth
    const y = offsetY + (mark.y ?? 0) * imageHeight
    const size = (mark.size ?? .07) * imageWidth
    ctx.beginPath()
    ctx.moveTo(x - size * .45, y)
    ctx.lineTo(x - size * .1, y + size * .38)
    ctx.lineTo(x + size * .55, y - size * .45)
    ctx.stroke()
  } else if (mark.type === 'text') {
    const fontSize = (mark.fontSize ?? defaultAnnotationFontSize) * imageWidth
    ctx.font = annotationFont(fontSize)
    ctx.textBaseline = 'top'
    const x = offsetX + (mark.x ?? 0) * imageWidth
    const y = offsetY + (mark.y ?? 0) * imageHeight
    if (options.textHalo) {
      ctx.lineWidth = fontSize * .16
      ctx.strokeStyle = '#fff'
    }
    annotationTextLines(mark.text).forEach((line, index) => {
      const lineY = y + index * fontSize * annotationLineHeight
      if (options.textHalo) ctx.strokeText(line, x, lineY)
      ctx.fillText(line, x, lineY)
    })
  }
  ctx.restore()
}
