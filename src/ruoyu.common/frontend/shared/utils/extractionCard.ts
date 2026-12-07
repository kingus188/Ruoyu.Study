import type { EmendaJob, UploadCardRecord } from '../types/emenda'

const extractionStatuses: Record<string, string> = {
  Staging: 'pending', Queued: 'pending', Running: 'processing', Succeeded: 'recognized', Failed: 'failed',
}
export function extractionCard(job: EmendaJob, studentId?: string): UploadCardRecord {
  const reanalysis = { Queued: 'reanalysisQueued', Running: 'reanalysisRunning', Failed: 'reanalysisFailed', Succeeded: 'recognized' }
  return {
    id: job.id, type: 'extraction', status: job.reanalysisStatus ? reanalysis[job.reanalysisStatus] : extractionStatuses[job.status] || 'unknown',
    reanalysisScope: job.reanalysisScope, createdAt: job.createdAt, imageCount: job.sources.length, summary: job.summary ?? undefined,
    thumbnailUrl: studentId && studentId === job.studentId ? job.sources[0]?.links?.thumbnailUrl : undefined,
  }
}
