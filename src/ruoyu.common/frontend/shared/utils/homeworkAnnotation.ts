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

export const defaultAnnotationFontSize = .035
export const annotationFont = (size: number) => `600 ${size}px sans-serif`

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
      ctx.strokeText(mark.text ?? '', x, y)
    }
    ctx.fillText(mark.text ?? '', x, y)
  }
  ctx.restore()
}
