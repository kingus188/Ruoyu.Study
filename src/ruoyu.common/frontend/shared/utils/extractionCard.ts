import type { EmendaJob, UploadCardRecord } from '../types/emenda'

const extractionStatuses: Record<string, string> = {
  Staging: 'pending', Queued: 'pending', Running: 'processing', Succeeded: 'recognized', Failed: 'failed',
}
export function extractionCard(job: EmendaJob, studentId?: string): UploadCardRecord {
  return {
    id: job.id, type: 'extraction', status: extractionStatuses[job.status] || 'unknown',
    reviewProgress: job.reviewProgress,
    createdAt: job.createdAt, imageCount: job.sources.length,
    thumbnailUrl: studentId && job.sources[0]?.id
      ? `/api/emenda/extractions/${encodeURIComponent(job.id)}/sources/${encodeURIComponent(job.sources[0].id)}?studentId=${encodeURIComponent(studentId)}&size=thumbnail`
      : undefined,
  }
}
