import type { EmendaJob, UploadCardRecord } from '../types/emenda'

const extractionStatuses: Record<string, string> = {
  Staging: 'pending', Queued: 'pending', Running: 'processing', Succeeded: 'recognized', Failed: 'failed',
}
export function extractionCard(job: EmendaJob, studentId?: string): UploadCardRecord {
  return {
    id: job.id, type: 'extraction', status: extractionStatuses[job.status] || 'unknown',
    createdAt: job.createdAt, imageCount: job.sources.length,
    thumbnailUrl: studentId && studentId === job.studentId ? job.sources[0]?.links?.thumbnailUrl : undefined,
  }
}
