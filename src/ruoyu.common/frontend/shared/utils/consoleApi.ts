/**
 * JSON calls from a console page to its Portal's `/api/console/*` routes. Answers use the
 * Portals' envelope: `{ success: true, data }` or `{ success: false, errorCode, message }`.
 * A 401 means the console session ended: the page is told through `expire` and the call fails.
 */
export type ConsoleFetch = (path: string, init?: RequestInit) => Promise<Response>

export class ConsoleApiError extends Error {
  readonly status: number
  readonly code: string | null

  constructor(status: number, code: string | null, message: string) {
    super(message)
    this.name = 'ConsoleApiError'
    this.status = status
    this.code = code
  }
}

const UNREACHABLE = '无法连接管理端服务，请检查网络后重试'
const UNREADABLE = '管理端服务暂时不可用，请稍后重试'

export function consoleErrorMessage(error: unknown): string {
  return error instanceof ConsoleApiError ? error.message : UNREACHABLE
}

export function createConsoleApi(request: ConsoleFetch, expire: () => void) {
  async function call<T>(method: string, path: string, body?: unknown): Promise<T> {
    const init: RequestInit = { method }
    if (body !== undefined) {
      init.headers = { 'Content-Type': 'application/json' }
      init.body = JSON.stringify(body)
    }

    let response: Response
    try {
      response = await request(path, init)
    } catch {
      throw new ConsoleApiError(0, null, UNREACHABLE)
    }

    let payload: { success?: unknown, data?: unknown, errorCode?: unknown, message?: unknown } | null = null
    try {
      payload = await response.json()
    } catch {
      payload = null
    }

    if (response.status === 401) {
      expire()
      throw new ConsoleApiError(401, 'unauthorized', '登录已过期，请重新登录')
    }

    if (!response.ok || payload?.success !== true) {
      const code = typeof payload?.errorCode === 'string' ? payload.errorCode : null
      const message = typeof payload?.message === 'string' && payload.message ? payload.message : UNREADABLE
      throw new ConsoleApiError(response.status, code, message)
    }

    return payload.data as T
  }

  return {
    get: <T>(path: string) => call<T>('GET', path),
    post: <T>(path: string, body?: unknown) => call<T>('POST', path, body ?? {}),
    put: <T>(path: string, body?: unknown) => call<T>('PUT', path, body ?? {}),
    del: <T>(path: string) => call<T>('DELETE', path),
  }
}

export type ConsoleApi = ReturnType<typeof createConsoleApi>
