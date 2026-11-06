/**
 * The motivational line on a Portal's sign-in page (rotation pool, ADR-0030). One enabled line is
 * picked at random each time the page opens; any failure keeps the page's default line.
 */
export type QuoteFetch = (input: string, init?: RequestInit) => Promise<Response>

/** Reads one random line from the Portal's anonymous `login-quote` route; null keeps the default. */
export async function fetchLoginQuote(url: string, request: QuoteFetch = (input, init) => fetch(input, init)): Promise<string | null> {
  try {
    const response = await request(url, { credentials: 'omit', cache: 'no-store' })
    if (!response.ok) return null
    const body = await response.json() as { success?: unknown, data?: { text?: unknown } }
    const text = body?.success === true ? body.data?.text : null
    return typeof text === 'string' && text.trim() ? text.trim() : null
  } catch {
    return null
  }
}

/** Splits a one-line quote after its first full-width comma, as the default title is split. */
export function landingTitleLines(text: string): string {
  if (text.includes('\n')) return text
  const comma = text.indexOf('，')
  return comma > 0 && comma < text.length - 1 ? `${text.slice(0, comma + 1)}\n${text.slice(comma + 1)}` : text
}
