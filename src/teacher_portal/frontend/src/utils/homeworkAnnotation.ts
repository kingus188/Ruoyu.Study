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
  minimumFontSize?: number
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
  ctx.lineWidth = Math.max(options.minimumLineWidth ?? 2, mark.width * imageWidth)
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
    const fontSize = Math.max(options.minimumFontSize ?? 14, (mark.fontSize ?? .035) * imageWidth)
    ctx.font = `600 ${fontSize}px sans-serif`
    ctx.textBaseline = 'top'
    ctx.fillText(
      mark.text ?? '',
      offsetX + (mark.x ?? 0) * imageWidth,
      offsetY + (mark.y ?? 0) * imageHeight,
    )
  }
  ctx.restore()
}
