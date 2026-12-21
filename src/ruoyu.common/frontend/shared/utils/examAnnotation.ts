import type { EmendaFetcher } from '../types/emenda'
import type { AnnotationDocument } from './homeworkAnnotation'

export async function readExamAnnotation(fetcher: EmendaFetcher, page: string, signal?: AbortSignal) {
  const response = await fetcher(page + '/annotation', { signal })
  if (!response.ok) throw new Error('Annotation unavailable')
  const { data } = await response.json() as { data: { document: AnnotationDocument; editToken: string | null } }
  if (data?.document?.version !== 1 || !Array.isArray(data.document.marks) ||
      (data.editToken !== null && !data.editToken) || (data.document.marks.length && !data.editToken)) {
    throw new Error('Invalid annotation')
  }
  return { documentJson: JSON.stringify(data.document), editToken: data.editToken ?? undefined, marked: !!data.document.marks.length }
}
