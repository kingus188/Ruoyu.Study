import type { EmendaFetcher } from '../types/emenda'

interface ReportError { errorCode?: string; currentRevision?: number; line?: number; column?: number }

export class ReportFailure extends Error {
  constructor(public status: number, public detail: ReportError) {
    super('Report request failed')
  }
}

export function reportApi(fetcher: EmendaFetcher, path: string, denied: () => void) {
  return async function request<T>(resource: string, signal: AbortSignal, method = 'GET', body?: object): Promise<T> {
    const response = await fetcher(path + '/' + resource, { signal, method, cache: 'no-store',
      ...(body ? { headers: { 'Content-Type': 'application/json' }, body: JSON.stringify(body) } : {}) })
    const result = await response.json().catch(() => null)
    if (signal.aborted) throw new DOMException('Cancelled', 'AbortError')
    if (response.status === 401 || response.status === 403 ||
        (response.status === 404 && result?.errorCode !== 'report_not_found')) denied()
    if (!response.ok || result?.success !== true || result.data == null)
      throw new ReportFailure(response.status, result ?? {})
    return result.data as T
  }
}

export type ReportApi = ReturnType<typeof reportApi>

export function reportMessage(error: unknown) {
  if (error instanceof ReportFailure) {
    const { errorCode, line, column } = error.detail
    if (errorCode === 'report_evidence_removed') return '原卷或错题已移除，请老师核对后重新发布。'
    if (errorCode === 'report_review_incomplete') return '还有试题未完成审核，审核后再发布。'
    if (errorCode === 'report_sources_changed') return '成绩、批注或错题已变化，请重新预览后再发布。'
    if (error.status === 409) return '版本已更新，请重新核对草稿和预览。'
    if (error.status === 422) return '第 ' + line + ' 行，第 ' + column + ' 列有格式或引用错误，请检查后再预览。'
    if (error.status === 413) return '报告过长，请精简后再保存。'
    if (errorCode === 'EXAM_REPORT_UNSUPPORTED' || errorCode === 'EXAM_FILTER_UNSUPPORTED') return '当前服务版本暂不支持此功能。'
  }
  return '暂时无法读取或保存，请稍后重试。'
}
