export interface TutorQuestion { id: string; statement: string; assetIds: string[]; outcome: 'unknown' | 'incorrect' | 'correct' }
export interface TutorQuestionMeta { version: 1; status: 'prepared' | 'pending'; problems: TutorQuestion[] }
const uuid = (value: unknown): value is string => typeof value === 'string' && /^[0-9a-f]{8}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{12}$/i.test(value)

// Named metadata limits and the shared rejection message, so the guards read as intent.
const MAX_PROBLEM_COUNT = 10
const MAX_STATEMENT_LENGTH = 8000
const MAX_ASSET_ID_COUNT = 10
const UNREADABLE_META_MESSAGE = '题目记录返回了无法读取的数据。'

/** Project only display fields; metadata never enters a browser-authored chat request. */
export function readQuestionMeta(value: unknown): TutorQuestionMeta {
  const meta = value as Partial<TutorQuestionMeta> | null
  if (meta?.version !== 1 || !['prepared', 'pending'].includes(meta.status || '') || !Array.isArray(meta.problems) || meta.problems.length > MAX_PROBLEM_COUNT)
    throw new Error(UNREADABLE_META_MESSAGE)
  const problems = meta.problems.map(question => {
    if (!question || !uuid(question.id) || typeof question.statement !== 'string' || !question.statement || question.statement.length > MAX_STATEMENT_LENGTH
      || !['unknown', 'incorrect', 'correct'].includes(question.outcome) || !Array.isArray(question.assetIds) || question.assetIds.length > MAX_ASSET_ID_COUNT || !question.assetIds.every(uuid))
      throw new Error(UNREADABLE_META_MESSAGE)
    return { id: question.id, statement: question.statement, outcome: question.outcome, assetIds: [...question.assetIds] }
  })
  return { version: 1, status: meta.status!, problems }
}
