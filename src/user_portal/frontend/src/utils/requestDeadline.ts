/** A request without an answer by then counts as failed, so the learner gets a retry instead of an endless wait. */
const REQUEST_TIMEOUT_MS = 20_000

/** Without a connection every read fails the same way, so every message says so instead of its own text. */
export const offlineOr = (message: string) => typeof navigator !== 'undefined' && navigator.onLine === false ? '网络断开了，联网后请重试' : message

/**
 * Runs `send` with a signal that also ends at the deadline. The caller's own signal stays untouched then,
 * so a timeout reads as a failure and not as the learner having moved on.
 */
export async function withDeadline<T>(signal: AbortSignal, send: (signal: AbortSignal) => Promise<T>): Promise<T> {
  const timed = new AbortController(), stop = () => timed.abort()
  if (signal.aborted) stop()
  signal.addEventListener('abort', stop, { once: true })
  const timer = setTimeout(stop, REQUEST_TIMEOUT_MS)
  try { return await send(timed.signal) } finally { clearTimeout(timer) }
}
